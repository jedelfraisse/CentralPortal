using CentralPortal.Tests.Support;
using SiteEngine.Enums;
using WebApp.Services;

namespace CentralPortal.Tests.Services;

// Groups are retired, not deleted: the record and its history stay, its
// website comes down, it can be brought back, and nobody can add it again by
// mistake (by hand or by import). Permanent deletion is for legal requests.
public class RetireOrganizationTests : IDisposable
{
	private readonly TestDb _db = new();
	private readonly OrganizationService _service;

	public RetireOrganizationTests() => _service = new OrganizationService(_db.Factory);

	public void Dispose() => _db.Dispose();

	[Fact]
	public async Task Retiring_needs_a_reason_and_takes_the_website_down()
	{
		var pta = _db.AddOrganizationType("PTA");
		var org = _db.AddOrganization("Arrowhead Elementary PTA", pta, identifier: "00014553");
		var site = _db.AddSite("Arrowhead");
		using (var db = _db.CreateContext())
		{
			var o = db.Organizations.Single(x => x.Id == org.Id);
			o.SiteId = site.Id;
			var s = db.Sites.Single(x => x.Id == site.Id);
			s.SiteStatus = SiteStatus.Active;
			s.ShowInSearchEngines = true;
			db.SaveChanges();
		}

		Assert.False((await _service.RetireOrganizationAsync(org.Id, "  ")).Success);
		Assert.True((await _service.RetireOrganizationAsync(org.Id, "School closed")).Success);

		var retired = await _service.GetOrganizationAsync(org.Id);
		Assert.True(retired!.IsRetired);
		Assert.Equal("School closed", retired.RetiredReason);
		Assert.Equal(OrganizationVisibility.Archived, retired.Visibility);
		using var check = _db.CreateContext();
		var archived = check.Sites.Single(x => x.Id == site.Id);
		Assert.Equal(SiteStatus.Archived, archived.SiteStatus);
		Assert.False(archived.ShowInSearchEngines);
	}

	[Fact]
	public async Task A_retired_group_cannot_be_added_again_by_name_or_id()
	{
		var pta = _db.AddOrganizationType("PTA");
		var org = _db.AddOrganization("Arrowhead Elementary PTA", pta, identifier: "00014553");
		await _service.RetireOrganizationAsync(org.Id, "School closed");

		var byName = await _service.CreateOrganizationAsync("Arrowhead Elementary  PTA", pta.TypeId, pta.LevelId, null, null);
		var byId = await _service.CreateOrganizationAsync("Something Else PTA", pta.TypeId, pta.LevelId, null, null, identifierValue: "00014553");

		Assert.False(byName.Success);
		Assert.Contains("Bring it back", byName.Error);
		Assert.False(byId.Success);
	}

	[Fact]
	public async Task Imports_leave_a_retired_group_alone()
	{
		var pta = _db.AddOrganizationType("PTA");
		using (var db = _db.CreateContext())
		{
			db.OrganizationTypes.Find(pta.TypeId)!.IdentifierRequirement = IdentifierRequirement.Optional;
			db.SaveChanges();
		}
		var org = _db.AddOrganization("Alanton Elementary School PTA", pta, identifier: "00014533");
		await _service.RetireOrganizationAsync(org.Id, "Merged");

		var plan = await new OrganizationImportService(_db.Factory).PlanAsync(
			"PTA ID\tPTA\n00014533\tAlanton Elementary School PTA\n",
			new ImportOptions(pta.TypeId, pta.LevelId, null, "VA", OrganizationVisibility.Public));

		Assert.Null(plan.Error);
		var row = Assert.Single(plan.Rows);
		Assert.Equal(ImportAction.Error, row.Action);
		Assert.Contains("retired", row.Note);
	}

	[Fact]
	public async Task Bring_back_returns_it_unlisted_and_delete_needs_retiring_first()
	{
		var pta = _db.AddOrganizationType("PTA");
		var org = _db.AddOrganization("Arrowhead Elementary PTA", pta);

		Assert.False((await _service.DeleteOrganizationAsync(org.Id)).Success);

		await _service.RetireOrganizationAsync(org.Id, "Asked to leave");
		Assert.True((await _service.BringBackOrganizationAsync(org.Id)).Success);
		var back = await _service.GetOrganizationAsync(org.Id);
		Assert.False(back!.IsRetired);
		Assert.Equal(OrganizationVisibility.Private, back.Visibility);

		await _service.RetireOrganizationAsync(org.Id, "Data deletion request");
		Assert.True((await _service.DeleteOrganizationAsync(org.Id)).Success);
		Assert.Null(await _service.GetOrganizationAsync(org.Id));
	}
}
