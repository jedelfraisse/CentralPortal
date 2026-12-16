namespace SiteEngine.Entities;

// A home page box an Organization Type suggests to its groups ("School hours"
// for a PTA, "Practice field" for a league). Nothing shows on a group's site
// until the group fills one in: on Site admin → Menu & pages, + Add box offers
// the type's suggestions it hasn't used yet, and the box it makes keeps this
// Key (SitePage.Key). Part of the type's package, matched across databases by
// Key, edited on live (Global Admin → Organization Types → Home boxes).
public class TypeHomeBox
{
	public Guid Id { get; set; } = Guid.NewGuid();

	public int OrganizationTypeId { get; set; }
	public OrganizationType OrganizationType { get; set; } = null!;

	// Stable identity within its type, letters and digits only ("SchoolHours").
	public string Key { get; set; } = string.Empty;

	// The box's title on the home page.
	public string Title { get; set; } = string.Empty;

	// Why a group would want it, shown when it's offered.
	public string? Hint { get; set; }

	// What to write, as an example the group replaces with its own
	// ("Student hours: 9:25 AM to 4:05 PM").
	public string? Example { get; set; }

	public int SortOrder { get; set; }

	public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}
