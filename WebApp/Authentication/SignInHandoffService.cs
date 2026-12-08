using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SiteEngine.Data;
using SiteEngine.Entities;

namespace WebApp.Authentication;

// Sign in once: someone signed in to Central Portal follows a link to one of
// their groups' websites and arrives already signed in there (see
// SignInHandoff for why the cookie itself can't make the trip).
//
//   /go/{siteId}         (any site, signed in)  CreateAsync, then redirect to
//   /auth/handoff?token  (the group's site)      RedeemAsync, sign in, go home
//
// The link only proves who you are; what you can do on the site is still
// decided there by your roles (SiteRoleResolver). A token is random, stored
// only as a hash, good for one site, once, for Lifetime.
public class SignInHandoffService(IDbContextFactory<AppDbContext> dbFactory, TimeProvider? clock = null)
{
	public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(2);

	private readonly IDbContextFactory<AppDbContext> _dbFactory = dbFactory;
	private readonly TimeProvider _clock = clock ?? TimeProvider.System;

	public async Task<string> CreateAsync(string identityUserId, Guid siteId, CancellationToken cancellationToken = default)
	{
		var token = Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
		var now = _clock.GetUtcNow();

		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
		db.SignInHandoffs.Add(new SignInHandoff
		{
			TokenHash = Hash(token),
			IdentityUserId = identityUserId,
			SiteId = siteId,
			CreatedAtUtc = now,
			ExpiresAtUtc = now + Lifetime,
		});
		await db.SaveChangesAsync(cancellationToken);
		return token;
	}

	// The user the token signs in, or null if it's unknown, for another site,
	// expired, or already used. Marking it used is a single conditional
	// update, so two requests racing with the same token can't both win.
	public async Task<string?> RedeemAsync(string? token, Guid siteId, CancellationToken cancellationToken = default)
	{
		if (string.IsNullOrWhiteSpace(token) || token.Length > 100)
			return null;

		var hash = Hash(token.Trim());
		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

		var row = await db.SignInHandoffs.AsNoTracking()
			.FirstOrDefaultAsync(h => h.TokenHash == hash, cancellationToken);

		var now = _clock.GetUtcNow();
		if (row is null || row.SiteId != siteId || row.UsedAtUtc is not null || row.ExpiresAtUtc <= now)
			return null;

		var claimed = await db.SignInHandoffs
			.Where(h => h.Id == row.Id && h.UsedAtUtc == null)
			.ExecuteUpdateAsync(s => s.SetProperty(h => h.UsedAtUtc, now), cancellationToken);

		return claimed == 1 ? row.IdentityUserId : null;
	}

	// Unused links are gone a day after they expire; used ones are kept a
	// year as a record of who arrived this way, like sign-in history
	// (md/DataRights.md). Cheap; called each time a link is made.
	public async Task PruneAsync(CancellationToken cancellationToken = default)
	{
		var now = _clock.GetUtcNow();
		var unusedCutoff = now.AddDays(-1);
		var usedCutoff = now.AddYears(-1);

		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
		await db.SignInHandoffs
			.Where(h => (h.UsedAtUtc == null && h.ExpiresAtUtc < unusedCutoff) || h.CreatedAtUtc < usedCutoff)
			.ExecuteDeleteAsync(cancellationToken);
	}

	private static string Hash(string token) =>
		Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

	private static string Base64UrlEncode(byte[] bytes) =>
		Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
