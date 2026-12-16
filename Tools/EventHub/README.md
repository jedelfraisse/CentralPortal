# EventHub (tool)

**Status: started (2026-12-14).** The project exists: events per Organization (draft / published / cancelled), admin pages at `/events/manage`, the public page `/events/{slug}`, and tools added per event. Its own tables are in the `eventhub` schema. Public page and group help: Global Admin → Tools on live ([Tools-HowTo](../../md/Tools-HowTo.md)). The rest of the working code is in the delfraisseapp repo (MainPortal) and is being copied in piece by piece, reworked for Central Portal's Organizations and permissions. Working notes and history: [md/SignalHub/](../../md/SignalHub/README.md).

## What it is
An Organization's **events**: what happens when, where and with whom. One record shape fits a one-screen meetup, a one-day conference like DevFest, and later a meeting with an agenda or a bingo night.

- **Owns:** events, sessions (schedule), speakers, sponsors and sponsor tiers, rooms, the **run sheet** (planned vs actual times: Start now, Talk finished, ±5 min, catch-up), and "what's on now / next" from the clock.
- **Doesn't own:** screens. Showing an event on a TV is [SignalHub](../SignalHub/README.md)'s job. EventHub works without SignalHub (an event on the group's Calendar page needs no screen).

## The event is the hub; tools are added to it (decided, Jonathan 2026-12-13)
An organizer **creates an event**, then **adds the tools it needs**. Every tool is optional:

- **Bingo night:** an event, plus the Bingo tool, plus sign-ups. Add SignalHub only if called numbers should show on a TV.
- **Talent show:** an event, plus a Talent Show tool that helps run it (acts, order, judges). It can use screens, or not.
- **DevFest:** an event, plus its schedule, speakers and sponsors, plus SignalHub for the screens.

So a tool such as Bingo **can** share with screens but never **needs** them. If SignalHub isn't on, nothing is sent and Bingo still works.

**How that's built:** the "share with screens" connection is a small, fixed connection point in SiteEngine. Bingo plugs into it, and SignalHub listens to it. Bingo doesn't need SignalHub installed or turned on, and SignalHub doesn't need to know about Bingo ahead of time. EventHub's own screen content (Up next, schedule, lunch countdown, speaker timer, and screens updating when the run sheet changes) goes through the same connection.

- Event pages list the tools added to that event, and show **Screens / Controller** only when SignalHub is one of them.
- *Open:* do the schedule, speakers and sponsors stay in EventHub, or become an "Agenda / program" tool added to talk-style events? A bingo night needs none of them. Keep them in EventHub for the first move, and split them later if it helps.

## Talks, separate from the schedule (decided, Jonathan 2026-12-13)
Today a talk only exists as a schedule slot: `EventSession` holds the title, description and speakers along with the time. In Central Portal they split:

- **Talks** gets its own section (next to Speakers): title, description, its speaker(s), and later level, tags and a feedback link. A talk can exist before it has a time, which is how a call for papers or "announced, time TBA" works.
- **Schedule slots** get a time and room, and either **a talk** or no talk (a break, lunch, registration, welcome). Moving a talk to another slot keeps its details. The run sheet (planned vs actual times) stays on the slot.
- **Importing talks:** a **CSV import** of talks and speakers comes first, since most call-for-papers services can export one. Sessionize's API (see the working notes) can come later, as one more source. Imported rows keep their source and id (§0a), so a second import updates instead of duplicating.
- **Speakers edit their own talks.** A speaker with an email who signs in to Central Portal can edit **their own** speaker profile and **their own talks' display details**: title, description, bio, photo and links. They can't change times, rooms, type or sponsor. Organizers choose per event whether those edits need approval first or go live at once. Editing locks a few days before the event.
  - Permission key: `EventHub.SpeakerEdit`. It's granted by the speaker's email on a speaker record, and covers only that record and its talks, never the Organization. The grant ends when the speaker is removed or the event is over.
  - This replaces plan B (in-app speaker self-service) from the working notes. Central Portal's sign-in removes the email-delivery blocker that tabled it.
  - Speaker pages must work at iPhone size, because speakers will mostly use phones.

## Fitting into Central Portal
- **Only Organizations whose website we host can use it, for now** (Jonathan, 2026-12-13; the same rule applies to most tools). Opening it to groups we only list may come later.
- **Every event belongs to an Organization** (`OrganizationId`), and the tool is turned on per Organization (`OrganizationTools`). MainPortal events have no owner, so this is new.
- **Permissions instead of MainPortal's roles.** MainPortal has `Admin` and `EventOrganizer`, plus a per-event organizer list (`EventOrganizerAssignment`). Proposed keys:
  - `EventHub.View`: see events that aren't public yet.
  - `EventHub.Edit`: content (details, talks, schedule, speakers, sponsors, rooms).
  - `EventHub.SpeakerEdit`: a speaker's own profile and talks only (see Talks above).
  - `EventHub.Run`: the run sheet on the day.
  - `EventHub.Manage`: create, delete, copy and export events; pick who runs each event.

  Until the permission layer exists (md/ToolsArchitecture.md §6), the fallback is the Organization's `SiteAdmin`. Per-event organizers stay a concept: "may run *this* event" is narrower than the Organization.
- **Calendar page.** `OrganizationPages/Calendar.razor` (`/calendar`, `/events`) is a placeholder today. Public events can feed "Coming up".
- **Source of record (CLAUDE.md §0a):** events and sessions carry where they came from (Central Portal, Sessionize, …), their id there and a link back. This is planned for the Sessionize import anyway (`ExternalId`).
- **Personal data (§0d):** speakers have names, photos, bios and an organizer-only email. Add them to md/DataRights.md's "What we hold" table, export and delete.
- **Young members (§0c):** a speaker or participant could be a student. Never show a young member's name or photo publicly without the guardian rules.
- **Sign-in:** use Central Portal's. MainPortal's email-code sign-in isn't ported.

## Coming from MainPortal (delfraisseapp)
| MainPortal | Goes into EventHub as | Notes |
|---|---|---|
| `Events/EventModels.cs`: `Event`, `EventSession`, `SessionType`, `EventSpeaker`, `SpeakerLink`, `EventSessionSpeaker`, `EventSponsor`, `EventSponsorTier`, `LogoSize`, `EventRooms` | Models | Add `OrganizationId` and source fields. Split `EventSession` into a talk plus a schedule slot (see Talks). `PlannedScreen` and `EventSlide` go to SignalHub. |
| `EventModels.cs`: `EventOrganizerAssignment` | Replaced | Per-event permission grant (see above). |
| `Events/EventService.cs` | Services | Without the TV address parts (to SignalHub). |
| `Events/RunSheetService.cs` | Services | Unchanged in behavior. |
| `Events/EventClock.cs`: `ScheduleNow` | Services | Slide picking and the timer (`SlideItem`, `AutoPick`, `TimerNow`) go to SignalHub. |
| `Events/SampleEventFactory.cs` | Services | The demo and test day. |
| `Events/GravatarService.cs`, `ImageUploadService.cs`, `MarkdownText.cs` | Services, or shared | Check SiteEngine's `FileUploadService` before copying the upload service. |
| `Components/Events/Admin/EventList.razor`, `EventEdit.razor` (Content) | Pages | The Slides and Screen theme tabs move to SignalHub. Must work at iPhone size (390×844). |
| `Data/Migrations` (`events` schema) | New migrations | Data moves with event export/import (planned), not by copying the database. |

## Planned features that belong here
- **Not here: Tickets & check-in** is its own tool, added to any event (a calendar date or an EventHub event): RSVP or assigned seats, free or paid, QR check-in ([#3](https://github.com/jedelfraisse/CentralPortal/issues/3)).
- **From the LuxfordPTA app** (see [md/SignalHub/FromLuxfordPTA.md](../../md/SignalHub/FromLuxfordPTA.md)): the "tools added to an event" table with one primary tool, event status with approval, templates and copies, one address per recurring event, multi-day events, categories with rules.
From md/SignalHub/DevFestPresentation.md:
- **Event phases:** Setup, Doors open, Live, Wrap-up, Over. EventHub works out the phase, and SignalHub decides what each screen shows in it.
- Multiple days, event export/import, and the Sponsor presentation session type. (The talks CSV import and speakers editing their own talks are above, under Talks.)
- **Event kinds beyond talks:** a meeting with an agenda, bingo, trivia (Central Portal README, "Event Controllers").
- Survey counts and the "Who's hiring" board, if they stay event data (SignalHub shows them as blocks).

## Order of work (first pass)
1. The tool framework exists (ToolsArchitecture Phase 1), with tools added per event: **done 2026-12-14**. The "share with screens" connection point in SiteEngine: **still to do**.
2. Models plus migrations with `OrganizationId`. Content pages with the SiteAdmin fallback. **(started: Event and EventTool done; schedule, speakers, sponsors, rooms next)**
3. Run sheet and now/next.
4. Permission keys, once the permission layer exists; then speakers editing their own talks.
5. Talks CSV import.
