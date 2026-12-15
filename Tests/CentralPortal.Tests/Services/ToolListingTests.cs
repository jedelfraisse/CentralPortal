using System.Net;
using System.Text;
using System.Text.Json;
using CentralPortal.Tests.Support;
using EventHub;
using SiteEngine.Entities;
using SiteEngine.Enums;
using SiteEngine.Tools;
using WebApp.Services;

namespace CentralPortal.Tests.Services;

// What visitors read about tools lives in the database (ToolListing), filled
// once from the seed, edited on live, copied to dev and stage
// (md/Tools-HowTo.md).
public class ToolListingTests : IDisposable
{
	private readonly TestDb _db = new();
	private readonly ToolListingService _service;

	public ToolListingTests() => _service = new ToolListingService(_db.Factory, new ToolRegistry([new EventHubManifest()]));

	public void Dispose() => _db.Dispose();

	[Fact]
	public async Task The_first_start_fills_the_list_once_and_never_overwrites()
	{
		var added = await _service.SeedIfEmptyAsync();
		Assert.True(added >= 10);

		var eventHub = await _service.GetAsync("EventHub");
		Assert.NotNull(eventHub!.HelpMarkdown);
		Assert.Contains("Create an event", eventHub.FeaturesReady);

		eventHub.Summary = "Edited on live.";
		Assert.Null(await _service.SaveAsync(eventHub, isNew: false));
		Assert.Equal(0, await _service.SeedIfEmptyAsync());
		Assert.Equal("Edited on live.", (await _service.GetAsync("EventHub"))!.Summary);
	}

	[Fact]
	public async Task Code_in_the_build_makes_a_tool_built_and_hidden_tools_stay_out()
	{
		await _service.SeedIfEmptyAsync();
		var bingo = (await _service.GetAsync("Bingo"))!;
		bingo.IsVisible = false;
		await _service.SaveAsync(bingo, isNew: false);

		var shown = await _service.CatalogAsync(includeHidden: false);
		Assert.True(shown.Single(t => t.Listing.Key == "EventHub").IsBuilt);
		Assert.False(shown.Single(t => t.Listing.Key == "WeeklyUpdates").IsBuilt);
		Assert.DoesNotContain(shown, t => t.Listing.Key == "Bingo");
		Assert.Contains(await _service.CatalogAsync(includeHidden: true), t => t.Listing.Key == "Bingo");

		var pta = shown.Single(t => t.Listing.Key == "GiveBacksImport");
		Assert.True(pta.Suits("pta"));
		Assert.False(pta.Suits("Billiards Community"));
	}

	[Fact]
	public async Task Website_comes_first_as_a_core_part_with_no_code_warning()
	{
		await _service.SeedIfEmptyAsync();
		var all = await _service.CatalogAsync(includeHidden: false);

		var website = all.First();
		Assert.Equal("Website", website.Listing.Key);
		Assert.True(website.Listing.IsCore);
		Assert.Equal(ReleaseStatus.Preview, website.Listing.Status);
		Assert.Null(website.CodeWarning);
		Assert.All(all, t => Assert.Contains(t.Listing.Status, ReleaseStatus.All));
	}

	[Fact]
	public async Task Status_and_code_are_checked_against_each_other()
	{
		// Groups can use it, but no code: warn.
		await _service.SaveAsync(new ToolListing { Key = "Trivia", Name = "Trivia", Summary = "x", Status = ReleaseStatus.Available }, isNew: true);
		// Code in the build, but still on paper: warn.
		await _service.SaveAsync(new ToolListing { Key = "EventHub", Name = "EventHub", Summary = "x", Status = ReleaseStatus.Planning }, isNew: true);
		// Being built without code here is normal (the code may be on dev only).
		await _service.SaveAsync(new ToolListing { Key = "Raffle", Name = "Raffle", Summary = "x", Status = ReleaseStatus.InDevelopment }, isNew: true);

		var all = await _service.CatalogAsync(includeHidden: true);
		Assert.Contains("isn't in this build", all.Single(t => t.Listing.Key == "Trivia").CodeWarning);
		Assert.Contains("marked Planning", all.Single(t => t.Listing.Key == "EventHub").CodeWarning);
		Assert.Null(all.Single(t => t.Listing.Key == "Raffle").CodeWarning);
	}

	[Fact]
	public async Task Retired_tools_keep_their_page_but_leave_the_lists()
	{
		await _service.SaveAsync(new ToolListing { Key = "OldThing", Name = "Old thing", Summary = "x", Status = ReleaseStatus.Retired, IsVisible = true }, isNew: true);

		Assert.DoesNotContain(await _service.CatalogAsync(includeHidden: false), t => t.Listing.Key == "OldThing");
		Assert.NotNull(await _service.FindAsync("oldthing", includeHidden: false));
		// Still copied, so dev and stage keep the page too.
		Assert.Contains(await _service.ExportAsync(includeHidden: false), t => t.Key == "OldThing");
	}

	[Fact]
	public async Task Unknown_statuses_become_concept()
	{
		await _service.SaveAsync(new ToolListing { Key = "Odd", Name = "Odd", Summary = "x", Status = "Arriving first" }, isNew: true);
		await _service.SaveAsync(new ToolListing { Key = "Cased", Name = "Cased", Summary = "x", Status = "in DEVELOPMENT" }, isNew: true);
		await _service.ApplyAsync([new ToolListingData { Key = "Copied", Name = "Copied", Summary = "x", Status = "Beta" }]);

		Assert.Equal(ReleaseStatus.Concept, (await _service.GetAsync("Odd"))!.Status);
		Assert.Equal(ReleaseStatus.InDevelopment, (await _service.GetAsync("Cased"))!.Status);
		Assert.Equal(ReleaseStatus.Concept, (await _service.GetAsync("Copied"))!.Status);
	}

	[Fact]
	public async Task Code_with_no_text_yet_shows_only_in_global_admin()
	{
		// Empty table: EventHub's code exists, but nobody wrote its text.
		Assert.DoesNotContain(await _service.CatalogAsync(includeHidden: false), t => t.Listing.Key == "EventHub");
		var placeholder = Assert.Single(await _service.CatalogAsync(includeHidden: true), t => t.Listing.Key == "EventHub");
		Assert.True(placeholder.IsPlaceholder);
		Assert.True(placeholder.IsBuilt);
	}

	[Fact]
	public async Task Keys_are_checked_and_unique()
	{
		Assert.NotNull(await _service.SaveAsync(new ToolListing { Key = "Bad key", Name = "x", Summary = "x" }, isNew: true));
		Assert.Null(await _service.SaveAsync(new ToolListing { Key = "Trivia", Name = "Trivia", Summary = "Quiz night." }, isNew: true));
		Assert.NotNull(await _service.SaveAsync(new ToolListing { Key = "Trivia", Name = "Again", Summary = "x" }, isNew: true));
		Assert.NotNull(await _service.SaveAsync(new ToolListing { Key = "Other", Name = "", Summary = "x" }, isNew: true));
	}

	[Fact]
	public async Task Copy_from_live_adds_and_updates_but_keeps_tools_only_here()
	{
		await _service.SaveAsync(new ToolListing { Key = "Trivia", Name = "Trivia", Summary = "Old text.", IsVisible = true }, isNew: true);
		await _service.SaveAsync(new ToolListing { Key = "DevOnly", Name = "Dev only", Summary = "Testing." }, isNew: true);

		var live = new List<ToolListingData>
		{
			new() { Key = "Trivia", Name = "Trivia", Summary = "New text from live.", IsVisible = true },
			new() { Key = "Raffle", Name = "Raffle", Summary = "Sell and draw tickets.", IsVisible = false, FeaturesPlanned = "Ticket sales\nDraw" },
		};

		var preview = await _service.PreviewAsync(live);
		Assert.Equal("Raffle", Assert.Single(preview.Added).Key);
		Assert.Equal("Trivia", Assert.Single(preview.Changed).Key);
		Assert.Equal("DevOnly", Assert.Single(preview.OnlyHere));

		Assert.Equal(2, await _service.ApplyAsync(live));
		Assert.Equal("New text from live.", (await _service.GetAsync("Trivia"))!.Summary);
		Assert.Equal("Ticket sales\nDraw", (await _service.GetAsync("Raffle"))!.FeaturesPlanned);
		Assert.NotNull(await _service.GetAsync("DevOnly"));

		// Copying again changes nothing.
		var again = await _service.PreviewAsync(live);
		Assert.Empty(again.Added);
		Assert.Empty(again.Changed);
		Assert.Equal(0, await _service.ApplyAsync(live));
	}

	[Fact]
	public async Task Export_leaves_out_hidden_tools_without_the_token()
	{
		await _service.SaveAsync(new ToolListing { Key = "Shown", Name = "Shown", Summary = "x", IsVisible = true }, isNew: true);
		await _service.SaveAsync(new ToolListing { Key = "Secret", Name = "Secret", Summary = "x", IsVisible = false }, isNew: true);

		Assert.Equal(["Shown"], (await _service.ExportAsync(includeHidden: false)).Select(t => t.Key));
		Assert.Equal(2, (await _service.ExportAsync(includeHidden: true)).Count);

		Assert.True(ToolListingService.TokenMatches("abc123", "abc123"));
		Assert.False(ToolListingService.TokenMatches("abc123", "abc124"));
		Assert.False(ToolListingService.TokenMatches("", ""));
		Assert.False(ToolListingService.TokenMatches(null, "abc123"));
	}

	[Fact]
	public async Task Fetch_reads_live_and_sends_the_token()
	{
		var handler = new FakeLive([new ToolListingData { Key = "Trivia", Name = "Trivia", Summary = "Quiz night." }]);
		var result = await ToolListingService.FetchAsync(new HttpClient(handler), "https://live.example/", "tok");

		Assert.Equal("Trivia", Assert.Single(result).Key);
		Assert.Equal("https://live.example/api/tools/export", handler.Url);
		Assert.Equal("tok", handler.Token);
	}

	private sealed class FakeLive(List<ToolListingData> tools) : HttpMessageHandler
	{
		public string? Url { get; private set; }
		public string? Token { get; private set; }

		protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
		{
			Url = request.RequestUri!.ToString();
			Token = request.Headers.TryGetValues(ToolListingService.ExportTokenHeader, out var v) ? v.Single() : null;
			var json = JsonSerializer.Serialize(tools, ToolListingService.Json);
			return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") });
		}
	}
}
