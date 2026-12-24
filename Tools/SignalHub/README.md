# SignalHub (tool)

**Status: folder and notes only (2026-12-13).** No project yet. The working code is in the delfraisseapp repo (MainPortal) and is being copied in piece by piece, reworked for Central Portal's Organizations and permissions. Working notes and history: [md/SignalHub/](../../md/SignalHub/README.md). Product description: delfraisseapp/Docs/vision.md ("a real-time display and digital signage solution for organizations").

## What it is
**Screens an Organization controls live**: TVs on Raspberry Pis, projectors, a speaker's laptop. They're paired once and then driven from a phone, tablet or another computer.

- **Owns:**
  - Screens and their approval (pairing, sign-off, auto-join links) and TV addresses (`/tv/meetup` follows whichever event is on).
  - Screen kinds and profiles, and the live state (STAGED → LIVE, modes, announcements).
  - Auto rotation, slides and decks, themes, and the controller.
  - Offline and reconnect handling, and the Pi kiosk.
- **Gets its content from sources.** [EventHub](../EventHub/README.md) is the first source (schedule, Up next, lunch countdown, speaker timer). A screen can also show plain Organization content (announcements, slides) with no event at all. Later sources: bingo, trivia, a meeting agenda, a lunch menu (SchoolCafe).

## How it works with EventHub and other tools (decided, Jonathan 2026-12-13)
- **An event is created first, then tools are added to it.** SignalHub is one optional tool: a bingo night or talent show can run with no screens at all. See [EventHub](../EventHub/README.md), "The event is the hub".
- Other tools (Bingo, Talent Show, EventHub's own schedule) **can** send content to screens through a small connection point in SiteEngine. SignalHub listens there. If SignalHub isn't on for the event, nothing is sent, and the other tool doesn't care. Neither side references the other (CLAUDE.md §6).
- A screen can also run with no event: announcements and slides for the Organization.
- **Could stand alone later** (vision.md: "developed as its own project but integrated into Central Portal … enough separation to potentially stand alone"). Keep Central Portal specifics (Organizations, permissions, sign-in) behind a few small interfaces, not spread through the screen code. The public product page is on delfraisse.com; the app runs here.
- **Flexible by design** (Jonathan, 2026-12-12: "not all events are meetings/displays"): the controller and screen kinds mustn't assume talks. A source brings its own screen kinds and controller panel.

## Fitting into Central Portal
- **Screens, TV addresses, themes and slides belong to an Organization**, and the tool is turned on per Organization.
- **Proposed permission keys** (until the permission layer exists, the fallback is the Organization's `SiteAdmin`):
  - `SignalHub.Control`: drive the screens (controller, announcements).
  - `SignalHub.Screens`: approve or remove screens, TV addresses.
  - `SignalHub.Design`: slides, rotation, themes.
  - `SignalHub.Emergency`: push to all screens.
- **Screens never sign in.** Pairing stays as it is: the screen shows a code and someone with `SignalHub.Screens` approves it. A screen's identity is a device record owned by the Organization, not a person.
- **Display pages get no site layout.** `/tv/...` pages are 1920×1080 kiosks: no `OrganizationLayout`, no menu, and no site notice strip ("continued development…"). They use their own bare layout (MainPortal's `EventLayout`).
- **Only Organizations whose website we host can use SignalHub, for now** (Jonathan, 2026-12-13; the same rule applies to most tools; opening it up to other groups may come later). **Screens connect through the group's own site.** Screen addresses live on the Organization's subdomain or domain (`{group site}/tv/meetup`), not on one shared Portal-wide `/tv/`. A screen that connects to a group's site only ever shows up in **that** group's list to approve, so groups never see each other's TVs and the approval list stays short. It also means a group needs a hosted site before it can use screens. The Portal itself has no `/tv/`.
- **Live updates:** Blazor Server's SignalR connection plus a singleton live-state service (`EventLiveService`), as in MainPortal. TV pages keep the `/event/ping` reconnect check.
- **Phone-size rule:** every page people use (controller, screens, slides) must work at 390×844. The TV pages are exempt.

## Coming from MainPortal (delfraisseapp)
| MainPortal | Goes into SignalHub as | Notes |
|---|---|---|
| `Events/LiveModels.cs`: `EventLiveState`, `DisplayMode`, `RotationItem`, `AutoRotation`, `ScreenProfileKind`, `EventDisplayDevice`, `DeviceStatus`, `EventTvAddress`, `SpeakerView` | Models | Add `OrganizationId`. Talk-specific modes come from the EventHub source. |
| `Events/EventModels.cs`: `PlannedScreen`, `EventSlide` | Models | |
| `Events/EventLiveService.cs` | Services (singleton) | Presence, device commands, live push. |
| `Events/EventClock.cs`: `SlideItem`, `SlidePick`, `AutoPick`, `TimerNow`, `TimerStage` | Services | The schedule parts (`ScheduleNow`) go to EventHub. |
| `Events/EventThemes.cs` | Services | Themes are data (Daylight default, Midnight, Graphite, DevFest blueprint). |
| `EventService.cs`: the TV address parts | Services | |
| `Components/Events/Admin/EventControl.razor` (Controller), `EventScreens.razor`, `ScreenPreviews.razor`, `TvAddresses.razor` | Pages | |
| `Components/Events/Display/EventDisplay.razor`, `DisplayStage.razor`, `Layout/EventLayout.razor` | Pages (anonymous) | |
| `Components/Events/Admin/EventSubMenu.razor`, `EventPageNav.razor` | Shared nav | Content, Screens, Controller, Help, across both tools. |
| `wwwroot/event-theme.css`, `js/event-display.js`, `js/event-fit.js` | `wwwroot/` (served as `/Tools/SignalHub/…`) | |
| `Program.cs`: `/event/ping`; `/dev/ca.crt` (dev only) | Endpoints | |
| `Pi/` (`event-tv.sh`, `install.sh`, `README.md`) | `Tools/SignalHub/Pi/` | The default URL changes to Central Portal's. |

## Planned features that belong here
- **From the LuxfordPTA app** (see [md/SignalHub/FromLuxfordPTA.md](../../md/SignalHub/FromLuxfordPTA.md)): screen roles that come from the tool, per-screen text size, the walk-around check, one message shape for every screen, templates with placeholders, Live vs Test mode.
From md/SignalHub/DevFestPresentation.md:
- **Screen kinds rename:** Main view, Speaker main view, Door view, Speaker quick view, Speaker timer, and General display (Lobby and Lunch merged). Also a Directory view.
- Named profiles with their own rotation and switches; custom slides made of blocks (Markdown/HTML, sanitized); split screen with a side panel.
- Notices and calls (5-minute and last call, banner, chime), the emergency override, and screen health.
- Uploadable themes, the social wall, and survey or hiring blocks.
- A **Help** section (how the Pi works, how the system works), and the demo wall with time travel.

## Order of work (first pass)
1. The tool framework exists (ToolsArchitecture Phase 1), with tools added per event, and the "share with screens" connection point is in SiteEngine.
2. Screens and pairing, owned by an Organization; the bare display layout; the live service.
3. Controller and rotation using the EventHub source; then slides and themes.
4. Pi guide pointed at Central Portal; permission keys once the permission layer exists.
