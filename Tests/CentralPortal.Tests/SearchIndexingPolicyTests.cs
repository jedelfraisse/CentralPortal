using CentralPortal.Tests.Support;
using SiteEngine.Entities;
using SiteEngine.Enums;
using WebApp.Services;

namespace CentralPortal.Tests;

// Sites stay out of search until they launch; a test copy hides everything.
public class SearchIndexingPolicyTests : IDisposable
{
	private readonly TestDb _db = new();
	private readonly SearchIndexingPolicy _policy;

	public SearchIndexingPolicyTests() => _policy = new SearchIndexingPolicy(_db.Factory);

	public void Dispose() => _db.Dispose();

	private Site AddSite(string name, SiteType type, string hostname, bool shown)
	{
		var site = _db.AddSite(name, type);
		using var db = _db.CreateContext();
		var row = db.Sites.Find(site.Id)!;
		row.Hostname = hostname;
		row.ShowInSearchEngines = shown;
		db.SaveChanges();
		return row;
	}

	[Fact]
	public async Task Unlaunched_site_is_hidden_and_the_portal_is_not()
	{
		AddSite("Central Portal", SiteType.Portal, "", shown: true);
		AddSite("VBCCPTA", SiteType.Organization, "vbccpta", shown: false);

		Assert.True(await _policy.ShouldHideAsync("vbccpta.centralportal.org"));
		Assert.False(await _policy.ShouldHideAsync("centralportal.org"));
	}

	[Fact]
	public async Task Turning_a_site_on_takes_effect_right_away()
	{
		var site = AddSite("VBCCPTA", SiteType.Organization, "vbccpta", shown: false);
		Assert.True(await _policy.ShouldHideAsync("vbccpta.centralportal.org"));

		Assert.True(await _policy.SetSiteShownAsync(site.Id, true));

		Assert.False(await _policy.ShouldHideAsync("vbccpta.centralportal.org"));
	}

	[Fact]
	public async Task Hiding_the_whole_installation_hides_every_site()
	{
		using (var db = _db.CreateContext())
		{
			db.PortalConfigs.Add(new PortalConfig { PortalName = "Central Portal", PortalDomain = "centralportal.delfraisse.com" });
			db.SaveChanges();
		}
		AddSite("Central Portal", SiteType.Portal, "", shown: true);
		AddSite("Bayside", SiteType.Organization, "bayside", shown: true);
		Assert.False(await _policy.ShouldHideAsync("bayside.centralportal.delfraisse.com"));

		await _policy.SetWholeInstallationHiddenAsync(true);

		Assert.True(await _policy.ShouldHideAsync("centralportal.delfraisse.com"));
		Assert.True(await _policy.ShouldHideAsync("bayside.centralportal.delfraisse.com"));
		Assert.True(await _policy.IsWholeInstallationHiddenAsync());
	}
}
