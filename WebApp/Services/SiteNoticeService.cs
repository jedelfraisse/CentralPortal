using Microsoft.EntityFrameworkCore;
using SiteEngine.Data;
using SiteEngine.Entities;
using SiteEngine.Enums;

namespace WebApp.Services;

// The site notice: a strip at the top of every page saying something visitors
// should know before they enter anything, such as "continued development, data may
// be reset" today, or "Demo site: resets at 3:40 PM" on a demo later.
//
// Two levels, like search engines (SearchIndexingPolicy):
// - Portal-wide (Global Admin → Global Settings): on/off and the wording, for
//   every site that follows the Portal. PortalConfig.ShowSiteNotice/SiteNoticeText.
// - Per site (Global Admin → Sites → a site): follow the Portal, always show or
//   never show, and optionally its own wording. Site.NoticeMode/NoticeText.
public class SiteNoticeService(IDbContextFactory<AppDbContext> dbFactory)
{
	public const int MaxTextLength = 500;

	// The text a site shows, or null for no notice.
	public static string? Resolve(PortalConfig? config, Site? site)
	{
		var show = site?.NoticeMode switch
		{
			SiteNoticeMode.Show => true,
			SiteNoticeMode.Hide => false,
			_ => config?.ShowSiteNotice ?? false,
		};
		if (!show)
			return null;

		var text = Clean(site?.NoticeText) ?? Clean(config?.SiteNoticeText) ?? PortalConfig.DefaultSiteNoticeText;
		return text;
	}

	// For the page being shown: matches the host to its site the same way the
	// site itself does.
	public async Task<string?> GetForHostAsync(string host)
	{
		var context = new RuntimeSiteContext(dbFactory);
		await context.InitializeAsync(host);

		await using var db = await dbFactory.CreateDbContextAsync();
		var config = await db.PortalConfigs.AsNoTracking().FirstOrDefaultAsync();
		return Resolve(config, context.CurrentSite);
	}

	// Global Admin → Global Settings.
	public async Task SetPortalNoticeAsync(bool show, string? text)
	{
		await using var db = await dbFactory.CreateDbContextAsync();
		foreach (var config in await db.PortalConfigs.ToListAsync())
		{
			config.ShowSiteNotice = show;
			config.SiteNoticeText = Truncate(Clean(text)) ?? PortalConfig.DefaultSiteNoticeText;
		}
		await db.SaveChangesAsync();
	}

	// Global Admin → Sites → a site. Returns false if the site no longer exists.
	public async Task<bool> SetSiteNoticeAsync(Guid siteId, SiteNoticeMode mode, string? text)
	{
		await using var db = await dbFactory.CreateDbContextAsync();
		var site = await db.Sites.FirstOrDefaultAsync(s => s.Id == siteId);
		if (site is null)
			return false;
		site.NoticeMode = mode;
		site.NoticeText = Truncate(Clean(text));
		site.UpdatedAtUtc = DateTimeOffset.UtcNow;
		await db.SaveChangesAsync();
		return true;
	}

	private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

	private static string? Truncate(string? value) =>
		value is { Length: > MaxTextLength } ? value[..MaxTextLength] : value;
}
