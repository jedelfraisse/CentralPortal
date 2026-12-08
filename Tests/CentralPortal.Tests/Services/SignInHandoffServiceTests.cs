using CentralPortal.Tests.Support;
using WebApp.Authentication;

namespace CentralPortal.Tests.Services;

// One-time sign-in links (portal -> a group's site) sign someone in without a
// code, so the rules that keep them safe are pinned down here.
public class SignInHandoffServiceTests : IDisposable
{
	private readonly TestDb _db = new();
	private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 7, 12, 0, 0, TimeSpan.Zero));
	private readonly SignInHandoffService _service;

	public SignInHandoffServiceTests() => _service = new SignInHandoffService(_db.Factory, _clock);

	public void Dispose() => _db.Dispose();

	[Fact]
	public async Task A_link_signs_in_its_user_on_its_site()
	{
		var site = _db.AddSite();
		var user = _db.AddUser();
		var token = await _service.CreateAsync(user, site.Id);

		Assert.Equal(user, await _service.RedeemAsync(token, site.Id));
	}

	[Fact]
	public async Task A_link_works_only_once()
	{
		var site = _db.AddSite();
		var user = _db.AddUser();
		var token = await _service.CreateAsync(user, site.Id);

		await _service.RedeemAsync(token, site.Id);

		Assert.Null(await _service.RedeemAsync(token, site.Id));
	}

	[Fact]
	public async Task A_link_does_not_work_on_another_site()
	{
		var siteA = _db.AddSite("A");
		var siteB = _db.AddSite("B");
		var user = _db.AddUser();
		var token = await _service.CreateAsync(user, siteA.Id);

		Assert.Null(await _service.RedeemAsync(token, siteB.Id));
		// A wrong-site try doesn't use it up.
		Assert.Equal(user, await _service.RedeemAsync(token, siteA.Id));
	}

	[Fact]
	public async Task A_link_expires()
	{
		var site = _db.AddSite();
		var user = _db.AddUser();
		var token = await _service.CreateAsync(user, site.Id);

		_clock.Now += SignInHandoffService.Lifetime + TimeSpan.FromSeconds(1);

		Assert.Null(await _service.RedeemAsync(token, site.Id));
	}

	[Theory]
	[InlineData(null)]
	[InlineData("")]
	[InlineData("not-a-real-token")]
	public async Task Unknown_tokens_sign_in_nobody(string? token)
	{
		var site = _db.AddSite();

		Assert.Null(await _service.RedeemAsync(token, site.Id));
	}

	[Fact]
	public async Task Only_a_hash_of_the_token_is_stored()
	{
		var site = _db.AddSite();
		var token = await _service.CreateAsync(_db.AddUser(), site.Id);

		using var db = _db.CreateContext();
		Assert.DoesNotContain(db.SignInHandoffs, h => h.TokenHash.Contains(token));
	}

	private sealed class FakeClock(DateTimeOffset now) : TimeProvider
	{
		public DateTimeOffset Now { get; set; } = now;
		public override DateTimeOffset GetUtcNow() => Now;
	}
}
