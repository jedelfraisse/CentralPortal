using CentralPortal.Tests.Support;
using EventHub;
using Microsoft.EntityFrameworkCore;
using SiteEngine;
using SiteEngine.Entities;
using SiteEngine.Enums;
using SiteEngine.Tools;
using WebApp.Services;

namespace CentralPortal.Tests.Services;

// Roles by Operational Cycle (md/Roles.md "Cycles"): one row per cycle,
// cycles that repeat make themselves, last cycle's roles count until the
// group starts the new one, and ongoing roles (a Principal) never lapse.
public class CycleTests : IDisposable
{
	private sealed class FixedClock(DateTimeOffset now) : TimeProvider
	{
		public DateTimeOffset Now { get; set; } = now;
		public override DateTimeOffset GetUtcNow() => Now;
	}

	private readonly TestDb _db = new();
	private readonly FixedClock _clock = new(new DateTimeOffset(2026, 12, 15, 12, 0, 0, TimeSpan.Zero));
	private readonly CycleService _cycles;
	private readonly RoleService _roles;
	private readonly SiteRoleResolver _resolver;
	private readonly int _typeId;
	private readonly Guid _org;

	public CycleTests()
	{
		_cycles = new CycleService(_db.Factory, _clock);
		_roles = new RoleService(_db.Factory, new ToolRegistry([new EventHubManifest()]), _cycles, _clock);
		_resolver = new SiteRoleResolver(_db.Factory, _clock);
		var type = _db.AddOrganizationType("PTA");
		_typeId = type.TypeId;
		using (var db = _db.CreateContext())
		{
			var t = db.OrganizationTypes.Single(x => x.Id == _typeId);
			(t.CycleRepeatsYearly, t.CycleName, t.CycleStartMonth, t.CycleStartDay) = (true, "School Year", 7, 1);
			db.SaveChanges();
		}
		_org = _db.AddOrganization("Luxford PTA", type).Id;
	}

	public void Dispose() => _db.Dispose();

	private static OrganizationType Type(int month, int day, CycleLabelStyle style) =>
		new() { CycleRepeatsYearly = true, CycleStartMonth = month, CycleStartDay = day, CycleLabelStyle = style };

	[Fact]
	public void Yearly_cycles_get_their_dates_and_labels()
	{
		var school = CycleSchedule.Containing(Type(7, 1, CycleLabelStyle.YearSpan), new DateTimeOffset(2026, 12, 15, 0, 0, 0, TimeSpan.Zero));
		Assert.Equal(("2026-2027", new DateTime(2026, 7, 1), new DateTime(2027, 6, 30)), (school.Label, school.Start.Date, school.End.Date));

		Assert.Equal("2025-2026", CycleSchedule.Containing(Type(7, 1, CycleLabelStyle.YearSpan), new DateTimeOffset(2026, 6, 30, 23, 0, 0, TimeSpan.Zero)).Label);
		Assert.Equal("2027", CycleSchedule.For(Type(1, 1, CycleLabelStyle.StartYear), 2027).Label);
		Assert.Equal("FY2027", CycleSchedule.For(Type(10, 1, CycleLabelStyle.FiscalYear), 2026).Label);
		Assert.Equal(new DateTime(2027, 2, 28), CycleSchedule.For(Type(2, 29, CycleLabelStyle.StartYear), 2027).Start.Date);
	}

	[Fact]
	public async Task Repeating_types_get_this_cycle_and_the_next_made_once()
	{
		Assert.Equal(2, await _cycles.EnsureRepeatingCyclesAsync());
		Assert.Equal(0, await _cycles.EnsureRepeatingCyclesAsync());

		var group = await _cycles.ForOrganizationAsync(_org);
		Assert.Equal(["2026-2027", "2027-2028"], group.All.Select(c => c.Label));
		Assert.Equal("2026-2027", group.Running!.Label);
		Assert.Equal("2027-2028", group.Next!.Label);
		Assert.Null(group.Counting);
	}

	[Fact]
	public async Task A_new_role_goes_in_the_cycle_that_counts_and_the_new_cycle_starts_only_when_asked()
	{
		var lastYear = _db.AddCycle(_typeId, 2025);
		_db.AddUser("president@example.com");
		_db.AddUser("treasurer@example.com");
		var president = _db.AddUser("president2@example.com");

		// Last year's board, then July passes without the group starting the new year.
		await _roles.AssignAsync(_org, "president@example.com", new(SiteRole.SiteAdmin, null, null), new(false, lastYear));
		await _roles.AssignAsync(_org, "treasurer@example.com", new(SiteRole.Officer, null, null), new(false, lastYear));
		var group = await _cycles.ForOrganizationAsync(_org);
		Assert.True(group.NeedsNewCycle);
		Assert.Equal("2025-2026", group.Counting!.Label);

		// Adding someone now goes into last year's cycle, so no one is locked out.
		await _roles.AssignAsync(_org, "president2@example.com", new(SiteRole.Officer, null, null));
		Assert.Equal(SiteRole.Officer, await _resolver.ResolveForOrganizationAsync(president, _org));
		Assert.True((await _cycles.ForOrganizationAsync(_org)).NeedsNewCycle);

		// The group starts 2026-2027 carrying only the first president.
		var view = await _roles.GetOrganizationRolesAsync(_org);
		var keep = view!.Holders.Where(h => h.Email == "president@example.com").Select(h => h.AssignmentId).ToList();
		Assert.True((await _roles.StartCycleAsync(_org, group.Running!.Id, keep)).Success);

		view = await _roles.GetOrganizationRolesAsync(_org);
		Assert.False(view!.Cycles.NeedsNewCycle);
		Assert.Equal(["president@example.com"], view.Holders.Where(h => h.Counts).Select(h => h.Email));
		Assert.Equal(SiteRole.Viewer, await _resolver.ResolveForOrganizationAsync(president, _org));
	}

	[Fact]
	public async Task Starting_a_cycle_with_no_one_is_refused()
	{
		var lastYear = _db.AddCycle(_typeId, 2025);
		_db.AddUser("p@example.com");
		await _roles.AssignAsync(_org, "p@example.com", new(SiteRole.SiteAdmin, null, null), new(false, lastYear));
		var running = (await _cycles.ForOrganizationAsync(_org)).Running!.Id;

		Assert.False((await _roles.StartCycleAsync(_org, running, [])).Success);
	}

	[Fact]
	public async Task Ongoing_roles_never_lapse_and_a_role_can_default_to_ongoing()
	{
		var principalRole = (await _roles.SaveTypeRoleAsync(_typeId, null, new("Principal", null, SiteRole.Officer, [], IsOngoing: true))).Id!.Value;
		var principal = _db.AddUser("principal@example.com");
		_db.AddUser("p@example.com");
		var lastYear = _db.AddCycle(_typeId, 2025);

		await _roles.AssignAsync(_org, "principal@example.com", new(null, principalRole, null), new(true));
		await _roles.AssignAsync(_org, "p@example.com", new(SiteRole.SiteAdmin, null, null), new(false, lastYear));
		var running = (await _cycles.ForOrganizationAsync(_org)).Running!.Id;
		var keep = (await _roles.GetOrganizationRolesAsync(_org))!.Holders.Where(h => h.Email == "p@example.com").Select(h => h.AssignmentId).ToList();
		await _roles.StartCycleAsync(_org, running, keep);

		Assert.Equal(SiteRole.Officer, await _resolver.ResolveForOrganizationAsync(principal, _org));
		var holder = (await _roles.GetOrganizationRolesAsync(_org))!.Holders.Single(h => h.Email == "principal@example.com");
		Assert.Equal(("Ongoing", true), (holder.CycleLabel, holder.Counts));
		Assert.True(Assert.Single(await _roles.GetTypeRolesAsync(_typeId)).IsOngoing);
	}

	[Fact]
	public async Task Next_years_roles_can_be_set_up_early_and_count_once_it_starts()
	{
		var group = await _cycles.ForOrganizationAsync(_org);
		var user = _db.AddUser("incoming@example.com");
		_db.AddUser("current@example.com");
		await _roles.AssignAsync(_org, "current@example.com", new(SiteRole.SiteAdmin, null, null));
		await _roles.AssignAsync(_org, "incoming@example.com", new(SiteRole.SiteAdmin, null, null), new(false, group.Next!.Id));

		Assert.Equal(SiteRole.Viewer, await _resolver.ResolveForOrganizationAsync(user, _org));

		_clock.Now = new DateTimeOffset(2027, 7, 2, 0, 0, 0, TimeSpan.Zero);
		Assert.Equal(SiteRole.SiteAdmin, await _resolver.ResolveForOrganizationAsync(user, _org));
	}

	[Fact]
	public async Task Other_kinds_of_cycle_are_not_role_cycles()
	{
		// A session running today, alongside the school year.
		Guid session;
		using (var db = _db.CreateContext())
		{
			var s = new OperationalCycle
			{
				OrganizationTypeId = _typeId, CycleTypeName = "Session", DisplayLabel = "Fall 2026",
				StartDate = new DateTimeOffset(2026, 9, 14, 0, 0, 0, TimeSpan.Zero), EndDate = new DateTimeOffset(2027, 1, 17, 0, 0, 0, TimeSpan.Zero),
			};
			db.OperationalCycles.Add(s);
			db.SaveChanges();
			session = s.Id;
		}
		_db.AddUser("p@example.com");

		var group = await _cycles.ForOrganizationAsync(_org);
		Assert.Equal("2026-2027", group.Running!.Label);
		Assert.DoesNotContain(group.All, c => c.Id == session);
		Assert.False((await _roles.AssignAsync(_org, "p@example.com", new(SiteRole.Member, null, null), new(false, session))).Success);
	}

	[Fact]
	public async Task A_cycle_someone_holds_a_role_in_cant_be_deleted()
	{
		var cycle = _db.AddCycle(_typeId, 2025);
		_db.GrantOrganizationRole(_db.AddUser(), _org, SiteRole.Member, cycle);
		Assert.False((await new OrganizationService(_db.Factory).DeleteCycleAsync(cycle)).Success);
	}

	[Fact]
	public async Task Cycle_settings_and_ongoing_roles_travel_with_the_type_package()
	{
		await _roles.SaveTypeRoleAsync(_typeId, null, new("Principal", null, SiteRole.Officer, [], IsOngoing: true));
		var exported = await new OrganizationTypePackageService(_db.Factory).ExportAsync(includeHidden: true);

		using var dev = new TestDb();
		dev.AddOrganizationType("PTA");
		await new OrganizationTypePackageService(dev.Factory).ApplyAsync(exported);
		await using var db = dev.CreateContext();
		var type = await db.OrganizationTypes.SingleAsync();
		Assert.Equal((true, "School Year", 7, 1), (type.CycleRepeatsYearly, type.CycleName, type.CycleStartMonth, type.CycleStartDay));
		Assert.True((await db.TypeRoles.SingleAsync()).IsOngoing);
	}
}
