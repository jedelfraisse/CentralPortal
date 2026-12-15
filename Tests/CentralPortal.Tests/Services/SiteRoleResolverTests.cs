using CentralPortal.Tests.Support;
using SiteEngine.Enums;
using WebApp.Services;

namespace CentralPortal.Tests.Services;

// Role resolution decides who sees members-only content and who can edit a
// site, so its rules are pinned down here.
public class SiteRoleResolverTests : IDisposable
{
	private readonly TestDb _db = new();
	private readonly SiteRoleResolver _resolver;

	public SiteRoleResolverTests() => _resolver = new SiteRoleResolver(_db.Factory);

	public void Dispose() => _db.Dispose();

	[Fact]
	public async Task User_with_no_roles_is_a_viewer()
	{
		var unit = _db.AddSite();
		var user = _db.AddUser();

		Assert.Equal(SiteRole.Viewer, await _resolver.ResolveAsync(user, unit.Id));
	}

	[Fact]
	public async Task Unknown_user_is_a_viewer()
	{
		var unit = _db.AddSite();

		Assert.Equal(SiteRole.Viewer, await _resolver.ResolveAsync("no-such-user", unit.Id));
	}

	[Fact]
	public async Task Highest_role_on_the_site_wins()
	{
		var unit = _db.AddSite();
		var user = _db.AddUser();
		_db.GrantRole(user, unit.Id, SiteRole.Member);
		_db.GrantRole(user, unit.Id, SiteRole.Officer);

		Assert.Equal(SiteRole.Officer, await _resolver.ResolveAsync(user, unit.Id));
	}

	[Fact]
	public async Task Role_on_one_unit_does_not_apply_to_another()
	{
		var unitA = _db.AddSite("A");
		var unitB = _db.AddSite("B");
		var user = _db.AddUser();
		_db.GrantRole(user, unitA.Id, SiteRole.SiteAdmin);

		Assert.Equal(SiteRole.Viewer, await _resolver.ResolveAsync(user, unitB.Id));
	}

	// A parent's admins reach a child only through an explicit, visible
	// ParentAccessGrant (Administrative), at any depth. No grant, no access.
	[Fact]
	public async Task Parent_admins_reach_a_child_only_through_a_grant()
	{
		var council = _db.AddSite("Council");
		var school = _db.AddSite("School");
		var councilOrg = _db.OrganizationFor(council.Id);
		var schoolOrg = _db.OrganizationFor(school.Id);
		var user = _db.AddUser();
		_db.GrantRole(user, council.Id, SiteRole.SiteAdmin);

		Assert.Equal(SiteRole.Viewer, await _resolver.ResolveAsync(user, school.Id));

		_db.AddGrant(councilOrg, schoolOrg);
		Assert.Equal(SiteRole.SiteAdmin, await _resolver.ResolveAsync(user, school.Id));

		using (var db = _db.CreateContext())
		{
			db.ParentAccessGrants.RemoveRange(db.ParentAccessGrants);
			db.SaveChanges();
		}
		Assert.Equal(SiteRole.Viewer, await _resolver.ResolveAsync(user, school.Id));
	}

	[Fact]
	public async Task A_grant_can_skip_levels()
	{
		var state = _db.AddSite("State");
		var school = _db.AddSite("School");
		var user = _db.AddUser();
		_db.GrantRole(user, state.Id, SiteRole.SiteAdmin);
		_db.AddGrant(_db.OrganizationFor(state.Id), _db.OrganizationFor(school.Id));

		Assert.Equal(SiteRole.SiteAdmin, await _resolver.ResolveAsync(user, school.Id));
	}

	// Access through a grant doesn't pass on through another grant.
	[Fact]
	public async Task Grants_do_not_chain()
	{
		var state = _db.AddSite("State");
		var council = _db.AddSite("Council");
		var school = _db.AddSite("School");
		var user = _db.AddUser();
		_db.GrantRole(user, state.Id, SiteRole.SiteAdmin);
		_db.AddGrant(_db.OrganizationFor(state.Id), _db.OrganizationFor(council.Id));
		_db.AddGrant(_db.OrganizationFor(council.Id), _db.OrganizationFor(school.Id));

		Assert.Equal(SiteRole.SiteAdmin, await _resolver.ResolveAsync(user, council.Id));
		Assert.Equal(SiteRole.Viewer, await _resolver.ResolveAsync(user, school.Id));
	}

	[Theory]
	[InlineData(SiteRole.Member, AccessLevel.Administrative)]
	[InlineData(SiteRole.Officer, AccessLevel.Administrative)]
	[InlineData(SiteRole.SiteAdmin, AccessLevel.View)]
	[InlineData(SiteRole.SiteAdmin, AccessLevel.Participation)]
	public async Task Only_admins_of_the_parent_with_an_administrative_grant_are_admins(SiteRole role, AccessLevel level)
	{
		var council = _db.AddSite("Council");
		var school = _db.AddSite("School");
		var user = _db.AddUser();
		_db.GrantRole(user, council.Id, role);
		_db.AddGrant(_db.OrganizationFor(council.Id), _db.OrganizationFor(school.Id), level);

		Assert.Equal(SiteRole.Viewer, await _resolver.ResolveAsync(user, school.Id));
	}

	[Fact]
	public async Task A_group_without_a_website_can_have_roles()
	{
		var (typeId, levelId) = _db.AddOrganizationType();
		var org = _db.AddOrganization("Book Club", (typeId, levelId));
		var user = _db.AddUser();
		_db.GrantOrganizationRole(user, org.Id, SiteRole.Officer);

		Assert.Equal(SiteRole.Officer, await _resolver.ResolveForOrganizationAsync(user, org.Id));
	}

	[Fact]
	public async Task Global_admin_is_global_admin_on_every_site()
	{
		var portal = _db.AddPortalSite();
		var unit = _db.AddSite();
		var user = _db.AddUser();
		_db.GrantRole(user, portal.Id, SiteRole.SuperAdmin);

		Assert.Equal(SiteRole.SuperAdmin, await _resolver.ResolveAsync(user, unit.Id));
	}

	[Theory]
	[InlineData(SiteRole.Member)]
	[InlineData(SiteRole.SiteAdmin)]
	public async Task Other_portal_roles_stay_on_the_portal(SiteRole role)
	{
		var portal = _db.AddPortalSite();
		var unit = _db.AddSite();
		var user = _db.AddUser();
		_db.GrantRole(user, portal.Id, role);
		_db.OrganizationFor(unit.Id);

		Assert.Equal(SiteRole.Viewer, await _resolver.ResolveAsync(user, unit.Id));
		Assert.Equal(role, await _resolver.ResolveAsync(user, portal.Id));
	}

	// Deliberate (md/Roles.md "Cycles"): roles are one row per cycle, but last
	// cycle's roles keep counting until the group starts a new one, so nobody
	// is locked out on the first day of a school year. If this test fails,
	// that change should be intentional.
	[Fact]
	public async Task Roles_from_a_previous_cycle_count_until_the_group_starts_a_new_one()
	{
		var unit = _db.AddSite();
		var org = _db.OrganizationFor(unit.Id);
		var old = _db.AddCycle(_db.TypeOf(org), 2020);
		var user = _db.AddUser();
		_db.GrantRole(user, unit.Id, SiteRole.Member, old);

		Assert.Equal(SiteRole.Member, await _resolver.ResolveAsync(user, unit.Id));

		// The group starts a later cycle without them: their old role stops.
		var newer = _db.AddCycle(_db.TypeOf(org), 2021);
		_db.GrantRole(_db.AddUser("someone@example.com"), unit.Id, SiteRole.SiteAdmin, newer);
		Assert.Equal(SiteRole.Viewer, await _resolver.ResolveAsync(user, unit.Id));

		// An ongoing role (no cycle) always counts.
		_db.GrantRole(user, unit.Id, SiteRole.Officer);
		Assert.Equal(SiteRole.Officer, await _resolver.ResolveAsync(user, unit.Id));
	}

	[Fact]
	public void HighestRole_combines_portal_and_membership_roles() =>
		Assert.Equal(SiteRole.Officer, SiteRoleResolver.HighestRole(SiteRole.Viewer, [SiteRole.Member, null, SiteRole.Officer]));
}
