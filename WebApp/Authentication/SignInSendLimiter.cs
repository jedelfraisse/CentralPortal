namespace WebApp.Authentication;

// Caps how many sign-in emails the site will send (same limits as
// delfraisse.com and MoneyWeb): one per address every 30 seconds, and per
// address, per visitor IP and for the whole site per hour. Without these a
// script could ask for codes for thousands of addresses and the site would
// mail every one (and make an account for each), which is what gets a mailbox
// blocked by the host. Held in memory: a restart resets the counts, which is
// fine for a safety cap.
public sealed class SignInSendLimiter(TimeProvider clock, ILogger<SignInSendLimiter> logger)
{
	public static readonly TimeSpan ResendDelay = TimeSpan.FromSeconds(30);
	public const int PerAddressPerHour = 5;
	public const int PerIpPerHour = 20;
	public const int SiteWidePerHour = 60;
	public const int SiteWidePerDay = 300;

	private static readonly TimeSpan Hour = TimeSpan.FromHours(1);
	private static readonly TimeSpan Day = TimeSpan.FromDays(1);

	private readonly Lock _lock = new();
	private readonly Dictionary<string, Queue<DateTimeOffset>> _byAddress = new(StringComparer.OrdinalIgnoreCase);
	private readonly Dictionary<string, Queue<DateTimeOffset>> _byIp = new(StringComparer.OrdinalIgnoreCase);
	private readonly Queue<DateTimeOffset> _site = new();

	public enum Result { Allowed, TooSoon, RateLimited }

	// Allowed (and counted) when one more email to this address from this IP is
	// within every limit; otherwise nothing is counted.
	public Result TryAcquire(string email, string? ip)
	{
		var now = clock.GetUtcNow();
		ip = string.IsNullOrWhiteSpace(ip) ? "unknown" : ip;

		lock (_lock)
		{
			var address = Get(_byAddress, email, now - Hour);
			if (address.Count > 0 && now - address.Last() < ResendDelay)
				return Result.TooSoon;

			Trim(_site, now - Day);
			var siteLastHour = _site.Count(t => t > now - Hour);
			if (siteLastHour >= SiteWidePerHour || _site.Count >= SiteWidePerDay)
			{
				logger.LogWarning("Site-wide sign-in email limit reached ({Hour} in the last hour, {Day} today); refusing to send", siteLastHour, _site.Count);
				return Result.RateLimited;
			}

			if (address.Count >= PerAddressPerHour)
			{
				logger.LogWarning("Sign-in email limit reached for one address; refusing to send");
				return Result.RateLimited;
			}

			var fromIp = Get(_byIp, ip, now - Hour);
			if (fromIp.Count >= PerIpPerHour)
			{
				logger.LogWarning("Sign-in email limit reached for IP {Ip}; refusing to send", ip);
				return Result.RateLimited;
			}

			address.Enqueue(now);
			fromIp.Enqueue(now);
			_site.Enqueue(now);
			Prune(_byAddress, now - Hour);
			Prune(_byIp, now - Hour);
			return Result.Allowed;
		}
	}

	private static Queue<DateTimeOffset> Get(Dictionary<string, Queue<DateTimeOffset>> map, string key, DateTimeOffset cutoff)
	{
		if (!map.TryGetValue(key, out var q))
			map[key] = q = new Queue<DateTimeOffset>();
		Trim(q, cutoff);
		return q;
	}

	private static void Trim(Queue<DateTimeOffset> q, DateTimeOffset cutoff)
	{
		while (q.Count > 0 && q.Peek() <= cutoff)
			q.Dequeue();
	}

	// Drop keys with nothing left in the window so the maps don't grow forever.
	private static void Prune(Dictionary<string, Queue<DateTimeOffset>> map, DateTimeOffset cutoff)
	{
		if (map.Count < 1000)
			return;
		foreach (var key in map.Keys.ToList())
		{
			Trim(map[key], cutoff);
			if (map[key].Count == 0)
				map.Remove(key);
		}
	}
}

// Shown to the visitor as is (Login.razor shows an InvalidOperationException's message).
public sealed class SignInRateLimitedException()
	: InvalidOperationException("Too many sign-in emails have been requested. Please wait a while and try again.");
