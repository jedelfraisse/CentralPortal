namespace SiteEngine.Enums;

// Two kinds of website: the Portal (Central Portal's own pages and admin) and
// organization sites, one group's website at any level. What an organization
// site shows comes from its Organization, never from a fixed level (see
// md/OrganizationSites.md). Stored as int: 1 (Division) and 2 (Local Unit)
// are retired and were migrated to Organization, so they're never reused.
public enum SiteType
{
	Portal = 0,
	Organization = 3,
}
