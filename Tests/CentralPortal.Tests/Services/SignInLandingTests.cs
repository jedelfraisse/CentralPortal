using WebApp.Services;

namespace CentralPortal.Tests.Services;

// Signing in on the Portal lands on the Dashboard; a page that sent the person
// to log in still gets them back; a group's site stays on its home page.
public class SignInLandingTests
{
	[Theory]
	[InlineData(null)]
	[InlineData("")]
	[InlineData("/")]
	public void Portal_sign_in_with_no_page_to_return_to_lands_on_the_dashboard(string? returnUrl) =>
		Assert.Equal("/dashboard", LocalUrlGuard.SignInLanding(returnUrl, onPortal: true));

	[Fact]
	public void A_page_that_asked_for_sign_in_gets_the_person_back() =>
		Assert.Equal("/globaladmin/sites", LocalUrlGuard.SignInLanding("/globaladmin/sites", onPortal: true));

	[Fact]
	public void A_groups_site_lands_on_its_home_page() =>
		Assert.Equal("/", LocalUrlGuard.SignInLanding(null, onPortal: false));

	[Theory]
	[InlineData("https://evil.example/")]
	[InlineData("//evil.example/")]
	public void An_outside_address_is_never_followed(string returnUrl)
	{
		Assert.Equal("/dashboard", LocalUrlGuard.SignInLanding(returnUrl, onPortal: true));
		Assert.Equal("/", LocalUrlGuard.SignInLanding(returnUrl, onPortal: false));
	}
}
