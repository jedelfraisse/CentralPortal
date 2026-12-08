using SiteEngine.Enums;

namespace SiteEngine.Identity;

// A role on Central Portal itself rather than in any Organization: Global
// Admin (SuperAdmin) or Portal admin (SiteAdmin). The Portal isn't an
// Organization (CLAUDE.md §1a), so these can't be OrganizationRoles. A
// Global Admin counts as one on every organization site (SiteRoleResolver);
// a Portal admin's role stays on the Portal.
public class PlatformRole
{
	public Guid Id { get; set; } = Guid.NewGuid();

	public Guid SiteUserId { get; set; }
	public SiteUser SiteUser { get; set; } = null!;

	// SuperAdmin or SiteAdmin.
	public SiteRole Role { get; set; }

	public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}
