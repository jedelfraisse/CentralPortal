# DevFest Event Display — Working Notes

Only what's current or still to do. What was built and decided, and the full progress log, are in [DevFestHistory.md](DevFestHistory.md).

**Where things are (2026-12-13):** these notes moved here from delfraisse.com (`delfraisseapp/Docs`). The working code is still in the delfraisseapp repo, so paths such as `MainPortal/Events/…` and `Pi/` mean that repo until each piece is moved into `Tools/EventHub` or `Tools/SignalHub` here. See [README.md](README.md).

## 1. Where things stand (2026-12-12)

- **Built:** event content editor (Content), screen approval with links that set up the screen and auto-join (Screens), STAGED → LIVE controller with Auto rotation, run sheet and speaker timer (Controller), screen kinds (main stage, lobby, lunch room, speaker timer, room sign, speaker laptop), rooms, TV addresses, slides, offline handling, email-code sign-in, and the Pi launcher (`Pi/`).
- **Deploy:** push `stage` → test.delfraisse.com, `live` → delfraisse.com. Work happens on `feature/event-data`; `main` doesn't deploy.
- **Pi:** `Pi/README.md` is the guide. Still to do: a full run on a real Pi at a venue (hotspot, Wi-Fi picker).

> **Requirement (2026-12-10): every page people use (event admin, the controller, the timer control and any sign-in or approval pages) must work on an iPhone-size screen (about 390×844).** No sideways scrolling, tap-sized buttons, and the menu collapses to ☰. Test each page at that size (Playwright `devices['iPhone 13']`) as well as desktop. The TV displays themselves are 1920×1080 kiosks and are exempt.

## 2. Planned features

### Profiles, custom slides and per-event theme (decided 2026-12-10)
**Theme decision (Jonathan, 2026-12-12):** the default theme is **A · Daylight** (light, the site's sky blue). **B · Midnight** and **C · Graphite** are also offered, and **DevFest blueprint** becomes one more preset. Mockups: https://claude.ai/artifact/WzUVtJG5m3ErDyenp1yjkN.
- Each theme is **data, not code**: a named set of colours (background, panel, line, text, muted text, accent, accent text, highlight, timer ok/warn/critical) plus heading and body fonts, applied as the CSS variables the screens already use.
- **Built 2026-12-12:** the event picks one on Content → Details → Screen theme. New events get Daylight; events made before themes (and the DevFest sample day) keep blueprint. Still to come: a TV address setting a default for its events.
- **Later: upload more themes.** An admin uploads a theme file (JSON with those colours and fonts; no CSS or scripts, so a theme can't break a screen) or fills in the same fields in a form. The site checks text contrast before saving and refuses unreadable pairs. Built-in themes can't be edited, only copied.

Screen kinds have a first version (see history). Still to come: named profiles ("Lunch room B"), per-profile rotation and switches, the "standby" option outside meals, a per-event nudge time (fixed at 10 / 2 minutes), richer custom slides (blocks), and theme settings per event.

Jonathan chose items 1–6; a free-form drag-and-drop designer (item 7) is **out**.

1. **Parts of the screen that switch on and off:** footer ticker (clock, hashtag, Wi-Fi), sponsor strip, clock, the "ends in" badge, and the logo. These are toggled live from the controller.
2. **Rotation:** which slides are in the idle rotation, their order, and how long each stays up. Drag to reorder; set seconds per slide.
3. **Layout choices for each mode:** a few fixed layouts to pick from. For example, Up Next as *Big photo* or *Split with schedule*, and Schedule as *Full day* or *Next 3*.
4. **Screen profiles:** each display gets a profile when it's approved:
   - **Main stage / audience:** between talks. Welcome, Up Next, Breaks, Sponsors.
   - **Lobby** (new idea 2026-12-10): all day. Mostly the schedule (what's on *now* and *next*), sponsors, announcements, Wi-Fi and a venue map. It keeps rotating even while a talk is running.
   - **Lunch room(s)** (new idea 2026-12-10). During lunch it shows:
     - **"Lunch until 12:45"** with a live countdown.
     - **Up next:** speaker, photo and talk title, and the room if it ever matters.
     - A lunch sponsor shout-out ("Lunch provided by …").
     - Optional custom slides: menu, dietary labels, where to put trays.

     It **nudges people back automatically**. At about 10 minutes before the next session, the screen switches to a "Next talk starts in 10:00, head back to the theater" view, which turns urgent at 2 minutes. Outside lunch it falls back to lobby-style content, or goes to a dim "standby" screen (a profile setting). There can be several lunch rooms, each its own screen running the same profile.
   - **Speaker timer:** the countdown only.

   Each profile has its own rotation, layouts and switches. A "push to all screens" button handles announcements and emergencies.


   **Profiles are presets, not a fixed list.** The kinds are Audience / Lobby / Lunch / Timer. You can create as many named profiles as you need ("Lunch room A," "Lunch room B," "Registration desk"), and several TVs can share one profile.

   **Schedule-aware behavior** (applies to every profile, set per profile): each profile can say what to show during a *talk*, a *break* and *lunch*. The screen switches automatically as the schedule moves along, including any "running late" shift, so the show runner only steps in for exceptions.
5. **Custom slides:** made from the controller and shown immediately, or added to a profile's rotation.
   - **Content is Markdown or simple HTML**, including code blocks in monospace with syntax highlighting. This is handy for a dev conference ("Wi-Fi: `DevFest2027`").
   - **Building blocks:** a custom slide is a short stack of blocks, so mixing live data is easy:
     - `Text` (Markdown/HTML)
     - `Image`
     - `QR code` (from a URL or text)
     - `Speaker card` (picked from the speakers list)
     - `Schedule` (full / now and next / next N)
     - `Sponsor strip`
     - `Countdown to` (a time or a session)

     Example: **Speaker card + Schedule (next 3)** gives a "speaker with the schedule" slide.
   - A block can use a simple **layout**: one column, two columns (left/right), or a main area with a sidebar.
   - **Safety:** HTML is sanitized on the server before it reaches any screen (no `<script>`, inline event handlers or iframes). Markdown is rendered with Markdig and sanitized the same way. Organizers are trusted, but a pasted snippet should never break a TV.
6. **Theme adjustments for each event:** logo, accent color (default `--bp-red`), background (blueprint grid on/off, or an image), plus a base text scale. These are stored on the event, and the blueprint theme (§4) is the default.

**Data model additions** (`events` schema):
- `DisplayProfiles`: Id, EventId, Name, Kind (Audience/Lobby/Lunch/Timer), the on/off switches, the theme overrides, what to show during a talk/break/lunch, `NudgeMinutesBeforeNext` (default 10), and `OutsideWindow` (Lobby content / Standby).
- `RotationItems`: ProfileId, SlideRef, SortOrder, DurationSeconds, Enabled.
- `CustomSlides`: Id, EventId, Title, LayoutKind, plus `SlideBlocks` (SlideId, SortOrder, Area, BlockType, ContentJson).
- `EventDisplayDevices.ProfileId`: approving a TV assigns its profile.

**Controller additions:**
- A profile switcher: edit Lobby while Main stage is live.
- A live preview of each profile.
- A slide editor with a Markdown/HTML box and a live preview, the block picker, and **Show now** / **Add to rotation** buttons.

### Attendee survey results (counts only) (idea 2026-12-10)
Ticket buyers answer a short survey on Humanitix. The screens can show **aggregate results**, if the organizers want that. It's never on by default, and never shows individual answers.

**The 2027 ticket form** (from the Humanitix "Almost done!" page Jonathan saved to `Docs/Questions.md`, 2026-12-10). The form is filled in **per ticket**.

**Can be shown on screens** (aggregate counts only):

| # | Question | Kind | Options |
|---|---|---|---|
| Q1 | Is this your first Hampton Roads DevFest? *(required)* | Single | Yes · No |
| Q2 | Which best describes your role? | Single | Software / engineering · Data / AI / ML · IT / infrastructure / security · Product / design · Leadership / management · Student · Recruiter / talent · Other / prefer not to say |
| Q3 | How long have you been in tech? | Single | Still learning / student · Under 2 years · 2 to 5 years · 6 to 10 years · 11+ years · Prefer not to say |
| Q4 | At DevFest, which of these apply to you? (Pick any that fit.) | Multi | Hiring · Looking for work · Interested in internships · Open to contract work · None of these |
| Q5 | What are you most interested in hearing about? (Pick up to 3.) | Multi (max 3) | Cloud / DevOps · AI / ML · Web / mobile · Security · Data · Leadership / career · Local tech community · Other |
| Q6 | Do any of these describe you? (Optional. Helps scholarship reporting and the post-event report.) | Multi (assumed) | Current student · Veteran · Active military · Transitioning from the military · None of these |
| Q7 | How did you hear about DevFest? | Single | Friend or coworker · Employer or sponsor · 757tech / meetup · Social media · Search / website · School · Other |

- **Q6 is sensitive:** it's hidden by default, can only be shown with an explicit per-event switch, and always gets small-group suppression.
- **Prefer not to say / None of these / Other** count toward the number of people who answered, but are left off charts by default. This is a per-question setting.

**Never shown and never imported.** The form says these are for catering or staff only:
- Any dietary needs we should plan for? (*shared with catering only*): None · Vegetarian · Vegan · Gluten-free · Other (describe)
- Do you have any food allergies? (*shared with catering only*): free text
- Do you need accessible (ADA) seating? (Yes/No)
- Anything we can do to make the day easier for you? (*shared with event staff only*): free text

The importer drops these columns on purpose. Showing them would break the promise printed on the form. (Lunch headcounts by diet are a catering report, not screen content. That could be a separate staff-only page later if the organizers want it.)

**Headline stats these enable**, for example:
- "**38%** first-time DevFesters" (Q1)
- "**AI / ML** is the #1 topic you want to hear about" (Q5)
- "**24** companies here are hiring" (Q4, Hiring count)
- "Most of you found us through **a friend or coworker**" (Q7)
- Experience mix as a bar chart (Q3)

**How the data gets in:** an organizer exports the Humanitix order/attendee report as **CSV** and uploads it on the admin page (Humanitix also has an API, which could come later). The importer:
- **Keeps only answer counts per question.** Names, emails, order numbers and free-text "Other" answers are **never stored**. The uploaded file is thrown away after counting.
- **Re-uploads replace the counts**, so numbers can grow as tickets sell.
- **Handles multi-select answers correctly:** "pick any" and "pick up to 3" questions show *% of respondents*, which can add up to more than 100%. Each chart says so ("pick up to 3").

**Privacy rules:**
- **Small groups are hidden:** any answer with fewer than **5** people is folded into "Other" (the threshold is set per event). In a crowd of about 200, a "1" can identify someone.
- **Question 6 ("Do any of these describe you?") is excluded from screens by default.** It's sensitive and was collected for scholarship reporting, not display. It can only be shown with an explicit per-event switch, and even then only as overall counts with the small-group rule applied.
- **Organizers choose** which questions can appear. Each question has a show/hide switch.

**On screen:**
- A new block type, **`Survey result`**: pick a question and a style (bar chart, the top 3 as big numbers, or a single headline stat such as "**42%** are here for their first DevFest").
- The charts use the blueprint theme: thin white lines, red for the top answer, mono uppercase labels.
- Good fits: "Who's here today" slides in the **lobby** and **lunch room** rotations, the Welcome slide ("187 of you, 81 first-timers!"), and the Closing slide.

**Data model:** `SurveyQuestions` (EventId, Text, Kind Single/Multi, MaxPicks, IsSensitive, ShowOnScreens, SortOrder), `SurveyAnswerCounts` (QuestionId, AnswerText, Count), and `SurveyImports` (EventId, ImportedUtc, RespondentCount, ImportedBy).

**For the demo** (§7): no real data is available (Jonathan isn't on the team yet), so the demo uses **made-up sample counts**, clearly labeled "sample data."

### "Who's hiring" board (idea 2026-12-10)
Companies at DevFest, sponsors or attendees' employers, can **opt in** to show that they're hiring. It's a natural follow-up to the survey ("24 of you are hiring").

**What a listing has:**
- Company name and logo. Sponsors reuse their sponsor logo.
- A short line: "Hiring: .NET developers, Data engineers, Interns."
- Optional role tags: Full-time · Contract · Internship · Remote / Hybrid / On-site · Clearance required. The clearance tag matters in Hampton Roads.
- **Careers link**, shown on screen as a **QR code** plus a short readable URL.
- Optional "Find us at…" note: "Talk to Sam in the blue shirt" or "Booth by the lobby."
- Optional contact person (name only; no emails or phone numbers on screen).

**How companies get on it:**
1. **Organizers add them** on the admin page. This is the simplest option and fine for sponsors.
2. **A self-serve form** (optional): a link or QR code shared with sponsors and attendees, such as "Hiring? Add your company." Submissions arrive as **Pending**, and an organizer approves, edits or rejects them before anything reaches a screen. Each submission has to confirm "I'm authorized to post for this company."
- Listings can be set to expire, for example at the end of the event day.
- **Sponsors first:** sponsor listings sort to the top and can show their tier. A sponsor perk could be a featured hiring slide.

**On screen:**
- A **`Hiring` block** for custom slides: one company (big logo, roles, QR), or a **grid of up to 6** small cards that page through if there are more.
- A ready-made **"Who's hiring" slide** for the lobby and lunch room rotations. It fits well at lunch and at Closing ("Before you go, these companies are hiring").
- It can pair with the survey: a headline "**24** of you are hiring · **31** are looking" (Q4 counts) above the company grid.
- Per-profile switch: show on Lobby and Lunch, off on Main stage, for example.

**Keeping it clean:**
- Nothing goes on screen without organizer approval.
- QR targets have to be `https://` links. The link's domain is shown next to the QR, so people can see where it goes.
- Text is plain or simple Markdown, sanitized the same way as custom slides.

**Data model:** `HiringListings` (EventId, CompanyName, LogoUrl, SponsorId?, Summary, RoleTagsJson, CareersUrl, FindUsAt, ContactName, Status Pending/Approved/Rejected, SubmittedBy, SubmittedUtc, ApprovedBy, ExpiresUtc, SortOrder).

**For the demo** (§7): 3–4 clearly fake companies ("Example Robotics," "Tidewater Cloud Co."), so no real company is shown as hiring without asking.

### Social wall: posts with the event hashtag, like TagzApp (idea 2026-12-10)
Jonathan's request: do what [TagzApp](https://github.com/FritzAndFriends/TagzApp) does. TagzApp is Jeff Fritz's open-source .NET app that collects posts with a given hashtag from several networks and shows them on a big screen, with moderation.

**What we'd build:**
- **Sources, each optional:**
  - **Bluesky** and **Mastodon**: free public search APIs for a hashtag. Start with these.
  - **X/Twitter**: searching needs a paid API plan, so it's off unless DevFest decides to pay. Check the current price before promising it.
  - **YouTube live chat / Twitch chat**: only if the event streams.
  - **LinkedIn**: has no public hashtag search, so it can't be included.
  - **Manual:** an organizer pastes a post's link or types a message, which covers any network.
- **Collection:** a background service polls each source for the event's hashtag (`Event.Hashtag`) every 30–60 seconds and stores new posts (author, handle, avatar, text, image, time, link, source) in `events.SocialPosts`.
- **Moderation (on by default):** new posts land in a queue on the controller (phone-friendly). Approve or hide each one. An "auto-approve known accounts" list covers speakers and organizers, and a blocked-words list hides posts automatically. Nothing reaches a TV without passing moderation.
- **On the screens:**
  - A **Social wall** view: a waterfall/grid of approved posts with avatars and images, newest first, slowly cycling.
  - A **Social** block for custom slides (latest N posts).
  - A single-post "spotlight" the controller can push.
  - It joins the lobby and lunch room rotations and, as a button, the main stage modes.
- **Safety and privacy:** show only public posts, link back to the original, keep posts for the event only (delete after N days), and honor deletions (a post deleted at the source disappears at the next poll).
- **Demo:** a sample feed of fake posts, so it works without live accounts.
- **Alternative:** TagzApp is MIT-licensed. DevFest could run TagzApp itself, and we'd show its display page in a view. That's less work but a separate app to host and run. Building it in keeps one login, one moderation place and the blueprint theme.

### Future: speakers keep their own info up to date (idea 2026-12-10)
Two routes. If DevFest already collects talks through **Sessionize**, prefer **A**: speakers already maintain their profiles there. **B** is the fallback for events that don't use it. Either way, build this **after the demo** (§7 step 6).

**A. Import from Sessionize (or a similar call-for-papers service)**
- **API facts** (from sessionize.com/playbook/api, read 2026-12-10):
  - Read-only JSON or XML with **no authentication**. The organizer creates an endpoint on the event's *API / Embed* page and gets a secret ID. *Treat that URL as sensitive*: store it on the event and fetch it **server-side only**, never from the browser.
  - URLs: `https://sessionize.com/api/v2/{endpointId}/view/All`, plus `/Sessions`, `/Speakers`, `/GridSmart` and `/SpeakerWall`. `All` returns `sessions`, `speakers`, `rooms`, `categories` and `questions`.
  - Session fields: `id`, `title`, `description`, `startsAt`/`endsAt` (UTC), `isServiceSession` (breaks, meals), `isPlenumSession`, `speakers` (ids), `roomId`, `status`.
  - Speaker fields: `id`, `fullName`, `bio`, `tagLine`, `profilePicture` (a CDN URL), `links` (`title`, `url`, `linkType`), `sessions`.
  - Times and rooms only appear after the organizer turns on *Schedule announced*. By default, only accepted sessions with informed speakers are included. Custom fields have to be enabled per endpoint.
  - Sessionize caches for up to 5 minutes (the organizer can clear it). Rate limits aren't documented.
  - Cost: *"Free for community events with no participation fee"*, with discounts under $50 per participant. The API isn't listed per plan, and DevFest charges for tickets, so **ask which plan they're on**.
- **Mapping:**

  | Sessionize | Our model |
  |---|---|
  | `startsAt`/`endsAt` | `StartTime`/`EndTime`, after converting UTC to the event's time zone |
  | `isServiceSession` | Break, Meal or Registration (guessed from the title; the organizer can override) |
  | `isPlenumSession` | Keynote, Welcome or Closing |
  | `tagLine` | Job title and company |
  | `profilePicture` | Downloaded once into `uploads/`, so the event doesn't depend on Sessionize's CDN on the day |

- **How it would work:**
  - The event stores `SessionizeEndpointId`, and rows get `ExternalId` columns.
  - A **"Sync from Sessionize"** button on the Schedule tab shows a preview first (added, changed, removed) and applies only after the organizer confirms.
  - Upsert by `ExternalId`. Things only we have (sponsor "presented by", the type override, local-only sessions such as sponsor slots) are never overwritten. Nothing is deleted without confirmation.
  - Optionally re-sync automatically until the freeze date.
- **Not confirmed:** whether a speaker editing their own Sessionize profile changes what the event's API returns. Test this with a real endpoint before promising it.

**B. Speaker self-service in our app (if there's no Sessionize)**
- **Update (2026-12-13):** now planned in Central Portal, with talks split from schedule slots, a talks CSV import, and speakers who sign in editing their own talks: see `Tools/EventHub/README.md`, "Talks". The status below is from delfraisse.com.
- **Status (2026-12-12): tabled.** Waiting until email delivery works again (the MailChannels block) and it's known whether speakers come through Sessionize. Groundwork already done: speakers have an organizer-only **Email** field, and "Suggest photo" offers their Gravatar photo (saved as an upload, never linked directly, since a Gravatar address contains a hash of the email).
- An organizer invites a speaker by email from the Speakers tab. The speaker signs in with an emailed code (Speaker role, limited to their own speaker record, the same pattern as organizer assignment).
- They can edit name, job title, company, bio, photo and links, plus their talk's title and description. **Not** times, room, type or sponsor.
- Edits wait as **pending** until an organizer approves them (or a per-event "auto-publish" switch). They see a preview of their speaker card.
- **Freeze date:** self-editing locks a few days before the event.
- It must work on an iPhone-size screen, since speakers will mostly use their phones.

### Small additions worth having (suggested 2026-12-10)
- **Talk feedback QR:** right after each talk ends, the main screen shows "Rate this talk" with a QR code to the organizers' feedback form, if they have one, for 1–2 minutes before "Up next." It can be turned off per event.
- **Emergency override:** a red "Push to all screens" message that overrides everything until it's cleared (for weather, an evacuation, or "the parking lot gate is closing"). It's a step beyond a normal announcement, and only Admins and EventOrganizers can use it.
- **Readable from the back row:** a minimum text size for each profile, high contrast (the blueprint theme already passes), and the speaker timer never relies on **color alone**. It shows "WRAP UP" or "TIME" in text as well, for color-blind speakers.
- **Run-of-show printout:** a printable one-page schedule from the admin page (times, speakers, who introduces whom), so volunteers have a paper backup if the Wi-Fi fails.
- **Screen health:** the controller shows each screen's last check-in, and flags any screen that's been silent for more than about 60 seconds ("Lunch room B offline"). It builds on the existing ping and connection monitoring.
- **Code of conduct QR code** to the full text (needs a QR library); add the slide to the lobby's before-the-day rotation.
- **Keynote stands out:** filled red tag on the Schedule slide, a "Keynote" label above the title on Up next / Now on stage, different timer defaults. (Today Keynote and Short talk work exactly like Talk.)
- **Run sheet vs Content › Schedule:** the schedule editor doesn't know about the plan/actual columns; editing times there changes the expected times only. Use Reset to plan before editing during rehearsals.
- **Rooms, not done yet:** lobby / lunch / main screen listing every room's current and next talk when talks run in parallel; limiting an organizer to one room's controller; choosing a room for a TV that uses a plain link.

### Controller: notices and calls (planned)
- **A banner, not a takeover:** a strip slides in over the bottom of whatever is showing (above the sponsor strip), stays for a set time, then slides away. The rotation keeps running underneath.
- **Automatic calls before each talk,** from the run sheet's expected times (so they follow delays):
  - **5 minutes before:** "5 minutes until *Cool Demo. Now Ship It.* Please make your way to *Room 1*."
  - **1 minute before, "Last call":** a stronger style, worded in text, not color alone.
  - **The room:** with one room, the session's room, or "the main stage" if it has none. If several sessions start together (tracks): "the room of your choice", listing them.
  - **Settings:** call times (e.g. 5 and 1) and on/off per screen kind. The lunch room keeps its full-screen "head back" view.
- **Manual notices** from the controller: short text, how long (30 s / 2 min / 5 min / until cleared), which screen kinds; take down at once.
- **Sound:** an optional "last call" chime per screen kind (never the main stage during a talk). Needs the kiosk flag `--autoplay-policy=no-user-gesture-required` (Pi guide) and TV/HDMI audio on. The Screens page shows whether each screen can play sound.
- **Controller:** a "Coming up" line ("5-min call for *Teaching With AI* at 12:55") with Skip / Send now.
- **Order:** after per-kind control (both need "which screen kinds"); Jonathan asked for the speaker timer first.

### Open: the speaker has the main screen during talks
**During talks the speaker takes over the main screen** (Jonathan, 2026-12-10): the AV crew switches the projector to the speaker, then back to the Pi afterwards. So the main stage display matters most right after a talk: Auto is already on the break countdown / up next by then (even if the talk ran over, since it follows the clock). The "During a talk" list defaults to *Now on stage* and hardly matters. The speaker timer (step 4) is what tells the speaker the time. Step 4's run sheet adds **"Talk finished"**: records the actual end and puts Up next/Break live in one tap. *Open: does the crew use an HDMI switcher or the projector's input button? If the Pi feed must look neutral during talks, add a "Speaker has the screen" standby frame.*

### Cleanup
- `MainPortal/Delfraissecom.Web.csproj`: an old .NET 8 project file next to `MainPortal.csproj`, not in the solution; it's why `dotnet` commands in that folder need the project named. Candidate for deletion.
- The sign-in code travels in the `/auth/complete` query string, so it appears in request logs (single-use and already consumed, so low risk). Could become a form POST.

### Split screen: a side panel (asked 2026-12-12)
Planned before, not built. A screen keeps its main view on the left two-thirds and shows a **side panel** on the right third: Sponsors, Schedule, Up next, or a QR code. The panel is picked per screen mode or per rotation item (e.g. "Up next + Sponsors", "Schedule + Sponsors"). The bottom sponsor strip hides while a Sponsors panel shows. Cost: medium; one layout wrapper plus a picker on the controller.

### Event export / import (requested 2026-12-12)
Dev, test and live each have their own database, so an event built on one can't be seen on another. Move it with a file:
- **Export** (Content page): downloads one event as a zip: details, schedule, speakers, sponsors and tiers, slides, and their pictures.
- **Import** (Events list): creates a new event from the zip on this site, with new ids and its own slug (renamed if taken). Screens, TV-address links, live state and organizers are not carried over.
- **Open:** create-only, or also update an existing event (e.g. push schedule changes from test to live)?

## 3. Event facts (from https://hrdevfest.org, 2026-12-10)
- **Hampton Roads DevFest 2027**, tagline "Built in the 757." It is a one-day, **single-track** developer conference, organized by RevolutionVA (a 501(c)(3)).
- **Date:** Fri Apr 23, 2027. **Venue:** Zeiders American Dream Theater, 4509 Commerce St, Virginia Beach, VA 23462.
- **Social:** X `@hrdevfest`. No hashtag was found on the site.
- **Speakers:** only Kevin Curry (Staff TPM, Intangible) is announced so far; the other 5 slots say "coming soon."
- **Sponsors:**
  - Main Stage: Issuetrak
  - Post-Event Reception: Stigian Consulting
  - Featured: Landstats, Marathon Consulting
  - Scholarship: TECHEAD
  - Community: Swift Kick
- Logo assets are served from `https://hrdevfest.org/_astro/` (for example `logo-white.*.webp`, sponsor logos, `landmark-*.webp` illustrations). Copy them into `wwwroot/images/events/hrdevfest-2027/` rather than hot-linking, because the hashed filenames change on every site build.

## 3a. What the day looks like (from https://hrdevfest.org/2026)
Jonathan: "I don't think it will be any different, other than the topics." The 2026 schedule (Fri Feb 27, 2026, same theater) is the template.

| Time | Slot | Type |
|---|---|---|
| 8:00–8:45 | Registration & Breakfast | Registration + meal |
| 8:45–9:00 | Welcome | Opening |
| 9:00–9:45 | Talk 1 | Talk |
| 9:45–10:00 | Break | Break (15 min) |
| 10:00–10:45 | Talk 2 | Talk |
| 10:45–11:00 | Break | Break |
| 11:00–11:15 | Short talk (City of Virginia Beach AI Roadmap, **2 presenters**, a sponsor) | Short talk |
| 11:15–12:00 | Talk 3 (**back to back**, no break) | Talk |
| 12:00–1:00 | Lunch ("included with your ticket") | Meal |
| 1:00–1:45 | Talk 4 | Talk |
| 1:45–2:00 | Break | Break |
| 2:00–2:15 | Short talk (757tech.org / community, RevolutionVA president) | Short talk |
| 2:15–3:00 | Talk 5 (back to back) | Talk |
| 3:00–3:15 | Break | Break |
| 3:15–4:00 | Keynote | Keynote |
| 4:00–4:45 | Closing Session | Closing |

**Single track, one room** (the main auditorium). About 16 slots, from 8:00 to 4:45.

**What this means for the design:**
- **Session types:** `Registration`, `Welcome`, `Talk`, `ShortTalk`, `Keynote`, `Break`, `Meal` (breakfast and lunch), `Closing`, `Other`. The type drives which screen content shows automatically.
- **Times:** the site only lists start times. The admin form fills in each **end time from the next slot's start**, and you can still edit it. The speaker timer needs real end times.
- **Multiple speakers per session** (two presenters for the City talk). The planned session-to-speaker link already handles this.
- **Missing headshots:** 3 of 9 speakers had no photo. The speaker card falls back to **initials** in the blueprint "mark" circle, or to the sponsor/organization logo if one is linked.
- **Speaker links:** X, LinkedIn, Bluesky and website, stored as a list. They can appear on a speaker slide as a QR code.
- **Back-to-back changeovers** (short talk, then a 45-minute talk with no break): the main screen shows a quick "Up next" for the changeover. The speaker timer resets for the new session, with no break mode in between.
- **Meals:** the **lunch room profile** handles *any* `Meal` slot, including **breakfast at registration**. Its "head back" nudge counts down to the 8:45 Welcome as well as the 1:00 talk.
- **Sponsor-presented sessions** (City of Virginia Beach was both Platinum sponsor and presenter): sessions get an optional sponsor link, so a slide can say "presented by …" with the logo.
- **Sponsor tiers change from year to year.** 2026 used Platinum / Gold / Silver / Community Partners; 2027 uses Main Stage / Reception Partner / Featured / Scholarship / Community. So tiers are a per-event table (`EventSponsorTiers`: Name, SortOrder, logo size), not a fixed enum.
- **Not on the site:** Wi-Fi, hashtag, raffle and after-party. Add them per event as custom slides, with the footer toggles for Wi-Fi and hashtag.

**Dev seed data:** use the 2026 schedule shape (times, types and breaks) as the **development seed** so screens can be tested against a realistic day. The 2027 talks get filled in as they're announced.

## 3b. 2027 tentative schedule (from https://hrdevfest.org/sponsor, read 2026-12-12)
The sponsor page shows "The day (tentative schedule)", *"Schedule subject to change."* Fri Apr 23, 2027, Zeiders American Dream Theater; one day, one track. Use it for the **demo** so it matches the real day closely; if the organizers adopt the system, it's ready. The page gives start times only (no lengths, speakers or rooms); ★ = the page's "Sponsor time" ("sponsors are speaking, at their tables, or hosting a room").

| Start | Slot (page wording) | Our type | Notes |
|---|---|---|---|
| 7:30 | Building opens, sponsor setup ★ | — (before the day) | Screens in *setup / doors open* phase |
| 8:00 | Registration and networking at the sponsor tables ★ | Registration | 60 min |
| 9:00 | Opening, with the Presenting sponsor's 15 minutes of Sponsor Stage Time ★ | Welcome | 30 min; sponsor segment inside |
| 9:30 | Talk | Talk | 45 min |
| 10:15 | Talk | Talk | 45 min, back to back |
| 11:00 | Networking break at the sponsor tables ★ | Break | 30 min |
| 11:30 | Talk | Talk | 45 min |
| 12:15 | Lunch in the Studio ★ | Meal | 75 min; room "the Studio" (lunch-room screen there) |
| 1:30 | Main Stage sponsor's 15 minutes of Sponsor Stage Time ★ | Short talk (sponsor) | 15 min, "presented by" the Main Stage sponsor |
| 1:45 | Talk | Talk | 45 min |
| 2:30 | Networking break at the sponsor tables ★ | Break | 30 min |
| 3:00 | Talk | Talk | 45 min |
| 3:45 | Talk | Talk | 45 min, back to back |
| 4:30 | Closing, then networking and sponsor teardown (building closes at 6:00) ★ | Closing | 30 min (Jonathan, 2026-12-12) |
| 5:00 | *(not on the page)* Networking, sponsor teardown, volunteer cleanup | — (after the day) | Everything must be out by 6:00. Screens: thank-you, then go quiet |
| after | DevFest Reception presented by Stigian Consulting, venue and time TBA ★ | — | Thank-you screen can mention it |

**Six talks** (Kevin Curry is the only one announced), two 15-minute sponsor stage slots, two 30-minute networking breaks, a long lunch in a separate room.

**Sponsor packages that touch the screens** (same page):
- **Presenting** ($10,000, 1): "DevFest presented by [Company]" naming, 15 min stage time at the opening, top branding on signage. → a "presented by" line on Welcome / Thank you and the footer.
- **Main Stage** (named in the schedule's 1:30 slot and the FAQ; 15 min stage time).
- **Featured** ($2,500): "Larger logo". → a bigger logo tier on the Sponsors slide.
- **Community** ($500) and the $500 small-team option: "Logo on the website and event slides". → the sponsor strip and Sponsors slide.
- **Lunch Partner** ($2,000, exclusive): "Lunch area branding", "Thank-you before lunch". → the lunch-room screen's "Provided by" (already built) plus a thank-you before 12:15.
- **Coffee Partner** ($1,000): "Thank-you during opening remarks". **Pop-up Series Partner**, **Lanyard Partner**: no screen items.
- Sponsor stage time is "clearly labeled as sponsor presentations" (FAQ): the screens should label those slots *Sponsor presentation*, not as a talk.

**For the demo:** update the sample day (`SampleEventFactory`) to this 2027 shape (times, breaks, the two sponsor slots, lunch in "the Studio", placeholder talks) and the 2027 tiers (Presenting, Featured, Community + Lunch/Coffee partners). Logo files are due to DevFest by Apr 1, 2027.

**Questions this raises:** a *Sponsor presentation* session type (label + sponsor logo on Up next / timer)? Should the 7:30 setup and the 6:00 building close drive the screen phases (see "Running the event" in the notes)?

### Session types today (for review, 2026-12-12)
From `SessionType` in `MainPortal/Events/EventModels.cs`; the "What it does" text is what the schedule editor shows under the Type picker.

| Type | Speakers | What it does on the screens |
|---|---|---|
| **Registration** | no | Check-in before the day starts. Treated like a break (shows what's coming up); lunch-room screens treat it as a meal. |
| **Welcome** | optional (hosts) | Opening remarks. Counts as a session: shows in Up next, gets the speaker timer; main stage uses the "Welcome and other sessions" rotation. |
| **Talk** | required | A regular session. |
| **Short talk** | required | Same as Talk; only the label differs. |
| **Keynote** | required | Same as Talk; only the label differs (making it stand out is a pending idea). |
| **Break** | no | Countdown to the next session; lunch-room screens show "please head back" in the last 10 minutes. Catch-up may shorten it (down to 5 min). |
| **Meal** | no | Like Break; the lunch-room screen shows "Lunch until…" and the "Provided by" sponsor. Catch-up may shorten it (down to 30 min). |
| **Closing** | optional | Closing remarks. Counts as a session, like Welcome. |
| **Other** | optional | Anything else on stage (panel, raffle, Q&A…). Counts as a session, like Welcome. |

Any session can also have a **"presented by" sponsor** (shown with its logo).

**On a sponsor-presentation type,** two ways:
1. **No new type:** a Short talk with a "presented by" sponsor and no speaker is shown as *Sponsor presentation* with the sponsor's logo. Small; nothing new to pick.
2. **A new type, "Sponsor presentation":** clearer in the editor and the run sheet; speakers optional; labeled on Up next, the schedule and the timer. Small-to-medium.

## 4. Theme: match hrdevfest.org's "blueprint" look
Taken from the site's own CSS (`/_astro/TitleBlock.*.css`):

| Token | Value | Use |
|---|---|---|
| `--bp-paper` / `--bp-surface` | `#0b3d6e` | page background, panels |
| `--bp-paper-deep` | `#08305a` | darker bands |
| `--bp-row-alt` | `#1a4977` | alternate table rows (schedule) |
| `--bp-ink` | `#f4f8fc` | main text |
| `--bp-ink-muted` | `#c6d6e8` | labels, secondary text |
| `--bp-line` | `#dbe6f1` | 1px borders |
| `--bp-line-soft` / `-faint` | `#fff6` / `#ffffff59` | subtle borders |
| `--bp-red` | `#d33b32` | accent / primary button / "NOW" highlight |
| grid | `#ffffff0b` (120px), `#ffffff06` (24px) | blueprint graph-paper background |

- **Fonts:** system sans (`ui-sans-serif, system-ui, Segoe UI, Roboto…`) for body text and the system **monospace** stack for labels. **No web fonts are needed**, which is good for the Pi.
- **Labels (`.bp-label`):** mono, UPPERCASE, `letter-spacing .12em`, muted color.
- **Boxes:** square corners (`border-radius: 0`) with a 1px `--bp-line` border. The "title block" style mimics an engineering drawing's title box. Round only the badge "marks."
- **Buttons:** mono, uppercase, bold. The primary button is a red fill.
- **Background:** CSS graph-paper grid, a pure CSS gradient that is cheap to render on a Pi.
- **Plan:** put these tokens in one `event-theme.css` used by both the display and the controller. Display sizes scale with `vw` units so the layout fits any TV.

## 5. Development setup

- **Database:** `localhost\sql2025`, database `DelfraisseCom`, shared by your dev server and any test copy. Tests create their own temporary sample event and a throwaway admin, never `hrdevfest-demo`.
- **Dev email (changed 2026-12-13):** Development never sends the sign-in email. The code is shown on the page on localhost, and written to the dev server console (a warning line) on any other address, such as the LAN port 448. Test and live send as before. Reason: test sign-ins as `e2e-admin@example.test` bounced back to Jonathan.

### Developing with a Pi on the LAN (added 2026-12-10)
Run **`dev-lan.bat`** (repo root) to start MainPortal with hot reload (`dotnet watch`) over **HTTPS on port 448**, reachable from the LAN:
- The first run adds the Windows Firewall rule "MainPortal dev port 448" (Private networks only, one admin prompt).
- `dev-lan-cert.ps1` issues a certificate from your **mkcert CA** for localhost, the PC name (`MSI`, `MSI.local`) and the current LAN IPs. It re-issues only when the IPs change. Files go in `MainPortal/certs/` (gitignored).
- The `lan` launch profile binds `https://0.0.0.0:448` with that certificate, and `https://localhost:7095` with the normal ASP.NET dev certificate.
- In Development only, `/dev/ca.crt` serves the **public** mkcert root certificate so a Pi can trust it. The CA key never leaves `%LOCALAPPDATA%\mkcert`.

**Dev hostname:** `devtest.delfraisse.com` is meant to be a public DNS A record pointing at `192.168.1.186`, at the domain's DNS host (`ns1–3.mysecurecloudhost.com`). It's included in the certificate (`dev-lan-cert.ps1 -ExtraNames`). Notes:
- Give the PC a **DHCP reservation** for 192.168.1.186 on the router, so the record doesn't go stale.
- Some routers block public names that resolve to private IPs ("DNS rebinding protection"). If the Pi can't resolve it (`getent hosts devtest.delfraisse.com`), allow the name in the router, or add `192.168.1.186 devtest.delfraisse.com` to the Pi's `/etc/hosts`.
- **Possible upgrade: a real Let's Encrypt certificate** for `devtest.delfraisse.com` via a DNS-01 challenge (a TXT record; the PC doesn't need to be reachable from the internet). Then *no device* needs the mkcert CA. Renewal is every 90 days: automatic if the DNS host has an API the tool supports (e.g. cPanel via acme.sh), otherwise manual (win-acme prompts for the TXT record).

**One-time Pi trust** (Raspberry Pi OS, Chromium):
```bash
sudo apt install -y libnss3-tools
curl -k -o dev-ca.crt https://devtest.delfraisse.com:448/dev/ca.crt   # or https://192.168.1.186:448/...
mkdir -p ~/.pki/nssdb && certutil -d sql:$HOME/.pki/nssdb -A -t "C,," -n "Delfraisse dev CA" -i dev-ca.crt
# restart Chromium, then open https://devtest.delfraisse.com:448/tv/{event-slug}
```
⚠️ A device that trusts this CA will trust *any* certificate your PC's mkcert creates. Only do this on a **dev/test Pi**. Remove it with `certutil -d sql:$HOME/.pki/nssdb -D -n "Delfraisse dev CA"`. Event-day Pis point at the real site, which has a real certificate, and don't need it.

**Tested 2026-12-10:** `https://192.168.1.186:448` and `https://MSI:448` were served with a certificate that verifies against the mkcert root, `/dev/ca.crt` downloads without any private key, and `localhost:7095` still works.

## 6. Open questions

## 7. Demo for the DevFest organizers
**Context (2026-12-10):** Jonathan is **not officially part of the DevFest team yet**. The demo is a **pitch**: show them the system, offer to run it, and get involved in organizing. They may also ask him to speak (see §8).

**Because it's a pitch, not an official tool (yet):**
- **Unlisted and private.** The demo lives behind the demo link and is never linked from the public site. It's marked `noindex`.
- **Framed as a concept.** The corner label says "Concept demo", not anything that reads as an official DevFest page, until they say yes.
- **Their logos and photos stay out of the git repo.** They're uploaded through the admin page into a gitignored folder (`wwwroot/uploads/`). The repo only has neutral placeholders. If the organizers adopt it, their assets get added properly with permission.
- **Placeholder speakers by default.** Real 2026 names and photos only appear in a live walkthrough. A link left behind with the organizers only uses placeholders (or 2027 speakers the site has already announced).
**Goal:** show the RevolutionVA / DevFest organizers what the screens do, so they can decide whether to use them in 2027 and what they want changed. The 2027 schedule doesn't exist yet (https://hrdevfest.org is the 2027 event), so the demo runs on a **realistic sample day**.

### What they see
1. **A demo event: "Hampton Roads DevFest (demo)."**
   - It uses the **2026 day as the template** (§3a): the same times, breaks, short talks, lunch and keynote. That way the organizers recognize their own event.
   - The content uses the 2027 branding, the 2027 sponsors and Kevin Curry where they're known, with clearly marked placeholder speakers for the rest. Optionally, it's a replay of 2026 with the real talks (only if Jonathan is OK with that; see open questions).
2. **A "screen wall" page, `/event/demo`:** every profile side by side in one browser tab, scaled down: **Main stage**, **Lobby**, **Lunch room** and **Speaker timer**. One laptop on a projector shows the whole system at once.
3. **Time travel:** a demo-only clock slider and play/fast-forward control. Drag to 11:58 and watch the lobby flip to "Lunch," the lunch room count down, and the nudge appear at 12:50. Press ▶ at 60× and a whole day plays in about 9 minutes. The real event always uses the real clock; the demo clock only ever affects the demo event.
4. **Hand them the controller.** An organizer scans a QR code on the wall page and drives the demo from their own phone: switch modes, push an announcement, shift the schedule +5 minutes, start the speaker timer, and build a custom slide (speaker + schedule).
5. **A real Pi on a real TV**, if possible: plug it in at the meeting, approve it from the phone, and show it reconnect after unplugging the network. This proves the flaky-Wi-Fi story in person.

### How the demo stays safe
- The demo event is **separate**. It's flagged `IsDemo`, and nothing it does touches a real event.
- **Demo controller access** works without an account: a short-lived demo link or QR code, scoped to the demo event only (no admin pages, no real events). It expires after the meeting, for example after 24 hours.
- A **"Reset demo"** button puts everything back to the starting state (mode, rotation, slides, clock) between showings.
- The demo screens can be marked "DEMO" in a corner (toggleable), so a screenshot never gets mistaken for real event info.

### Build order (so the demo comes early)
*(Survey results, the "Who's hiring" board and the social wall fit in after step 5, as more block types: CSV import + `Survey result` block, `Hiring` listings + block, and `SocialPosts` + moderation + `Social` block. The demo uses sample data, fake companies and fake posts.)*
1. ✅ Event, session, speaker and sponsor tables plus the admin editor, seeded with the demo day. *(Done 2026-12-10.)*
2. ✅ Main stage display and the controller (modes, Up next, announcements), plus the Screens page and STAGED → LIVE. *(Done 2026-12-10.)*
3. ✅ Lobby and lunch profiles, with schedule-aware switching. *(Done 2026-12-10, built-in behavior per screen kind; named profiles with their own rotation/switches come with step 5.)*
4. ✅ Run sheet and speaker timer *(done 2026-12-10)*.
5. Custom slides (Markdown/HTML + blocks).
6. **Demo wall, time travel, demo link and reset.** Demo-ready at this point.
7. Device approval, the Pi kiosk setup guide, and offline/reconnect hardening. Needed for the real event, and nice to show in the demo.

**Open:**
- When is the organizer meeting?
- Do they want a link they can click through on their own afterwards (that's the demo link plus the reset)?

## 8. Talks about the system

Moved 2026-12-13 to the talk's own repository: `Talks/DashboardToDisplay/TalkNotes.md` (workspace root, its own git), with the demo (`TvDemo`) and the live-coding script.

# Jonathan's quick notes while Claude is working.  Claude can put other notes under each one when times comes to review these notes.

- ✅ *(likely fixed 2026-12-12)* The current PI code, when only one monitor, loads two pages.
  - **Status:** the old start-display.sh was turned off, and event-tv now refuses to run twice. Confirm after the next reboot: `pgrep -af chromium | grep -c user-data-dir` should print 1.
  - **Claude (2026-12-12):** Two likely causes, both fixed or checkable:
    1. *event-tv started twice* (two autostart entries, or once by hand while the kiosk was up). The second Chromium hands its address to the first, which opens a second page. **Fixed:** event-tv now runs one copy at a time; a second start just exits ("already running").
    2. *The old start-display.sh still runs at login.* It uses its own browser profile, so the fix above can't catch it. Check on the Pi:
       `grep -rn "start-display\|event-tv" ~/.config /etc/xdg 2>/dev/null` (expect exactly one event-tv line in the autostart your desktop uses, and no start-display), and `pgrep -af chromium | grep -c user-data-dir` while it's running (one browser = 1).
  - **Jonathan:**  [Done]

---

- On the suggest photo, currently we go to Gravatar for this, is it possible to look up a user in x or facebook by email and get their profile picture?
  - **Claude (2026-12-12):** **No.** Neither X nor Facebook lets an app look someone up by email (privacy; both removed it years ago), and X's API is paid. What does work:
    - **GitHub by username:** `https://github.com/{user}.png` is public and free. Speakers often have a GitHub link already, so "Suggest photo" could try Gravatar, then the GitHub link. *Small job.*
    - **X / LinkedIn by username:** only through scraping services (e.g. unavatar.io), which break often. Not worth it.
    - **Just ask:** the speaker sends a photo (or a link to one) and you upload it. Already works today.
    - Question: add the GitHub fallback? Priority?
  - **Jonathan:** [Later] GitHub fallback is good, when the speaker can login and place their own image, we don't need to do much on this front.

---

- Can the installer.sh be ran multiple times, say to change the url for the next event?
  - **Claude (2026-12-12):** **Yes**, it's safe to run again: nothing is added twice. One catch is **fixed**: run without an address, it used to reset to /tv/meetup; now it keeps the saved one.
    But for a new event you shouldn't need to touch the Pi at all:
    - **Use a TV address** (Events → TV addresses, e.g. `/tv/meetup`). Every event on that address uses it, and the TV shows whichever event is on today (else the next one). Point the Pi there once and never change it.
    - To change it anyway: `event-tv --url https://delfraisse.com/tv/other`, then reboot. No need to rerun the installer.
  - **Jonathan:** [Later]  Lets create a section, call it Help.  Content, Screens, Controller, Help.  The first document is how the devices such as PI work.  Then the second is over all how the system works.  If you think of any other documents, please create them. 

---

## Claude's open questions (add Now / Next / Later)

- **Per-event colours.** Only the logo and background image change per event; colours are fixed (blue blueprint). Add 2–3 colour pickers (background, highlight, text)? *Small-to-medium.*
  - **Jonathan:** The blue blueprint is only for devfest.  I would like to come up with my own default theme.  Others can have their own theme, but should be limited to a number of backgroun colors and forground colors.
  - **Claude (2026-12-12):** Agreed. Plan: an event picks a **theme preset** (background + text + accent, chosen together so text always stays readable) from a short list we control. "DevFest blueprint" becomes one preset; **your default** is another and is used when an event picks nothing. Optional later: pick a background and an accent separately from fixed lists, with the text colour chosen automatically (light or dark). *Medium job:* the screens already take their colours from a few CSS variables, so most of the work is the picker and the presets.
    - Question: what should your default look like? A starting point could be the site's own light blue and white. I can mock up 3 options as a page you can look at before anything is built.
    - Question: priority?
    - **Jonathan:** I am not sure.  Please come up with 3 options.  [Next]

---

- **Two screens on one Pi** (TV + touchscreen controller). Add an optional second screen to event-tv.sh (X11, its own browser profile, touch tied to the small screen)? *Moderate; needs testing on your Pi.*
  - **Jonathan:** Done. This is fixed, it was my old script that was still running.  
  - **Claude (2026-12-12):** Good, the double window is marked fixed in the history. This question was a different one, though: do you still want **one Pi driving two screens** (the TV plus a small touchscreen running the controller)? If not, I'll drop it; if yes, which priority?

---

- **Dev sign-in emails.** The dev database now has SMTP settings, so signing in on a dev copy sends a real email instead of showing the code. Should dev always show the code and never send?
  - **Jonathan:** Dev doesn't need to send an email, that is already tested, and can wait for test to do any other email testing.
  - **Claude (2026-12-12):** Will do: in Development the site never sends the sign-in email and always shows the code on the page. Test and live are unchanged. *Tiny job*, ready to build when you say.
  - **Built 2026-12-13** (delfraisseapp, `PasswordlessSignInService` + `Login.razor`): on localhost the code is on the page; on the LAN address it is only in the server console, so other devices on the network can't read it.

---

- **Controller sections.** Show (screens + announcement) · Run sheet · Speaker (screen + timer) · Auto rotation · Settings (on-screen parts + test clock). Right grouping?
  - **Jonathan:** Those sound correct.  I think you already made this change.

---

- **Merge to main / live.** feature/event-data is on test.delfraisse.com. When it looks right there, merge to main and push to live?
  - **Jonathan:** Yes, we should have that option of import and export of an event, add it to the end of the requirements.
  - **Claude (2026-12-12):** Yes to merging. Event export/import is added to the end of §2 Planned features ("Event export / import"). Since dev, test and live each have their own database: **Export** downloads one event as a zip (details, schedule, speakers, sponsors, tiers, slides and their pictures); **Import** creates it as a new event on another site (new ids, its own slug, no screens or live state carried over). *Medium job.* Question: should import also be able to **update** an event that already exists there (e.g. push schedule changes from test to live), or only create a new copy?
  - **Jonathan:** That is a good question.  Perhaps we keep the seprate for now?  If there is another install of the website, and someone wants to share an event, they should be able to export and import.  And if there is any conflict, they need to change things.

---

- **GitHub Actions warning.** The deploy workflows use Node.js 20 actions (checkout@v4, setup-dotnet@v4), which GitHub is retiring. Bump them? *Tiny.*
  - **Jonathan:** [Now] Yes please.

---

- **Screen Types.** Lets talk about them. I am thinking this. Is there any others? Remeber, some times there might just be the main view as it is a very basic event.
  -- Main View (instead of stage) that would be on any room, would be inbetween speakers.
  -- Speaker Main View () - The before the presendation, so after the speaker puts in their computer for their demo, they can run this to show things about the event before the presendation starts. (And after for display of optional survey)
  -- Door View - Displays the rooms schedule and some sponsors as needed.
  -- Speaker Quick View (if they have a secondary monitor on their laptop and can quicly display a timmer or other information)
  -- Speaker Timmer view (the monitor that is just for times)
  -- General Display (both the lobby and lunch room ones, can be a registration display that also shows spnoosrs but say this is registration come).
  - **Claude (2026-12-12):** Good list. Most of these exist under other names, so this is mostly renaming plus three new pieces:

    | Your name | Today | Change |
    |---|---|---|
    | Main view | Main stage / Room screen | Rename only. A basic event with just this one screen already works. |
    | Speaker main view | Speaker screen (`/speaker`, no pairing): intro slides, Up next, "Please welcome…" | **New: an "after the talk" view** (feedback/survey QR, thank-you, next session). |
    | Door view | Room sign | Rename; add an optional sponsor strip. |
    | Speaker quick view | — | **New.** A small, no-pairing page for the laptop's second monitor: time left, the controller's messages ("Wrap up"), the next session. Basically the timer, sized for a laptop. |
    | Speaker timer view | Speaker timer | None. |
    | General display | Lobby and Lunch room (two kinds) | **Merge into one kind that follows the schedule:** a registration view during Registration sessions ("Registration is here", sponsors), lunch countdown during meals, now/next during talks, a "head back" nudge before the next session (on/off per screen, since a lobby next to the room may not need it). |

    Others worth considering:
    - **Directory view** (hallway, multi-room events): every room's now/next in one list. Also fixes the "lobby shows only one of the parallel talks" gap.
    - **Sponsor / expo view:** sponsors only, for a booth area. Could just be a General display setting.
    - **Livestream overlay** (much later): a lower-third with the speaker's name and title, for a recorded or streamed talk.

    Questions: OK to rename and merge as above? Is the "after the talk" view on the speaker screen what you meant by "after for display of optional survey"? Priority?

    - **Jonathan**: [Next +3], I also want to talk about a different type of controller, not all events are meetings/displays. Some might be a meeting with specific topics to cover.  There could be a bingo game, or trivia.  The pisbilities of having control of another screen live is endless.  Lets make sure we are making it flexable to be well flexable.

---

- [Later] - I would like to group this event code and put it in Central Portal as well.  We can use it for groups.

---

- **Running the event** There should be stages.  Like this, when the event is schedule/multiple day etc.
  -- IF the schedule time is not even close to being near, it should be like a prep/test/setup step, not on the first schedule, these are the built in ones.  
  -- As you know, it may not be very specifly on time, but I think we did something about that.
  - **Claude (2026-12-12):** Yes. Built-in **event phases** that every screen follows, set by the clock with an override on the controller:
    1. **Setup** (days before, until about 2 hours before the first session): each screen shows a setup card: its name, kind and room, "connected", the clock, and a test pattern option. Handy for placing and checking Pis. The timer already idles off the event day.
    2. **Doors open** (about 1 hour before the first session): welcome, registration, sponsors (today's "before the day" rotation).
    3. **Live** (first session to last): everything as now. Running late or early is handled by the run sheet (Start now, Talk finished, ±5, catch-up), so the screens follow what actually happens, not just the clock.
    4. **Wrap-up** (after the last session): thank you, sponsors, survey/feedback QR.
    5. **Over:** screens go quiet (today's "Event is over" switch), automatically some hours after the end.

    The controller shows the current phase with a **Hold in / Move to** override (e.g. stay in Setup for a rehearsal). The times (2 h, 1 h…) are per-event settings. *Medium job.*
    - **Multiple days** is the big piece: an event is one date today, with times per session. Multi-day means a date on each session, a day picker on the controller, and a run sheet per day. *Large job.* A workaround that already works: one event per day on the same TV address. Is multi-day needed for DevFest (it's one day), or later?
    - Question: priority for the phases?

    - **Jonathan** [Next +2] I feel this is important, so it can be done sooner than later.

---

- **Name, a product page, and a tools bar** (from the inbox, 2026-12-13). The event tool needs a name; list it under Tools or Projects; add a public page about it built from `eventscenarios.md`; once signed in, a bar under the main bar shows the tools/projects that person can use, on every page (instead of Events in the top bar).
  - **Claude (2026-12-13):** Good idea, and cheap except for the name. Four pieces:
    1. **Name (your call).** Some to react to: *Stagehand*, *Cue*, *Marquee*, *ShowRunner*, *Signpost*, *RoomCue*. Check the name isn't already a well-known product before settling.
    2. **Where it lives: Projects.** The site already has a Projects page and in-house project records, so it's one more entry; a separate Tools section would be a new page and table for one item. *Small.*
    3. **Product page** (public, e.g. `/projects/<name>`): what it is, screenshots, and the scenarios written for visitors. It shouldn't be `eventscenarios.md` as is: the status marks and "not built yet" notes are internal. Rewrite each scenario as two or three plain sentences. *Small.*
    4. **Tools bar** (signed in only): one shared bar in all three page layouts (site, admin, event), listing what this person can open: Event displays (if they organize an event or are an admin), Admin (admins). It hides when there's only one item. TV screens never show it. Check it on iPhone (it wraps or scrolls). *Small-to-medium.*
    - Questions: which name? Priority? The bar only helps once there's a second tool; until then it's one link. Is that OK, or wait until Central Portal / groups adds a second?
    - **Decided (2026-12-13, see `delfraisseapp/Docs/vision.md`):** the public name is **SignalHub** (internal names: EventHub for event data, SignalHub for screens; code names stay as they are). The product page goes on delfraisse.com, starting with the 7 scenarios in `eventscenarios.md` rewritten for visitors. The tools bar moves to Central Portal. The code gets **copied** to Central Portal later and removed here once that is live; event export/import is the way to move the data.
---

- **PTA movie night: switch the projector laptop from the screen to a Hulu movie** (from the inbox, 2026-12-13; Luxford PTA "Cookies & Cocoa Movie Night", Mon 2026-12-14, 4:30–6:30, The Polar Express). Can a signal from the controller close the display tab, or open the Hulu link full screen and play it?
  - **Claude (2026-12-13):** Not by remote, for now. A page in one tab can't switch to, close or control another tab. A page can't go full screen or start Hulu playing unless someone clicks on that laptop (browser rules, and Hulu's own player). For tomorrow: keep two tabs open, the display in tab 1 (F11) and the movie loaded and paused in tab 2. At showtime press **Ctrl+2**, **Space**, then **F** (Hulu's full screen), about 3 seconds. **Ctrl+1** goes back to the display afterwards. Setup steps and checks are in the chat answer.
    - **Possible feature (Later):** an "Open link" command. The controller sends a link, and the display shows a big "Start the movie" button, then opens the link in the same tab. It would still need one click on the laptop, and the screen goes offline until someone returns to it. Small, but the keyboard way already works.
    - New scenario: `eventscenarios.md` §8.
    - **From the night before (2026-12-13):**
      - **Fixed (delfraisseapp, not deployed yet):** Auto no longer shows the Schedule screen when the event has no schedule, or Sponsors when it has no sponsors. The controller marks them "Skipped" instead.
      - **Idea (Next):** slides need a *when*: "before / during", "at the end" or "always", plus an on/off switch, so an end-of-night slide can wait in place. With no schedule, "the end" needs either an end time on the event or a tap on the controller ("Wrap up now"). This ties into event phases (Wrap-up).

---

- **Look at the LuxfordPTA folder for concepts to use** (from the inbox, 2026-12-14).
  - **Claude (2026-12-14):** Yes, a lot carries over. Written up in [FromLuxfordPTA.md](FromLuxfordPTA.md). The headline: Luxford's "event controls" (one director control per event, plus add-ons) is the same model as "tools added to an event", so EventHub adopts it as an `EventTools` table. SignalHub picks up screen roles that come from the tool, per-screen text size, the walk-around check and templates with placeholders. The talent show (started in Luxford, not finished) is a natural first real tool (Luxford's next one is Mar 25, 2027).
    - Question: talent show first, or Bingo Night (Jan 20) as a smaller first tool?

---

- **A school's "today" screen** (asked 2026-12-16): a TV on a Pi that shows the date, whether it's an A or B day, today's events ("Spirit day: wear your class shirt", "Soccer, home, 4:00", "Band concert 6:30"), the school's announcements, and now and then other full-screen pages.
  - **Claude (2026-12-16):** Yes. It's a SignalHub screen with **no event**: a *School day board*, one more screen kind next to the General display (README: "A screen can also run with no event"). Most of it comes from things already planned; one piece is new (A/B days).
    - **The look:** the date and time large, the A/B day beside it as a badge, today's list below (time, what, where), and a strip of announcements along the bottom. Every few minutes it rotates to a full-screen slide, then comes back. One screen at 1920×1080, readable across a lobby.
    - **Where each part comes from:**
      - *Date and time:* the screen's own clock, as the DevFest displays do.
      - *A or B day:* **new.** Central Portal doesn't know school days yet. Recommendation: a **day pattern** per school year (an Operational Cycle): "A/B" (or "Day 1 to Day 6" for rotating blocks), the first day's letter, and the no-school days (holidays, teacher workdays), with a fix for one day ("Snow day: Thursday is now B"). Then every day works itself out. The same answer helps the website ("Today is an A day" on the home page) and Good to Know's A/B calendars.
      - *Today's events:* the Calendar's **Calendar dates** (LaunchFocus, website build steps 3 and 4: spirit days, games, concerts as dated posts) plus EventHub events, each with a **Show on screens** switch. Tagged School, PTA or District as on the website.
      - *Announcements:* posts of the Announcement kind, with a start and end date and the same switch.
      - *Full-screen pages:* SignalHub's slides and rotation (from MainPortal), plus "a page of our website" as a slide (the lunch menu, a Good to Know page, a flyer picture).
    - **Hardware:** the same Pi kiosk, paired once to the school's site (`{school site}/tv/lobby`), then left alone; the controller can push an urgent message over it.
    - **Order:** launch first. Then Calendar dates (already next in LaunchFocus), the day pattern, SignalHub's screens and pairing, and this board as its first screen kind without an event. It's a good first SignalHub use at a school, because it needs no one at a controller.
    - Questions: who keeps the A/B pattern, the school office or the PTA? (The site is the PTA's; school items are already tagged "School".) Is it A/B everywhere you'd use it, or are rotating block days (Day 1 to 6) needed too?
    - **Jonathan (2026-12-16):** it's like a fast-food restaurant's digital menu, usable anywhere in an organization. The school office would own the A/B days in theory, but the PTA's site shows all school information, so **both update it**. Today the A/B days are a PDF (Bayside's 2026-27 A/B calendar, a Google Drive file) and the district's closed days are another PDF (Virginia Beach City Public Schools' SY2026-27 calendar). How hard is reading those with .NET?
    - **Claude (2026-12-16), having read both files:**
      - **The A/B calendar PDF is easy to read reliably.** Real text (not a scan), one month per page: each day's number, its A/B letter and labels ("Staff Day", "Labor Day", "Begin Q2", "Progress Report (D24)"). The text comes out in reading order, so use **PdfPig** (free, Apache 2.0, .NET), which also gives each word's position: place each word in its grid cell. About a day, plus the review screen. The letters strictly alternate over school days and carry across breaks (checked Aug-Oct and Jan-Mar), a good check on the reading.
      - **The district PDF: read the legend, skip the grid.** The grid's meaning is only colors and circles, and its text is a jumble of numbers. The legend is plain sentences ("Labor Day: Sept. 4 and 7", "Winter Break: Dec. 21-31; Jan. 1", staff and flex days, Q1-Q4, first and last day, makeup days); pattern matching turns them into closed days with reasons. About half a day; a new year's wording may differ, so a person checks it.
      - **Never import blindly:** upload, see the days found as a calendar with anything odd flagged, fix, save. The two files check each other (district closed days should be the A/B file's school days with no letter). Keep the **rule** too (first day's letter plus closed days work out every day), so a snow day ("shift from Thursday") needs no new file. Reading any school's PDF later, whatever its layout, could use an AI model into the same review screen; not needed for one school.
      - **Who:** the day calendar belongs to the school's site; editing it is one action, given to an officer role and a "School office" role (the "Roles that can edit" pattern).
      - **Name it generally:** a *board* screen kind (digital signage) for anywhere in a group: the lobby's day board, a cafeteria menu, the front office, a gym schedule. The school day board is its first use.
    - **Built 2026-12-16:** the Calendar's **Schedule** (Menu & pages → Calendar → Schedule, `ScheduleDay`, md/LaunchFocus.md): a label per day (A/B for a school, "Game 1" for a league) or a day off; both PDFs read in, checked, reviewed and saved; the board reads "today" from `ScheduleService.TodayAsync`.
    - **Jonathan (2026-12-16):** the **SchoolCafe tool** (pulls the menus from SchoolCafe) can use SignalHub for a cafeteria display TV, and the main lobby board gets a **lunch box**, so people walking in see what's for lunch.
      - **Claude:** agreed. The board is a set of boxes, each fed by a source: date and A/B (school days), today's events, announcements, and "Today's lunch" from SchoolCafe once that tool exists. A tool offers a board box through a SiteEngine hook (like the planned calendar source), so SignalHub never names SchoolCafe (CLAUDE.md §6). A cafeteria TV is the same board with just the menu box, larger.

