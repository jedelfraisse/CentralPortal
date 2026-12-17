# Launch Focus — The First Two Unit Sites (Bayside MS PTA, Luxford ES PTA)

_Created 2026-11-19; refocused 2026-12-16 on the main goal below. Read this
before starting new work. If a task doesn't move the main goal forward, it
waits ([PostLaunchTasks.md](PostLaunchTasks.md)). What was built and decided
on the way, and why: [LaunchLog.md](LaunchLog.md)._

## Main Goal

We are focused on two websites.

https://baysidemspta.centralportal.org/ and https://luxfordespta.centralportal.org/

Main Goal: To remove all signs of "This page is being set up" or "Coming soon": all public pages should be completed with some information in them from the school or the existing https://luxfordpta.org/, which is getting moved over to this platform.

## What stands between us and the goal

_Checked on live 2026-12-16._ Both sites are live (Luxford since
2026-12-16, at its centralportal.org address; Jonathan moves the
luxfordpta.org domain over once its content is in). **News is hidden from
both menus for now** (Jonathan, 2026-12-16): it comes back after launch,
once it's built from posts.

| Page | Bayside today | What it needs | Kind of work |
|---|---|---|---|
| **Home** | "Coming up: No upcoming events are posted yet. Check back soon." | Calendar dates posted (below); this week's newsletter | Content, after Calendar (code) |
| **News** | Hidden from the menu for now | Nothing for launch. After launch: **build News** from posts (the newest newsletter on top, announcements, past issues), then show it again | After launch |
| **Calendar** | **Built 2026-12-16:** List, Week and Month views of posted events and to-dos, with the A/B days and days off ("The Calendar" below); empty until dates are posted | The Event post kind becomes a **Calendar date** (date(s), time, place, short description); dates the council shares; read in the A/B and district PDFs; post the dates | **Code** (smaller now), then content |
| **Get Involved** | "Nothing here yet. Check back soon." | Pages: join the PTA, volunteer, meetings | Content |
| **Good to Know** | Has pages | Keep going from the school's Google Site list (A/B Day Calendars, Hours, First Day Checklist, Backpacks/Lockers/Textbooks, Arrival & Departure, Supplies, Bell Schedule, Dress Code, Chromebook Expectations, Food and Beverage, Technology, Tips for Success, Visitors, FAQ) | Content |
| **About Us** | "Nothing here yet. Check back soon." | Pages: who the PTA is, the board (roles, not personal details), non-profit details | Content |
| **Contact** | "Coming soon. This page is being set up." | **Drop the placeholder cards**: show the group's email, phone and address (General information) and the section's introduction; "who to ask about what" as text there. The message form waits until after launch. | **Code** (small), then content |

**Luxford: what moves over from luxfordpta.org** (read 2026-12-16; its
pages are Home, Get Involved, Membership Drive, Events, Programs,
Givebacks):
- **Get Involved** ← its Get Involved (volunteer roles, ways to give, how to
  start, the 2026-27 meeting schedule), Membership Drive (the join button)
  and Givebacks (how the membership and fundraising program works, its links).
- **Calendar** ← its Events (17 events, Aug 2026 to Feb 2027) as Calendar
  dates.
- **About Us** ← its home page's PTA and non-profit details.
- **Good to Know** ← Programs (PTA Reflections) and the school's own standing
  information.
- **Contact** ← its contact email (General information).
- **News** is hidden for now (above).

**Order of work:**
1. **Contact** without placeholders (small; code).
2. **Calendar dates** and the Calendar page listing them, with the council's
   shared dates ("The Calendar" below); Home's "Coming up"
   fills from them (code). _The page is built (2026-12-16); next, the
   Calendar date kind and the council's shared dates._
3. **Content for Bayside:** Get Involved, About Us, the rest of Good to Know,
   the first Calendar dates, the A/B and district PDFs.
4. **Content for Luxford** from luxfordpta.org (above); then Jonathan moves
   the luxfordpta.org domain over.
5. **Check both sites:** no page says "coming soon", "being set up" or
   "check back soon"; a few parents try them on their phones.

## The Calendar: posted dates and the council's shared calendar (launch, 2026-12-16)

Moved here from PostLaunchTasks.md (Jonathan, 2026-12-16): events can be
posted today, but they only reach Home's "Coming up"; the Calendar page
must list them, and the council's school calendar belongs on it.

From the inbox: a city council of PTAs wants to put the school district's
holiday calendar on its site once, so every PTA under it gets it, since
they all follow that calendar. Each PTA can turn the shared dates off.
The council's own dates (its meetings, its events) stay on its own site and
are never sent down.

This is the first real case of **content flowing down** (PostLaunchTasks.md "Not yet";
md/OrganizationSites.md), and it lands on what's already built:

- **The council's Schedule takes the district calendar.** The council uses
  the Calendar's Schedule (Site admin → Menu & pages → Calendar →
  Schedule) and **+ Read in a calendar** with only the district's PDF,
  which `DayCalendarPdf` already reads by its legend (holidays, breaks,
  days closed). No A/B file: a council has no rotation, just school days
  and days off.
- **Each date says who it's for.** A council's schedule day or calendar
  date is either **For our PTAs** (shared down) or **Ours only**. Read-in
  district days default to For our PTAs; anything added by hand defaults
  to Ours only.
- **A PTA's site shows them.** A unit's Calendar and its home page band
  walk up `ParentOrganizationId` (any depth, like `SiteAncestry`) and add
  every ancestor's For our PTAs dates, tagged with the source
  (`District`, per "Content model decisions" below). A day on the
  unit's own schedule wins over a shared one for the same date (the school
  read in its own A/B file, so its own days off are already right).
- **The PTA's switch.** On the unit's Schedule panel: **"Show dates shared
  by <parent group>"**, on by default, one per ancestor that shares any.
  Turning it off hides them all; nothing is copied, so the council's
  corrections (a snow day) show up everywhere at once.

**The page's layout: views like Google Calendar's** (Jonathan, 2026-12-16;
built the same day, see LaunchLog.md).
One toolbar on top: **Today**, **‹ ›** (previous and next), the range shown
("December 2026", "Dec 14 – 20"), and a view menu. Only three views:

- **List** (Google's "Schedule" view; named List here because Schedule
  already means the A/B days): every date from the chosen day on, grouped
  by day, to-dos and deadlines first in each day. **The default on
  phones.**
- **Week:** seven columns (one under another on a phone), each day's
  dates in time order. Good for "what's this week?".
- **Month:** the grid. **The default on wider screens.** A day shows a few
  dates and "+3 more"; tapping a date opens its pop-up (time, place, short
  description, link).

In every view each day shows its A/B letter or "No school" from the
Schedule, and each date its tag (School, PTA, District). The menu's
switches, like Google's "Show weekends": **Show weekends** (off by default
for a school unless a weekend in view has dates; the visitor's choice
always wins) and **Show shared dates** (the council's, above; comes with
them). The view
and the day shown are in the address (`/calendar?view=month&date=2026-12-01`),
so a link or the back button keeps them, and the last view is remembered on
that device. Keyboard: T (today), L / W / M (views), ← → (previous and next).
The Schedule's own month-by-month section goes: its days are now in every
view.

Open questions:
- Per-date hiding too, or only the one switch? (Start with the switch.)
- Order: Calendar dates on the Calendar page first ("Order of work" #2),
  then shared dates through the same calendar source hook.

## Guiding principle: every page answers questions

Every page answers one main question. The test: **can a parent on a phone, between
other things, get the answer in about 10 seconds, without logging in or learning any
terms?** Parents never see "Division", "Local Unit", or "Organization Level".

### Central Portal (platform) questions
| Question | Answered by |
|---|---|
| What is it? | PortalHome headline and story |
| Who do we serve? | PTAs, school groups, boosters, councils, community groups |
| How does it keep an org and its units connected and on mission? | Shared look, shared calendar and announcements flowing down, tools per org (later) |
| How do I find my school's site? | Community Directory / Browse Units |

Most parents will land directly on their school's site, not the portal. The portal
mainly speaks to PTA leaders deciding whether to use it.

### Unit site questions (a parent's view)
1. **What's happening this week?** The weekly newsletter, featured at the top.
2. **What do I need to do?** Deadlines, forms, money due, sign-ups.
3. **What's coming up?** The next few weeks of events.
4. **How can I help or get involved?** PTA membership, volunteering, meetings.
5. **How does this school work?** Good to Know (standing info).
6. **Who do I contact?**
7. *(Members)* **What's the PTA working on?** Minutes, budget, board contacts.

## Content model decisions

- **One feed for school life, with a source tag.** Items are tagged `School`, `PTA`, or
  `District`. Parents care about what and when, not who organized it. The tag still
  gives the PTA visibility.
- **Visibility on every item:** `Public` or `Members`. Default is public for events,
  the newsletter, and Good to Know. Directory, minutes, finances, and board contacts
  are members-only.
- **Dated items expire.** Every time-sensitive item has an end date and hides itself
  after it passes. Nobody has to remember to remove it.
- **Link, don't copy.** Good to Know items are a one-line explanation plus a link to
  the school or district page or PDF, so they stay correct when the source changes.
  Each has a "last reviewed" date for the August refresh.
- **No student names or photos** on public pages without consent.

### Weekly newsletter
- The school sends a ParentSquare email linking to a **public Smore newsletter**
  (e.g. `https://app.smore.com/n/<id>`). There's no RSS feed or embed code, so a volunteer posts it by hand.
- **Never store the ParentSquare email-tracking link.** It's personal to the
  recipient and expires. Store the clean Smore URL.
- Volunteer's weekly job (about 2 minutes): paste the Smore link, write a 2–3 line
  summary, add any new dated items, move any new standing reminder into Good to Know.
- No separate on/off setting: the This Week section appears only once a
  Newsletter item exists, and the item's title carries the name (e.g. "Raider
  Reader — Nov 13"). The newest issue is always the one featured.
- "Today" for expiry uses US Eastern time for every site (`SchoolClock`), which
  is a launch simplification. Add a time zone per site when a school outside
  Eastern time joins.

### Mapping the real newsletter onto the site
Roughly 60% of a typical issue is standing reference repeated every week.

**Good to Know** (permanent page, edited a few times a year, collapsible groups on phone):

| Group | Examples |
|---|---|
| Every school day | Hours, A-B day schedule, block schedule |
| Rules & expectations | Dress code, Chromebook take-home policy, student pledge, house system |
| Health & safety | Sick-child guidance, physical form needed before tryouts |
| Meals & money | Meals free for all, free/reduced application |
| Parent access | ParentVue, Canvas parent access, district app guide |
| Support & programs | Tutoring and homework club, gifted, Title I, mental health resources |
| Contact | Main office, address, school website |

**This Week / Coming Up:** dated events and deadlines with source tags.
**Get Involved:** PTA membership, meetings, volunteer asks.

### Membership expiry
Nothing lapses by date alone. Roles are kept per Operational Cycle, and a
group's roles keep counting from its latest started cycle until the group
starts the new one and ticks who carries on, so no one is locked out over the
summer (md/Roles.md "Cycles"). Ongoing roles (a Principal, staff) never lapse.
Memberships will follow the same rule when they become records (LaunchLog.md, "Foundation" #2).

## Go live and keep it running

1. **Go live:** load the real school's content, deploy, and have a few parents try
   it on their phones.
2. **Reliable sign-in email (launch blocker).** _Working on live and stage as of
   2026-12-15 (delfraisse.com mail)._ Sign-in depends entirely on the
   emailed code. As of 2026-12-05:
   - **Live** sends via `localhost`, port 0 (the default, 25), no encryption, from
     `support@centralportal.org`. The app reports success, but the email never
     arrives, probably because no SPF/DKIM is set up for that server.
   - **Stage** sends via `delfraisse.com:587`, encryption on, from
     `centralportal@delfraisse.com`. It failed with `535 Invalid Username or
     Password` until the mailbox password was reset and re-saved through
     `/email-repair`. **Working as of 2026-12-05**, and codes arrive.

   Plan: use a dedicated sending service (Postmark, Brevo, SendGrid, or Amazon
   SES) for both sites, with SPF/DKIM DNS records for `centralportal.org`, entered
   in Global Admin → Email Server. No code change is needed. Failures are written
   to `logs/email-errors.log` in the site folder (readable over FTP).

### Deployment path
`main` → `stage` (stage.yml, FTP deploy) → `live` (live.yml, FTP deploy to
https://centralportal.org/). Each push builds, tests, deploys, and runs a health
check. Promote through stage first and check it there before live.

## After launch

What waits until after launch, and the future ideas: [PostLaunchTasks.md](PostLaunchTasks.md).
