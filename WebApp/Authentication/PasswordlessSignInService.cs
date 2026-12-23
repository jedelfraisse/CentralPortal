using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SiteEngine;
using SiteEngine.Data;
using SiteEngine.Entities;
using SiteEngine.Enums;
using SiteEngine.Identity;
using WebApp.Services;

namespace WebApp.Authentication;

public class PasswordlessSignInService(
	UserManager<ApplicationUser> userManager,
	SignInManager<ApplicationUser> signInManager,
	IEmailLoginSender emailLoginSender,
	SiteContext siteContext,
	PasswordlessCodeStore codeStore,
	IDbContextFactory<AppDbContext> dbFactory,
	ProfileService profileService,
	MembershipLookupService membershipLookup,
	LoginTrackingService loginTracking,
	UserModerationService userModeration,
	EmailFailureLog emailFailureLog,
	SignInEmailLog signInEmailLog,
	SignInSendLimiter sendLimiter
)
{
	private readonly UserManager<ApplicationUser> _userManager = userManager;
	private readonly SignInManager<ApplicationUser> _signInManager = signInManager;
	private readonly IEmailLoginSender _emailLoginSender = emailLoginSender;
	private readonly SiteContext _siteContext = siteContext;
	private readonly PasswordlessCodeStore _codeStore = codeStore;
	private readonly IDbContextFactory<AppDbContext> _dbFactory = dbFactory;
	private readonly ProfileService _profileService = profileService;
	private readonly MembershipLookupService _membershipLookup = membershipLookup;
	private readonly LoginTrackingService _loginTracking = loginTracking;
	private readonly UserModerationService _userModeration = userModeration;
	private readonly EmailFailureLog _emailFailureLog = emailFailureLog;
	private readonly SignInEmailLog _signInEmailLog = signInEmailLog;
	private readonly SignInSendLimiter _sendLimiter = sendLimiter;

	// -----------------------------
	// SEND CODE
	// -----------------------------
	// Any email may request a code — existence is decided here, not at
	// verification. An unknown email gets an account right now (no elevated
	// permissions, EmailConfirmed = false) so "does this user exist" always
	// has a single, consistent answer from this point forward. Either way a
	// code is generated and sent, and the caller-facing behavior is identical
	// for new vs. existing emails, so the response never reveals which one it was.
	//
	// Every request, whatever its outcome, is added to the sign-in email log
	// (SignInEmailLog: last 100, never the code).
	public async Task RequestCodeAsync(string email, string? ipAddress = null, string? userAgent = null, string? host = null)
	{
		var started = System.Diagnostics.Stopwatch.GetTimestamp();
		var attempt = new SignInEmailAttempt
		{
			Email = NormalizeEmail(email),
			IpAddress = ipAddress,
			UserAgent = SignInClientInfo.CleanUserAgent(userAgent),
			Host = host,
		};
		var sendTried = false;
		try
		{
			sendTried = await RequestCodeCoreAsync(attempt);
		}
		catch (UserBannedException)
		{
			attempt.Outcome = "Banned";
			throw;
		}
		catch (SignInRateLimitedException)
		{
			attempt.Outcome = "RateLimited";
			throw;
		}
		catch (EmailSendFailedException ex) when (ex.InnerException is DevelopmentEmailSkippedException)
		{
			attempt.Outcome = "DevNotSent";
			throw;
		}
		catch (EmailSendFailedException ex)
		{
			sendTried = true;
			attempt.Outcome = "EmailFailed";
			attempt.Error = SignInEmailLog.Describe(ex.InnerException ?? ex);
			throw;
		}
		catch (Exception ex)
		{
			attempt.Outcome = "Error";
			attempt.Error = SignInEmailLog.Describe(ex);
			throw;
		}
		finally
		{
			attempt.DurationMs = (int)System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds;
			await _signInEmailLog.RecordAsync(attempt, sendTried);
		}
	}

	// True when an email was sent; sets attempt.Outcome for the paths that
	// return instead of throwing.
	private async Task<bool> RequestCodeCoreAsync(SignInEmailAttempt attempt)
	{
		var normalizedEmail = attempt.Email;

		if (await _userModeration.IsBannedAsync(normalizedEmail))
			throw new UserBannedException();

		// Checked before an account or code exists, so a refused request leaves
		// nothing behind. Too soon looks the same as sent: the earlier code is
		// still good.
		switch (_sendLimiter.TryAcquire(normalizedEmail, attempt.IpAddress))
		{
			case SignInSendLimiter.Result.TooSoon:
				attempt.Outcome = "TooSoon";
				return false;
			case SignInSendLimiter.Result.RateLimited:
				throw new SignInRateLimitedException();
		}

		var user = await _userManager.FindByEmailAsync(normalizedEmail);
		var isFirstLogin = user is null || user.IsFirstLogin;

		if (user is null)
		{
			user = new ApplicationUser
			{
				UserName = normalizedEmail,
				Email = normalizedEmail,
				EmailConfirmed = false,
				IsFirstLogin = true
			};

			var createResult = await _userManager.CreateAsync(user);
			if (!createResult.Succeeded)
			{
				attempt.Outcome = "NotCreated";
				attempt.Error = string.Join("; ", createResult.Errors.Select(e => e.Description));
				return false;
			}

			// Separate DbContext instance from the one behind UserManager's
			// store (see SetupService for the same pattern) — set only the FK
			// scalar, never the IdentityUser navigation, or the change tracker
			// will try to re-insert the ApplicationUser row that CreateAsync
			// just committed.
			await using var db = await _dbFactory.CreateDbContextAsync();
			// A group may already have added this email (a role, a membership):
			// connect to that record instead of starting another (PersonLookup).
			await PersonLookup.ForNewAccountAsync(db, user.Id, normalizedEmail);
			await db.SaveChangesAsync();
		}

		var code = _codeStore.GenerateCode(normalizedEmail);
		var template = isFirstLogin ? LoginEmailTemplate.Welcome : LoginEmailTemplate.WelcomeBack;

		try
		{
			await _emailLoginSender.SendLoginCodeAsync(normalizedEmail, code, template);
			attempt.Outcome = "Sent";
			return true;
		}
		catch (Exception ex)
		{
			if (ex is not DevelopmentEmailSkippedException)
				_emailFailureLog.Record("Sign-in code", normalizedEmail, ex);

			// The code above is already generated and stored — a send failure
			// doesn't invalidate it. Wrap it so the code travels with the
			// exception; only a localhost caller (Login.razor) actually reads it.
			throw new EmailSendFailedException(code, ex);
		}
	}

	// -----------------------------
	// VERIFY CODE
	// -----------------------------
	public async Task<PasswordlessSignInResult> SignInWithCodeAsync(string email, string code, string host, string? ipAddress = null,
		string? userAgent = null, string? referrer = null)
	{
		var normalizedEmail = NormalizeEmail(email);
		var normalizedCode = code?.Trim() ?? string.Empty;

		// Backstop for a code that was issued before the ban landed — a
		// still-valid code shouldn't let a since-banned email complete sign-in.
		if (await _userModeration.IsBannedAsync(normalizedEmail))
			return PasswordlessSignInResult.BannedResult;

		if (string.IsNullOrWhiteSpace(normalizedCode))
			return PasswordlessSignInResult.Failed;

		if (!_codeStore.Validate(normalizedEmail, normalizedCode))
			return PasswordlessSignInResult.Failed;

		// Accounts are created in RequestCodeAsync now, so a validated code
		// with no matching user shouldn't happen — treat it as failure rather
		// than creating an account here too.
		var user = await _userManager.FindByEmailAsync(normalizedEmail);
		if (user is null)
			return PasswordlessSignInResult.Failed;

		// Single-use: burn the code only once sign-in is actually going to happen,
		// so a transient failure above still leaves it retryable.
		_codeStore.Consume(normalizedEmail);

		// A first sign-in always shows the profile step, even when a group already
		// entered their name: they confirm it and see the groups that added them.
		var firstSignIn = user.IsFirstLogin;
		user.EmailConfirmed = true;
		user.IsFirstLogin = false;
		await _userManager.UpdateAsync(user);

		await _signInManager.SignInAsync(user, isPersistent: false);

		// This runs from the /auth/passwordless/complete minimal API endpoint,
		// which gets its own DI scope per request — SiteContext here has never
		// had InitializeAsync(host) called against it the way a Blazor circuit
		// does in SiteLayoutSelector/Home.razor, so resolve it now.
		if (_siteContext.CurrentSite is null)
			await _siteContext.InitializeAsync(host);

		await _loginTracking.RecordLoginAsync(user.Id, _siteContext.CurrentSite?.Id, ipAddress, userAgent, referrer);

		var person = await _profileService.GetByIdentityUserIdAsync(user.Id);
		var requiresProfileCompletion = firstSignIn || !ProfileService.IsComplete(person);

		SiteRole? membershipRole = null;
		if (person is not null && _siteContext.CurrentSite is not null && !_siteContext.IsAdminContext)
		{
			var membership = await _membershipLookup.FindCurrentMembershipAsync(
				_siteContext.CurrentSite.Id, person.Id);

			if (membership is not null)
				membershipRole = membership.Role ?? SiteRole.Member;
		}

		return new PasswordlessSignInResult(
			Succeeded: true,
			RequiresProfileCompletion: requiresProfileCompletion,
			MembershipRole: membershipRole);
	}

	public async Task SignOutAsync()
	{
		await _signInManager.SignOutAsync();
	}

	private static string NormalizeEmail(string email)
	{
		var normalized = email?.Trim().ToLowerInvariant() ?? string.Empty;
		if (string.IsNullOrWhiteSpace(normalized))
			throw new InvalidOperationException("Email is required.");

		return normalized;
	}
}
