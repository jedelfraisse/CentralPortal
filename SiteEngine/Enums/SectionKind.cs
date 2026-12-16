namespace SiteEngine.Enums;

// What a menu section of a group's website is (SiteSection). Pages: a section
// the group fills with its own pages (Good to Know, Sports, Clubs). The rest
// are built in: their content comes from elsewhere (posts, events, the
// group's details), so the group can rename, move or hide them, not fill them.
// Members is always there and always members only. Persisted as ints:
// append new members, never reorder.
public enum SectionKind
{
	Pages = 0,
	News = 1,
	Calendar = 2,
	Contact = 3,
	Members = 4,

	// The home page's boxes ("School hours"): pages shown as boxes on the
	// home page, never in the menu and with no address of their own.
	Home = 5,
}
