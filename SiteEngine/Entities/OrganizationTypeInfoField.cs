namespace SiteEngine.Entities;

// How one Organization Type presents one "Fast info" field (see FastInfoFields
// for the catalog of keys). Lets each type use its own words ("School year"
// vs "Season", "Unit" vs "Troop") and decide which details appear on the
// public community page and on Community Directory cards, and in what order.
// A type with no rows uses FastInfoFields' defaults.
public class OrganizationTypeInfoField
{
	public Guid Id { get; set; } = Guid.NewGuid();

	public int OrganizationTypeId { get; set; }
	public OrganizationType OrganizationType { get; set; } = null!;

	// One of FastInfoFields' keys.
	public string FieldKey { get; set; } = string.Empty;

	// Null means use the field's default label.
	public string? Label { get; set; }

	public bool ShowOnProfile { get; set; }
	public bool ShowOnCard { get; set; }
	public int SortOrder { get; set; }
}
