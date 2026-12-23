using Microsoft.EntityFrameworkCore;
using SiteEngine.Data;
using SiteEngine.Enums;

namespace WebApp.Services;

public record LevelTerms(Guid LevelId, string Name, int Rank, string? PluralName, string? IdentifierLabel)
{
	public string Plural => TerminologyService.Plural(Name, PluralName);
}

public record TypeTerminology(
	int OrganizationTypeId,
	IdentifierRequirement IdentifierRequirement, string? TypeIdentifierLabel,
	IdentifierRequirement MemberIdentifierRequirement, string? MemberIdentifierLabel,
	IReadOnlyList<LevelTerms> Levels,
	string? MemberName = null, string? MemberPluralName = null)
{
	// What an organization's ID is called at a given level ("PTA ID", "Troop Number").
	public string IdentifierLabelFor(Guid levelId) =>
		TerminologyService.IdentifierLabel(Levels.FirstOrDefault(l => l.LevelId == levelId)?.IdentifierLabel, TypeIdentifierLabel);
}

// What a hosted site's community calls things, for its layout and footer.
// ChildCount is how many child organizations are publicly listed under it:
// an organization site with any gets "Our {ChildLevelPlural}" in its menu
// and on its home page, at any level.
public record SiteTerms(
	string LevelName, string? IdentifierLabel, string? IdentifierValue, string? ChildLevelPlural,
	Guid OrganizationId = default, int ChildCount = 0, string? TypeName = null,
	string MemberName = "Member", string MembersName = "Members",
	OrganizationKind Kind = OrganizationKind.CommunityGroup, int OrganizationTypeId = 0)
{
	public bool HasChildren => ChildCount > 0;

	// "Schools", "Troops"; plain "Groups" when the type has no lower level.
	public string ChildrenName => ChildLevelPlural ?? "Groups";
}

// Each Organization Type's own words: what a group at each level is called
// (singular and plural), what its ID is called, and what a member's ID is
// called. The portal shows these instead of its internal names ("Local
// Unit", "Division", "PTA ID") so a Scout troop sees "Troop" and "Troop
// Number" and a PTA sees "School" and "PTA ID". See CLAUDE.md §0a.
public class TerminologyService(IDbContextFactory<AppDbContext> dbFactory)
{
	private readonly IDbContextFactory<AppDbContext> _dbFactory = dbFactory;

	public const int MaxLabelLength = 100;

	public static string Plural(string name, string? plural)
	{
		if (!string.IsNullOrWhiteSpace(plural))
			return plural.Trim();
		if (string.IsNullOrEmpty(name))
			return name;
		return SiteEngine.Entities.OrganizationType.PluralOf(name);
	}

	// What a member is called, singular and plural ("Customer", "Customers").
	public static string MemberWord(string? memberName) =>
		new SiteEngine.Entities.OrganizationType { MemberName = memberName }.MemberWord;

	public static string MembersWord(string? memberName, string? memberPluralName) =>
		new SiteEngine.Entities.OrganizationType { MemberName = memberName, MemberPluralName = memberPluralName }.MembersWord;

	public static string IdentifierLabel(string? levelLabel, string? typeLabel) =>
		!string.IsNullOrWhiteSpace(levelLabel) ? levelLabel.Trim()
		: !string.IsNullOrWhiteSpace(typeLabel) ? typeLabel.Trim()
		: "ID";

	public async Task<TypeTerminology?> GetAsync(int organizationTypeId, CancellationToken cancellationToken = default)
	{
		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
		var type = await db.OrganizationTypes.FirstOrDefaultAsync(t => t.Id == organizationTypeId, cancellationToken);
		if (type is null)
			return null;

		var levels = await db.OrganizationLevels
			.Where(l => l.OrganizationTypeId == organizationTypeId)
			.OrderBy(l => l.Rank)
			.Select(l => new LevelTerms(l.Id, l.Name, l.Rank, l.PluralName, l.IdentifierLabel))
			.ToListAsync(cancellationToken);

		return new TypeTerminology(type.Id, type.IdentifierRequirement, type.IdentifierLabel,
			type.MemberIdentifierRequirement, type.MemberIdentifierLabel, levels,
			type.MemberName, type.MemberPluralName);
	}

	// Saves the plural names and ID labels per level, and the member ID setting.
	// Level names themselves are edited on the Levels tab.
	public async Task<OrgOpResult> SaveAsync(TypeTerminology terms, CancellationToken cancellationToken = default)
	{
		var labels = terms.Levels.SelectMany(l => new[] { l.PluralName, l.IdentifierLabel })
			.Append(terms.MemberIdentifierLabel).Append(terms.MemberName).Append(terms.MemberPluralName);
		if (labels.Any(l => (l?.Trim().Length ?? 0) > MaxLabelLength))
			return new(false, $"Names can be at most {MaxLabelLength} characters.");

		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
		var type = await db.OrganizationTypes.FirstOrDefaultAsync(t => t.Id == terms.OrganizationTypeId, cancellationToken);
		if (type is null)
			return new(false, "That Organization Type no longer exists.");

		type.MemberIdentifierRequirement = terms.MemberIdentifierRequirement;
		type.MemberIdentifierLabel = Clean(terms.MemberIdentifierLabel);
		// "Member" and its automatic plural are the defaults: don't store them.
		var memberName = Clean(terms.MemberName);
		type.MemberName = memberName == "Member" ? null : memberName;
		var memberPlural = Clean(terms.MemberPluralName);
		type.MemberPluralName = memberPlural is not null && memberPlural == Plural(memberName ?? "Member", null) ? null : memberPlural;

		var levels = await db.OrganizationLevels
			.Where(l => l.OrganizationTypeId == terms.OrganizationTypeId)
			.ToListAsync(cancellationToken);
		foreach (var level in levels)
		{
			if (terms.Levels.FirstOrDefault(l => l.LevelId == level.Id) is not { } edit)
				continue;
			var plural = Clean(edit.PluralName);
			// Don't store a plural that's just the automatic one.
			level.PluralName = plural is not null && plural == Plural(level.Name, null) ? null : plural;
			level.IdentifierLabel = Clean(edit.IdentifierLabel);
			level.UpdatedAtUtc = DateTimeOffset.UtcNow;
		}

		await db.SaveChangesAsync(cancellationToken);
		return new(true, null);
	}

	private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

	// The terms a hosted site's layout needs. Null when the site has no
	// Organization yet (the layout then falls back to its legacy wording).
	public async Task<SiteTerms?> GetSiteTermsAsync(Guid siteId, CancellationToken cancellationToken = default)
	{
		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
		var org = await db.Organizations
			.Where(o => o.SiteId == siteId)
			.Select(o => new
			{
				o.Id,
				o.IdentifierValue,
				o.OrganizationTypeId,
				LevelName = o.OrganizationLevel.Name,
				LevelRank = o.OrganizationLevel.Rank,
				LevelIdLabel = o.OrganizationLevel.IdentifierLabel,
				TypeIdLabel = o.OrganizationType.IdentifierLabel,
				o.OrganizationType.IdentifierRequirement,
				TypeName = o.OrganizationType.Name,
				o.OrganizationType.MemberName,
				o.OrganizationType.MemberPluralName,
				o.OrganizationType.Kind,
			})
			.FirstOrDefaultAsync(cancellationToken);
		if (org is null)
			return null;

		// What its children are called: the level its listed child
		// organizations actually sit at (a state PTA's councils, a council's
		// schools), else the type's next level down.
		var children = db.Organizations.Where(c => c.ParentOrganizationId == org.Id && c.Visibility == OrganizationVisibility.Public);
		var childCount = await children.CountAsync(cancellationToken);
		var child = await children
			.OrderBy(c => c.OrganizationLevel.Rank)
			.Select(c => new { c.OrganizationLevel.Name, c.OrganizationLevel.PluralName })
			.FirstOrDefaultAsync(cancellationToken)
			?? await db.OrganizationLevels
				.Where(l => l.OrganizationTypeId == org.OrganizationTypeId && l.Rank > org.LevelRank)
				.OrderBy(l => l.Rank)
				.Select(l => new { l.Name, l.PluralName })
				.FirstOrDefaultAsync(cancellationToken);

		var usesId = org.IdentifierRequirement != IdentifierRequirement.NotUsed && !string.IsNullOrWhiteSpace(org.IdentifierValue);
		return new SiteTerms(
			org.LevelName,
			usesId ? IdentifierLabel(org.LevelIdLabel, org.TypeIdLabel) : null,
			usesId ? org.IdentifierValue : null,
			child is null ? null : Plural(child.Name, child.PluralName),
			org.Id, childCount, org.TypeName,
			MemberWord(org.MemberName), MembersWord(org.MemberName, org.MemberPluralName), org.Kind, org.OrganizationTypeId);
	}

	// The level name each site's community uses ("School", "Troop"), for
	// lists that mix sites, like the Dashboard's memberships.
	public async Task<Dictionary<Guid, string>> GetLevelNamesForSitesAsync(IEnumerable<Guid> siteIds, CancellationToken cancellationToken = default)
	{
		var ids = siteIds.Distinct().ToList();
		if (ids.Count == 0)
			return new();
		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
		return await db.Organizations
			.Where(o => o.SiteId != null && ids.Contains(o.SiteId.Value))
			.Select(o => new { SiteId = o.SiteId!.Value, o.OrganizationLevel.Name })
			.ToDictionaryAsync(x => x.SiteId, x => x.Name, cancellationToken);
	}
}
