using Delfraisse.Mail;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SiteEngine.Data;
using SiteEngine.Identity;
using SiteEngine.Tools;
using WebApp.Authentication;
using WebApp.Components;
using WebApp.Models;
using WebApp.Services;

var builder = WebApplication.CreateBuilder(args);

// ------------------------------------------------------------
// Razor Components hosting model (.NET 8)
// ------------------------------------------------------------
builder.Services.AddRazorComponents()
	.AddInteractiveServerComponents();

// ------------------------------------------------------------
// Tools (md/ToolsArchitecture.md): found from the assemblies this build
// lists with [ToolAssembly]; each registers its own services.
// ------------------------------------------------------------
var toolRegistry = ToolRegistry.FromHostAssembly(typeof(Program).Assembly);
builder.Services.AddSingleton(toolRegistry);
foreach (var tool in toolRegistry.Tools)
	tool.Manifest.RegisterServices(builder.Services);

// ------------------------------------------------------------
// Always-safe services (available in setup + runtime)
// ------------------------------------------------------------
builder.Services.AddHttpContextAccessor();
builder.Services.AddHttpClient();
builder.Services.AddScoped<SetupStateService>();
builder.Services.AddScoped<SetupService>();

// ------------------------------------------------------------
// Single source of truth for "what's the connection string right now".
// Loaded once from appsettings.json at process start; updated in-memory the
// instant the setup wizard proves a new one works (SetupService.RunMigrationsAsync).
// Nothing downstream re-reads IConfiguration or the file to decide this.
// ------------------------------------------------------------
builder.Services.AddSingleton<SetupConnectionStringProvider>();
builder.Services.AddSingleton<IConnectionStringSource>(sp => sp.GetRequiredService<SetupConnectionStringProvider>());

// Process-lifetime diagnostics (last startup validation, last test email) shown
// on the Global Admin > System Settings > Database Connection / Email Server pages.
builder.Services.AddSingleton<SystemDiagnosticsState>();

// ------------------------------------------------------------
// AppDbContext factory — the ONLY place DbContextOptions<AppDbContext> gets
// built. Registered as a plain singleton service (not via AddDbContextFactory,
// which would cache DbContextOptions itself as a singleton and freeze whatever
// connection string existed at first resolution — see LiveConnectionDbContextFactory
// for why that's wrong here). LiveConnectionDbContextFactory builds fresh options
// from SetupConnectionStringProvider on every single CreateDbContext() call.
// ------------------------------------------------------------
builder.Services.AddSingleton<IDbContextFactory<AppDbContext>, LiveConnectionDbContextFactory>();

// ------------------------------------------------------------
// Scoped AppDbContext — exists only because Identity's
// AddEntityFrameworkStores<AppDbContext>() requires TContext to be resolvable
// as a normal DI service. It delegates to the same factory above, so it's never
// out of sync with the live connection string — but it IS still cached for the
// rest of the circuit once first resolved, same as any scoped service. Setup-time
// code must not depend on this; use IDbContextFactory<AppDbContext> directly instead.
// ------------------------------------------------------------
builder.Services.AddScoped<AppDbContext>(sp =>
	sp.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContext());

// ------------------------------------------------------------
// Identity — always registered, but DB may not be available yet
// ------------------------------------------------------------
builder.Services.AddIdentityCore<ApplicationUser>(options =>
{
	options.User.RequireUniqueEmail = true;
	options.SignIn.RequireConfirmedEmail = false;
})
.AddEntityFrameworkStores<AppDbContext>()
.AddSignInManager()
.AddDefaultTokenProviders();

builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme)
	.AddIdentityCookies();

// Propagates HttpContext.User into AuthenticationStateProvider for the Razor
// Components tree. Without this, AuthorizeView / [Inject] AuthenticationStateProvider
// never reflect the Identity auth cookie, no matter how it was set.
builder.Services.AddCascadingAuthenticationState();

builder.Services.AddAuthorization();

// Persist keys to a stable folder under the site root rather than the
// default profile/registry location. Shared/Plesk-style hosting often has
// no loaded user profile and no writable registry for the app pool
// identity, so without this the key ring silently regenerates on every
// process restart — anything encrypted before that (e.g. PortalConfig's
// SmtpPassword) becomes permanently undecryptable. This folder lives
// outside the publish output, so redeploys (dangerous-clean-slate: false)
// never touch it.
var dataProtectionKeysPath = Path.Combine(builder.Environment.ContentRootPath, "DataProtection-Keys");
Directory.CreateDirectory(dataProtectionKeysPath);
builder.Services.AddDataProtection()
	.PersistKeysToFileSystem(new DirectoryInfo(dataProtectionKeysPath))
	.SetApplicationName("VbptaPortal");


builder.Services.AddSingleton<PasswordlessCodeStore>();
builder.Services.AddScoped<IEmailLoginSender, EmailLoginSender>();
builder.Services.AddScoped<ProfileService>();
builder.Services.AddScoped<MembershipLookupService>();
builder.Services.AddScoped<DashboardService>();
builder.Services.AddScoped<SiteAdminService>();
builder.Services.AddScoped<SiteContentService>();
builder.Services.AddScoped<SiteMenuService>();
builder.Services.AddScoped<TypeHomeBoxService>();
builder.Services.AddScoped<TypeWebsiteService>();
builder.Services.AddMemoryCache();
builder.Services.AddScoped<ThemeService>();
builder.Services.AddScoped<WebsiteRightsService>();
builder.Services.AddScoped<ScheduleService>();
builder.Services.AddScoped<CalendarService>();
builder.Services.AddSingleton<SiteAddresses>();
builder.Services.AddScoped<OrganizationService>();
builder.Services.AddScoped<FastInfoService>();
builder.Services.AddScoped<TerminologyService>();
builder.Services.AddScoped<OrganizationImportService>();
builder.Services.AddScoped<FileUploadService>();
builder.Services.AddScoped<PictureService>();
builder.Services.AddScoped<PtaLogoGenerationService>();
builder.Services.AddScoped<LoginTrackingService>();
builder.Services.AddScoped<LoginAnalyticsService>();
builder.Services.AddScoped<UserModerationService>();
builder.Services.AddSingleton<EmailFailureLog>();
builder.Services.AddSingleton<SignInEmailLog>();
// Email: the shared mail package (SharedCode's Delfraisse.Mail). The account,
// its encrypted password, the sending limits, a pause after a hard failure and
// the bounce check's place all live in the MailSettings table; the bounce check
// runs on its own and marks bounced sign-in emails in the sign-in email log.
builder.Services.AddDelfraisseMail<MailSettingsStorage>();
builder.Services.AddScoped<Delfraisse.Mail.IBounceHandler, SignInBounceHandler>();
builder.Services.AddScoped<PasswordlessSignInService>();
builder.Services.AddScoped<SignInHandoffService>();

// ------------------------------------------------------------
// Site context services — always registered
// (They will gracefully degrade if DB is unavailable)
// ------------------------------------------------------------
builder.Services.AddScoped<SiteContextResolver>();
builder.Services.AddScoped<RuntimeSiteContext>();
builder.Services.AddScoped<SetupSiteContext>();
builder.Services.AddScoped<SiteContext>();
builder.Services.AddSingleton<SearchIndexingPolicy>();
builder.Services.AddSingleton<SiteNoticeService>();
builder.Services.AddScoped<SiteRoleResolver>();
builder.Services.AddScoped<IToolAccess, ToolAccess>();
builder.Services.AddScoped<OrganizationToolService>();
builder.Services.AddScoped<ToolListingService>();
builder.Services.AddScoped<OrganizationTypePackageService>();
builder.Services.AddScoped<RoleService>();
builder.Services.AddScoped<CycleService>();

// ------------------------------------------------------------
// Graceful publish: update-warning banner and connected-user count
// (see md/PublishPlan.md)
// ------------------------------------------------------------
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<UpdateNotice>();
builder.Services.AddSingleton<ActiveCircuitTracker>();
builder.Services.AddSingleton<UpdateNoticeGate>();
builder.Services.AddScoped<Microsoft.AspNetCore.Components.Server.Circuits.CircuitHandler, TrackingCircuitHandler>();

// ------------------------------------------------------------
// Build the app
// ------------------------------------------------------------
var app = builder.Build();

// ------------------------------------------------------------
// Startup migration check. Only meaningful once a connection string
// already exists — a fresh, unconfigured install has no DB to check yet,
// and the setup wizard (SetupService.RunMigrationsAsync) applies the
// initial schema itself once the operator submits one. This is what keeps
// an already-running deployment's schema current across later deploys —
// nothing else re-applies migrations after the wizard's one-time run.
//
// Before trusting IsConfigured, we verify the target database actually
// exists and has a schema. SetupConnectionStringProvider only remembers
// whatever appsettings.json said at process start (or whatever the setup
// wizard last proved worked) — it has no way to notice that the database
// was deleted, renamed, or swapped out from under it. If we skipped this
// check, a stale-but-"configured" connection string would make Routes.razor
// treat the app as fully set up and try to build AppDbContext/Identity
// against a target that doesn't exist. Detecting that here and resetting
// the provider is what lets Routes.razor fall back into setup mode instead.
// ------------------------------------------------------------
using (var startupScope = app.Services.CreateScope())
{
	var connectionProvider = startupScope.ServiceProvider.GetRequiredService<SetupConnectionStringProvider>();
	var startupLogger = app.Services.GetRequiredService<ILogger<Program>>();

	var isConfigured = connectionProvider.IsConfigured;
	var databaseExists = false;
	var hasTables = false;
	var hasPendingMigrations = false;

	if (isConfigured)
	{
		var cs = connectionProvider.Current!;

		try
		{
			using var conn = new SqlConnection(cs);
			await conn.OpenAsync();
			databaseExists = true;

			using var tableCountCmd = conn.CreateCommand();
			tableCountCmd.CommandText = "SELECT COUNT(*) FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_TYPE = 'BASE TABLE'";
			var tableCount = Convert.ToInt32(await tableCountCmd.ExecuteScalarAsync());
			hasTables = tableCount > 0;
		}
		catch (SqlException ex)
		{
			// Server unreachable, or reachable but the database itself doesn't exist
			// (e.g. "Cannot open database 'X' requested by the login").
			startupLogger.LogWarning(ex, "Could not open the configured database.");
			databaseExists = false;
		}

		if (!databaseExists || !hasTables)
		{
			startupLogger.LogWarning(
				"Configured connection string does not point to a usable database (exists={DatabaseExists}, hasTables={HasTables}). Falling back to setup mode.",
				databaseExists, hasTables);

			connectionProvider.Reset();
			isConfigured = false;
		}
		else
		{
			try
			{
				var dbFactory = startupScope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>();
				await using var startupDb = await dbFactory.CreateDbContextAsync();

				var pendingMigrations = (await startupDb.Database.GetPendingMigrationsAsync()).ToList();
				hasPendingMigrations = pendingMigrations.Count > 0;

				if (hasPendingMigrations)
				{
					startupLogger.LogWarning(
						"Applying {Count} pending migration(s): {Migrations}",
						pendingMigrations.Count, string.Join(", ", pendingMigrations));

					await startupDb.Database.MigrateAsync();

					startupLogger.LogInformation("Pending migrations applied successfully.");
				}

				// SeedData.EnsureSeedData is fully idempotent (checks existence
				// before adding anything) and runs on every startup, not just
				// through the setup wizard — an already-configured install
				// still needs it, e.g. to add the built-in Community group type
				// or move legacy site links (see SeedData).
				SiteEngine.Data.SeedData.EnsureSeedData(startupDb);

				// The mail account moves from PortalConfig to MailSettings (once).
				await PortalConfigMailImport.RunAsync(startupScope.ServiceProvider, startupLogger);

				// What visitors read about each tool: starting text, once, when empty.
				await startupScope.ServiceProvider.GetRequiredService<ToolListingService>().SeedIfEmptyAsync();

				// Good to Know and Get Involved posts become pages (once).
				await startupScope.ServiceProvider.GetRequiredService<SiteMenuService>().MoveLegacyPostsAsync();

				// Pictures uploaded before the picture library: cleaned and given to
				// the groups whose pages use them (once per file).
				await startupScope.ServiceProvider.GetRequiredService<PictureService>().ClaimEarlierUploadsAsync();

				// Next year's cycles for types whose cycles repeat (md/Roles.md "Cycles").
				await startupScope.ServiceProvider.GetRequiredService<CycleService>().EnsureRepeatingCyclesAsync();

				// Tools with their own tables, each in its own schema. One failing
				// doesn't stop the others or the site.
				foreach (var toolDb in startupScope.ServiceProvider.GetServices<IToolDatabase>())
				{
					try
					{
						await toolDb.MigrateAsync();
					}
					catch (Exception ex)
					{
						startupLogger.LogError(ex, "Updating the {Tool} tool's tables failed.", toolDb.ToolName);
					}
				}
			}
			catch (Exception ex)
			{
				startupLogger.LogError(ex, "Startup migration check failed.");
			}
		}
	}

	startupLogger.LogInformation(
		"Startup DB diagnostics: connectionStringConfigured={IsConfigured}, databaseExists={DatabaseExists}, hasTables={HasTables}, pendingMigrations={HasPendingMigrations}",
		isConfigured, databaseExists, hasTables, hasPendingMigrations);

	// Recorded regardless of outcome — the Database Connection admin page shows
	// this as "Last startup validation" either way; isConfigured/databaseExists
	// above already cover whether it succeeded.
	startupScope.ServiceProvider.GetRequiredService<SystemDiagnosticsState>().RecordStartupValidation();
}

// ------------------------------------------------------------
// Middleware pipeline
// ------------------------------------------------------------
// Keep search engines away from sites that haven't launched (and from test
// copies such as stage): see SearchIndexingPolicy. Runs before static files so
// images and documents on a hidden site are covered too. Never fails a request.
app.Use(async (context, next) =>
{
	if (context.RequestServices.GetRequiredService<SetupConnectionStringProvider>().IsConfigured)
	{
		try
		{
			if (await context.RequestServices.GetRequiredService<SearchIndexingPolicy>().ShouldHideAsync(context.Request.Host.Host))
				context.Response.Headers[SearchIndexingPolicy.HeaderName] = SearchIndexingPolicy.HeaderValue;
		}
		catch (Exception ex)
		{
			context.RequestServices.GetRequiredService<ILogger<SearchIndexingPolicy>>().LogWarning(ex, "Search indexing check failed.");
		}
	}
	await next();
});

app.UseStaticFiles();

// Remember which outside site a visitor arrived from (host only, one day), so
// a later sign-in can record it. See SignInClientInfo.
app.Use(async (context, next) =>
{
	if (HttpMethods.IsGet(context.Request.Method)
		&& !context.Request.Cookies.ContainsKey(SignInClientInfo.ArrivalCookie)
		&& SignInClientInfo.ExternalReferrerHost(context.Request.Headers.Referer.ToString(), context.Request.Host.Host) is { } arrivedFrom)
	{
		context.Response.Cookies.Append(SignInClientInfo.ArrivalCookie, arrivedFrom, new CookieOptions
		{
			HttpOnly = true,
			Secure = context.Request.IsHttps,
			SameSite = SameSiteMode.Lax,
			MaxAge = SignInClientInfo.ArrivalLifetime,
		});
	}
	await next();
});

app.UseRouting();

// ------------------------------------------------------------
// Setup-mode cookie guard: while the DB isn't configured (fresh install,
// or reset back into setup mode above after a DB reset/swap), strip any
// Identity auth cookies before UseAuthentication() runs. Otherwise
// Identity's cookie handler tries to validate them, which resolves
// AppDbContext and throws "Cannot create AppDbContext: no connection
// string has been configured yet." before the setup wizard ever gets a
// chance to run. This also has the effect of logging everyone out
// whenever setup mode is (re-)entered. Once IsConfigured is true again,
// this middleware is a no-op and normal cookie-based login persists.
// ------------------------------------------------------------
app.Use(async (context, next) =>
{
	var connectionProvider = context.RequestServices.GetRequiredService<SetupConnectionStringProvider>();
	if (!connectionProvider.IsConfigured)
	{
		foreach (var cookieName in context.Request.Cookies.Keys.Where(name => name.StartsWith(".AspNetCore.Identity.", StringComparison.Ordinal)).ToList())
		{
			context.Response.Cookies.Delete(cookieName);
		}
	}

	await next();
});

app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

// ------------------------------------------------------------
// Razor Components endpoint
// ------------------------------------------------------------
app.MapRazorComponents<App>()
	.AddInteractiveServerRenderMode()
	.AddAdditionalAssemblies([.. toolRegistry.Assemblies]);


// ------------------------------------------------------------
// Health endpoint for setup restart detection
// ------------------------------------------------------------
app.MapGet("/health", () => Results.Ok("OK"));

// ------------------------------------------------------------
// Public list of tools (Global Admin → Tools, visible ones), read by other
// sites (delfraisse.com) to show summary cards that link back here.
// ------------------------------------------------------------
app.MapGet("/api/tools", async (HttpContext context, ToolListingService listings) =>
{
	var origin = $"{context.Request.Scheme}://{context.Request.Host}";
	context.Response.Headers.CacheControl = "public, max-age=900";
	return Results.Json((await listings.CatalogAsync(includeHidden: false)).Select(t => new
	{
		name = t.Listing.Name,
		summary = t.Listing.Summary,
		status = t.Listing.Status,
		category = t.Listing.Category,
		built = t.IsBuilt,
		url = $"{origin}/tools/{t.Slug}",
		imageUrl = (string?)null,
	}));
}).AllowAnonymous();

// ------------------------------------------------------------
// Every tool's full text, for "Copy from live" on dev and stage
// (md/Tools-HowTo.md). Hidden tools only when the caller sends the shared
// ToolSync:Token (set in appsettings.json on both sites).
// ------------------------------------------------------------
app.MapGet("/api/tools/export", async (HttpContext context, ToolListingService listings, IConfiguration config) =>
{
	context.Response.Headers.CacheControl = "no-store";
	var includeHidden = ToolListingService.TokenMatches(
		config["ToolSync:Token"], context.Request.Headers[ToolListingService.ExportTokenHeader]);
	return Results.Json(await listings.ExportAsync(includeHidden), ToolListingService.Json);
}).AllowAnonymous();

// A theme's files (md/GroupsAndBusinesses.md section 3), from the database:
// its current version. The stylesheet is linked with ?v={version}, so that
// can be cached a long time; fonts and pictures it names, an hour. Nothing
// here is HTML or script (ThemeService.Check), and nosniff keeps it that way.
app.MapGet("/themes/{key}/{**path}", async (string key, string path, HttpContext context, ThemeService themes) =>
{
	var file = await themes.GetFileAsync(key, path, context.RequestAborted);
	if (file is null)
		return Results.NotFound();
	context.Response.Headers.XContentTypeOptions = "nosniff";
	var versioned = context.Request.Query["v"] == file.Value.Version.ToString();
	context.Response.Headers.CacheControl = versioned ? "public, max-age=31536000, immutable" : "public, max-age=3600";
	context.Response.Headers.ETag = $"\"{key}-{file.Value.Version}\"";
	return Results.File(file.Value.Bytes, file.Value.ContentType);
}).AllowAnonymous();

// Themes as packages, for Copy from live. Hidden ones need ToolSync:Token.
app.MapGet("/api/themes/export", async (HttpContext context, ThemeService themes, IConfiguration config) =>
{
	context.Response.Headers.CacheControl = "no-store";
	var includeHidden = ToolListingService.TokenMatches(
		config["ToolSync:Token"], context.Request.Headers[ToolListingService.ExportTokenHeader]);
	return Results.Json(await themes.ExportPackagesAsync(includeHidden), ThemeService.Json);
}).AllowAnonymous();

// Organization Types as packages, for Copy from live on dev and stage
// (md/OrganizationTypes.md). Hidden types need the same ToolSync:Token.
app.MapGet("/api/organization-types/export", async (HttpContext context, OrganizationTypePackageService packages, IConfiguration config) =>
{
	context.Response.Headers.CacheControl = "no-store";
	var includeHidden = ToolListingService.TokenMatches(
		config["ToolSync:Token"], context.Request.Headers[ToolListingService.ExportTokenHeader]);
	return Results.Json(await packages.ExportAsync(includeHidden), OrganizationTypePackageService.Json);
}).AllowAnonymous();

// ------------------------------------------------------------
// Deploy announces an update: show the countdown banner on every open page
// and reply with how many signed-in non-admin users are connected, so the
// deploy only waits out the warning when someone is actually here. The
// caller proves it has FTP access via UpdateNoticeGate; anyone else gets a
// 404. Plain number + CRLF so a shell script can read it.
// ------------------------------------------------------------
app.MapPost("/maintenance/update-notice", async (
	HttpContext context,
	int? seconds,
	UpdateNoticeGate gate,
	UpdateNotice notice,
	ActiveCircuitTracker tracker) =>
{
	if (!gate.TryConsume(context.Request.Headers[UpdateNoticeGate.HeaderName]))
		return Results.NotFound();

	// Anyone with the site open (visitors, members, admins) gets the warning
	// and the deploy waits it out; nobody connected means publish now.
	var connected = tracker.ConnectedCount();
	notice.Announce(UpdateAnnouncement.WarningFor(connected, seconds ?? UpdateAnnouncement.DefaultWarningSeconds));

	context.Response.Headers.CacheControl = "no-store";
	// Line 1: the count. Then each other hosted site's URL: the host may run a
	// subdomain as its own process, which never hears this announcement, so
	// the deploy announces to each of them too (a fresh token each time).
	// CR LF after every line: some shell readers drop a last line without one.
	var otherSites = await UpdateAnnouncement.HostedSiteUrlsAsync(
		context.RequestServices.GetRequiredService<IDbContextFactory<AppDbContext>>(), except: context.Request.Host.Host);
	return Results.Text(string.Concat(
		string.Join("\r\n", otherSites.Prepend(connected.ToString())), "\r\n"), "text/plain");
}).AllowAnonymous().DisableAntiforgery();

// ------------------------------------------------------------
// Passwordless login completion. Login.razor does a full-page
// NavigateTo(forceLoad: true) here instead of an in-app Blazor navigation
// because signing in has to write the Identity auth cookie onto the HTTP
// response, which a Blazor Server circuit (no HttpContext of its own after
// the initial request) can't do directly.
// ------------------------------------------------------------
app.MapGet("/auth/passwordless/complete", async (
	string email,
	string code,
	string? returnUrl,
	HttpContext context,
	SiteContext siteContext,
	PasswordlessSignInService signInService) =>
{
	var ipAddress = context.Connection.RemoteIpAddress?.ToString();
	var userAgent = context.Request.Headers.UserAgent.ToString();
	var arrivedFrom = context.Request.Cookies[SignInClientInfo.ArrivalCookie];
	var result = await signInService.SignInWithCodeAsync(email, code, context.Request.Host.Host, ipAddress, userAgent, arrivedFrom);
	if (result.Succeeded)
		context.Response.Cookies.Delete(SignInClientInfo.ArrivalCookie);

	if (result.Banned)
		return Results.Redirect("/banned");

	if (!result.Succeeded)
	{
		var error = Uri.EscapeDataString("That code is invalid or has expired. Please request a new one.");
		return Results.Redirect($"/login?Error={error}");
	}

	// On the Portal, land on the Dashboard unless a page asked to come back.
	await siteContext.InitializeAsync(context.Request.Host.Host);
	var target = LocalUrlGuard.SignInLanding(returnUrl, onPortal: siteContext.IsAdminContext);

	if (result.RequiresProfileCompletion)
	{
		var encodedReturnUrl = Uri.EscapeDataString(target);
		return Results.Redirect($"/complete-profile?returnUrl={encodedReturnUrl}");
	}

	return Results.Redirect(target);
});

// ------------------------------------------------------------
// Sign-out completion. Logout.razor does a full-page NavigateTo(forceLoad: true)
// here for the same reason as passwordless completion above: clearing the
// Identity auth cookie has to happen on an HTTP response, not inside a
// Blazor Server circuit.
// ------------------------------------------------------------
app.MapGet("/auth/logout", async (PasswordlessSignInService signInService) =>
{
	await signInService.SignOutAsync();
	return Results.Redirect("/");
});


// ------------------------------------------------------------
// Sign in once (SignInHandoffService). Links to a group's website from the
// Dashboard and Global Admin go through /go/{siteId}: someone signed in here
// gets a one-time link that signs them in on arrival; anyone else just goes
// to the site. The site's address is built here from the database, never
// taken from the request, so this can't be used to send people elsewhere.
// ------------------------------------------------------------
app.MapGet("/go/{siteId:guid}", async (
	Guid siteId,
	string? to,
	HttpContext context,
	SignInHandoffService handoffs,
	IDbContextFactory<AppDbContext> dbFactory) =>
{
	await using var db = await dbFactory.CreateDbContextAsync();
	var site = await db.Sites.AsNoTracking().FirstOrDefaultAsync(s => s.Id == siteId);
	var portalDomain = (await db.PortalConfigs.AsNoTracking().FirstOrDefaultAsync())?.PortalDomain;
	var siteUrl = site is null || site.SiteType == SiteEngine.Enums.SiteType.Portal
		? string.Empty
		: SiteUrlHelper.BuildPublicUrl(site, portalDomain);
	if (string.IsNullOrEmpty(siteUrl))
		return Results.Redirect("/dashboard");

	// Optional page on that site to land on, e.g. "/admin". Local paths only.
	var landing = LocalUrlGuard.IsLocalUrl(to) ? to! : "/";

	var userId = context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
	if (string.IsNullOrEmpty(userId))
		return Results.Redirect(siteUrl + landing);

	context.Response.Headers.CacheControl = "no-store";
	var token = await handoffs.CreateAsync(userId, siteId);
	await handoffs.PruneAsync();
	return Results.Redirect($"{siteUrl}/auth/handoff?token={Uri.EscapeDataString(token)}&to={Uri.EscapeDataString(landing)}");
});

app.MapGet("/auth/handoff", async (
	string? token,
	string? to,
	HttpContext context,
	SiteContext siteContext,
	SignInHandoffService handoffs,
	UserManager<ApplicationUser> userManager,
	SignInManager<ApplicationUser> signInManager,
	UserModerationService userModeration,
	LoginTrackingService loginTracking) =>
{
	context.Response.Headers.CacheControl = "no-store";
	await siteContext.InitializeAsync(context.Request.Host.Host);
	var site = siteContext.CurrentSite;

	var userId = site is null ? null : await handoffs.RedeemAsync(token, site.Id);
	var user = userId is null ? null : await userManager.FindByIdAsync(userId);
	if (site is null || user is null)
	{
		var error = Uri.EscapeDataString("That sign-in link has expired. Please log in.");
		return Results.Redirect($"/login?Error={error}");
	}

	if (await userModeration.IsBannedAsync(user.Email ?? string.Empty))
		return Results.Redirect("/banned");

	await signInManager.SignInAsync(user, isPersistent: false);
	await loginTracking.RecordLoginAsync(user.Id, site.Id,
		context.Connection.RemoteIpAddress?.ToString(), context.Request.Headers.UserAgent.ToString(), "Central Portal");
	return Results.Redirect(LocalUrlGuard.IsLocalUrl(to) ? to! : "/");
});

// ------------------------------------------------------------
// Run the app
// ------------------------------------------------------------
app.Run();
