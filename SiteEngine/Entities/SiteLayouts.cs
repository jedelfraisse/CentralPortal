namespace SiteEngine.Entities;

// The page structures an organization site can use (md/GroupsAndBusinesses.md,
// section 3, "Layouts"). Layouts are code: each is a header and a home page
// in WebApp. A site picks one (Site.Layout); themes, later, style it.
// Every layout reads the same content, so switching never loses anything.
public static class SiteLayouts
{
	// Today's look: the name centered over the menu; the home page leads with
	// this week, coming up and to-dos. PTAs, councils, leagues, troops.
	public const string Community = "Community";

	// Logo and name left, menu right, a main button (Check in); the home page
	// leads with hours, the main button, where to park and services. Shops.
	public const string Storefront = "Storefront";

	public sealed record Definition(string Key, string Name, string Description);

	public static readonly IReadOnlyList<Definition> All =
	[
		new(Community, "Community", "Your name centered over the menu. The home page leads with this week's news, what's coming up and to-dos."),
		new(Storefront, "Storefront", "Your logo and name on the left, the menu on the right. The home page leads with your hours, a main button (like Check in), where to park, and your services."),
	];

	// A site with no layout chosen uses Community, until types choose a default.
	public static string Resolve(string? key) => All.Any(d => d.Key == key) ? key! : Community;

	public static bool IsKnown(string? key) => All.Any(d => d.Key == key);
}
