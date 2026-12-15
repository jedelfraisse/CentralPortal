using Bunit;
using CentralPortal.Tests.Support;
using SiteEngine.Entities;
using WebApp.Components.Shared;
using WebApp.Services;

namespace CentralPortal.Tests.Services;

// The User Directory and Banned Emails are separate pages, each paged and
// searchable, so a long list stays usable.
public class UserPagingTests : Bunit.TestContext, IDisposable
{
	private readonly TestDb _db = new();

	void IDisposable.Dispose()
	{
		Dispose();
		_db.Dispose();
	}

	[Fact]
	public async Task Users_come_a_page_at_a_time_and_can_be_searched()
	{
		for (var i = 1; i <= 30; i++)
			_db.AddUser($"user{i:00}@example.com", i == 7 ? "Jordan Rivera" : $"User {i}");
		var dashboard = new DashboardService(_db.Factory);

		var (first, total) = await dashboard.GetUsersPageAsync(null, 1, 25);
		Assert.Equal(30, total);
		Assert.Equal(25, first.Count);
		Assert.Equal("user01@example.com", first[0].Email);

		var (second, _) = await dashboard.GetUsersPageAsync(null, 2, 25);
		Assert.Equal(["user26@example.com", "user27@example.com", "user28@example.com", "user29@example.com", "user30@example.com"], second.Select(u => u.Email));

		var (byName, found) = await dashboard.GetUsersPageAsync("Jordan", 1, 25);
		Assert.Equal(1, found);
		Assert.Equal("user07@example.com", byName.Single().Email);
		Assert.Equal(10, (await dashboard.GetUsersPageAsync("user1", 1, 25)).Total); // user10 to user19
	}

	[Fact]
	public async Task Banned_emails_are_paged_newest_first_and_marked_on_users()
	{
		await using (var db = _db.CreateContext())
		{
			for (var i = 1; i <= 27; i++)
				db.BannedEmails.Add(new BannedEmail { Email = $"spam{i:00}@example.net", BannedAtUtc = DateTimeOffset.UtcNow.AddMinutes(i) });
			await db.SaveChangesAsync();
		}
		var moderation = new UserModerationService(_db.Factory, null!);

		var (first, total) = await moderation.GetBannedEmailsPageAsync(null, 1, 25);
		Assert.Equal(27, total);
		Assert.Equal("spam27@example.net", first[0].Email);
		Assert.Equal(2, (await moderation.GetBannedEmailsPageAsync(null, 2, 25)).Bans.Count);
		Assert.Equal(1, (await moderation.GetBannedEmailsPageAsync("SPAM05", 1, 25)).Total);

		var banned = await moderation.GetBannedAmongAsync(["Spam03@Example.net ", "friend@example.com"]);
		Assert.Equal(["spam03@example.net"], banned);
	}

	[Fact]
	public void Pager_shows_where_you_are_and_hides_when_one_page_is_enough()
	{
		var none = RenderComponent<Pager>(p => p.Add(x => x.TotalCount, 20).Add(x => x.Page, 1));
		Assert.Empty(none.Markup.Trim());

		var clicked = 0;
		var cut = RenderComponent<Pager>(p => p
			.Add(x => x.TotalCount, 230).Add(x => x.Page, 5).Add(x => x.PageSize, 25)
			.Add(x => x.PageChanged, (int n) => clicked = n));

		Assert.Contains("Showing 101–125 of 230", cut.Markup);
		var labels = cut.FindAll(".page-link").Select(b => b.TextContent.Trim()).ToList();
		Assert.Equal(["Previous", "1", "…", "3", "4", "5", "6", "7", "…", "10", "Next"], labels);

		cut.FindAll("button.page-link").Single(b => b.TextContent.Trim() == "Next").Click();
		Assert.Equal(6, clicked);
	}
}
