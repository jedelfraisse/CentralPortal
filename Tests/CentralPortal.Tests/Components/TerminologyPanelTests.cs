using Bunit;
using CentralPortal.Tests.Support;
using Microsoft.Extensions.DependencyInjection;
using SiteEngine.Enums;
using WebApp.Components.PortalPages.GlobalAdmin;
using WebApp.Services;

namespace CentralPortal.Tests.Components;

// Global Admin → Organization Types → Terminology tab.
public class TerminologyPanelTests : Bunit.TestContext, IDisposable
{
	private readonly TestDb _db = new();

	public TerminologyPanelTests()
	{
		Services.AddSingleton(_db.Factory);
		Services.AddSingleton<TerminologyService>();
	}

	void IDisposable.Dispose()
	{
		Dispose();
		_db.Dispose();
	}

	[Fact]
	public async Task Admin_names_the_troop_id_and_the_member_id()
	{
		var scouts = _db.AddOrganizationType("Scouts", "Troop");
		using (var db = _db.CreateContext())
		{
			db.OrganizationTypes.Find(scouts.TypeId)!.IdentifierRequirement = IdentifierRequirement.Optional;
			db.SaveChanges();
		}
		var cut = RenderComponent<TerminologyPanel>(p => p.Add(x => x.OrganizationTypeId, scouts.TypeId));

		cut.Find("input[aria-label='ID name for Troop']").Change("Troop Number");
		cut.Find("#term-member-id").Change(IdentifierRequirement.Optional.ToString());
		cut.Find("#term-member-label").Change("BSA Member ID");
		cut.FindAll("button").Single(b => b.TextContent == "Save").Click();

		cut.WaitForAssertion(() => Assert.Contains("Saved.", cut.Markup));
		var saved = (await new TerminologyService(_db.Factory).GetAsync(scouts.TypeId))!;
		Assert.Equal("Troop Number", saved.IdentifierLabelFor(scouts.LevelId));
		Assert.Equal("BSA Member ID", saved.MemberIdentifierLabel);
	}

	[Fact]
	public void Id_names_are_hidden_when_the_type_uses_no_ids()
	{
		var pta = _db.AddOrganizationType("Booster Club", "Club");

		var cut = RenderComponent<TerminologyPanel>(p => p.Add(x => x.OrganizationTypeId, pta.TypeId));

		Assert.Empty(cut.FindAll("input[aria-label='ID name for Club']"));
		Assert.Contains("doesn't use group IDs", cut.Markup);
	}
}
