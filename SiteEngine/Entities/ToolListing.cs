namespace SiteEngine.Entities;

// What visitors read about one tool: its card, public page (/tools/<key>),
// feature lists and help. One row per tool, concept or built. Edited on live
// in Global Admin → Tools; dev and stage copy it from live (md/Tools-HowTo.md).
//
// Key is the link to code: when a tool project's IToolManifest.ToolName equals
// Key, the tool counts as built ("Being built now") instead of a concept.
public class ToolListing
{
	// Stable identity, letters and digits only, e.g. "Bingo". Never rename
	// once a tool project uses it.
	public string Key { get; set; } = string.Empty;

	public string Name { get; set; } = string.Empty;

	// One line, for cards and the /api/tools list.
	public string Summary { get; set; } = string.Empty;

	// Free text shown as a tag: "Concept", "Planning", "In development", "Ready".
	public string Status { get; set; } = "Concept";

	// Marks the tag in colour, e.g. "Arriving first".
	public bool Highlight { get; set; }

	public string Category { get; set; } = string.Empty;

	// Font Awesome class, e.g. "fa-solid fa-dice".
	public string? IconClass { get; set; }

	// Card colour: "", "green", "yellow", "purple" or "orange".
	public string? Tile { get; set; }

	// Hidden tools appear only in Global Admin (and to Global Admins on their page).
	public bool IsVisible { get; set; }

	// Also listed in the home page's "For organizers" section.
	public bool ShowOnHomePage { get; set; }

	// Organization Type names it's meant for, comma-separated; empty = any group.
	public string? ForTypes { get; set; }

	// Markdown for the public page, below the name.
	public string? AboutMarkdown { get; set; }

	// The three feature lists, one feature per line.
	public string? FeaturesReady { get; set; }
	public string? FeaturesBuilding { get; set; }
	public string? FeaturesPlanned { get; set; }

	// Markdown for /tools/<key>/help: getting started for a group using it.
	public string? HelpMarkdown { get; set; }

	public int SortOrder { get; set; }

	public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}
