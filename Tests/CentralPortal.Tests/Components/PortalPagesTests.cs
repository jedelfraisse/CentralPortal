using Bunit;
using CentralPortal.Tests.Support;
using Microsoft.Extensions.DependencyInjection;
using SiteEngine.Entities;
using SiteEngine.Enums;
using WebApp.Components.PortalPages.Communities;
using WebApp.Services;
using Directory = WebApp.Components.PortalPages.UnitSites.Index;
using Tools = WebApp.Components.PortalPages.Tools.Index;
using OrganizationTypes = WebApp.Components.PortalPages.Organizations;
using YoungMembers = WebApp.Components.PortalPages.YoungMembers.Index;
using Pricing = WebApp.Components.PortalPages.Pricing.Index;
using Privacy = WebApp.Components.PortalPages.Privacy.Index;

namespace CentralPortal.Tests.Components;

// The supporting portal pages restyled to match the home page: each opens
// with the navy header band and keeps its real content.
public class PortalPagesTests : Bunit.TestContext, IDisposable
{
	private readonly TestDb _db = new();
	private readonly ToolListingService _toolListings;

	public PortalPagesTests()
	{
		Services.AddSingleton(_db.Factory);
		Services.AddSingleton<OrganizationService>();
		Services.AddSingleton<DashboardService>();
		Services.AddSingleton<FastInfoService>();
		Services.AddSingleton<TerminologyService>();
		var registry = SiteEngine.Tools.ToolRegistry.FromHostAssembly(typeof(ToolAccess).Assembly);
		Services.AddSingleton(registry);
		_toolListings = new ToolListingService(_db.Factory, registry);
		_toolListings.SeedIfEmptyAsync().GetAwaiter().GetResult();
		Services.AddSingleton(_toolListings);
	}

	void IDisposable.Dispose()
	{
		Dispose();
		_db.Dispose();
	}

	[Fact]
	public void Young_members_page_states_the_protections()
	{
		var cut = RenderComponent<YoungMembers>();

		Assert.Contains("Young members", cut.Find("h1").TextContent);
		var promises = cut.FindAll(".cp-card h3").Select(h => h.TextContent).ToList();
		Assert.Contains("Never shown publicly", promises);
		Assert.Contains("No private messages with adults", promises);
		Assert.Contains("No accounts for children under 13", promises);
		Assert.Contains("join on their own", cut.Markup);
	}

	[Fact]
	public void Privacy_page_names_who_runs_it_and_how_to_ask()
	{
		var cut = RenderComponent<Privacy>();

		Assert.Contains("Jonathan Delfraisse", cut.Markup);
		Assert.Contains("MochaHost", cut.Markup);
		Assert.NotNull(cut.Find("a[href^='mailto:support@centralportal.org']"));
		Assert.Contains("Sell or rent your information", cut.Markup);
	}

	[Fact]
	public void Pricing_page_says_listing_and_websites_are_free()
	{
		var cut = RenderComponent<Pricing>();

		var cards = cut.FindAll(".cp-card h3").Select(h => h.TextContent).ToList();
		Assert.Contains("Directory listing: free", cards);
		Assert.Contains("Website: free", cards);
		Assert.Contains("Your own domain: no extra charge", cards);
		Assert.Contains("Tools: free, unless the service costs", cards);
	}

	[Fact]
	public void Tools_page_lists_planned_tools()
	{
		var cut = RenderComponent<Tools>();

		Assert.NotNull(cut.Find(".cp-hero"));
		Assert.Contains("GiveBacks Membership Import Tool", cut.Markup);
		Assert.Contains("EventHub", cut.Markup);
		Assert.NotNull(cut.Find("a.cp-card[href='/tools/eventhub']"));
		Assert.Contains("Concept tools", cut.Markup);
		// The home page's "For organizers" tools are on this page too.
		var homeTools = _toolListings.CatalogAsync(includeHidden: false).GetAwaiter().GetResult()
			.Where(t => t.Listing.ShowOnHomePage).ToList();
		Assert.NotEmpty(homeTools);
		foreach (var tool in homeTools)
			Assert.Contains(System.Net.WebUtility.HtmlEncode(tool.Listing.Name), cut.Markup);
		Assert.Equal(cut.FindAll(".cp-card").Count, cut.FindAll(".cp-card .cp-tag").Count);
	}

	[Fact]
	public void Directory_shows_public_communities_as_cards()
	{
		var pta = _db.AddOrganizationType("PTA");
		_db.AddOrganization("Bayside Middle PTA", pta, identifier: "bayside");
		_db.AddOrganization("Hidden PTA", pta, OrganizationVisibility.Private);

		var cut = RenderComponent<Directory>();

		var card = Assert.Single(cut.FindAll("a.cp-community"));
		Assert.Contains("Bayside Middle PTA", card.TextContent);
		Assert.Equal("/communities/bayside", card.GetAttribute("href"));
		Assert.Contains("1 community", cut.Find(".cp-count").TextContent);
	}

	[Fact]
	public void Directory_type_chip_filters_the_list()
	{
		var pta = _db.AddOrganizationType("PTA");
		var boosters = _db.AddOrganizationType("Booster Club");
		_db.AddOrganization("Bayside Middle PTA", pta);
		_db.AddOrganization("Bayside Band Boosters", boosters);

		var cut = RenderComponent<Directory>();
		Assert.Equal(2, cut.FindAll("a.cp-community").Count);

		cut.FindAll("button.cp-chip").Single(b => b.TextContent == "Booster Club").Click();

		var card = Assert.Single(cut.FindAll("a.cp-community"));
		Assert.Contains("Bayside Band Boosters", card.TextContent);
	}

	[Fact]
	public void Directory_link_can_open_already_filtered_to_a_type()
	{
		var pta = _db.AddOrganizationType("PTA");
		var boosters = _db.AddOrganizationType("Booster Club");
		_db.AddOrganization("Bayside Middle PTA", pta);
		_db.AddOrganization("Bayside Band Boosters", boosters);
		Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>()
			.NavigateTo($"/unit-sites?type={boosters.TypeId}");

		var cut = RenderComponent<Directory>();

		var card = Assert.Single(cut.FindAll("a.cp-community"));
		Assert.Contains("Bayside Band Boosters", card.TextContent);
		Assert.Contains("active", cut.FindAll("button.cp-chip").Single(b => b.TextContent == "Booster Club").ClassName);
	}

	[Fact]
	public void Each_type_shows_its_tools_and_links_to_its_communities()
	{
		var pta = _db.AddOrganizationType("PTA");
		var boosters = _db.AddOrganizationType("Booster Club");
		_db.AddOrganization("Bayside Middle PTA", pta);
		_db.AddOrganization("Tallwood PTA", pta);
		_db.AddOrganization("Hidden PTA", pta, OrganizationVisibility.Private);

		var cut = RenderComponent<OrganizationTypes>();

		var rows = cut.FindAll("article.cp-type");
		Assert.Equal(2, rows.Count);
		var ptaRow = rows.Single(r => r.QuerySelector("h2")!.TextContent == "PTA");
		var boosterRow = rows.Single(r => r.QuerySelector("h2")!.TextContent == "Booster Club");
		Assert.Contains("GiveBacks Membership Import Tool", ptaRow.TextContent);
		Assert.DoesNotContain("GiveBacks", boosterRow.TextContent);
		Assert.Contains("Newsletter Builder", boosterRow.TextContent);
		var link = ptaRow.QuerySelector("a.cp-btn")!;
		Assert.Equal($"/unit-sites?type={pta.TypeId}", link.GetAttribute("href"));
		Assert.Contains("See 2 PTA communities", link.TextContent);
		Assert.Contains("See Booster Club communities", boosterRow.QuerySelector("a.cp-btn")!.TextContent);
	}

	[Fact]
	public void Community_profile_shows_name_in_the_header_band()
	{
		var pta = _db.AddOrganizationType("PTA");
		_db.AddOrganization("Bayside Middle PTA", pta, identifier: "bayside");

		var cut = RenderComponent<Details>(p => p.Add(x => x.Identifier, "bayside"));

		Assert.Contains("Bayside Middle PTA", cut.Find(".cp-hero h1").TextContent);
		Assert.Equal("/unit-sites", cut.Find(".cp-hero-back").GetAttribute("href"));
	}

	[Fact]
	public void Unknown_community_says_so_without_leaking_hidden_ones()
	{
		var pta = _db.AddOrganizationType("PTA");
		_db.AddOrganization("Hidden PTA", pta, OrganizationVisibility.Private, identifier: "hidden");

		var cut = RenderComponent<Details>(p => p.Add(x => x.Identifier, "hidden"));

		Assert.Contains("We couldn't find that community", cut.Markup);
		Assert.DoesNotContain("Hidden PTA", cut.Markup);
	}

	// ---- Community profile: show only what we have -------------------------

	private void Update<T>(object id, Action<T> change) where T : class
	{
		using var db = _db.CreateContext();
		var entity = db.Find<T>(id)!;
		change(entity);
		db.SaveChanges();
	}

	[Fact]
	public void Profile_header_holds_only_name_and_type()
	{
		var pta = _db.AddOrganizationType("PTA");
		var council = _db.AddOrganization("Virginia Beach Council", pta, identifier: "vbcc");
		var school = _db.AddOrganization("Bayside Middle PTA", pta, identifier: "bayside");
		Update<Organization>(school.Id, o => { o.ParentOrganizationId = council.Id; o.ExternalUrl = "https://bayside.example.org/"; });

		var cut = RenderComponent<Details>(p => p.Add(x => x.Identifier, "bayside"));

		var hero = cut.Find(".cp-hero");
		Assert.DoesNotContain("Virginia Beach Council", hero.TextContent);
		Assert.Empty(hero.QuerySelectorAll(".cp-btn"));

		var details = cut.Find(".cp-profile-side");
		Assert.Equal("/communities/vbcc", details.QuerySelector("a[href='/communities/vbcc']")!.GetAttribute("href"));
		Assert.Contains("bayside.example.org", details.TextContent);
		Assert.Contains("Visit", details.TextContent);
	}

	[Fact]
	public void Profile_hides_what_we_dont_have()
	{
		var pta = _db.AddOrganizationType("PTA");
		_db.AddOrganization("Bayside Middle PTA", pta, identifier: "bayside");

		var cut = RenderComponent<Details>(p => p.Add(x => x.Identifier, "bayside"));

		var details = cut.Find(".cp-profile-side");
		Assert.DoesNotContain("Website", details.TextContent);
		Assert.DoesNotContain("Part of", details.TextContent);
		Assert.Empty(cut.FindAll(".cp-link-list"));
		// No "hasn't added a description" filler: Fast info is the main box instead.
		Assert.DoesNotContain("hasn't added a description", cut.Markup);
		Assert.Empty(cut.FindAll(".cp-profile-main"));
	}

	[Fact]
	public void A_description_leads_and_fast_info_sits_beside_it()
	{
		var pta = _db.AddOrganizationType("PTA");
		var org = _db.AddOrganization("Bayside Middle PTA", pta, identifier: "bayside");
		Update<Organization>(org.Id, o => o.Description = "Supporting Bayside Middle families.");

		var cut = RenderComponent<Details>(p => p.Add(x => x.Identifier, "bayside"));

		var profile = cut.Find(".cp-profile");
		Assert.Equal("cp-profile-main", profile.FirstElementChild!.ClassName);
		Assert.Contains("cp-profile-side", profile.LastElementChild!.ClassName);
	}

	[Fact]
	public void A_linked_site_counts_as_a_website_only_once_it_is_live()
	{
		var pta = _db.AddOrganizationType("PTA");
		using (var db = _db.CreateContext()) { db.PortalConfigs.Add(new PortalConfig { Id = SiteEngine.Data.SeedData.DefaultGlobalConfigId, PortalName = "Central Portal", PortalDomain = "centralportal.org" }); db.SaveChanges(); }
		var site = _db.AddSite("Luxford Elementary");
		var org = _db.AddOrganization("Luxford Elementary PTA", pta, identifier: "00014541");
		Update<Site>(site.Id, s => { s.Hostname = "luxford"; s.SiteStatus = SiteStatus.Pending; });
		Update<Organization>(org.Id, o => o.SiteId = site.Id);

		var pending = RenderComponent<Details>(p => p.Add(x => x.Identifier, "00014541"));
		Assert.DoesNotContain("Website", pending.Find(".cp-profile-side").TextContent);

		Update<Site>(site.Id, s => s.SiteStatus = SiteStatus.Active);
		var live = RenderComponent<Details>(p => p.Add(x => x.Identifier, "00014541"));
		Assert.Contains("Website", live.Find(".cp-profile-side").TextContent);
	}

	[Fact]
	public void Old_pta_id_link_lands_on_the_community_page()
	{
		var pta = _db.AddOrganizationType("PTA");
		var site = _db.AddSite("Luxford Elementary");
		var org = _db.AddOrganization("Luxford Elementary PTA", pta, identifier: "00014541");
		Update<Organization>(org.Id, o => o.SiteId = site.Id);
		var nav = Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>();

		RenderComponent<WebApp.Components.PortalPages.UnitSites.Details>(p => p.Add(x => x.PtaId, site.PtaId));

		Assert.EndsWith("/communities/00014541", nav.Uri);
	}

	[Fact]
	public void Profile_shows_the_identifier_with_its_types_label()
	{
		var pta = _db.AddOrganizationType("PTA");
		Update<OrganizationType>(pta.TypeId, t => { t.IdentifierRequirement = IdentifierRequirement.Required; t.IdentifierLabel = "PTA ID"; });
		_db.AddOrganization("Bayside Middle PTA", pta, identifier: "00123456");

		var cut = RenderComponent<Details>(p => p.Add(x => x.Identifier, "00123456"));

		var details = cut.Find(".cp-profile-side").TextContent;
		Assert.Contains("PTA ID", details);
		Assert.Contains("00123456", details);
	}
}
