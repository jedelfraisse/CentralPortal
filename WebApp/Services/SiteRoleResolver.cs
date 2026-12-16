using Microsoft.EntityFrameworkCore;
using SiteEngine.Data;
using SiteEngine.Enums;
using SiteEngine.Identity;

namespace WebApp.Services;

// Resolves which SiteRole an authenticated user should be treated as on a
// given site. Roles belong to Organizations (OrganizationRole), so a role "on
// a site" is a role in the site's Organization. A user can hold several roles
// in one Organization; the highest wins, since SiteRole's numeric order IS
// its privilege order. An authenticated user with no role at all still
// resolves to Viewer, never null: null stays reserved for "not
// authenticated," decided by the caller.
//
// The role on an organization site is the highest of:
//  - the user's own roles in that Organization;
//  - SiteAdmin, if an Administrative ParentAccessGrant names this
//    Organization as its child and the user is an admin (SiteAdmin) of the
//    grant's parent. Grants can name any two Organizations at any depth.
//    There is no implicit cascade: being an admin of a parent grants
//    nothing without a grant row, and access through a grant doesn't pass
//    on through another grant;
//  - SuperAdmin, for a Global Admin (PlatformRole). They run the platform
//    and support every group, so they get each site's admin pages without
//    being enrolled on each one. The account bar says "Global Admin", so
//    it's clear where the access comes from.
//
// On the Portal itself the role is the user's PlatformRole (Global Admin or
// Portal admin); a Portal admin's role stays on the Portal.
public class SiteRoleResolver(IDbContextFactory<AppDbContext> dbFactory, TimeProvider? clock = null)
{
	private readonly IDbContextFactory<AppDbContext> _dbFactory = dbFactory;
	private readonly TimeProvider _clock = clock ?? TimeProvider.System;

	public async Task<SiteRole> ResolveAsync(string identityUserId, Guid siteId, CancellationToken cancellationToken = default)
	{
		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

		var personId = await PersonIdAsync(db, identityUserId, cancellationToken);
		if (personId is null)
			return SiteRole.Viewer;

		var platformRole = await PlatformRoleAsync(db, personId.Value, cancellationToken);
		if (platformRole == SiteRole.SuperAdmin || siteId == SeedData.DefaultPortalSiteId)
			return platformRole;

		var organizationId = await db.Organizations
			.Where(o => o.SiteId == siteId)
			.Select(o => (Guid?)o.Id)
			.FirstOrDefaultAsync(cancellationToken);

		return organizationId is null
			? SiteRole.Viewer
			: await OrganizationRoleAsync(db, personId.Value, organizationId.Value, cancellationToken);
	}

	// The same rules for an Organization directly (it may have no website).
	public async Task<SiteRole> ResolveForOrganizationAsync(string identityUserId, Guid organizationId, CancellationToken cancellationToken = default)
	{
		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

		var personId = await PersonIdAsync(db, identityUserId, cancellationToken);
		if (personId is null)
			return SiteRole.Viewer;

		if (await PlatformRoleAsync(db, personId.Value, cancellationToken) == SiteRole.SuperAdmin)
			return SiteRole.SuperAdmin;

		return await OrganizationRoleAsync(db, personId.Value, organizationId, cancellationToken);
	}

	private static Task<Guid?> PersonIdAsync(AppDbContext db, string identityUserId, CancellationToken cancellationToken) =>
		db.People
			.Where(u => u.IdentityUserId == identityUserId)
			.Select(u => (Guid?)u.Id)
			.FirstOrDefaultAsync(cancellationToken);

	private static async Task<SiteRole> PlatformRoleAsync(AppDbContext db, Guid personId, CancellationToken cancellationToken)
	{
		var roles = await db.PlatformRoles
			.Where(r => r.PersonId == personId)
			.Select(r => r.Role)
			.ToListAsync(cancellationToken);
		return roles.Count > 0 ? roles.Max() : SiteRole.Viewer;
	}

	private async Task<SiteRole> OrganizationRoleAsync(AppDbContext db, Guid personId, Guid organizationId, CancellationToken cancellationToken)
	{
		// Organizations whose admins are admins here: this one's
		// Administrative grants.
		var grantingParents = db.ParentAccessGrants
			.Where(g => g.ChildOrganizationId == organizationId && g.AccessLevel == AccessLevel.Administrative)
			.Select(g => g.ParentOrganizationId);

		// An assignment's level is its own (Member, Officer, Admin) or its
		// role's: a premade role or one of the group's own (md/Roles.md).
		var roles = await db.OrganizationRoles
			.Where(r => r.PersonId == personId
				&& (r.OrganizationId == organizationId || grantingParents.Contains(r.OrganizationId)))
			.Select(r => new
			{
				r.OrganizationId,
				r.OperationalCycleId,
				Level = r.Role ?? (r.TypeRole != null ? (SiteRole?)r.TypeRole.AccessLevel
					: r.CustomRole != null ? (SiteRole?)r.CustomRole.AccessLevel : null),
			})
			.ToListAsync(cancellationToken);

		// Only each group's counting cycle (RoleTerms), and ongoing roles.
		var counting = await RoleTerms.CountingCyclesAsync(db, roles.Select(r => r.OrganizationId).Distinct().ToList(), _clock.GetUtcNow(), cancellationToken);
		var effective = roles
			.Where(r => r.Level is not null && RoleTerms.Counts(r.OrganizationId, r.OperationalCycleId, counting))
			.Where(r => r.OrganizationId == organizationId || r.Level >= SiteRole.SiteAdmin)
			.Select(r => r.OrganizationId == organizationId ? r.Level!.Value : SiteRole.SiteAdmin)
			.ToList();
		return effective.Count > 0 ? effective.Max() : SiteRole.Viewer;
	}

	// The actions (tools' permission keys) a person's roles in this
	// Organization give them, beyond what their access level brings. Only
	// the group's own assignments count: a parent's admins reach a child
	// through a grant as admins, not with their roles' actions.
	public async Task<IReadOnlySet<string>> ActionsInOrganizationAsync(string identityUserId, Guid organizationId, CancellationToken cancellationToken = default)
	{
		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

		var rows = await db.OrganizationRoles
			.Where(r => r.OrganizationId == organizationId && r.Person.IdentityUserId == identityUserId)
			.Select(r => new { r.OperationalCycleId, Actions = r.TypeRole != null ? r.TypeRole.Actions : r.CustomRole != null ? r.CustomRole.Actions : null })
			.ToListAsync(cancellationToken);
		var counting = await RoleTerms.CountingCyclesAsync(db, [organizationId], _clock.GetUtcNow(), cancellationToken);

		return rows
			.Where(r => RoleTerms.Counts(organizationId, r.OperationalCycleId, counting))
			.SelectMany(r => RoleActions.Parse(r.Actions))
			.ToHashSet(StringComparer.Ordinal);
	}

	// The roles (premade TypeRole or the group's own CustomRole Ids) the
	// person holds in the organization now, for things that name roles, like
	// a website section's "Roles that can edit".
	public async Task<IReadOnlySet<Guid>> RoleIdsInOrganizationAsync(string identityUserId, Guid organizationId, CancellationToken cancellationToken = default)
	{
		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

		var rows = await db.OrganizationRoles
			.Where(r => r.OrganizationId == organizationId && r.Person.IdentityUserId == identityUserId)
			.Select(r => new { r.OperationalCycleId, RoleId = r.TypeRoleId ?? r.CustomRoleId })
			.ToListAsync(cancellationToken);
		var counting = await RoleTerms.CountingCyclesAsync(db, [organizationId], _clock.GetUtcNow(), cancellationToken);

		return rows
			.Where(r => r.RoleId is not null && RoleTerms.Counts(organizationId, r.OperationalCycleId, counting))
			.Select(r => r.RoleId!.Value)
			.ToHashSet();
	}

	// Dashboard/admin surfaces gate sections on privilege, not exact match. A
	// user's overall standing may come from a platform role (portalRole) or
	// from a role in any Organization they belong to (membershipRoles), so
	// the effective role for gating is the max of both.
	public static SiteRole HighestRole(SiteRole portalRole, IEnumerable<SiteRole?> membershipRoles) =>
		membershipRoles.Select(r => r ?? SiteRole.Viewer).Append(portalRole).Max();
}
