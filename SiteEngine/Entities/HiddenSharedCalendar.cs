namespace SiteEngine.Entities;

// A calendar a parent group shares (SiteCalendar.SharedWithChildren) that
// this site has turned off ("Show on our calendar" unticked). Shared
// calendars show by default, so only the ones turned off are kept.
public class HiddenSharedCalendar
{
	// The site that hides it.
	public Guid SiteId { get; set; }

	// The parent's calendar.
	public Guid CalendarId { get; set; }
}
