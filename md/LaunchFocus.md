# Launch Focus — First Real Unit Site (Middle School PTA)

_Created 2026-11-19. Read this before starting new work. If a task doesn't move an
item on the "Launch scope" list forward, it waits until after launch._

## Main Goal

We are focused on two websites.  

https://baysidemspta.centralportal.org/ and https://luxfordespta.centralportal.org/

Main Goal: To remove all signs of "This page is being setup" or "Comming soon", all public pages should be completed with some information in it from the school or existing https://luxfordpta.org/ which is getting moved over to this platform.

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
Memberships will follow the same rule when they become records (foundation #2).

## Launch scope (the whole first release)

1. **Content items:** one entity for site content with a kind (Newsletter, Event,
   Action Needed, Good to Know, Get Involved), source tag, visibility, dates or
   expiry, Good to Know group, sort order, and last reviewed. Core platform, not a Tool.
2. **Content editor:** a simple, phone-friendly page under Site Admin, so one
   Officer or Site Admin can add, edit, and expire items. _Built 2026-12-15:
   `/admin/content` (list with kind filters, + Add, past items) and its edit
   page, for anyone with `Website.PostContent` (officers and admins by
   default); "Post an update" in the account bar. A new item starts from the
   last one of its kind; "Post again as new" reuses an old one._
3. **Home page rebuild (now `OrganizationHome`):** This Week (newsletter), Action Needed, Coming Up, Get
   Involved, plus member-only sections shown only to members.
   _Header (from the inbox, 2026-12-15): the big "Welcome to {name}" box was too
   much. The masthead now reads as one line, the group's own logo, its name,
   then the logos it's part of (school crest, district, partner), and the
   home page's welcome is one slim strip with its buttons._ _Branding
   uploads on `/admin` (inbox, 2026-12-15): the previews were broken (the
   field got the text `_site.SchoolCrestUrl`, not the address); fixed, and
   each logo now has Remove (a parent site's logo then shows, if any)._
4. **Good to Know page.** _Became pages (2026-12-15, below)._

### Website pages and menus (the CMS, decided 2026-12-15)

From the inbox's CMS note and talking it through. The model is the school's
own Google Site (https://sites.google.com/vbschools.com/baysidemiddleremotesite/home),
whose Good to Know-style pages are: 2026 A/B Day Calendars, Hours, First Day
Checklist, Backpacks/Lockers/Textbooks, Arrival & Departure, Supplies, Bell
Schedule, Dress Code, Chromebook Expectations, Food and Beverage, Technology,
Tips for Success, Visitors, FAQ. Each becomes a page in Good to Know.

- **Posts are dated, pages are standing.** Posts (newsletter, deadlines,
  calendar dates, later announcements) come and go on the Updates tab. Pages
  (Good to Know, Get Involved, About Us, Sports → Soccer) stay until someone
  changes them, and carry "Last checked" so stale ones show.
- **The menu is the group's.** Home is the only fixed item (and Members, shown
  to members). The rest are **sections** (`SiteSection`): premade ones a site
  gets the first time (News, Calendar, Get Involved, Good to Know, About Us,
  Contact, Members), and any the group adds (Sports, Clubs). Each section of
  pages has its own pages (`SitePage`), listed on the section's own page
  (and in a drop-down under it in the menu only if the group turns that on,
  `ShowPagesInMenu`: Jonathan, 2026-12-16, so visitors click "Good to Know"
  and see every page, rather than skip it for the drop-down). Built-in
  sections can be renamed, moved and hidden but not deleted. A new section's
  address comes from its name and can never take one the app uses
  (`SiteAddresses` reads every `@page` route); renaming keeps the address.
- **Who:** `Website.EditMenu` and `Website.EditPages` (admins by default) for
  the menu and every page; `Website.EditHomeBoxes` (officers) for the home
  page boxes; a section's **Roles that can edit** roles for just its pages;
  `Website.PostContent` (officers) for posts. Site admin is tabs now
  (Updates, Menu & pages, Branding, Tools), each shown to who can use it.
- **Formatting is simple:** a toolbar (Heading, Bold, List, Link, Button,
  Picture) over plain text (`PageMarkdown`: no HTML, only web, email and phone
  links). A link alone on its line is a button. Pictures are PNG, JPG, GIF or
  WEBP up to 5 MB; never SVG (it can carry script).
- **Every org page gets the home page's slim banner** (`OrganizationPage`).

Build order: (1) Site admin tabs, (2) pages, sections and addresses,
(3) News from posts plus an Announcement kind, (4) Calendar from Events plus
"Calendar dates". _(1) and (2) built 2026-12-15; old Good to Know and Get
Involved posts move into pages on startup (`MoveLegacyPostsAsync`)._

**Home page boxes** (2026-12-16, built): short standing notes in the home
page's side column ("School hours: Student hours 9:25 AM to 4:05 PM, Office
hours 8:05 AM to 4:35 PM") that don't need a page. They're the pages of a
built-in Home section that never shows in the menu and has no address. Each
**Organization Type suggests boxes** in its package (Global Admin →
Organization Types → Home boxes: title, why, an example). A group sees
nothing until it fills one in: on Menu & pages, + Add box lists the type's
suggestions it hasn't used yet (each once), then "A box of your own"; the
example shows in the empty box and Right arrow fills it in. A new line in
page text now stays a new line.

Next for (3) and (4):
- The "Event" post kind becomes **Calendar date**: title, date(s), time and
  place, a short description shown in a pop-up on the calendar, and a link to
  a page if it has one. The chooser says "A full event with its own page?
  Create it in Events →" when EventHub is on.
- Tools feed the calendar through a core **calendar source** hook (SiteEngine);
  EventHub implements it. WebApp never names a tool.

Done 2026-12-16: the Website's actions (`Website.EditMenu`,
`Website.EditPages` for every page, `Website.EditHomeBoxes`) plus "Also
edited by" roles on each section ([md/Roles.md](Roles.md)). Next: boxes
beside section pages (same side
column, ordered up and down only, never free placement).

After the website content: **Manage group** on centralportal.org, with the
Website listed on Site admin's Tools tab
([#1](https://github.com/jedelfraisse/CentralPortal/issues/1)); groups
**turn tools on** from Site admin
([#2](https://github.com/jedelfraisse/CentralPortal/issues/2)). After the
soft launch: the **Tickets & check-in** tool
([#3](https://github.com/jedelfraisse/CentralPortal/issues/3)).

Done 2026-12-16 (from the inbox): a site that isn't live shows visitors its
own frame (logos, name) with only **Home** and **Log in** in the menu, on the
listing, the login page, `/privacy` and `/young-members` (now open like
privacy). **Log in** moved to the menu's right end, where Members shows once
you're in, on every group site. The login card no longer sits in a tall
centered box, so it doesn't scroll on a laptop.

**Next (decided 2026-12-16), before boxes beside section pages:**

1. **Slim page heroes.** A title band joined to the menu on every group site
   page but the home page, in place of today's big rounded hero. Keep it
   light so the top doesn't get crowded: a pale tint of the site's color (or
   white) with a thin accent line along its top, never a second dark stripe
   under the dark menu. Short: the title and at most one line (about 70-90 px
   on desktop; the title only on phones). Move the signed-in account bar to a
   slim line at the very top, above the masthead, so it doesn't split the
   menu from the band. Show screenshots before it goes live.
   _Built 2026-12-16, screenshots approved: one band (`Shared/PageHero`)
   for every page, the group's home page included ("Welcome" and its
   buttons, in place of the colored strip) and centralportal.org's pages
   too (a pale blue tint with a navy line under the white menu; the portal
   home page keeps its own landing hero). Each layout draws it under its
   menu through a `SectionOutlet` ("page-band"); the account bar is a slim
   line at the very top on both. A site's banner image, if set, still sits
   between the menu and the band._
2. **The site's name on one line** in the masthead ("Bayside Middle School
   PTA", not wrapped onto two lines), shrinking on phones.
   _Built 2026-12-16. A name too long for one line goes on two, broken
   where the group chooses (`Site.NameBreakAfter`, on Site admin →
   Branding → "Your name at the top"). The masthead is its own component
   (`Shared/Masthead`) that sizes itself to its container, so Branding
   previews it at a laptop's and a phone's width and warns if a line is
   still cut short with "…"._
3. **Logos where you want them.** On Site admin → Branding, each logo gets
   two choices: show it in the masthead, and/or make it available to pages.
   Pages put one in with the editor's Picture button, written as Markdown's
   `![School crest](url)`.
4. **A picture library for pages,** kept like the logos (on Branding or Menu
   & pages): upload once, pick from the library in the page editor's Picture
   button instead of uploading again. Today each upload lands in
   `uploads/page-images/` with nothing listing them.
5. **A Site admin link for everyone who can edit something,** in the account
   bar, not just officers and admins (e.g. a section's "Roles that can edit"
   roles). Site admin already shows each person only the tabs and controls
   they can use.
   _Built 2026-12-16: the link shows to admins, anyone who can post, and
   anyone with a website edit right (`WebsiteRights.Any`)._
6. **The group's own colors on Branding? (asked 2026-12-16)** Today only
   Global Admin sets a site's colors (Sites → a site: primary, accent, top
   bar, four footer shades); Site admin → Branding has the name and logos
   only. Recommendation: **yes, a group's admins set their own colors**, with
   fewer choices than Global Admin so a site can't become unreadable:
   - **Branding becomes sub-pages** (tabs, CLAUDE.md §7c): *Name & logos*
     (today's), and *Colors*; item 3's logo choices and item 4's picture
     library fit beside them.
   - **Two colors to pick:** a *main color* (dark: the menu, the footer,
     titles; white text sits on it) and an *accent* (the active menu item,
     the band's line and tint, highlights). The top bar and the four footer
     shades are worked out from the main color; Global Admin keeps every
     setting for the rare site that needs them.
   - **A live preview** (the masthead, menu and a title band, like the
     name's preview) and a **contrast check**: a main color too light for
     white text is refused with a darker suggestion.
   - **"Use our parent group's colors"** clears them, so the site follows
     its council's colors again (they already pass down, `SiteThemeExtensions`).
   _Built 2026-12-16: Branding → **Name & logos** | **Colors**
   (`?tab=branding&part=colors`, `BrandingColors`). The shades come from
   `SiteColors.From` (top bar and footer darker steps of the main color);
   the main color needs 4.5:1 with white text and the accent 3:1, else a
   warning offers a darker color to try. Global Admin's own color fields
   are unchanged._ _A warning, never a stop (Jonathan, 2026-12-16): if a
   group picks colors that are hard to read, that's its choice._
   _Inbox (2026-12-16), built: **black menu text** for a bright main color
   white doesn't read well on (#ED1C24). Colors has **Menu text: White |
   Black**; a too-light color's warning offers "Use black menu text". Black
   needs 4.5:1 too. It covers the menu, the footer's first strip, and buttons
   and date tiles in the main color (`--menu-text-color`); the lower footer
   strips start from a shade white reads on. Saved as `Site.MenuTextColor`
   and inherited with the main color._
   _Also built 2026-12-16 (Jonathan): a **name at the top** on Name & logos
   (`Site.HeaderName`), for a long name like "Bayside Elementary School
   Parent Teacher Association" shown as "Bayside Elementary PTA"; page
   titles and listings keep the full name. And a logo a parent group's site
   provides (school crest, district, partner) can be hidden on a unit's
   site: **Remove** beside it, then **Put it back** (`Site.Hide*`).
   Removing the unit's own upload brings the parent's back. The masthead
   no longer shows the same picture twice (a parent's district logo used
   to fill both the crest and the district slots)._

**The Calendar's Schedule: A/B days, game days and days off (2026-12-16,
built; ahead of the launch tasks at Jonathan's word).** A school runs on an
A/B rotation; a league could have Game 1 on 12/16 and Game 2 on 12/17. So
each weekday on the schedule has a **label** ("A", "B", "Game 1") or is a
day off, with a note (`ScheduleDay`, `ScheduleService`). It's part of the
Calendar: Site admin → Menu & pages → the Calendar row's **Schedule** button
(`?tab=pages&part=schedule`, `SchedulePanel`), for the Website's
`EditSchedule` action (officers by default; the PTA and the school office
both keep it). **+ Add a day** adds one at a time. **+ Read in a calendar**
takes a school's A/B calendar PDF and, optionally, the district's calendar
PDF (`DayCalendarPdf`, with PdfPig): the A/B file is read by position (day
numbers give the grid; each box's bold letter and labels), the district
file by its legend ("Labor Day: Sept. 4 and 7", lists under a "closed"
heading). The two are checked against each other
(`ScheduleService.Combine`) and shown as months, with anything odd flagged,
to fix before **Save** (it replaces only those dates). Click any day later
to change it; on a rotation (labels of one or two characters), "Move the
letters along after this day" handles a snow day. Bayside's 2026-27 files
read cleanly: 180 school days (90 A, 90 B), 39 days off, no flags. Shown on
the group's home page band ("Wednesday, December 16 · A day", "Game 2")
and the Calendar page's **Schedule** (months from now on). Next for it:
SignalHub's lobby board (md/SignalHub/DevFestPresentation.md).

**From the inbox (2026-12-16), built:**
- **Pages use the full width.** A page's text no longer stops at 820 px,
  and Site admin's page and post editors fill the page too (they were 820
  and 640 px). When boxes beside section pages come, a page without any
  stays full width.
- **Several boxes on a page.** A line of `---` in a page's text (the
  editor's **New box** button) starts a new box, so a page can be a few
  boxes instead of one big one (`PageMarkdown.Render`).
- **"In this article".** A page with two or more headings lists them first,
  each a link to its place (heading ids `s-<slug>`; "#" and "##" headings),
  without a docs tool like docfx.

**From the inbox (2026-12-16, second round), built:**
- **Home page boxes sit on the Home row.** Menu & pages no longer lists
  the boxes on their own: the menu's Home row has a **Boxes** button that
  opens them in a pop-up (order, Edit, and + a suggested box or one of
  your own).
- **Sections a tool runs** (News, Calendar, Contact; the tag beside the
  name says which) show their page's display from that part of the
  website. Their Edit pop-up now has the introduction too (shown under the
  page's title on the website, else the page's own line) and lists the
  **Roles that can edit**, which the tool brings: News and Calendar come
  from posts (`Website.PostContent`: officers and up, plus any role with
  it); Contact from the group's General information (admins).
- **"Also edited by" is now "Roles that can edit".**
- **Edit beside View** on every page in the list.
- **Search, both kinds:** "Find a page" filters the tab's sections and
  pages by name; a section's **Show a search box above its pages** option
  (`SiteSection.ShowSearch`) gives visitors a box that finds its pages by
  title, summary and text (every word typed).
- **The signed-in bar is a small box on the title band's right** (name,
  role, Dashboard, Post, Site admin, Log out), not a line above the
  masthead. Pages without a band (Site admin, sign-in, the portal home)
  keep the slim strip under the menu, so the links are never missing.

**From the inbox (2026-12-16, third round), built:**
- **Sub-items in lists.** The page editor has **Indent** and **Outdent**
  buttons, and Tab / Shift+Tab in the text box indent and outdent instead
  of leaving it (two spaces: a list item indented under another is its
  sub-item). Esc, then Tab, leaves the box, so keyboard users aren't stuck.
- **A page's one-line summary is in its title band,** under the title (and
  still in the section's list).
- **Text color?** Markdown has none, and pages don't allow HTML (it could
  carry script), so there's no free color. Instead there's **Highlight**
  (`==text==`, the editor's Highlight button), drawn in a tint of the
  site's own accent color, so it always matches the site and stays
  readable. If a group needs more, add named styles later (e.g. "Important"
  in the accent color), never a free color picker.

Later:
- **Menus per Organization Type**: the premade sections come from the type's
  package (a PTA's, a league's), not one fixed list.
- **Lists with their own fields** (clubs, teams: a generic list type whose
  fields the group defines). An idea, not designed yet.
5. **Go live:** load the real school's content, deploy, and have a few parents try
   it on their phones.
6. **Reliable sign-in email (launch blocker).** _Working on live and stage as of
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
check. Promote through stage first and check it there before live. As of
2026-11-19, live is 10 commits behind main and does not have the Organization
Framework yet, so its next promotion carries those database migrations too.

## Roles by Organization Type, and a Roles page that lists roles

_Captured 2026-12-15 from the inbox. **Built 2026-12-15, type-level premade roles only; how it works now: [Roles.md](Roles.md).** The notes below are the design discussion._

**Jonathan's note:** "Let's look at Roles & Permissions. I don't think it
should be a user list; I think we should list the roles that we have set up.
The roles & permissions assigned to a person are on the user list. I know we
are going to have global roles, but are we going to have org type level roles
as well?"

**What exists today:**

| Layer | Where | Examples |
|---|---|---|
| **Global roles** | `PlatformRole` | Global Admin (every site), Portal admin (the Portal only) |
| **Access levels** in a group | `SiteRole` on `OrganizationRole` | Viewer, Member, Officer, Admin |
| **A group's own role names** | `CustomRole`, `BoardPosition` (per Organization) | "Treasurer", "Den Leader". In the model, but no page uses them and no rows exist yet. |
| **Tool permissions** | each tool's manifest | `EventHub.View` (Officer and up), `EventHub.Manage` (Admin) |

**Claude's answer: yes, roles at the Organization Type level, but as role
names, never as people.**

- **A type defines its roles once** (part of its package,
  md/OrganizationTypes.md): PTA has President, Vice President, Secretary,
  Treasurer; Scouts has Scoutmaster and Den Leader; a Labor union has President,
  Steward and Recording Secretary. Each role says which **access level** it
  carries (Treasurer → Officer, President → Admin) and whether it's an
  **elected board position**. Every PTA then has the same roles without setting
  them up, and the type's processes (§0b) can name them ("the Treasurer files
  the 990 by…").
- **People are given roles in their own group**, never "in the type". Nobody is
  "Treasurer of PTA"; they're Treasurer of Luxford PTA for 2026-2027. That keeps
  the rule that nothing cascades between groups (§1a).
- **A group can still add its own** (a "Spirit Night Chair") as today's
  `CustomRole`, which only that group sees.
- **Merge board positions into roles.** A board position is just a role marked
  "elected", so `BoardPosition` can go before anything uses it. Also, a role's
  *name* shouldn't depend on the school year (today `CustomRole` has one); the
  *assignment* is what has a year.
- **Tool permissions stay keyed to access levels** for now. Later a type's role
  could grant one extra key ("Treasurer gets `Dues.Manage`") without changing
  tool code.

**The Roles & Permissions page then lists roles, not people:**

1. **Global roles**: Global Admin and Portal admin, what each can do, and who
   holds them (a short list worth seeing in one place).
2. **Access levels**: Viewer, Member, Officer, Admin, what each can do, and
   which tool permissions each unlocks (read from the tools' manifests).
3. **Roles by Organization Type**: each type's roles, their access level, and
   how many people hold each. Edited on the type's page (a Roles tab), copied
   from live with the rest of the type.
4. **Groups' own roles**: the custom ones groups added, for a quick look.

Who holds what stays on the User Directory pop-up (per person) and, later, on
each Organization's page (per group).

### How code accounts for roles (asked 2026-12-15)

**Code never names a role.** No `if (role == "Treasurer")` anywhere. Roles are
data in the type's package, and rules point at them by a stable **role Key**,
the same way Copy from live matches types and tools by Key.

- **A type role:** `Key` (letters and digits, never changed, e.g. `Treasurer`),
  `Name` (what people read, can be renamed to "Finance Officer" without breaking
  anything), `AccessLevel` (`SiteRole`), `IsElected`, `SortOrder`.
- **An assignment** (`OrganizationRole`) points at a type role or at one of the
  group's own roles, plus the person and the cycle, as today.
- **A rule** (the §0b milestones, when built) stores role Keys as plain data:
  owner `Treasurer`, backup `President`, "remind 14 days before", "tell the
  `Secretary` when done". Copy from live brings a type's roles before its rules,
  and saving or copying a rule that names a role the type doesn't have is
  flagged, like the tools' code warning.

**Three questions code asks, each answered one way:**

| Question | How code answers it |
|---|---|
| **Can this person do X?** | Access level and permission keys only (`SiteRoleResolver`, `IToolAccess`), as now. A role grants access through its `AccessLevel`, and later through extra permission keys a type gives it ("Treasurer gets `Dues.Manage`"). |
| **Who should do X, or be told about it?** | One service resolves a role Key for a group and cycle: "who is `Treasurer` of Luxford PTA for 2026-2027?" Rules, reminders and dashboards all ask it. |
| **What do we call it?** | The role's `Name` from the type's data, never a string in code. |

**When nobody holds the role:** the step shows "No Treasurer yet", and reminders
fall back to the rule's backup role, then the group's Admins. They never go up
to a parent group unless a `ParentAccessGrant` says so (§0b escalation).

**Tools** work for every type, so they can't know a type's role names. A tool
declares permission keys (as now), and each type decides which of its roles
gets them. The tool's code only ever checks keys.

**Example: a new "Check-in person" role.** Code defines *actions*; data
defines *roles*. Check-in is an action, so the tool that does it declares a
permission key in its manifest (`EventHub.CheckIn`, next to today's
`EventHub.View` and `EventHub.Manage`) and its check-in page checks that key.
That is written once. The role is then pure data: add "Check-in person", tick
`EventHub.CheckIn`, assign people. No code knows the role exists, and a group
can name it "Door greeter" and it still works. Code is only needed when the
action itself is new (no key does it yet), never to add a role.

**The user's model (2026-12-15), which this design follows:**
1. A group signs up and turns on a Website and tools.
2. The Website and each tool come with **actions** (permission keys), each
   from the part that does it: editing pages is the Website's (its CMS pages),
   posting news is the News tool's.
3. **People only get actions through roles.** No actions given straight to a
   person: a role outlives the person at handoff.
4. We ship **premade roles** per type (PTA President, Treasurer…) with the
   actions we think fit, and add to them as tools are built.
5. **Premade roles are read-only.** A group uses one as is, doesn't use it, or
   **copies it** into its own custom role and changes the copy.
6. **A copy remembers its premade role.** When the premade one changes later
   (a new tool adds an action), the copy shows "Copied from the premade
   President. Since then the premade role changed: + Post news. Copy these
   changes over?" The group picks which to take; nothing changes on its own.

**A group's own roles** (a "Spirit Night Chair") aren't in the type, so a
type's rules can't name them. A group can hand a step to one of its own roles
on its own copy of the step (§0b: instantiated per Organization per cycle,
recording the owner).

## Foundation: what's next after roles (asked 2026-12-15)

_From the inbox: "The roles and actions are what I was talking about the
foundation of the Central Portal. Any other suggestions we need to work on the
foundation for?" Claude's suggestions, in the order I'd build them. Each is
core platform, not a tool, and each gets harder to change once real groups'
data sits on top of it._

1. **Operational Cycles replace the `SchoolYear` string.** _Done 2026-12-15: one row per cycle, yearly cycles that make themselves, "Start the new year" carry-over on the group's People tab, and ongoing roles (md/Roles.md "Cycles")._ Roles (and soon
   memberships and milestones) are keyed by "2026-2027", which assumes a July
   school year. Scouts, leagues and unions run on other calendars. Point
   assignments at a cycle instead, and add a **cycle rollover**: at the end of
   a cycle, show who held each role and let the group carry people forward,
   end their terms or leave seats empty. That rollover *is* the board handoff.
   Luxford had a version of this (current/next school year plus a transition step).
2. **A Person is not an Account (§0c), then membership records.** _Split done 2026-12-15: `Person` with an optional account, one per email, connected on first sign-in; roles can go to people who haven't signed up. Membership records are next._ Today a
   role needs someone who has signed in. Luxford's member list showed why that
   fails: students and many staff have no email, and some only a phone number.
   Split Person from Account before real members are loaded. Then add
   membership as a core record (Person, group, cycle, member type, where it
   came from per §0a), so a GiveBacks, MemberHub or CSV import is just a source
   feeding it.

   **Jonathan (2026-12-15): agreed.** Membership is **its own list, per
   Operational Cycle** (who was a member in which cycle), separate from
   accounts. Luxford's membership drive got its members from the **GiveBacks
   Membership Import Tool**, so imports stay a tool feeding that list. A
   member with an email who signs in is **connected to their membership
   record** by that email; members without one (students, some staff) stay
   on the list without an account.
3. **Groups run themselves.** Today only Global Admin can add roles, assign
   people or turn tools on. Give each group's admins the same Roles tab
   (and Tools, branding) on their own site's `/admin`, checked by actions, so
   Central Portal doesn't need us for every change. This is also where Website
   actions appear (edit pages, post news).
4. **Milestones and checklists (§0b).** Now possible because rules can name
   roles by Key. Start with PTA's officer and treasurer checklists from the
   Luxford app (see md/SignalHub/FromLuxfordPTA.md), with due dates relative to
   the cycle.
5. **Notifications and preferences.** Milestones need reminders, and people need
   to choose how they hear from a group: email now, text later, and one place
   to turn things off. Depends on reliable sending email (already a launch blocker).
6. **Documents.** A group's own files (bylaws, minutes, budgets, financial
   reviews) belong to the Organization (§0d), with who can see each. Types
   could carry document templates (agenda, budget, tellers' report). Luxford's
   Documents page never got past "Coming soon", so this is a known gap.
7. **History of changes.** A simple log of who changed what and when (roles
   given and removed, settings changed, items completed). It's what lets a new
   board trust what they inherit, and it's needed for support.

Smaller, but worth deciding early:
- **Which roles show publicly**, e.g. a "Meet the board" list on the group's
  About page (Luxford had one). A flag on the role, never showing young members (§0c).
- **"Report a problem"** in the account bar, feeding the planned support
  tickets. Luxford had bug reports, and early users will find things.
- **Backups we've tested restoring,** for live's database, before real groups'
  data is there.

## After launch

What waits until after launch, and the future ideas: [PostLaunchTasks.md](PostLaunchTasks.md).
