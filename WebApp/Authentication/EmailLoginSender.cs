using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Hosting;
using Microsoft.EntityFrameworkCore;
using SiteEngine.Data;
using SiteEngine.Entities;
using WebApp.Services;

namespace WebApp.Authentication;

public class EmailLoginSender : IEmailLoginSender
{
	private readonly IDbContextFactory<AppDbContext> _dbFactory;
	private readonly IDataProtector _protector;
	private readonly IHostEnvironment _environment;

	public EmailLoginSender(IDbContextFactory<AppDbContext> dbFactory, IDataProtectionProvider provider, IHostEnvironment environment)
	{
		_environment = environment;
		_dbFactory = dbFactory;
		_protector = provider.CreateProtector("PortalConfig.SmtpPassword");
	}

	public async Task SendLoginCodeAsync(string email, string code, LoginEmailTemplate template, CancellationToken cancellationToken = default)
	{
		if (_environment.IsDevelopment())
			throw new DevelopmentEmailSkippedException();

		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

		// Load SMTP from PortalConfig
		var cfg = await db.PortalConfigs
			.FirstOrDefaultAsync(c => c.Id == SeedData.DefaultGlobalConfigId, cancellationToken);

		if (cfg == null)
			throw new InvalidOperationException("PortalConfig not found. SMTP settings are not available.");

		// Decrypt password
		var smtpPassword = _protector.Unprotect(cfg.SmtpPassword);

		var content = LoginEmailContent.Build(code, template, PasswordlessCodeStore.Lifetime);

		await SmtpMailSender.SendAsync(
			cfg.SmtpHost, cfg.SmtpPort, cfg.UseSsl, cfg.SmtpUsername, smtpPassword,
			cfg.SmtpFromAddress, replyToAddress: null, toAddresses: [email],
			content.Subject, content.Text, cancellationToken, content.Html);
	}
}
