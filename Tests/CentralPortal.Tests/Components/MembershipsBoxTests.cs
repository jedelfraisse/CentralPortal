using Bunit;
using CentralPortal.Tests.Support;
using Microsoft.Extensions.DependencyInjection;
using SiteEngine.Enums;
using WebApp.Components.Dashboard;
using WebApp.Services;

namespace CentralPortal.Tests.Components;

// Dashboard "Your groups": lists every group the person belongs to, and marks
// the site they're on now as "This website" (first, with no Visit link).
public class MembershipsBoxTests : Bunit.TestContext, IDisposable
{
	private readonly TestDb _db = new();

	public MembershipsBoxTests()
	{
		Services.AddSingleton(_db.Factory);
		Services.AddSingleton<TerminologyService>();
	}

	void IDisposable.Dispose()
	{
		Dispose();
		_db.Dispose();
	}

	private static MembershipSummary Row(Guid id, string name) =>
		new(Guid.NewGuid(), name, "School", id, SiteRole.Member, ["Member"], "2026-2027", name.ToLowerInvariant(), "");

	[Fact]
	public void Current_site_is_marked_this_website_and_listed_first()
	{
		var other = Guid.NewGuid();
		var here = Guid.NewGuid();

		var cut = RenderComponent<MembershipsBox>(p => p
			.Add(x => x.Memberships, [Row(other, "Tallwood"), Row(here, "Bayside")])
			.Add(x => x.PortalDomain, "centralportal.org")
			.Add(x => x.CurrentSiteId, here));

		var rows = cut.FindAll("li.list-group-item");
		Assert.Equal(2, rows.Count);
		Assert.Contains("Bayside", rows[0].TextContent);
		Assert.Contains("This website", rows[0].TextContent);
		Assert.DoesNotContain("Open site", rows[0].TextContent);
		Assert.DoesNotContain("This website", rows[1].TextContent);
		Assert.Contains("Open site", rows[1].TextContent);
		// Through /go, so you arrive signed in (SignInHandoffService).
		Assert.Equal($"/go/{other}", rows[1].QuerySelector("a")!.GetAttribute("href"));
	}
}
