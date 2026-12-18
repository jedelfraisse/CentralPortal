namespace SiteEngine.Entities;

// One of a group's calendars (md/LaunchFocus.md, "The Calendar"). A site's
// Calendar page shows all of its own calendars plus those its parent groups
// share. Each calendar holds two kinds of dates:
//   - posted dates (SiteContentItem: events and to-dos, CalendarId), and
//   - days read in from a PDF or kept by hand (ScheduleDay: an A/B letter,
//     a game day or a day off), drawn as a mark on the day.
// Every site has at least one (its own, made with it: CalendarService);
// a group adds more, e.g. a council's "School Calendar" from the district's
// PDF, or a school's "A/B Calendar".
//
// A calendar doesn't belong to an Operational Cycle: it runs year after year,
// so sharing and visitors' choices carry over, and each date already says
// which cycle it falls in.
public class SiteCalendar
{
	public Guid Id { get; set; } = Guid.NewGuid();

	public Guid SiteId { get; set; }

	// "PTA Calendar", "School Calendar", "A/B Calendar".
	public string Name { get; set; } = string.Empty;

	public int SortOrder { get; set; }

	// Show only each date's title on its day: no time, no pop-up, no link
	// (the A/B letters, "Winter Break").
	public bool TitlesOnly { get; set; }

	// Shown on the Calendar pages of the groups under this one (any depth),
	// each of which can turn it off (HiddenSharedCalendar).
	public bool SharedWithChildren { get; set; }

	public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}
