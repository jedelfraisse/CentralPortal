// Stored as int, and the numbers are the privilege order (the highest role
// wins), so values are explicit: never renumber. 4 was DivisionAdmin, retired
// when roles moved to Organizations; a parent's admins reach a child only
// through a ParentAccessGrant (Administrative).
public enum SiteRole
{
	// Base roles
	Viewer = 0,
	Member = 1,
	Officer = 2,

	// Admin of one Organization (OrganizationRole), or Portal admin (PlatformRole).
	SiteAdmin = 3,

	// Global Admin (PlatformRole): admin on every site.
	SuperAdmin = 5,
}
