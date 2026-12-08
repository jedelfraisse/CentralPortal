using Bunit;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using WebApp.Components.Shared;
using WebApp.Services;
using CentralPortal.Tests.Support;
using SiteEngine.Entities;
using SiteEngine.Enums;

namespace CentralPortal.Tests.Services;

// Graceful publish (md/PublishPlan.md): the countdown notice, who may announce
// it, and who counts as "someone is here".
public class UpdateNoticeTests : IDisposable
{
	private readonly string _root = Directory.CreateTempSubdirectory("cp-update-").FullName;

	public void Dispose() => Directory.Delete(_root, recursive: true);

	private sealed class FakeClock(DateTimeOffset now) : TimeProvider
	{
		public DateTimeOffset Now { get; set; } = now;
		public override DateTimeOffset GetUtcNow() => Now;
	}

	private sealed class Env(string root) : IWebHostEnvironment
	{
		public string ContentRootPath { get; set; } = root;
		public string WebRootPath { get; set; } = root;
		public string EnvironmentName { get; set; } = "Test";
		public string ApplicationName { get; set; } = "Test";
		public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
		public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
	}

	private static readonly string Token = new('a', 64);

	// ---- Notice ------------------------------------------------------------

	[Fact]
	public void Notice_goes_stale_five_minutes_past_due()
	{
		var clock = new FakeClock(DateTimeOffset.UtcNow);
		var notice = new UpdateNotice(clock);

		notice.Announce(TimeSpan.FromSeconds(60));
		clock.Now += TimeSpan.FromSeconds(60) + UpdateNotice.StaleAfter;
		Assert.NotNull(notice.OfflineAt);

		clock.Now += TimeSpan.FromSeconds(1);
		Assert.Null(notice.OfflineAt);
	}

	[Fact]
	public void Announce_and_clear_raise_changed()
	{
		var notice = new UpdateNotice(TimeProvider.System);
		var raised = 0;
		notice.Changed += () => raised++;

		notice.Announce(TimeSpan.Zero);
		notice.Clear();

		Assert.Equal(2, raised);
		Assert.Null(notice.OfflineAt);
	}

	[Theory]
	[InlineData(0, 60, 0)]
	[InlineData(2, 60, 60)]
	[InlineData(1, 5000, UpdateNotice.MaxWarningSeconds)]
	[InlineData(1, -10, 0)]
	public void Warning_only_counts_down_when_someone_is_here(int others, int requested, int expected) =>
		Assert.Equal(TimeSpan.FromSeconds(expected), UpdateAnnouncement.WarningFor(others, requested));

	[Fact]
	public void Everyone_connected_counts_including_anonymous_visitors()
	{
		var tracker = new ActiveCircuitTracker();
		tracker.Set("tab1", "member");
		tracker.Set("tab2", "member");
		tracker.Set("tab3", "superadmin");
		tracker.Set("tab4", null);
		tracker.Set("tab5", null);

		Assert.Equal(4, tracker.ConnectedCount()); // 2 signed-in people + 2 anonymous tabs
		tracker.Remove("tab4");
		Assert.Equal(3, tracker.ConnectedCount());
	}

	[Fact]
	public void The_default_warning_is_thirty_seconds() =>
		Assert.Equal(TimeSpan.FromSeconds(30), UpdateAnnouncement.WarningFor(1, UpdateAnnouncement.DefaultWarningSeconds));

	[Fact]
	public void Tracker_counts_each_signed_in_user_once()
	{
		var tracker = new ActiveCircuitTracker();
		tracker.Set("tab1", "user1");
		tracker.Set("tab2", "user1");
		tracker.Set("tab3", null);
		tracker.Set("tab4", "user2");
		tracker.Remove("tab4");

		Assert.Equal(["user1"], tracker.SignedInUserIds());
	}

	// ---- Gate --------------------------------------------------------------

	private UpdateNoticeGate Gate() => new(new Env(_root), TimeProvider.System);

	[Fact]
	public void Gate_refuses_when_no_token_was_uploaded() =>
		Assert.False(Gate().TryConsume(Token));

	[Fact]
	public void Gate_accepts_the_uploaded_token_once()
	{
		var gate = Gate();
		File.WriteAllText(gate.TokenPath, Token + "\n");

		Assert.True(gate.TryConsume(Token));
		Assert.False(File.Exists(gate.TokenPath));
		Assert.False(gate.TryConsume(Token));
	}

	[Fact]
	public void Gate_refuses_a_wrong_token_and_burns_the_file()
	{
		var gate = Gate();
		File.WriteAllText(gate.TokenPath, Token);

		Assert.False(gate.TryConsume(new string('b', 64)));
		Assert.False(gate.TryConsume(Token));
	}

	[Fact]
	public void Gate_refuses_an_old_token()
	{
		var gate = Gate();
		File.WriteAllText(gate.TokenPath, Token);
		File.SetLastWriteTimeUtc(gate.TokenPath, DateTime.UtcNow - UpdateNoticeGate.TokenLifetime - TimeSpan.FromMinutes(1));

		Assert.False(gate.TryConsume(Token));
	}

	[Theory]
	[InlineData("short")]
	[InlineData("")]
	public void Gate_refuses_short_or_empty_tokens(string token)
	{
		var gate = Gate();
		File.WriteAllText(gate.TokenPath, token);

		Assert.False(gate.TryConsume(token));
	}

	// ---- Banner ------------------------------------------------------------

	[Fact]
	public void Banner_appears_when_an_update_is_announced()
	{
		using var ctx = new Bunit.TestContext();
		var notice = new UpdateNotice(TimeProvider.System);
		ctx.Services.AddSingleton(notice);

		var cut = ctx.RenderComponent<UpdateNoticeBanner>();
		Assert.Empty(cut.FindAll(".update-notice-banner"));

		notice.Announce(TimeSpan.FromSeconds(60));

		cut.WaitForAssertion(() => Assert.Contains("being updated in", cut.Find(".update-notice-banner").TextContent));
	}

	[Fact]
	public void Banner_says_now_when_there_is_no_wait()
	{
		using var ctx = new Bunit.TestContext();
		var notice = new UpdateNotice(TimeProvider.System);
		notice.Announce(TimeSpan.Zero);
		ctx.Services.AddSingleton(notice);

		var cut = ctx.RenderComponent<UpdateNoticeBanner>();

		Assert.Contains("being updated now", cut.Find(".update-notice-banner").TextContent);
	}

	// A subdomain may run as its own process, so the deploy announces to every
	// hosted site the portal names: all with an address, minus retired ones and
	// the one being asked.
	[Fact]
	public async Task Lists_every_other_hosted_site_to_announce_to()
	{
		using var db = new TestDb();
		using (var ctx = db.CreateContext())
		{
			ctx.PortalConfigs.Add(new PortalConfig { PortalName = "Central Portal", PortalDomain = "centralportal.org" });
			ctx.SaveChanges();
		}
		void Add(string name, string hostname, SiteStatus status, SiteType type = SiteType.Organization)
		{
			var site = db.AddSite(name, type);
			using var ctx = db.CreateContext();
			var row = ctx.Sites.Find(site.Id)!;
			row.Hostname = hostname;
			row.SiteStatus = status;
			ctx.SaveChanges();
		}
		Add("VBCCPTA", "vbccpta", SiteStatus.Active, SiteType.Organization);
		Add("Bayside", "bayside", SiteStatus.MembersOnly);
		Add("Old", "old", SiteStatus.Archived);
		Add("No address", "", SiteStatus.Active);

		var fromPortal = await UpdateAnnouncement.HostedSiteUrlsAsync(db.Factory, except: "centralportal.org");
		var fromUnit = await UpdateAnnouncement.HostedSiteUrlsAsync(db.Factory, except: "vbccpta.centralportal.org");

		Assert.Equal(["https://bayside.centralportal.org", "https://vbccpta.centralportal.org"], fromPortal.Order());
		Assert.Equal(["https://bayside.centralportal.org"], fromUnit);
	}
}
