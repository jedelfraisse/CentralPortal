namespace SiteEngine.Entities;

// The catalog of "Fast info" fields a community page can show. Keys are
// stored in OrganizationTypeInfoField.FieldKey, so never rename one.
public static class FastInfoFields
{
	public const string Website = "Website";
	public const string Address = "Address";
	public const string Meetings = "Meetings";
	public const string Phone = "Phone";
	public const string Email = "Email";
	public const string Join = "Join";
	public const string PartOf = "PartOf";
	public const string Level = "Level";
	public const string Identifier = "Identifier";
	public const string CurrentCycle = "CurrentCycle";
	public const string Links = "Links";

	// CardAllowed: directory cards are themselves links, so fields that are
	// links (websites, join, social) can't go on a card.
	public record Definition(string Key, string DefaultLabel, string Help, bool DefaultOnProfile, bool DefaultOnCard, bool CardAllowed = true);

	// Default order and visibility, used until an admin sets up a type.
	public static readonly IReadOnlyList<Definition> All =
	[
		new(Website, "Website", "The group's site here, or its own website, with a Visit button.", true, false, CardAllowed: false),
		new(Address, "Address", "Where the group is, e.g. the school's street address.", true, false),
		new(Meetings, "Meetings", "When and where the group meets.", true, false),
		new(Join, "Join or donate", "A link to join or give, such as a GiveBacks page.", true, false, CardAllowed: false),
		new(Email, "Email", "A contact email address.", true, false),
		new(Phone, "Phone", "A contact phone number.", true, false),
		new(PartOf, "Part of", "The group this one belongs to.", true, true),
		new(Level, "Level", "Where the group sits in its type (Unit, Council, Troop...).", true, true),
		new(Identifier, "ID", "The type's ID number (label comes from the type's ID label when set).", true, false),
		new(CurrentCycle, "Current period", "The current operating period, e.g. this school year or season.", false, false),
		new(Links, "Follow and get involved", "The community's own links: social pages, sign-ups, GiveBacks, Scoutbook, forms...", true, false, CardAllowed: false),
	];

	public static Definition? Find(string key) => All.FirstOrDefault(d => d.Key == key);
}
