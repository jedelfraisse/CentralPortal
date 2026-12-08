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
	public void A_parent_groups_row_counts_communities_and_websites_and_names_its_organization()
	{
		var division = new Site { Id = Guid.NewGuid(), SiteName = "VBCCPTA", SiteType = SiteType.Organization, SiteStatus = SiteStatus.Active };
		var orgId = Guid.NewGuid();

		var cut = RenderComponent<SiteRow>(p => p
			.Add(x => x.Item, new SiteListItem(division, orgId, "Virginia Beach City Council of PTAs", false, null, 2, "Council"))
			.Add(x => x.Members, 78));

		Assert.Contains("78 communities", cut.Markup);
		Assert.Contains("2 with websites", cut.Markup);
		Assert.Contains($"/globaladmin/organizations/list/{orgId}", cut.Markup);
		Assert.Contains("Council", cut.Find(".badge.border").TextContent);
	}

	// Retired groups keep their record but stay out of the way until asked for.
	[Fact]
	public async Task Retired_groups_are_hidden_unless_asked_for()
	{
		var pta = _db.AddOrganizationType("PTA");
		var gone = _db.AddOrganization("Arrowhead Elementary PTA", pta);
		_db.AddOrganization("Bayside Middle PTA", pta);
		Assert.True((await Services.GetRequiredService<OrganizationService>().RetireOrganizationAsync(gone.Id, "School closed")).Success);

		var cut = RenderComponent<OrganizationsList>();
		cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);

		cut.Find("#showRetired").Change(true);

		Assert.Equal(2, cut.FindAll("tbody tr").Count);
		Assert.Contains("Retired", cut.FindAll("tbody tr").Single(r => r.TextContent.Contains("Arrowhead")).TextContent);
	}

	// Each Organization Type links to its groups: ?type= opens the list filtered.
	[Fact]
	public void Type_in_the_address_filters_the_list()
	{
		var pta = _db.AddOrganizationType("PTA");
		var scouts = _db.AddOrganizationType("Scouts", "Troop");
		_db.AddOrganization("Arrowhead Elementary PTA", pta);
		_db.AddOrganization("Troop 12", scouts);

		var nav = Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>();
		nav.NavigateTo($"/globaladmin/organizations/list?type={scouts.TypeId}");
		var cut = RenderComponent<OrganizationsList>();
		cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);

		Assert.Contains("Troop 12", cut.Find("tbody tr").TextContent);
	}

	// Outreach: our own pipeline, saved per group; the list can show just
	// the follow-ups that are due.
	[Fact]
	public async Task Outreach_is_saved_and_due_follow_ups_can_be_listed()
	{
		var pta = _db.AddOrganizationType("PTA");
		var due = _db.AddOrganization("Arrowhead Elementary PTA", pta);
		var later = _db.AddOrganization("Bayside Middle PTA", pta);
		_db.AddOrganization("Cooke Elementary PTA", pta);
		var service = Services.GetRequiredService<OrganizationService>();
		var today = DateOnly.FromDateTime(DateTime.Today);

		Assert.True((await service.SaveOutreachAsync(due.Id, new(OutreachStage.Contacted, today, " Called the president. "))).Success);
		await service.SaveOutreachAsync(later.Id, new(OutreachStage.Prospect, today.AddDays(14), null));

		var saved = await service.GetOutreachAsync(due.Id);
		Assert.Equal(new OrganizationService.Outreach(OutreachStage.Contacted, today, "Called the president."), saved);

		var cut = RenderComponent<OrganizationsList>();
		cut.WaitForState(() => cut.FindAll("tbody tr").Count == 3);
		cut.Find("select[aria-label='Filter by outreach']").Change("Due");

		var row = Assert.Single(cut.FindAll("tbody tr"));
		Assert.Contains("Arrowhead", row.TextContent);
		Assert.Contains("Contacted", row.TextContent);
	}
}
