using Delfraisse.Mail;

namespace WebApp.Authentication;

// Sign-in codes go through the shared mail package (Delfraisse.Mail's
// MailService), with the same rules as every Delfraisse site: a real address,
// not while sending is paused, the send limit, never in Development, and
// always logged in to the mail server.
public class EmailLoginSender(MailService mail) : IEmailLoginSender
{
	public Task<MailSendResult> SendLoginCodeAsync(string email, string code, LoginEmailTemplate template, string? clientIp, CancellationToken cancellationToken = default)
	{
		var content = LoginEmailContent.Build(code, template, WebApp.Services.PasswordlessCodeStore.Lifetime);
		return mail.SendAsync(new MailRequest(email, content.Subject, content.Text)
		{
			HtmlBody = content.Html,
			Purpose = MailPurpose.SignInCode,
			ClientIp = clientIp,
		}, cancellationToken);
	}
}
