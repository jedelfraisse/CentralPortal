using Delfraisse.Mail;
using Microsoft.EntityFrameworkCore;
using SiteEngine.Data;
using SiteEngine.Enums;

namespace WebApp.Authentication;

// Sign-in codes go through the shared mail package (Delfraisse.Mail's
// MailService), with the same rules as every Delfraisse site: a real address,
// not while sending is paused, the send limit, never in Development, and
// always logged in to the mail server. A platform admin's own code (Global
// Admin or Portal admin) goes even while paused, so they can sign in and fix it.
public class EmailLoginSender(MailService mail, IDbContextFactory<AppDbContext> dbFactory) : IEmailLoginSender
{
	public async Task<MailSendResult> SendLoginCodeAsync(string email, string code, LoginEmailTemplate template, string? clientIp, CancellationToken cancellationToken = default)
	{
		var content = LoginEmailContent.Build(code, template, WebApp.Services.PasswordlessCodeStore.Lifetime);
		return await mail.SendAsync(new MailRequest(email, content.Subject, content.Text)
		{
			HtmlBody = content.Html,
			Purpose = MailPurpose.SignInCode,
			ClientIp = clientIp,
			IgnorePause = await IsPlatformAdminAsync(email, cancellationToken),
		}, cancellationToken);
	}

	private async Task<bool> IsPlatformAdminAsync(string email, CancellationToken cancellationToken)
	{
		var normalized = EmailAddress.Normalize(email);
		await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
		return await db.PlatformRoles.AnyAsync(r =>
			(r.Role == SiteRole.SuperAdmin || r.Role == SiteRole.SiteAdmin) && r.Person.Email == normalized, cancellationToken);
	}
}
