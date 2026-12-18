using CentralPortal.Tests.Support;
using SiteEngine.Entities;
using SiteEngine.Enums;
using WebApp.Services;

namespace CentralPortal.Tests.Services;

// A group's calendars (md/LaunchFocus.md, "The Calendar"): its own, and the
// ones its parent groups share, whole, which it can turn off.
public class CalendarServiceTests : IDisposable
{
	private static readonly DateOnly Wed = new(2026, 12, 16);
	private readonly TestDb _db = new();
	private readonly CalendarService _calendars;
	private readonly SiteContentService _content;
	private readonly ScheduleService _days;

	// A council (with a website) over a school (with a website), and a school elsewhere.
	private readonly Guid _council, _school, _otherSchool;

	public CalendarServiceTests()
	{
		_calendars = new CalendarService(_db.Factory);
		_content = new SiteContentService(_db.Factory);
		_days = new ScheduleService(_db.Factory);

		var type = _db.AddOrganizationType("PTA", "Unit");
		_council = _db.AddSite("City Council of PTAs").Id;
		_school = _db.AddSite("Bayside Middle PTA").Id;
		_otherSchool = _db.AddSite("Other PTA").Id;
		var councilOrg = _db.AddOrganization("City Council of PTAs", type);
		var schoolOrg = _db.AddOrganization("Bayside Middle PTA", type);
		var otherOrg = _db.AddOrganization("Other PTA", type);
		using var db = _db.CreateContext();
		db.Organizations.Find(councilOrg.Id)!.SiteId = _council;
		var school = db.Organizations.Find(schoolOrg.Id)!;
		school.SiteId = _school;
		school.ParentOrganizationId = councilOrg.Id;
		db.Organizations.Find(otherOrg.Id)!.SiteId = _otherSchool;
		db.SaveChanges();
	}

	public void Dispose() => _db.Dispose();

	private async Task<SiteCalendar> Add(Guid siteId, string name, bool shared = false, bool titlesOnly = false)
	{
		var result = await _calendars.SaveAsync(siteId, new CalendarEdit(null, name, titlesOnly, shared));
		Assert.True(result.Success, result.Error);
		return result.Calendar!;
	}

	private async Task Post(Guid siteId, string title, Guid? calendarId, ContentVisibility visibility = ContentVisibility.Public)
	{
		var result = await _content.SaveAsync(siteId, new SiteContentEdit
		{
			Kind = ContentKind.Event, Title = title, StartDate = Wed, CalendarId = calendarId, Visibility = visibility,
		}, identityUserId: null);
		Assert.True(result.Success, result.Error);
	}

	[Fact]
	public async Task A_site_starts_with_one_calendar_named_for_its_type()
	{
		var first = await _calendars.ListOwnAsync(_school);
		var again = await _calendars.ListOwnAsync(_school);

		Assert.Equal("PTA Calendar", Assert.Single(first).Name);
		Assert.Equal(first[0].Id, Assert.Single(again).Id);
		Assert.Equal("Our calendar", CalendarService.FirstName(null));
	}

	[Fact]
	public async Task Names_are_needed_and_kept_apart()
	{
		await Add(_school, "A/B Calendar");

		Assert.False((await _calendars.SaveAsync(_school, new CalendarEdit(null, " ", false, false))).Success);
		Assert.Contains("already", (await _calendars.SaveAsync(_school, new CalendarEdit(null, "a/b calendar", false, false))).Error);
		Assert.True((await _calendars.SaveAsync(_council, new CalendarEdit(null, "A/B Calendar", false, false))).Success);
	}

	[Fact]
	public async Task A_shared_calendar_shows_on_the_groups_under_it_until_one_turns_it_off()
	{
		var schoolCalendar = await Add(_council, "School Calendar", shared: true);
		await Add(_council, "Council meetings");

		var shared = Assert.Single(await _calendars.SharedWithAsync(_school));
		Assert.Equal(("School Calendar", "City Council of PTAs", true), (shared.Calendar.Name, shared.From, shared.Shown));
		Assert.Equal(["PTA Calendar", "School Calendar"], (await _calendars.ShownOnAsync(_school)).Select(c => c.Calendar.Name));
		Assert.Empty(await _calendars.SharedWithAsync(_otherSchool));

		Assert.True(await _calendars.SetShownAsync(_school, schoolCalendar.Id, shown: false));
		Assert.Equal(["PTA Calendar"], (await _calendars.ShownOnAsync(_school)).Select(c => c.Calendar.Name));
		Assert.False(Assert.Single(await _calendars.SharedWithAsync(_school)).Shown);

		Assert.True(await _calendars.SetShownAsync(_school, schoolCalendar.Id, shown: true));
		Assert.Equal(2, (await _calendars.ShownOnAsync(_school)).Count);

		// Only a calendar shared with the site can be turned on or off there.
		Assert.False(await _calendars.SetShownAsync(_otherSchool, schoolCalendar.Id, shown: false));
	}

	[Fact]
	public async Task A_school_sees_its_own_dates_and_the_public_ones_on_a_shared_calendar()
	{
		var schoolCalendar = await Add(_council, "School Calendar", shared: true);
		var meetings = await Add(_council, "Council meetings");
		await Post(_council, "Winter concert", schoolCalendar.Id);
		await Post(_council, "Officers only", schoolCalendar.Id, ContentVisibility.Members);
		await Post(_council, "Council meeting", meetings.Id);
		await Post(_school, "Paint Night", null);

		var shown = await _calendars.ShownOnAsync(_school);
		var members = await _content.ListDatedAsync(_school, shown, includeMembersOnly: true, Wed, Wed);

		Assert.Equal(["Paint Night", "Winter concert"], members.Select(i => i.Title).Order());
		Assert.Equal(shown[0].Id, members.Single(i => i.Title == "Paint Night").CalendarId);

		var home = await _content.GetCurrentAsync(_school, includeMembersOnly: true, Wed, shown.Where(c => !c.IsOwn).Select(c => c.Id).ToList());
		Assert.Equal(["Paint Night", "Winter concert"], home.ComingUp.Select(i => i.Title).Order());
	}

	[Fact]
	public async Task A_post_can_only_go_on_the_sites_own_calendars()
	{
		var theirs = await Add(_council, "School Calendar", shared: true);
		await Post(_school, "Paint Night", theirs.Id);

		using var db = _db.CreateContext();
		var own = (await _calendars.ListOwnAsync(_school))[0];
		Assert.Equal(own.Id, db.SiteContentItems.Single(i => i.Title == "Paint Night").CalendarId);
	}

	[Fact]
	public async Task Each_calendar_keeps_its_own_days()
	{
		var ab = await Add(_school, "A/B Calendar", titlesOnly: true);
		var district = await Add(_school, "District days off");
		await _days.ReplaceAsync(_school, ab.Id, [new(Wed, "A", false, null), new(Wed.AddDays(1), "B", false, null)]);
		await _days.ReplaceAsync(_school, district.Id, [new(Wed, null, true, "Snow day")]);

		Assert.Equal(["A", "B"], (await _days.ListAsync(ab.Id)).Select(d => d.Label));
		Assert.True(Assert.Single(await _days.ListAsync(district.Id)).Closed);

		// Another site can't write to them.
		await _days.ReplaceAsync(_council, ab.Id, [new(Wed, "B", false, null)]);
		Assert.Equal("A", (await _days.ListAsync(ab.Id))[0].Label);
	}

	[Fact]
	public async Task Today_comes_from_the_sites_own_calendar_before_a_shared_one()
	{
		var today = SchoolClock.Today();
		var schoolCalendar = await Add(_council, "School Calendar", shared: true);
		var ab = await Add(_school, "A/B Calendar", titlesOnly: true);
		using (var db = _db.CreateContext())
		{
			db.ScheduleDays.Add(new ScheduleDay { SiteId = _council, CalendarId = schoolCalendar.Id, Date = today, Closed = true, Note = "Snow day" });
			db.SaveChanges();
		}
		var ids = (await _calendars.ShownOnAsync(_school)).Select(c => c.Id).ToList();

		Assert.Equal("Snow day", (await _days.TodayAsync(ids))?.Note);

		using (var db = _db.CreateContext())
		{
			db.ScheduleDays.Add(new ScheduleDay { SiteId = _school, CalendarId = ab.Id, Date = today, Label = "A" });
			db.SaveChanges();
		}
		Assert.Equal("A", (await _days.TodayAsync(ids))?.Label);
	}

	[Fact]
	public async Task Deleting_a_calendar_takes_its_dates_but_a_site_keeps_one()
	{
		var first = (await _calendars.ListOwnAsync(_school))[0];
		var ab = await Add(_school, "A/B Calendar");
		await Post(_school, "On the A/B calendar", ab.Id);
		await Post(_school, "On the first", first.Id);
		await _days.ReplaceAsync(_school, ab.Id, [new(Wed, "A", false, null)]);

		Assert.True((await _calendars.DeleteAsync(_school, ab.Id)).Success);
		Assert.False((await _calendars.DeleteAsync(_school, first.Id)).Success);

		using var db = _db.CreateContext();
		Assert.Equal(["On the first"], db.SiteContentItems.Select(i => i.Title));
		Assert.Empty(db.ScheduleDays);
		Assert.Equal(1, (await _calendars.CountsAsync(_school))[first.Id]);
	}

	[Fact]
	public async Task Deleting_a_shared_calendar_clears_the_schools_that_turned_it_off()
	{
		await _calendars.ListOwnAsync(_council);
		var schoolCalendar = await Add(_council, "School Calendar", shared: true);
		await _calendars.SetShownAsync(_school, schoolCalendar.Id, shown: false);

		Assert.True((await _calendars.DeleteAsync(_council, schoolCalendar.Id)).Success);
		using var db = _db.CreateContext();
		Assert.Empty(db.HiddenSharedCalendars);
	}
}
