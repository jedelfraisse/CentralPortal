using Delfraisse.Mail;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using SiteEngine.Data;

namespace WebApp.Services;

// One time, at startup: copies the mail account that used to live on
// PortalConfig (SmtpHost ... SmtpPassword) into the shared mail package's
// MailSettings, so moving to Delfraisse.Mail doesn't need anyone to type the
// password again. Does nothing once an account is saved there. The old
// PortalConfig columns are no longer read by anything else; a later release
// can drop them.
public static class PortalConfigMailImport
{
	public const string FromName = "Central Portal";

	public static async Task RunAsync(IServiceProvider services, ILogger logger, CancellationToken cancellationToken = default)
	{
		var storage = services.GetRequiredService<IMailSettingsStorage>();
		var store = services.GetRequiredService<MailAccountStore>();
		if (await storage.GetAsync(MailAccountStore.AccountKey, cancellationToken) is not null)
		{
			await FixUnsetPortAsync(store, storage, logger, cancellationToken);
			return;
		}

		var dbFactory = services.GetRequiredService<IDbContextFactory<AppDbContext>>();
		await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
		var cfg = await db.PortalConfigs.AsNoTracking()
			.FirstOrDefaultAsync(c => c.Id == SeedData.DefaultGlobalConfigId, cancellationToken);
		if (cfg is null || string.IsNullOrWhiteSpace(cfg.SmtpHost) || string.IsNullOrWhiteSpace(cfg.SmtpUsername))
			return;

		string? password = null;
		if (!string.IsNullOrEmpty(cfg.SmtpPassword))
		{
			try
			{
				password = services.GetRequiredService<IDataProtectionProvider>()
					.CreateProtector("PortalConfig.SmtpPassword")
					.Unprotect(cfg.SmtpPassword);
			}
			catch (System.Security.Cryptography.CryptographicException)
			{
				logger.LogWarning("The old saved email password can't be read; save it again on the email repair page.");
			}
		}

		var account = new MailAccount
		{
			Host = cfg.SmtpHost,
			Port = PortOrDefault(cfg.SmtpPort),
			UseSsl = cfg.UseSsl,
			Username = cfg.SmtpUsername,
			FromAddress = string.IsNullOrWhiteSpace(cfg.SmtpFromAddress) ? cfg.SmtpUsername : cfg.SmtpFromAddress,
			FromName = FromName,
			ReplyTo = string.IsNullOrWhiteSpace(cfg.SmtpReplyToAddress) ? null : cfg.SmtpReplyToAddress,
		};
		await store.ImportAsync(account, password, cancellationToken);
		await storage.SetAsync(MailAccountStore.RepairFailedAttemptsKey, cfg.EmailRepairFailedAttempts.ToString(), cancellationToken);
		await storage.SetAsync(MailAccountStore.RepairMaxAttemptsKey, cfg.EmailRepairMaxAttempts.ToString(), cancellationToken);

		logger.LogInformation("Moved the mail account {Account} from PortalConfig to MailSettings (password {Password}).",
			account.Username, password is null ? "not moved" : "moved");
	}

	// The old sender passed port 0 straight to MailKit, which means "the
	// default": 25 (STARTTLS when offered). centralportal.org ran that way
	// (localhost, port 0). The shared package needs a real port, or it treats
	// the account as not set up and the repair page refuses every try.
	public const int DefaultSmtpPort = 25;

	public static int PortOrDefault(int port) => port > 0 ? port : DefaultSmtpPort;

	// For an account already moved with port 0 (2026-12-23): give it the port
	// the old sender really used, and clear the repair tries that failed only
	// because of it.
	private static async Task FixUnsetPortAsync(MailAccountStore store, IMailSettingsStorage storage, ILogger logger, CancellationToken cancellationToken)
	{
		var setup = await store.GetSetupAsync(cancellationToken);
		if (setup.FromStartingValues || setup.Account.Port > 0)
			return;

		await store.ImportAsync(setup.Account with { Port = DefaultSmtpPort }, password: null, cancellationToken);
		await storage.SetAsync(MailAccountStore.RepairFailedAttemptsKey, "0", cancellationToken);
		logger.LogWarning("The mail account {Account} had no port; set it to {Port}, as the old sender used.", setup.Account.Username, DefaultSmtpPort);
	}
}
