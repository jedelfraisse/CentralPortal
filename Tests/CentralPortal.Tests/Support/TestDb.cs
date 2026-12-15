using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SiteEngine;
using SiteEngine.Data;
using SiteEngine.Entities;
using SiteEngine.Enums;
using SiteEngine.Identity;

namespace CentralPortal.Tests.Support;

// A fresh, isolated database per test: SQLite in-memory, kept alive by one
// open connection for the TestDb's lifetime. Exposes an IDbContextFactory so
// services are constructed exactly as Program.cs builds them.
//
// SQLite is not SQL Server — it's here for fast service-logic tests, not to
// prove SQL Server-specific behavior (filtered indexes, column types). Use it
// for "does the service return the right rows", not "does the migration run".
public sealed class TestDb : IDisposable
{
	private readonly SqliteConnection _connection;

	public IDbContextFactory<AppDbContext> Factory { get; }

	public TestDb()
	{
		_connection = new SqliteConnection("DataSource=:memory:");
		_connection.Open();

		var options = new DbContextOptionsBuilder<AppDbContext>()
			.UseSqlite(_connection)
			.Options;

		Factory = new TestDbContextFactory(options);

		using var db = Factory.CreateDbContext();
		db.Database.EnsureCreated();
	}

	public AppDbContext CreateContext() => Factory.CreateDbContext();

	// A site with no Organization; link one with OrganizationFor or by
	// setting Organization.SiteId.
	public Site AddSite(string name = "Test Middle School", SiteType type = SiteType.Organization)
	{
		using var db = CreateContext();
		var site = new Site
		{
			SiteName = name,
			SiteType = type,
			// PtaId is unique; give each site its own 8-digit value.
			PtaId = Random.Shared.Next(10_000_000, 99_999_999).ToString(),
		};
		db.Sites.Add(site);
		db.SaveChanges();
		return site;
	}

	// The Central Portal site itself, at its well-known id (where Global
	// Admin, i.e. SuperAdmin, is assigned).
	public Site AddPortalSite()
	{
		using var db = CreateContext();
		var site = new Site
		{
			Id = SeedData.DefaultPortalSiteId,
			SiteName = "Central Portal",
			SiteType = SiteType.Portal,
			PtaId = "00000000",
		};
		db.Sites.Add(site);
		db.SaveChanges();
		return site;
	}

	// Creates an Identity user plus its Person profile; returns the Identity
	// user id (what SiteRoleResolver takes).
	public string AddUser(string email = "parent@example.com", string? displayName = null)
	{
		using var db = CreateContext();
		var identity = new ApplicationUser
		{
			UserName = email,
			NormalizedUserName = email.ToUpperInvariant(),
			Email = email,
			NormalizedEmail = email.ToUpperInvariant(),
		};
		db.Users.Add(identity);
		db.People.Add(new Person { IdentityUser = identity, Email = email.ToLowerInvariant(), DisplayName = displayName ?? email });
		db.SaveChanges();
		return identity.Id;
	}

	// A role "on a site": a platform role on the Portal, otherwise a role in
	// the site's Organization (created here if the site doesn't have one yet).
	public void GrantRole(string identityUserId, Guid siteId, SiteRole role, Guid? cycleId = null)
	{
		if (siteId == SeedData.DefaultPortalSiteId)
		{
			using var db = CreateContext();
			db.PlatformRoles.Add(new PlatformRole
			{
				PersonId = db.People.Single(u => u.IdentityUserId == identityUserId).Id,
				Role = role,
			});
			db.SaveChanges();
			return;
		}

		GrantOrganizationRole(identityUserId, OrganizationFor(siteId), role, cycleId);
	}

	// No cycle: an ongoing role, which always counts.
	public void GrantOrganizationRole(string identityUserId, Guid organizationId, SiteRole role, Guid? cycleId = null)
	{
		using var db = CreateContext();
		db.OrganizationRoles.Add(new OrganizationRole
		{
			OrganizationId = organizationId,
			PersonId = db.People.Single(u => u.IdentityUserId == identityUserId).Id,
			Role = role,
			OperationalCycleId = cycleId,
		});
		db.SaveChanges();
	}

	// The site's Organization; one is created (and linked) if it has none.
	public Guid OrganizationFor(Guid siteId)
	{
		using var db = CreateContext();
		if (db.Organizations.Where(o => o.SiteId == siteId).Select(o => (Guid?)o.Id).FirstOrDefault() is { } existing)
			return existing;

		var type = db.OrganizationTypes.FirstOrDefault();
		var level = type is null ? null : db.OrganizationLevels.FirstOrDefault(l => l.OrganizationTypeId == type.Id);
		if (type is null || level is null)
		{
			type = new OrganizationType { Key = "TestType", Name = "Test type", Description = "Test type" };
			level = new OrganizationLevel { OrganizationType = type, Name = "Group", Rank = 1, IsSiteEligible = true };
			db.OrganizationLevels.Add(level);
		}

		var site = db.Sites.Single(s => s.Id == siteId);
		var org = new Organization { Name = site.SiteName, OrganizationType = type, OrganizationLevel = level, SiteId = siteId };
		db.Organizations.Add(org);
		db.SaveChanges();
		return org.Id;
	}

	public void AddGrant(Guid parentOrganizationId, Guid childOrganizationId, AccessLevel level = AccessLevel.Administrative)
	{
		using var db = CreateContext();
		db.ParentAccessGrants.Add(new ParentAccessGrant
		{
			ParentOrganizationId = parentOrganizationId,
			ChildOrganizationId = childOrganizationId,
			AccessLevel = level,
		});
		db.SaveChanges();
	}

	// An Organization Type with one level; returns both ids for AddOrganization.
	public (int TypeId, Guid LevelId) AddOrganizationType(string name = "PTA", string levelName = "Unit")
	{
		using var db = CreateContext();
		var type = new OrganizationType { Key = OrganizationType.KeyFrom(name), Name = name, Description = $"{name} description" };
		var level = new OrganizationLevel { OrganizationType = type, Name = levelName, Rank = 1, IsSiteEligible = true };
		db.OrganizationLevels.Add(level);
		db.SaveChanges();
		return (type.Id, level.Id);
	}

	public Organization AddOrganization(
		string name, (int TypeId, Guid LevelId) type,
		OrganizationVisibility visibility = OrganizationVisibility.Public, string? identifier = null)
	{
		using var db = CreateContext();
		var org = new Organization
		{
			Name = name,
			OrganizationTypeId = type.TypeId,
			OrganizationLevelId = type.LevelId,
			Visibility = visibility,
			IdentifierValue = identifier,
		};
		db.Organizations.Add(org);
		db.SaveChanges();
		return org;
	}

	// An Operational Cycle for a type, by its start year (whole year, July 1).
	public Guid AddCycle(int organizationTypeId, int startYear, string? label = null)
	{
		using var db = CreateContext();
		var cycle = new OperationalCycle
		{
			OrganizationTypeId = organizationTypeId, CycleTypeName = "School Year", DisplayLabel = label ?? $"{startYear}-{startYear + 1}",
			StartDate = new DateTimeOffset(startYear, 7, 1, 0, 0, 0, TimeSpan.Zero),
			EndDate = new DateTimeOffset(startYear + 1, 6, 30, 0, 0, 0, TimeSpan.Zero),
		};
		db.OperationalCycles.Add(cycle);
		db.SaveChanges();
		return cycle.Id;
	}

	public int TypeOf(Guid organizationId)
	{
		using var db = CreateContext();
		return db.Organizations.Where(o => o.Id == organizationId).Select(o => o.OrganizationTypeId).Single();
	}

	public void Dispose() => _connection.Dispose();

	private sealed class TestDbContextFactory(DbContextOptions<AppDbContext> options) : IDbContextFactory<AppDbContext>
	{
		public AppDbContext CreateDbContext() => new(options);
	}
}
