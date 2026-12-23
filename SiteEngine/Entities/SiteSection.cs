using SiteEngine.Enums;

namespace SiteEngine.Entities;

// One item of a group website's top menu, after Home (always first): a
// section of pages ("Good to Know", "Sports"), whose own page lists its
// pages (and, if the group turns it on, a drop-down of them in the menu),
// or a built-in one (News, Calendar, Contact, Members). The
// group's admins add, rename, reorder and hide sections; a new site starts
// with Defaults. Served at /{Slug}, its pages at /{Slug}/{page slug}.
public class SiteSection
{
	public Guid Id { get; set; } = Guid.NewGuid();

	public Guid SiteId { get; set; }
	public Site Site { get; set; } = null!;

	public SectionKind Kind { get; set; }

	// Which premade section this started as ("GetInvolved"), so features tied
	// to it (the join and meetings box) still find it after a rename. Null for
	// a section the group added.
	public string? Key { get; set; }

	public string Title { get; set; } = string.Empty;

	// Lower case, unique on the site, never one of the site's own addresses.
	public string Slug { get; set; } = string.Empty;

	// A short introduction above the section's list of pages.
	public string? Intro { get; set; }

	public int SortOrder { get; set; }
	public bool ShowInMenu { get; set; } = true;

	// A section of pages can show visitors a search box that finds its pages
	// by title, summary and text (Good to Know with many pages).
	public bool ShowSearch { get; set; }

	// List the section's pages in a drop-down under it in the menu. Off by
	// default: with a drop-down, visitors skip the section's own page (its
	// introduction and list of pages); without one they click the section and
	// see every page there.
	public bool ShowPagesInMenu { get; set; }

	// Keep the section's pages in A-Z order by title, everywhere they're listed
	// (its page, the menu, Site admin), as pages are added or renamed. Off, they
	// stay in the order set by hand (SitePage.SortOrder).
	public bool SortPagesByTitle { get; set; }

	// "Roles that can edit" (was "Also edited by"): the roles (a premade TypeRole's or the group's own
	// CustomRole's Id, comma separated) whose holders may edit this section's
	// pages without the Website's EditPages action. A Volunteer coordinator
	// edits Get Involved, not Good to Know. Ids no longer a role just match no one.
	public string EditorRoles { get; set; } = string.Empty;

	public IReadOnlySet<Guid> EditorRoleIds() => ParseIds(EditorRoles);

	public static IReadOnlySet<Guid> ParseIds(string? ids) =>
		(ids ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
			.Select(s => Guid.TryParse(s, out var g) ? g : Guid.Empty)
			.Where(g => g != Guid.Empty)
			.ToHashSet();

	public static string FormatIds(IEnumerable<Guid> ids) => string.Join(",", ids.Distinct().OrderBy(g => g));

	public List<SitePage> Pages { get; set; } = [];

	public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
	public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;

	// The section holding the home page's boxes (SectionKind.Home).
	public const string HomeKey = "Home";

	public sealed record Premade(string Key, string Title, string Slug, SectionKind Kind, string? Intro);

	// The menu a new community group's site starts with when its type sets no
	// starter menu of its own (TypeSiteSection): today's menu, so PTAs and
	// other existing types keep it.
	public static readonly IReadOnlyList<Premade> Defaults =
	[
		new("News", "News", "news", SectionKind.News, null),
		new("Calendar", "Calendar", "calendar", SectionKind.Calendar, null),
		new("GetInvolved", "Get Involved", "get-involved", SectionKind.Pages, "Join, volunteer, or come to a meeting. Every bit of help counts."),
		new("GoodToKnow", "Good to Know", "good-to-know", SectionKind.Pages, "The standing information you look up again and again, in one place."),
		new("About", "About Us", "about", SectionKind.Pages, "Who we are, what we do, and the people who make it happen."),
		new("Contact", "Contact", "contact", SectionKind.Contact, null),
		new("Members", "Members", "members", SectionKind.Members, "For members: what the group is working on, and the records behind it."),
		new(HomeKey, "Home page", "home", SectionKind.Home, null),
	];

	// A business's built-in starter menu: what a customer looks for first.
	public static readonly IReadOnlyList<Premade> BusinessDefaults =
	[
		new("Services", "Services", "services", SectionKind.Pages, "What we do, with prices where we can give them."),
		new("About", "About Us", "about", SectionKind.Pages, "Who we are and how long we've been doing this."),
		new("Contact", "Contact", "contact", SectionKind.Contact, null),
		new("Members", "Customers", "members", SectionKind.Members, "For our customers."),
		new(HomeKey, "Home page", "home", SectionKind.Home, null),
	];

	// The built-in starter menu for a type that sets none of its own.
	public static IReadOnlyList<Premade> StarterFor(OrganizationKind kind) =>
		kind == OrganizationKind.Business ? BusinessDefaults : Defaults;
}
