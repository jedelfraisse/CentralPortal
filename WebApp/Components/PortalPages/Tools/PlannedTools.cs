namespace WebApp.Components.PortalPages.Tools;

// Concept tools: planned, not built yet. The one list behind /portal-tools
// ("Concept tools"), the home page's "For organizers" cards (OnHomePage) and
// each Organization Type's row on /organizations. When a tool is built it
// gets a project under /Tools and its about.md takes over (ToolRegistry);
// remove it from here then. ForTypes lists Organization Type names a tool is
// meant for; empty means it suits any kind of group.
public record PlannedTool(string Name, string Description, string IconClass, string Tile, params string[] ForTypes)
{
	// Shown in the home page's "For organizers" section.
	public bool OnHomePage { get; init; }

	// The first one planned to arrive; marked "Arriving first".
	public bool ArrivingFirst { get; init; }

	public bool Suits(string typeName) =>
		ForTypes.Length == 0 || ForTypes.Contains(typeName, StringComparer.OrdinalIgnoreCase);
}

public static class PlannedTools
{
	public static readonly IReadOnlyList<PlannedTool> All =
	[
		new("Weekly updates", "Post the newsletter link and events from a phone in minutes.", "fa-solid fa-bullhorn", "cp-icon-tile--green") { OnHomePage = true, ArrivingFirst = true },
		new("Meetings & minutes", "Agendas, minutes and votes, kept together and easy to find.", "fa-solid fa-clipboard-list", "") { OnHomePage = true },
		new("Membership & dues", "Import member lists and see who has joined this year.", "fa-solid fa-id-card", "cp-icon-tile--purple") { OnHomePage = true },
		new("Volunteer sign-ups", "Fill shifts for events without a separate sign-up site.", "fa-solid fa-hand-holding-heart", "cp-icon-tile--orange") { OnHomePage = true },
		new("Community partners", "Coordinate Spirit Nights, sponsors and local partners in one place.", "fa-solid fa-handshake", "cp-icon-tile--yellow") { OnHomePage = true },
		new("Board handoff", "Files, contacts and history pass cleanly to next year's officers.", "fa-solid fa-people-arrows", "cp-icon-tile--green") { OnHomePage = true },
		new("GiveBacks Membership Import Tool", "Import member emails from a GiveBacks CSV export.", "fa-solid fa-file-import", "", "PTA"),
		new("Bingo Caller", "Call numbers for in-person bingo events.", "fa-solid fa-dice", "cp-icon-tile--yellow"),
		new("Newsletter Builder", "Draft and send unit newsletters.", "fa-solid fa-newspaper", "cp-icon-tile--green"),
		new("Event Calendar", "Browse upcoming portal-wide events.", "fa-solid fa-calendar-days", "cp-icon-tile--purple"),
	];

	public static IEnumerable<PlannedTool> For(string typeName) => All.Where(t => t.Suits(typeName));

	public static IEnumerable<PlannedTool> OnHomePage => All.Where(t => t.OnHomePage);
}
