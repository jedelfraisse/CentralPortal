using Bunit;
using Bunit.TestDoubles;
using CentralPortal.Tests.Support;
using Microsoft.Extensions.DependencyInjection;
using SiteEngine.Data;
using SiteEngine.Entities;
using SiteEngine.Enums;
using WebApp.Components.Layout;
using WebApp.Components.Shared;
using WebApp.Services;

namespace CentralPortal.Tests.Components;

// A website that isn't live yet (Pending) or is paused (Inactive) stays on its
// own address: visitors see the group's listing with a Log in link, and people
// with a role there see the real site as a preview.
public class NotLiveSiteTests : Bunit.TestContext, IDisposable
{
	private readonly TestDb _db = new();
	private readonly TestAuthorizationContext _auth;

	public NotLiveSiteTests()
	{
		Services.AddSingleton(_db.Factory);
		Services.AddSingleton<OrganizationService>();
		Services.AddSingleton<FastInfoService>();
		Services.AddSingleton<DashboardService>();
		Services.AddSingleton<TerminologyService>();
		_auth = this.AddTestAuthorization();
		using var db = _db.CreateContext();
		db.PortalConfigs.Add(new PortalConfig { Id = SeedData.DefaultGlobalConfigId, PortalName = "Central Portal", PortalDomain = "centralportal.org" });
		db.SaveChanges();
	}

	void IDisposable.Dispose()
	{
		Dispose();
		_db.Dispose();
	}

	private Site PendingSiteFor(string name, OrganizationVisibility visibility, string? description = null)
	{
		var pta = _db.AddOrganizationType("PTA");
		var org = _db.AddOrganization(name, pta, visibility, identifier: "00014553");
		var site = _db.AddSite("Arrowhead");
		using var db = _db.CreateContext();
		var o = db.Organizations.Single(x => x.Id == org.Id);
		o.SiteId = site.Id;
		o.Description = description;
		var s = db.Sites.Single(x => x.Id == site.Id);
		s.SiteStatus = SiteStatus.Pending;
		db.SaveChanges();
		return s;
	}

	[Fact]
	public void Visitors_see_the_listing()
	{
		var site = PendingSiteFor("Arrowhead Elementary PTA", OrganizationVisibility.Public, "We support Arrowhead families.");

		var cut = RenderComponent<NotLiveGate>(p => p.Add(x => x.Site, site));
		cut.WaitForState(() => cut.Markup.Contains("We support Arrowhead families."));

		Assert.Contains("Arrowhead Elementary PTA", cut.Markup);
		Assert.Contains("on its way", cut.Markup);
		Assert.Contains("https://centralportal.org/communities/00014553", cut.Markup);
	}

	[Fact]
	public void An_unlisted_group_shows_only_its_name()
	{
		var site = PendingSiteFor("Arrowhead Elementary PTA", OrganizationVisibility.Private, "Private notes.");

		var cut = RenderComponent<NotLiveGate>(p => p.Add(x => x.Site, site));

		Assert.Contains("Arrowhead", cut.Markup);
		Assert.DoesNotContain("Private notes.", cut.Markup);
	}

	[Fact]
	public void Signed_in_without_a_role_are_told_how_to_get_access()
	{
		var site = PendingSiteFor("Arrowhead Elementary PTA", OrganizationVisibility.Public);

		var cut = RenderComponent<NotLiveGate>(p => p.Add(x => x.Site, site).Add(x => x.IsAuthenticated, true));

		Assert.Contains("can't preview this website yet", cut.Markup);
		Assert.DoesNotContain("on its way", cut.Markup);
		Assert.Empty(cut.FindAll("a[href^='/login']"));
	}

	[Theory]
	[InlineData("login", true)]
	[InlineData("login?ReturnUrl=%2F", true)]
	[InlineData("auth/passwordless/complete", true)]
	[InlineData("", false)]
	[InlineData("events", false)]
	[InlineData("loginhelp", false)]
	[InlineData("privacy", true)]
	[InlineData("young-members", true)]
	public void Account_pages_are_never_gated(string path, bool isAccount) =>
		Assert.Equal(isAccount, SiteLayoutBase.IsAccountPage(path));

	[Theory]
	[InlineData(SiteStatus.Pending, false)]
	[InlineData(SiteStatus.Inactive, false)]
	[InlineData(SiteStatus.Archived, true)]
	public async Task Only_taken_down_sites_leave_their_own_address(SiteStatus status, bool redirects)
	{
		var site = PendingSiteFor("Arrowhead Elementary PTA", OrganizationVisibility.Public);
		using (var db = _db.CreateContext())
		{
			var s = db.Sites.Single(x => x.Id == site.Id);
			s.SiteStatus = status;
			s.Hostname = "arrowheadpta";
			db.SaveChanges();
		}

		var runtime = new RuntimeSiteContext(_db.Factory);
		await runtime.InitializeAsync("arrowheadpta.centralportal.org");

		Assert.Equal(redirects, runtime.GetDirectoryRedirectUrl() is not null);
	}
}
