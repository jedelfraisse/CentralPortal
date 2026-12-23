using Bunit;
using Bunit.TestDoubles;
using CentralPortal.Tests.Support;
using Microsoft.Extensions.DependencyInjection;
using SiteEngine.Enums;
using WebApp.Components.PortalPages;
using WebApp.Services;

namespace CentralPortal.Tests.Components;

// Renders the portal home page and its parts with bUnit, against the same
// in-memory database the service tests use.
public class PortalHomeTests : Bunit.TestContext, IDisposable
{
	private readonly TestDb _db = new();
	private readonly ToolListingService _toolListings;
	private readonly TestAuthorizationContext _auth;

	public PortalHomeTests()
	{
		Services.AddSingleton(_db.Factory);
		Services.AddSingleton<OrganizationService>();
		Services.AddSingleton<ProfileService>();
		Services.AddSingleton<DashboardService>();
		var registry = SiteEngine.Tools.ToolRegistry.FromHostAssembly(typeof(ToolAccess).Assembly);
		Services.AddSingleton(registry);
		_toolListings = new ToolListingService(_db.Factory, registry);
		_toolListings.SeedIfEmptyAsync().GetAwaiter().GetResult();
		Services.AddSingleton(_toolListings);
		_auth = this.AddTestAuthorization();
	}

	void IDisposable.Dispose()
	{
		Dispose();
		_db.Dispose();
	}

	// ---- Feature tour ------------------------------------------------------

	[Fact]
	public void Tour_starts_on_this_week()
	{
		var cut = RenderComponent<FeatureTour>();

		Assert.Contains("This week: what parents see first", cut.Markup);
		Assert.Contains("Weekly newsletter", cut.Markup);
	}

	[Fact]
	public void Next_arrow_moves_to_the_next_screen()
	{
		var cut = RenderComponent<FeatureTour>();

		cut.Find("button[aria-label='Next feature']").Click();

		Assert.Contains("Coming up: events", cut.Markup);
		Assert.DoesNotContain("Weekly newsletter", cut.Markup);
	}

	[Fact]
	public void Previous_arrow_on_the_first_screen_wraps_to_the_last()
	{
		var cut = RenderComponent<FeatureTour>();

		cut.Find("button[aria-label='Previous feature']").Click();

		Assert.Contains("Organizer checklist", cut.Markup);
	}

	[Fact]
	public void Dots_jump_to_a_screen_and_mark_it_current()
	{
		var cut = RenderComponent<FeatureTour>();

		var dots = cut.FindAll(".tour-dot");
		Assert.Equal(5, dots.Count);
		dots[3].Click();

		Assert.Contains("Members only: minutes", cut.Markup);
		Assert.Equal("true", cut.FindAll(".tour-dot")[3].GetAttribute("aria-current"));
	}

	[Fact]
	public void Every_screen_is_labelled_as_an_example()
	{
		var cut = RenderComponent<FeatureTour>();

		for (var i = 0; i < 5; i++)
		{
			Assert.Single(cut.FindAll(".tour-example"));
			cut.Find("button[aria-label='Next feature']").Click();
		}
	}

	// ---- Community finder --------------------------------------------------

	[Fact]
	public void Finder_lists_public_communities_and_hides_private_ones()
	{
		var pta = _db.AddOrganizationType("PTA");
		_db.AddOrganization("Lincoln Middle PTA", pta, identifier: "12345678");
		_db.AddOrganization("Hidden PTA", pta, OrganizationVisibility.Private);

		var cut = RenderComponent<CommunityFinder>();

		cut.WaitForAssertion(() => Assert.Single(cut.FindAll(".community-card")));
		Assert.Contains("Lincoln Middle PTA", cut.Markup);
		Assert.DoesNotContain("Hidden PTA", cut.Markup);
		Assert.Equal("/communities/12345678", cut.Find(".community-card").GetAttribute("href"));
	}

	[Fact]
	public void Finder_search_narrows_the_list()
	{
		var pta = _db.AddOrganizationType("PTA");
		_db.AddOrganization("Lincoln Middle PTA", pta);
		_db.AddOrganization("Oak Grove PTA", pta);
		var cut = RenderComponent<CommunityFinder>();
		cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll(".community-card").Count));

		cut.Find("#community-search").Input("Oak");

		cut.WaitForAssertion(() => Assert.Single(cut.FindAll(".community-card")));
		Assert.Contains("Oak Grove PTA", cut.Markup);
	}

	[Fact]
	public void Finder_type_chips_filter_by_organization_type()
	{
		var pta = _db.AddOrganizationType("PTA");
		var league = _db.AddOrganizationType("League", "Team");
		_db.AddOrganization("Lincoln Middle PTA", pta);
		_db.AddOrganization("County Cue League", league);
		var cut = RenderComponent<CommunityFinder>();
		cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll(".community-card").Count));

		cut.FindAll(".chip").Single(b => b.TextContent == "League").Click();

		cut.WaitForAssertion(() => Assert.Single(cut.FindAll(".community-card")));
		Assert.Contains("County Cue League", cut.Markup);
	}

	[Fact]
	public void Finder_shows_at_most_eight_and_links_to_the_rest()
	{
		var pta = _db.AddOrganizationType("PTA");
		for (var i = 1; i <= 10; i++)
			_db.AddOrganization($"School {i:00} PTA", pta);

		var cut = RenderComponent<CommunityFinder>();

		cut.WaitForAssertion(() => Assert.Equal(8, cut.FindAll(".community-card").Count));
		Assert.Contains("See all 10 matching communities", cut.Markup);
	}

	[Fact]
	public void Finder_says_so_when_nothing_is_listed()
	{
		var cut = RenderComponent<CommunityFinder>();

		cut.WaitForAssertion(() => Assert.Contains("No communities are listed yet", cut.Markup));
	}

	[Theory]
	[InlineData("Lincoln Middle PTA", "LM")]
	[InlineData("Troop 7", "T7")]
	[InlineData("Westfield", "WE")]
	[InlineData("— Riverside Council", "RC")]
	public void Initials_come_from_the_first_two_words(string name, string expected) =>
		Assert.Equal(expected, CommunityFinder.Initials(name));

	[Fact]
	public void Badge_color_is_stable_for_a_name() =>
		Assert.Equal(CommunityFinder.BadgeColors("Lincoln Middle PTA"), CommunityFinder.BadgeColors("Lincoln Middle PTA"));

	// ---- Whole page ----------------------------------------------------------

	[Fact]
	public void Anonymous_visitors_see_the_login_prompt()
	{
		var cut = RenderComponent<PortalHome>();

		Assert.Contains("Where your community", cut.Markup);
		Assert.Contains("Log in or create an account", cut.Markup);
	}

	[Fact]
	public void Signed_in_users_are_not_asked_to_log_in()
	{
		_auth.SetAuthorized("parent@example.com");

		var cut = RenderComponent<PortalHome>();

		Assert.DoesNotContain("Log in or create an account", cut.Markup);
	}

	[Fact]
	public void The_menu_can_jump_to_each_home_section()
	{
		var cut = RenderComponent<PortalHome>();

		foreach (var (href, _) in WebApp.Components.Layout.TopNavBar.HomeSections)
			Assert.NotNull(cut.Find($"section#{href.Split('#')[1]}"));
	}

	[Fact]
	public void How_it_works_explains_what_the_platform_does_before_getting_started()
	{
		var cut = RenderComponent<PortalHome>();

		var section = cut.Find("section#how-it-works");
		var pillars = section.QuerySelectorAll(".pillars h3").Select(h => h.TextContent).ToList();
		Assert.Equal(["Set up how your group works", "Track what's due", "Keep everyone in the loop", "Pass it on"], pillars);
		// The model: a kind of group, the group, and a website if it wants one.
		var fit = section.QuerySelectorAll(".fit-card h3").Select(h => h.TextContent).ToList();
		Assert.Equal(["A kind of group", "Your group", "Its own website"], fit);
		Assert.Contains(section.QuerySelectorAll(".sub-head"), h => h.TextContent.Contains("Getting started"));
		// Getting started follows the same order: kind, group, then website.
		var steps = section.QuerySelectorAll(".step-card h3").Select(h => h.TextContent).TakeLast(3).ToList();
		Assert.Equal(["Find your kind of group", "Find your group", "Join in, or talk to us"], steps);
		Assert.NotNull(section.QuerySelector("a[href='/organizations#talk-to-us']"));
		Assert.Contains("oakstreetcivic.org", section.TextContent);
		Assert.Contains("Step 1", section.TextContent);
	}

	[Fact]
	public void Page_has_the_required_calls_to_action()
	{
		var cut = RenderComponent<PortalHome>();

		Assert.Contains("href=\"/unit-sites\"", cut.Markup);
		Assert.Contains("href=\"/portal-tools\"", cut.Markup);
		Assert.Contains("href=\"/login\"", cut.Markup);
	}

	[Fact]
	public void Unbuilt_organizer_features_are_marked_coming_soon()
	{
		var cut = RenderComponent<PortalHome>();

		Assert.True(cut.FindAll(".soon").Count >= 6);
		Assert.Contains("Examples only", cut.Markup);
	}

	// ---- Businesses (md/GroupsAndBusinesses.md section 4) --------------------

	private void BusinessType(string status, bool shown = true)
	{
		var shop = _db.AddOrganizationType("Auto repair shop", "Shop");
		using var db = _db.CreateContext();
		var type = db.OrganizationTypes.Find(shop.TypeId)!;
		type.Kind = OrganizationKind.Business;
		type.Status = status;
		type.IsVisible = shown;
		db.SaveChanges();
	}

	[Theory]
	[InlineData(ReleaseStatus.Concept, true)]
	[InlineData(ReleaseStatus.InDevelopment, true)]
	[InlineData(ReleaseStatus.Available, false)]
	public void Businesses_stay_off_the_front_page_until_one_is_ready(string status, bool shown)
	{
		_db.AddOrganizationType("PTA");
		BusinessType(status, shown);

		var cut = RenderComponent<PortalHome>();

		Assert.Contains("Where your community", cut.Markup);
		Assert.DoesNotContain("Local businesses", cut.Markup);
		Assert.Empty(cut.FindAll(".chips-business"));
	}

	[Fact]
	public void A_ready_business_type_brings_the_business_wording()
	{
		_db.AddOrganizationType("PTA");
		BusinessType(ReleaseStatus.Preview);

		var cut = RenderComponent<PortalHome>();

		Assert.Contains("and local businesses.", cut.Markup);
		Assert.Contains("Find a group or business", cut.Markup);
		Assert.Contains("Local businesses", cut.Markup);
		Assert.Contains("Free.", cut.Markup);
		// The kinds of group come from the shown types, businesses in their own row.
		Assert.Contains("PTA", cut.Find(".chips:not(.chips-business)").TextContent);
		Assert.Contains("Auto repair shop", cut.Find(".chips-business").TextContent);
	}
}
