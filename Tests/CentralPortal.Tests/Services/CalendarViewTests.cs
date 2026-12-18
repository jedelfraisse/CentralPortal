using CentralPortal.Tests.Support;
using SiteEngine.Entities;
using SiteEngine.Enums;
using WebApp.Services;

namespace CentralPortal.Tests.Services;

// The Calendar page's views (List, Week, Month): their ranges, ‹ › steps, labels, and
// which day each dated item lands on.
public class CalendarViewTests
{
	private static readonly DateOnly Wed = new(2026, 12, 16);

	private static SiteContentItem Event(string title, DateOnly start, DateOnly? end = null, TimeOnly? at = null) =>
		new() { Kind = ContentKind.Event, Title = title, StartDate = start, EndDate = end, StartTime = at };

	private static SiteContentItem Due(string title, DateOnly due) =>
		new() { Kind = ContentKind.ActionNeeded, Title = title, EndDate = due };

	[Theory]
	[InlineData("month", CalendarMode.Month)]
	[InlineData("Week", CalendarMode.Week)]
	[InlineData("list", CalendarMode.List)]
	[InlineData(null, CalendarMode.List)]
	[InlineData("year", CalendarMode.List)]
	public void Views_come_from_the_address(string? value, CalendarMode mode) =>
		Assert.Equal(mode, CalendarView.ParseMode(value));

	[Theory]
	[InlineData("2026-12-16", true)]
	[InlineData("0001-01-01", false)]   // ‹ would run off the calendar
	[InlineData("9999-12-31", false)]
	[InlineData("12/16/2026", false)]
	[InlineData(null, false)]
	public void Only_a_sensible_day_in_the_address_is_used(string? value, bool used) =>
		Assert.Equal(used, CalendarView.ParseDate(value) is not null);

	[Fact]
	public void Month_covers_whole_weeks_Sunday_to_Saturday()
	{
		var (from, to) = CalendarView.Range(CalendarMode.Month, Wed);

		Assert.Equal(new DateOnly(2026, 11, 29), from);   // Sunday before Dec 1
		Assert.Equal(new DateOnly(2027, 1, 2), to);       // Saturday after Dec 31
	}

	[Fact]
	public void Week_is_Sunday_to_Saturday_and_list_is_four_weeks_from_the_day()
	{
		Assert.Equal((new DateOnly(2026, 12, 13), new DateOnly(2026, 12, 19)), CalendarView.Range(CalendarMode.Week, Wed));
		Assert.Equal((Wed, Wed.AddDays(27)), CalendarView.Range(CalendarMode.List, Wed));
	}

	[Fact]
	public void Previous_and_next_move_by_the_view()
	{
		Assert.Equal(new DateOnly(2027, 1, 1), CalendarView.Next(CalendarMode.Month, Wed));
		Assert.Equal(new DateOnly(2026, 11, 1), CalendarView.Previous(CalendarMode.Month, Wed));
		Assert.Equal(Wed.AddDays(7), CalendarView.Next(CalendarMode.Week, Wed));
		Assert.Equal(Wed.AddDays(-28), CalendarView.Previous(CalendarMode.List, Wed));
	}

	[Fact]
	public void The_toolbar_names_the_range()
	{
		Assert.Equal("December 2026", CalendarView.Label(CalendarMode.Month, Wed));
		Assert.Equal("Dec 13 – 19, 2026", CalendarView.Label(CalendarMode.Week, Wed));
		Assert.Equal("Dec 16, 2026 – Jan 12, 2027", CalendarView.Label(CalendarMode.List, Wed));
	}

	[Fact]
	public void A_multi_day_event_is_on_each_day_and_a_to_do_on_its_due_date()
	{
		var entries = CalendarView.Place(
			[Event("Art show", Wed, Wed.AddDays(2)), Due("Field trip form", Wed.AddDays(1))],
			Wed, Wed.AddDays(6));

		Assert.Equal(
			[(Wed, "Art show", false), (Wed.AddDays(1), "Field trip form", false), (Wed.AddDays(1), "Art show", true), (Wed.AddDays(2), "Art show", true)],
			entries.Select(e => (e.Day, e.Item.Title, e.Continues)));
		Assert.True(entries[1].IsDue);
	}

	[Fact]
	public void Days_outside_the_range_are_cut_off()
	{
		var entries = CalendarView.Place([Event("Winter concert run", Wed.AddDays(-3), Wed.AddDays(1))], Wed, Wed.AddDays(6));

		Assert.Equal([Wed, Wed.AddDays(1)], entries.Select(e => e.Day));
		Assert.All(entries, e => Assert.True(e.Continues));
	}

	[Fact]
	public void A_day_lists_to_dos_then_all_day_events_then_by_time()
	{
		var entries = CalendarView.Place(
		[
			Event("Concert", Wed, at: new TimeOnly(18, 0)),
			Event("Spirit day", Wed),
			Event("Bake sale", Wed, at: new TimeOnly(8, 0)),
			Due("Picture money", Wed),
		], Wed, Wed);

		Assert.Equal(["Picture money", "Spirit day", "Bake sale", "Concert"], entries.Select(e => e.Item.Title));
	}

	[Fact]
	public void Times_read_like_a_calendar()
	{
		var evening = Event("Concert", Wed, at: new TimeOnly(18, 0));
		evening.EndTime = new TimeOnly(20, 0);

		Assert.Equal("6:00 – 8:00 PM", CalendarView.TimeText(new CalendarEntry(evening, Wed, false, false)));
		Assert.Equal("All day", CalendarView.TimeText(new CalendarEntry(Event("Spirit day", Wed), Wed, false, false)));
		Assert.Equal("Due", CalendarView.TimeText(new CalendarEntry(Due("Form", Wed), Wed, true, false)));
		Assert.Equal("Wednesday, December 16 · 6:00 – 8:00 PM", CalendarView.WhenText(evening));
		Assert.Equal("Due Wednesday, December 16", CalendarView.WhenText(Due("Form", Wed)));
	}

	[Fact]
	public void Days_off_with_the_same_note_join_across_weekends()
	{
		// Winter Break: Mon Dec 21 to Fri Jan 1 (weekends aren't on the schedule).
		var days = Enumerable.Range(0, 12).Select(i => new DateOnly(2026, 12, 21).AddDays(i))
			.Where(d => !CalendarView.IsWeekend(d))
			.Select(d => new ReviewDay(d, null, true, "Winter Break"))
			.Append(new ReviewDay(new DateOnly(2027, 1, 18), null, true, "MLK Day"))
			.Append(new ReviewDay(new DateOnly(2027, 1, 19), null, true, null))
			.ToList();

		var runs = CalendarView.DaysOffRuns(days, Wed, new DateOnly(2027, 1, 31));

		Assert.Equal(
			[(new DateOnly(2026, 12, 21), new DateOnly(2027, 1, 1), "Winter Break"), (new DateOnly(2027, 1, 18), new DateOnly(2027, 1, 18), "MLK Day")],
			runs);
	}
}

// The Calendar's query: dated events and to-dos in a range, past ones included.
public class CalendarItemsTests : IDisposable
{
	private static readonly DateOnly Wed = new(2026, 12, 16);
	private readonly TestDb _db = new();
	private readonly SiteContentService _service;
	private readonly Guid _siteId;

	public CalendarItemsTests()
	{
		_service = new SiteContentService(_db.Factory);
		_siteId = _db.AddSite().Id;
	}

	public void Dispose() => _db.Dispose();

	private async Task Add(SiteContentEdit edit)
	{
		var result = await _service.SaveAsync(_siteId, edit, identityUserId: null);
		Assert.True(result.Success, result.Error);
	}

	[Fact]
	public async Task Only_dated_events_and_to_dos_touching_the_range_and_members_only_for_members()
	{
		await Add(new() { Kind = ContentKind.Event, Title = "Last week", StartDate = Wed.AddDays(-7) });
		await Add(new() { Kind = ContentKind.Event, Title = "Art show", StartDate = Wed.AddDays(-3), EndDate = Wed.AddDays(1) });
		await Add(new() { Kind = ContentKind.Event, Title = "Board meeting", StartDate = Wed, Visibility = ContentVisibility.Members });
		await Add(new() { Kind = ContentKind.ActionNeeded, Title = "Form due", EndDate = Wed.AddDays(2) });
		await Add(new() { Kind = ContentKind.GetInvolved, Title = "Volunteer", StartDate = Wed });
		await Add(new() { Kind = ContentKind.Event, Title = "Next month", StartDate = Wed.AddDays(40) });

		var shown = await new CalendarService(_db.Factory).ShownOnAsync(_siteId);
		var visitors = await _service.ListDatedAsync(_siteId, shown, includeMembersOnly: false, Wed.AddDays(-1), Wed.AddDays(6));
		var members = await _service.ListDatedAsync(_siteId, shown, includeMembersOnly: true, Wed.AddDays(-1), Wed.AddDays(6));

		Assert.Equal(["Art show", "Form due"], visitors.Select(x => x.Title).Order());
		Assert.Equal(["Art show", "Board meeting", "Form due"], members.Select(x => x.Title).Order());
	}
}
