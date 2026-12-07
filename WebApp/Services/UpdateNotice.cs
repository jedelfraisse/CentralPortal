using System.Collections.Concurrent;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server.Circuits;
using Microsoft.EntityFrameworkCore;
using SiteEngine.Data;
using SiteEngine.Enums;

namespace WebApp.Services;

// "An update is coming" notice shown as a countdown banner on every open page
// (UpdateNoticeBanner). In memory and per process, so the restart that the
// publish causes clears it. See md/PublishPlan.md.
public class UpdateNotice(TimeProvider clock)
{
	// A notice this far past due means the deploy announced an update and then
	// never took the site offline (failed build, cancelled run): stop showing it.
	public static readonly TimeSpan StaleAfter = TimeSpan.FromMinutes(5);
	public const int MaxWarningSeconds = 900;

	private DateTimeOffset? _offlineAt;

	public event Action? Changed;

	public DateTimeOffset? OfflineAt =>
		_offlineAt is { } at && clock.GetUtcNow() <= at + StaleAfter ? at : null;

	public DateTimeOffset Now => clock.GetUtcNow();

	public void Announce(TimeSpan untilOffline)
	{
		_offlineAt = clock.GetUtcNow() + untilOffline;
		Changed?.Invoke();
	}

	public void Clear()
	{
		_offlineAt = null;
		Changed?.Invoke();
	}
}

// Which circuits (open browser tabs) belong to which signed-in user, so the
// deploy can ask "is anyone here?" before deciding whether to wait.
public class ActiveCircuitTracker
{
	private readonly ConcurrentDictionary<string, string?> _circuits = new();

	public void Set(string circuitId, string? identityUserId) => _circuits[circuitId] = identityUserId;
	public void Remove(string circuitId) => _circuits.TryRemove(circuitId, out _);

	public IReadOnlyCollection<string> SignedInUserIds() =>
		_circuits.Values.Where(id => !string.IsNullOrEmpty(id)).Select(id => id!).Distinct().ToList();

	// Everyone with the site open: each signed-in person once (however many
	// tabs), plus each anonymous visitor's tab. Admins count too, so a deploy
	// always gives whoever is here a moment to finish.
	public int ConnectedCount() =>
		SignedInUserIds().Count + _circuits.Values.Count(string.IsNullOrEmpty);
}

public class TrackingCircuitHandler(ActiveCircuitTracker tracker, AuthenticationStateProvider auth) : CircuitHandler
{
	public override async Task OnConnectionUpAsync(Circuit circuit, CancellationToken cancellationToken)
	{
		string? userId = null;
		try
		{
			var state = await auth.GetAuthenticationStateAsync();
			userId = state.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
		}
		catch (InvalidOperationException)
		{
			// Auth state not available on this circuit: count it as anonymous.
		}
		tracker.Set(circuit.Id, userId);
	}

	public override Task OnConnectionDownAsync(Circuit circuit, CancellationToken cancellationToken)
	{
		tracker.Remove(circuit.Id);
		return Task.CompletedTask;
	}

	public override Task OnCircuitClosedAsync(Circuit circuit, CancellationToken cancellationToken)
	{
		tracker.Remove(circuit.Id);
		return Task.CompletedTask;
	}
}

// Who may announce an update. The deploy proves it's allowed by first
// uploading a random one-time token over FTP (only someone with FTP access
// can), then sending the same token in a header. The file sits in the content
// root, which ASP.NET Core never serves; it must be fresh and is deleted once
// used. Anything else gets a 404, so nobody else can put banners on screens.
public class UpdateNoticeGate(IWebHostEnvironment env, TimeProvider clock)
{
	public const string TokenFileName = "update-notice.token";
	public const string HeaderName = "X-Update-Token";
	public static readonly TimeSpan TokenLifetime = TimeSpan.FromMinutes(15);
	private const int MinTokenLength = 32;

	public string TokenPath => Path.Combine(env.ContentRootPath, TokenFileName);

	public bool TryConsume(string? presented)
	{
		var path = TokenPath;
		if (string.IsNullOrEmpty(presented) || !File.Exists(path))
			return false;

		try
		{
			var age = clock.GetUtcNow() - File.GetLastWriteTimeUtc(path);
			var expected = File.ReadAllText(path).Trim();
			File.Delete(path);

			if (age > TokenLifetime || expected.Length < MinTokenLength)
				return false;

			return CryptographicOperations.FixedTimeEquals(
				Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(presented.Trim()));
		}
		catch (IOException)
		{
			return false;
		}
		catch (UnauthorizedAccessException)
		{
			return false;
		}
	}
}

public static class UpdateAnnouncement
{
	public const int DefaultWarningSeconds = 30;

	// Every Division/Local Unit site with its own address, except the one
	// being asked. A host can run a subdomain as a separate process that
	// shares the files but not memory, so the deploy announces to each.
	public static async Task<List<string>> HostedSiteUrlsAsync(IDbContextFactory<AppDbContext> dbFactory, string except)
	{
		await using var db = await dbFactory.CreateDbContextAsync();
		var portalDomain = (await db.PortalConfigs.FirstOrDefaultAsync())?.PortalDomain;
		var sites = await db.Sites
			.Where(s => s.SiteType != SiteType.Portal
				&& s.SiteStatus != SiteStatus.Archived && s.SiteStatus != SiteStatus.Disabled
				&& (s.Hostname != "" || s.Domain != ""))
			.Select(s => new { s.Hostname, s.Domain })
			.ToListAsync();
		return sites
			.Select(s => SiteUrlHelper.BuildPublicUrl(s.Hostname, s.Domain, portalDomain))
			.Where(url => Uri.TryCreate(url, UriKind.Absolute, out var u) && !string.Equals(u.Host, except, StringComparison.OrdinalIgnoreCase))
			.Distinct(StringComparer.OrdinalIgnoreCase)
			.ToList();
	}

	// The banner never promises a countdown the deploy won't wait for.
	public static TimeSpan WarningFor(int connected, int requestedSeconds) =>
		connected > 0 ? TimeSpan.FromSeconds(Math.Clamp(requestedSeconds, 0, UpdateNotice.MaxWarningSeconds)) : TimeSpan.Zero;
}
