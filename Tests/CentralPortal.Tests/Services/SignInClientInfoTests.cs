using CentralPortal.Tests.Support;
using WebApp.Services;

namespace CentralPortal.Tests.Services;

public class SignInClientInfoTests : IDisposable
{
	private readonly TestDb _db = new();

	public void Dispose() => _db.Dispose();

	[Theory]
	[InlineData("https://www.google.com/search?q=bayside+pta", "centralportal.org", "google.com")]
	[InlineData("https://m.facebook.com/groups/123", "vbccpta.centralportal.org", "m.facebook.com")]
	[InlineData("https://centralportal.org/unit-sites", "centralportal.org", null)]
	[InlineData("https://centralportal.org/unit-sites", "bayside.centralportal.org", null)]
	[InlineData("https://tallwood.centralportal.org/", "bayside.centralportal.org", null)]
	[InlineData("android-app://com.google.android.gm/", "centralportal.org", null)]
	[InlineData("", "centralportal.org", null)]
	[InlineData("not a url", "centralportal.org", null)]
	public void Only_outside_sites_count_and_only_their_name_is_kept(string referer, string host, string? expected) =>
		Assert.Equal(expected, SignInClientInfo.ExternalReferrerHost(referer, host));

	[Theory]
	[InlineData("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36", "Chrome on Windows")]
	[InlineData("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36 Edg/131.0.0.0", "Edge on Windows")]
	[InlineData("Mozilla/5.0 (iPhone; CPU iPhone OS 18_1 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.1 Mobile/15E148 Safari/604.1", "Safari on iPhone")]
	[InlineData("Mozilla/5.0 (Linux; Android 14; Pixel 8) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Mobile Safari/537.36", "Chrome on Android")]
	[InlineData("Mozilla/5.0 (compatible; Googlebot/2.1; +http://www.google.com/bot.html)", "Bot or automated browser")]
	[InlineData(null, "Unknown")]
	public void Browsers_are_described_plainly(string? userAgent, string expected) =>
		Assert.Equal(expected, SignInClientInfo.Describe(userAgent));

	[Fact]
	public async Task A_sign_in_records_the_browser_and_where_they_came_from()
	{
		var userId = _db.AddUser("parent@example.com");
		var tracking = new LoginTrackingService(_db.Factory, new SiteRoleResolver(_db.Factory));
		var longAgent = new string('x', 2000);

		await tracking.RecordLoginAsync(userId, null, "203.0.113.5", "Mozilla/5.0 (iPhone) Safari/604.1", "google.com");
		await tracking.RecordLoginAsync(userId, null, "203.0.113.5", longAgent, null);

		// (The analytics query orders by DateTimeOffset, which the SQLite test database can't.)
		using var db = _db.CreateContext();
		var rows = db.LoginHistories.ToList();
		Assert.Contains(rows, r => r.Referrer == "google.com" && r.UserAgent!.Contains("iPhone"));
		Assert.Contains(rows, r => r.Referrer is null && r.UserAgent!.Length == SignInClientInfo.MaxUserAgentLength);
	}
}

public class SmtpMessageTests
{
	[Fact]
	public void A_bare_from_address_gets_the_portal_name_and_a_message_id_on_our_domain()
	{
		var message = WebApp.Services.SmtpMailSender.BuildMessage(
			"support@centralportal.org", null, ["parent@example.com"], "Subject", "Body", "<p>Body</p>");

		var from = Assert.Single(message.From.Mailboxes);
		Assert.Equal("Central Portal", from.Name);
		Assert.Equal("support@centralportal.org", from.Address);
		Assert.EndsWith("@centralportal.org", message.MessageId);
	}

	[Fact]
	public void A_from_setting_that_names_someone_keeps_that_name() =>
		Assert.Equal("Bayside PTA", WebApp.Services.SmtpMailSender.BuildMessage(
			"Bayside PTA <pta@example.org>", null, ["parent@example.com"], "S", "B").From.Mailboxes.Single().Name);
}
