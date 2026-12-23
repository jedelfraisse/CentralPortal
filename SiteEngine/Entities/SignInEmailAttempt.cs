namespace SiteEngine.Entities;

// One sign-in code request: who asked, through which site, and what the mail
// server said. The code itself is never stored. Only the newest 100 are kept
// (WebApp's SignInEmailLog), so a blocked mailbox can be traced back to what
// was sent just before (volume, junk addresses, server replies). Listed in
// md/DataRights.md; it belongs to nobody, since rows are gone within days.
public class SignInEmailAttempt
{
	public long Id { get; set; }
	public DateTimeOffset AttemptedUtc { get; set; } = DateTimeOffset.UtcNow;

	// As typed (trimmed, lower case).
	public string Email { get; set; } = string.Empty;
	public string? IpAddress { get; set; }
	public string? UserAgent { get; set; }

	// The site it came through (centralportal.org, a group's own address, ...).
	public string? Host { get; set; }

	// Sent, TooSoon, RateLimited, Paused, InvalidAddress, NotSetUp, EmailFailed,
	// Banned, NotCreated, DevNotSent, Error.
	public string Outcome { get; set; } = string.Empty;

	// The mailbox that logged in to send, when a send was tried.
	public string? SmtpAccount { get; set; }

	// The mail server's reply or other failure, exception types included.
	public string? Error { get; set; }
	public int? DurationMs { get; set; }

	// The sent email's Message-Id. A delivery failure that comes back later
	// (found by the bounce check, WebApp's SignInBounceHandler) names it, and
	// fills in the two values below.
	public string? MessageId { get; set; }
	public DateTimeOffset? BouncedUtc { get; set; }
	public string? BounceReason { get; set; }
}
