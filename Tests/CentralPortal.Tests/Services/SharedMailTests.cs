using CentralPortal.Tests.Support;
using Delfraisse.Mail;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using SiteEngine.Data;
using SiteEngine.Entities;
using WebApp.Authentication;
using WebApp.Services;

namespace CentralPortal.Tests.Services;

// Central Portal's side of the shared mail package (SharedCode's
// Delfraisse.Mail): where it keeps the settings, moving the account off
// PortalConfig, bounces in the sign-in log, and sign-in codes going through
// MailService. The package's own rules have their own tests in SharedCode.
public class SharedMailTests : IDisposable
{
	private readonly TestDb _db = new();
	private readonly string _root = Path.Combine(Path.GetTempPath(), "cp-mail-tests-" + Guid.NewGuid().ToString("N"));
	private readonly IDataProtectionProvider _protection = new EphemeralDataProtectionProvider();

	public void Dispose()
	{
		_db.Dispose();
		if (Directory.Exists(_root))
			Directory.Delete(_root, recursive: true);
	}

	[Fact]
	public async Task Settings_are_saved_replaced_and_removed()
	{
		var storage = new MailSettingsStorage(_db.Factory);

		Assert.Null(await storage.GetAsync("Mail.Test"));
		await storage.SetAsync("Mail.Test", "one");
		await storage.SetAsync("Mail.Test", "two");
		Assert.Equal("two", await storage.GetAsync("Mail.Test"));
		Assert.Equal(1, _db.CreateContext().MailSettings.Count());

		await storage.SetAsync("Mail.Test", null);
		Assert.Null(await storage.GetAsync("Mail.Test"));
	}

	[Fact]
	public async Task The_old_PortalConfig_account_moves_over_once_with_its_password()
	{
		using (var db = _db.CreateContext())
		{
			var cfg = await db.PortalConfigs.FirstOrDefaultAsync(c => c.Id == SeedData.DefaultGlobalConfigId);
			if (cfg is null)
				db.PortalConfigs.Add(cfg = new PortalConfig { Id = SeedData.DefaultGlobalConfigId });
			cfg.SmtpHost = "mail.example.org";
			cfg.SmtpPort = 465;
			cfg.UseSsl = true;
			cfg.SmtpUsername = "support@example.org";
			cfg.SmtpFromAddress = "support@example.org";
			cfg.SmtpReplyToAddress = "";
			cfg.SmtpPassword = _protection.CreateProtector("PortalConfig.SmtpPassword").Protect("secret");
			cfg.EmailRepairFailedAttempts = 2;
			await db.SaveChangesAsync();
		}

		using var services = Services();
		using var scope = services.CreateScope();
		await PortalConfigMailImport.RunAsync(scope.ServiceProvider, NullLogger.Instance);

		var store = scope.ServiceProvider.GetRequiredService<MailAccountStore>();
		var setup = await store.GetSetupAsync();
		Assert.True(setup.HasPassword);
		Assert.Equal("mail.example.org", setup.Account.Host);
		Assert.Equal(PortalConfigMailImport.FromName, setup.Account.FromName);
		Assert.Null(setup.Account.ReplyTo);
		var (_, smtp) = await store.GetForSendingAsync();
		Assert.Equal("secret", smtp.Password);
		Assert.Equal("2", await scope.ServiceProvider.GetRequiredService<IMailSettingsStorage>().GetAsync(MailAccountStore.RepairFailedAttemptsKey));

		// A second run leaves what's saved alone.
		using (var db = _db.CreateContext())
		{
			var cfg = await db.PortalConfigs.SingleAsync(c => c.Id == SeedData.DefaultGlobalConfigId);
			cfg.SmtpHost = "changed.example.org";
			await db.SaveChangesAsync();
		}
		await PortalConfigMailImport.RunAsync(scope.ServiceProvider, NullLogger.Instance);
		Assert.Equal("mail.example.org", (await store.GetSetupAsync()).Account.Host);
	}

	[Fact]
	public async Task Port_0_from_the_old_settings_becomes_25_and_an_already_moved_account_is_fixed()
	{
		// centralportal.org ran on localhost, port 0 (MailKit's default: 25), no encryption.
		using (var db = _db.CreateContext())
		{
			var cfg = await db.PortalConfigs.FirstOrDefaultAsync(c => c.Id == SeedData.DefaultGlobalConfigId);
			if (cfg is null)
				db.PortalConfigs.Add(cfg = new PortalConfig { Id = SeedData.DefaultGlobalConfigId });
			cfg.SmtpHost = "localhost";
			cfg.SmtpPort = 0;
			cfg.UseSsl = false;
			cfg.SmtpUsername = "support@centralportal.org";
			cfg.SmtpFromAddress = "support@centralportal.org";
			cfg.SmtpPassword = _protection.CreateProtector("PortalConfig.SmtpPassword").Protect("secret");
			await db.SaveChangesAsync();
		}

		using var services = Services();
		using var scope = services.CreateScope();
		var store = scope.ServiceProvider.GetRequiredService<MailAccountStore>();
		var storage = scope.ServiceProvider.GetRequiredService<IMailSettingsStorage>();

		await PortalConfigMailImport.RunAsync(scope.ServiceProvider, NullLogger.Instance);
		Assert.Equal(25, (await store.GetSetupAsync()).Account.Port);

		// An account moved before this fix, with port 0 and repair tries used up by it.
		await store.ImportAsync((await store.GetSetupAsync()).Account with { Port = 0 }, null);
		await storage.SetAsync(MailAccountStore.RepairFailedAttemptsKey, "3");

		await PortalConfigMailImport.RunAsync(scope.ServiceProvider, NullLogger.Instance);
		var (account, smtp) = await store.GetForSendingAsync();
		Assert.Equal(25, account.Port);
		Assert.Equal("secret", smtp.Password);
		Assert.Equal("0", await storage.GetAsync(MailAccountStore.RepairFailedAttemptsKey));
	}

	[Fact]
	public async Task A_bounce_marks_the_sign_in_email_it_answers()
	{
		using (var db = _db.CreateContext())
		{
			db.SignInEmailAttempts.Add(new SignInEmailAttempt { Email = "parent@example.com", Outcome = "Sent", MessageId = "abc123@example.org" });
			db.SignInEmailAttempts.Add(new SignInEmailAttempt { Email = "other@example.com", Outcome = "Sent", MessageId = "other@example.org" });
			await db.SaveChangesAsync();
		}

		var handler = new SignInBounceHandler(_db.Factory, FailureLog(), NullLogger<SignInBounceHandler>.Instance);
		await handler.HandleAsync(new DeliveryFailure
		{
			Recipients = [new FailedRecipient("parent@example.com", "550 5.7.1 [ESA] Sender blocked.")],
			OriginalMessageId = "<abc123@example.org>",
			ReceivedAt = DateTimeOffset.UtcNow,
		});

		using var check = _db.CreateContext();
		var bounced = check.SignInEmailAttempts.Single(a => a.MessageId == "abc123@example.org");
		Assert.NotNull(bounced.BouncedUtc);
		Assert.Contains("Sender blocked", bounced.BounceReason);
		Assert.Null(check.SignInEmailAttempts.Single(a => a.MessageId == "other@example.org").BouncedUtc);
	}

	[Fact]
	public async Task Sign_in_codes_go_through_the_shared_rules_and_development_never_sends()
	{
		using var services = Services(environment: "Development");
		using var scope = services.CreateScope();
		var sender = new EmailLoginSender(scope.ServiceProvider.GetRequiredService<MailService>(), _db.Factory);

		var sent = await sender.SendLoginCodeAsync("parent@bayside-pta.us", "123456", LoginEmailTemplate.Welcome, "203.0.113.5");
		Assert.Equal(MailSendOutcome.NotSentInDevelopment, sent.Outcome);
		Assert.Contains("123456", sent.DevelopmentEmail!.TextBody);

		// The same address again right away: the earlier code still works.
		var again = await sender.SendLoginCodeAsync("parent@bayside-pta.us", "654321", LoginEmailTemplate.WelcomeBack, "203.0.113.5");
		Assert.Equal(MailSendOutcome.TooSoon, again.Outcome);

		var junk = await sender.SendLoginCodeAsync("someone@example.com", "111111", LoginEmailTemplate.Welcome, "203.0.113.5");
		Assert.Equal(MailSendOutcome.InvalidAddress, junk.Outcome);
	}

	[Fact]
	public async Task While_paused_only_a_platform_admins_own_code_is_tried()
	{
		using (var db = _db.CreateContext())
		{
			var admin = new SiteEngine.Identity.Person { Email = "owner@bayside-pta.us", DisplayName = "Owner" };
			db.People.Add(admin);
			db.PlatformRoles.Add(new SiteEngine.Identity.PlatformRole { PersonId = admin.Id, Role = SiteRole.SuperAdmin });
			await db.SaveChangesAsync();
		}
		using var services = Services();
		using var scope = services.CreateScope();
		await scope.ServiceProvider.GetRequiredService<MailAccountStore>().PauseAsync(MailPauseCause.Send, "550 5.7.1 Sender blocked");
		var sender = new EmailLoginSender(scope.ServiceProvider.GetRequiredService<MailService>(), _db.Factory);

		var visitor = await sender.SendLoginCodeAsync("parent@bayside-pta.us", "123456", LoginEmailTemplate.Welcome, "203.0.113.5");
		Assert.Equal(MailSendOutcome.Paused, visitor.Outcome);

		// The admin's goes on to the mail account (none is saved in this test, so: not set up).
		var admin2 = await sender.SendLoginCodeAsync("Owner@Bayside-PTA.us", "654321", LoginEmailTemplate.WelcomeBack, "203.0.113.6");
		Assert.Equal(MailSendOutcome.NotSetUp, admin2.Outcome);
	}

	[Fact]
	public void A_code_is_only_good_once_it_is_stored()
	{
		var codes = new PasswordlessCodeStore();
		var code = PasswordlessCodeStore.NewCode();
		Assert.False(codes.Validate("parent@example.org", code));
		codes.Store("parent@example.org", code);
		Assert.True(codes.Validate("parent@example.org", code));
	}

	private ServiceProvider Services(string environment = "Production")
	{
		var services = new ServiceCollection();
		services.AddLogging();
		services.AddSingleton(_db.Factory);
		services.AddSingleton(_protection);
		services.AddSingleton<Microsoft.Extensions.Hosting.IHostEnvironment>(new FakeEnv(_root) { EnvironmentName = environment });
		services.AddDelfraisseMail<MailSettingsStorage>();
		return services.BuildServiceProvider();
	}

	private EmailFailureLog FailureLog() => new(new FakeEnv(_root), NullLogger<EmailFailureLog>.Instance);

	private sealed class FakeEnv(string root) : IWebHostEnvironment
	{
		public string WebRootPath { get; set; } = root;
		public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
		public string ApplicationName { get; set; } = "Tests";
		public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
		public string ContentRootPath { get; set; } = root;
		public string EnvironmentName { get; set; } = "Test";
	}
}
