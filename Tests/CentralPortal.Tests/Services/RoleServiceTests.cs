using CentralPortal.Tests.Support;
using EventHub;
using Microsoft.EntityFrameworkCore;
using SiteEngine;
using SiteEngine.Enums;
using SiteEngine.Tools;
using WebApp.Services;

namespace CentralPortal.Tests.Services;

// Roles (md/Roles.md): code defines actions, data defines roles. Premade
// roles are read-only to groups; a group copies one to change it, and is
// offered the premade role's later changes, never given them on its own.
public class RoleServiceTests : IDisposable
{
	private const string View = EventHubManifest.Keys.View;
	private const string Manage = EventHubManifest.Keys.Manage;

	private readonly TestDb _db = new();
	private readonly RoleService _roles;
	private readonly SiteRoleResolver _resolver;
	private readonly (int TypeId, Guid LevelId) _pta;
	private readonly Guid _org;

	public RoleServiceTests()
	{
		_roles = new RoleService(_db.Factory, new ToolRegistry([new EventHubManifest()]), new CycleService(_db.Factory, TimeProvider.System));
		_resolver = new SiteRoleResolver(_db.Factory);
		_pta = _db.AddOrganizationType("PTA");
		_org = _db.AddOrganization("Luxford PTA", _pta).Id;
	}

	public void Dispose() => _db.Dispose();

	private async Task<Guid> PremadeAsync(string name, SiteRole level, params string[] actions) =>
		(await _roles.SaveTypeRoleAsync(_pta.TypeId, null, new(name, null, level, actions))).Id!.Value;

	[Fact]
	public void Actions_come_from_tool_manifests_and_levels_bring_their_own()
	{
		// EventHub's, then the Website's (part of Central Portal, in every build).
		Assert.Equal([View, Manage, WebsiteManifest.Keys.PostContent, WebsiteManifest.Keys.EditHomeBoxes, WebsiteManifest.Keys.EditSchedule, WebsiteManifest.Keys.EditPages, WebsiteManifest.Keys.EditMenu], _roles.Actions().Select(a => a.Key));
		Assert.Empty(_roles.ActionsForLevel(SiteRole.Member));
		Assert.Equal([View, WebsiteManifest.Keys.PostContent, WebsiteManifest.Keys.EditHomeBoxes, WebsiteManifest.Keys.EditSchedule], _roles.ActionsForLevel(SiteRole.Officer).Select(a => a.Key));
		Assert.Equal(7, _roles.ActionsForLevel(SiteRole.SiteAdmin).Count);
	}

	[Fact]
	public async Task A_premade_role_gets_a_key_from_its_name_and_names_are_unique_per_type()
	{
		await PremadeAsync("Check-in person", SiteRole.Member, View);
		var role = Assert.Single(await _roles.GetTypeRolesAsync(_pta.TypeId));
		Assert.Equal("CheckInPerson", role.Key);
		Assert.Equal([View], role.Actions);

		Assert.False((await _roles.SaveTypeRoleAsync(_pta.TypeId, null, new("check-in person", null, SiteRole.Member, []))).Success);
		Assert.False((await _roles.SaveTypeRoleAsync(_pta.TypeId, null, new("Odd", null, SiteRole.Member, [], Key: "Has space"))).Success);
		Assert.False((await _roles.SaveTypeRoleAsync(_pta.TypeId, null, new("Boss", null, SiteRole.SuperAdmin, []))).Success);
	}

	[Fact]
	public async Task A_role_gives_its_holders_its_level_and_its_actions()
	{
		var checkIn = await PremadeAsync("Check-in person", SiteRole.Member, Manage);
		var user = _db.AddUser("door@example.com");

		Assert.True((await _roles.AssignAsync(_org, "door@example.com", new(null, checkIn, null))).Success);

		Assert.Equal(SiteRole.Member, await _resolver.ResolveForOrganizationAsync(user, _org));
		Assert.Equal([Manage], await _resolver.ActionsInOrganizationAsync(user, _org));

		// Another group's roles give nothing here.
		var other = _db.AddOrganization("Other PTA", _pta).Id;
		Assert.Empty(await _resolver.ActionsInOrganizationAsync(user, other));
		Assert.Equal(SiteRole.Viewer, await _resolver.ResolveForOrganizationAsync(user, other));
	}

	[Fact]
	public async Task Role_ids_name_the_premade_or_own_roles_a_person_holds_here()
	{
		var editor = await PremadeAsync("Page editor", SiteRole.Member);
		var user = _db.AddUser("pages@example.com");

		Assert.True((await _roles.AssignAsync(_org, "pages@example.com", new(null, editor, null))).Success);

		Assert.Equal([editor], await _resolver.RoleIdsInOrganizationAsync(user, _org));
		Assert.Empty(await _resolver.RoleIdsInOrganizationAsync(user, _db.AddOrganization("Other PTA", _pta).Id));
	}

	[Fact]
	public async Task An_admin_role_on_a_parent_reaches_a_child_only_through_a_grant()
	{
		var president = await PremadeAsync("President", SiteRole.SiteAdmin);
		var council = _db.AddOrganization("Council", _pta).Id;
		var user = _db.AddUser("president@example.com");
		await _roles.AssignAsync(council, "president@example.com", new(null, president, null));

		Assert.Equal(SiteRole.Viewer, await _resolver.ResolveForOrganizationAsync(user, _org));
		_db.AddGrant(council, _org);
		Assert.Equal(SiteRole.SiteAdmin, await _resolver.ResolveForOrganizationAsync(user, _org));
	}

	[Fact]
	public async Task Assigning_needs_an_email_and_a_role_of_this_group()
	{
		var premade = await PremadeAsync("Treasurer", SiteRole.Officer);
		Assert.False((await _roles.AssignAsync(_org, "not an email", new(null, premade, null))).Success);

		_db.AddUser("t@example.com");
		var otherType = _db.AddOrganizationType("Scouts");
		var scoutRole = (await _roles.SaveTypeRoleAsync(otherType.TypeId, null, new("Cubmaster", null, SiteRole.Officer, []))).Id!.Value;
		Assert.False((await _roles.AssignAsync(_org, "t@example.com", new(null, scoutRole, null))).Success);

		Assert.True((await _roles.AssignAsync(_org, "T@Example.com", new(null, premade, null))).Success);
		Assert.False((await _roles.AssignAsync(_org, "t@example.com", new(null, premade, null))).Success);

		var view = await _roles.GetOrganizationRolesAsync(_org);
		var holder = Assert.Single(view!.Holders);
		Assert.Equal("Treasurer", holder.RoleName);
		Assert.Equal("Ongoing", holder.CycleLabel); // this test type has no cycles
	}

	[Fact]
	public async Task A_copy_is_the_groups_own_and_is_offered_the_premade_roles_later_changes()
	{
		var president = await PremadeAsync("President", SiteRole.Officer, View);
		var copyId = (await _roles.CopyPremadeAsync(_org, president)).Id!.Value;

		// The group changes its copy; that isn't a premade change.
		await _roles.SaveOwnRoleAsync(_org, copyId, new("Co-President", null, SiteRole.Officer, [View, Manage]));
		var copy = Assert.Single((await _roles.GetOrganizationRolesAsync(_org))!.Own);
		Assert.Equal("President", copy.CopiedFromName);
		Assert.False(copy.Changes!.Any);

		// We change the premade role: the copy is offered it, not given it.
		await _roles.SaveTypeRoleAsync(_pta.TypeId, president, new("President", null, SiteRole.SiteAdmin, [Manage]));
		copy = Assert.Single((await _roles.GetOrganizationRolesAsync(_org))!.Own);
		Assert.Equal([Manage], copy.Changes!.ActionsAdded);
		Assert.Equal([View], copy.Changes.ActionsRemoved);
		Assert.Equal(SiteRole.SiteAdmin, copy.Changes.NewAccessLevel);
		Assert.Equal(SiteRole.Officer, copy.AccessLevel);

		// The group takes the level only; what it left unticked isn't offered again.
		await _roles.TakePremadeChangesAsync(_org, copyId, [], [], takeAccessLevel: true);
		copy = Assert.Single((await _roles.GetOrganizationRolesAsync(_org))!.Own);
		Assert.Equal(SiteRole.SiteAdmin, copy.AccessLevel);
		Assert.Equal([Manage, View], copy.Actions.Order(StringComparer.Ordinal));
		Assert.False(copy.Changes!.Any);

		// The premade role itself never changed for the group's sake.
		var premade = Assert.Single(await _roles.GetTypeRolesAsync(_pta.TypeId));
		Assert.Equal([Manage], premade.Actions);
	}

	[Fact]
	public async Task Taking_one_change_removes_an_action_the_premade_role_dropped()
	{
		var chair = await PremadeAsync("Chair", SiteRole.Member, View, Manage);
		var copyId = (await _roles.CopyPremadeAsync(_org, chair)).Id!.Value;
		await _roles.SaveTypeRoleAsync(_pta.TypeId, chair, new("Chair", null, SiteRole.Member, [View]));

		await _roles.TakePremadeChangesAsync(_org, copyId, [], [Manage], takeAccessLevel: false);
		var copy = Assert.Single((await _roles.GetOrganizationRolesAsync(_org))!.Own);
		Assert.Equal([View], copy.Actions);
	}

	[Fact]
	public async Task Copying_twice_numbers_the_name_and_own_names_are_unique()
	{
		var president = await PremadeAsync("President", SiteRole.SiteAdmin);
		await _roles.CopyPremadeAsync(_org, president);
		await _roles.CopyPremadeAsync(_org, president);
		var names = (await _roles.GetOrganizationRolesAsync(_org))!.Own.Select(r => r.Name);
		Assert.Equal(["President", "President (2)"], names);

		Assert.False((await _roles.SaveOwnRoleAsync(_org, null, new("president", null, SiteRole.Member, []))).Success);
	}

	[Fact]
	public async Task A_held_role_cant_be_deleted_and_deleting_a_premade_role_keeps_copies()
	{
		var president = await PremadeAsync("President", SiteRole.SiteAdmin);
		_db.AddUser("p@example.com");
		await _roles.AssignAsync(_org, "p@example.com", new(null, president, null));
		await _roles.CopyPremadeAsync(_org, president);

		Assert.False((await _roles.DeleteTypeRoleAsync(president)).Success);

		var assignment = Assert.Single((await _roles.GetOrganizationRolesAsync(_org))!.Holders);
		await _roles.UnassignAsync(_org, assignment.AssignmentId);
		Assert.True((await _roles.DeleteTypeRoleAsync(president)).Success);

		var copy = Assert.Single((await _roles.GetOrganizationRolesAsync(_org))!.Own);
		Assert.Null(copy.CopiedFromName);
		Assert.Null(copy.Changes);
	}

	[Fact]
	public async Task Holders_are_found_by_the_premade_roles_key_even_in_a_renamed_copy()
	{
		var treasurer = await PremadeAsync("Treasurer", SiteRole.Officer);
		var copyId = (await _roles.CopyPremadeAsync(_org, treasurer)).Id!.Value;
		await _roles.SaveOwnRoleAsync(_org, copyId, new("Finance Officer", null, SiteRole.Officer, []));
		_db.AddUser("money@example.com");
		await _roles.AssignAsync(_org, "money@example.com", new(null, null, copyId));

		var holders = await _roles.HoldersAsync(_org, "Treasurer");
		Assert.Single(holders);
		Assert.Empty(await _roles.HoldersAsync(_org, "President"));
	}

	[Fact]
	public async Task Premade_roles_travel_with_the_type_package()
	{
		await PremadeAsync("Treasurer", SiteRole.Officer, View);
		var packages = new OrganizationTypePackageService(_db.Factory);
		var exported = await packages.ExportAsync(includeHidden: true);
		var role = Assert.Single(Assert.Single(exported).Roles);
		Assert.Equal(("Treasurer", SiteRole.Officer), (role.Key, role.AccessLevel));

		using var dev = new TestDb();
		var devPackages = new OrganizationTypePackageService(dev.Factory);
		await devPackages.ApplyAsync(exported);
		await using (var db = dev.CreateContext())
			Assert.Equal(View, (await db.TypeRoles.SingleAsync()).Actions);

		// Changed on live: updated here, matched by key, nothing added twice.
		var changed = exported.Select(p => p with { Roles = [role with { Name = "Finance Officer", Actions = [View, Manage] }] }).ToList();
		var preview = await devPackages.PreviewAsync(changed);
		Assert.Contains("role Finance Officer changed", Assert.Single(preview.Changes).Details);
		await devPackages.ApplyAsync(changed);
		await using (var db = dev.CreateContext())
		{
			var copied = await db.TypeRoles.SingleAsync();
			Assert.Equal(("Treasurer", "Finance Officer"), (copied.Key, copied.Name));
			Assert.Equal("EventHub.Manage,EventHub.View", copied.Actions);
		}
	}

	[Fact]
	public void Role_choices_round_trip()
	{
		var id = Guid.NewGuid();
		foreach (var choice in new RoleService.RoleChoice[] { new(SiteRole.Officer, null, null), new(null, id, null), new(null, null, id) })
			Assert.Equal(choice, RoleService.RoleChoice.Parse(choice.Value));
		Assert.Null(RoleService.RoleChoice.Parse("level:5"));
		Assert.Null(RoleService.RoleChoice.Parse("nonsense"));
	}
}
