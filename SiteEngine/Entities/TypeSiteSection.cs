using SiteEngine.Enums;

namespace SiteEngine.Entities;

// One menu section a new site of this type starts with (the type's website
// starter, md/GroupsAndBusinesses.md section 3): "Services" for a shop, "Good
// to Know" (car care tips) for an auto repair shop. Copied once, when the site's
// menu is first made (SiteMenuService.EnsureAsync); after that the menu is the
// group's own. A type with none uses the built-in starter for its kind
// (SiteSection.StarterFor). Part of the type's package, matched by Key, edited
// on live (Global Admin → Organization Types → Website).
public class TypeSiteSection
{
	public Guid Id { get; set; } = Guid.NewGuid();

	public int OrganizationTypeId { get; set; }
	public OrganizationType OrganizationType { get; set; } = null!;

	// Stable identity within its type, letters and digits only ("GoodToKnow");
	// becomes the site section's Key.
	public string Key { get; set; } = string.Empty;

	public SectionKind Kind { get; set; } = SectionKind.Pages;
	public string Title { get; set; } = string.Empty;

	// The address on the site ("good-to-know"), lower case.
	public string Slug { get; set; } = string.Empty;

	public string? Intro { get; set; }
	public int SortOrder { get; set; }

	public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}
