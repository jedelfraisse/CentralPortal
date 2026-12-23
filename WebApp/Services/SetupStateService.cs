using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SiteEngine.Data;
using SiteEngine.Enums;
using WebApp.Models;

namespace WebApp.Services;

public class SetupStateService
{
	private readonly IDbContextFactory<AppDbContext> _dbFactory;
	private readonly SetupConnectionStringProvider _connectionProvider;

	// We cache status only for the lifetime of a single request.
	// Refresh() clears it so the next call re-evaluates everything.
	private SetupStatus? _cachedStatus;

	public SetupStateService(IDbContextFactory<AppDbContext> dbFactory, SetupConnectionStringProvider connectionProvider)
	{
		_dbFactory = dbFactory;
		_connectionProvider = connectionProvider;
	}

	public string GetConnectionString()
	{
		return _connectionProvider.Current ?? "";
	}

	public SetupStatus GetStatus()
	{
		// Cached status avoids repeated heavy checks during a single render cycle.
		if (_cachedStatus != null)
			return _cachedStatus;

		var status = new SetupStatus();

		// ============================================================
		// STEP 1 — SQL Connection String
		// ============================================================
		status.HasConnectionString = _connectionProvider.IsConfigured;

		if (status.HasConnectionString)
		{
			var cs = _connectionProvider.Current;

			try
			{
				using var conn = new SqlConnection(cs);
				conn.Open();
				status.CanConnectToDatabase = true;

				var builder = new SqlConnectionStringBuilder(cs);
				status.SqlServer = builder.DataSource;
				status.DatabaseName = builder.InitialCatalog;
				status.SqlUsername = builder.UserID;
			}
			catch
			{
				status.CanConnectToDatabase = false;
			}
		}

		// ============================================================
		// If DB is NOT ready yet, STOP HERE.
		// Steps 2-4 rely on EF and must not run until DB is configured.
		// ============================================================
		if (!status.CanConnectToDatabase)
		{
			status.HasEmailSettings = false;
			status.IsEmailWorking = false;
			status.HasAdminUser = false;

			return _cachedStatus = FinalizeStatus(status);
		}

		using var db = _dbFactory.CreateDbContext();

		// ============================================================
		// STEP 2 — SMTP Settings (the shared mail package's MailSettings;
		// an install from before it still has them on PortalConfig until the
		// next startup moves them: PortalConfigMailImport)
		// ============================================================
		var cfg = db.PortalConfigs.FirstOrDefault(c => c.Id == SeedData.DefaultGlobalConfigId);
		var saved = db.MailSettings
			.Where(s => s.Key == Delfraisse.Mail.MailAccountStore.AccountKey)
			.Select(s => s.Value)
			.FirstOrDefault();
		var account = saved is null ? null : System.Text.Json.JsonSerializer.Deserialize<Delfraisse.Mail.MailAccount>(
			saved, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));
		if (account is null && cfg is not null)
			account = new Delfraisse.Mail.MailAccount
			{
				Host = cfg.SmtpHost, Port = cfg.SmtpPort, UseSsl = cfg.UseSsl,
				Username = cfg.SmtpUsername, FromAddress = cfg.SmtpFromAddress,
			};

		status.SmtpHost = account?.Host ?? "";
		status.SmtpPort = account?.Port ?? 0;
		status.SmtpUsername = account?.Username ?? "";
		status.SmtpFrom = account?.FromAddress ?? "";
		status.SmtpUseSsl = account?.UseSsl ?? false;

		status.HasEmailSettings =
			!string.IsNullOrWhiteSpace(status.SmtpHost) &&
			!string.IsNullOrWhiteSpace(status.SmtpUsername) &&
			!string.IsNullOrWhiteSpace(status.SmtpFrom);

		status.IsEmailWorking = status.HasEmailSettings;

		// ============================================================
		// STEP 3 — Admin User
		// ============================================================
		try
		{
			status.HasAdminUser = db.PlatformRoles
				.Any(r => r.Role == SiteRole.SuperAdmin || r.Role == SiteRole.SiteAdmin);

			if (status.HasAdminUser)
			{
				var adminRole = db.PlatformRoles
					.Include(r => r.Person)
					.Where(r => r.Role == SiteRole.SuperAdmin || r.Role == SiteRole.SiteAdmin)
					.OrderBy(r => r.CreatedAtUtc)
					.FirstOrDefault();

				if (adminRole?.Person != null)
				{
					status.AdminEmail = adminRole.Person.Email;
					status.AdminName = adminRole.Person.DisplayName;
				}
			}
		}
		catch
		{
			status.HasAdminUser = false;
		}

		// ============================================================
		// STEP 4 — Portal Info
		// ============================================================
		try
		{
			if (cfg != null)
			{
				status.PortalName = cfg.PortalName ?? "";
				status.PortalDomain = cfg.PortalDomain ?? "";
				status.HasPortalInfo = !string.IsNullOrWhiteSpace(status.PortalName);
			}
		}
		catch
		{
			status.HasPortalInfo = false;
		}

		return _cachedStatus = FinalizeStatus(status);
	}

	public void Refresh()
	{
		_cachedStatus = null;
	}

	// ============================================================
	// Final step progression logic
	// ============================================================
	private SetupStatus FinalizeStatus(SetupStatus status)
	{
		status.NeedsSql = !(status.HasConnectionString && status.CanConnectToDatabase);
		status.NeedsSmtp = !status.NeedsSql && !status.HasEmailSettings;
		status.NeedsAdmin = !status.NeedsSql && !status.NeedsSmtp && !status.HasAdminUser;
		status.NeedsPortalInfo =
			!status.NeedsSql &&
			!status.NeedsSmtp &&
			!status.NeedsAdmin &&
			!status.HasPortalInfo;

		status.IsFullyConfigured =
			status.HasConnectionString &&
			status.CanConnectToDatabase &&
			status.HasEmailSettings &&
			status.HasAdminUser &&
			status.HasPortalInfo;

		return status;
	}
}
