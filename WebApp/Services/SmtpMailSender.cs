using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace WebApp.Services;

// Centralizes every outbound SMTP send in the app (login codes, setup-wizard
// tests, Global Admin's test email) behind MailKit instead of the legacy
// System.Net.Mail.SmtpClient. That legacy client has a known parser gap
// against servers that advertise the older "250-AUTH=..." (equals-sign)
// EHLO extension syntax alongside the modern "250-AUTH ..." line — smtp4dev
// does exactly this for old-client compatibility — and reports the whole
// EHLO response as invalid even though the server is perfectly real and
// RFC-valid. MailKit parses it correctly. See EmailLoginSender and
// SetupService for the callers this replaced.
public static class SmtpMailSender
{
	// A login/test email has no legitimate reason to take anywhere near
	// MailKit's own default connect/send timeouts; fail fast against a
	// genuinely misconfigured host instead of leaving a caller (e.g.
	// Login.razor's button) waiting. 30s (not less) specifically because a
	// dev-time SMTP relay hosted on something like a Fly.io machine with
	// auto-stop enabled can take several seconds to wake from idle on the
	// first request after a gap — the TCP connect succeeds instantly via the
	// platform's edge proxy well before the app itself is actually ready to
	// speak SMTP, so a too-short timeout reads as a hard failure when it's
	// really just a cold start.
	private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

	public const string DefaultSenderName = "Central Portal";

	// Connects and logs in only — no message is sent. Throws when the server
	// rejects the login (535 etc.), the TLS handshake fails, or it can't connect.
	public static async Task VerifyLoginAsync(
		string host, int port, bool useSsl, string username, string password,
		CancellationToken cancellationToken = default)
	{
		using var client = new SmtpClient { Timeout = (int)Timeout.TotalMilliseconds };
		var socketOptions = useSsl ? SecureSocketOptions.Auto : SecureSocketOptions.None;
		await client.ConnectAsync(host, port, socketOptions, cancellationToken);
		await client.AuthenticateAsync(username, password, cancellationToken);
		await client.DisconnectAsync(true, cancellationToken);
	}

	public static async Task SendAsync(
		string host, int port, bool useSsl, string username, string password,
		string fromAddress, string? replyToAddress, IEnumerable<string> toAddresses,
		string subject, string body, CancellationToken cancellationToken = default,
		string? htmlBody = null)
	{
		// Always log in to the mail server before sending (same rule in
		// delfraisseapp and MoneyWeb). Unauthenticated sends get rejected or
		// flagged by the host, so a missing account is an error, not a skip.
		if (string.IsNullOrWhiteSpace(username))
			throw new InvalidOperationException("No SMTP account is set, and email is never sent without logging in. Set it in Global Admin → System → Email Server.");

		var message = BuildMessage(fromAddress, replyToAddress, toAddresses, subject, body, htmlBody);

		using var client = new SmtpClient { Timeout = (int)Timeout.TotalMilliseconds };

		// Auto/None mirrors what System.Net.Mail.SmtpClient.EnableSsl meant:
		// true negotiated TLS (STARTTLS — that client never supported implicit
		// TLS on connect), false meant plaintext only, never negotiate.
		var socketOptions = useSsl ? SecureSocketOptions.Auto : SecureSocketOptions.None;
		await client.ConnectAsync(host, port, socketOptions, cancellationToken);

		await client.AuthenticateAsync(username, password, cancellationToken);

		await client.SendAsync(message, cancellationToken);
		await client.DisconnectAsync(true, cancellationToken);
	}

	// Builds the message without sending it (kept separate so it can be tested).
	public static MimeMessage BuildMessage(
		string fromAddress, string? replyToAddress, IEnumerable<string> toAddresses,
		string subject, string body, string? htmlBody = null)
	{
		var message = new MimeMessage();
		var from = MailboxAddress.Parse(fromAddress);
		// A bare address ("support@…") reads as automated to spam filters and
		// people; show who it's from unless the setting already names someone.
		if (string.IsNullOrWhiteSpace(from.Name))
			from.Name = DefaultSenderName;
		message.From.Add(from);
		// Message-Id on our own domain, not the sending machine's name ("…@p1400").
		var fromDomain = from.Domain;
		if (!string.IsNullOrWhiteSpace(fromDomain))
			message.MessageId = MimeKit.Utils.MimeUtils.GenerateMessageId(fromDomain);

		foreach (var to in toAddresses)
			message.To.Add(MailboxAddress.Parse(to));

		if (!string.IsNullOrWhiteSpace(replyToAddress))
			message.ReplyTo.Add(MailboxAddress.Parse(replyToAddress));

		message.Subject = subject;
		// With an HTML version, send both (multipart/alternative): mail apps
		// that can't or won't show HTML fall back to the plain text.
		message.Body = htmlBody is null
			? new TextPart("plain") { Text = body }
			: new BodyBuilder { TextBody = body, HtmlBody = htmlBody }.ToMessageBody();
		return message;
	}
}
