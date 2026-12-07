using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using SiteEngine.Data;

namespace WebApp.Services;

// Decides whether search engines may list a request's site. A site is hidden
// (every response carries "X-Robots-Tag: noindex, nofollow") when the whole
// installation is hidden (PortalConfig.HideFromSearchEngines: test copies such
// as stage) or the site itself hasn't been switched on
// (Site.ShowInSearchEngines: off until launch).
//
// A header rather than robots.txt on purpose: robots.txt stops Google from
// re-reading pages, so it never sees the noindex and old listings linger.
//
// Answers are cached per host for a minute so this doesn't query on every
// request; the admin pages call Invalidate() after a change.
public class SearchIndexingPolicy(IDbContextFactory<AppDbContext> dbFactory)
{
	public const string HeaderName = "X-Robots-Tag";
	public const string HeaderValue = "noindex, nofollow";
	private static readonly TimeSpan CacheFor = TimeSpan.FromMinutes(1);

	private readonly ConcurrentDictionary<string, (bool Hide, DateTimeOffset Until)> _cache = new();

	public async Task<bool> ShouldHideAsync(string host)
	{
		host = host.ToLowerInvariant().Split(':')[0];
		if (_cache.TryGetValue(host, out var hit) && hit.Until > DateTimeOffset.UtcNow)
			return hit.Hide;

		var hide = await DecideAsync(host);
		_cache[host] = (hide, DateTimeOffset.UtcNow + CacheFor);
		return hide;
	}

	public void Invalidate() => _cache.Clear();

	public async Task<bool> IsWholeInstallationHiddenAsync()
	{
		await using var db = await dbFactory.CreateDbContextAsync();
		return await db.PortalConfigs.AnyAsync(c => c.HideFromSearchEngines);
	}

	// Global Admin → Global Settings.
	public async Task SetWholeInstallationHiddenAsync(bool hidden)
	{
		await using (var db = await dbFactory.CreateDbContextAsync())
		{
			foreach (var config in await db.PortalConfigs.ToListAsync())
				config.HideFromSearchEngines = hidden;
			await db.SaveChangesAsync();
		}
		Invalidate();
	}

	// Global Admin → Sites → a site → Search engines. Returns false if the
	// site no longer exists.
	public async Task<bool> SetSiteShownAsync(Guid siteId, bool shown)
	{
		await using (var db = await dbFactory.CreateDbContextAsync())
		{
			var site = await db.Sites.FirstOrDefaultAsync(s => s.Id == siteId);
			if (site is null)
				return false;
			site.ShowInSearchEngines = shown;
			site.UpdatedAtUtc = DateTimeOffset.UtcNow;
			await db.SaveChangesAsync();
		}
		Invalidate();
		return true;
	}

	private async Task<bool> DecideAsync(string host)
	{
		await using (var db = await dbFactory.CreateDbContextAsync())
		{
			if (await db.PortalConfigs.AnyAsync(c => c.HideFromSearchEngines))
				return true;
		}

		// Same host → site matching the site itself uses.
		var context = new RuntimeSiteContext(dbFactory);
		await context.InitializeAsync(host);
		return context.CurrentSite is { ShowInSearchEngines: false };
	}
}
