using SiteEngine.Enums;

namespace SiteEngine.Identity;

// A role a group makes for itself ("Spirit Night Chair"), or its own copy of
// a premade role (TypeRole) that it then changes. Held through an
// OrganizationRole. md/Roles.md.
public class CustomRole
{
	public Guid Id { get; set; } = Guid.NewGuid();
	public Guid OrganizationId { get; set; }

	public string Name { get; set; } = string.Empty;
	public string? Description { get; set; }

	// Member, Officer or Admin (SiteAdmin), as on a premade role.
	public SiteRole AccessLevel { get; set; } = SiteRole.Member;

	// Actions beyond the level's own, as permission keys (RoleActions).
	public string Actions { get; set; } = string.Empty;

	// Held until removed rather than renewed each cycle (TypeRole.IsOngoing).
	public bool IsOngoing { get; set; }

	// The premade role this was copied from, if any, and what that role was
	// when copied (or when its changes were last offered). Comparing that to
	// the premade role now is how "since you copied it, the premade role
	// changed" is worked out, without mixing in the group's own edits.
	public Guid? CopiedFromTypeRoleId { get; set; }
	public string? CopiedActions { get; set; }
	public SiteRole? CopiedAccessLevel { get; set; }

	public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}
