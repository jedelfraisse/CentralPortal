using CentralPortal.Tests.Support;
using SiteEngine.Data;
using SiteEngine.Entities;
using SiteEngine.Enums;

namespace CentralPortal.Tests;

public class SeedDataTests : IDisposable
{
	private readonly TestDb _db = new();

	public void Dispose() => _db.Dispose();

	private void AddPortal(string name, string headerText)
	{
		using var db = _db.CreateContext();
		db.Sites.Add(new Site
		{
			Id = SeedData.DefaultPortalSiteId,
			SiteType = SiteType.Portal,
			SiteName = name,
			HeaderText = headerText,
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
		AddPortal("PTA Portal", "Welcome to the PTA Portal.");

		RunRename();

		Assert.Equal("Central Portal", Portal().SiteName);
		Assert.Equal("Welcome to Central Portal.", Portal().HeaderText);
	}

	[Fact]
	public void A_name_chosen_by_an_admin_is_never_overwritten()
	{
		AddPortal("Hampton Roads Community Hub", "Hello neighbors!");

		RunRename();

		Assert.Equal("Hampton Roads Community Hub", Portal().SiteName);
		Assert.Equal("Hello neighbors!", Portal().HeaderText);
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
}
