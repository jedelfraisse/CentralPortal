using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using SiteEngine.Data;

namespace WebApp.Services;

// Checks a username/password against the configured SMTP server without
// sending anything. An interface so tests can stand in for a real server.
public interface ISmtpLoginChecker
{
	Task VerifyAsync(string host, int port, bool useSsl, string username, string password, CancellationToken cancellationToken);
}

public sealed class MailKitSmtpLoginChecker : ISmtpLoginChecker
{
	public Task VerifyAsync(string host, int port, bool useSsl, string username, string password, CancellationToken cancellationToken) =>
		SmtpMailSender.VerifyLoginAsync(host, port, useSsl, username, password, cancellationToken);
}

public enum EmailRepairOutcome
{
	Repaired,
	Rejected,
	Locked,
	NotConfigured,
}

public record EmailRepairResult(EmailRepairOutcome Outcome, int AttemptsRemaining);

// Backs the hidden /email-repair page (md/EmailRepair.md). Someone who knows
// the SMTP account and its real password can re-save the stored (encrypted)
// password when it's wrong, without signing in — sign-in itself needs working
// email. Proving the mailbox password grants no more than the emailed sign-in
// codes already would, and the only thing this can ever do is replace the
// stored password with one the mail server has just accepted.
//
// Every attempt is counted in PortalConfig.EmailRepairFailedAttempts before
// the check runs, so concurrent tries can't exceed the limit. At
// EmailRepairMaxAttempts it locks until reset in SQL; success resets it to 0.
public class EmailRepairService(
	IDbContextFactory<AppDbContext> dbFactory,
	IDataProtectionProvider dataProtection,
	ISmtpLoginChecker loginChecker,
	EmailFailureLog log)
{
	// Same purpose string as EmailLoginSender/SetupService, so the senders can
	// decrypt what this saves.
	private readonly IDataProtector _protector = dataProtection.CreateProtector("PortalConfig.SmtpPassword");

	public async Task<EmailRepairResult> RepairAsync(string account, string password, CancellationToken cancellationToken = default)
	{
		await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

		var cfg = await db.PortalConfigs.FirstOrDefaultAsync(c => c.Id == SeedData.DefaultGlobalConfigId, cancellationToken);
		if (cfg is null || string.IsNullOrWhiteSpace(cfg.SmtpHost) || string.IsNullOrWhiteSpace(cfg.SmtpUsername))
			return new EmailRepairResult(EmailRepairOutcome.NotConfigured, 0);

		// Count the attempt first, atomically, and only while under the limit.
		var counted = await db.PortalConfigs
			.Where(c => c.Id == cfg.Id && c.EmailRepairFailedAttempts < c.EmailRepairMaxAttempts)
			.ExecuteUpdateAsync(s => s.SetProperty(c => c.EmailRepairFailedAttempts, c => c.EmailRepairFailedAttempts + 1), cancellationToken);

		if (counted == 0)
		{
			log.RecordEvent("Email repair", $"locked attempt for {EmailFailureLog.MaskEmail(account)}");
			return new EmailRepairResult(EmailRepairOutcome.Locked, 0);
		}

		var remaining = Math.Max(0, cfg.EmailRepairMaxAttempts - (cfg.EmailRepairFailedAttempts + 1));

		if (!string.Equals(account?.Trim(), cfg.SmtpUsername.Trim(), StringComparison.OrdinalIgnoreCase))
		{
			log.RecordEvent("Email repair", $"rejected: account did not match ({EmailFailureLog.MaskEmail(account)}), {remaining} attempts left");
			return new EmailRepairResult(EmailRepairOutcome.Rejected, remaining);
		}

		try
		{
			await loginChecker.VerifyAsync(cfg.SmtpHost, cfg.SmtpPort, cfg.UseSsl, cfg.SmtpUsername, password, cancellationToken);
		}
		catch (Exception ex)
		{
			log.Record($"Email repair rejected, {remaining} attempts left", account, ex);
			return new EmailRepairResult(EmailRepairOutcome.Rejected, remaining);
		}

		await db.PortalConfigs
			.Where(c => c.Id == cfg.Id)
			.ExecuteUpdateAsync(s => s
				.SetProperty(c => c.SmtpPassword, _protector.Protect(password))
				.SetProperty(c => c.EmailRepairFailedAttempts, 0), cancellationToken);

		log.RecordEvent("Email repair", $"SUCCESS: stored password replaced for {EmailFailureLog.MaskEmail(account)}");
		return new EmailRepairResult(EmailRepairOutcome.Repaired, cfg.EmailRepairMaxAttempts);
	}
}
