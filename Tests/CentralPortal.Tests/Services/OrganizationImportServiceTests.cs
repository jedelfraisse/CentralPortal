using CentralPortal.Tests.Support;
using SiteEngine.Entities;
using SiteEngine.Enums;
using WebApp.Services;

namespace CentralPortal.Tests.Services;

public class OrganizationImportServiceTests : IDisposable
{
	private readonly TestDb _db = new();
	private readonly OrganizationImportService _service;
	private readonly int _typeId;
	private readonly Guid _councilLevel, _unitLevel, _councilId;

	// Copied from PTA's "Find a PTA" results (tab-separated).
	private const string FindAPta =
		"PTA ID\tPTA\tAddress\tCity\tZIP Code\tJoin URL\n" +
		"00014533\tAlanton Elementary School PTA\t1441 Stephens Rd\tVirginia Beach\t23454-1528\t\n" +
		"00014540\tBayside Middle School PTA\t965 Newtown Rd\tVirginia Beach\t23462-1338\thttps://baysidems.memberhub.com/store\n" +
		"00014543\tBayside High School PTSA\t4960 Haygood Rd\tVirginia Beach\t23455-5236\t \n";

	public OrganizationImportServiceTests()
	{
		_service = new OrganizationImportService(_db.Factory);
		var pta = _db.AddOrganizationType("PTA", "Division");
		_typeId = pta.TypeId;
		_councilLevel = pta.LevelId;
		using var db = _db.CreateContext();
		var type = db.OrganizationTypes.Find(_typeId)!;
		type.IdentifierRequirement = IdentifierRequirement.Optional;
		type.IdentifierLabel = "PTA ID";
		var unit = new OrganizationLevel { OrganizationTypeId = _typeId, Name = "Local Unit", Rank = 2, IsSiteEligible = true };
		db.OrganizationLevels.Add(unit);
		db.SaveChanges();
		_unitLevel = unit.Id;
		_councilId = _db.AddOrganization("Virginia Beach City Council PTA", pta).Id;
	}

	public void Dispose() => _db.Dispose();

	private ImportOptions Options(bool joinAsWebsite = true) =>
		new(_typeId, _unitLevel, _councilId, "VA", OrganizationVisibility.Public, joinAsWebsite);

	[Fact]
	public void Find_a_pta_rows_parse_with_a_full_address()
	{
		var (rows, error) = OrganizationImportService.Parse(FindAPta, "VA");

		Assert.Null(error);
		Assert.Equal(3, rows.Count);
		Assert.Equal(("00014533", "Alanton Elementary School PTA", "1441 Stephens Rd, Virginia Beach, VA 23454-1528"),
			(rows[0].Identifier, rows[0].Name, rows[0].Address));
		Assert.Equal("https://baysidems.memberhub.com/store", rows[1].JoinUrl);
		Assert.Null(rows[2].JoinUrl);
	}

	[Fact]
	public void Csv_with_quotes_and_repeated_headers_parses()
	{
		var csv = "Name,Address,City,State\n\"Troop 123, Tidewater\",\"1 Main St\",Norfolk,VA\nName,Address,City,State\nTroop 7,,Norfolk,VA\n";

		var (rows, error) = OrganizationImportService.Parse(csv, null);

		Assert.Null(error);
		Assert.Equal(["Troop 123, Tidewater", "Troop 7"], rows.Select(r => r.Name));
		Assert.Equal("Norfolk, VA", rows[1].Address);
	}

	[Fact]
	public void A_header_row_is_required() =>
		Assert.NotNull(OrganizationImportService.Parse("00014533\tAlanton\t1441 Stephens Rd", "VA").Error);

	[Fact]
	public async Task Import_adds_them_under_the_council_and_running_again_changes_nothing()
	{
		var first = await _service.ApplyAsync(FindAPta, Options());
		var again = await _service.PlanAsync(FindAPta, Options());

		Assert.Equal((3, 0), (first.Created, first.Updated));
		Assert.All(again.Rows, r => Assert.Equal(ImportAction.Unchanged, r.Action));

		using var db = _db.CreateContext();
		var bayside = db.Organizations.Single(o => o.IdentifierValue == "00014540");
		Assert.Equal(_councilId, bayside.ParentOrganizationId);
		Assert.Equal(_unitLevel, bayside.OrganizationLevelId);
		Assert.Equal("965 Newtown Rd, Virginia Beach, VA 23462-1338", bayside.Address);
		Assert.Equal("https://baysidems.memberhub.com/store", bayside.JoinUrl);
		Assert.Equal("https://baysidems.memberhub.com/store", bayside.ExternalUrl);
		Assert.Null(db.Organizations.Single(o => o.IdentifierValue == "00014533").ExternalUrl);
	}

	[Fact]
	public async Task The_join_link_stays_only_a_join_link_when_asked()
	{
		await _service.ApplyAsync(FindAPta, Options(joinAsWebsite: false));

		using var db = _db.CreateContext();
		Assert.Null(db.Organizations.Single(o => o.IdentifierValue == "00014540").ExternalUrl);
	}

	[Fact]
	public async Task A_community_added_by_hand_is_matched_by_name_and_only_its_blanks_are_filled()
	{
		var existing = _db.AddOrganization("Bayside Middle", (_typeId, _unitLevel));
		using (var db = _db.CreateContext())
		{
			db.Organizations.Find(existing.Id)!.Address = "Our own address";
			db.SaveChanges();
		}

		var plan = await _service.PlanAsync(FindAPta, Options());
		var row = plan.Rows.Single(r => r.Row.Identifier == "00014540");
		await _service.ApplyAsync(FindAPta, Options());

		Assert.Equal((ImportAction.Update, existing.Id), (row.Action, row.ExistingId));
		using var check = _db.CreateContext();
		var org = check.Organizations.Single(o => o.Id == existing.Id);
		Assert.Equal(("Bayside Middle", "00014540", "Our own address"), (org.Name, org.IdentifierValue, org.Address));
		Assert.Equal(_councilId, org.ParentOrganizationId);
		Assert.Equal(4, check.Organizations.Count()); // council + 3, no duplicate Bayside
	}

	[Fact]
	public async Task Bad_rows_are_skipped_with_a_reason()
	{
		var text = "PTA ID\tPTA\tJoin URL\n1\tGood PTA\tnot-a-link\n1\tSame ID PTA\t\n2\t\t\n";

		var plan = await _service.PlanAsync(text, Options());

		Assert.Equal(ImportAction.Create, plan.Rows[0].Action);
		Assert.Contains("Join link", plan.Rows[0].Note);
		Assert.Null(plan.Rows[0].Row.JoinUrl);
		Assert.Equal(ImportAction.Error, plan.Rows[1].Action);
		Assert.Equal(ImportAction.Error, plan.Rows[2].Action);
	}

	[Fact]
	public async Task A_type_without_ids_says_to_turn_them_on()
	{
		var boosters = _db.AddOrganizationType("Booster Club", "Club");

		var plan = await _service.PlanAsync(FindAPta, new(boosters.TypeId, boosters.LevelId, null, "VA", OrganizationVisibility.Public));

		Assert.Contains("Organization ID", plan.Error);
	}
}
