using SiteEngine.Entities;
using SiteEngine.Enums;

namespace SiteEngine.Identity;

// A person's role in one Organization (member, officer, admin, or a custom
// role like "Treasurer"). Roles belong to the Organization, not its website:
// a group without a hosted site can still have members and admins, and a
// site's roles are its Organization's (SiteRoleResolver). Access to another
// Organization comes only from a ParentAccessGrant, never by cascade.
//
// SiteUserId will become PersonId when Person splits from Account
// (CLAUDE.md §0c); nothing else here needs re-keying for that.
// Global Admin and Portal admin are PlatformRole rows, not these.
public class OrganizationRole
{
	public Guid Id { get; set; } = Guid.NewGuid();

	public Guid OrganizationId { get; set; }
	public Organization Organization { get; set; } = null!;

	public Guid SiteUserId { get; set; }
	public SiteUser SiteUser { get; set; } = null!;

	// Exactly one of: an access level on its own (Member, Officer, Admin), a
	// premade role from the group's type, or one of the group's own roles.
	// The last two bring their access level and actions (md/Roles.md).
	public SiteRole? Role { get; set; }

	public Guid? TypeRoleId { get; set; }
	public TypeRole? TypeRole { get; set; }

	public Guid? CustomRoleId { get; set; }
	public CustomRole? CustomRole { get; set; }

	// The Operational Cycle this assignment is for: one row per cycle. Null
	// for a type without cycles, and then it never lapses. Which rows count
	// is RoleTerms' job: the group's latest started cycle that has anyone in
	// it, so last year's roles keep counting until the group starts the new
	// year (md/Roles.md "Cycles").
	public Guid? OperationalCycleId { get; set; }
	public OperationalCycle? OperationalCycle { get; set; }

	// Partial-year terms
	public DateTimeOffset? StartUtc { get; set; }
	public DateTimeOffset? EndUtc { get; set; }

	public bool IsPrimaryContact { get; set; }
}
