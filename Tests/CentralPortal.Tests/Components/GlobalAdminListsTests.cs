using Bunit;
using CentralPortal.Tests.Support;
using Microsoft.Extensions.DependencyInjection;
using SiteEngine.Entities;
using SiteEngine.Enums;
using WebApp.Components.PortalPages.GlobalAdmin;
using WebApp.Services;

namespace CentralPortal.Tests.Components;

// Global Admin's Organizations and Sites lists: find things quickly, add only
// when asked, and open one Division's sites without opening them all.
public class GlobalAdminListsTests : Bunit.TestContext, IDisposable
{
	private readonly TestDb _db = new();

	public GlobalAdminListsTests()
	{
		Services.AddSingleton(_db.Factory);
		Services.AddSingleton<OrganizationService>();
		Services.AddSingleton<TerminologyService>();
	}

	void IDisposable.Dispose()
	{
		Dispose();
		_db.Dispose();
	}

	[Fact]
	public void Add_form_stays_hidden_until_asked_for()
	{
		_db.AddOrganizationType("PTA");

		var cut = RenderComponent<OrganizationsList>();
		Assert.DoesNotContain("card-title\">Add Organization", cut.Markup);

		cut.FindAll("button").Single(b => b.TextContent.Contains("+ Add Organization")).Click();

		Assert.Contains("Add Organization", cut.Find(".card-title").TextContent);
	}

	[Fact]
	public void Search_narrows_the_list()
	{
		var pta = _db.AddOrganizationType("PTA");
		_db.AddOrganization("Arrowhead Elementary PTA", pta, identifier: "00014553");
		_db.AddOrganization("Bayside Middle PTA", pta, identifier: "00014600");

		var cut = RenderComponent<OrganizationsList>();
		cut.WaitForState(() => cut.FindAll("tbody tr").Count == 2);

		cut.Find("input[type=search]").Input("14553");

		var row = Assert.Single(cut.FindAll("tbody tr"));
		Assert.Contains("Arrowhead", row.TextContent);
	}

	[Fact]
	public void Division_row_counts_communities_and_can_open_its_sites()
	{
		var division = new Site { SiteName = "VBCCPTA", SiteType = SiteType.Division, SiteStatus = SiteStatus.Active };
		division.ChildSites.Add(new Site { SiteName = "Luxford" });
		division.ChildSites.Add(new Site { SiteName = "Bayside" });
		var toggled = false;

		var cut = RenderComponent<DivisionRow>(p => p
			.Add(x => x.Division, division)
			.Add(x => x.Members, 78)
			.Add(x => x.OnToggleSites, () => toggled = true));

		Assert.Contains("78 Local Units", cut.Markup);
		cut.Find("button.btn-link").Click();
		Assert.True(toggled);
	}
}
