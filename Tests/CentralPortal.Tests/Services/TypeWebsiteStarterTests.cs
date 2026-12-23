using CentralPortal.Tests.Support;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using SiteEngine.Entities;
using SiteEngine.Enums;
using WebApp.Services;

namespace CentralPortal.Tests.Services;

// Each Organization Type's website starter (md/GroupsAndBusinesses.md section 3):
// the look, logo and menu a new site of that type starts with.
public class TypeWebsiteStarterTests : IDisposable
{
	private readonly TestDb _db = new();
	private readonly string _root = Directory.CreateTempSubdirectory("cp-starter-").FullName;
	private readonly SiteAdminService _sites;
	private readonly TypeWebsiteService _website;

	public TypeWebsiteStarterTests()
	{
		_sites = new SiteAdminService(_db.Factory, new PtaLogoGenerationService(new Env(_root)), userManager: null!);
		_website = new TypeWebsiteService(_db.Factory);
	}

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

	private void Business(int typeId)
	{
		using var db = _db.CreateContext();
		db.OrganizationTypes.Find(typeId)!.Kind = OrganizationKind.Business;
		db.SaveChanges();
	}

	// Makes the group's site and its menu; returns the menu's titles in order.
	private async Task<(Site Site, List<string> Menu)> NewSiteAsync(Organization org, string host)
	{
		var created = await _sites.CreateSiteForOrganizationAsync(org.Id, host);
		Assert.True(created.Success, created.Error);
		using (var db = _db.CreateContext())
			await SiteMenuService.EnsureAsync(db, created.Site!.Id);
		using var check = _db.CreateContext();
		var site = check.Sites.Single(s => s.Hostname == host);
		var menu = check.SiteSections.Where(s => s.SiteId == site.Id && s.ShowInMenu)
			.OrderBy(s => s.SortOrder).Select(s => s.Title).ToList();
		return (site, menu);
	}

	[Fact]
	public async Task A_community_group_keeps_todays_look_and_menu()
	{
		var pta = _db.AddOrganizationType("PTA");
		var (site, menu) = await NewSiteAsync(_db.AddOrganization("Luxford Elementary PTA", pta), "luxford");

		Assert.Null(site.Layout);
		Assert.Equal(["News", "Calendar", "Get Involved", "Good to Know", "About Us", "Contact", "Members"], menu);
	}

	[Fact]
	public async Task A_business_starts_as_a_storefront_with_a_business_menu()
	{
		var shop = _db.AddOrganizationType("Auto repair shop", "Shop");
		Business(shop.TypeId);
		var (site, menu) = await NewSiteAsync(_db.AddOrganization("National Car Care", shop), "carcare");

		Assert.Equal(SiteLayouts.Storefront, site.Layout);
		Assert.Equal(["Services", "About Us", "Contact", "Customers"], menu);
	}

	[Fact]
	public async Task A_type_can_set_its_own_look_and_menu()
	{
		var shop = _db.AddOrganizationType("Auto repair shop", "Shop");
		Business(shop.TypeId);
		Assert.Null(await _website.SaveSettingsAsync(shop.TypeId, SiteLayouts.Community, TypeLogoRule.None));

		// Start from the built-in business menu, then add car care tips.
		Assert.Null(await _website.CustomizeAsync(shop.TypeId));
		Assert.NotNull(await _website.CustomizeAsync(shop.TypeId));
		Assert.Null(await _website.SaveSectionAsync(shop.TypeId, new TypeSiteSectionEdit
		{
			Title = "Good to Know", Intro = "Car care tips.", SortOrder = 15,
		}));
		var sections = await _website.ListSectionsAsync(shop.TypeId);
		Assert.Equal("good-to-know", sections.Single(s => s.Key == "GoodToKnow").Slug);

		// It leaves out Members: every site still gets one.
		var members = sections.Single(s => s.Kind == SectionKind.Members);
		await _website.DeleteSectionAsync(shop.TypeId, members.Id);

		var (site, menu) = await NewSiteAsync(_db.AddOrganization("National Car Care", shop), "carcare");
		Assert.Null(site.Layout);
		Assert.Equal(["Services", "Good to Know", "About Us", "Contact", "Customers"], menu);
		using var db = _db.CreateContext();
		Assert.Equal("Car care tips.", db.SiteSections.Single(s => s.SiteId == site.Id && s.Key == "GoodToKnow").Intro);
	}

	[Fact]
	public async Task Starter_sections_are_checked()
	{
		var type = _db.AddOrganizationType("Civic League");
		Assert.NotNull(await _website.SaveSettingsAsync(type.TypeId, "Magazine", TypeLogoRule.None));
		Assert.NotNull(await _website.SaveSectionAsync(type.TypeId, new TypeSiteSectionEdit { Title = " " }));
		Assert.NotNull(await _website.SaveSectionAsync(type.TypeId, new TypeSiteSectionEdit { Title = "News", Slug = "Bad Address!" }));
		Assert.NotNull(await _website.SaveSectionAsync(type.TypeId, new TypeSiteSectionEdit { Title = "Boxes", Kind = SectionKind.Home }));

		Assert.Null(await _website.SaveSectionAsync(type.TypeId, new TypeSiteSectionEdit { Title = "Neighbors", Kind = SectionKind.Members }));
		Assert.NotNull(await _website.SaveSectionAsync(type.TypeId, new TypeSiteSectionEdit { Title = "Residents", Kind = SectionKind.Members }));
		Assert.NotNull(await _website.SaveSectionAsync(type.TypeId, new TypeSiteSectionEdit { Title = "Other", Slug = "neighbors" }));
	}

	[Fact]
	public async Task The_starter_travels_with_the_type_package()
	{
		var shop = _db.AddOrganizationType("Auto repair shop", "Shop");
		Assert.Null(await _website.SaveSettingsAsync(shop.TypeId, SiteLayouts.Storefront, TypeLogoRule.None));
		Assert.Null(await _website.SaveSectionAsync(shop.TypeId, new TypeSiteSectionEdit { Title = "Services" }));
		var packages = new OrganizationTypePackageService(_db.Factory);
		var exported = (await packages.ExportAsync(includeHidden: true)).Single();
		Assert.Equal(SiteLayouts.Storefront, exported.DefaultLayout);
		Assert.Equal("services", Assert.Single(exported.MenuSections).Slug);

		using var other = new TestDb();
		var pta = other.AddOrganizationType("PTA");
		using (var db = other.CreateContext())
		{
			db.OrganizationTypes.Find(pta.TypeId)!.LogoRule = TypeLogoRule.PtaTemplate;
			db.SaveChanges();
		}
		var otherPackages = new OrganizationTypePackageService(other.Factory);
		// An older live sends no logo rule: the PTA keeps its logo.
		var olderPta = new OrganizationTypePackage { Key = "PTA", Name = "PTA", Status = ReleaseStatus.Available, IsVisible = true };
		await otherPackages.ApplyAsync([exported, olderPta]);

		using var check = other.CreateContext();
		Assert.Equal(TypeLogoRule.PtaTemplate, check.OrganizationTypes.Single(t => t.Key == "PTA").LogoRule);
		var copied = check.OrganizationTypes.Single(t => t.Key == "AutoRepairShop");
		Assert.Equal(SiteLayouts.Storefront, copied.DefaultLayout);
		Assert.Equal("Services", check.TypeSiteSections.Single(s => s.OrganizationTypeId == copied.Id).Title);
	}
}
