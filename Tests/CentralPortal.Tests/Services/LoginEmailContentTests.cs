using WebApp.Authentication;

namespace CentralPortal.Tests.Services;

public class LoginEmailContentTests
{
	private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

	[Fact]
	public void Html_shows_the_code_in_large_type()
	{
		var email = LoginEmailContent.Build("482913", LoginEmailTemplate.WelcomeBack, Lifetime);

		Assert.Contains(">482913</div>", email.Html);
		Assert.Contains("font-size:40px", email.Html);
	}

	[Fact]
	public void Plain_text_version_still_carries_the_code_and_expiry()
	{
		var email = LoginEmailContent.Build("482913", LoginEmailTemplate.WelcomeBack, Lifetime);

		Assert.Contains("Your sign-in code is: 482913", email.Text);
		Assert.Contains("expire in 10 minutes", email.Text);
		Assert.Contains("expire in 10 minutes", email.Html);
	}

	[Theory]
	[InlineData(LoginEmailTemplate.Welcome, "Welcome — here's your sign-in code")]
	[InlineData(LoginEmailTemplate.WelcomeBack, "Welcome back — here's your sign-in code")]
	public void Subject_depends_on_first_login(LoginEmailTemplate template, string subject) =>
		Assert.Equal(subject, LoginEmailContent.Build("1", template, Lifetime).Subject);

	[Fact]
	public void Code_is_not_in_the_subject() =>
		Assert.DoesNotContain("482913", LoginEmailContent.Build("482913", LoginEmailTemplate.Welcome, Lifetime).Subject);

	[Fact]
	public void Both_versions_say_who_sent_it_and_how_to_reach_support()
	{
		var email = LoginEmailContent.Build("482913", LoginEmailTemplate.WelcomeBack, Lifetime);

		foreach (var body in new[] { email.Text, email.Html })
		{
			Assert.Contains("https://centralportal.org", body);
			Assert.Contains("Questions? Contact", body);
			Assert.Contains("support@centralportal.org", body);
		}
		Assert.Contains("mailto:support@centralportal.org", email.Html);
	}

	[Fact]
	public void Html_is_encoded() =>
		Assert.Contains("&lt;b&gt;", LoginEmailContent.Build("<b>", LoginEmailTemplate.Welcome, Lifetime).Html);
}
