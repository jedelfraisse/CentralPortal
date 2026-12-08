namespace SiteEngine.Entities;

// One-time sign-in link from Central Portal to one group's website, so
// someone signed in to the portal isn't asked to sign in again on each site.
// The sign-in cookie can't cross sites itself: each site has its own address
// (often its own domain), and the host may run a site as its own process with
// its own keys. Every site shares this database, so a row here can carry the
// sign-in across instead.
//
// Only a hash of the token is stored; the token itself exists only in the
// link. A row is good once, for one site, for a couple of minutes
// (SignInHandoffService). Used rows are kept as a record of who arrived this
// way and deleted after a year, like sign-in history (md/DataRights.md).
public class SignInHandoff
{
	public Guid Id { get; set; } = Guid.NewGuid();

	// SHA-256 of the token, hex.
	public string TokenHash { get; set; } = string.Empty;

	public string IdentityUserId { get; set; } = string.Empty;

	// The only site this link signs in to.
	public Guid SiteId { get; set; }

	public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
	public DateTimeOffset ExpiresAtUtc { get; set; }
	public DateTimeOffset? UsedAtUtc { get; set; }
}
