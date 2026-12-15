namespace SiteEngine.Entities;

// A tool turned on (or off, keeping its settings) for one Organization
// (md/ToolsArchitecture.md §3). No row means the tool is off. ToolName is
// IToolManifest.ToolName; a row for a tool no longer in the build is kept
// and ignored.
public class OrganizationTool
{
	public Guid OrganizationId { get; set; }
	public Organization Organization { get; set; } = null!;

	public string ToolName { get; set; } = string.Empty;

	public bool Enabled { get; set; }

	// The tool's per-group settings, as JSON. Unused until a tool needs settings.
	public string? ToolConfigJson { get; set; }

	public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}
