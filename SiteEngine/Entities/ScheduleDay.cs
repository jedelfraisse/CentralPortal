namespace SiteEngine.Entities;

// One weekday on a group's schedule (Site admin → Menu & pages → Calendar's
// Schedule): what kind of day it is, as a label, or a day off, plus a short
// note. A school's labels are its rotation ("A", "B", or "1" to "6"); a
// league's could be "Game 1", "Game 2". Weekends aren't kept; a weekday the
// schedule doesn't cover (summer) has no row. A school reads its days in
// from its A/B calendar PDF and the district's calendar (DayCalendarPdf),
// reviewed, then saved; any day can be changed after that (a snow day closes
// a day and the labels after it move up one).
//
// It belongs to one of the website's calendars (CalendarId; SiteId is that
// calendar's site): a school's A/B Calendar, a council's School Calendar of
// days off. A school's PTA site shows all school information, so both the
// PTA and the school office keep it, through the Website's EditSchedule
// action. The home page, the Calendar page and later SignalHub's lobby
// board read "today" from it.
public class ScheduleDay
{
	public Guid Id { get; set; } = Guid.NewGuid();

	public Guid SiteId { get; set; }

	public Guid CalendarId { get; set; }

	public DateOnly Date { get; set; }

	// "A", "B", "Game 1". Null on a day off.
	public string? Label { get; set; }

	// A day off: a holiday, a break, a staff or flex day, a snow day.
	public bool Closed { get; set; }

	// What the calendar says about the day: "Labor Day", "Staff Day",
	// "End Q1", "Snow day". Optional.
	public string? Note { get; set; }
}
