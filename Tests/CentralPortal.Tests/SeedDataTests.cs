using CentralPortal.Tests.Support;
using SiteEngine.Data;
using SiteEngine.Entities;
using SiteEngine.Enums;

namespace CentralPortal.Tests;

public class SeedDataTests : IDisposable
{
	private readonly TestDb _db = new();

	public void Dispose() => _db.Dispose();

	private void AddPortal(string name)
	{
		using var db = _db.CreateContext();
		db.Sites.Add(new Site
		{
			Id = SeedData.DefaultPortalSiteId,
			SiteType = SiteType.Portal,
			SiteName = name,
		});
		db.SaveChanges();
	}

	private Site Portal()
	{
		using var db = _db.CreateContext();
		return db.Sites.Single(s => s.Id == SeedData.DefaultPortalSiteId);
	}

	private void RunRename()
	{
		using var db = _db.CreateContext();
		SeedData.RenameLegacyPortalDefaults(db);
		db.SaveChanges();
	}

	[Fact]
	public void Old_PTA_Portal_defaults_are_renamed_to_Central_Portal()
	{
		AddPortal("PTA Portal");

		RunRename();

		Assert.Equal("Central Portal", Portal().SiteName);
	}

	[Fact]
	public void A_name_chosen_by_an_admin_is_never_overwritten()
	{
		AddPortal("Hampton Roads Community Hub");

		RunRename();

		Assert.Equal("Hampton Roads Community Hub", Portal().SiteName);
	}

	[Fact]
	public void New_installs_default_to_Central_Portal() =>
		Assert.Equal("Central Portal", SeedData.DefaultPortalSite.SiteName);

	// ---- Legacy fixed site links move to OrganizationLinks ------------------

	[Fact]
	public void Legacy_site_links_move_to_the_organization_once()
	{
		var pta = _db.AddOrganizationType("PTA");
		var site = _db.AddSite("Bayside Middle");
		var org = _db.AddOrganization("Bayside Middle PTA", pta);
		using (var db = _db.CreateContext())
		{
			var s = db.Sites.Single(x => x.Id == site.Id);
			s.FaceBookURL = "https://facebook.com/bayside";
			s.GiveBacksURL = "https://givebacks.com/bayside";
			db.Organizations.Single(o => o.Id == org.Id).SiteId = site.Id;
			db.SaveChanges();
		}

		using (var db = _db.CreateContext())
		{
			SeedData.MoveLegacySiteLinks(db);
			SeedData.MoveLegacySiteLinks(db);
		}

		using var check = _db.CreateContext();
		var links = check.OrganizationLinks.Where(l => l.OrganizationId == org.Id).OrderBy(l => l.SortOrder).ToList();
		Assert.Equal(["Join or donate (GiveBacks)", "Facebook"], links.Select(l => l.Label));
		Assert.Equal([LinkKind.JoinOrDonate, LinkKind.Social], links.Select(l => l.Kind));
		var after = check.Sites.Single(s => s.Id == site.Id);
		Assert.Equal("", after.FaceBookURL);
		Assert.Equal("", after.GiveBacksURL);
	}

	[Fact]
	public void Sites_without_an_organization_keep_their_links_for_later()
	{
		var site = _db.AddSite("Bayside Middle");
		using (var db = _db.CreateContext())
		{
			db.Sites.Single(x => x.Id == site.Id).FaceBookURL = "https://facebook.com/bayside";
			db.SaveChanges();
		}

		using (var db = _db.CreateContext())
			SeedData.MoveLegacySiteLinks(db);

		using var check = _db.CreateContext();
		Assert.Equal("https://facebook.com/bayside", check.Sites.Single(s => s.Id == site.Id).FaceBookURL);
		Assert.Empty(check.OrganizationLinks);
	}

	[Fact]
	public void The_early_development_notice_becomes_continued_development_unless_it_was_changed()
	{
		using (var db = _db.CreateContext())
		{
			var cfg = db.PortalConfigs.FirstOrDefault(c => c.Id == SeedData.DefaultGlobalConfigId);
			if (cfg is null)
				db.PortalConfigs.Add(cfg = new PortalConfig { Id = SeedData.DefaultGlobalConfigId });
			cfg.SiteNoticeText = PortalConfig.EarlierSiteNoticeText;
			db.SaveChanges();
		}
		using (var db = _db.CreateContext())
			SeedData.EnsureSeedData(db);
		using (var db = _db.CreateContext())
			Assert.Contains("continued development", db.PortalConfigs.Single(c => c.Id == SeedData.DefaultGlobalConfigId).SiteNoticeText);

		using (var db = _db.CreateContext())
		{
			db.PortalConfigs.Single(c => c.Id == SeedData.DefaultGlobalConfigId).SiteNoticeText = "Demo site: resets nightly.";
			db.SaveChanges();
		}
		using (var db = _db.CreateContext())
			SeedData.EnsureSeedData(db);
		using (var db = _db.CreateContext())
			Assert.Equal("Demo site: resets nightly.", db.PortalConfigs.Single(c => c.Id == SeedData.DefaultGlobalConfigId).SiteNoticeText);
	}
}
