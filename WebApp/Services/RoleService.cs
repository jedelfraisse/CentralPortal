using Microsoft.EntityFrameworkCore;
using SiteEngine;
using SiteEngine.Data;
using SiteEngine.Entities;
using SiteEngine.Enums;
using SiteEngine.Identity;
using SiteEngine.Tools;

namespace WebApp.Services;

// Roles (md/Roles.md). Code defines actions: each tool declares permission
// keys in its manifest and checks only those. Data defines roles: an access
// level plus extra actions.
//  - Premade roles (TypeRole) come with an Organization Type and are
//    read-only to groups.
//  - A group's own roles (CustomRole) are new, or a copy of a premade role
//    that the group changed. A copy remembers the premade role as it was, so
//    later changes to the premade role can be offered, never applied on
//    their own.
//  - People get actions only through roles (OrganizationRole).
public class RoleService(IDbContextFactory<AppDbContext> dbFactory, ToolRegistry registry)
{
	// The levels a role can give. Viewer is "signed in, no role"; Global
	// Admin is a platform role, never a group's.
	public static readonly SiteRole[] Levels = [SiteRole.Member, SiteRole.Officer, SiteRole.SiteAdmin];

	public static string LevelName(SiteRole level) => level switch
	{
		SiteRole.Viewer => "Signed in",
		SiteRole.Member => "Member",
		SiteRole.Officer => "Officer",
		SiteRole.SiteAdmin => "Admin",
		SiteRole.SuperAdmin => "Global Admin",
		_ => level.ToString(),
	};

	// ------------------------------------------------------------------
	// Actions
	// ------------------------------------------------------------------

	public sealed record RoleAction(string Key, string Description, string ToolName, string ToolDisplayName, SiteRole MinimumRole);

	// Every action in this build, by tool. Website actions join when its
	// page editor is built; today editing a site is its Admins' job.
	public IReadOnlyList<RoleAction> Actions() =>
		registry.Tools
			.SelectMany(t => t.Manifest.Permissions.Select(p =>
				new RoleAction(p.Key, p.Description, t.Name, t.Manifest.DisplayName, p.MinimumRole)))
			.ToList();

	// The actions a level brings on its own.
	public IReadOnlyList<RoleAction> ActionsForLevel(SiteRole level) =>
		Actions().Where(a => level >= a.MinimumRole).ToList();

	// ------------------------------------------------------------------
	// Premade roles (a type's)
	// ------------------------------------------------------------------

	public sealed record RoleView(Guid Id, string Key, string Name, string? Description, SiteRole AccessLevel,
		IReadOnlyList<string> Actions, int SortOrder, int HolderCount);

	public sealed record RoleInput(string Name, string? Description, SiteRole AccessLevel, IEnumerable<string> Actions,
		string? Key = null, int SortOrder = 0);

	public sealed record RoleResult(bool Success, string? Error, Guid? Id = null)
	{
		public static RoleResult Fail(string error) => new(false, error);
	}

	public async Task<List<RoleView>> GetTypeRolesAsync(int organizationTypeId, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var roles = await db.TypeRoles.AsNoTracking()
			.Where(r => r.OrganizationTypeId == organizationTypeId)
			.OrderBy(r => r.SortOrder).ThenBy(r => r.Name)
			.ToListAsync(ct);
		var ids = roles.Select(r => r.Id).ToList();
		var holders = await db.OrganizationRoles
			.Where(a => a.TypeRoleId != null && ids.Contains(a.TypeRoleId.Value))
			.GroupBy(a => a.TypeRoleId!.Value)
			.Select(g => new { g.Key, Count = g.Count() })
			.ToDictionaryAsync(x => x.Key, x => x.Count, ct);
		return roles.Select(r => View(r, holders.GetValueOrDefault(r.Id))).ToList();
	}

	public async Task<RoleResult> SaveTypeRoleAsync(int organizationTypeId, Guid? id, RoleInput input, CancellationToken ct = default)
	{
		var name = input.Name.Trim();
		if (name.Length == 0)
			return RoleResult.Fail("Give the role a name.");
		if (!Levels.Contains(input.AccessLevel))
			return RoleResult.Fail("Pick Member, Officer or Admin.");

		await using var db = await dbFactory.CreateDbContextAsync(ct);
		if (!await db.OrganizationTypes.AnyAsync(t => t.Id == organizationTypeId, ct))
			return RoleResult.Fail("Organization Type not found.");

		var others = await db.TypeRoles.Where(r => r.OrganizationTypeId == organizationTypeId && r.Id != id).ToListAsync(ct);
		if (others.Any(r => string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase)))
			return RoleResult.Fail($"This type already has a role called {name}.");

		TypeRole role;
		if (id is null)
		{
			var key = string.IsNullOrWhiteSpace(input.Key) ? OrganizationType.KeyFrom(name) : input.Key.Trim();
			if (!OrganizationType.IsValidKey(key))
				return RoleResult.Fail("A key is letters and digits only, e.g. Treasurer.");
			if (others.Any(r => r.Key == key))
				return RoleResult.Fail($"This type already has a role with the key {key}.");
			role = new TypeRole
			{
				OrganizationTypeId = organizationTypeId, Key = key,
				SortOrder = input.SortOrder != 0 ? input.SortOrder : others.Count == 0 ? 1 : others.Max(r => r.SortOrder) + 1,
			};
			db.TypeRoles.Add(role);
		}
		else
		{
			role = await db.TypeRoles.FirstOrDefaultAsync(r => r.Id == id && r.OrganizationTypeId == organizationTypeId, ct)
				?? throw new InvalidOperationException("Role not found.");
			role.SortOrder = input.SortOrder;
		}

		role.Name = name;
		role.Description = Clean(input.Description);
		role.AccessLevel = input.AccessLevel;
		role.Actions = RoleActions.Format(input.Actions);
		role.UpdatedAtUtc = DateTimeOffset.UtcNow;
		await db.SaveChangesAsync(ct);
		return new RoleResult(true, null, role.Id);
	}

	// A premade role someone holds can't go; copies of it stay, as the
	// group's own roles, and stop offering changes.
	public async Task<RoleResult> DeleteTypeRoleAsync(Guid id, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var role = await db.TypeRoles.FirstOrDefaultAsync(r => r.Id == id, ct);
		if (role is null)
			return RoleResult.Fail("Role not found.");

		var held = await db.OrganizationRoles.CountAsync(a => a.TypeRoleId == id, ct);
		if (held > 0)
			return RoleResult.Fail($"{held} {(held == 1 ? "person holds" : "people hold")} {role.Name}. Groups need to move them to another role first.");

		foreach (var copy in await db.CustomRoles.Where(c => c.CopiedFromTypeRoleId == id).ToListAsync(ct))
		{
			copy.CopiedFromTypeRoleId = null;
			copy.CopiedActions = null;
			copy.CopiedAccessLevel = null;
		}
		db.TypeRoles.Remove(role);
		await db.SaveChangesAsync(ct);
		return new RoleResult(true, null);
	}

	// ------------------------------------------------------------------
	// A group's roles
	// ------------------------------------------------------------------

	// What changed in the premade role since the group copied it (or last
	// looked at its changes).
	public sealed record PremadeChanges(IReadOnlyList<string> ActionsAdded, IReadOnlyList<string> ActionsRemoved, SiteRole? NewAccessLevel)
	{
		public bool Any => ActionsAdded.Count > 0 || ActionsRemoved.Count > 0 || NewAccessLevel is not null;
	}

	public sealed record OwnRoleView(Guid Id, string Name, string? Description, SiteRole AccessLevel, IReadOnlyList<string> Actions,
		Guid? CopiedFromId, string? CopiedFromName, PremadeChanges? Changes, int HolderCount);

	public sealed record HolderView(Guid AssignmentId, string Email, string DisplayName, string RoleName, string SchoolYear);

	public sealed record OrganizationRoles(Guid OrganizationId, int TypeId, string TypeName,
		List<RoleView> Premade, List<OwnRoleView> Own, List<HolderView> Holders);

	public async Task<OrganizationRoles?> GetOrganizationRolesAsync(Guid organizationId, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var org = await db.Organizations.AsNoTracking()
			.Where(o => o.Id == organizationId)
			.Select(o => new { o.Id, TypeId = o.OrganizationTypeId, TypeName = o.OrganizationType.Name })
			.FirstOrDefaultAsync(ct);
		if (org is null)
			return null;

		var premade = await db.TypeRoles.AsNoTracking()
			.Where(r => r.OrganizationTypeId == org.TypeId)
			.OrderBy(r => r.SortOrder).ThenBy(r => r.Name)
			.ToListAsync(ct);
		var own = await db.CustomRoles.AsNoTracking()
			.Where(r => r.OrganizationId == organizationId)
			.OrderBy(r => r.Name)
			.ToListAsync(ct);
		var assignments = await db.OrganizationRoles.AsNoTracking()
			.Where(a => a.OrganizationId == organizationId)
			.Select(a => new
			{
				a.Id, a.Role, a.TypeRoleId, a.CustomRoleId, a.SchoolYear,
				Email = a.SiteUser.PreferredEmail ?? a.SiteUser.IdentityUser.Email ?? "",
				a.SiteUser.DisplayName,
				TypeRoleName = a.TypeRole != null ? a.TypeRole.Name : null,
				CustomRoleName = a.CustomRole != null ? a.CustomRole.Name : null,
			})
			.ToListAsync(ct);

		// Premade roles from another type (the group changed type) still name
		// their holders here.
		var holders = assignments
			.Select(a => new HolderView(a.Id, a.Email, a.DisplayName ?? a.Email,
				a.CustomRoleName ?? a.TypeRoleName ?? LevelName(a.Role ?? SiteRole.Member), a.SchoolYear))
			.OrderBy(h => h.RoleName).ThenBy(h => h.Email)
			.ToList();

		var premadeById = await db.TypeRoles.AsNoTracking()
			.Where(r => own.Select(o => o.CopiedFromTypeRoleId).Contains(r.Id))
			.ToDictionaryAsync(r => r.Id, ct);

		return new OrganizationRoles(org.Id, org.TypeId, org.TypeName,
			premade.Select(r => View(r, assignments.Count(a => a.TypeRoleId == r.Id))).ToList(),
			own.Select(r =>
			{
				var source = r.CopiedFromTypeRoleId is { } sid ? premadeById.GetValueOrDefault(sid) : null;
				return new OwnRoleView(r.Id, r.Name, r.Description, r.AccessLevel, RoleActions.Parse(r.Actions).ToList(),
					source?.Id, source?.Name, source is null ? null : ChangesSince(r, source),
					assignments.Count(a => a.CustomRoleId == r.Id));
			}).ToList(),
			holders);
	}

	public static PremadeChanges ChangesSince(CustomRole copy, TypeRole premade)
	{
		var then = RoleActions.Parse(copy.CopiedActions);
		var now = RoleActions.Parse(premade.Actions);
		return new PremadeChanges(
			now.Except(then).ToList(),
			then.Except(now).ToList(),
			copy.CopiedAccessLevel is { } level && level != premade.AccessLevel ? premade.AccessLevel : null);
	}

	// Copies a premade role into the group's own, to change. The copy's name
	// is the premade role's; the group can rename it.
	public async Task<RoleResult> CopyPremadeAsync(Guid organizationId, Guid typeRoleId, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var premade = await db.TypeRoles.AsNoTracking().FirstOrDefaultAsync(r => r.Id == typeRoleId, ct);
		if (premade is null)
			return RoleResult.Fail("Role not found.");

		var names = await db.CustomRoles.Where(r => r.OrganizationId == organizationId).Select(r => r.Name).ToListAsync(ct);
		var name = premade.Name;
		for (var n = 2; names.Contains(name, StringComparer.OrdinalIgnoreCase); n++)
			name = $"{premade.Name} ({n})";

		var copy = new CustomRole
		{
			OrganizationId = organizationId,
			Name = name,
			Description = premade.Description,
			AccessLevel = premade.AccessLevel,
			Actions = premade.Actions,
			CopiedFromTypeRoleId = premade.Id,
			CopiedActions = premade.Actions,
			CopiedAccessLevel = premade.AccessLevel,
		};
		db.CustomRoles.Add(copy);
		await db.SaveChangesAsync(ct);
		return new RoleResult(true, null, copy.Id);
	}

	public async Task<RoleResult> SaveOwnRoleAsync(Guid organizationId, Guid? id, RoleInput input, CancellationToken ct = default)
	{
		var name = input.Name.Trim();
		if (name.Length == 0)
			return RoleResult.Fail("Give the role a name.");
		if (!Levels.Contains(input.AccessLevel))
			return RoleResult.Fail("Pick Member, Officer or Admin.");

		await using var db = await dbFactory.CreateDbContextAsync(ct);
		if (await db.CustomRoles.AnyAsync(r => r.OrganizationId == organizationId && r.Id != id && r.Name.ToLower() == name.ToLower(), ct))
			return RoleResult.Fail($"This group already has a role called {name}.");

		CustomRole role;
		if (id is null)
		{
			role = new CustomRole { OrganizationId = organizationId };
			db.CustomRoles.Add(role);
		}
		else
		{
			role = await db.CustomRoles.FirstOrDefaultAsync(r => r.Id == id && r.OrganizationId == organizationId, ct)
				?? throw new InvalidOperationException("Role not found.");
		}

		role.Name = name;
		role.Description = Clean(input.Description);
		role.AccessLevel = input.AccessLevel;
		role.Actions = RoleActions.Format(input.Actions);
		await db.SaveChangesAsync(ct);
		return new RoleResult(true, null, role.Id);
	}

	public async Task<RoleResult> DeleteOwnRoleAsync(Guid organizationId, Guid id, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var role = await db.CustomRoles.FirstOrDefaultAsync(r => r.Id == id && r.OrganizationId == organizationId, ct);
		if (role is null)
			return RoleResult.Fail("Role not found.");
		var held = await db.OrganizationRoles.CountAsync(a => a.CustomRoleId == id, ct);
		if (held > 0)
			return RoleResult.Fail($"{held} {(held == 1 ? "person holds" : "people hold")} {role.Name}. Remove them from it first.");
		db.CustomRoles.Remove(role);
		await db.SaveChangesAsync(ct);
		return new RoleResult(true, null);
	}

	// Brings the chosen premade changes into the copy. Changes not chosen
	// aren't offered again: afterwards the copy is "up to date" with the
	// premade role as it is now.
	public async Task<RoleResult> TakePremadeChangesAsync(Guid organizationId, Guid id, IEnumerable<string> addActions,
		IEnumerable<string> removeActions, bool takeAccessLevel, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var copy = await db.CustomRoles.FirstOrDefaultAsync(r => r.Id == id && r.OrganizationId == organizationId, ct);
		var premade = copy?.CopiedFromTypeRoleId is { } sid ? await db.TypeRoles.FirstOrDefaultAsync(r => r.Id == sid, ct) : null;
		if (copy is null || premade is null)
			return RoleResult.Fail("Role not found.");

		var changes = ChangesSince(copy, premade);
		var actions = RoleActions.Parse(copy.Actions);
		actions.UnionWith(addActions.Where(changes.ActionsAdded.Contains));
		actions.ExceptWith(removeActions.Where(changes.ActionsRemoved.Contains));
		copy.Actions = RoleActions.Format(actions);
		if (takeAccessLevel && changes.NewAccessLevel is { } level)
			copy.AccessLevel = level;

		copy.CopiedActions = premade.Actions;
		copy.CopiedAccessLevel = premade.AccessLevel;
		await db.SaveChangesAsync(ct);
		return new RoleResult(true, null);
	}

	// ------------------------------------------------------------------
	// Who holds what
	// ------------------------------------------------------------------

	// Which role an assignment gives: a level alone, a premade role or one
	// of the group's own.
	public sealed record RoleChoice(SiteRole? Level, Guid? TypeRoleId, Guid? CustomRoleId)
	{
		public string Value => Level is { } l ? $"level:{(int)l}" : TypeRoleId is { } t ? $"premade:{t}" : $"own:{CustomRoleId}";

		public static RoleChoice? Parse(string? value)
		{
			var parts = (value ?? "").Split(':', 2);
			if (parts.Length != 2)
				return null;
			return parts[0] switch
			{
				"level" when int.TryParse(parts[1], out var l) && Levels.Contains((SiteRole)l) => new RoleChoice((SiteRole)l, null, null),
				"premade" when Guid.TryParse(parts[1], out var t) => new RoleChoice(null, t, null),
				"own" when Guid.TryParse(parts[1], out var c) => new RoleChoice(null, null, c),
				_ => null,
			};
		}
	}

	public async Task<RoleResult> AssignAsync(Guid organizationId, string email, RoleChoice choice, string? schoolYear = null, CancellationToken ct = default)
	{
		var normalized = email.Trim().ToUpperInvariant();
		if (normalized.Length == 0)
			return RoleResult.Fail("Enter the person's email.");

		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var org = await db.Organizations.AsNoTracking()
			.Where(o => o.Id == organizationId)
			.Select(o => new { TypeId = o.OrganizationTypeId })
			.FirstOrDefaultAsync(ct);
		if (org is null)
			return RoleResult.Fail("Group not found.");

		var userId = await db.SiteUsers
			.Where(u => u.IdentityUser.NormalizedEmail == normalized)
			.Select(u => (Guid?)u.Id)
			.FirstOrDefaultAsync(ct);
		if (userId is null)
			return RoleResult.Fail($"No one has signed up with {email.Trim()} yet. They need an account first.");

		if (choice.TypeRoleId is { } t && !await db.TypeRoles.AnyAsync(r => r.Id == t && r.OrganizationTypeId == org.TypeId, ct))
			return RoleResult.Fail("That premade role isn't one of this group's type.");
		if (choice.CustomRoleId is { } c && !await db.CustomRoles.AnyAsync(r => r.Id == c && r.OrganizationId == organizationId, ct))
			return RoleResult.Fail("Role not found.");

		var year = string.IsNullOrWhiteSpace(schoolYear) ? SchoolYear.Current() : schoolYear.Trim();
		if (await db.OrganizationRoles.AnyAsync(a => a.OrganizationId == organizationId && a.SiteUserId == userId
			&& a.Role == choice.Level && a.TypeRoleId == choice.TypeRoleId && a.CustomRoleId == choice.CustomRoleId
			&& a.SchoolYear == year, ct))
			return RoleResult.Fail("They already hold that role.");

		var assignment = new OrganizationRole
		{
			OrganizationId = organizationId,
			SiteUserId = userId.Value,
			Role = choice.Level,
			TypeRoleId = choice.TypeRoleId,
			CustomRoleId = choice.CustomRoleId,
			SchoolYear = year,
		};
		db.OrganizationRoles.Add(assignment);
		await db.SaveChangesAsync(ct);
		return new RoleResult(true, null, assignment.Id);
	}

	public async Task<RoleResult> UnassignAsync(Guid organizationId, Guid assignmentId, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var assignment = await db.OrganizationRoles.FirstOrDefaultAsync(a => a.Id == assignmentId && a.OrganizationId == organizationId, ct);
		if (assignment is null)
			return RoleResult.Fail("Not found.");
		db.OrganizationRoles.Remove(assignment);
		await db.SaveChangesAsync(ct);
		return new RoleResult(true, null);
	}

	// Who holds a role, by the premade role's Key: the premade role itself or
	// the group's copy of it. How a type's rules (later) find "the
	// Treasurer" without naming anyone, whatever the group calls the role.
	public async Task<List<Guid>> HoldersAsync(Guid organizationId, string roleKey, string? schoolYear = null, CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var typeId = await db.Organizations.Where(o => o.Id == organizationId)
			.Select(o => o.OrganizationTypeId).FirstOrDefaultAsync(ct);
		var premadeId = await db.TypeRoles.Where(r => r.OrganizationTypeId == typeId && r.Key == roleKey)
			.Select(r => (Guid?)r.Id).FirstOrDefaultAsync(ct);
		if (premadeId is null)
			return [];

		var year = schoolYear ?? SchoolYear.Current();
		return await db.OrganizationRoles
			.Where(a => a.OrganizationId == organizationId && a.SchoolYear == year
				&& (a.TypeRoleId == premadeId || (a.CustomRole != null && a.CustomRole.CopiedFromTypeRoleId == premadeId)))
			.Select(a => a.SiteUserId)
			.Distinct()
			.ToListAsync(ct);
	}

	// ------------------------------------------------------------------
	// Overview (Global Admin → Roles & Permissions)
	// ------------------------------------------------------------------

	public sealed record TypeRoles(int TypeId, string TypeName, List<RoleView> Roles);

	public sealed record GroupRoleView(Guid OrganizationId, string OrganizationName, OwnRoleView Role);

	public sealed record Overview(int GlobalAdmins, int PortalAdmins, List<TypeRoles> ByType, List<GroupRoleView> GroupRoles);

	public async Task<Overview> GetOverviewAsync(CancellationToken ct = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(ct);
		var platform = await db.PlatformRoles.GroupBy(r => r.Role).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);

		var types = await db.OrganizationTypes.AsNoTracking().OrderBy(t => t.SortOrder).ThenBy(t => t.Name)
			.Select(t => new { t.Id, t.Name }).ToListAsync(ct);
		var byType = new List<TypeRoles>();
		foreach (var t in types)
			byType.Add(new TypeRoles(t.Id, t.Name, await GetTypeRolesAsync(t.Id, ct)));

		var orgIds = await db.CustomRoles.Select(r => r.OrganizationId).Distinct().ToListAsync(ct);
		var names = await db.Organizations.Where(o => orgIds.Contains(o.Id)).ToDictionaryAsync(o => o.Id, o => o.Name, ct);
		var groupRoles = new List<GroupRoleView>();
		foreach (var orgId in orgIds)
		{
			var roles = await GetOrganizationRolesAsync(orgId, ct);
			if (roles is null)
				continue;
			groupRoles.AddRange(roles.Own.Select(r => new GroupRoleView(orgId, names.GetValueOrDefault(orgId) ?? "", r)));
		}

		return new Overview(
			platform.FirstOrDefault(p => p.Key == SiteRole.SuperAdmin)?.Count ?? 0,
			platform.FirstOrDefault(p => p.Key == SiteRole.SiteAdmin)?.Count ?? 0,
			byType,
			groupRoles.OrderBy(g => g.OrganizationName).ThenBy(g => g.Role.Name).ToList());
	}

	private static RoleView View(TypeRole r, int holders) =>
		new(r.Id, r.Key, r.Name, r.Description, r.AccessLevel, RoleActions.Parse(r.Actions).ToList(), r.SortOrder, holders);

	private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
