using Microsoft.EntityFrameworkCore;
using SiteEngine.Data;

namespace SiteEngine.Identity;

// One Person per email (Person.cs). Both helpers add to the context without
// saving, so the caller's change commits with them.
public static class PersonLookup
{
	public static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

	// The Person a group means by an email: the account holder who signs in
	// with it, else the record someone already made for it, else a new record
	// (no account yet) belonging to the group adding them.
	public static async Task<Person> ForEmailAsync(
		AppDbContext db, string email, Guid? addedByOrganizationId, string? displayName = null, CancellationToken ct = default)
	{
		var normalized = NormalizeEmail(email);
		var upper = normalized.ToUpperInvariant();

		var person = await db.People.FirstOrDefaultAsync(p => p.IdentityUser != null && p.IdentityUser.NormalizedEmail == upper, ct)
			?? await db.People.FirstOrDefaultAsync(p => p.IdentityUserId == null && p.Email == normalized, ct);
		if (person is not null)
			return person;

		person = new Person
		{
			Email = normalized,
			DisplayName = string.IsNullOrWhiteSpace(displayName) ? "" : displayName.Trim(),
			AddedByOrganizationId = addedByOrganizationId,
		};
		db.People.Add(person);
		return person;
	}

	// Deletes a record with no account once nothing uses it any more (its last
	// role removed): we keep only what a group needs (md/DataRights.md).
	public static async Task ForgetIfUnusedAsync(AppDbContext db, Guid personId, CancellationToken ct = default)
	{
		var person = await db.People.FirstOrDefaultAsync(p => p.Id == personId && p.IdentityUserId == null, ct);
		if (person is null
			|| await db.OrganizationRoles.AnyAsync(r => r.PersonId == personId, ct)
			|| await db.PlatformRoles.AnyAsync(r => r.PersonId == personId, ct)
			|| await db.BoardPositions.AnyAsync(b => b.PersonId == personId, ct))
			return;
		db.People.Remove(person);
		await db.SaveChangesAsync(ct);
	}

	// A new account's Person: the record a group already made for its email,
	// now connected (and from now on the person's own), else a new one.
	public static async Task<Person> ForNewAccountAsync(AppDbContext db, string identityUserId, string email, CancellationToken ct = default)
	{
		var normalized = NormalizeEmail(email);
		var person = await db.People.FirstOrDefaultAsync(p => p.IdentityUserId == null && p.Email == normalized, ct);
		if (person is null)
		{
			person = new Person { Email = normalized };
			db.People.Add(person);
		}
		person.IdentityUserId = identityUserId;
		person.AddedByOrganizationId = null;
		person.UpdatedAtUtc = DateTimeOffset.UtcNow;
		return person;
	}
}
