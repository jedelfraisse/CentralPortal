using CentralPortal.Tests.Support;
using SiteEngine.Entities;
using SiteEngine.Enums;
using WebApp.Services;

namespace CentralPortal.Tests.Services;

// The site notice is on or off for every site from the Portal setting, and each
// site can always show it (a demo) or never show it, with its own wording.
public class SiteNoticeServiceTests : IDisposable
{
	private readonly TestDb _db = new();
	private readonly SiteNoticeService _service;

	public SiteNoticeServiceTests() => _service = new SiteNoticeService(_db.Factory);

	public void Dispose() => _db.Dispose();

	private void AddPortalConfig(bool show, string text = "Data may be reset.")
	{
		using var db = _db.CreateContext();
		db.PortalConfigs.Add(new PortalConfig
		{
			PortalName = "Central Portal",
			PortalDomain = "centralportal.org",
			ShowSiteNotice = show,
			SiteNoticeText = text,
		});
		db.SaveChanges();
	}

	private Site AddSite(string hostname, SiteNoticeMode mode = SiteNoticeMode.FollowPortal, string? text = null)
	{
		var site = _db.AddSite(hostname);
		using var db = _db.CreateContext();
		var row = db.Sites.Find(site.Id)!;
		row.Hostname = hostname;
		row.NoticeMode = mode;
		row.NoticeText = text;
		db.SaveChanges();
		return row;
	}

	[Fact]
	public void New_installations_start_with_the_notice_on()
	{
		var config = new PortalConfig();
		Assert.True(config.ShowSiteNotice);
		Assert.Equal(PortalConfig.DefaultSiteNoticeText, SiteNoticeService.Resolve(config, new Site()));
	}

	[Fact]
	public async Task Sites_follow_the_portal_setting()
	{
		AddPortalConfig(show: true);
		AddSite("bayside");

		Assert.Equal("Data may be reset.", await _service.GetForHostAsync("bayside.centralportal.org"));
		Assert.Equal("Data may be reset.", await _service.GetForHostAsync("centralportal.org"));

		await _service.SetPortalNoticeAsync(false, "Data may be reset.");

		Assert.Null(await _service.GetForHostAsync("bayside.centralportal.org"));
	}

	[Fact]
	public async Task A_demo_site_shows_its_own_notice_after_the_portal_turns_it_off()
	{
		AddPortalConfig(show: false);
		AddSite("bayside");
		var demo = AddSite("demo-pta-4k7q2");

		Assert.True(await _service.SetSiteNoticeAsync(demo.Id, SiteNoticeMode.Show, "  Demo site: resets at 3:40 PM  "));

		Assert.Equal("Demo site: resets at 3:40 PM", await _service.GetForHostAsync("demo-pta-4k7q2.centralportal.org"));
		Assert.Null(await _service.GetForHostAsync("bayside.centralportal.org"));
	}

	[Fact]
	public async Task A_site_can_hide_the_notice_while_the_portal_shows_it()
	{
		AddPortalConfig(show: true);
		AddSite("bayside", SiteNoticeMode.Hide);

		Assert.Null(await _service.GetForHostAsync("bayside.centralportal.org"));
	}

	[Fact]
	public async Task Empty_wording_falls_back_to_the_portal_then_the_standard_text()
	{
		AddPortalConfig(show: true);
		AddSite("bayside", SiteNoticeMode.Show, text: "   ");

		Assert.Equal("Data may be reset.", await _service.GetForHostAsync("bayside.centralportal.org"));

		await _service.SetPortalNoticeAsync(true, "");

		Assert.Equal(PortalConfig.DefaultSiteNoticeText, await _service.GetForHostAsync("bayside.centralportal.org"));
		Assert.False(await _service.SetSiteNoticeAsync(Guid.NewGuid(), SiteNoticeMode.Show, null));
	}
}
