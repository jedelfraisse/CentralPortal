using Delfraisse.Mail;

namespace WebApp.Authentication;

public enum LoginEmailTemplate
{
	Welcome,
	WelcomeBack
}

public interface IEmailLoginSender
{
	// Never throws for a mail problem: the result says what happened.
	Task<MailSendResult> SendLoginCodeAsync(string email, string code, LoginEmailTemplate template, string? clientIp, CancellationToken cancellationToken = default);
}
