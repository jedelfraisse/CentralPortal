using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using SiteEngine.Data;
using SiteEngine.Entities;
using SiteEngine.Enums;
using SiteEngine.Identity;

namespace WebApp.Services;

// An Organization Type as a package: its description, status, levels, Info
// fields, cycles and premade roles, matched across databases by Key. Live is where types
// are edited; dev and stage use Copy from live, which adds and updates but
// never removes anything a group here might be using. md/OrganizationTypes.md.
public class OrganizationTypePackageService(IDbContextFactory<AppDbContext> dbFactory)
{
	// What copying would do to one type: new here, or the parts that differ.
	public sealed record TypeChange(string Key, string Name, bool IsNew, List<string> Details);

	public sealed record SyncPreview(List<TypeChange> Changes, List<string> OnlyHere, List<string> Conflicts);

	// ------------------------------------------------------------------
	// Export (/api/organization-types/export)
	// ------------------------------------------------------------------

	// Hidden types only for a caller that proved the shared ToolSync:Token.
	public async Task<List<OrganizationTypePackage>> ExportAsync(bool includeHidden, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var types = await db.OrganizationTypes.AsNoTracking()
			.Where(t => includeHidden || t.IsVisible)
			.OrderBy(t => t.SortOrder).ThenBy(t => t.Key)
			.ToListAsync(ct);
		var ids = types.Select(t => t.Id).ToList();
		var levels = await db.OrganizationLevels.AsNoTracking().Where(l => ids.Contains(l.OrganizationTypeId)).ToListAsync(ct);
		var fields = await db.OrganizationTypeInfoFields.AsNoTracking().Where(f => ids.Contains(f.OrganizationTypeId)).ToListAsync(ct);
		var cycles = await db.OperationalCycles.AsNoTracking().Where(c => ids.Contains(c.OrganizationTypeId)).ToListAsync(ct);
		var roles = await db.TypeRoles.AsNoTracking().Where(r => ids.Contains(r.OrganizationTypeId)).ToListAsync(ct);
		var boxes = await db.TypeHomeBoxes.AsNoTracking().Where(b => ids.Contains(b.OrganizationTypeId)).ToListAsync(ct);
		var menu = await db.TypeSiteSections.AsNoTracking().Where(m => ids.Contains(m.OrganizationTypeId)).ToListAsync(ct);

		return types.Select(t => OrganizationTypePackage.From(t,
			levels.Where(l => l.OrganizationTypeId == t.Id),
			fields.Where(f => f.OrganizationTypeId == t.Id),
			cycles.Where(c => c.OrganizationTypeId == t.Id),
			roles.Where(r => r.OrganizationTypeId == t.Id),
			boxes.Where(b => b.OrganizationTypeId == t.Id),
			menu.Where(m => m.OrganizationTypeId == t.Id))).ToList();
	}

	// ------------------------------------------------------------------
	// Copy from live
	// ------------------------------------------------------------------

	public async Task<SyncPreview> PreviewAsync(IReadOnlyList<OrganizationTypePackage> remote, CancellationToken ct = default)
	{
		// Run the copy on a context that is never saved: the preview is exactly
		// what Apply would do.
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		return await MergeAsync(db, remote, ct);
	}

	// Returns the types added or changed.
	public async Task<int> ApplyAsync(IReadOnlyList<OrganizationTypePackage> remote, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var result = await MergeAsync(db, remote, ct);
		await db.SaveChangesAsync(ct);
		return result.Changes.Count;
	}

	private static async Task<SyncPreview> MergeAsync(AppDbContext db, IReadOnlyList<OrganizationTypePackage> remote, CancellationToken ct)
	{
		var types = await db.OrganizationTypes.ToListAsync(ct);
		var levels = await db.OrganizationLevels.ToListAsync(ct);
		var fields = await db.OrganizationTypeInfoFields.ToListAsync(ct);
		var cycles = await db.OperationalCycles.ToListAsync(ct);
		var roles = await db.TypeRoles.ToListAsync(ct);
		var boxes = await db.TypeHomeBoxes.ToListAsync(ct);
		var menu = await db.TypeSiteSections.ToListAsync(ct);

		var changes = new List<TypeChange>();
		var conflicts = new List<string>();

		foreach (var package in remote.Where(p => OrganizationType.IsValidKey(p.Key)))
		{
			var type = types.FirstOrDefault(t => t.Key == package.Key);
			var details = new List<string>();
			var isNew = type is null;

			if (type is null)
			{
				// Same name under another key: leave both alone and say so.
				if (types.FirstOrDefault(t => string.Equals(t.Name, package.Name, StringComparison.OrdinalIgnoreCase)) is { } sameName)
				{
					conflicts.Add($"{package.Name}: live's key is {package.Key}, but here it's {sameName.Key}. Change one so they match, then copy again.");
					continue;
				}
				type = new OrganizationType { Key = package.Key };
				db.OrganizationTypes.Add(type);
				types.Add(type);
			}

			Set(details, "name", type.Name, package.Name.Trim(), v => type.Name = v);
			Set(details, "description", type.Description, package.Description.Trim(), v => type.Description = v);
			Set(details, "icon", type.IconClass, Clean(package.IconClass), v => type.IconClass = v);
			Set(details, "order", type.SortOrder, package.SortOrder, v => type.SortOrder = v);
			Set(details, "status", type.Status, ReleaseStatus.Normalize(package.Status), v => type.Status = v);
			Set(details, "shown", type.IsVisible, package.IsVisible, v => type.IsVisible = v);
			Set(details, "organization ID", type.IdentifierRequirement, package.IdentifierRequirement, v => type.IdentifierRequirement = v);
			Set(details, "ID label", type.IdentifierLabel, Clean(package.IdentifierLabel), v => type.IdentifierLabel = v);
			Set(details, "member ID", type.MemberIdentifierRequirement, package.MemberIdentifierRequirement, v => type.MemberIdentifierRequirement = v);
			Set(details, "member ID label", type.MemberIdentifierLabel, Clean(package.MemberIdentifierLabel), v => type.MemberIdentifierLabel = v);
			Set(details, "for", type.Kind, package.Kind, v => type.Kind = v);
			Set(details, "member name", type.MemberName, Clean(package.MemberName), v => type.MemberName = v);
			Set(details, "members name", type.MemberPluralName, Clean(package.MemberPluralName), v => type.MemberPluralName = v);
			Set(details, "default theme", type.DefaultThemeKey, Clean(package.DefaultThemeKey), v => type.DefaultThemeKey = v);
			Set(details, "default look", type.DefaultLayout, SiteLayouts.IsKnown(package.DefaultLayout) ? package.DefaultLayout : null, v => type.DefaultLayout = v);
			if (package.LogoRule is { } logoRule)
				Set(details, "logo", type.LogoRule, logoRule, v => type.LogoRule = v);
			Set(details, "cycles repeat", type.CycleRepeatsYearly, package.CycleRepeatsYearly, v => type.CycleRepeatsYearly = v);
			Set(details, "cycle name", type.CycleName, Clean(package.CycleName), v => type.CycleName = v);
			Set(details, "cycle start", (type.CycleStartMonth, type.CycleStartDay), (package.CycleStartMonth, package.CycleStartDay),
				v => (type.CycleStartMonth, type.CycleStartDay) = v);
			Set(details, "cycle label", type.CycleLabelStyle, package.CycleLabelStyle, v => type.CycleLabelStyle = v);

			// Levels, by name. One only here stays: a group may be using it.
			foreach (var l in package.Levels.Where(l => !string.IsNullOrWhiteSpace(l.Name)))
			{
				var level = levels.FirstOrDefault(x => x.OrganizationType == type && string.Equals(x.Name, l.Name.Trim(), StringComparison.OrdinalIgnoreCase));
				var levelDetails = new List<string>();
				if (level is null)
				{
					level = new OrganizationLevel { OrganizationType = type, Name = l.Name.Trim() };
					db.OrganizationLevels.Add(level);
					levels.Add(level);
				}
				Set(levelDetails, "", level.PluralName, Clean(l.PluralName), v => level.PluralName = v);
				Set(levelDetails, "", level.IdentifierLabel, Clean(l.IdentifierLabel), v => level.IdentifierLabel = v);
				Set(levelDetails, "", level.Rank, l.Rank, v => level.Rank = v);
				Set(levelDetails, "", level.IsSiteEligible, l.IsSiteEligible, v => level.IsSiteEligible = v);
				if (db.Entry(level).State == EntityState.Added)
					details.Add($"level {level.Name} added");
				else if (levelDetails.Count > 0)
				{
					details.Add($"level {level.Name} changed");
					level.UpdatedAtUtc = DateTimeOffset.UtcNow;
				}
			}

			// Info fields, by field key.
			foreach (var f in package.InfoFields.Where(f => !string.IsNullOrWhiteSpace(f.FieldKey)))
			{
				var field = fields.FirstOrDefault(x => x.OrganizationType == type && x.FieldKey == f.FieldKey);
				var fieldDetails = new List<string>();
				if (field is null)
				{
					field = new OrganizationTypeInfoField { OrganizationType = type, FieldKey = f.FieldKey };
					db.OrganizationTypeInfoFields.Add(field);
					fields.Add(field);
				}
				Set(fieldDetails, "", field.Label, Clean(f.Label), v => field.Label = v);
				Set(fieldDetails, "", field.ShowOnProfile, f.ShowOnProfile, v => field.ShowOnProfile = v);
				Set(fieldDetails, "", field.ShowOnCard, f.ShowOnCard, v => field.ShowOnCard = v);
				Set(fieldDetails, "", field.SortOrder, f.SortOrder, v => field.SortOrder = v);
				if (db.Entry(field).State == EntityState.Added)
					details.Add($"Info field {f.FieldKey} added");
				else if (fieldDetails.Count > 0)
					details.Add($"Info field {f.FieldKey} changed");
			}

			// Cycles, by label and kind.
			foreach (var c in package.Cycles.Where(c => !string.IsNullOrWhiteSpace(c.DisplayLabel)))
			{
				var cycle = cycles.FirstOrDefault(x => x.OrganizationType == type && x.DisplayLabel == c.DisplayLabel && x.CycleTypeName == c.CycleTypeName);
				var cycleDetails = new List<string>();
				if (cycle is null)
				{
					cycle = new OperationalCycle { OrganizationType = type, DisplayLabel = c.DisplayLabel, CycleTypeName = c.CycleTypeName };
					db.OperationalCycles.Add(cycle);
					cycles.Add(cycle);
				}
				Set(cycleDetails, "", cycle.StartDate, c.StartDate, v => cycle.StartDate = v);
				Set(cycleDetails, "", cycle.EndDate, c.EndDate, v => cycle.EndDate = v);
				if (db.Entry(cycle).State == EntityState.Added)
					details.Add($"cycle {c.DisplayLabel} added");
				else if (cycleDetails.Count > 0)
					details.Add($"cycle {c.DisplayLabel} changed");
			}

			// Premade roles, by key. A group here may hold one only here, so
			// those stay. Copies groups made pick up the changes as offers.
			foreach (var r in package.Roles.Where(r => OrganizationType.IsValidKey(r.Key) && !string.IsNullOrWhiteSpace(r.Name)))
			{
				var role = roles.FirstOrDefault(x => x.OrganizationType == type && x.Key == r.Key);
				var roleDetails = new List<string>();
				if (role is null)
				{
					role = new TypeRole { OrganizationType = type, Key = r.Key };
					db.TypeRoles.Add(role);
					roles.Add(role);
				}
				Set(roleDetails, "", role.Name, r.Name.Trim(), v => role.Name = v);
				Set(roleDetails, "", role.Description, Clean(r.Description), v => role.Description = v);
				Set(roleDetails, "", role.AccessLevel, r.AccessLevel, v => role.AccessLevel = v);
				Set(roleDetails, "", role.Actions, RoleActions.Format(r.Actions), v => role.Actions = v);
				Set(roleDetails, "", role.SortOrder, r.SortOrder, v => role.SortOrder = v);
				Set(roleDetails, "", role.IsOngoing, r.IsOngoing, v => role.IsOngoing = v);
				if (db.Entry(role).State == EntityState.Added)
					details.Add($"role {role.Name} added");
				else if (roleDetails.Count > 0)
				{
					details.Add($"role {role.Name} changed");
					role.UpdatedAtUtc = DateTimeOffset.UtcNow;
				}
			}

			// Suggested home boxes, by key. One only here stays.
			foreach (var b in package.HomeBoxes.Where(b => OrganizationType.IsValidKey(b.Key) && !string.IsNullOrWhiteSpace(b.Title)))
			{
				var box = boxes.FirstOrDefault(x => x.OrganizationType == type && x.Key == b.Key);
				var boxDetails = new List<string>();
				if (box is null)
				{
					box = new TypeHomeBox { OrganizationType = type, Key = b.Key };
					db.TypeHomeBoxes.Add(box);
					boxes.Add(box);
				}
				Set(boxDetails, "", box.Title, b.Title.Trim(), v => box.Title = v);
				Set(boxDetails, "", box.Hint, Clean(b.Hint), v => box.Hint = v);
				Set(boxDetails, "", box.Example, Clean(b.Example), v => box.Example = v);
				Set(boxDetails, "", box.SortOrder, b.SortOrder, v => box.SortOrder = v);
				if (db.Entry(box).State == EntityState.Added)
					details.Add($"home box {box.Title} added");
				else if (boxDetails.Count > 0)
				{
					details.Add($"home box {box.Title} changed");
					box.UpdatedAtUtc = DateTimeOffset.UtcNow;
				}
			}

			// Starter menu sections, by key. One only here stays.
			foreach (var m in package.MenuSections.Where(m => OrganizationType.IsValidKey(m.Key) && !string.IsNullOrWhiteSpace(m.Title) && !string.IsNullOrWhiteSpace(m.Slug)))
			{
				var section = menu.FirstOrDefault(x => x.OrganizationType == type && x.Key == m.Key);
				var sectionDetails = new List<string>();
				if (section is null)
				{
					section = new TypeSiteSection { OrganizationType = type, Key = m.Key };
					db.TypeSiteSections.Add(section);
					menu.Add(section);
				}
				Set(sectionDetails, "", section.Kind, m.Kind, v => section.Kind = v);
				Set(sectionDetails, "", section.Title, m.Title.Trim(), v => section.Title = v);
				Set(sectionDetails, "", section.Slug, m.Slug.Trim().ToLowerInvariant(), v => section.Slug = v);
				Set(sectionDetails, "", section.Intro, Clean(m.Intro), v => section.Intro = v);
				Set(sectionDetails, "", section.SortOrder, m.SortOrder, v => section.SortOrder = v);
				if (db.Entry(section).State == EntityState.Added)
					details.Add($"menu section {section.Title} added");
				else if (sectionDetails.Count > 0)
				{
					details.Add($"menu section {section.Title} changed");
					section.UpdatedAtUtc = DateTimeOffset.UtcNow;
				}
			}

			if (isNew)
				changes.Add(new TypeChange(type.Key, type.Name, true, details.Where(d => d.EndsWith(" added")).ToList()));
			else if (details.Count > 0)
				changes.Add(new TypeChange(type.Key, type.Name, false, details));
		}

		var onlyHere = types
			.Where(t => db.Entry(t).State != EntityState.Added && !remote.Any(r => r.Key == t.Key))
			.Select(t => t.Name).OrderBy(n => n).ToList();
		return new SyncPreview(changes, onlyHere, conflicts);
	}

	// Sets a value when it differs, noting what changed.
	private static void Set<T>(List<string> details, string what, T current, T wanted, Action<T> set)
	{
		if (EqualityComparer<T>.Default.Equals(current, wanted))
			return;
		set(wanted);
		details.Add(what);
	}

	private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

	// Reads another site's /api/organization-types/export (live, normally).
	public static async Task<List<OrganizationTypePackage>> FetchAsync(HttpClient http, string sourceUrl, string? token, CancellationToken ct = default)
	{
		using var request = new HttpRequestMessage(HttpMethod.Get, sourceUrl.TrimEnd('/') + "/api/organization-types/export");
		if (!string.IsNullOrEmpty(token))
			request.Headers.Add(ToolListingService.ExportTokenHeader, token);
		using var response = await http.SendAsync(request, ct);
		response.EnsureSuccessStatusCode();
		await using var stream = await response.Content.ReadAsStreamAsync(ct);
		return await JsonSerializer.DeserializeAsync<List<OrganizationTypePackage>>(stream, Json, ct) ?? [];
	}

	public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
	{
		WriteIndented = true,
		Converters = { new JsonStringEnumConverter() },
	};
}

// One Organization Type and everything that describes it, as plain data.
public sealed record OrganizationTypePackage
{
	public string Key { get; init; } = string.Empty;
	public string Name { get; init; } = string.Empty;
	public string Description { get; init; } = string.Empty;
	public string? IconClass { get; init; }
	public int SortOrder { get; init; }
	public string Status { get; init; } = ReleaseStatus.Concept;
	public bool IsVisible { get; init; }
	public IdentifierRequirement IdentifierRequirement { get; init; }
	public string? IdentifierLabel { get; init; }
	public IdentifierRequirement MemberIdentifierRequirement { get; init; }
	public string? MemberIdentifierLabel { get; init; }

	// Community group or business, and what members are called. Missing
	// from an older live: community group, "Member" / "Members".
	public OrganizationKind Kind { get; init; }
	public string? MemberName { get; init; }
	public string? MemberPluralName { get; init; }

	public List<Level> Levels { get; init; } = [];
	public List<InfoField> InfoFields { get; init; } = [];
	public List<Cycle> Cycles { get; init; } = [];
	public List<Role> Roles { get; init; } = [];

	// Suggested home page boxes. Missing from an older live: none.
	public List<HomeBox> HomeBoxes { get; init; } = [];

	// The website starter: default look (null: by kind), logo rule and the
	// menu a new site starts with (none: the built-in one for its kind).
	// Missing from an older live: by kind, logo unchanged, built-in menu.
	public string? DefaultLayout { get; init; }
	public string? DefaultThemeKey { get; init; }
	// Null (an older live): left as it is here, so a PTA keeps its logo.
	public TypeLogoRule? LogoRule { get; init; }
	public List<MenuSection> MenuSections { get; init; } = [];

	// How its cycles repeat (CycleSchedule). Missing from an older live: off.
	public bool CycleRepeatsYearly { get; init; }
	public string? CycleName { get; init; }
	public int CycleStartMonth { get; init; } = 1;
	public int CycleStartDay { get; init; } = 1;
	public CycleLabelStyle CycleLabelStyle { get; init; }

	public sealed record Level(string Name, string? PluralName, string? IdentifierLabel, int Rank, bool IsSiteEligible);
	public sealed record InfoField(string FieldKey, string? Label, bool ShowOnProfile, bool ShowOnCard, int SortOrder);
	public sealed record Cycle(string CycleTypeName, string DisplayLabel, DateTimeOffset StartDate, DateTimeOffset EndDate);
	public sealed record Role(string Key, string Name, string? Description, SiteRole AccessLevel, List<string> Actions, int SortOrder, bool IsOngoing = false);
	public sealed record HomeBox(string Key, string Title, string? Hint, string? Example, int SortOrder);
	public sealed record MenuSection(string Key, SectionKind Kind, string Title, string Slug, string? Intro, int SortOrder);

	public static OrganizationTypePackage From(OrganizationType t, IEnumerable<OrganizationLevel> levels,
		IEnumerable<OrganizationTypeInfoField> fields, IEnumerable<OperationalCycle> cycles, IEnumerable<TypeRole> roles,
		IEnumerable<TypeHomeBox>? boxes = null, IEnumerable<TypeSiteSection>? menu = null) => new()
	{
		Key = t.Key, Name = t.Name, Description = t.Description, IconClass = t.IconClass, SortOrder = t.SortOrder,
		Status = t.Status, IsVisible = t.IsVisible,
		IdentifierRequirement = t.IdentifierRequirement, IdentifierLabel = t.IdentifierLabel,
		MemberIdentifierRequirement = t.MemberIdentifierRequirement, MemberIdentifierLabel = t.MemberIdentifierLabel,
		Kind = t.Kind, MemberName = t.MemberName, MemberPluralName = t.MemberPluralName,
		DefaultLayout = t.DefaultLayout, DefaultThemeKey = t.DefaultThemeKey, LogoRule = t.LogoRule,
		MenuSections = (menu ?? []).OrderBy(m => m.SortOrder).ThenBy(m => m.Key)
			.Select(m => new MenuSection(m.Key, m.Kind, m.Title, m.Slug, m.Intro, m.SortOrder)).ToList(),
		Levels = levels.OrderBy(l => l.Rank).Select(l => new Level(l.Name, l.PluralName, l.IdentifierLabel, l.Rank, l.IsSiteEligible)).ToList(),
		InfoFields = fields.OrderBy(f => f.SortOrder).Select(f => new InfoField(f.FieldKey, f.Label, f.ShowOnProfile, f.ShowOnCard, f.SortOrder)).ToList(),
		Cycles = cycles.OrderBy(c => c.StartDate).Select(c => new Cycle(c.CycleTypeName, c.DisplayLabel, c.StartDate, c.EndDate)).ToList(),
		Roles = roles.OrderBy(r => r.SortOrder).ThenBy(r => r.Key)
			.Select(r => new Role(r.Key, r.Name, r.Description, r.AccessLevel, RoleActions.Parse(r.Actions).ToList(), r.SortOrder, r.IsOngoing)).ToList(),
		HomeBoxes = (boxes ?? []).OrderBy(b => b.SortOrder).ThenBy(b => b.Key)
			.Select(b => new HomeBox(b.Key, b.Title, b.Hint, b.Example, b.SortOrder)).ToList(),
		CycleRepeatsYearly = t.CycleRepeatsYearly, CycleName = t.CycleName, CycleStartMonth = t.CycleStartMonth,
		CycleStartDay = t.CycleStartDay, CycleLabelStyle = t.CycleLabelStyle,
	};
}
