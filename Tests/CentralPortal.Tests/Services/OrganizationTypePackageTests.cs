using CentralPortal.Tests.Support;
using Microsoft.EntityFrameworkCore;
using SiteEngine.Entities;
using SiteEngine.Enums;
using WebApp.Services;

namespace CentralPortal.Tests.Services;

// Organization Types as packages (md/OrganizationTypes.md): a Key, a status,
// shown or hidden, and Copy from live that adds and updates but never removes.
public class OrganizationTypePackageTests : IDisposable
{
	private readonly TestDb _db = new();
	private readonly OrganizationTypePackageService _packages;
	private readonly OrganizationService _organizations;

	public OrganizationTypePackageTests()
	{
		_packages = new OrganizationTypePackageService(_db.Factory);
		_organizations = new OrganizationService(_db.Factory);
	}

	public void Dispose() => _db.Dispose();

	[Theory]
	[InlineData("Community group", "CommunityGroup")]
	[InlineData("Billiards Community", "BilliardsCommunity")]
	[InlineData("PTA", "PTA")]
	[InlineData("Parent-teacher & friends", "ParentTeacherFriends")]
	public void Keys_are_made_from_names(string name, string key) => Assert.Equal(key, OrganizationType.KeyFrom(name));

	[Fact]
	public async Task A_new_type_starts_as_a_hidden_concept_with_a_unique_key()
	{
		Assert.True((await _organizations.CreateOrganizationTypeAsync("Civic league", "Neighbors.", null, 10)).Success);
		var type = Assert.Single(await _organizations.GetOrganizationTypeSummariesAsync());
		Assert.Equal("CivicLeague", type.Key);
		Assert.Equal(ReleaseStatus.Concept, type.Status);
		Assert.False(type.IsPublic);

		Assert.False((await _organizations.CreateOrganizationTypeAsync("Civic leagues", "x", null, 10, key: "CivicLeague")).Success);
		Assert.False((await _organizations.CreateOrganizationTypeAsync("Odd", "x", null, 10, key: "Has space")).Success);
	}

	[Fact]
	public async Task Hidden_and_retired_types_stay_off_public_pages()
	{
		_db.AddOrganizationType("PTA");
		await _organizations.CreateOrganizationTypeAsync("Labor union", "x", null, 50);
		await _organizations.CreateOrganizationTypeAsync("Old kind", "x", null, 60, status: ReleaseStatus.Retired, isVisible: true);

		var shown = await new DashboardService(_db.Factory).GetOrganizationTypesAsync();
		Assert.Equal(["PTA"], shown.Select(t => t.Key));

		var all = await _organizations.GetOrganizationTypeSummariesAsync();
		Assert.Equal(3, all.Count);
		Assert.Equal(["PTA"], all.Where(t => t.IsPublic).Select(t => t.Key));
	}

	[Fact]
	public async Task Export_leaves_out_hidden_types_without_the_token()
	{
		_db.AddOrganizationType("PTA", "School");
		await _organizations.CreateOrganizationTypeAsync("Labor union", "x", null, 50);

		var open = await _packages.ExportAsync(includeHidden: false);
		var pta = Assert.Single(open);
		Assert.Equal("School", Assert.Single(pta.Levels).Name);
		Assert.Equal(2, (await _packages.ExportAsync(includeHidden: true)).Count);
	}

	[Fact]
	public async Task Copy_from_live_adds_a_whole_type()
	{
		var live = new List<OrganizationTypePackage> { Union() };

		var preview = await _packages.PreviewAsync(live);
		var change = Assert.Single(preview.Changes);
		Assert.True(change.IsNew);
		Assert.Contains("level Local added", change.Details);
		Assert.Empty(await _organizations.GetOrganizationTypeSummariesAsync()); // Preview saves nothing.

		Assert.Equal(1, await _packages.ApplyAsync(live));

		await using var db = _db.CreateContext();
		var type = await db.OrganizationTypes.SingleAsync();
		Assert.Equal(("LaborUnion", ReleaseStatus.Concept, false), (type.Key, type.Status, type.IsVisible));
		Assert.Equal(["International union", "Council", "Local"], await db.OrganizationLevels.OrderBy(l => l.Rank).Select(l => l.Name).ToListAsync());
		Assert.Equal("Local number", (await db.OrganizationTypeInfoFields.SingleAsync()).Label);
		Assert.Equal("2026-2027", (await db.OperationalCycles.SingleAsync()).DisplayLabel);
		Assert.Equal(("UnionHall", "Union hall", "Open Mon-Fri, 9 to 5"), await db.TypeHomeBoxes.Select(b => ValueTuple.Create(b.Key, b.Title, b.Example)).SingleAsync());
		Assert.Equal("UnionHall", (await _packages.ExportAsync(includeHidden: true)).Single().HomeBoxes.Single().Key);

		Assert.Equal((OrganizationKind.CommunityGroup, null), (type.Kind, type.MemberName));

		// A business type and its words come across too.
		var shop = Union() with { Key = "AutoRepairShop", Name = "Auto repair shop", Kind = OrganizationKind.Business, MemberName = "Customer" };
		var shopChange = Assert.Single((await _packages.PreviewAsync([shop])).Changes, c => c.Key == "AutoRepairShop");
		Assert.True(shopChange.IsNew);
		await _packages.ApplyAsync([shop]);
		var copied = await db.OrganizationTypes.AsNoTracking().SingleAsync(t => t.Key == "AutoRepairShop");
		Assert.Equal((OrganizationKind.Business, "Customer", "Customers"), (copied.Kind, copied.MemberName, copied.MembersWord));

		// Copying again changes nothing.
		Assert.Empty((await _packages.PreviewAsync(live)).Changes);
		Assert.Equal(0, await _packages.ApplyAsync(live));
	}

	[Fact]
	public async Task Copy_from_live_updates_but_keeps_what_groups_here_use()
	{
		await _packages.ApplyAsync([Union()]);
		await using (var db = _db.CreateContext())
		{
			// Something only on this site: a level, and a group using it.
			var type = await db.OrganizationTypes.SingleAsync();
			db.OrganizationLevels.Add(new OrganizationLevel { OrganizationTypeId = type.Id, Name = "Chapter", Rank = 4 });
			await db.SaveChangesAsync();
		}
		_db.AddOrganizationType("PTA");

		var changed = Union() with
		{
			Status = ReleaseStatus.Planning,
			Levels = [new("International union", null, null, 1, true), new("Council", "Councils", null, 2, true), new("Local", null, "Local #", 3, true)],
		};
		var preview = await _packages.PreviewAsync([changed]);
		var change = Assert.Single(preview.Changes);
		Assert.False(change.IsNew);
		Assert.Contains("status", change.Details);
		Assert.Contains("level Council changed", change.Details);
		Assert.Equal(["PTA"], preview.OnlyHere);

		await _packages.ApplyAsync([changed]);

		await using var check = _db.CreateContext();
		var union = await check.OrganizationTypes.SingleAsync(t => t.Key == "LaborUnion");
		Assert.Equal(ReleaseStatus.Planning, union.Status);
		var levels = await check.OrganizationLevels.Where(l => l.OrganizationTypeId == union.Id).ToListAsync();
		Assert.Contains(levels, l => l.Name == "Chapter");
		Assert.Equal("Local #", levels.Single(l => l.Name == "Local").IdentifierLabel);
		Assert.True(await check.OrganizationTypes.AnyAsync(t => t.Key == "PTA"));
	}

	[Fact]
	public async Task The_same_name_under_another_key_is_reported_not_copied()
	{
		await _organizations.CreateOrganizationTypeAsync("Labor union", "x", null, 50, key: "Union");

		var preview = await _packages.PreviewAsync([Union()]);
		Assert.Empty(preview.Changes);
		Assert.Contains("LaborUnion", Assert.Single(preview.Conflicts));
		Assert.Equal(0, await _packages.ApplyAsync([Union()]));
	}

	private static OrganizationTypePackage Union() => new()
	{
		Key = "LaborUnion",
		Name = "Labor union",
		Description = "Labor unions run by their members.",
		IconClass = "fa-solid fa-helmet-safety",
		SortOrder = 50,
		Status = ReleaseStatus.Concept,
		IsVisible = false,
		Levels = [new("International union", null, null, 1, true), new("Council", null, null, 2, true), new("Local", null, null, 3, true)],
		InfoFields = [new(FastInfoFields.Website, "Local number", true, false, 1)],
		Cycles = [new("Year", "2026-2027", new DateTimeOffset(2026, 7, 1, 0, 0, 0, TimeSpan.Zero), new DateTimeOffset(2027, 6, 30, 0, 0, 0, TimeSpan.Zero))],
		HomeBoxes = [new("UnionHall", "Union hall", "Where members meet", "Open Mon-Fri, 9 to 5", 10)],
	};
}
