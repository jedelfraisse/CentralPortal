using Microsoft.EntityFrameworkCore;
using SiteEngine.Data;
using SiteEngine.Enums;
using SiteEngine.Identity;

namespace WebApp.Services;

// Read-only lookup of a person's current membership in an organization
// site's Organization: a Member assignment in the cycle that counts now
// (RoleTerms), or an ongoing one. It does not create membership; that comes
// with membership records and the GiveBacks Membership Import Tool
// (md/LaunchFocus.md "Foundation" #2). This is what lets the sign-in flow
// recognize an existing member.
public class MembershipLookupService(IDbContextFactory<AppDbContext> dbFactory, TimeProvider? clock = null)
{
	private readonly IDbContextFactory<AppDbContext> _dbFactory = dbFactory;
	private readonly TimeProvider _clock = clock ?? TimeProvider.System;

	public async Task<OrganizationRole?> FindCurrentMembershipAsync(
		Guid siteId,
		Guid siteUserId,
		CancellationToken cancellationToken = default)
	{
		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

		var rows = await db.OrganizationRoles
			.Include(r => r.CustomRole)
			.Where(r =>
				r.Organization.SiteId == siteId &&
				r.SiteUserId == siteUserId &&
				(r.Role == SiteRole.Member || (r.CustomRole != null && r.CustomRole.Name == "Member")))
			.ToListAsync(cancellationToken);
		if (rows.Count == 0)
			return null;

		var counting = await RoleTerms.CountingCyclesAsync(db, rows.Select(r => r.OrganizationId).Distinct().ToList(), _clock.GetUtcNow(), cancellationToken);
		return rows.FirstOrDefault(r => RoleTerms.Counts(r.OrganizationId, r.OperationalCycleId, counting));
	}
}
