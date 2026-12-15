using Microsoft.EntityFrameworkCore;
using SiteEngine.Data;

namespace SiteEngine.Identity;

// Which of a group's role assignments count right now (md/Roles.md "Cycles").
// Assignments are one row per Operational Cycle. For each group, the cycle
// that counts is the latest one that has started and has anyone in it: so
// last year's roles keep counting until the group starts the new year (on
// its Roles tab), and nobody is locked out on the first day of a cycle.
// Rows set up ahead in a cycle that hasn't started don't count yet. Rows
// with no cycle (a type without cycles) always count.
public static class RoleTerms
{
	// Each group's counting cycle; a group missing here has none.
	public static async Task<Dictionary<Guid, Guid>> CountingCyclesAsync(
		AppDbContext db, IReadOnlyCollection<Guid> organizationIds, DateTimeOffset now, CancellationToken ct = default)
	{
		// Dates compared in memory: SQLite (tests) can't compare DateTimeOffset.
		var cycles = await db.OrganizationRoles
			.Where(r => organizationIds.Contains(r.OrganizationId) && r.OperationalCycleId != null)
			.Select(r => new { r.OrganizationId, CycleId = r.OperationalCycleId!.Value, r.OperationalCycle!.StartDate })
			.Distinct()
			.ToListAsync(ct);

		return cycles
			.Where(c => c.StartDate <= now)
			.GroupBy(c => c.OrganizationId)
			.ToDictionary(g => g.Key, g => g.OrderByDescending(c => c.StartDate).First().CycleId);
	}

	public static bool Counts(Guid organizationId, Guid? cycleId, IReadOnlyDictionary<Guid, Guid> counting) =>
		cycleId is null || (counting.TryGetValue(organizationId, out var current) && current == cycleId);
}
