using SiteEngine.Enums;

namespace SiteEngine.Entities;

// A kind of group the portal supports — PTA today, Boy Scouts/Girl Scouts/
// booster clubs/etc. later (see CLAUDE.md section 0: the portal is meant to
// be generic, not PTA-specific). Backs the public "who this portal serves"
// page and PortalHome's teaser section — both read this list instead of
// hardcoding prose, so adding a new group later is just a new row here, no
// code change. Deliberately minimal for now (no rules/tasks/branding link
// yet) — those are real future work once there's more than one group to
// actually need per-type behavior for.
//
// A type is a package, like a tool's text (md/OrganizationTypes.md): its words,
// levels, cycles and Info fields travel together, edited on live and copied
// to dev and stage by Key (Ids differ per database).
public class OrganizationType
{
	public int Id { get; set; }

	// Stable identity across databases, letters and digits only, e.g. "PTA",
	// "LaborUnion". Never changed once set; Copy from live matches on it.
	public string Key { get; set; } = string.Empty;

	public string Name { get; set; } = string.Empty;

	// One of ReleaseStatus.All. Existing types are Available; a new idea
	// starts as Concept.
	public string Status { get; set; } = ReleaseStatus.Available;

	// Hidden types appear only in Global Admin: not on /organizations, the
	// directory's filters or anywhere a group picks its kind. A Global Admin
	// can still set up a pilot group with one.
	public bool IsVisible { get; set; } = true;

	// A community group (free) or a business (paid). See OrganizationKind.
	public OrganizationKind Kind { get; set; } = OrganizationKind.CommunityGroup;

	// The type's website starter (md/GroupsAndBusinesses.md section 3), on its
	// Website tab. The look a new site starts with (SiteLayouts); null: by
	// kind, Storefront for a business, Community for a group. Copied to the
	// site when it's made; the group can switch any time.
	public string? DefaultLayout { get; set; }

	public string StarterLayout => SiteLayouts.IsKnown(DefaultLayout) ? DefaultLayout!
		: Kind == OrganizationKind.Business ? SiteLayouts.Storefront : SiteLayouts.Community;

	// The theme (Theme.Key) a new site starts with; null: the plain look.
	// Ignored when that theme is for another layout.
	public string? DefaultThemeKey { get; set; }

	// Where a new site's masthead logo comes from: the PTA template (PTA
	// only) or none.
	public TypeLogoRule LogoRule { get; set; } = TypeLogoRule.None;

	// What one member is called, and more than one: "Customer" / "Customers"
	// for a shop, "Player" / "Players" for a league. Null: "Member" /
	// "Members", or the automatic plural of MemberName.
	public string? MemberName { get; set; }
	public string? MemberPluralName { get; set; }

	public string MemberWord => string.IsNullOrWhiteSpace(MemberName) ? "Member" : MemberName.Trim();
	public string MembersWord => !string.IsNullOrWhiteSpace(MemberPluralName) ? MemberPluralName.Trim()
		: string.IsNullOrWhiteSpace(MemberName) ? "Members"
		: PluralOf(MemberName.Trim());

	// The same rule as the portal's level plurals (TerminologyService.Plural).
	public static string PluralOf(string name)
	{
		if (name.EndsWith('y') && name.Length > 1 && !"aeiou".Contains(char.ToLowerInvariant(name[^2])))
			return name[..^1] + "ies";
		if (name.EndsWith('s') || name.EndsWith('x') || name.EndsWith("ch") || name.EndsWith("sh"))
			return name + "es";
		return name + "s";
	}

	// A Key made from a name, each word capitalized: "Community group" →
	// "CommunityGroup".
	public static string KeyFrom(string name) => string.Concat(
		System.Text.RegularExpressions.Regex.Matches(name, "[A-Za-z0-9]+")
			.Select(m => char.ToUpperInvariant(m.Value[0]) + m.Value[1..]));

	public static bool IsValidKey(string key) => key.Length > 0 && key.All(char.IsAsciiLetterOrDigit);

	public string Description { get; set; } = string.Empty;

	// FontAwesome class (e.g. "fa-solid fa-people-group"), matching
	// PortalTools.IconClass's convention. Optional — a null/blank value just
	// means the card renders without an icon.
	public string? IconClass { get; set; }

	public int SortOrder { get; set; }

	// Whether Organizations of this Type carry an external identifier value
	// (Organization.IdentifierValue) — off by default, since most Organization
	// Types won't need one. See IdentifierRequirement.
	public IdentifierRequirement IdentifierRequirement { get; set; } = IdentifierRequirement.NotUsed;

	// Display label for the identifier field — "PTA ID #" for PTA, a
	// different type might call it "Member Number" or "Charter #". Null
	// falls back to a generic "Identifier" label in the UI. Meaningless when
	// IdentifierRequirement is NotUsed.
	public string? IdentifierLabel { get; set; }

	// IDs for individual members, e.g. Scouting's "BSA Member ID". Captured
	// with the type's terminology now; stored per member once membership moves
	// to Organizations (see CLAUDE.md §1a).
	public IdentifierRequirement MemberIdentifierRequirement { get; set; } = IdentifierRequirement.NotUsed;
	public string? MemberIdentifierLabel { get; set; }

	// How this type's Operational Cycles repeat, so next year's is made
	// without anyone remembering to (CycleSchedule). Off: cycles are only
	// the ones added by hand (a billiards league's odd seasons). PTA: every
	// July 1, called "School Year", labelled "2026-2027".
	public bool CycleRepeatsYearly { get; set; }
	public string? CycleName { get; set; }
	public int CycleStartMonth { get; set; } = 1;
	public int CycleStartDay { get; set; } = 1;
	public CycleLabelStyle CycleLabelStyle { get; set; } = CycleLabelStyle.YearSpan;

	// The kind of cycle roles and memberships follow: the yearly one (CycleName)
	// when the type repeats. Other kinds (a PTA's Fall Session) are for programs
	// and events, and roles ignore them. A type that doesn't repeat uses all its cycles.
	public string MainCycleName => string.IsNullOrWhiteSpace(CycleName) ? "Year" : CycleName.Trim();

	public bool IsRoleCycle(string cycleTypeName) =>
		!CycleRepeatsYearly || string.Equals(cycleTypeName.Trim(), MainCycleName, StringComparison.OrdinalIgnoreCase);
}
