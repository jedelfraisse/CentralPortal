using Delfraisse.Mail;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SiteEngine.Data;
using SiteEngine.Entities;
using SiteEngine.Enums;
using SiteEngine.Identity;
using System.Text.Json;
using System.Text.Json.Nodes;
using WebApp.Models;

namespace WebApp.Services;

public class SetupService
{
	private readonly IWebHostEnvironment _env;
	private readonly IHostApplicationLifetime _lifetime;
	private readonly IServiceScopeFactory _scopeFactory;
	private readonly IDbContextFactory<AppDbContext> _dbFactory;
	private readonly SetupConnectionStringProvider _connectionProvider;
	private readonly ILogger<SetupService> _logger;
	private readonly SetupStateService _setupState;
	private readonly MailAccountStore _mailStore;
	private readonly MailService _mail;


	private static readonly Dictionary<string, string> _adminCodes = new();

	public SetupService(
		IWebHostEnvironment env,
		IHostApplicationLifetime lifetime,
		IServiceScopeFactory scopeFactory,
		IDbContextFactory<AppDbContext> dbFactory,
		SetupConnectionStringProvider connectionProvider,
		ILogger<SetupService> logger,
		SetupStateService setupState,
		MailAccountStore mailStore,
		MailService mail)
	{
		_env = env;
		_lifetime = lifetime;
		_scopeFactory = scopeFactory;
		_dbFactory = dbFactory;
		_connectionProvider = connectionProvider;
		_logger = logger;
		_setupState = setupState;
		_mailStore = mailStore;
		_mail = mail;
	}


	// ------------------------------------------------------------
	// 1. SQL CONNECTION TEST
	// ------------------------------------------------------------
	public async Task TestSqlConnectionAsync(SetupSetupModel model)
	{
		var cs = BuildConnectionString(model);

		using var conn = new SqlConnection(cs);
		await conn.OpenAsync();
	}

	// ------------------------------------------------------------
	// 1b. RUN MIGRATIONS + SEED, then publish the connection string
	// ------------------------------------------------------------
	public async Task RunMigrationsAsync(SetupSetupModel model)
	{
		var cs = BuildConnectionString(model);

		var options = new DbContextOptionsBuilder<AppDbContext>()
			.UseSqlServer(cs)
			.Options;

		await using var migrationDb = new AppDbContext(options);

		await migrationDb.Database.MigrateAsync();

		SeedData.EnsureSeedData(migrationDb);

		// Only becomes "current" once migration has proven it's valid. Every
		// AppDbContext created after this line (factory or DI-scoped) sees it
		// immediately — no file re-read, no IConfiguration reload to wait on.
		_connectionProvider.Set(cs);

		// Tools with their own tables (SiteEngine/Tools/ToolDatabase.cs) read the
		// connection string just published, so they go after it.
		using var toolScope = _scopeFactory.CreateScope();
		foreach (var toolDb in toolScope.ServiceProvider.GetServices<SiteEngine.Tools.IToolDatabase>())
			await toolDb.MigrateAsync();
		await toolScope.ServiceProvider.GetRequiredService<ToolListingService>().SeedIfEmptyAsync();
	}

	// ------------------------------------------------------------
	// 2. SMTP TEST
	// ------------------------------------------------------------
	// Logs in to the mail server with the settings typed in, without sending
	// anything (the shared mail package never sends from Development, and a
	// login is what has to work).
	public async Task TestSmtpAsync(SetupSetupModel model)
	{
		await MailSender.VerifyLoginAsync(new MailServer(
			model.SmtpHost, model.SmtpPort, model.SmtpUseSsl, model.SmtpUsername, model.SmtpPassword));
	}

	// ------------------------------------------------------------
	// 3. SEND ADMIN VERIFICATION CODE
	// ------------------------------------------------------------
	// Returns the code only in Development, where no email is sent, so the
	// wizard can show it; otherwise null once it's sent. Throws when it isn't.
	public async Task<string?> SendAdminVerificationCodeAsync(string adminEmail)
	{
		var code = new Random().Next(100000, 999999).ToString();
		_adminCodes[adminEmail] = code;

		var result = await _mail.SendAsync(new MailRequest(adminEmail,
			"Central Portal setup: admin verification code", $"Your verification code is: {code}")
		{
			Purpose = MailPurpose.Notice,
		});

		return result.Outcome switch
		{
			MailSendOutcome.Sent => null,
			MailSendOutcome.NotSentInDevelopment => code,
			MailSendOutcome.InvalidAddress => throw new InvalidOperationException("That email address can't receive mail."),
			MailSendOutcome.Paused => throw new InvalidOperationException($"Sending is paused until {result.Pause?.Until.ToLocalTime():t}: {result.Pause?.Reason}"),
			_ => throw new InvalidOperationException(result.Error ?? $"The email wasn't sent ({result.Outcome})."),
		};
	}


	// ------------------------------------------------------------
	// 4. VALIDATE ADMIN CODE
	// ------------------------------------------------------------
	public bool ValidateAdminCode(string adminEmail, string code)
	{
		if (_adminCodes.TryGetValue(adminEmail, out var stored))
			return stored == code;

		return false;
	}

	// Retires a pending code — used when the admin resends to a corrected
	// email address, so a stale code left behind for a mistyped address
	// can't still be redeemed.
	public void InvalidateAdminCode(string adminEmail)
	{
		_adminCodes.Remove(adminEmail);
	}

	// ------------------------------------------------------------
	// 5. CREATE ADMIN USER (EF SAFE)
	// ------------------------------------------------------------
	public async Task CreateAdminUserAsync(string email, string displayName)
	{
		_logger.LogInformation("Creating admin user: {Email}", email);

		var identityUser = new ApplicationUser
		{
			UserName = email,
			Email = email,
			EmailConfirmed = true
		};

		// Resolve UserManager from a brand-new DI scope instead of constructor
		// injection. Constructor injection would force Identity's UserStore (and
		// its ambient scoped AppDbContext) to resolve as soon as SetupService
		// itself is constructed — at Step 1's page load, before a connection
		// string exists — pinning that circuit's scoped AppDbContext as
		// unconfigured for good. A fresh scope here always resolves a fresh,
		// correctly-configured AppDbContext at the moment it's actually needed
		// (Step 3, after the connection string is already known-good).
		using var identityScope = _scopeFactory.CreateScope();
		var userManager = identityScope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

		var identityResult = await userManager.CreateAsync(identityUser);
		if (!identityResult.Succeeded)
		{
			var errors = string.Join(", ", identityResult.Errors.Select(e => e.Description));
			throw new Exception($"Failed to create IdentityUser: {errors}");
		}

		await using var db = await _dbFactory.CreateDbContextAsync();

		// identityUser was created and saved through a *different* AppDbContext
		// instance (the fresh identityScope above). Only set the FK scalar here —
		// setting the IdentityUser navigation would make db's change tracker treat
		// it as a new, untracked entity and try to INSERT it again on SaveChanges,
		// colliding with the row Identity already wrote (duplicate primary key).
		var person = await PersonLookup.ForNewAccountAsync(db, identityUser.Id, email);
		person.DisplayName = displayName;
		person.FirstName = displayName;
		person.LastName = "";

		try
		{
			await db.SaveChangesAsync();
		}
		catch (DbUpdateException ex)
		{
			_logger.LogError(ex, "Failed to save Person for {Email}: {InnerMessage}",
				email, ex.InnerException?.Message ?? ex.Message);
			throw;
		}

		// Global Admin and Portal admin: platform roles, not roles in any Organization.
		db.PlatformRoles.Add(new PlatformRole { PersonId = person.Id, Role = SiteRole.SuperAdmin });
		db.PlatformRoles.Add(new PlatformRole { PersonId = person.Id, Role = SiteRole.SiteAdmin });

		await db.SaveChangesAsync();

		_logger.LogInformation("Admin user created successfully: {Email}", email);
	}

	// ------------------------------------------------------------
	// 6. SAVE STEP (SQL, SMTP, PORTAL INFO)
	// ------------------------------------------------------------
	public async Task SaveStepAsync(SetupSetupModel model)
	{
		var settingsPath = Path.Combine(_env.ContentRootPath, "appsettings.json");
		var root = LoadOrCreateAppSettings(settingsPath);

		if (!root.ContainsKey("ConnectionStrings"))
			root["ConnectionStrings"] = new JsonObject();

		var csSection = root["ConnectionStrings"]!.AsObject();

		// Save SQL
		if (!string.IsNullOrWhiteSpace(model.SqlServer))
			csSection["DefaultConnection"] = BuildConnectionString(model);

		// Save JSON file (durable copy — survives the process restart at the end of setup)
		File.WriteAllText(settingsPath, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));

		// In-memory correctness for *this* running process comes from the connection
		// string provider, which RunMigrationsAsync already published. No re-read of
		// the file or IConfiguration here — nothing to race against.
		if (_connectionProvider.IsConfigured)
		{
			await using var db = await _dbFactory.CreateDbContextAsync();

			var cfg = await db.PortalConfigs
				.FirstOrDefaultAsync(c => c.Id == SeedData.DefaultGlobalConfigId);

			if (cfg != null)
			{
				// SaveStepAsync runs after every wizard step against one shared
				// model — but a page reload or dropped circuit between steps
				// starts a *fresh* SetupSetupModel with these fields back at
				// their defaults. Without these guards, e.g. Step 1's SQL save
				// (before SMTP is even filled in) or a fresh Step 3/4 model
				// would silently blank out SMTP settings a prior step already
				// saved — which is exactly how "Port" ends up showing 0.
				if (!string.IsNullOrWhiteSpace(model.PortalName))
					cfg.PortalName = model.PortalName;
				if (!string.IsNullOrWhiteSpace(model.PortalDomain))
					cfg.PortalDomain = model.PortalDomain;

				await db.SaveChangesAsync();
			}
		}

		// The mail account goes to the shared mail package's MailSettings.
		// The wizard has just logged in with it (TestSmtpAsync). An empty
		// password means "not part of this step's model", not "clear it".
		if (_connectionProvider.IsConfigured && !string.IsNullOrWhiteSpace(model.SmtpHost))
		{
			await _mailStore.ImportAsync(new MailAccount
			{
				Host = model.SmtpHost,
				Port = PortalConfigMailImport.PortOrDefault(model.SmtpPort),
				UseSsl = model.SmtpUseSsl,
				Username = model.SmtpUsername,
				FromAddress = string.IsNullOrWhiteSpace(model.SmtpFrom) ? model.SmtpUsername : model.SmtpFrom,
				FromName = PortalConfigMailImport.FromName,
				ReplyTo = string.IsNullOrWhiteSpace(model.SmtpReplyTo) ? null : model.SmtpReplyTo,
			}, string.IsNullOrEmpty(model.SmtpPassword) ? null : model.SmtpPassword);
		}

		// Refresh SetupStateService so SetupSetup.razor sees updated values
		_setupState.Refresh();
	}

	// ------------------------------------------------------------
	// 7. GLOBAL ADMIN — SYSTEM SETTINGS (Database Connection)
	// (The Email Server page uses the shared mail package's MailAccountEditor.)
	// ------------------------------------------------------------
	// Back the SuperAdmin-only pages under /globaladmin/system/database and
	// /globaladmin/system/email. Deliberately NOT built on top of SaveStepAsync:
	// that method writes the SQL connection string and every SMTP/portal field
	// together, unconditionally for SMTP. That's correct for the one-time setup
	// wizard (one form, one submit) but wrong here, where the two pages save
	// independently — reusing it would blank out SMTP fields when only the SQL
	// connection is being edited, and vice versa.

	// Dry-run a raw, already-assembled connection string (used by the "Validate"
	// button before saving). Never touches SetupConnectionStringProvider.
	public async Task TestRawSqlConnectionAsync(string connectionString)
	{
		using var conn = new SqlConnection(connectionString);
		await conn.OpenAsync();
	}

	public async Task<(bool Success, string? Error)> ValidateDatabaseConnectionAsync(SetupSetupModel model)
	{
		try
		{
			await TestRawSqlConnectionAsync(BuildConnectionString(model));
			return (true, null);
		}
		catch (Exception ex)
		{
			return (false, ex.Message);
		}
	}

	// Persists the new connection string to appsettings.json only — it does NOT
	// call _connectionProvider.Set(...). Unlike the setup wizard (which only
	// publishes a connection string in-memory once RunMigrationsAsync has proven
	// it against a real, migrated schema), a connection string edited here later
	// might point at a database with a different schema entirely. Taking effect
	// only after a restart is exactly what the "Restart Required" banner communicates.
	public void SaveDatabaseConnection(SetupSetupModel model)
	{
		var cs = BuildConnectionString(model);

		var settingsPath = Path.Combine(_env.ContentRootPath, "appsettings.json");
		var root = LoadOrCreateAppSettings(settingsPath);

		if (!root.ContainsKey("ConnectionStrings"))
			root["ConnectionStrings"] = new JsonObject();

		root["ConnectionStrings"]!.AsObject()["DefaultConnection"] = cs;

		File.WriteAllText(settingsPath, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
	}

	// Backs the Global Settings page's own edit form — independent of
	// SaveStepAsync (the one-time wizard) and of the SQL/SMTP pages above, so
	// fixing a mistyped Portal Name/Domain doesn't touch either of those.
	// Unlike the connection string and SMTP settings, RuntimeSiteContext
	// re-reads PortalConfig fresh from the database on every request — no
	// restart needed for a change here to take effect.
	public async Task SavePortalInfoAsync(string portalName, string portalDomain)
	{
		await using var db = await _dbFactory.CreateDbContextAsync();

		var cfg = await db.PortalConfigs.FirstOrDefaultAsync(c => c.Id == SeedData.DefaultGlobalConfigId)
			?? throw new InvalidOperationException("PortalConfig not found.");

		cfg.PortalName = portalName;
		cfg.PortalDomain = portalDomain;

		await db.SaveChangesAsync();
	}

	// Backs the Global Settings "Logo Template" panel. Box coordinates are
	// percentages (0-100) of the template image's own width/height — see
	// PortalConfig.LogoTemplateUrl. Setting a new templateUrl (or clearing it
	// with null) doesn't touch any site's already-generated LogoUrl; admins
	// re-run "Generate PTA Logo" per site (or it lazily regenerates) to pick
	// up a changed template.
	public async Task SaveLogoTemplateAsync(
		string? templateUrl, double boxXPct, double boxYPct, double boxWidthPct, double boxHeightPct,
		string fontFamily, string fontColor, string textAlign)
	{
		await using var db = await _dbFactory.CreateDbContextAsync();

		var cfg = await db.PortalConfigs.FirstOrDefaultAsync(c => c.Id == SeedData.DefaultGlobalConfigId)
			?? throw new InvalidOperationException("PortalConfig not found.");

		cfg.LogoTemplateUrl = templateUrl;
		cfg.LogoTemplateBoxXPct = boxXPct;
		cfg.LogoTemplateBoxYPct = boxYPct;
		cfg.LogoTemplateBoxWidthPct = boxWidthPct;
		cfg.LogoTemplateBoxHeightPct = boxHeightPct;
		cfg.LogoTemplateFontFamily = string.IsNullOrWhiteSpace(fontFamily) ? "Arial Black" : fontFamily.Trim();
		cfg.LogoTemplateFontColor = string.IsNullOrWhiteSpace(fontColor) ? "#000000" : fontColor.Trim();
		cfg.LogoTemplateTextAlign = string.IsNullOrWhiteSpace(textAlign) ? "Center" : textAlign.Trim();

		await db.SaveChangesAsync();
	}

	// ------------------------------------------------------------
	// 8. TRIGGER RESTART
	// ------------------------------------------------------------
	public void TriggerRestart()
	{
		var webConfigPath = Path.Combine(_env.ContentRootPath, "web.config");
		if (File.Exists(webConfigPath))
		{
			File.SetLastWriteTimeUtc(webConfigPath, DateTime.UtcNow);
			return;
		}

		_lifetime.StopApplication();
	}

	// ------------------------------------------------------------
	// Helpers
	// ------------------------------------------------------------

	// Reads appsettings.json into a mutable JsonObject, or starts a fresh empty
	// one if the file doesn't exist yet on disk — e.g. a brand-new deployment
	// whose CI pipeline deliberately excludes appsettings.json from the FTP
	// upload (so redeploys don't clobber a live-configured connection string)
	// and this is the very first time anything has written it on this server.
	private static JsonObject LoadOrCreateAppSettings(string settingsPath)
	{
		if (!File.Exists(settingsPath))
			return new JsonObject();

		var json = File.ReadAllText(settingsPath);
		return JsonNode.Parse(json)!.AsObject();
	}

	private string BuildConnectionString(SetupSetupModel model)
	{
		var builder = new SqlConnectionStringBuilder
		{
			DataSource = model.SqlServer,
			InitialCatalog = model.DatabaseName,
			UserID = model.SqlUsername,
			Password = model.SqlPassword,
			TrustServerCertificate = true,
			MultipleActiveResultSets = true
		};

		return builder.ConnectionString;
	}
}
