using Microsoft.EntityFrameworkCore;
using SiteEngine.Data;
using SiteEngine.Entities;
using SiteEngine.Enums;

namespace WebApp.Services;

// One row per Organization the user holds any role in ("Your groups") —
// RoleLabels carries every role/custom-role they hold there; Role is the
// highest of those, used for admin-gating and the role filter. LevelName is
// the type's own word ("School", "Troop"). SiteId/Hostname/Domain are set
// only when the group has a website, and back its "Open site" link.
// Platform roles (Global Admin, Portal admin) aren't groups and don't appear.
public record MembershipSummary(
	Guid OrganizationId, string Name, string LevelName, Guid? SiteId,
	SiteRole? Role, List<string> RoleLabels, string SchoolYear, string? Hostname, string? Domain);
// A site the user has actually logged into (LoginHistory) but doesn't hold a
// role on — distinct from MembershipSummary, which comes from OrganizationRoles.
public record VisitedSiteSummary(Guid SiteId, string SiteName, SiteType SiteType, DateTimeOffset LastLoginUtc, string Hostname, string Domain);
// SiteCount: organization sites (not the Portal). SitesByLevel splits them by
// their Organization's level, in the type's own words ("Council", "School").
public record SystemStats(int SiteCount, int UserCount, int MembershipCount, IReadOnlyList<(string Level, int Count)> SitesByLevel);
public record UserSummary(
	string IdentityUserId,
	string Email,
	string DisplayName,
	bool EmailConfirmed,
	DateTimeOffset? FirstLoginUtc,
	DateTimeOffset? LastLoginUtc,
	Guid? LastLoginSiteId,
	string? LastLoginSiteName,
	int LoginCount);
// One role held by one person: in an Organization, or on Central Portal
// itself (a platform role: OrganizationName is "Central Portal").
public record RoleAssignmentSummary(string UserEmail, string OrganizationName, SiteRole? Role, string? CustomRoleName, string SchoolYear);


// Backs /unit-sites/{SiteId}. Includes Hostname/Domain (not shown on the page
// itself) so the Details component can build the hosted-site redirect URL for
// Status == Active via SiteUrlHelper.BuildPublicUrl without a second query.
public record SiteDetails(
	Guid Id, string SiteName, string PtaId,
	SiteStatus SiteStatus, string? ExternalUrl,
	string Hostname, string Domain);

// Read (and, for site status, write) access behind the Dashboard's real —
// as opposed to "coming soon" — sections. Every query here maps to data that
// already exists in the schema; nothing here introduces new tables.
public class DashboardService(IDbContextFactory<AppDbContext> dbFactory)
{
	private readonly IDbContextFactory<AppDbContext> _dbFactory = dbFactory;

	public async Task<List<MembershipSummary>> GetMembershipsAsync(string identityUserId, CancellationToken cancellationToken = default)
	{
		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

		var rows = await db.OrganizationRoles
			.Where(r => r.SiteUser.IdentityUserId == identityUserId)
			.Select(r => new
			{
				r.OrganizationId,
				r.Organization.Name,
				LevelName = r.Organization.OrganizationLevel.Name,
				r.Organization.SiteId,
				Hostname = r.Organization.Site != null ? r.Organization.Site.Hostname : null,
				Domain = r.Organization.Site != null ? r.Organization.Site.Domain : null,
				r.Role,
				RoleLabel = r.CustomRole != null ? r.CustomRole.Name : (r.Role != null ? r.Role.Value.ToString() : "Member"),
				r.SchoolYear
			})
			.ToListAsync(cancellationToken);

		// One row per role, so group those into a single row per
		// (Organization, school year) rather than showing the group once per role.
		return rows
			.GroupBy(r => (r.OrganizationId, r.SchoolYear))
			.Select(g =>
			{
				var first = g.First();
				return new MembershipSummary(
					first.OrganizationId,
					first.Name,
					first.LevelName,
					first.SiteId,
					g.Max(r => r.Role),
					g.Select(r => r.RoleLabel).Distinct().ToList(),
					first.SchoolYear,
					first.Hostname,
					first.Domain);
			})
			.OrderBy(m => m.Name, StringComparer.OrdinalIgnoreCase)
			.ToList();
	}

	// Backs the Dashboard's "Also show sites you've logged into" toggle on
	// Your groups — role-based memberships are the primary, always-shown
	// list; this is the opt-in supplement for sites visited without a role
	// (e.g. before a role was granted, or a role that was later removed).
	// excludeSiteIds should be the caller's current MembershipSummary site IDs
	// so a site never appears in both lists at once.
	public async Task<List<VisitedSiteSummary>> GetVisitedSitesAsync(
		string identityUserId, IEnumerable<Guid> excludeSiteIds, CancellationToken cancellationToken = default)
	{
		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

		var exclude = excludeSiteIds.ToList();

		var visited = await db.LoginHistories
			.Where(h => h.UserId == identityUserId && h.SiteId != null && !exclude.Contains(h.SiteId!.Value))
			.GroupBy(h => h.SiteId!.Value)
			.Select(g => new { SiteId = g.Key, LastLoginUtc = g.Max(h => h.LoginUtc) })
			.ToListAsync(cancellationToken);

		if (visited.Count == 0)
			return [];

		var siteIds = visited.Select(v => v.SiteId).ToList();
		var sites = await db.Sites
			.Where(s => siteIds.Contains(s.Id))
			.ToDictionaryAsync(s => s.Id, cancellationToken);

		return visited
			.Where(v => sites.ContainsKey(v.SiteId))
			.Select(v => new VisitedSiteSummary(
				v.SiteId, sites[v.SiteId].SiteName, sites[v.SiteId].SiteType, v.LastLoginUtc,
				sites[v.SiteId].Hostname, sites[v.SiteId].Domain))
			.OrderByDescending(v => v.LastLoginUtc)
			.ToList();
	}

	public async Task<List<PortalTools>> GetEnabledToolsAsync(CancellationToken cancellationToken = default)
	{
		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
		return await db.PortalTools
			.Where(t => t.IsEnabled)
			.OrderBy(t => t.SortOrder)
			.ToListAsync(cancellationToken);
	}

	public async Task<SystemStats> GetSystemStatsAsync(CancellationToken cancellationToken = default)
	{
		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

		var byLevel = (await db.Organizations
			.Where(o => o.SiteId != null)
			.GroupBy(o => new { o.OrganizationLevel.Name, o.OrganizationLevel.Rank })
			.Select(g => new { g.Key.Name, g.Key.Rank, Count = g.Count() })
			.ToListAsync(cancellationToken))
			.GroupBy(x => x.Name)
			.Select(g => (Level: g.Key, Count: g.Sum(x => x.Count), Rank: g.Min(x => x.Rank)))
			.OrderBy(x => x.Rank).ThenBy(x => x.Level)
			.Select(x => (x.Level, x.Count))
			.ToList();

		return new SystemStats(
			await db.Sites.CountAsync(s => s.SiteType != SiteType.Portal, cancellationToken),
			await db.Users.CountAsync(cancellationToken),
			await db.OrganizationRoles.CountAsync(cancellationToken),
			byLevel);
	}

	// The only statuses the public directory (list or detail) ever surfaces.
	// Everything else - Inactive (not yet part of this directory model),
	// Archived, Disabled - is treated as "do not list".
	private static readonly SiteStatus[] DirectoryListedStatuses =
		[SiteStatus.Active, SiteStatus.ActiveListed, SiteStatus.MembersOnly, SiteStatus.Pending];

	// Backs /unit-sites/{PtaId}. Returns null for sites that aren't part of
	// the public directory at all (not found, Archived, Disabled, or any
	// other status outside DirectoryListedStatuses) - the caller 404s on null.
	// Keyed by PtaId (unique, char(8)) rather than the internal Id so the
	// public URL doesn't expose/depend on the database-generated Guid.
	public async Task<SiteDetails?> GetSiteDetailsAsync(string ptaId, CancellationToken cancellationToken = default)
	{
		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

		return await db.Sites
			.Where(s => s.PtaId == ptaId && DirectoryListedStatuses.Contains(s.SiteStatus))
			.Select(s => new SiteDetails(
				s.Id, s.SiteName, s.PtaId,
				s.SiteStatus, s.ExternalUrl,
				s.Hostname, s.Domain))
			.FirstOrDefaultAsync(cancellationToken);
	}

	public async Task<List<UserSummary>> GetAllUsersAsync(CancellationToken cancellationToken = default)
	{
		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

		return await db.Users
			.Select(u => new UserSummary(
				u.Id,
				u.Email ?? "",
				db.SiteUsers.Where(su => su.IdentityUserId == u.Id).Select(su => su.DisplayName).FirstOrDefault() ?? "",
				u.EmailConfirmed,
				u.FirstLoginUtc,
				u.LastLoginUtc,
				u.LastLoginSiteId,
				db.Sites.Where(s => s.Id == u.LastLoginSiteId).Select(s => s.SiteName).FirstOrDefault(),
				u.LoginCount))
			.ToListAsync(cancellationToken);
	}

	// One page of the User Directory, by email, optionally narrowed to an email
	// or display name containing the search text. Returns the page and the total.
	public async Task<(List<UserSummary> Users, int Total)> GetUsersPageAsync(
		string? search, int page, int pageSize, CancellationToken cancellationToken = default)
	{
		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

		var query = db.Users.AsQueryable();
		if (!string.IsNullOrWhiteSpace(search))
		{
			var text = search.Trim();
			query = query.Where(u => (u.Email ?? "").Contains(text)
				|| db.SiteUsers.Any(su => su.IdentityUserId == u.Id && su.DisplayName.Contains(text)));
		}

		var total = await query.CountAsync(cancellationToken);
		var users = await query
			.OrderBy(u => u.Email)
			.Skip((Math.Max(page, 1) - 1) * pageSize)
			.Take(pageSize)
			.Select(u => new UserSummary(
				u.Id,
				u.Email ?? "",
				db.SiteUsers.Where(su => su.IdentityUserId == u.Id).Select(su => su.DisplayName).FirstOrDefault() ?? "",
				u.EmailConfirmed,
				u.FirstLoginUtc,
				u.LastLoginUtc,
				u.LastLoginSiteId,
				db.Sites.Where(s => s.Id == u.LastLoginSiteId).Select(s => s.SiteName).FirstOrDefault(),
				u.LoginCount))
			.ToListAsync(cancellationToken);
		return (users, total);
	}

	public async Task<List<RoleAssignmentSummary>> GetAllRoleAssignmentsAsync(CancellationToken cancellationToken = default)
	{
		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

		var platform = await db.PlatformRoles
			.Select(r => new RoleAssignmentSummary(r.SiteUser.PreferredEmail ?? "", "Central Portal", r.Role, null, "—"))
			.ToListAsync(cancellationToken);

		var organization = await db.OrganizationRoles
			.Select(r => new RoleAssignmentSummary(
				r.SiteUser.PreferredEmail ?? "",
				r.Organization.Name,
				r.Role,
				r.CustomRole != null ? r.CustomRole.Name : null,
				r.SchoolYear))
			.ToListAsync(cancellationToken);

		return [.. platform, .. organization];
	}

	public async Task<SiteStatus> GetSiteStatusAsync(Guid siteId, CancellationToken cancellationToken = default)
	{
		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
		return await db.Sites
			.Where(s => s.Id == siteId)
			.Select(s => s.SiteStatus)
			.FirstOrDefaultAsync(cancellationToken);
	}

	public async Task SetSiteStatusAsync(Guid siteId, SiteStatus status, CancellationToken cancellationToken = default)
	{
		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

		var site = await db.Sites.FindAsync([siteId], cancellationToken)
			?? throw new InvalidOperationException($"Site '{siteId}' not found.");

		site.SiteStatus = status;
		site.UpdatedAtUtc = DateTimeOffset.UtcNow;
		await db.SaveChangesAsync(cancellationToken);
	}

	public async Task<PortalConfig?> GetPortalConfigAsync(CancellationToken cancellationToken = default)
	{
		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
		return await db.PortalConfigs.FindAsync([SeedData.DefaultGlobalConfigId], cancellationToken);
	}

	// Backs PortalHome's teaser section and the /organizations page — both
	// read this same list instead of hardcoding which groups the portal
	// supports, so a new org type is just a new row (see OrganizationType).
	public async Task<List<OrganizationType>> GetOrganizationTypesAsync(CancellationToken cancellationToken = default)
	{
		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
		return await db.OrganizationTypes
			// Hidden and retired types never show publicly (md/OrganizationTypes.md).
			.Where(t => t.IsVisible && t.Status != ReleaseStatus.Retired)
			.OrderBy(t => t.SortOrder)
			.ThenBy(t => t.Name)
			.ToListAsync(cancellationToken);
	}
}
