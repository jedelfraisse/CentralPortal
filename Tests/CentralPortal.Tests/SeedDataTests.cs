using CentralPortal.Tests.Support;
using SiteEngine.Data;
using SiteEngine.Entities;
using SiteEngine.Enums;

namespace CentralPortal.Tests;

public class SeedDataTests : IDisposable
{
	private readonly TestDb _db = new();

	public void Dispose() => _db.Dispose();

	private void AddPortal(string name, string headerText)
	{
		using var db = _db.CreateContext();
		db.Sites.Add(new Site
		{
			Id = SeedData.DefaultPortalSiteId,
			SiteType = SiteType.Portal,
			SiteName = name,
			HeaderText = headerText,
		});
		db.SaveChanges();
	}

	private Site Portal()
	{
		using var db = _db.CreateContext();
		return db.Sites.Single(s => s.Id == SeedData.DefaultPortalSiteId);
	}

	private void RunRename()
	{
		using var db = _db.CreateContext();
		SeedData.RenameLegacyPortalDefaults(db);
		db.SaveChanges();
	}

	[Fact]
	public void Old_PTA_Portal_defaults_are_renamed_to_Central_Portal()
	{
		AddPortal("PTA Portal", "Welcome to the PTA Portal.");

		RunRename();

		Assert.Equal("Central Portal", Portal().SiteName);
		Assert.Equal("Welcome to Central Portal.", Portal().HeaderText);
	}

	[Fact]
	public void A_name_chosen_by_an_admin_is_never_overwritten()
	{
		AddPortal("Hampton Roads Community Hub", "Hello neighbors!");

		RunRename();

		Assert.Equal("Hampton Roads Community Hub", Portal().SiteName);
		Assert.Equal("Hello neighbors!", Portal().HeaderText);
	}

	[Fact]
	public void New_installs_default_to_Central_Portal() =>
		Assert.Equal("Central Portal", SeedData.DefaultPortalSite.SiteName);
}
