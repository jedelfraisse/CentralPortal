using Microsoft.EntityFrameworkCore;
using SiteEngine.Data;
using SiteEngine.Identity;

namespace WebApp.Services;

public class ProfileService(IDbContextFactory<AppDbContext> dbFactory)
{
	private readonly IDbContextFactory<AppDbContext> _dbFactory = dbFactory;

	public async Task<Person?> GetByIdentityUserIdAsync(string identityUserId, CancellationToken cancellationToken = default)
	{
		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
		return await db.People.FirstOrDefaultAsync(u => u.IdentityUserId == identityUserId, cancellationToken);
	}

	// Required field today: DisplayName. FirstName/LastName remain on Person
	// (SetupService still sets FirstName for the wizard-created admin) but the
	// self-service profile UI no longer collects them separately.
	public static bool IsComplete(Person? person) =>
		person is not null && !string.IsNullOrWhiteSpace(person.DisplayName);

	public async Task UpdateAsync(
		string identityUserId,
		string displayName,
		CancellationToken cancellationToken = default)
	{
		await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

		var person = await db.People.FirstOrDefaultAsync(u => u.IdentityUserId == identityUserId, cancellationToken)
			?? throw new InvalidOperationException($"No Person found for identity user '{identityUserId}'.");

		person.DisplayName = displayName.Trim();
		person.UpdatedAtUtc = DateTimeOffset.UtcNow;

		await db.SaveChangesAsync(cancellationToken);
	}
}
