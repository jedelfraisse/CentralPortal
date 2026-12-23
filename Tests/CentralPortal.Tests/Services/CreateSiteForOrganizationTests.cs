using CentralPortal.Tests.Support;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using SiteEngine.Entities;
using SiteEngine.Enums;
using WebApp.Services;

namespace CentralPortal.Tests.Services;

// Global Admin → Organizations → a community → Website: one step makes the
// community's site (Pending, hidden from search) and links it.
public class CreateSiteForOrganizationTests : IDisposable
{
	private readonly TestDb _db = new();
	private readonly string _root = Directory.CreateTempSubdirectory("cp-site-").FullName;
	private readonly SiteAdminService _service;

	public CreateSiteForOrganizationTests() =>
		_service = new SiteAdminService(_db.Factory, new PtaLogoGenerationService(new Env(_root)), userManager: null!);

	public void Dispose()
	{
		_db.Dispose();
		Directory.Delete(_root, recursive: true);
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

	private void SiteEligible(Guid levelId, bool eligible = true)
	{
		using var db = _db.CreateContext();
		db.OrganizationLevels.Find(levelId)!.IsSiteEligible = eligible;
		db.SaveChanges();
	}

	[Fact]
	public async Task Creates_a_pending_hidden_organization_site_linked_to_its_organization()
	{
		var pta = _db.AddOrganizationType("PTA");
		SiteEligible(pta.LevelId);
		var councilSite = _db.AddSite("VBCCPTA");
		var council = _db.AddOrganization("Virginia Beach Council", pta);
		var school = _db.AddOrganization("Luxford Elementary PTA", pta, identifier: "00014541");
		using (var db = _db.CreateContext())
		{
			db.Organizations.Find(council.Id)!.SiteId = councilSite.Id;
			db.Organizations.Find(school.Id)!.ParentOrganizationId = council.Id;
			db.SaveChanges();
		}

		var result = await _service.CreateSiteForOrganizationAsync(school.Id, "luxfordespta");

		Assert.True(result.Success, result.Error);
		using var check = _db.CreateContext();
		var site = check.Sites.Single(s => s.Hostname == "luxfordespta");
		Assert.Equal(SiteStatus.Pending, site.SiteStatus);
		Assert.False(site.ShowInSearchEngines);
		Assert.Equal(SiteType.Organization, site.SiteType);
		Assert.Equal("00014541", site.PtaId);
		Assert.Equal(site.Id, check.Organizations.Single(o => o.Id == school.Id).SiteId);
	}

	[Fact]
	public async Task Only_a_PTA_gets_the_generated_PTA_logo()
	{
		var pta = _db.AddOrganizationType("PTA");
		var shop = _db.AddOrganizationType("Auto repair shop", "Shop");
		using (var db = _db.CreateContext())
		{
			// The PTA type's website starter makes its logo from the template.
			db.OrganizationTypes.Find(pta.TypeId)!.LogoRule = TypeLogoRule.PtaTemplate;
			db.SaveChanges();
		}
		var school = _db.AddOrganization("Luxford Elementary PTA", pta);
		var carShop = _db.AddOrganization("National Car Care", shop);

		Assert.True((await _service.CreateSiteForOrganizationAsync(school.Id, "luxfordespta")).Success);
		Assert.True((await _service.CreateSiteForOrganizationAsync(carShop.Id, "nationalcarcare")).Success);

		Site Site(string host) { using var db = _db.CreateContext(); return db.Sites.Single(s => s.Hostname == host); }
		Assert.False(string.IsNullOrWhiteSpace(Site("luxfordespta").LogoUrl));
		var shopSite = Site("nationalcarcare");
		Assert.Null(shopSite.LogoUrl);

		// Not on first visit, and not on request either.
		Assert.Null(await _service.EnsureGeneratedLogoAsync(shopSite.Id));
		Assert.False((await _service.GeneratePtaLogoAsync(shopSite.Id)).Success);

		// A logo given by mistake before this fix goes when logos are recreated.
		using (var db = _db.CreateContext())
		{
			db.Sites.Find(shopSite.Id)!.LogoUrl = "/generated-logos/old.png";
			db.SaveChanges();
		}
		await _service.RegenerateAllLogosAsync();
		Assert.Null(Site("nationalcarcare").LogoUrl);
		Assert.False(string.IsNullOrWhiteSpace(Site("luxfordespta").LogoUrl));
	}

	[Fact]
	public async Task Refuses_a_second_site_a_bad_address_or_a_level_without_sites()
	{
		var pta = _db.AddOrganizationType("PTA");
		var org = _db.AddOrganization("Bayside Middle PTA", pta);
		SiteEligible(pta.LevelId, eligible: false);

		var notEligible = await _service.CreateSiteForOrganizationAsync(org.Id, "bayside");
		Assert.False(notEligible.Success);

		SiteEligible(pta.LevelId);
		Assert.False((await _service.CreateSiteForOrganizationAsync(org.Id, "-bad address")).Success);

		var first = await _service.CreateSiteForOrganizationAsync(org.Id, "bayside");
		Assert.True(first.Success, first.Error);
		// No identifier: a placeholder PTA ID.
		Assert.Matches("^9[0-9]{7}$", first.Site!.PtaId);

		var second = await _service.CreateSiteForOrganizationAsync(org.Id, "bayside2");
		Assert.False(second.Success);
		using var db = _db.CreateContext();
		Assert.Equal(1, await db.Sites.CountAsync());
	}

	[Fact]
	public async Task Suggests_the_name_then_falls_back_to_id_plus_type()
	{
		var free = await _service.SuggestHostnameAsync("Arrowhead Elementary PTA", "00014553", "PTA");
		Assert.Equal(("arrowheadelementarypta", (string?)null), free);

		var site = _db.AddSite("Arrowhead Elementary");
		using (var db = _db.CreateContext())
		{
			db.Sites.Find(site.Id)!.Hostname = "arrowheadelementarypta";
			db.SaveChanges();
		}

		var taken = await _service.SuggestHostnameAsync("Arrowhead Elementary PTA", "00014553", "PTA");
		Assert.Equal(("00014553pta", (string?)"arrowheadelementarypta"), taken);

		var noId = await _service.SuggestHostnameAsync("Arrowhead Elementary PTA", null, "PTA");
		Assert.Equal("arrowheadelementarypta2", noId.Suggested);
	}

	[Fact]
	public async Task A_site_counts_all_its_communities_not_just_websites()
	{
		var pta = _db.AddOrganizationType("PTA");
		var councilSite = _db.AddSite("VBCCPTA");
		var council = _db.AddOrganization("Virginia Beach Council", pta);
		var schools = Enumerable.Range(1, 3).Select(i => _db.AddOrganization($"School {i} PTA", pta)).ToList();
		using (var db = _db.CreateContext())
		{
			db.Organizations.Find(council.Id)!.SiteId = councilSite.Id;
			foreach (var school in schools)
				db.Organizations.Find(school.Id)!.ParentOrganizationId = council.Id;
			db.SaveChanges();
		}

		var counts = await _service.GetMemberCountsAsync();

		Assert.Equal(3, counts[councilSite.Id]);
	}

	// The Sites list: one flat list, each site with its Organization, that
	// Organization's parent and level, and how many children have websites.
	[Fact]
	public async Task Site_list_names_each_sites_organization_and_parent()
	{
		var pta = _db.AddOrganizationType("PTA", "School");
		var councilSite = _db.AddSite("VBCCPTA");
		var unit = _db.AddSite("Luxford");
		var lonely = _db.AddSite("Unlinked");
		var council = _db.AddOrganization("Virginia Beach Council", pta);
		var org = _db.AddOrganization("Luxford Elementary PTA", pta);
		using (var db = _db.CreateContext())
		{
			db.Organizations.Single(o => o.Id == council.Id).SiteId = councilSite.Id;
			db.Organizations.Single(o => o.Id == org.Id).SiteId = unit.Id;
			db.Organizations.Single(o => o.Id == org.Id).ParentOrganizationId = council.Id;
			db.SaveChanges();
		}

		var list = await _service.GetSiteListAsync();

		var c = list.Single(i => i.Site.Id == councilSite.Id);
		Assert.Equal(1, c.ChildSiteCount);
		Assert.Null(c.ParentName);
		var u = list.Single(i => i.Site.Id == unit.Id);
		Assert.Equal(("Luxford Elementary PTA", "Virginia Beach Council", "School"), (u.OrganizationName, u.ParentName, u.LevelName));
		Assert.Null(list.Single(i => i.Site.Id == lonely.Id).OrganizationId);
	}

	// Listing and website are separate: until its website here is live (e.g.
	// waiting for approval), the listing sends people to the group's own site.
	[Fact]
	public async Task Listing_uses_the_outside_website_until_the_hosted_one_is_live()
	{
		var pta = _db.AddOrganizationType("PTA");
		var org = _db.AddOrganization("Arrowhead Elementary PTA", pta);
		var site = _db.AddSite("Arrowhead");
		using (var db = _db.CreateContext())
		{
			var o = db.Organizations.Single(x => x.Id == org.Id);
			o.SiteId = site.Id;
			o.ExternalUrl = "https://arrowhead.givebacks.com";
			db.Sites.Single(x => x.Id == site.Id).SiteStatus = SiteStatus.Pending;
			db.SaveChanges();
		}
		var orgs = new OrganizationService(_db.Factory);

		Assert.Equal(PresenceType.External, (await orgs.GetOrganizationAsync(org.Id))!.PresenceType);

		await _service.UpdateSiteStatusAsync(site.Id, SiteStatus.Active);
		Assert.Equal(PresenceType.Hosted, (await orgs.GetOrganizationAsync(org.Id))!.PresenceType);
	}

	// Site admin → Branding → Look. Community is the default, so it's stored
	// as null; an unknown look is refused.
	[Fact]
	public async Task A_site_picks_its_look_and_Community_is_stored_as_the_default()
	{
		var site = _db.AddSite("National Car Care");

		var storefront = await _service.UpdateLayoutAsync(site.Id, SiteLayouts.Storefront);
		Assert.True(storefront.Success, storefront.Error);
		using (var check = _db.CreateContext())
			Assert.Equal(SiteLayouts.Storefront, check.Sites.Find(site.Id)!.Layout);

		Assert.False((await _service.UpdateLayoutAsync(site.Id, "Magazine")).Success);
		Assert.False((await _service.UpdateLayoutAsync(Guid.NewGuid(), SiteLayouts.Community)).Success);

		Assert.True((await _service.UpdateLayoutAsync(site.Id, SiteLayouts.Community)).Success);
		using var after = _db.CreateContext();
		Assert.Null(after.Sites.Find(site.Id)!.Layout);
		Assert.Equal(SiteLayouts.Community, SiteLayouts.Resolve(null));
		Assert.Equal(SiteLayouts.Community, SiteLayouts.Resolve("Magazine"));
	}
}
