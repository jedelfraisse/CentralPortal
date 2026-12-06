namespace WebApp.Components.PortalPages.Tools;

// The tools shown on /portal-tools and on each Organization Type's row on
// /organizations, until the manifest-scanned ToolRegistry exists (CLAUDE.md
// §6) and becomes the source. ForTypes lists Organization Type names a tool
// is meant for; empty means it suits any kind of group.
public record PlannedTool(string Name, string Description, string IconClass, string Tile, params string[] ForTypes)
{
	public bool Suits(string typeName) =>
		ForTypes.Length == 0 || ForTypes.Contains(typeName, StringComparer.OrdinalIgnoreCase);
}

public static class PlannedTools
{
	public static readonly IReadOnlyList<PlannedTool> All =
	[
		new("GiveBacks Membership Import Tool", "Import member emails from a GiveBacks CSV export.", "fa-solid fa-file-import", "", "PTA"),
		new("Bingo Caller", "Call numbers for in-person bingo events.", "fa-solid fa-dice", "cp-icon-tile--yellow"),
		new("Newsletter Builder", "Draft and send unit newsletters.", "fa-solid fa-newspaper", "cp-icon-tile--green"),
		new("Event Calendar", "Browse upcoming portal-wide events.", "fa-solid fa-calendar-days", "cp-icon-tile--purple"),
	];

	public static IEnumerable<PlannedTool> For(string typeName) => All.Where(t => t.Suits(typeName));
}
