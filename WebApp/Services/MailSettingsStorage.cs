using Delfraisse.Mail;
using Microsoft.EntityFrameworkCore;
using SiteEngine.Data;
using SiteEngine.Entities;

namespace WebApp.Services;

// Where the shared mail package (Delfraisse.Mail's MailAccountStore) keeps the
// site's mail setup: the MailSettings table, one row per value. The package
// decides what's stored (the password only ever encrypted); this only saves it.
public sealed class MailSettingsStorage(IDbContextFactory<AppDbContext> dbFactory) : IMailSettingsStorage
{
	public async Task<string?> GetAsync(string key, CancellationToken cancellationToken = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
		return await db.MailSettings
			.Where(s => s.Key == key)
			.Select(s => s.Value)
			.FirstOrDefaultAsync(cancellationToken);
	}

	public async Task SetAsync(string key, string? value, CancellationToken cancellationToken = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
		if (value is null)
		{
			await db.MailSettings.Where(s => s.Key == key).ExecuteDeleteAsync(cancellationToken);
			return;
		}

		var now = DateTimeOffset.UtcNow;
		var updated = await db.MailSettings
			.Where(s => s.Key == key)
			.ExecuteUpdateAsync(s => s.SetProperty(x => x.Value, value).SetProperty(x => x.UpdatedUtc, now), cancellationToken);
		if (updated > 0)
			return;

		db.MailSettings.Add(new MailSetting { Key = key, Value = value, UpdatedUtc = now });
		try
		{
			await db.SaveChangesAsync(cancellationToken);
		}
		catch (DbUpdateException)
		{
			// Someone else added it a moment ago: save over theirs.
			await using var retry = await dbFactory.CreateDbContextAsync(cancellationToken);
			await retry.MailSettings
				.Where(s => s.Key == key)
				.ExecuteUpdateAsync(s => s.SetProperty(x => x.Value, value).SetProperty(x => x.UpdatedUtc, now), cancellationToken);
		}
	}
}
