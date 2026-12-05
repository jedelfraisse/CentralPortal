using Bunit;
using CentralPortal.Tests.Support;
using Microsoft.Extensions.DependencyInjection;
using SiteEngine.Enums;
using WebApp.Components.PortalPages.GlobalAdmin;
using WebApp.Services;
using Overview = WebApp.Components.PortalPages.GlobalAdmin.Index;

namespace CentralPortal.Tests.Components;

// The Global Admin overview: stat tiles from the database, plus one card per
// admin section so nothing in the menu is unreachable from the landing page.
public class GlobalAdminOverviewTests : Bunit.TestContext, IDisposable
{
	private readonly TestDb _db = new();

	public GlobalAdminOverviewTests()
	{
		Services.AddSingleton(_db.Factory);
		Services.AddSingleton<DashboardService>();
	}

	void IDisposable.Dispose()
	{
		Dispose();
		_db.Dispose();
	}

	[Fact]
	public void Shows_a_card_for_every_section_except_the_overview()
	{
		var cut = RenderComponent<Overview>();

		var cards = cut.FindAll("a.ga-overview-card");
		Assert.Equal(GlobalAdminLayout.Sections.Length - 1, cards.Count);
		foreach (var section in GlobalAdminLayout.Sections.Skip(1))
			Assert.Contains(cards, c => c.GetAttribute("href") == section.Href);
	}

	[Fact]
	public void Stat_tiles_count_divisions_and_units()
	{
		var division = _db.AddSite("Norfolk", SiteType.Division);
		_db.AddSite("Luxford ES", SiteType.LocalUnit, division.Id);
		_db.AddSite("Tallwood ES", SiteType.LocalUnit, division.Id);

		var cut = RenderComponent<Overview>();

		var stats = cut.FindAll(".ga-stat").Select(s => s.TextContent).ToList();
		Assert.Contains(stats, s => s.Contains("1") && s.Contains("Divisions"));
		Assert.Contains(stats, s => s.Contains("2") && s.Contains("Local Units"));
	}

	[Fact]
	public void Section_links_are_unique()
	{
		var hrefs = GlobalAdminLayout.Sections.Select(s => s.Href).ToList();
		Assert.Equal(hrefs.Count, hrefs.Distinct().Count());
	}
}
