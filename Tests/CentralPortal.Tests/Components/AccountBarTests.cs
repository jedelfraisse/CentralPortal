using System.Security.Claims;
using Bunit;
using Bunit.TestDoubles;
using CentralPortal.Tests.Support;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using SiteEngine.Enums;
using WebApp.Components.Shared;
using WebApp.Services;

namespace CentralPortal.Tests.Components;

// The slim "who's signed in" strip under every menu.
public class AccountBarTests : Bunit.TestContext, IDisposable
{
	private readonly TestDb _db = new();
	private readonly TestAuthorizationContext _auth;

	public AccountBarTests()
	{
		Services.AddSingleton(_db.Factory);
		Services.AddSingleton<ProfileService>();
		_auth = this.AddTestAuthorization();
	}

	void IDisposable.Dispose()
	{
		Dispose();
		_db.Dispose();
	}

	private void SignIn(string email, string? name = null)
	{
		var userId = _db.AddUser(email, name);
		_auth.SetAuthorized(email);
		_auth.SetClaims(new Claim(ClaimTypes.NameIdentifier, userId));
	}

	[Fact]
	public void Anonymous_visitors_see_nothing()
	{
		var cut = RenderComponent<AccountBar>();

		Assert.Empty(cut.FindAll(".account-bar"));
	}

	[Fact]
	public void Portal_home_greets_and_links_dashboard_global_admin_and_log_out()
	{
		SignIn("jane@example.com", "Jane Smith");

		var cut = RenderComponent<AccountBar>(p => p.Add(x => x.AdminHref, "/globaladmin").Add(x => x.AdminText, "Global Admin"));

		cut.WaitForAssertion(() => Assert.Contains("Welcome back, Jane.", cut.Find(".account-bar").TextContent));
		Assert.Equal(["/dashboard", "/globaladmin", "/logout"], cut.FindAll(".account-bar-links a").Select(a => a.GetAttribute("href")));
	}

	[Fact]
	public void Other_pages_say_who_is_signed_in()
	{
		SignIn("jane@example.com", "Jane Smith");
		Services.GetRequiredService<NavigationManager>().NavigateTo("/unit-sites");

		var cut = RenderComponent<AccountBar>();

		cut.WaitForAssertion(() => Assert.Contains("Signed in as", cut.Find(".account-bar").TextContent));
		Assert.Contains("Jane", cut.Find(".account-bar").TextContent);
		Assert.Equal(["/dashboard", "/logout"], cut.FindAll(".account-bar-links a").Select(a => a.GetAttribute("href")));
	}

	[Fact]
	public void A_unit_site_shows_your_role_there_and_its_admin_link()
	{
		SignIn("chair@example.com", "Pat Lee");

		var cut = RenderComponent<AccountBar>(p => p
			.Add(x => x.SiteName, "Bayside Middle PTA")
			.Add(x => x.Role, SiteRole.SiteAdmin)
			.Add(x => x.AdminHref, "/admin")
			.Add(x => x.AdminText, "Site admin"));

		cut.WaitForAssertion(() => Assert.Contains("Admin of Bayside Middle PTA", cut.Find(".account-bar").TextContent));
		Assert.Contains(cut.FindAll(".account-bar-links a"), a => a.GetAttribute("href") == "/admin" && a.TextContent == "Site admin");
	}

	[Theory]
	[InlineData(SiteRole.Viewer, null)]
	[InlineData(SiteRole.Member, "Member of Bayside")]
	[InlineData(SiteRole.SiteAdmin, "Admin of Bayside")]
	[InlineData(SiteRole.SuperAdmin, "Global Admin")]
	public void Roles_read_plainly(SiteRole role, string? expected) =>
		Assert.Equal(expected, AccountBar.DescribeRole(role, "Bayside"));
}
