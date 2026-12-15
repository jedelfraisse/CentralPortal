# DevFest Event Display — History

What was built and decided, moved out of `DevFestPresentation.md` on 2026-12-12 so that file holds only what's current or still to do. Newest log entries are at the end of the progress log.

## Starting point (2026-12-10): the career-day presentation system


**Builds cleanly** (`MainPortal`, .NET 9, 0 errors, 35 old warnings).

The existing presentation system was built for the career-day talk:

| File | What it does |
|---|---|
| `MainPortal/Components/Presentation/PresentationHub.cs` | SignalR hub at `/presentationhub`. Tracks sessions **in memory** (lost on app restart). Handles register, slide change, load/unload, ping/pong, font size and acknowledgments. |
| `PresentationSlides.razor` (`/presentation/slides`, `/careerday`) | The display. Generates a **random 4-char session code**, waits for a controller, then shows HTML slides. |
| `PresentationControl.razor` (`/presentation/control`, `/mycareerday`) | The controller. Lists sessions, loads the presentation, goes next/prev, previews slides and notes, pings, and sets font size. |
| `PresentationEditor.razor` (`/presentation/editor`) | A simple editor. |
| `SlidesInfo.cs` | The career-day slides are **hard-coded** as HTML strings. There is only one presentation ("Default Presentation"). |

Uncommitted: `System.Security.Cryptography.Xml 10.0.9` was added to MainPortal and SharedApi (likely a security-advisory bump), and about 10 loose `*.md` notes sit in the repo root.

### What carries over well
- The SignalR hub pattern, connection monitoring, acknowledgments and ping.
- Font-size control (useful for TVs of different sizes).
- Raspberry Pi Chromium fixes are already in (connection timeout, diagnostics).

### What does *not* fit a conference display
- **Random session code:** an unattended Pi can't tell anyone its code after a reboot. It needs a fixed display name (for example `/event/display/main`).
- **State lives only in the browser:** if the Pi reloads or loses Wi-Fi, it returns to "waiting for presentation" until someone reloads it from the controller. The server should hold the current state and push it again when the display reconnects.
- **Linear slides:** a conference day is not next/prev. It is a set of *modes* (welcome, up next, break, sponsors…) plus an idle rotation.
- **Hard-coded content:** speakers, schedule and sponsors should come from an editable data file.

## Built features (write-ups at the time)

### Original display plan (built as the main stage screen)
A full-screen view driven entirely by server state. Its modes:

1. **Welcome:** event name, logo, date, Wi-Fi info, hashtag.
2. **Up Next:** next speaker's photo, name, talk title, start time, and a countdown.
3. **Break / Lunch:** a countdown to the next session, with sponsors rotating underneath.
4. **Schedule:** the full day's agenda, with the current/next item highlighted automatically by the clock.
5. **Sponsors:** a rotating carousel by tier.
6. **Announcement:** a free-text message pushed live ("Raffle at 4:30 in Room A").
7. **Thank You / Closing.**
8. **Auto-rotate (idle):** cycles Up Next → Schedule → Sponsors on a timer when no one is driving it.

It also shows a persistent footer ticker (clock, event hashtag, Wi-Fi), and its connection drops are handled with silent auto-reconnect and a full page reload.

### Code of Conduct slide (suggested, then built)
- **Code of Conduct slide:** hrdevfest.org has a `/code-of-conduct` page. A slide with the short version, a QR code to the full page, and **how to report a problem** (a named contact or a text number) should sit in the lobby rotation and appear briefly during Welcome. Organizers will likely expect it.

### Speaker timer
**✅ Built 2026-12-10.** A TV approved as **Speaker timer** on the Screens page (same display address and pairing as the others) shows only the timer: black background, huge digits, the stage in words *and* color: green "Time left", yellow "Wrap up" (5 min), red "Wrap up now" (2 min), and red flashing "Time's up · overtime" counting up (`+01:23`). The thresholds are set on the controller. Shows the session title, "Ends at 10:45", a progress bar and the clock. Between sessions: "Next · 11:00" with a countdown. Messages from the controller ("Wrap up", "5 more minutes", "Take questions", "Repeat the question", "Mic, please", "Slow down", or custom) appear as a yellow bar across the top until cleared.
- **Auto:** counts down to the end of the session on now, from the run sheet (a session started on the run sheet wins, so overtime shows; otherwise the one on by the clock, skipping breaks and meals). ±1 min changes the session's end, and the schedule re-flows.
- **Manual:** length 5/10/15/20/30/45 or any minutes; Start, Pause/Resume, Reset, ±1 min.
- The server owns the time (Blazor Server renders it), so a Pi with a wrong clock still shows the right countdown.
- Controller: a "Speaker timer" card with a live preview. Screens page: a preview of the timer kind. State is in `LiveStates` (migration `AddSpeakerTimer`, with defaults of 20 min / 5 / 2).

*Original plan:*
A second TV or monitor facing the stage, on another Pi or any browser. It shows the speaker how much time is left. It is entirely optional: if no one opens the page, nothing changes.

- **Display:** a huge countdown `MM:SS` that fills the screen, with the session title and the end time shown small.
- **Color stages** (thresholds are adjustable):
  - **Green:** normal.
  - **Yellow:** 5 minutes or less left.
  - **Red:** 2 minutes or less left.
  - **Overtime:** red flashing, counting *up* (`+01:23`).
- **Message to speaker:** the controller can flash a short text ("Wrap up," "Take questions," "5 more min," or custom).
- **Optional:** a thin progress bar and the current clock time.

**Two ways to run it:**
1. **Auto:** the timer duration comes from the current session's start and end times in the schedule. It starts when the controller marks the session as "Now."
2. **Manual:** the controller enters a duration (for example 20 minutes) and presses start/pause/resume/reset, or +1 / −1 minute. This works without any schedule data, so it can also be used standalone.

**How the time stays accurate:** the server owns the timer. It stores `EndsAtUtc` (or `RemainingWhenPaused`) and broadcasts it, and every screen counts down locally from that value. A refresh or reconnect therefore never loses time. Each display also measures its clock offset from the server when it connects, because a Pi's clock can drift, especially if it has no network time sync.

**Optional:** the main audience display can show a small "ends in 4:12" indicator during talks. Off by default.

### Screen kinds, first version (step 3)
**✅ Built 2026-12-10 (step 3), first version.** A screen's kind is picked when it's approved (and can be changed) on the Screens page:
- **Main stage** follows the controller, as before.
- **Lobby** runs on its own: during a talk it rotates *Now & next* (the talk on stage with time left; the next talk, skipping breaks, with "after a break"; the three after that), the schedule, sponsors and welcome. Between talks: break countdown, up next, schedule, sponsors. Before the day: welcome/schedule/sponsors; after: thank you.
- **Lunch room**: during a meal or break, "Lunch until 1:00 PM" with a countdown, the meal's sponsor ("Provided by …", from the session's sponsor), and the next talk. **10 minutes before** the next session it switches to "Please head back to the main stage" with a countdown; in the **last 2 minutes** the whole screen turns red and says "Starting soon" (text, not just color). The rest of the day it shows lobby content.
- **Announcements reach every screen**; the other controller buttons drive main stage screens only (the controller says so).
- The Screens page shows a live preview of each kind with how many screens use it.
- Not yet: named profiles ("Lunch room B"), per-profile rotation and switches, the "standby" option outside meals, and a per-event nudge time (fixed at 10 / 2 minutes for now). Those come with custom slides (step 5).

### Controller: STAGED → LIVE, Auto rotation, run sheet
**✅ Built 2026-12-10 (step 2), as a STAGED → LIVE switcher** (Jonathan's idea, like a TV studio's preview/program):
- Two miniatures side by side (stacked on a phone): **STAGED** (yellow) is what's next, **LIVE** (red) is what every screen shows now. They're the real screen rendered small (`DisplayStage`, sized in `cqw`), not a picture of it.
- Mode buttons, Announcement ("Stage it") and **Next session / Previous / Follow the clock** change STAGED only. **GO LIVE** sends it to every screen; **Revert** discards it. A red dot marks the mode that's live.
- **Instant** switch: skip staging, so taps go live at once (GO LIVE is disabled).
- STAGED is per controller; LIVE is shared. If you have nothing staged, STAGED follows LIVE when another controller changes it.
- These apply at once, not staged: footer/clock/sponsor-strip switches, rotation speed, running late (±5 min, which edits the schedule) and the test clock.
- On a phone, the GO LIVE bar sticks to the bottom of the screen.

**✅ Built 2026-12-10: Auto rotation you can see and edit** (Jonathan's design):
- Auto rotates through a **list of screens for each part of the day**: before the day, breaks/meals/gaps, during a talk, welcome and other sessions, closing, after the day. The defaults are the old fixed rotations, e.g. between talks: 1 Break → 2 Up next → 3 Schedule → 4 Sponsors → 5 Announcement.
- The mode buttons show each screen's **number** in the current list; the one on screen now is **circled** (and the button ringed). A status line says "showing ② Break · next in 13 s: Up next", or that Auto isn't live and what the main stage is holding on.
- The **Auto rotation** card edits a list: pick the part of the day (the current one says "(now)"), set **seconds per screen**, move up/down, remove, add, or reset to the default. Changes apply at once, like the switches. Saved in `LiveStates.AutoRotationJson` (migration `AddAutoRotation`).
- A screen with nothing to show is **skipped** (shown struck through): Up next after the last talk, Announcement when none is in the rotation.
- **Announcements** now have two ways: **Stage it** takes over every screen until cleared (as before); **Add to rotation** makes it one of the Auto slides (main stage, and lobby/lunch rotations too).
- Timing is worked out from the wall clock, so every screen switches at the same moment.
- Lobby and lunch rooms still use their built-in rotations with one slide length ("Lobby & lunch screens: change slide every"); their own editable lists come with named profiles (step 5).

**✅ Built 2026-12-10: the run sheet** (`RunSheetService`, migration `AddRunSheet`). How it works:
- Each session shows its status (Past / Done / On now / Next / Later / Cancelled), the expected time with drift (`+5`), a length change, the plan when it differs, and the actual start/end. A badge says "On time" / "N min late" / "N min early", measured at the next talk. Late breaks that end on time don't count.
- **Talk finished** (or Finished) records the actual end and puts the main stage back on Auto, unpinned. **Start now** runs any session next, even out of order: whatever is on now ends, and the skipped sessions move to after it. **−5/+5** changes one session's length. **✕** cancels a session (it disappears from the screens) and **Restore** brings it back. **Running late ±5** moves the current session's end, or the next session's start. **Reset to plan** undoes the day (for rehearsals).
- **Re-flow rule:** sessions still to come follow the one on now back to back, keeping their lengths and never starting before their floor. A delay pushes through back-to-back sessions and is soaked up by gaps; shortening, cancelling or finishing early pulls things back, but never earlier than planned.
- **Catch up:** when late, it suggests cuts (breaks before the late talk first, down to 5 min; then later breaks; meals down to 30 min; up to 5 min per talk, down to 10) with one **Apply these** button.
- **Jonathan's rules (2026-12-10):** a session **started early lasts until the next session's planned start**, so the day is back on schedule (no gap); one that runs **late pushes everything after it**. Any line can be put back: the pencil edits a session's times (a "Use planned" button fills in the original), and ↺ puts one line back to its plan, clearing started/finished. **Undo** reverses the last change (up to 20, kept in memory), and **Reset day to plan** is a button at the top, with a confirm step.
- "Still to come only" is on by default, so the list stays short on a phone. The old Previous/Next/Follow the clock pin is still there below it, for pointing the screens without changing any times.

**Original request (Jonathan, 2026-12-10): a live run sheet under "Schedule" on the controller.**
The ±5 min buttons work, but they rewrite the times, so you lose sight of the plan. The run sheet shows the real day next to the plan:
- One row per session: **planned** start–end, **now expected** start–end, and **actual** start/end. Actual times are stamped when a session goes live (GO LIVE or the clock) and when the next one replaces it.
- Status on each row (done / now / next / later) and the drift so far ("+7 min late"). The current row is highlighted and the list scrolls to it.
- Tap a row to stage it (pin + GO LIVE), so you don't have to click Next several times.
- **Out of order:** a "Still to come" list shows every session that hasn't run yet, wherever it sits in the plan (a speaker who was stuck in traffic, a swapped slot). Pick any of them as next. The schedule then re-flows: that session moves into the next slot, everything after it shifts to fit, and the screens and the speaker timer follow. Sessions that were skipped stay in "Still to come" until they run or are marked cancelled.
- **Change one session's length** (−5/+5 on that row). Everything after it moves, so a short next talk or a shorter break absorbs the delay.
- **Catch up**: the controller suggests where to make up the time (shorten the next break first, then each talk by a little) and you accept or ignore the suggestion. Speakers aren't shortened without a tap.
- Data: `PlannedStart`/`PlannedEnd` (copied from the schedule when the day starts, or on the first change) plus `ActualStartUtc`/`ActualEndUtc` on `EventSession`. Start/End stay the "now expected" times that the screens and the speaker timer use.
- Fits on a phone: the planned and actual columns fold under the title.

- **Timer panel:** start/pause/reset/±1 min, a manual duration field, quick message buttons, and a preview of what the speaker sees.
- One-tap mode buttons, with a live preview of what the screen shows.
- "Advance to next speaker," which moves the "current" pointer along the schedule.
- Delay/adjust: shift the rest of the schedule by ±5 minutes when things run late.
- Announcement box with a send button.
- Display status for each Pi: online, last seen, ping, font size.
- More than one controller can be connected at once, and all of them stay in sync.

### Data: stored in the database (decided 2026-12-10, not a JSON file)
*(Superseded: SharedApi was removed on 2026-12-10. MainPortal's own `AppDbContext` now holds everything.)*

Proposed tables (reusable for future events, not just DevFest):
- `Events`: Id, Slug (`hrdevfest-2027`), Name, Tagline, Date, Venue, Address, WifiInfo, Hashtag, LogoUrl, TimeZone
- `EventSessions` (schedule items): Id, EventId, StartTime, EndTime, Type (Talk/Keynote/Break/Lunch/Other), Title, Description, SortOrder
- `EventSpeakers`: Id, EventId, Name, Title/Company, Bio, PhotoUrl; joined to sessions through `EventSessionSpeakers` (a session can have more than one speaker)
- `EventSponsors`: Id, EventId, Name, Tier, TierSortOrder, LogoUrl, WebsiteUrl, SortOrder
- `EventDisplayStates` (optional): current mode, current session, announcement text, schedule offset in minutes, and timer state (mode Auto/Manual, `EndsAtUtc`, `RemainingWhenPaused`, `IsRunning`, speaker message). Saving this means a server restart mid-event resumes exactly where it was.
- `Events` also gets timer thresholds: `TimerWarnMinutes` (default 5) and `TimerCriticalMinutes` (default 2).

Images: uploaded or copied into `wwwroot/images/events/{slug}/`, with only the URL stored in the database.

This also needs an **admin editor page** (`/event/admin`, behind the existing login) to add and edit speakers, sessions and sponsors, because there is no file to edit by hand.

**Runtime:** the hub loads the event into memory when it starts or when the controller presses "reload," so the Pi never waits on a database query. If the database or API goes down mid-event, the display keeps running from that copy.

**Decided:** the event tables go in MainPortal's **`AppDbContext`**, in an `events` schema. Migrations live in `MainPortal/Data/Migrations`, and the connection string is `ConnectionStrings:DefaultConnection`.

**✅ Built 2026-12-10 (step 1)**, migration `AddEventContent`:
| Table (`events.`) | What it holds |
|---|---|
| `Events` | Name, unique slug, tagline, date, time zone, venue and address, Wi-Fi, hashtag, website, logo, timer warn/critical minutes, `IsDemo` |
| `Sessions` | Start and end time (`TimeOnly`), type (Registration, Welcome, Talk, ShortTalk, Keynote, Break, Meal, Closing, Other), title, description, room, optional "presented by" sponsor |
| `Speakers` | Name, job title, company, bio, photo, links (stored as JSON). Initials are shown when there's no photo |
| `SessionSpeakers` | Many-to-many with an order, for talks with more than one presenter |
| `SponsorTiers` / `Sponsors` | Tiers are per-event data (name, order, logo size). Sponsors have a tier, logo, website and order |

- Code: `MainPortal/Events/` (`EventModels.cs`, `EventService.cs`, `SampleEventFactory.cs`, `ImageUploadService.cs`).
- Admin UI: `/event/admin` (event list, new event, **Create sample day**) and `/event/admin/{id}`, with tabs for Details, Schedule, Speakers and Sponsors. Access uses the `EventOrganizer` policy (Admin or EventOrganizer role). There's an "Event Displays" link in the admin sidebar.
- The Schedule tab has an inline editor and a speaker picker (click order = listed order). It also offers "presented by" sponsor, **Fill end times from next start**, **Running late? shift from HH:MM by N min, earlier or later**, and a schedule check that lists overlaps, gaps, end-before-start and talks without a speaker.
- Uploads (logo, speaker photos, sponsor logos) are PNG, JPG, WebP or GIF, at most 5 MB. The real file type is checked; SVG is not allowed. Files go to `wwwroot/uploads/events/{eventId}/`, which is gitignored, so DevFest assets stay out of git. You can paste a URL instead.
- Deleting a tier that still has sponsors is refused. Deleting a sponsor clears any "presented by" that uses it. Deleting a speaker removes them from their sessions.
- The sample day (`hrdevfest-demo`, `IsDemo`) has 16 sessions on the 2026 timing, 9 fictional speakers (including a two-presenter, sponsor-presented short talk), 5 tiers and 7 fictional sponsors. No real names or logos.

### Old Raspberry Pi notes (before Pi/event-tv.sh)
**Jonathan's existing Pi (found 2026-12-10):** it already autostarts Chromium in kiosk mode. **HDMI 1** opens `delfraisse.com/presentation/slides`. If **HDMI 2** is connected, it opens `delfraisse.com/presentation/control` there (planned for a touch screen on the second Pi). This maps directly onto the new system: HDMI 1 → a display profile URL (`/event/display/{screen}`), HDMI 2 → the controller (`/event/control`), which works well on a touch screen. Now that those pages exist, change the two URLs in the script: **HDMI 1 → `https://delfraisse.com/tv/{event-slug}`** (approve it once on the Screens page), **HDMI 2 → `https://delfraisse.com/event/control/{event-id}`** (sign in once; the cookie lasts 30 days). For LAN testing, point them at `https://devtest.delfraisse.com:448/...`.
- Chromium flags: `--kiosk --noerrdialogs --disable-infobars --incognito` (plus autostart).
- Disable screen blanking.
- Auto-reload/watchdog when the connection is lost for too long.

### Local database and dev email (as of 2026-12-10)
- Server `localhost\sql2025` (SQL Server 2025 Developer). Database **`DelfraisseCom`**, currently **empty** (checked 2026-12-10).
- MainPortal `appsettings.Development.json` (gitignored): `ConnectionStrings:EventsConnection = Server=localhost\sql2025;Database=DelfraisseCom;Trusted_Connection=True;TrustServerCertificate=True`
- SharedApi is gone (2026-12-10). The empty `delfraisseSharedApi` database on `sql2025` is no longer used and can be dropped.
- Dev email goes to smtp4dev at `[2a09:8280:1::163:770f:0]:2525`: no username, `UseSsl: false`, from `noreply@delfraisse.com`. On 2026-12-10 the TCP connection opened, but the server never sent its SMTP greeting (MailKit read timeout). It's probably asleep, or the port isn't routed to it. The dev login page shows the code when that happens.

### Authentication: email-code sign-in and SharedApi removal
**Controller and admin:** email + one-time code (passwordless), with a long-lived cookie (around 30 days, sliding) so organizers aren't asked to log in again during the event. Only emails on an allow list (an event organizer/admin role) get in.

**TV/Pi displays never log in:**
1. A display opens `/event/display/{screen}`, generates a random device ID (saved in browser `localStorage`) and registers as **Pending**. It shows "Waiting for approval — code `K7QF`."
2. The controller sees the pending device, with its code, screen name and IP. It **approves** the device (assigning it a role: Audience or Speaker Timer) or **rejects** it.
3. The approval is stored in the database (`EventDisplayDevices`: DeviceId, Name, Role, Status, ApprovedBy, LastSeen), so a rebooted Pi reconnects automatically. The controller can revoke a device at any time.
4. Unapproved devices receive no event state at all.

### Current state (as of 2026-12-10)
- **MainPortal:** Microsoft Identity (Entra OIDC, `AddMicrosoftIdentityWebApp`). Users are auto-provisioned in SharedApi through `OnTokenValidated`. Roles come from SharedApi via `UserRolesClaimsTransformer`.
- **SharedApi:** Entra JWT bearer, plus a header fallback (`X-User-ExternalId/Email/Roles`) used by MainPortal.
- **⚠️ Security hole (pre-existing):** `BaseApiController.GetUserPrincipal()` trusts the `X-User-*` headers, **including `X-User-Roles`**, from *any* caller. Anyone who can reach the API can send `X-User-Roles: Admin`. This must be fixed with any auth change, for example by having MainPortal sign the headers or send a shared secret, or by having SharedApi accept only a token MainPortal issues.
- Users are keyed by `ExternalId` (the Entra `oid`). Because the new database is empty, **no user data needs migrating**.

### Effort to replace Microsoft Identity with email-code login
| Piece | Work | Size |
|---|---|---|
| Cookie auth (30-day sliding) replacing OIDC | `Program.cs` swap; remove `Microsoft.Identity.Web*` packages, `AddMicrosoftIdentityUI`, consent handler | S |
| Login flow | `/login`: enter email, then enter the 6-digit code (or a magic link). `/logout` | S–M |
| Codes table | hashed code, expiry (10 min), attempt count, single-use; rate limit by email and IP | S |
| Email sending | SMTP / SendGrid / ACS. **Reuse whatever your other passwordless app uses** | S |
| User provisioning and roles | replace `OnTokenValidated` with "on first verified login"; `ExternalId` becomes our own user GUID | S |
| `SharedApiProvisioningService` | currently calls `ITokenAcquisition`; switch to the new MainPortal-to-SharedApi trust | S |
| SharedApi trust fix | replace Entra JWT plus trusted headers with a shared-secret or signed token from MainPortal | M |
| Cleanup and testing | Login.razor, Profile, admin layouts, the `AzureAd` config sections | S |

**Overall: a moderate job, roughly 1–2 focused sessions.** Most of it is mechanical, and the empty database removes the hardest part (migrating existing users). If the code from your other app can be copied over, it's at the lower end.

**Order:** build the new email-code login *first*, as the site-wide replacement, then the event controller uses it. Building a temporary event-only login and replacing it later would mean doing the work twice.

### ✅ Built 2026-12-10: email-code sign-in (Microsoft Identity removed from MainPortal)
Modeled on CentralPortal-Web's passwordless login and `/email-repair`.

| Piece | Where |
|---|---|
| Database (`portal` schema: `Users`, `UserRoles`, `SiteSettings`, `__EFMigrationsHistory`) | `MainPortal/Data/AppDbContext.cs`, migrations in `MainPortal/Data/Migrations` |
| Codes: 6 digits, 15 min, single use, **5 wrong tries kills the code**, 30 s resend delay, in memory | `MainPortal/Auth/LoginCodeStore.cs` |
| Send code / verify / create account on first sign-in / bootstrap admins from config | `MainPortal/Auth/PasswordlessSignInService.cs` |
| Cookie `delfraisse.auth`: 30 days, sliding, persistent | `Program.cs` |
| Re-checks the cookie against the database every 5 min (disabled user or "sign out everywhere" ends the session; role changes apply) | `MainPortal/Auth/CookieValidator.cs` |
| SMTP via MailKit. Host/port/user/from come from appsettings `Email`; **the password lives only in the database, encrypted** | `Auth/SmtpMailSender.cs`, `Auth/SmtpPasswordStore.cs` |
| `/login`, `/email-repair` (hidden, noindex, 5-try lock), `/access-denied`, `/auth/complete`, `/logout` | `Components/Account/*`, `Program.cs` |
| `/admin/site-users`: grant Admin / EventOrganizer, disable, sign out everywhere | `Components/Pages/Admin/SiteUsers.razor` |
| **All `/admin/*` pages now require Admin.** Previously most had no `[Authorize]` | `Components/Pages/Admin/_Imports.razor` |
| Data Protection keys persisted to `DataProtection-Keys/` (gitignored), so cookies and the SMTP password survive restarts | `Program.cs` (`DataProtection:KeysPath` overrides the location) |

**Dev convenience:** in Development on localhost, if email fails, the login page shows the code on screen, as CentralPortal does.

**Tested (headless browser):**
- The admin email signed in, landed on `/admin/site-users`, and got a 30-day cookie.
- A plain user signed in but got "Not allowed" at `/admin`.
- Anonymous visitors to `/admin/*` are sent to `/login`.
- A wrong code returns to login.
- A return URL pointing at `//evil.com` is ignored.

**Config:**
- `ConnectionStrings:DefaultConnection`
- `Auth:AdminEmails` (array), `Auth:CookieDays`
- `Email:Host/Port/UseSsl/Username/FromAddress/FromName`

**Unlock email repair:** `UPDATE portal.SiteSettings SET Value='0' WHERE [Key]='Email.RepairFailedAttempts';`

**Production checklist:**
- Add the same config to `appsettings.Production.json`. Remove the old `AzureAd` section.
- Make sure the IIS app pool can write `DataProtection-Keys/`, or set `DataProtection:KeysPath`.
- Run migrations: `dotnet ef database update --project MainPortal.csproj --startup-project MainPortal.csproj`.
- Visit `/email-repair` once to store the SMTP password.

**Known leftovers:**
- The code travels in the `/auth/complete` query string, so it appears in request logs (single-use and already consumed, so low risk). It could become a form POST later.
- The old admin pages (Users, Roles, Memberships, API status) and the project pages still call SharedApi; see the SharedApi decision.

### ✅ Done 2026-12-10: SharedApi removed
Jonathan: "SharedApi was for sub-sites sharing a central DB; it didn't work out like that. OK to kill it."

**Deleted:**
- `SharedApi/`, `Portal/Application`, `Portal/Domain`, and their solution entries.
- The SharedApi line in the Aspire AppHost, and the API step in `publish-local.bat`.
- The admin pages Users, Roles, Memberships, API Status, API Endpoints and API Connections. `/admin/site-users` replaces them.
- `ApiStatusService`, `ExternalProjectClient`, `MembershipTierService`, `ApiHelper` and the `Adapters/` folder.

**Moved:**
- The project showcase is now `MainPortal/Showcase/` (`InHouseProject`, `ExternalProject`, `IProjectService` → `ProjectService`), stored in `portal.InHouseProjects` and `portal.ExternalProjects`.
- Status and access type are stored as text.
- Admins see hidden projects; the public pages show visible ones only.

**Fixed along the way:**
- Home, `/projects` and the admin project list read the user via `HttpContextAccessor`, which is null inside interactive circuits. They now use the auth state.
- "Add Project" now saves directly.
- The admin dashboard shows signed-in users, external projects and a database health check, instead of SharedApi status.

**No data was migrated.** The old `delfraisseSharedApi` database on `sql2025` was empty. ⚠️ If production has projects in the hosted SharedApi database, export them before switching production over, or re-enter them in `/admin/projects`.

**Production:** `appsettings.Production.json` still has the `AzureAd` (including a client secret) and `SharedApi` sections. Remove them and add `ConnectionStrings`, `Auth` and `Email`. Delete the old Entra app registration, or at least its secret, since nothing uses it now. Retire `api.delfraisse.com`.

**Leftover:** `MainPortal/Delfraissecom.Web.csproj` is an old .NET 8 project file sitting next to `MainPortal.csproj`. It isn't in the solution, and it's why `dotnet` commands in that folder need the project named explicitly. It's a candidate for deletion.

## Answered questions
- [x] Event name and date: see section 3. Placeholder speakers fill the empty slots for now.
- [x] Screens: main stage/audience + **lobby** + **lunch room(s)** + optional speaker timer. Each one is a display profile (§2, "Layout and content control").
- [x] Controller login: email code with a long-lived cookie. TVs are approved by the controller (section 4b).
- [x] Passwordless code: ported from CentralPortal-Web (MailKit + `/email-repair`).
- [x] Replace Microsoft Identity site-wide: done 2026-12-10.
- [x] Dev SMTP: smtp4dev, see §4a. **Production** SMTP is still to be decided.
- [x] Remove SharedApi: done 2026-12-10, before DevFest work.
- [x] Branding: use the hrdevfest.org theme (section 4).

## Progress log
- 2026-12-10: Reviewed existing code and wrote the plan. Pulled the event facts and theme tokens from hrdevfest.org.
- 2026-12-10: Decided content comes from the database, not a JSON file. (Built as an `events` schema in `AppDbContext`; see §2 "Data".)
- 2026-12-10: Added the optional speaker countdown / confidence monitor screen (`/event/timer/{screen}`), with auto and manual modes.
- 2026-12-10: Auth plan: email-code login plus controller-approved displays. Dev database is `localhost\sql2025` / `DelfraisseCom` (empty). Found the SharedApi header-trust hole.
- 2026-12-10: Replaced Microsoft Identity with email-code sign-in (see §4b "Built"). `AppDbContext` uses the `portal` schema, so the earlier "EventDbContext" becomes this same context with an `events` schema. Tested end to end.
- 2026-12-10: Removed SharedApi and Portal.Application/Domain. Projects now live in MainPortal's database. Dev email points at smtp4dev. Added an outline for a future "How This Screen Works" talk (now §8; not part of DevFest).
- 2026-12-10: Show-runner layout and content control: items 1–6 in, free-form designer out. Lobby and lunch room display profiles added, with schedule-aware switching and a "head back" nudge.
- 2026-12-10: Used the 2026 schedule as the template (§3a): session types, end time auto-filled from the next start, multi-speaker sessions, initials fallback, per-event sponsor tiers, meals (breakfast too) handled by the lunch profile.
- 2026-12-10: Added the organizer demo plan (§7): sample day from the 2026 template, a screen wall, time travel, a phone demo link, reset, and a build order that reaches the demo early. The future talk moved to §8.
- 2026-12-10: Context: Jonathan isn't on the DevFest team yet. The demo is a pitch (unlisted, framed as a concept, DevFest assets kept out of git, placeholder speakers in any link left behind). §8 becomes a DevFest talk if they ask him to speak.
- 2026-12-10: `dev-lan.bat` + `dev-lan-cert.ps1`: hot-reload dev server over HTTPS on LAN port 448 using the mkcert CA, plus one-time Pi trust steps.
- 2026-12-10: Suggested small additions: Code of Conduct slide, talk feedback QR, emergency override, readability (timer not color-only), run-of-show printout, screen health.
- 2026-12-10: Added the "Who's hiring" board: company opt-in listings with a careers QR, organizer approval, an optional self-serve form, a `Hiring` block and a lobby/lunch slide, plus fake companies for the demo.
- 2026-12-10: Recorded the exact 2027 ticket survey questions and options. Dietary, allergy, ADA and "anything we can do" questions are excluded from import and display.
- 2026-12-10: **Step 1 built** (branch `feature/event-data`): `events` schema tables, `EventService`, image uploads, admin editor at `/event/admin`, and the sample day. Tested with Playwright: anonymous users are redirected to login; sample day created (16 sessions, 9 speakers, 5 tiers, 7 sponsors); details save; session edit with an added speaker; end-before-start rejected; shift later by 10 min shows a warning and shift back clears it; speaker with a link added; non-empty tier delete refused; event delete. No page errors. The dev DB holds one clean sample day.
- 2026-12-10: Event area split from site admin. New `EventLayout`, with an **Events** link in the top bar for Admins and EventOrganizers; **Admin** stays admin-only. Per-event organizer assignment (`events.EventOrganizers`, migration `AddEventOrganizers`): **Admins** see every event and create, delete and assign them. **EventOrganizers** see and edit only events they're assigned to (others answer "not found"). Adding someone by email on the Details tab creates their account if needed and gives them the EventOrganizer role. Production email: `noreply@delfraisse.com` via `delfraisse.com:465` (SSL); the password is set through `/email-repair`, once per environment. Tested both roles with Playwright.
- 2026-12-10: The event area's header and content now match the site's content width (`container`) and clear the fixed navbar. Checked every event admin page at iPhone size: no sideways scrolling. On phones the schedule moves the type under the title, buttons stack, and the tabs form a 2×2 grid. Recorded mobile support as a standing requirement (top of §2).
- 2026-12-10: Planned speaker self-service for later (§2): import from Sessionize's read-only API if DevFest uses it, otherwise speakers edit their own profile in our app with organizer approval and a freeze date. Also: CSS now has fingerprinted URLs (`MapStaticAssets` + `@Assets[...]`), so no stale `app.css` after deploys.
- 2026-12-10: **Step 2 built** (main stage display, controller, screens):
  - `/event/display/{slug}` is the TV page. It shows a pairing code until approved, then the live modes: Auto, Welcome, Up next, Now, Break countdown, Schedule, Sponsors, Announcement and Thank you, plus the sponsor strip and footer.
  - `/event/control/{id}` is the STAGED → GO LIVE controller, with a test clock.
  - `/event/screens/{id}` is where screens are approved and watched. Pending screens show with their codes; you approve, reject, rename or set a profile. It shows online/offline, ping, resolution and last seen, and has Identify, Reload, Revoke and Remove. Lobby/Lunch/Timer profiles show as "(coming)".
  - New tables: `events.LiveStates` and `events.DisplayDevices` (migration `AddEventLive`). `EventLiveService` is a singleton that pushes changes over Blazor's own connection. Screens send a heartbeat every 10 s and reload themselves when the server answers `/event/ping` again after a drop. Unapproved screens get no event data. Pending screens are capped at 20 and expire after 24 h.
  - CSS is fingerprinted (`@Assets`).
  - Tested end to end with Playwright, including on iPhone size.
- 2026-12-10: Found the existing Pi kiosk script (HDMI 1 → slides, HDMI 2 → control). See §2 "Raspberry Pi setup".
- 2026-12-10: Added attendee survey results (counts only): CSV import from Humanitix, PII never stored, small-group suppression (<5), the sensitive question hidden by default, a `Survey result` block, and sample data for the demo. Custom slides in Markdown/simple HTML (sanitized) built from blocks, including live speaker and schedule blocks.

---
- 2026-12-10: The "Thanks to" sponsor strip scrolls (a seamless loop, faded edges) only when the names don't fit. The Sponsors slide lays tiers out in balanced columns (count from the number of sponsors); big tiers may continue into the next column, and `event-fit.js` shrinks logos until everything fits (tested with the demo's 7 and a simulated 30). Planned the controller's **live run sheet** (planned vs expected vs actual times, per-session length changes, catch-up suggestions).
- 2026-12-10: **Step 3 built:** lobby and lunch room screens (§2 "Layout and content control", the ✅ note). Tested with the test clock: 10:20 lobby/lunch show Now & next; 12:20 lunch countdown; 12:52 head-back nudge; 12:59 red "Starting soon"; 13:20 back to lobby content; an announcement shows on all three kinds; the Screens page fits an iPhone. Jonathan added: the run sheet must show sessions that haven't run yet so one can be picked out of order, re-flowing the schedule.
- 2026-12-10: Added the **social wall** idea (TagzApp-style hashtag posts from Bluesky/Mastodon, X only if paid for, manual posts; moderation queue on the controller; wall view, block and spotlight).
- 2026-12-10: **Auto rotation made visible and editable** (§2 Controller): a numbered list per part of the day, the current one circled, seconds per screen, reorder/add/remove/reset; announcements can join the rotation instead of taking over. Recorded that the speaker takes over the main screen during talks. Tested: numbers and circle match the LIVE preview over 8 checks, edits apply at once, skipped screens marked, "holding on Schedule" message, iPhone width OK.
- 2026-12-10: **Run sheet built** (§2 Controller). Tested with the test clock at 10:40: +5 on the running talk pushed back-to-back sessions (5 min late); the catch-up suggestion (shorten the break 5 min) put the day back on time; Start now on an 11:15 talk ended the running talk and moved the skipped short talk after it; Talk finished pulled the break back to its planned 10:45; cancelling kept lunch at 12:00; Reset to plan restored every time exactly; iPhone width OK. Found and fixed during testing: TimeOnly subtraction wraps past midnight (use `RunSheetService.Diff`), and Start now must also end a talk that was only on by the clock. Tests now sign in as a throwaway admin (`Auth__AdminEmails__9` on the test copy), deleted afterwards.
- 2026-12-10: Organizers card (event Details tab) now shows whether each organizer has **signed in yet** ("Never signed in" badge; adding someone creates the account but sends no email), their **last sign-in**, when they were **added**, and whether they **already had an account** (exact times on hover, in the event's time zone). `LastLoginUtc` only changes at sign-in, and sign-in lasts a while, so an active organizer can show an older date; a "last active" time would need tracking on each visit.

- 2026-12-10: **Speaker timer built** (step 4 done), plus run sheet changes from Jonathan's testing: an early start stretches to the next planned start, Undo, per-line ↺ back to plan, a pencil to edit times, and a visible Reset day. **Testing lesson:** an e2e run on the shared dev database changed Jonathan's live run-sheet test (his server and the test copy share the DB). It was restored exactly from a backup. Tests now **create their own temporary sample event**, sign in as a throwaway admin, and delete both afterwards; they never touch `hrdevfest-demo`.
- 2026-12-10: Welcome (and Closing, Other) count as sessions for **"Up next"** too (Jonathan: the welcome is someone talking: schedule, sponsors...). "Next" now means the next session that isn't a break or meal; before, Up next skipped the 8:45 welcome and announced the 9:00 talk. It was already a session for the timer, run sheet, Now on stage and the schedule. During the welcome, the main stage uses the "Welcome and other sessions" rotation list (default: Welcome → Now on stage); the host's walk-through is easiest with the controller's Schedule / Sponsors buttons (Instant on).

- 2026-12-10: **Schedule slide shows the whole day in two columns** (Jonathan noticed it was cut off: it used to show an 11-row window that followed the day, with nothing saying there was more). Up to 11 sessions use one column; up to 22 use two columns, left column first. A longer day shows a 20-row two-column window that follows the day, with "↑ N earlier" / "↓ N more later" lines. Tested with 16 and 26 sessions at TV size and on the iPhone controller, with no overflow.

- 2026-12-10: **Session types explained in the editor.** Under the Type picker, a line now says what the chosen type does on the screens. Keynote and Short talk currently work exactly like Talk; only the label differs. *Idea, not built:* make Keynote stand out (filled red tag on the Schedule slide, a "Keynote" label above the title on Up next / Now on stage, different timer defaults).

- 2026-12-10: **Screens flag OFFLINE** (Jonathan's rule). If the heartbeat fails twice (~25 s), the screen keeps the last content, hides the (frozen) clock, and shows a red "OFFLINE · retry in 0:47" badge in the bottom row, next to where TEST CLOCK goes (floating bottom-left if the footer is off). It checks `/event/ping` right away, then once a minute, and reloads when the server answers. After 5 minutes it gives up and shows "OFFLINE · gave up · refresh to reconnect". Blazor's own reconnect on `/event/display` pages is set to the same rule in App.razor; other pages keep the defaults. Tested by stopping and restarting the server: it came back in ~20 s, gave up at 5 min 45 s, and stayed down once the server returned. **Risk:** an unattended Pi needs a person after an outage over 5 minutes (the Screens page's Reload can't reach it). Option: keep retrying slowly (e.g. every 5 min) instead of giving up.
- 2026-12-10: Meal already acts like Break: same countdown, and lunch-room screens show "please head back" in the last 10 minutes of either. The Type picker note was corrected to say so.

- 2026-12-10: **Offline: no giving up; "sign off" ends quietly** (Jonathan). After the first 5 minutes of once-a-minute checks, screens keep checking every 5 minutes for good, instead of giving up (the "gave up" state is gone). New controller switch under *On the screen*: **"Event is over: screens go offline quietly"** (`EventLiveState.ScreensSignedOff`, migration AddScreensSignedOff). While it's on, a screen that loses the server just stops: no OFFLINE badge, no retrying, and Blazor's reconnect stops too (its retry function returns null). Turn it off for the next day.

- 2026-12-10: Offline retries tested end to end: sign-off on → no badge, no reload, the screen stayed as it was after the server came back; outage → "retry in 0:59", at 6 min "retry in 4:43", and it reconnected ~4 min after the server came back.
- 2026-12-10: **Background picture + Code of conduct screen** (Jonathan). Event details have a *Background picture* (upload or URL; under uploads/, never committed), shown dimmed behind Welcome, Code of conduct and Thank you. The logo upload already existed; it shows on Welcome and Thank you. New *Code of conduct* screen (controller button and Auto list): key points (one per line, up to 8), "Report a concern" and a link to the full text. It's in the default "Welcome and other sessions" list (Welcome → Code of conduct → Now on stage) and is skipped when the event has no code of conduct. Migration AddBackgroundAndCodeOfConduct. Ideas: a QR code for the full code (needs a QR library); add it to the lobby's before-the-day rotation.
- 2026-12-10: **Event pages share one header** (EventPageNav): ← Events, the event name/date/demo badge, and the same three tabs on every page in the order you use them: **Content · Screens (online count) · Controller**. The event list's buttons use the same names and order. Before, each page had its own buttons, labels ("Control"/"Controller"/"Edit") and order.

- 2026-12-11: **TV address is now `/tv/{slug}`** (e.g. delfraisse.com/tv/hrdevfest). The old `/event/display/{slug}` still works for screens set up before. The Screens page shows the new address. The slug is the event's own (Details tab) and can be shortened there; changing it changes the TV address.

- 2026-12-11: **Going live is still manual** (publish-local.bat + FTP, no CI, no automatic database update). Generated `C:\Work\Delfraisse.com\publish-sql\MainPortal-migrations.sql` (idempotent, all 10 migrations). Planned: a graceful publish like Central Portal (warn users, app_offline, publish, migrate, health check); see DEPLOYMENT-CHECKLIST.md.

- 2026-12-11: **TV addresses** (Jonathan: set each Pi up once for all of an organizer's events). Admins create one on **Events → TV addresses** (`/event/tv`), e.g. `/tv/hrdevfest`, and add events to it. `/tv/{address}` shows the pinned event, else the event that's on **today** (venue time zone), else the **next** one, else the **last** one. TVs re-check every minute and at once when the address changes. A screen approved through the address keeps its name, kind and approval and **moves along** to each event (`DisplayDevices.TvAddressId`). Each event's Screens page shows the address, what it's showing now, **Show this event now** (pin, e.g. for a rehearsal) and **Follow the dates again**. Addresses and event slugs can't collide. `/tv/{event-slug}` still always shows that one event. Migration AddTvAddresses; the deploy SQL script is regenerated. Tested end to end with two temp events (today and +30 days): an empty address shows "No event scheduled…" and switches on its own; the approved screen moved to the pinned event and back with no new approval; iPhone layout OK. **Known edge:** deleting the event an address is showing also deletes the screen records on it (they re-pair on the next event).

- 2026-12-11: **Database updates itself at startup again** (Jonathan: the live database can't be reached directly). The startup migration lived in SharedApi and was lost with it; it's back in MainPortal (`Data/StartupMigrator.cs`), with a log at `App_Data/startup-migration.log` and a new `/health` endpoint (503 if the update failed). Tested on a fresh database with leftover SharedApi `dbo` tables: 11 migrations applied, the `dbo` tables were untouched, the second start said "up to date", and with a bad server the site still started with /health at 503. DEPLOYMENT-CHECKLIST.md updated (no more api.delfraisse.com publish).

- 2026-12-11: **Talk demo** (Jonathan: start from the Blazor starter, add SignalR, build the TV parts with a simple controller, then demo the real thing). `Demo/TvDemo` is the stock `dotnet new blazor` (.NET 9, Server) plus `TvState` (record, singleton), `TvHub` (sends the current screen on connect), `wwwroot/tv.html` (plain HTML + the bundled SignalR JS client; no CDN) and `Control.razor` (`IHubContext` broadcast). It includes a break countdown sent as an end time, plus auto-reconnect. Tested: a press reached the other TV in ~53 ms, a late TV got the current screen, the countdown ran, and after a server restart the TVs reconnected on their own (back on Welcome, because the demo keeps its state only in memory, which is the talking point). Script: `Demo/README.md`.

- 2026-12-11: **Meetup use case** (Jonathan's .NET user group: pizza in the cafeteria, then the meeting room). Bring a TV + Pi set up ahead on the phone's hotspot, pointed at his TV address, approved once as a **Lunch room** screen: the Meal session ("Pizza & networking until 6:45", countdown, "Provided by" sponsor, up next), then the head-back nudge 10 minutes before the talk. Laptop on the projector runs the controller and the code demo; the phone is a controller too. The head-back screen now names the next session's **Room** when set ("Please make your way to Room 210"), else "the main stage". Needs: the live site deployed (a Pi on a hotspot can't reach the laptop), the Pi hotspot/kiosk guide (build step 7), and a test at home of the phone controlling the laptop's TvDemo over the phone's own hotspot.

- 2026-12-11: **Pi launcher + Wi-Fi picker** (`Pi/`, Jonathan: check Wi-Fi at boot, ask for it with mouse or keyboard, then load the site). `event-tv.sh` waits for the site's /event/ping, and otherwise shows a zenity picker over NetworkManager: networks by signal, password, hidden network, venue sign-in page, rescan, open anyway. Then it opens Chromium in kiosk mode (no `--incognito`, so the TV stays paired). `install.sh` sets up the packages, the address, no blanking and autostart for labwc, Wayfire or LXDE. Guide: `Pi/README.md`. Checked on a PC (syntax, network-list parsing with a fake nmcli); **not yet run on a real Pi**. `.gitattributes` keeps `Pi/*.sh` LF.
- 2026-12-11: **Idea: speaker screen** (`/tv/{address}/speaker`): the speaker's own laptop on the projector shows the meeting's intro (announcements, sponsor ads, up next) driven from the organizer's phone, so nobody swaps cables before the talk. Design proposed; built the same day (next entry).
- 2026-12-11: **Speaker screen + slides** (Jonathan: "meetup" in `/tv/meetup/speaker` is the slug; yes to pictures).
  - **Slides** (Content › Slides, `events.Slides`): title, text, picture (upload or URL), seconds on screen (3–120), reorder with ↑ ↓. A slide can be picture only (a flyer, a QR code), text only, or both side by side. Empty slides are refused.
  - **`/tv/{slug}/speaker`** (event slug or TV address): open it on the speaker's laptop. No pairing and no device record; anyone with the link can watch while it's on. It shows the **Intro** (the slides, then an automatic "Up next: {talk}" slide, with dots for where it is), **Over to the speaker** ("Please welcome {speaker}", photo or initials, talk title), or **Same as main stage**. Announcements take over here too. Any other word after the slug shows "No event at this address".
  - **Controller › Speaker screen** (applies at once): connected count, on/off switch (off: the page says "turned off" and gets no event data), Intro (restarts from slide 1), ◀ ▶ (jump a slide; the loop carries on from there), the two other views, a live preview, the link (the TV address one when the event has one) and a link to add slides.
  - **Main stage Slides** screen: a controller button and an Auto rotation item (added to the default before-the-day and between-talks lists; skipped when there are no slides). It loops the slides only, without Up next.
  - Every screen works out the current slide from the clock, so the laptop, the preview and the main stage agree. Talk picked for Up next / handover: the talk on now, else the next Talk/Short talk/Keynote (skips the welcome, breaks and meals).
  - Migration AddSlidesAndSpeakerScreen (also `LiveStates.SpeakerView`, `SpeakerScreenEnabled` default on, `SpeakerSlideIndex`, `SpeakerSlideSinceUtc`); the deploy SQL script is regenerated. The speaker kind is left out of the Screens page's kind picker.
  - Tested end to end on a temp sample event: three slides (picture, text, both), reorder, the loop on a 1920×1080 "laptop", ▶ step, handover, same as main stage, announcement, off/on, after the last talk (no Up next, handover disabled), bad URL, iPhone size (controller, Slides tab, editor) with no overflow and no page errors.
- 2026-12-11: **Links that set up the screen + auto-join** (Jonathan: set the Pi up ahead of time and it just works; "add another / with the name of the device or spot").
  - `/tv/{slug}/{kind}/{spot}`: kind is `mainstage`, `lobby`, `lunch` or `timer` (`speaker` stays the unpaired laptop view); the optional spot becomes the screen's name (`front-door` → "Front door"). Example: `/tv/meetup/lunch/cafeteria`. Any other kind word shows "No event at this address".
  - The link decides: the kind (and name, if given) are set on every visit and can't be changed on the Screens page (`DisplayDevices.ProfileFromLink`, `NameFromLink`). Plain `/tv/{slug}` works as before.
  - **Auto-join** switch (off by default): on the Screens page (on the event, or on its TV address if it has one) and on Events → TV addresses. While on, a screen opening a kind link is approved at once (named by its spot, else "Lobby 1", "Main stage 1"…; "auto-joined" on its card). Turning it on also approves screens already waiting from a kind link, so a Pi that booted early starts without a restart. Plain `/tv/{slug}` still waits for approval. Anyone with a kind link gets in while it's on, so the advice is to turn it off once the screens are set up (they stay approved).
  - Screens page: **Set up a TV ahead of time** builds the link (kind + spot) and shows the speaker link. Pi/README.md shows the link forms.
  - Migration AddScreenAutoJoin (`Events.AutoJoin`, `TvAddresses.AutoJoin`, `DisplayDevices.ProfileFromLink`/`NameFromLink`); the deploy SQL script is regenerated.
  - Tested end to end: auto-join off → the lobby/front-door TV waited with "Front door"/Lobby filled in and locked; switching on approved it and it went live; timer and mainstage links auto-joined ("Speaker timer 1", "Main stage 1"); plain link still waited; bad kind refused; reload kept name and kind; through a TV address, `lunch/cafeteria` waited, then the TV addresses page switch approved it as "Cafeteria"; the speaker link still worked; iPhone size OK; no page errors.
- 2026-12-11: **Rooms** (Jonathan: two groups of screens. General: main screen, lobby, lunch room. Per room: speaker, room screen, side TV / door sign; each room with its own controller).
  - Rooms come from the schedule's **Room** field; a room's key is its name as a slug ("Room 210" → `room-210`). With **fewer than two rooms nothing changes**: room links still work and just drive the main stage.
  - **Room links:** `/tv/{slug}/room/{room}` (the room's screen), `.../sign` (also `door`, `side`), `.../timer`, `.../speaker`, each with an optional spot: `/tv/hrdevfest/room/room-210/sign/hallway`. Auto-join works the same; auto-named "Room 210 screen", "Room 210 sign"… A room that isn't on the schedule shows "No room … at this event", isn't registered, and reloads itself once the room is added.
  - **Room sign** (new kind, also usable in the general group as a whole-event schedule sign): the room's name, Now (with speaker and end time), Next with a countdown, then up to five later sessions. It updates on its own.
  - **Each room has its own live state** (`LiveStates` key is now EventId + Room; "" = main stage): mode, staged/Go Live, pinned session, announcement, timer, speaker screen, Auto rotation. **Event-wide:** test clock and "event is over" (set from any controller, stored on the main stage). **Main controller announcements reach every screen**; a room controller's announcements reach only its room.
  - **Controller:** a *Controlling* picker (Main screen / each room) when there are two or more rooms (`/event/control/{id}?room=room-210`). A room's run sheet lists and moves only that room's sessions (shared sessions like lunch belong to the main controller). The speaker card links to the room's speaker screen.
  - **Room screens see** their room's sessions plus the sessions with no room (welcome, breaks, lunch, closing).
  - Screens page: the link builder has **Where** (General / each room) with the kinds for each; screen cards show their room. Pi/README.md shows the room links.
  - Migration AddRooms (LiveStates primary key → EventId + Room, existing rows become the main stage; `DisplayDevices.Room`); the deploy SQL script is regenerated.
  - Tested end to end on a temp sample with Room 101 and Room 210 (two talks at 9:00 in parallel): the room screen, door sign and speaker screen showed Room 210's talk; an unknown room was refused without a screen record; the Room 210 controller's Welcome and announcement reached only Room 210's screens; its +5 min moved only Room 210's talk (Room 101 and lunch untouched); its test clock went to the main stage's state; the main controller's announcement reached the room screen, sign and speaker screen; iPhone size OK; no page errors.
  - **Not done (each is its own chunk):** lobby / lunch / main screen listing **every room's** current and next talk when talks run in parallel (today they show one of them); limiting an organizer to one room's controller; choosing a room for a TV that uses a plain link (the room comes from the link only).

- 2026-12-12: **Pi launcher hardening.** `event-tv` tells a Wi-Fi problem (picker) from a site problem (wrong address or site down: Change address / Try again / Open anyway, retries every minute); `--wifi` always shows the picker; one copy at a time (lock held by the browser), so a second start can't open a second page; `X11=1` setting for `--ozone-platform=x11`; `install.sh` is safe to re-run and keeps the saved address. The old start-display.sh was the cause of the double window on Jonathan's Pi.
- 2026-12-12: **TV pages:** an idle mouse pointer hides after 3 s (works on Wayland, unlike unclutter). The speaker timer sits idle off the event day ("Waiting for the event", date, clock) instead of counting down days in hours.
- 2026-12-12: **One section menu on all three event pages** (`EventSubMenu`, `?tab=`): Content (Details · Schedule · Speakers · Sponsors · Slides), Screens (Current screens · Screen types · Set up · Approvals), Controller (Show · Run sheet · Speaker · Auto rotation · Settings, with STAGED | LIVE and GO LIVE always above). Left menu on a computer, wrapping buttons on a phone. Tested at desktop and iPhone size.
- 2026-12-12: Deploys: push `stage` → test.delfraisse.com, `live` → delfraisse.com (GitHub Actions). `main` doesn't deploy.
