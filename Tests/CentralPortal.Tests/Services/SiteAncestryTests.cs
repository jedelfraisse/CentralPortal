using CentralPortal.Tests.Support;
using SiteEngine.Data;
using SiteEngine.Entities;
using WebApp.Services;

namespace CentralPortal.Tests.Services;

// One kind of organization site at every level (md/OrganizationSites.md): a
// site's parent is its Organization's parent's site, any depth, so a
// state → council → school chain inherits colors down and lists the right
// child groups at each level.
public class SiteAncestryTests : IDisposable
{
	private readonly TestDb _db = new();

	public void Dispose() => _db.Dispose();

	private (Site State, Site Council, Site School) Chain(bool councilHasSite = true)
	{
		var type = _db.AddOrganizationType("PTA", "State");
		var state = _db.AddSite("Virginia PTA");
		var council = _db.AddSite("VB Council");
		var school = _db.AddSite("Luxford ES");
		var stateOrg = _db.OrganizationFor(state.Id);
		var councilOrg = _db.OrganizationFor(council.Id);
		var schoolOrg = _db.OrganizationFor(school.Id);
		using var db = _db.CreateContext();
		db.Organizations.Find(councilOrg)!.ParentOrganizationId = stateOrg;
		db.Organizations.Find(schoolOrg)!.ParentOrganizationId = councilOrg;
		if (!councilHasSite)
			db.Organizations.Find(councilOrg)!.SiteId = null;
		db.Sites.Find(state.Id)!.AccentColor = "#112233";
		db.Sites.Find(state.Id)!.DistrictLogoUrl = "/state.png";
		db.Sites.Find(council.Id)!.PrimaryColor = "#445566";
		db.SaveChanges();
		return (state, council, school);
	}

	private async Task<Site> LoadAsync(Guid siteId)
	{
		await using var db = _db.CreateContext();
		var site = db.Sites.Single(s => s.Id == siteId);
		await SiteAncestry.LoadAncestorSitesAsync(db, site);
		return site;
	}

	[Fact]
	public async Task Colors_and_logos_come_from_the_nearest_ancestor_that_sets_them()
	{
		var (_, _, school) = Chain();

		var site = await LoadAsync(school.Id);

		Assert.Equal(["VB Council", "Virginia PTA"], site.AncestorSites.Select(a => a.SiteName));
		Assert.Equal("#445566", site.ResolvedPrimaryColor());
		Assert.Equal("#112233", site.ResolvedAccentColor());
		Assert.Equal(SiteThemeDefaults.TopBarColor, site.ResolvedTopBarColor());
		Assert.Equal("/state.png", site.ResolvedSchoolCrestUrl());
	}

	[Fact]
	public async Task An_ancestor_without_a_website_is_skipped_not_a_stop()
	{
		var (_, _, school) = Chain(councilHasSite: false);

		var site = await LoadAsync(school.Id);

		Assert.Equal(["Virginia PTA"], site.AncestorSites.Select(a => a.SiteName));
		Assert.Equal("#112233", site.ResolvedAccentColor());
	}

	[Fact]
	public async Task Each_level_lists_its_own_children()
	{
		var (state, council, school) = Chain();
		var terms = new TerminologyService(_db.Factory);

		Assert.Equal(1, (await terms.GetSiteTermsAsync(state.Id))!.ChildCount);
		Assert.Equal(1, (await terms.GetSiteTermsAsync(council.Id))!.ChildCount);
		Assert.False((await terms.GetSiteTermsAsync(school.Id))!.HasChildren);
	}

	[Fact]
	public async Task A_school_can_hide_its_parents_logo_and_put_it_back()
	{
		var (_, _, school) = Chain();
		var admin = new SiteAdminService(_db.Factory, logoGenerator: null!, userManager: null!);

		await admin.UpdateLogoHiddenAsync(school.Id, SiteLogoField.SchoolCrest, hidden: true);
		await admin.UpdateLogoHiddenAsync(school.Id, SiteLogoField.DistrictLogo, hidden: true);
		var hidden = await LoadAsync(school.Id);
		Assert.Null(hidden.ResolvedSchoolCrestUrl());
		Assert.Null(hidden.ResolvedDistrictLogoUrl());
		Assert.Equal("/state.png", hidden.InheritedDistrictLogo()?.Url);
		Assert.Equal("Virginia PTA", hidden.InheritedDistrictLogo()?.From.SiteName);

		await admin.UpdateLogoHiddenAsync(school.Id, SiteLogoField.DistrictLogo, hidden: false);
		Assert.Equal("/state.png", (await LoadAsync(school.Id)).ResolvedDistrictLogoUrl());
	}

	[Fact]
	public async Task Its_own_logo_always_shows_and_removing_it_brings_the_parents_back()
	{
		var (_, _, school) = Chain();
		var admin = new SiteAdminService(_db.Factory, logoGenerator: null!, userManager: null!);
		await admin.UpdateLogoHiddenAsync(school.Id, SiteLogoField.SchoolCrest, hidden: true);

		await admin.UpdateSiteLogoAsync(school.Id, SiteLogoField.SchoolCrest, "/crest.png");
		Assert.Equal("/crest.png", (await LoadAsync(school.Id)).ResolvedSchoolCrestUrl());

		await admin.UpdateSiteLogoAsync(school.Id, SiteLogoField.SchoolCrest, null);
		Assert.Equal("/state.png", (await LoadAsync(school.Id)).ResolvedSchoolCrestUrl());
	}
}
