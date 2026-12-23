using Microsoft.Extensions.Logging.Abstractions;
using WebApp.Authentication;
using static WebApp.Authentication.SignInSendLimiter;

namespace CentralPortal.Tests.Services;

public class SignInSendLimiterTests
{
	private sealed class Clock : TimeProvider
	{
		public DateTimeOffset Now { get; set; } = new(2026, 12, 23, 12, 0, 0, TimeSpan.Zero);
		public override DateTimeOffset GetUtcNow() => Now;
	}

	private readonly Clock _clock = new();
	private SignInSendLimiter NewLimiter() => new(_clock, NullLogger<SignInSendLimiter>.Instance);

	[Fact]
	public void SameAddressWithin30Seconds_IsTooSoon_ThenAllowed()
	{
		var limiter = NewLimiter();
		Assert.Equal(Result.Allowed, limiter.TryAcquire("a@example.com", "1.1.1.1"));

		_clock.Now = _clock.Now.AddSeconds(10);
		Assert.Equal(Result.TooSoon, limiter.TryAcquire("a@example.com", "1.1.1.1"));

		_clock.Now = _clock.Now.AddSeconds(25);
		Assert.Equal(Result.Allowed, limiter.TryAcquire("a@example.com", "1.1.1.1"));
	}

	[Fact]
	public void OtherAddresses_AreNotSlowedByOne()
	{
		var limiter = NewLimiter();
		Assert.Equal(Result.Allowed, limiter.TryAcquire("a@example.com", "1.1.1.1"));
		Assert.Equal(Result.Allowed, limiter.TryAcquire("b@example.com", "1.1.1.1"));
	}

	[Fact]
	public void AddressCap_PerHour()
	{
		var limiter = NewLimiter();
		for (var i = 0; i < PerAddressPerHour; i++)
		{
			Assert.Equal(Result.Allowed, limiter.TryAcquire("a@example.com", "1.1.1.1"));
			_clock.Now = _clock.Now.AddMinutes(1);
		}
		Assert.Equal(Result.RateLimited, limiter.TryAcquire("a@example.com", "1.1.1.1"));

		_clock.Now = _clock.Now.AddHours(1);
		Assert.Equal(Result.Allowed, limiter.TryAcquire("a@example.com", "1.1.1.1"));
	}

	[Fact]
	public void IpCap_PerHour()
	{
		var limiter = NewLimiter();
		for (var i = 0; i < PerIpPerHour; i++)
			Assert.Equal(Result.Allowed, limiter.TryAcquire($"u{i}@example.com", "2.2.2.2"));

		Assert.Equal(Result.RateLimited, limiter.TryAcquire("new@example.com", "2.2.2.2"));
		Assert.Equal(Result.Allowed, limiter.TryAcquire("new@example.com", "3.3.3.3"));
	}

	[Fact]
	public void SiteCap_PerHour()
	{
		var limiter = NewLimiter();
		for (var i = 0; i < SiteWidePerHour; i++)
			Assert.Equal(Result.Allowed, limiter.TryAcquire($"u{i}@example.com", $"10.0.0.{i}"));

		Assert.Equal(Result.RateLimited, limiter.TryAcquire("new@example.com", "9.9.9.9"));
	}
}
