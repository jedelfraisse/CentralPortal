namespace SiteEngine.Enums;

// What a community link is for, independent of which platform hosts it (see
// CLAUDE.md §0a). A Facebook page and a Scoutbook page are both just links;
// the kind lets the portal group or report on them later without new columns.
public enum LinkKind
{
	Other,
	Social,
	Volunteer,
	JoinOrDonate,
	Events,
	Forms,
	News,
}
