namespace SiteEngine.Enums;

// Where a tool or an Organization Type is in its life. A fixed list, chosen
// in Global Admin (Tools, Organization Types) and stored as the text below
// (ToolListing.Status, OrganizationType.Status). Decided 2026-12-15; see
// md/Tools-HowTo.md.
public static class ReleaseStatus
{
	// An idea we've written down. No plan or date yet.
	public const string Concept = "Concept";

	// Being designed; the open questions are being answered.
	public const string Planning = "Planning";

	// Being built; groups can't use it yet.
	public const string InDevelopment = "In development";

	// Working, and being tried by a few groups.
	public const string Preview = "Preview";

	// Any group with a hosted site can turn it on.
	public const string Available = "Available";

	// No longer offered. Its page stays up with a note; it isn't listed.
	public const string Retired = "Retired";

	// In the order a tool moves through them.
	public static readonly IReadOnlyList<string> All = [Concept, Planning, InDevelopment, Preview, Available, Retired];

	// The status as stored, or Concept for anything not on the list.
	public static string Normalize(string? status) =>
		All.FirstOrDefault(s => string.Equals(s, status?.Trim(), StringComparison.OrdinalIgnoreCase)) ?? Concept;

	public static bool IsListed(string status) => status != Retired;

	// Groups can use it, so its code must be in the build.
	public static bool NeedsCode(string status) => status is Preview or Available;

	// Still only on paper, so code in the build means the status is behind.
	public static bool IsOnPaper(string status) => status is Concept or Planning;
}
