using CentralPortal.Tests.Support;
using WebApp.Services;
using static WebApp.Services.DayCalendarPdf;

namespace CentralPortal.Tests.Services;

// Reading a school's A/B calendar and the district's calendar, checking one
// against the other, and moving the letters along after a snow day.
public class ScheduleTests : IDisposable
{
	private readonly TestDb _db = new();
	private readonly ScheduleService _days;
	private readonly Guid _siteId;
	private readonly Guid _calendarId;

	public ScheduleTests()
	{
		_days = new ScheduleService(_db.Factory);
		_siteId = _db.AddSite().Id;
		_calendarId = new CalendarService(_db.Factory).ListOwnAsync(_siteId).GetAwaiter().GetResult()[0].Id;
	}

	public void Dispose() => _db.Dispose();

	private static DateOnly D(int month, int day, int year = 2026) => new(year, month, day);

	// A month page laid out as the school's file is: the title, the day
	// names, then each week's numbers on one line with each day's labels and
	// bold letter below its number. Columns are 78 points apart from x 129.
	private static List<PdfWord> MonthPage(int year, int month, Dictionary<int, (string? Label, string? Note)> days)
	{
		var words = new List<PdfWord>
		{
			new(new DateTime(year, month, 1).ToString("MMMM"), 200, 545, 29, false),
			new(year.ToString(), 320, 545, 29, false),
		};
		string[] names = ["Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat"];
		for (var c = 0; c < 7; c++)
			words.Add(new(names[c], 150 + 78 * c, 493, 12, true));

		var row = 0;
		for (var day = 1; day <= DateTime.DaysInMonth(year, month); day++)
		{
			var date = new DateTime(year, month, day);
			if (day > 1 && date.DayOfWeek == DayOfWeek.Sunday)
				row++;
			var x = 129 + 78 * (int)date.DayOfWeek;
			var y = 460 - 70 * row;
			words.Add(new(day.ToString(), x, y, 12, false));
			if (days.TryGetValue(day, out var info))
			{
				if (info.Note is { } note)
					foreach (var (word, i) in note.Split(' ').Select((w, i) => (w, i)))
						words.Add(new(word, x + 5 + 25 * i, y - 28, 12, false));
				if (info.Label is { } letter)
					words.Add(new(letter, x + 30, y - 50, 12, true));
			}
		}
		return words;
	}

	[Fact]
	public void A_month_page_gives_each_weekday_its_letter_and_note()
	{
		// September 2026: Labor Day Friday the 4th and Monday the 7th.
		var page = MonthPage(2026, 9, new()
		{
			[1] = ("A", null), [2] = ("B", null), [3] = ("A", null), [4] = (null, "Labor Day"),
			[7] = (null, "Labor Day"), [8] = ("B", null), [9] = ("A", "Progress Report (D24)"),
		});

		var read = ReadLetterPages([page]);

		Assert.Empty(read.Problems);
		Assert.Equal(22, read.Days.Count); // the weekdays only
		Assert.Equal(new ImportedDay(D(9, 1), "A", false, null), read.Days[0]);
		Assert.Equal(new ImportedDay(D(9, 4), null, true, "Labor Day"), read.Days.Single(d => d.Date == D(9, 4)));
		Assert.Equal(new ImportedDay(D(9, 9), "A", false, "Progress Report (D24)"), read.Days.Single(d => d.Date == D(9, 9)));
	}

	[Fact]
	public void A_page_with_no_month_is_skipped_and_said_so()
	{
		var read = ReadLetterPages([[new PdfWord("Notes", 100, 500, 12, false)]]);

		Assert.Empty(read.Days);
		Assert.Contains("Page 1", read.Problems.Single());
	}

	private static readonly string[] Legend =
	[
		"2026–2027 School Calendar",
		"5", "12", "19",
		"Holidays (school closed)",
		"Labor Day: Sept. 4 and 7",
		"Thanksgiving: Nov. 25–27",
		"Winter Break: Dec. 21–31; Jan. 1",
		"Spring Break: March 29–April 2",
		"Juneteenth: June 18 (observed)",
		"Adjusted Dismissal Days",
		"All: June 11",
		"Flex Staff Days (school closed for students)",
		"Aug. 14; Nov. 3; June 14",
		"Quarters",
		"Q1: Aug. 24–Oct. 30",
		"First day of school (students): Aug. 24, 2026",
		"Last day of school (students): June 11, 2027",
		"In cases of school closings due to inclement",
		"may include available staff days or holidays.",
	];

	[Fact]
	public void The_district_legend_gives_the_days_off_on_weekdays_with_their_reasons()
	{
		var read = ReadDistrictLegend(Legend);

		Assert.Empty(read.Problems);
		Assert.Equal(D(8, 24), read.FirstDay);
		Assert.Equal(D(6, 11, 2027), read.LastDay);
		var off = read.Days.ToDictionary(d => d.Date, d => d.Note);
		Assert.Equal("Labor Day", off[D(9, 4)]);
		Assert.Equal("Labor Day", off[D(9, 7)]);
		Assert.Equal("Winter Break", off[D(1, 1, 2027)]);
		Assert.Equal("Spring Break", off[D(4, 2, 2027)]);
		Assert.Equal("Flex Staff Day", off[D(11, 3)]);
		Assert.Equal("Juneteenth", off[D(6, 18, 2027)]);
		Assert.False(off.ContainsKey(D(12, 26))); // a Saturday in the break
		Assert.False(off.ContainsKey(D(6, 11, 2027))); // an early dismissal, not a day off
		Assert.False(off.ContainsKey(D(10, 30))); // the end of a quarter
		Assert.Equal(2 + 3 + 9 + 1 + 5 + 1 + 3, read.Days.Count);
	}

	[Theory]
	[InlineData("Sept.", 9)]
	[InlineData("AUGUST", 8)]
	[InlineData("March", 3)]
	[InlineData("Mayor", null)]
	[InlineData("Sun", null)]
	public void Month_names_are_read_in_their_usual_forms(string word, int? month) =>
		Assert.Equal(month, MonthNumber(word));

	private static DayCalendarRead Letters(params ImportedDay[] days) => new(days, []);

	[Fact]
	public void Combining_fills_in_reasons_and_flags_what_disagrees()
	{
		var letters = Letters(
			new(D(8, 21), null, true, null), // summer: dropped
			new(D(8, 24), "A", false, "First Day of School"),
			new(D(8, 25), "B", false, null),
			new(D(8, 26), null, true, null), // the district says nothing about it
			new(D(8, 27), "A", false, null),
			new(D(8, 28), "A", false, null), // two A's in a row
			new(D(8, 31), "B", false, null), // the district has it off
			new(D(9, 1), "A", false, null));
		var district = new DayCalendarRead(
			[new(D(8, 31), null, true, "Staff Day"), new(D(9, 2), null, true, "Storm day")], [], D(8, 24), D(9, 1));

		var days = ScheduleService.Combine(letters, district).ToDictionary(d => d.Date);

		Assert.False(days.ContainsKey(D(8, 21)));
		Assert.Null(days[D(8, 24)].Flag);
		Assert.Contains("district calendar has school", days[D(8, 26)].Flag);
		Assert.Contains("After A comes B", days[D(8, 28)].Flag);
		Assert.Contains("says no school (Staff Day)", days[D(8, 31)].Flag);
		Assert.Equal(new ReviewDay(D(9, 2), null, true, "Storm day", "Only on the district calendar."), days[D(9, 2)]);
	}

	[Fact]
	public void A_calendar_that_takes_turns_and_matches_the_district_has_no_flags()
	{
		var letters = Letters(
			new(D(9, 3), "A", false, null), new(D(9, 4), null, true, "Labor Day"),
			new(D(9, 7), null, true, "Labor Day"), new(D(9, 8), "B", false, null));
		var district = ReadDistrictLegend(["2026–2027", "Holidays (school closed)", "Labor Day: Sept. 4 and 7"]);

		Assert.All(ScheduleService.Combine(letters, district), d => Assert.Null(d.Flag));
	}

	[Fact]
	public void The_district_calendar_alone_gives_just_the_days_off()
	{
		var days = ScheduleService.Combine(null, ReadDistrictLegend(Legend));

		Assert.All(days, d => Assert.True(d.Closed));
		Assert.All(days, d => Assert.Null(d.Flag));
	}

	[Fact]
	public async Task A_snow_day_moves_the_letters_after_it_along()
	{
		await _days.ReplaceAsync(_siteId, _calendarId,
		[
			new(D(12, 3), "A", false, null), new(D(12, 4), "B", false, null),
			new(D(12, 7), "A", false, null), new(D(12, 8), "B", false, null), new(D(12, 9), "A", false, null),
		]);

		await _days.SaveDayAsync(_siteId, _calendarId, D(12, 7), null, closed: true, "Snow day", recount: true);

		var saved = (await _days.ListAsync(_calendarId)).ToDictionary(d => d.Date);
		Assert.Equal("B", saved[D(12, 4)].Label);
		Assert.True(saved[D(12, 7)].Closed);
		Assert.Equal("Snow day", saved[D(12, 7)].Note);
		Assert.Equal("A", saved[D(12, 8)].Label);
		Assert.Equal("B", saved[D(12, 9)].Label);
	}

	[Fact]
	public async Task Changing_a_day_without_moving_along_leaves_the_rest()
	{
		await _days.ReplaceAsync(_siteId, _calendarId, [new(D(12, 3), "A", false, null), new(D(12, 4), "B", false, null)]);

		await _days.SaveDayAsync(_siteId, _calendarId, D(12, 3), "b", closed: false, " Spirit day ", recount: false);

		var saved = await _days.ListAsync(_calendarId);
		Assert.Equal(("B", "Spirit day"), (saved[0].Label, saved[0].Note));
		Assert.Equal("B", saved[1].Label);
	}

	[Fact]
	public async Task Saving_a_calendar_replaces_only_its_own_dates_and_skips_weekends()
	{
		await _days.ReplaceAsync(_siteId, _calendarId, [new(D(6, 1, 2026), "A", false, null), new(D(9, 1), "A", false, null)]);

		await _days.ReplaceAsync(_siteId, _calendarId, [new(D(8, 31), "B", false, null), new(D(9, 5), "A", false, null), new(D(9, 2), "A", false, null)]);

		var saved = await _days.ListAsync(_calendarId);
		Assert.Equal([D(6, 1), D(8, 31), D(9, 2)], saved.Select(d => d.Date));
	}

	[Fact]
	public async Task A_league_schedule_keeps_its_game_labels_and_never_moves_them_along()
	{
		await _days.ReplaceAsync(_siteId, _calendarId, [new(D(12, 16), "Game 1", false, null), new(D(12, 17), "game 2", false, null)]);

		await _days.SaveDayAsync(_siteId, _calendarId, D(12, 16), "Game 1", closed: true, "Rained out", recount: true);

		var saved = await _days.ListAsync(_calendarId);
		Assert.Null(saved[0].Label);
		Assert.Equal("game 2", saved[1].Label);
		Assert.False(ScheduleService.IsRotation(saved.Select(d => d.Label)));
	}

	[Theory]
	[InlineData("A", false, null, true, "A day")]
	[InlineData("Game 2", false, null, false, "Game 2")]
	[InlineData(null, true, "Winter Break", true, "No school today: Winter Break")]
	[InlineData(null, true, null, false, "Day off")]
	public void Today_reads_as_the_schedule_says(string? label, bool closed, string? note, bool rotation, string text) =>
		Assert.Equal(text, new TodayOnSchedule(D(12, 16), label, closed, note, rotation).Text);
}
