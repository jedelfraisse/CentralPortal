namespace EventHub.Models;

// One event of an Organization: a meetup, a movie night, a bingo night, a
// one-day conference. The event is the hub; tools are added to it
// (EventTool). Schedule, talks, speakers and sponsors come in later from
// MainPortal (README.md, "Order of work").
public class Event
{
	public Guid Id { get; set; } = Guid.NewGuid();

	// The Organization it belongs to. A plain id: Organizations live in
	// AppDbContext, a different context (SiteEngine/Tools/ToolDatabase.cs).
	public Guid OrganizationId { get; set; }

	public string Title { get; set; } = string.Empty;

	// The address: /events/{Slug} on the group's site. Unique per Organization.
	public string Slug { get; set; } = string.Empty;

	public string? Summary { get; set; }
	public string? Description { get; set; }
	public string? Location { get; set; }

	// The group's own local time, as it would print on a flyer.
	public DateTime StartsAt { get; set; }
	public DateTime? EndsAt { get; set; }

	public EventStatus Status { get; set; } = EventStatus.Draft;

	// Where the event came from when it wasn't made here (CLAUDE.md §0a):
	// e.g. "Eventbrite", its id there, and a link back. Null when made here.
	public string? SourceSystem { get; set; }
	public string? SourceId { get; set; }
	public string? SourceUrl { get; set; }

	public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
	public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;

	public List<EventTool> Tools { get; set; } = [];
}

public enum EventStatus
{
	// Only the group's admins see it.
	Draft = 0,

	// On the group's site for everyone.
	Published = 1,

	// Still shown, marked cancelled, so people who saw it know.
	Cancelled = 2,
}

// A tool added to one event, e.g. Bingo on "Bingo Night, Jan 20".
public class EventTool
{
	public Guid EventId { get; set; }
	public Event Event { get; set; } = null!;

	public string ToolName { get; set; } = string.Empty;

	public DateTimeOffset AddedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}
