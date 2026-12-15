using Microsoft.EntityFrameworkCore;
using SiteEngine;
using SiteEngine.Data;
using SiteEngine.Entities;
using SiteEngine.Identity;

namespace WebApp.Services;

// Operational Cycles for roles (md/Roles.md "Cycles"). A type whose cycles
// repeat yearly gets the running one and the next one made ahead of time, at
// startup and whenever a group's cycles are looked at, so nobody has to
// remember each July. Made ones match Copy from live by label, so dev and
// live don't end up with two of the same.
public class CycleService(IDbContextFactory<AppDbContext> dbFactory, TimeProvider clock)
{
	public sealed record CycleView(Guid Id, string Label, DateTimeOffset Start, DateTimeOffset End);

	// A group's cycles as roles see them: only its type's main kind (IsRoleCycle). Counting: the cycle whose roles
	// count now (RoleTerms). Running: the type's cycle for today. When they
	// differ, the group hasn't started the new cycle yet.
	public sealed record GroupCycles(string? CycleName, CycleView? Counting, CycleView? Running, CycleView? Next, List<CycleView> All)
	{
		public bool HasCycles => All.Count > 0;
		public bool NeedsNewCycle => Running is not null && Counting is not null && Running.Id != Counting.Id && Running.Start > Counting.Start;

		// Where a new assignment goes: the cycle that counts now, else today's.
		public CycleView? ForNewAssignments => Counting ?? Running;
	}

	// Makes the running and next yearly cycle for every type that repeats.
	// Returns how many were made.
	public async Task<int> EnsureRepeatingCyclesAsync(CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var types = await db.OrganizationTypes.Where(t => t.CycleRepeatsYearly).ToListAsync(ct);
		var made = 0;
		foreach (var type in types)
			made += await EnsureAsync(db, type, ct);
		await db.SaveChangesAsync(ct);
		return made;
	}

	private async Task<int> EnsureAsync(AppDbContext db, OrganizationType type, CancellationToken ct)
	{
		var now = clock.GetUtcNow();
		var running = CycleSchedule.Containing(type, now);
		var next = CycleSchedule.For(type, running.Start.Year + 1);
		var name = type.MainCycleName;
		var labels = (await db.OperationalCycles.Where(c => c.OrganizationTypeId == type.Id).Select(c => new { c.CycleTypeName, c.DisplayLabel }).ToListAsync(ct))
			.Where(c => type.IsRoleCycle(c.CycleTypeName)).Select(c => c.DisplayLabel).ToList();

		var made = 0;
		foreach (var cycle in new[] { running, next }.Where(c => !labels.Contains(c.Label)))
		{
			db.OperationalCycles.Add(new OperationalCycle
			{
				OrganizationTypeId = type.Id, CycleTypeName = name, DisplayLabel = cycle.Label,
				StartDate = cycle.Start, EndDate = cycle.End,
			});
			made++;
		}
		return made;
	}

	public sealed record RepeatSettings(bool RepeatsYearly, string? Name, int StartMonth, int StartDay, SiteEngine.Enums.CycleLabelStyle LabelStyle);

	public async Task<RepeatSettings?> GetRepeatAsync(int organizationTypeId, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		return await db.OrganizationTypes.Where(t => t.Id == organizationTypeId)
			.Select(t => new RepeatSettings(t.CycleRepeatsYearly, t.CycleName, t.CycleStartMonth, t.CycleStartDay, t.CycleLabelStyle))
			.FirstOrDefaultAsync(ct);
	}

	// Saves how a type's cycles repeat, then makes the running and next ones.
	public async Task<string?> SaveRepeatAsync(int organizationTypeId, RepeatSettings settings, CancellationToken ct = default)
	{
		if (settings.StartMonth is < 1 or > 12 || settings.StartDay < 1 || settings.StartDay > DateTime.DaysInMonth(2025, settings.StartMonth))
			return "Pick a real start date, e.g. July 1.";
		if (settings.RepeatsYearly && string.IsNullOrWhiteSpace(settings.Name))
			return "Give the cycle a name, e.g. School Year.";

		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var type = await db.OrganizationTypes.FirstOrDefaultAsync(t => t.Id == organizationTypeId, ct);
		if (type is null)
			return "Organization Type not found.";

		type.CycleRepeatsYearly = settings.RepeatsYearly;
		type.CycleName = string.IsNullOrWhiteSpace(settings.Name) ? null : settings.Name.Trim();
		type.CycleStartMonth = settings.StartMonth;
		type.CycleStartDay = settings.StartDay;
		type.CycleLabelStyle = settings.LabelStyle;
		if (type.CycleRepeatsYearly)
			await EnsureAsync(db, type, ct);
		await db.SaveChangesAsync(ct);
		return null;
	}

	public async Task<GroupCycles> ForOrganizationAsync(Guid organizationId, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var type = await db.Organizations.Where(o => o.Id == organizationId).Select(o => o.OrganizationType).FirstOrDefaultAsync(ct);
		if (type is null)
			return new GroupCycles(null, null, null, null, []);

		if (type.CycleRepeatsYearly && await EnsureAsync(db, type, ct) > 0)
			await db.SaveChangesAsync(ct);

		var now = clock.GetUtcNow();
		var all = (await db.OperationalCycles.AsNoTracking().Where(c => c.OrganizationTypeId == type.Id).ToListAsync(ct))
			.Where(c => type.IsRoleCycle(c.CycleTypeName))
			.OrderBy(c => c.StartDate)
			.Select(c => new CycleView(c.Id, c.DisplayLabel, c.StartDate, c.EndDate))
			.ToList();
		var counting = (await RoleTerms.CountingCyclesAsync(db, [organizationId], now, ct)).GetValueOrDefault(organizationId);

		// The running cycle: today's, or if none covers today, the latest started.
		var running = all.LastOrDefault(c => c.Start <= now && now <= c.End.AddDays(1)) ?? all.LastOrDefault(c => c.Start <= now);
		var next = all.FirstOrDefault(c => c.Start > now);

		return new GroupCycles(type.CycleName,
			all.FirstOrDefault(c => c.Id == counting), running, next, all);
	}
}
