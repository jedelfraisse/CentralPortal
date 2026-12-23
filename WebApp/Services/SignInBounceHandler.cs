using Delfraisse.Mail;
using Microsoft.EntityFrameworkCore;
using SiteEngine.Data;

namespace WebApp.Services;

// Called by the shared bounce check (Delfraisse.Mail's BounceCheckService) for
// each delivery failure it finds in the sending mailbox. Marks the sign-in
// request it answers (same Message-Id) in the sign-in email log, so the admin
// can see which sends bounced and why ("Sender blocked" and so on). A bounce
// for anything older than the newest 100 requests is only written to the log.
public sealed class SignInBounceHandler(
	IDbContextFactory<AppDbContext> dbFactory,
	EmailFailureLog failureLog,
	ILogger<SignInBounceHandler> logger) : IBounceHandler
{
	public async Task HandleAsync(DeliveryFailure failure, CancellationToken cancellationToken = default)
	{
		var reason = string.Join("; ", failure.Recipients.Select(r => r.Reason));
		if (reason.Length > 1000)
			reason = reason[..1000];
		var to = failure.Recipients.FirstOrDefault()?.Address;
		failureLog.RecordEvent("Bounce", $"{EmailFailureLog.MaskEmail(to)}: {reason}");

		if (string.IsNullOrWhiteSpace(failure.OriginalMessageId))
		{
			logger.LogWarning("A delivery failure came back without the original Message-Id: {Reason}", reason);
			return;
		}

		var messageId = failure.OriginalMessageId.Trim('<', '>', ' ');
		await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
		var marked = await db.SignInEmailAttempts
			.Where(a => a.MessageId == messageId)
			.ExecuteUpdateAsync(s => s
				.SetProperty(a => a.BouncedUtc, failure.ReceivedAt)
				.SetProperty(a => a.BounceReason, reason), cancellationToken);

		if (marked == 0)
			logger.LogWarning("Delivery failure for {MessageId} (not in the sign-in email log): {Reason}", messageId, reason);
	}
}
