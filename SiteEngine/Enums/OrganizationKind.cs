namespace SiteEngine.Enums;

// What kind of Organization a type is for (md/GroupsAndBusinesses.md, section 1).
// Decides the price (community groups are free, businesses pay), which website
// starter and looks a new type begins with, and whether the front page shows
// its business section. Stored as int with explicit values.
public enum OrganizationKind
{
	// PTAs, scouts, leagues, civic and community groups: free.
	CommunityGroup = 0,

	// Shops and professionals and their customers: a monthly price.
	Business = 1,
}
