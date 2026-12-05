using Bunit;
using CentralPortal.Tests.Support;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using SiteEngine.Data;
using SiteEngine.Entities;
using WebApp.Components.SharedPages;
using WebApp.Services;

namespace CentralPortal.Tests.Services;

public class EmailRepairServiceTests : IDisposable
{
	private const string Account = "centralportal@example.org";
	private const string RightPassword = "correct horse";
	private const string Host = "mail.example.org";

	private readonly TestDb _db = new();
	private readonly string _root = Path.Combine(Path.GetTempPath(), "cp-tests-" + Guid.NewGuid().ToString("N"));
	private readonly IDataProtector _protector;
	private readonly FakeChecker _checker = new();
	private readonly EmailRepairService _service;

	public EmailRepairServiceTests()
	{
		var protection = new EphemeralDataProtectionProvider();
		_protector = protection.CreateProtector("PortalConfig.SmtpPassword");
		var log = new EmailFailureLog(new FakeEnv(_root), NullLogger<EmailFailureLog>.Instance);
		_service = new EmailRepairService(_db.Factory, protection, _checker, log);

		using var db = _db.CreateContext();
		db.PortalConfigs.Add(new PortalConfig
		{
			Id = SeedData.DefaultGlobalConfigId,
			PortalName = "Central Portal",
			PortalDomain = "example.org",
			SmtpHost = Host,
			SmtpPort = 587,
			UseSsl = true,
			SmtpUsername = Account,
			SmtpFromAddress = Account,
			SmtpPassword = _protector.Protect("old wrong password"),
		});
		db.SaveChanges();
	}

	public void Dispose()
	{
		_db.Dispose();
		if (Directory.Exists(_root))
			Directory.Delete(_root, recursive: true);
	}

	private PortalConfig Config()
	{
		using var db = _db.CreateContext();
		return db.PortalConfigs.AsNoTracking().Single();
	}

	private void Sql(Action<PortalConfig> change)
	{
		using var db = _db.CreateContext();
		var cfg = db.PortalConfigs.Single();
		change(cfg);
		db.SaveChanges();
	}

	[Fact]
	public async Task Right_account_and_password_saves_it_encrypted_and_resets_attempts()
	{
		Sql(c => c.EmailRepairFailedAttempts = 3);

		var result = await _service.RepairAsync(Account, RightPassword);

		Assert.Equal(EmailRepairOutcome.Repaired, result.Outcome);
		var cfg = Config();
		Assert.Equal(RightPassword, _protector.Unprotect(cfg.SmtpPassword));
		Assert.NotEqual(RightPassword, cfg.SmtpPassword);
		Assert.Equal(0, cfg.EmailRepairFailedAttempts);
		Assert.Equal((Host, 587, true, Account), _checker.LastCall);
	}

	[Fact]
	public async Task Account_match_ignores_case_and_spaces()
	{
		var result = await _service.RepairAsync("  CentralPortal@Example.org ", RightPassword);

		Assert.Equal(EmailRepairOutcome.Repaired, result.Outcome);
	}

	[Fact]
	public async Task Wrong_password_is_counted_and_changes_nothing()
	{
		var before = Config().SmtpPassword;

		var result = await _service.RepairAsync(Account, "guess");

		Assert.Equal(EmailRepairOutcome.Rejected, result.Outcome);
		Assert.Equal(4, result.AttemptsRemaining);
		Assert.Equal(1, Config().EmailRepairFailedAttempts);
		Assert.Equal(before, Config().SmtpPassword);
	}

	[Fact]
	public async Task Wrong_account_is_counted_without_contacting_the_mail_server()
	{
		var result = await _service.RepairAsync("bob@bob.com", RightPassword);

		Assert.Equal(EmailRepairOutcome.Rejected, result.Outcome);
		Assert.Equal(1, Config().EmailRepairFailedAttempts);
		Assert.Null(_checker.LastCall);
	}

	[Fact]
	public async Task Locks_after_five_failures_even_for_the_right_password()
	{
		for (var i = 0; i < 5; i++)
			await _service.RepairAsync(Account, "guess " + i);
		_checker.LastCall = null;

		var result = await _service.RepairAsync(Account, RightPassword);

		Assert.Equal(EmailRepairOutcome.Locked, result.Outcome);
		Assert.Null(_checker.LastCall);
		Assert.Equal(5, Config().EmailRepairFailedAttempts);
	}

	[Fact]
	public async Task Resetting_the_count_in_SQL_unlocks_it()
	{
		Sql(c => c.EmailRepairFailedAttempts = 5);
		Assert.Equal(EmailRepairOutcome.Locked, (await _service.RepairAsync(Account, RightPassword)).Outcome);

		Sql(c => c.EmailRepairFailedAttempts = 0);

		Assert.Equal(EmailRepairOutcome.Repaired, (await _service.RepairAsync(Account, RightPassword)).Outcome);
	}

	[Fact]
	public async Task Raising_the_maximum_in_SQL_allows_more_attempts()
	{
		Sql(c => { c.EmailRepairFailedAttempts = 5; c.EmailRepairMaxAttempts = 7; });

		var result = await _service.RepairAsync(Account, "guess");

		Assert.Equal(EmailRepairOutcome.Rejected, result.Outcome);
		Assert.Equal(1, result.AttemptsRemaining);
	}

	[Fact]
	public async Task Changing_the_account_in_SQL_changes_who_can_repair()
	{
		Sql(c => c.SmtpUsername = "bob@bob.com");

		Assert.Equal(EmailRepairOutcome.Rejected, (await _service.RepairAsync(Account, RightPassword)).Outcome);
		Assert.Equal(EmailRepairOutcome.Repaired, (await _service.RepairAsync("bob@bob.com", RightPassword)).Outcome);
	}

	[Fact]
	public async Task Unconfigured_email_is_reported_and_not_counted()
	{
		Sql(c => c.SmtpHost = "");

		var result = await _service.RepairAsync(Account, RightPassword);

		Assert.Equal(EmailRepairOutcome.NotConfigured, result.Outcome);
		Assert.Equal(0, Config().EmailRepairFailedAttempts);
	}

	[Fact]
	public async Task Attempts_are_written_to_the_email_log_without_the_password()
	{
		await _service.RepairAsync(Account, "guess");
		await _service.RepairAsync(Account, RightPassword);

		var text = File.ReadAllText(Path.Combine(_root, "logs", "email-errors.log"));
		Assert.Contains("Email repair rejected", text);
		Assert.Contains("SUCCESS", text);
		Assert.DoesNotContain(RightPassword, text);
		Assert.DoesNotContain("guess", text);
	}

	[Fact]
	public void Page_never_shows_server_details()
	{
		using var ctx = new Bunit.TestContext();
		ctx.Services.AddSingleton(_service);

		var cut = ctx.RenderComponent<EmailRepair>();

		Assert.DoesNotContain(Host, cut.Markup);
		Assert.DoesNotContain(Account, cut.Markup);
		Assert.Contains("type=\"password\"", cut.Markup);
	}

	[Fact]
	public void Page_reports_a_rejection_with_attempts_left()
	{
		using var ctx = new Bunit.TestContext();
		ctx.Services.AddSingleton(_service);
		var cut = ctx.RenderComponent<EmailRepair>();

		cut.Find("#repair-account").Change(Account);
		cut.Find("#repair-password").Change("guess");
		cut.Find("form").Submit();

		cut.WaitForAssertion(() => Assert.Contains("4 attempts left", cut.Markup));
	}

	private sealed class FakeChecker : ISmtpLoginChecker
	{
		public (string Host, int Port, bool UseSsl, string Username)? LastCall { get; set; }

		public Task VerifyAsync(string host, int port, bool useSsl, string username, string password, CancellationToken cancellationToken)
		{
			LastCall = (host, port, useSsl, username);
			return password == RightPassword
				? Task.CompletedTask
				: throw new InvalidOperationException("535: Invalid Username or Password");
		}
	}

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
