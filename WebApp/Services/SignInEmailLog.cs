using Microsoft.EntityFrameworkCore;
using SiteEngine.Data;
using SiteEngine.Entities;

namespace WebApp.Services;

// Keeps the newest Keep sign-in code requests in SignInEmailAttempts and drops
// the rest (see SignInEmailAttempt). Never throws: a logging problem must not
// stop anyone signing in.
public sealed class SignInEmailLog(IDbContextFactory<AppDbContext> dbFactory, ILogger<SignInEmailLog> logger)
{
	public const int Keep = 100;

	public async Task RecordAsync(SignInEmailAttempt attempt, bool sendTried, CancellationToken cancellationToken = default)
	{
		try
		{
			await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

			if (sendTried && attempt.SmtpAccount is null)
				attempt.SmtpAccount = await db.PortalConfigs
					.Where(c => c.Id == SeedData.DefaultGlobalConfigId)
					.Select(c => c.SmtpUsername)
					.FirstOrDefaultAsync(cancellationToken);

			attempt.Email = Truncate(attempt.Email, 256) ?? string.Empty;
			attempt.IpAddress = Truncate(attempt.IpAddress, 64);
			attempt.UserAgent = Truncate(attempt.UserAgent, 512);
			attempt.Host = Truncate(attempt.Host, 255);
			attempt.SmtpAccount = Truncate(attempt.SmtpAccount, 256);
			attempt.Error = Truncate(attempt.Error, 2000);

			db.SignInEmailAttempts.Add(attempt);
			await db.SaveChangesAsync(cancellationToken);

			var cutoff = await db.SignInEmailAttempts
				.OrderByDescending(a => a.Id)
				.Skip(Keep)
				.Select(a => (long?)a.Id)
				.FirstOrDefaultAsync(cancellationToken);
			if (cutoff is not null)
				await db.SignInEmailAttempts.Where(a => a.Id <= cutoff).ExecuteDeleteAsync(cancellationToken);
		}
		catch (Exception ex)
		{
			logger.LogWarning(ex, "Could not record a sign-in email attempt");
		}
	}

	// "Type: message" for the exception and its causes, which is where MailKit
	// puts the server's reply (e.g. "535: Invalid Username or Password").
	public static string Describe(Exception ex)
	{
		var parts = new List<string>();
		for (var e = ex; e is not null && parts.Count < 4; e = e.InnerException)
		{
			var status = e is MailKit.Net.Smtp.SmtpCommandException sce ? $" [{(int)sce.StatusCode} {sce.ErrorCode}]" : "";
			parts.Add($"{e.GetType().Name}{status}: {e.Message}");
		}
		return string.Join(" <- ", parts);
	}

	private static string? Truncate(string? s, int max) =>
		s is null ? null : s.Length <= max ? s : s[..max];
}
