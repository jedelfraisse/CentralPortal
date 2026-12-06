using SiteEngine.Enums;

namespace SiteEngine.Entities;

// One link a community wants people to have: social pages, sign-up sheets,
// GiveBacks, Scoutbook, Eventbrite, a Google Form... Platform-neutral by
// design (CLAUDE.md §0a): the label says what it is, Kind says what it's for.
// Shown in the community's Fast info and in its hosted site's footer. Replaces
// the legacy fixed Site columns (GiveBacksURL, FaceBookURL, ...), whose values
// SeedData.MoveLegacySiteLinks copies in once.
public class OrganizationLink
{
	public Guid Id { get; set; } = Guid.NewGuid();

	public Guid OrganizationId { get; set; }
	public Organization Organization { get; set; } = null!;

	public string Label { get; set; } = string.Empty;
	public string Url { get; set; } = string.Empty;
	public LinkKind Kind { get; set; } = LinkKind.Other;
	public int SortOrder { get; set; }
}
