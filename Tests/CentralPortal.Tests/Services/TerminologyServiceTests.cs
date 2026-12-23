using CentralPortal.Tests.Support;
using SiteEngine.Entities;
using SiteEngine.Enums;
using WebApp.Services;

namespace CentralPortal.Tests.Services;

public class TerminologyServiceTests : IDisposable
{
	private readonly TestDb _db = new();
	private readonly TerminologyService _service;

	public TerminologyServiceTests() => _service = new TerminologyService(_db.Factory);

	public void Dispose() => _db.Dispose();

	[Theory]
	[InlineData("Troop", null, "Troops")]
	[InlineData("Local Unit", null, "Local Units")]
	[InlineData("Council", null, "Councils")]
	[InlineData("Pack", null, "Packs")]
	[InlineData("Ministry", null, "Ministries")]
	[InlineData("Day", null, "Days")]
	[InlineData("Class", null, "Classes")]
	[InlineData("Branch", null, "Branches")]
	[InlineData("Den", " Dens of Cubs ", "Dens of Cubs")]
	public void Plurals(string name, string? plural, string expected) =>
		Assert.Equal(expected, TerminologyService.Plural(name, plural));

	[Theory]
	[InlineData("Troop Number", "Unit ID", "Troop Number")]
	[InlineData(null, "PTA ID", "PTA ID")]
	[InlineData(" ", null, "ID")]
	public void Id_label_prefers_the_level(string? level, string? type, string expected) =>
		Assert.Equal(expected, TerminologyService.IdentifierLabel(level, type));

	// A Scouting type: Council > Troop, with a Troop Number and BSA Member ID.
	private (int TypeId, Guid CouncilId, Guid TroopId) Scouts()
	{
		var scouts = _db.AddOrganizationType("Scouts", "Council");
		using var db = _db.CreateContext();
		var type = db.OrganizationTypes.Find(scouts.TypeId)!;
		type.IdentifierRequirement = IdentifierRequirement.Optional;
		type.IdentifierLabel = "Unit ID";
		var troop = new OrganizationLevel { OrganizationTypeId = scouts.TypeId, Name = "Troop", Rank = 2, IsSiteEligible = true };
		db.OrganizationLevels.Add(troop);
		db.SaveChanges();
		return (scouts.TypeId, scouts.LevelId, troop.Id);
	}

	[Fact]
	public async Task Saved_terms_come_back_and_automatic_plurals_are_not_stored()
	{
		var (typeId, councilId, troopId) = Scouts();
		var terms = (await _service.GetAsync(typeId))!;

		var result = await _service.SaveAsync(terms with
		{
			MemberIdentifierRequirement = IdentifierRequirement.Optional,
			MemberIdentifierLabel = " BSA Member ID ",
			Levels = terms.Levels.Select(l => l.LevelId == troopId
				? l with { PluralName = "Troops", IdentifierLabel = "Troop Number" }
				: l).ToList(),
		});
		var saved = (await _service.GetAsync(typeId))!;

		Assert.True(result.Success);
		Assert.Equal("BSA Member ID", saved.MemberIdentifierLabel);
		var troop = saved.Levels.Single(l => l.LevelId == troopId);
		Assert.Null(troop.PluralName);
		Assert.Equal("Troops", troop.Plural);
		Assert.Equal("Troop Number", saved.IdentifierLabelFor(troopId));
		Assert.Equal("Unit ID", saved.IdentifierLabelFor(councilId));
	}

	[Fact]
	public async Task Overlong_names_are_rejected()
	{
		var (typeId, _, _) = Scouts();
		var terms = (await _service.GetAsync(typeId))!;

		var result = await _service.SaveAsync(terms with { MemberIdentifierLabel = new string('x', TerminologyService.MaxLabelLength + 1) });

		Assert.False(result.Success);
	}

	[Fact]
	public async Task A_hosted_site_gets_its_own_words()
	{
		var (typeId, councilId, troopId) = Scouts();
		var terms = (await _service.GetAsync(typeId))!;
		await _service.SaveAsync(terms with
		{
			Levels = terms.Levels.Select(l => l.LevelId == troopId ? l with { IdentifierLabel = "Troop Number" } : l).ToList(),
		});
		var councilSite = _db.AddSite("Tidewater Council");
		var troopSite = _db.AddSite("Troop 123");
		var council = _db.AddOrganization("Tidewater Council", (typeId, councilId));
		var troop = _db.AddOrganization("Troop 123", (typeId, troopId), identifier: "123");
		using (var db = _db.CreateContext())
		{
			db.Organizations.Find(council.Id)!.SiteId = councilSite.Id;
			db.Organizations.Find(troop.Id)!.SiteId = troopSite.Id;
			db.SaveChanges();
		}

		var councilTerms = (await _service.GetSiteTermsAsync(councilSite.Id))!;
		var troopTerms = (await _service.GetSiteTermsAsync(troopSite.Id))!;

		Assert.Equal(("Council", "Troops"), (councilTerms.LevelName, councilTerms.ChildLevelPlural));
		Assert.Null(councilTerms.IdentifierLabel);
		Assert.Equal(("Troop", "Troop Number", "123"), (troopTerms.LevelName, troopTerms.IdentifierLabel, troopTerms.IdentifierValue));
		Assert.Null(troopTerms.ChildLevelPlural);
		Assert.Equal("Troop", (await _service.GetLevelNamesForSitesAsync([troopSite.Id]))[troopSite.Id]);
	}

	[Fact]
	public async Task A_shop_calls_its_members_customers_and_its_new_site_says_so()
	{
		var shop = _db.AddOrganizationType("Auto repair shop", "Shop");
		var terms = (await _service.GetAsync(shop.TypeId))!;
		Assert.Equal((null, null), (terms.MemberName, terms.MemberPluralName));

		Assert.True((await _service.SaveAsync(terms with { MemberName = " Customer ", MemberPluralName = "Customers" })).Success);
		using (var db = _db.CreateContext())
		{
			var type = db.OrganizationTypes.Find(shop.TypeId)!;
			// The automatic plural isn't stored, but the words come back.
			Assert.Equal(("Customer", null), (type.MemberName, type.MemberPluralName));
			Assert.Equal(("Customer", "Customers"), (type.MemberWord, type.MembersWord));
			type.Kind = OrganizationKind.Business;
			db.SaveChanges();
		}

		var site = _db.AddSite("National Car Care");
		var org = _db.AddOrganization("National Car Care", shop);
		using (var db = _db.CreateContext())
		{
			db.Organizations.Find(org.Id)!.SiteId = site.Id;
			db.SaveChanges();
		}
		var siteTerms = (await _service.GetSiteTermsAsync(site.Id))!;
		Assert.Equal(("Customer", "Customers", OrganizationKind.Business), (siteTerms.MemberName, siteTerms.MembersName, siteTerms.Kind));

		// Its new site's members-only section is "Customers".
		using (var db = _db.CreateContext())
			await SiteMenuService.EnsureAsync(db, site.Id);
		using (var db = _db.CreateContext())
			Assert.Equal("Customers", db.SiteSections.Single(s => s.SiteId == site.Id && s.Kind == SectionKind.Members).Title);
	}

	[Fact]
	public void Members_words_default_and_follow_the_singular()
	{
		Assert.Equal(("Member", "Members"), (TerminologyService.MemberWord(null), TerminologyService.MembersWord(null, null)));
		Assert.Equal("Players", TerminologyService.MembersWord("Player", null));
		Assert.Equal("Families", TerminologyService.MembersWord("Family", null));
		Assert.Equal("Folks", TerminologyService.MembersWord("Neighbor", "Folks"));
	}

	[Fact]
	public async Task A_site_without_an_organization_has_no_terms() =>
		Assert.Null(await _service.GetSiteTermsAsync(_db.AddSite().Id));

	// Any organization site with child organizations listed gets "Our
	// {children}" in its menu and home page, at any level; the name comes
	// from the level the children actually sit at.
	[Fact]
	public async Task A_site_knows_its_listed_child_organizations()
	{
		var (typeId, councilId, troopId) = Scouts();
		var councilSite = _db.AddSite("Tidewater Council");
		var council = _db.AddOrganization("Tidewater Council", (typeId, councilId));
		var troop = _db.AddOrganization("Troop 123", (typeId, troopId));
		var hidden = _db.AddOrganization("Troop 9", (typeId, troopId), OrganizationVisibility.Private);
		using (var db = _db.CreateContext())
		{
			db.Organizations.Find(council.Id)!.SiteId = councilSite.Id;
			db.Organizations.Find(troop.Id)!.ParentOrganizationId = council.Id;
			db.Organizations.Find(hidden.Id)!.ParentOrganizationId = council.Id;
			db.SaveChanges();
		}

		var terms = (await _service.GetSiteTermsAsync(councilSite.Id))!;

		Assert.Equal((council.Id, 1, true, "Troops"), (terms.OrganizationId, terms.ChildCount, terms.HasChildren, terms.ChildrenName));
		var menu = await new SiteMenuService(_db.Factory, new SiteAddresses(new SiteEngine.Tools.ToolRegistry([])))
			.GetMenuAsync(councilSite.Id, isMember: false);
		Assert.Equal(
			["Home", "Our Troops", "News", "Calendar", "Get Involved", "Good to Know", "About Us", "Contact"],
			WebApp.Components.Layout.OrganizationLayout.MenuItemsFor(terms, menu).Select(i => i.Text));
	}

	[Fact]
	public async Task A_site_without_child_organizations_has_no_our_groups_item()
	{
		var site = _db.AddSite();
		var menu = await new SiteMenuService(_db.Factory, new SiteAddresses(new SiteEngine.Tools.ToolRegistry([])))
			.GetMenuAsync(site.Id, isMember: true);
		Assert.Equal(
			["Home", "News", "Calendar", "Get Involved", "Good to Know", "About Us", "Contact"],
			WebApp.Components.Layout.OrganizationLayout.MenuItemsFor(new SiteTerms("School", null, null, null), menu).Select(i => i.Text));
	}
}
