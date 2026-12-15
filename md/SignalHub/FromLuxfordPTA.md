# Ideas from the LuxfordPTA app

Jonathan's earlier PTA site (`LuxfordPTA/Web/LuxfordPTAWeb` at the workspace root, its own git repo, worked on Sep 2025 to Aug 2026) already built or designed much of what EventHub and SignalHub need. Reviewed 2026-12-14. **Take the concepts, not the code:** it's a Blazor WebAssembly app with controllers and ASP.NET Identity, built for one PTA, and its real-time parts are specific to the talent show. Its main design doc is `event-managment-devplan.md` (§2.5, "Real-Time Event Controls & Displays"); the talent show docs are the `TalentShowControl-*.md` files.

## Already the model we chose (good confirmation)
**Event controls = tools added to an event.** Luxford's `EventControl` row: `EventId`, `ControlType`, `IsDirector`, `SettingsJson`, `DisplayName`, `SequenceOrder`, `IsActive`, `PublicInformation`, notes.
- **One "director" control per event** runs the main flow (Talent Show, Bingo, Election), with its own stages (talent show: Sign-ups → Try-outs → Rehearsals → The Show).
- **Reusable add-ons** after that: Sponsor display, Agenda, Note taker, Schedule, Slideshow, QR code, Countdown timer.
- **Event-specific add-ons:** host teleprompter, backstage prompt, act timer, karaoke video, judges and audience voting.

→ **EventHub:** adopt this as the "tools added to an event" table: `EventTools` (EventId, ToolName, IsPrimary, SettingsJson, DisplayName, SortOrder, IsActive). It's the per-event version of Central Portal's per-Organization `OrganizationTools`. "Primary" is Luxford's director: the tool whose stages drive the event. Agenda, note taker, QR code and countdown become small tools, or SignalHub screens.

## Worth adopting in SignalHub
1. **Screen roles that come from the tool.** Luxford's `/display` page pairs with a 5-character code, and the controller then gives it a role: MainDisplay, BackstagePrompt, FrontstagePrompt, HostPrompt, Judges, Voters. SignalHub's screen kinds (Main, Lobby, Timer, Speaker…) are the same idea. **Let each tool add its own roles**, so a talent show adds Host prompt and Backstage without SignalHub knowing about talent shows.
2. **Per-screen text size.** Each paired screen stores a font scale (0.5×–2×), line height and padding. The director adjusts them while standing in front of the TV, and they're remembered. This is exactly what an old VGA projector needs. *Small; worth doing early.*
3. **Walk-around check.** The director takes a phone round the room, flips the show through each status, and checks every screen shows each template correctly. This belongs in SignalHub's Setup phase.
4. **One message shape for every screen.** Every screen receives the same payload (role, module, status, current segment, template, theme, countdown) and shows only its part. That keeps reconnects simple: send the whole state again.
5. **Templates with placeholders.** Status screens (Setup, Ready, Pre-show, Stand-by, Wrap-up, Done) are Markdown with placeholders: `{{Title}}`, `{{EventDate}}`, `{{EventTime}}`, `{{Countdown}}`, `{{SponsorCarousel}}`, `{{Now}}`, and act fields during the show. A cheaper first step for custom slides than the planned blocks: "Movie starts at {{EventTime}}" stays right when the time changes.
6. **Live vs Test mode,** so rehearsals never touch the live screens (SignalHub has a test clock; Luxford isolates the whole session).
7. **A director cue** that plays a scene, such as the "Digital Dragon" intro: an idle loop with a sponsor billboard, then on cue the dragon turns, says the intro line and hands over to the human hosts. That's a SignalHub "play this now" command with video. *Later.*

## Worth adopting in EventHub
1. **Event status with approval:** Planning → Submitted for approval → Active (public) → In progress → Wrap-up → Completed, or Cancelled. Board members approve. This covers both the "phases" idea and Central Portal §0b (processes and approvals).
2. **Templates and copies:** an event made from a template, or copied from last year's (`SourceEventId`, `CopyGeneration`), with multi-day dates shifted. Recurring events (the talent show every March) get set up in minutes.
3. **One address per recurring event:** `/events/talent-show` resolves to this year's instance (Active or In progress, then the most recent completed, then planning), with `?instance=2025` for an older one. The same idea as SignalHub's TV addresses, for public pages.
4. **Multi-day events** as `EventDay` rows (each with its own times), approved together.
5. **Categories with rules:** each category says who may create events in it (admins / board / coordinators / anyone) and whether a coordinator is required. In Central Portal this becomes settings on the Organization Type plus permission keys.
6. **School-year view:** events filtered by school year with previous/next. In Central Portal this is Operational Cycles.
7. **Later, for fairs and carnivals:** stations (games, food) with setup and cleanup notes, volunteer schedule items, and rules that apply to volunteers, attendees or both.
8. **Main sponsor vs other sponsors** per event, with sponsor levels.

## The talent show as a tool
Luxford has a **started, unfinished** talent show (Jonathan: "not completed, still needed work"). Its parts, in varying states: sign-ups (public form), try-outs (sign-in, judge page), rehearsals, the live show (segments: host talk, act, intermission, sponsor ad, awards), judges and audience voting, and screens for each role. Worked on for about 10 days in May 2026, around 2,900 lines of controller and 1,500 of display page. Treat its design docs as the spec, and its code as a reference to check, not a finished feature to port.
- It's the natural **first real "primary" tool** on EventHub + SignalHub (Luxford's 2026–27 calendar has a talent show on Mar 25, 2027). Port the domain (acts, segments, stages, votes) into `Tools/TalentShow`, and use SignalHub for pairing, roles and the screen connection instead of its own hub.
- Bingo Night (Jan 20, 2027) is a smaller first candidate, if a simpler proof is wanted first.

## Not event-related, but for Central Portal
- `Checklists/PTAOfficerChecklist.md` and `TreasurerCheckList.md` are exactly the "processes and checklists per Organization Type" in CLAUDE.md §0b.
- Membership records and milestones, board positions, and program cards: compare with Central Portal's membership and roles when those are built.

## Care with that folder
`LuxfordPTA/` (outside the app's repo) also holds PTA bank exports, forms with personal details, and a plain-text passwords file. Don't copy any of it into a repo or a published page.

## Second look: for Central Portal's foundation (2026-12-15)

_From the inbox: "Is there anything else from the LuxfordPTA folder ... that we can pull things for? Once we are done, I plan to move it back where I had it." The events side is covered above. This pass covered the rest of the app (its project map, the backend report, the checklists, the membership drive spec and its summaries) and the names of the documents in the folder. I didn't open personal or financial files. Once these notes exist, the folder can move back; nothing in Central Portal reads from it._

**Worth taking:**
1. **Officer and treasurer checklists** (`Checklists/PTAOfficerChecklist.md`, `TreasurerCheckList.md`): monthly and yearly tasks for President, Vice President, Secretary and Treasurer, month by month for the Treasurer (July: final reconciliation, 990N or 990EZ by Aug 1, financial review, signature cards; August: set up the new year...). These are the first **milestone templates** for the PTA type (LaunchFocus "Foundation" #4), owned by the premade roles' Keys. Some items are Virginia PTA-specific (MemberHub, dues remitted to the state monthly), so later a state or council should be able to add its own items.
2. **Membership drive** (`mdFiles/membershipdrive.md`, built Aug 2026). Lessons for Central Portal's membership records:
   - Import in two steps: **preview** (errors and duplicates flagged, nothing saved), then **commit**, choosing whether duplicates are skipped or overwritten.
   - Match duplicates by email, then phone digits, then first and last name. **Members may have no email or phone** (students, some staff), which is why Person must be split from Account.
   - Member type and payment type stay free text, because every source names them differently.
   - **Drive milestones:** a target count, beat last year, "100% staff", beat the best year. Targets are entered by an admin, not worked out.
   - **Public sees only totals and milestone progress**, never names.
   - "Growth" must be a percent change. Luxford once showed a drop from 116 to 61 as "+52.6%".
3. **Board positions** (`BoardPositionTitle` with sort order and election details; `BoardPosition` per school year; a public board list): confirms the premade roles design. Add "shown on the public board list" and "elected" to roles.
4. **Sponsors** (sponsor, levels with amounts, assigned per year and per event as main or other sponsor; profiles could say "I represent a sponsor"): fold into the Community Partners idea, with sponsor levels per group and cycle.
5. **Program cards** (programs like Reflections: title, page, Markdown, media, active): a content kind for organization sites.
6. **Communication preferences** (email updates and text alerts, with a warning when texts are on but no phone is saved): the seed of notification preferences (Foundation #5).
7. **Bug reports** (submit, list, resolve by role): the "Report a problem" idea.
8. **Backups on a schedule** were built there. Central Portal should check its own (Foundation, smaller items).
9. **Document templates in the folder** (agenda, budget, event planning guide, event-day checklist, volunteer sign-up and invitation letter, tellers' report, nomination form, permanent record binder tabs, request for disbursement, record of deposit): a starting list of **document templates for the PTA type** (Foundation #6) and of the forms a future treasury tool would produce. Rewrite them as generic templates; don't copy the filled-in ones.
10. **Profile flags** (parent, teacher, staff, sponsor): in Central Portal these become **member types per Organization Type**, on the membership, not on the account.

**Leave behind:** bank statements and exports, deposit and withdrawal reports, member lists, filled-in forms, the passwords file, and the app's code (Blazor WebAssembly with controllers, built for one PTA). Take the ideas, as above.
