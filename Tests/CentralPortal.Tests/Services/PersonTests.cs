using CentralPortal.Tests.Support;
using EventHub;
using Microsoft.EntityFrameworkCore;
using SiteEngine.Enums;
using SiteEngine.Identity;
using SiteEngine.Tools;
using WebApp.Services;

namespace CentralPortal.Tests.Services;

// A Person isn't an Account (CLAUDE.md §0c): groups add people by email
// before they've signed up, one record per email, connected to their
// account when they first sign in; records with no account belong to the
// group that added them (md/DataRights.md).
public class PersonTests : IDisposable
{
	private readonly TestDb _db = new();
	private readonly RoleService _roles;
	private readonly SiteRoleResolver _resolver;
	private readonly OrganizationService _orgs;
	private readonly (int TypeId, Guid LevelId) _type;
	private readonly Guid _org;

	public PersonTests()
	{
		_roles = new RoleService(_db.Factory, new ToolRegistry([new EventHubManifest()]), new CycleService(_db.Factory, TimeProvider.System));
		_resolver = new SiteRoleResolver(_db.Factory);
		_orgs = new OrganizationService(_db.Factory);
		_type = _db.AddOrganizationType("Pool league");
		_org = _db.AddOrganization("Tuesday Nine-Ball", _type).Id;
	}

	public void Dispose() => _db.Dispose();

	// What sign-in does for a new email (PasswordlessSignInService).
	private string SignUp(string email)
	{
		using var db = _db.CreateContext();
		var account = new ApplicationUser { UserName = email, NormalizedUserName = email.ToUpperInvariant(), Email = email, NormalizedEmail = email.ToUpperInvariant() };
		db.Users.Add(account);
		db.SaveChanges();
		PersonLookup.ForNewAccountAsync(db, account.Id, email).GetAwaiter().GetResult();
		db.SaveChanges();
		return account.Id;
	}

	private Person PersonFor(string email)
	{
		using var db = _db.CreateContext();
		return db.People.Single(p => p.Email == email);
	}

	[Fact]
	public async Task A_group_can_give_a_role_to_someone_who_hasnt_signed_up()
	{
		Assert.True((await _roles.AssignAsync(_org, " Captain@Example.com ", new(SiteRole.Officer, null, null), name: "Pat Lee")).Success);

		var person = PersonFor("captain@example.com");
		Assert.Null(person.IdentityUserId);
		Assert.Equal(("Pat Lee", _org), (person.DisplayName, person.AddedByOrganizationId));

		var holder = Assert.Single((await _roles.GetOrganizationRolesAsync(_org))!.Holders);
		Assert.Equal(("Pat Lee", false), (holder.DisplayName, holder.HasAccount));
	}

	[Fact]
	public async Task Signing_in_connects_the_account_to_the_record_the_group_made()
	{
		await _roles.AssignAsync(_org, "captain@example.com", new(SiteRole.Officer, null, null), name: "Pat Lee");
		var recordId = PersonFor("captain@example.com").Id;

		var account = SignUp("captain@example.com");

		var person = PersonFor("captain@example.com");
		Assert.Equal((recordId, account, (Guid?)null), (person.Id, person.IdentityUserId, person.AddedByOrganizationId));
		Assert.Equal(SiteRole.Officer, await _resolver.ResolveForOrganizationAsync(account, _org));
		Assert.True(Assert.Single((await _roles.GetOrganizationRolesAsync(_org))!.Holders).HasAccount);
	}

	[Fact]
	public async Task One_record_per_email_across_groups_and_for_account_holders()
	{
		var other = _db.AddOrganization("Thursday Eight-Ball", _type).Id;
		await _roles.AssignAsync(_org, "player@example.com", new(SiteRole.Member, null, null));
		await _roles.AssignAsync(other, "PLAYER@example.com", new(SiteRole.Member, null, null));
		var account = _db.AddUser("member@example.com");
		await _roles.AssignAsync(_org, "member@example.com", new(SiteRole.Member, null, null));

		await using var db = _db.CreateContext();
		Assert.Equal(1, await db.People.CountAsync(p => p.Email == "player@example.com"));
		Assert.Equal(1, await db.People.CountAsync(p => p.Email == "member@example.com"));
		Assert.Equal(SiteRole.Member, await _resolver.ResolveForOrganizationAsync(account, _org));
	}

	[Fact]
	public async Task Removing_the_last_role_forgets_a_record_with_no_account()
	{
		await _roles.AssignAsync(_org, "gone@example.com", new(SiteRole.Member, null, null));
		_db.AddUser("kept@example.com");
		await _roles.AssignAsync(_org, "kept@example.com", new(SiteRole.Member, null, null));

		foreach (var h in (await _roles.GetOrganizationRolesAsync(_org))!.Holders)
			await _roles.UnassignAsync(_org, h.AssignmentId);

		await using var db = _db.CreateContext();
		Assert.False(await db.People.AnyAsync(p => p.Email == "gone@example.com"));
		Assert.True(await db.People.AnyAsync(p => p.Email == "kept@example.com"));
	}

	[Fact]
	public async Task Deleting_a_group_deletes_the_records_only_it_had()
	{
		var other = _db.AddOrganization("Thursday Eight-Ball", _type).Id;
		await _roles.AssignAsync(_org, "only-here@example.com", new(SiteRole.Member, null, null));
		await _roles.AssignAsync(_org, "both@example.com", new(SiteRole.Member, null, null));
		await _roles.AssignAsync(other, "both@example.com", new(SiteRole.Member, null, null));

		Assert.True((await _orgs.RetireOrganizationAsync(_org, "Test")).Success);
		Assert.True((await _orgs.DeleteOrganizationAsync(_org)).Success);

		await using var db = _db.CreateContext();
		Assert.False(await db.People.AnyAsync(p => p.Email == "only-here@example.com"));
		var both = await db.People.SingleAsync(p => p.Email == "both@example.com");
		Assert.Null(both.AddedByOrganizationId);
	}
}
