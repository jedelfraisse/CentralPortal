using SiteEngine.Enums;

namespace SiteEngine.Entities;

// A premade role that comes with an Organization Type ("President" for every
// PTA). Read-only to groups: a group uses it as is, doesn't use it, or copies
// it into a role of its own (CustomRole) and changes the copy. Part of the
// type's package, matched across databases by Key (md/Roles.md).
//
// Code never names a role. A role is an access level plus a list of actions
// (tools' permission keys); tools only ever check keys.
public class TypeRole
{
	public Guid Id { get; set; } = Guid.NewGuid();

	public int OrganizationTypeId { get; set; }
	public OrganizationType OrganizationType { get; set; } = null!;

	// Stable identity within its type, letters and digits only, e.g.
	// "Treasurer". Never changed once set; Copy from live and (later) a type's
	// rules name the role by it, so renaming the role doesn't break them.
	public string Key { get; set; } = string.Empty;

	public string Name { get; set; } = string.Empty;
	public string? Description { get; set; }

	// What the role makes its holders: Member, Officer or Admin (SiteAdmin).
	// Each level brings the actions whose MinimumRole it meets.
	public SiteRole AccessLevel { get; set; } = SiteRole.Member;

	// Actions beyond the level's own, as permission keys (RoleActions).
	public string Actions { get; set; } = string.Empty;

	public int SortOrder { get; set; }

	// Held until removed rather than renewed each cycle, e.g. a school's
	// Principal or staff. New assignments default to ongoing (no cycle).
	public bool IsOngoing { get; set; }

	public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}
