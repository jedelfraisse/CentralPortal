using SiteEngine.Enums;

namespace SiteEngine.Entities;

// What visitors read about one tool: its card, public page (/tools/<key>),
// feature lists and help. One row per tool, concept or built. Edited on live
// in Global Admin → Tools; dev and stage copy it from live (md/Tools-HowTo.md).
//
// Key is the link to code: a tool project whose IToolManifest.ToolName equals
// Key is this tool's code. Status (ReleaseStatus) decides where it's listed.
public class ToolListing
{
	// Stable identity, letters and digits only, e.g. "Bingo". Never rename
	// once a tool project uses it.
	public string Key { get; set; } = string.Empty;

	public string Name { get; set; } = string.Empty;

	// One line, for cards and the /api/tools list.
	public string Summary { get; set; } = string.Empty;

	// One of ReleaseStatus.All: Concept, Planning, In development, Preview,
	// Available, Retired.
	public string Status { get; set; } = ReleaseStatus.Concept;

	// Part of Central Portal itself (e.g. Website): no tool project, and groups
	// don't turn it on in the Tools tab.
	public bool IsCore { get; set; }

	public string Category { get; set; } = string.Empty;

	// Font Awesome class, e.g. "fa-solid fa-dice".
	public string? IconClass { get; set; }

	// Card color: "", "green", "yellow", "purple" or "orange".
	public string? Tile { get; set; }

	// Hidden tools appear only in Global Admin (and to Global Admins on their page).
	public bool IsVisible { get; set; }

	// Also listed in the home page's "For organizers" section.
	public bool ShowOnHomePage { get; set; }

	// Organization Type Keys it suits, comma-separated (e.g. "PTA"); empty =
	// any group. Picked by checkbox in Global Admin → Tools.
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
