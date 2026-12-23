using CentralPortal.Tests.Support;
using EventHub;
using EventHub.Data;
using EventHub.Models;
using EventHub.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SiteEngine.Enums;
using SiteEngine.Tools;
using WebApp.Services;

namespace CentralPortal.Tests.Services;

// The tool foundation (md/ToolsArchitecture.md): discovery, about/help
// documents, permission keys by role, turning tools on per Organization,
// and EventHub's own events.
public class ToolsTests : IDisposable
{
	private readonly TestDb _db = new();

	public void Dispose() => _db.Dispose();

	// A second tool that needs EventHub, like Bingo will.
	private sealed class AddOnManifest : IToolManifest
	{
		public string ToolName => "AddOn";
		public string DisplayName => "Add-on";
		public string Version => "1.0";
		public ToolScope Scope => ToolScope.Organization;
		public string Category => "Events";
		public string? IconClass => null;
		public IReadOnlyList<ToolPermissionKey> Permissions => [];
		public IReadOnlyList<string> Requires => [EventHubManifest.Name];
		public void RegisterServices(IServiceCollection services) { }
	}

	private sealed class BadKeyManifest : IToolManifest
	{
		public string ToolName => "Bad";
		public string DisplayName => "Bad";
		public string Version => "1.0";
		public ToolScope Scope => ToolScope.Organization;
		public string Category => "x";
		public string? IconClass => null;
		public IReadOnlyList<ToolPermissionKey> Permissions => [new("Other.Key", "x", SiteRole.Member)];
		public void RegisterServices(IServiceCollection services) { }
	}

	// A tool with buttons for visitors, like Shop Queue's Check in.
	private sealed class CounterManifest : IToolManifest
	{
		public string ToolName => "Counter";
		public string DisplayName => "Counter";
		public string Version => "1.0";
		public ToolScope Scope => ToolScope.Organization;
		public string Category => "Shop";
		public string? IconClass => null;
		public IReadOnlyList<ToolPermissionKey> Permissions => [];
		public IReadOnlyList<ToolVisitorAction> VisitorActions =>
			[new("Status", "/counter/status"), new("Check in", "/counter/checkin", Primary: true)];
		public void RegisterServices(IServiceCollection services) { }
	}

	private static ToolRegistry Registry(params IToolManifest[] extra) =>
		new(extra.Prepend(new EventHubManifest()));

	[Fact]
	public void The_web_app_build_lists_EventHub()
	{
		var registry = ToolRegistry.FromHostAssembly(typeof(WebApp.Services.ToolAccess).Assembly);

		var eventHub = Assert.Single(registry.Tools, t => t.Name == EventHubManifest.Name);
		Assert.Equal("eventhub", eventHub.PageSlug);
		Assert.Contains(registry.Assemblies, a => a == typeof(EventHubManifest).Assembly);
	}

	[Fact]
	public void Tool_markdown_never_lets_html_through()
	{
		var html = ToolMarkdown.ToHtml("## Bingo\n\nText <script>x</script> **bold**");

		Assert.Contains("<h2", html);
		Assert.Contains("<strong>bold</strong>", html);
		Assert.DoesNotContain("<script>", html);
		Assert.Equal(string.Empty, ToolMarkdown.ToHtml("  "));
	}

	[Fact]
	public void A_tool_that_needs_a_missing_tool_or_uses_another_tools_keys_is_refused()
	{
		Assert.Throws<InvalidOperationException>(() => new ToolRegistry([new AddOnManifest()]));
		Assert.Throws<InvalidOperationException>(() => Registry(new BadKeyManifest()));
	}

	[Theory]
	[InlineData(false, SiteRole.SuperAdmin, false, false)]
	[InlineData(true, SiteRole.Viewer, false, false)]
	[InlineData(true, SiteRole.Officer, true, false)]
	[InlineData(true, SiteRole.SiteAdmin, true, true)]
	public void Permission_keys_follow_the_role(bool signedIn, SiteRole role, bool view, bool manage)
	{
		var keys = ToolAccessResult.PermissionsFor(new EventHubManifest(), signedIn, role);
		Assert.Equal(view, keys.Contains(EventHubManifest.Keys.View));
		Assert.Equal(manage, keys.Contains(EventHubManifest.Keys.Manage));
	}

	[Fact]
	public void Nothing_is_allowed_while_the_tool_is_off()
	{
		var result = new ToolAccessResult(Guid.NewGuid(), "PTA", Enabled: false, SignedIn: true, SiteRole.SiteAdmin,
			new HashSet<string> { EventHubManifest.Keys.Manage });
		Assert.False(result.Has(EventHubManifest.Keys.Manage));
	}

	[Fact]
	public async Task Tools_need_a_hosted_site_and_their_required_tools()
	{
		var service = new OrganizationToolService(_db.Factory, Registry(new AddOnManifest()));
		var type = _db.AddOrganizationType();
		var listedOnly = _db.AddOrganization("Listed-only PTA", type);
		var hosted = _db.OrganizationFor(_db.AddSite("Hosted PTA").Id);

		Assert.NotNull(await service.SetEnabledAsync(listedOnly.Id, EventHubManifest.Name, true));

		// The add-on can't go on before EventHub...
		Assert.NotNull(await service.SetEnabledAsync(hosted, "AddOn", true));
		Assert.Null(await service.SetEnabledAsync(hosted, EventHubManifest.Name, true));
		Assert.Null(await service.SetEnabledAsync(hosted, "AddOn", true));

		// ...and EventHub can't go off while the add-on needs it.
		Assert.NotNull(await service.SetEnabledAsync(hosted, EventHubManifest.Name, false));
		Assert.Null(await service.SetEnabledAsync(hosted, "AddOn", false));
		Assert.Null(await service.SetEnabledAsync(hosted, EventHubManifest.Name, false));

		var states = await service.ListAsync(hosted);
		Assert.All(states, s => Assert.False(s.Enabled));
		// Turning off keeps the rows.
		using var db = _db.CreateContext();
		Assert.Equal(2, db.OrganizationTools.Count(t => t.OrganizationId == hosted));
	}

	// A storefront's buttons come only from the tools the group has on,
	// the main one first.
	[Fact]
	public async Task Visitor_buttons_come_from_the_tools_that_are_on()
	{
		var service = new OrganizationToolService(_db.Factory, Registry(new CounterManifest()));
		var site = _db.AddSite("Car Shop");
		var shop = _db.OrganizationFor(site.Id);

		Assert.Empty(await service.VisitorActionsForSiteAsync(site.Id));
		Assert.Empty(await service.VisitorActionsForSiteAsync(Guid.NewGuid()));

		Assert.Null(await service.SetEnabledAsync(shop, "Counter", true));
		var actions = await service.VisitorActionsForSiteAsync(site.Id);
		Assert.Equal(["Check in", "Status"], actions.Select(a => a.Label));

		Assert.Null(await service.SetEnabledAsync(shop, "Counter", false));
		Assert.Empty(await service.VisitorActionsForSiteAsync(site.Id));
	}

	// The Website is part of Central Portal: in every registry, never a
	// switch, and its action is the officers' (md/Roles.md).
	[Fact]
	public async Task The_website_is_always_there_and_never_switched()
	{
		var registry = Registry();
		var website = Assert.Single(registry.Tools, t => t.Name == WebsiteManifest.Name);
		Assert.True(website.Manifest.IsCore);
		Assert.DoesNotContain(website.Assembly, registry.Assemblies);
		Assert.Single(ToolRegistry.FromHostAssembly(typeof(WebApp.Services.ToolAccess).Assembly).Tools, t => t.Name == WebsiteManifest.Name);

		var service = new OrganizationToolService(_db.Factory, registry);
		var hosted = _db.OrganizationFor(_db.AddSite("Hosted PTA").Id);
		Assert.DoesNotContain(await service.ListAsync(hosted), s => s.Tool.Name == WebsiteManifest.Name);
		Assert.NotNull(await service.SetEnabledAsync(hosted, WebsiteManifest.Name, false));

		var officer = ToolAccessResult.PermissionsFor(new WebsiteManifest(), signedIn: true, SiteRole.Officer);
		var member = ToolAccessResult.PermissionsFor(new WebsiteManifest(), signedIn: true, SiteRole.Member);
		Assert.Contains(WebsiteManifest.Keys.PostContent, officer);
		Assert.DoesNotContain(WebsiteManifest.Keys.PostContent, member);
	}

	[Theory]
	[InlineData("PTA", "PTA")]
	[InlineData("Scouts", "Scouts")]
	[InlineData("Billiards Community", "Group")]
	[InlineData(null, "Group")]
	public void The_group_itself_is_named_in_its_own_words(string? typeName, string expected)
	{
		Assert.Equal(expected, SiteContentService.SourceText(ContentSource.PTA, typeName));
		Assert.Equal("School", SiteContentService.SourceText(ContentSource.School, typeName));
	}

	[Fact]
	public async Task Events_get_unique_addresses_and_stay_with_their_group()
	{
		using var connection = new SqliteConnection("DataSource=:memory:");
		connection.Open();
		var options = new DbContextOptionsBuilder<EventHubDbContext>().UseSqlite(connection).Options;
		using (var db = new EventHubDbContext(options))
			db.Database.EnsureCreated();
		var events = new EventService(new Factory(options));
		var ours = Guid.NewGuid();
		var theirs = Guid.NewGuid();

		var first = new Event { Title = "Bingo Night!", StartsAt = new DateTime(2027, 1, 20, 17, 0, 0) };
		var second = new Event { Title = "Bingo Night", StartsAt = new DateTime(2027, 1, 20, 17, 0, 0) };
		Assert.Null(await events.SaveAsync(ours, first));
		Assert.Null(await events.SaveAsync(ours, second));
		Assert.Equal("bingo-night-2027", (await events.GetAsync(ours, first.Id))!.Slug);
		Assert.Equal("bingo-night-2027-2", (await events.GetAsync(ours, second.Id))!.Slug);

		// Another group can't see, change or delete it.
		Assert.Null(await events.GetAsync(theirs, first.Id));
		Assert.NotNull(await events.SaveAsync(theirs, new Event { Id = first.Id, Title = "Taken", StartsAt = first.StartsAt }));
		Assert.False(await events.DeleteAsync(theirs, first.Id));

		// Drafts are hidden from the public list until published.
		Assert.Empty(await events.ListAsync(ours, includeDrafts: false));
		first.Status = EventStatus.Published;
		first.Title = "Bingo Night (renamed)";
		Assert.Null(await events.SaveAsync(ours, first));
		var published = Assert.Single(await events.ListAsync(ours, includeDrafts: false));
		Assert.Equal("bingo-night-2027", published.Slug); // address kept after rename

		await events.SetToolAsync(ours, first.Id, "Bingo", true);
		await events.SetToolAsync(ours, first.Id, "Bingo", true);
		Assert.Single((await events.GetAsync(ours, first.Id))!.Tools);
		await events.SetToolAsync(ours, first.Id, "Bingo", false);
		Assert.Empty((await events.GetAsync(ours, first.Id))!.Tools);

		Assert.Equal("The end time is before the start time.",
			await events.SaveAsync(ours, new Event { Title = "x", StartsAt = first.StartsAt, EndsAt = first.StartsAt.AddHours(-1) }));
	}

	private sealed class Factory(DbContextOptions<EventHubDbContext> options) : IDbContextFactory<EventHubDbContext>
	{
		public EventHubDbContext CreateDbContext() => new(options);
	}
}
