using Bunit;
using CentralPortal.Tests.Support;
using Microsoft.Extensions.DependencyInjection;
using SiteEngine.Enums;
using WebApp.Components.PortalPages.Communities;
using WebApp.Services;
using Directory = WebApp.Components.PortalPages.UnitSites.Index;
using Tools = WebApp.Components.PortalPages.Tools.Index;

namespace CentralPortal.Tests.Components;

// The supporting portal pages restyled to match the home page: each opens
// with the navy header band and keeps its real content.
public class PortalPagesTests : Bunit.TestContext, IDisposable
{
	private readonly TestDb _db = new();

	public PortalPagesTests()
	{
		Services.AddSingleton(_db.Factory);
		Services.AddSingleton<OrganizationService>();
		Services.AddSingleton<DashboardService>();
	}

	void IDisposable.Dispose()
	{
		Dispose();
		_db.Dispose();
	}

	[Fact]
	public void Tools_page_lists_planned_tools()
	{
		var cut = RenderComponent<Tools>();

		Assert.NotNull(cut.Find(".cp-hero"));
		Assert.Contains("GiveBacks Membership Import Tool", cut.Markup);
		Assert.Equal(cut.FindAll(".cp-card").Count, cut.FindAll(".cp-tag--soon").Count);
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
}
