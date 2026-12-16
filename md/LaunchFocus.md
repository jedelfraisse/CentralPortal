# Launch Focus — First Real Unit Site (Middle School PTA)

_Created 2026-11-19. Read this before starting new work. If a task doesn't move an
item on the "Launch scope" list forward, it waits until after launch._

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
  pages has its own pages (`SitePage`), shown as its sub-menu. Built-in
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

## Not yet (after launch)

- All Tools (SchoolCafe, GiveBacks import, Event Framework, Poll/Question/Meeting tools)
- Automatic newsletter import or Smore scraping
- A built-in translate button (rely on the browser's translate for now)
- Permission Groups (roles already moved to Organizations: md/OrganizationSites.md)
- Membership expiry per cycle (an option per Organization Type, using Operational Cycles)
- On-Prem profile, CueConnect, other org types' special features
- Content flowing down from parent groups to their child groups (any depth)
- **Community Partners directory** (see below)
- **New Central Portal logo.** The current mark (`gateway-logo` in the top nav)
  needs replacing. The home page redesign kept it as is.
- **Milestones and organizational memory** (the home page's "good standing"
  checklist, "Coming soon"). See CLAUDE.md §0b and the design below.
- **Organizer tools** shown as "Coming soon" on the portal home: meetings and
  minutes, membership and dues import, volunteer sign-ups, community partners, and
  board handoff.
- **Request-a-site flow.** The portal home lists "request a site for your own
  group" for signed-in users, but there's no flow yet, so there's no button.
- **Support inbox as tickets.** Treat email to `support@centralportal.org` as
  support tickets inside the app: a basic admin/developer view to read,
  reply to, assign, and close requests, so help requests don't get lost in a
  personal inbox. Do this after sign-in email works reliably.
- **"Break glass" admin access.** Partly done: the hidden `/email-repair` page
  (md/EmailRepair.md) fixes a wrong stored SMTP password without signing in.
  Other lockouts (e.g. the mail server itself is down) still need the
  local-run-with-server-keys routine.
- **Self-host the Plus Jakarta Sans font.** The portal home loads it from Google
  Fonts for now.
- **How Central Portal is funded** (see "Future idea: Funding Central Portal"
  below). Needs research first.
- **Outreach** to groups we'd like to bring on (see "Future idea: Outreach"
  below). A bare minimum is built.
- **Demo sites and "View as"** (see "Future idea: Demo sites and seeing
  each role" below).
- **Data rights: export and delete** for organizations and people (see
  md/DataRights.md). Design principles are set now; the features come next.

## Future idea: Manage your group from Central Portal

_Captured 2026-12-07. Post-launch._

**Sign in once** is built: links to a group's site from the Dashboard ("Your
groups", including people invited to preview a site) and from Global Admin go
through `/go/{siteId}`, which signs you in on arrival (`SignInHandoffService`).
A Global Admin counts as one on every site.

**Next:** a group's own admins (of an Organization, and later of an
Organization Type) run their group from Central Portal, not from the group's
site: e.g. pausing, retiring or bringing back their website, its address,
who has a role. Today only Global Admin can, through Global Admin →
Organizations. Likely a "Manage" area on the Dashboard per group, reusing the
Organization tabs with the Global-Admin-only parts (Outreach) left out, and
an Organization-Type admin role scoped through the type (no implicit cascade:
CLAUDE.md §1a).

## Future idea: Demo sites and seeing each role

_Captured 2026-12-07. Post-launch, not in scope now._

Two needs, one design:

- **Demos.** People should be able to try Central Portal (a group's site,
  its tools once built, its Organization Type's rules) without touching
  anything real, and I need sites to demo in front of someone without
  entering everything by hand first.
- **Seeing each role.** As roles are created, they need testing; and in a
  demo, I need to show what each person sees: "this is a confirmed member",
  "this is the President or VP", "this is the principal", "this is a visitor".

### Demo sites

A demo is an ordinary Organization with a hosted site, made from a template
and marked **Demo**. Nothing about it is special except that flag.

- **Two lifetimes, same thing underneath:**
  - **Showcase demos:** a few long-lived ones per Organization Type (a PTA,
    a troop, a team) that I use in meetings. A **Reset** button restores one
    to its template, so I can click around freely and put it back.
  - **Sandboxes:** someone's own demo site for a set time (about 2 hours by
    default), with a countdown. Then it deletes itself.
- **Every demo needs approval (decided 2026-12-07).** For now, nobody gets a
  demo on their own; I approve each one. That needs:
  - **A request form** for people signed in to Central Portal: who they are,
    their group and what kind (Organization Type), what they want to see,
    and how long they need it.
  - **A requests list** in Global Admin: pending, approved, declined, with
    the request details. **Approve** (choosing how long it lasts) creates the
    demo and lets the requester know; **Decline** takes an optional reason.
  - Later, maybe: approval happens automatically for short demos once the
    rest has proven itself.
- **Address:** `demo-<type>-<random>.centralportal.org`, e.g.
  `demo-pta-4k7q2.centralportal.org`. Wildcard subdomains already work
  (`*.centralportal.org` with SSL, as `baysidemspta` uses; stage's
  `*.centralportal.delfraisse.com` works without SSL), so no per-demo DNS
  or host setup is needed. No custom domains on demos.
- **Fill once, copy each time:** one rich template per Organization Type:
  newsletter, events, Good to Know, board roles, sample members. Dates are
  stored as offsets from today ("in 5 days"), so a demo always looks current.
  Tools, once built, carry demo data in their templates too.
- **Kept apart from real things**, all from the Demo flag:
  - Never in the directory, counts, Outreach or search engines (noindex).
  - A banner on every page: "Demo site: resets at 3:40 PM". This is the
    site notice (built 2026-12-08, `SiteNoticeService`): a demo is set to
    "Always show it" with its own wording, so it keeps the banner after the
    Portal-wide early-development notice is turned off.
  - No email, texting or anything that costs money or reaches real people.
    Sign-in for demo people goes through Central Portal (below), never codes.
  - Small upload limits.
  - Made-up people only, obviously fake names, and no young-member data
    (md/YoungMembers.md).

  The banner and the email block also stop a demo being used to pass off a
  fake site as a real group's.
- **Getting in:** once approved, the requester (signed in to Central Portal
  as themselves) becomes the demo's admin, sees it under "Your groups" on
  their Dashboard, and arrives through Sign in once (`/go/{siteId}`).
  One active sandbox per person; a cap on the total.
- **Deleting itself:** a small background task checks every few minutes for
  expired demos, with a check on each request as a backup (IIS can put a
  quiet app to sleep). Deleting uses the same "delete everything this group
  owns" path that data rights need (md/DataRights.md), which keeps that path
  tested.

### "View as": seeing each role

Two tools, because they answer different questions:

1. **View as (any site, admins only):** "show me this page as a Member / an
   Officer / a visitor / not signed in." It only ever **narrows** what you
   see: the site treats you as that role for your session, under a banner
   ("Viewing as: Member. Back to your own view"). It can't widen access, so
   it's safe on live sites, and it's how new roles get tested as they're
   built. Global Admins can use it on any site.
2. **Demo people (demo sites only):** each demo comes with made-up people,
   one per role the type defines: Jordan Rivera (member), Sam Lee
   (President), Pat Morgan (VP), Dr. Casey Grant (principal), Alex Kim
   (visitor). The demo's admin can **switch to** any of them from a menu,
   and is really signed in as that person, so actions work as that person:
   an RSVP, a sign-up, reading members-only pages. Switching back returns
   to their own account. Only on Demo organizations, and only to that
   demo's own made-up people, never a real account.

**Roles come from the Organization Type.** Today's roles are fixed
(`SiteRole`: Viewer, Member, Officer, Site admin) plus `CustomRole` and
`BoardPosition`. "President", "VP" and "principal" are titles a type
defines, not platform roles, and different types have different ones
(Scoutmaster, Captain). As roles move to the Organization model and
Permission Groups (CLAUDE.md §1a, §2), each type lists its roles, and both
the View as menu and the demo people are generated from that list, so a
new role is testable and demoable the day it's added.

### Order

1. View as, on any site (useful right away for testing roles).
2. Showcase demos with Reset, for a PTA first.
3. The demo request form and requests list, then approved sandboxes with
   expiry, once the showcase template is solid.
4. Demo people per role, once roles come from the Organization Type.

## Future idea: Pages for one Operational Cycle (asked 2026-12-16)

From the inbox: some pages hold only for one cycle. The dress code may
change for 2027-2028, but families still need 2026-2027's until that year
ends. Nothing in the data does this yet (pages have "Last checked", not a
cycle). Recommendation:

- **Each page is "Always" (the default) or for one Operational Cycle**
  (`SitePage.OperationalCycleId`, null = always), picked from the group's
  own cycles (its type's words: "School year 2027-2028", "Season").
- **Visitors see what holds now:** an Always page, or one whose cycle is
  running. A page for the next cycle stays hidden until its cycle starts,
  then takes over by itself; the old one leaves the website when its cycle
  ends.
- **Same address, no broken links:** next year's version shares the page's
  address, and whichever holds now answers it. Editors get **Make next
  year's version** on a page: a copy for the next cycle, to change ahead of
  time. In the list they see both, tagged "2026-2027" and "Starts
  2027-2028".
- **Past versions are kept,** not deleted: last year's dress code is part
  of the group's record (§0b organizational memory), shown to editors
  under "Earlier years".
- The same "for one cycle" choice fits home page boxes and, later, posts
  and roles' handoffs. Not needed for launch; build it before the first
  school year rolls over (by July 2027).

## Future idea: Milestones and organizational memory

_Captured 2026-12-05 (expands the "good standing" checklist). Post-launch, not in scope now._

Many groups lose their processes and deadlines whenever leaders change. Central
Portal should hold them, so a new board inherits what the old one knew.

- **Templates per Organization Type:** milestones, checklists, rules and
  recurring processes, e.g. PTA: membership drive, budget approved by members,
  mid-year financial review, annual filings, officer elections; Scouts:
  recharter. Each has a due date **relative to an Operational Cycle** ("30 days
  after the school year starts"), reminders before it, and an escalation after.
- **Instances per Organization per cycle:** generated each cycle from the type's
  templates, recording who owns it, the due date, reminders sent, completion,
  notes and attachments. Last year's record is the handoff to next year's leaders.
- **Escalation:** overdue items can notify the group's own admins, and a parent
  organization (e.g. a council) **only where a `ParentAccessGrant` allows it**,
  never by implicit cascade.
- **Not tied to a platform:** an item can be completed by hand, or marked done
  by an integration (e.g. a membership import) per CLAUDE.md §0a.
- Organizer tools (meetings and minutes, board handoff) build on the same records.

## Future idea: Events with RSVPs

_Captured 2026-12-05. Post-launch, not in scope now. Likely the Event Framework / `EventTool` core (ToolsArchitecture.md)._

Example: a youth pool group plays every other Sunday. A guardian adds their young
player (a name, and the member number if the group uses one), then signs in and
RSVPs for each match date as it comes up, plus any other events. The organizer
sees who's coming and can plan tables, teams, drivers and supplies.

- **Recurring series:** "every other Sunday" within an Operational Cycle (the
  season), with skipped dates (holidays) and one-off changes. Each date is its
  own occurrence with its own RSVPs. Plain one-off events work the same way.
- **RSVP per Person, per occurrence:** going / not going / maybe, with an
  optional note ("arriving late"). An optional RSVP-by deadline and an optional
  capacity, with a waitlist.
- **Guardians answer for their young members** from their own login, all on one
  screen ("Sunday 12/14: Alex going, Sam not going"). A teen with their own login
  answers for themselves, and any linked guardian sees and can change it. Adults
  can RSVP for themselves too (volunteers, drivers).
- **Reminders:** "RSVP needed by Friday" to whoever answers for each member
  (guardian or teen), and a reminder the day before for those going.
- **Organizer view:** counts per date, and names for the group's leaders only.
  Young members' names never show to other families or the public
  (md/YoungMembers.md).
- **Not tied to a platform (§0a):** an event or RSVP can come from another
  system and carries its source.
- **Two views of the same records** (inspired by youth sports apps a coach and
  parent has used):
  - **Family view:** "my players". See each young member, sign them up for a
    season or program, RSVP, and see their schedule.
  - **Leader view:** "my team". See the roster, attendance, games, practices and
    other events, and who's coming.
  Season/program sign-up and attendance would be tools built on the same
  Person, guardianship and event records.
- **Adults too:** the same works for adult leagues, e.g. a pool team in a
  league like APA. The team gets its own page (a level under its league or
  division, in that Organization Type's own words). The captain invites
  players by email or link; players RSVP to matches themselves, with no
  guardian.
  - The team page is the team's own, not the league's official site, so the
    league's name is shown for identification only.
- **Fees: tracked, never processed.** The leader sets what's owed (season
  dues, weekly match fees) and marks each person paid; the system shows who
  has paid, who still owes and the history. Money moves person to person: we
  recommend peer apps (Venmo, Cash App, PayPal, Zelle) or cash, and the
  leader can show their own payment handle or link on the fee page. We never
  take payments or hold money.
- **Standalone teams under a "Team Tracking" umbrella:** a team can use just
  the team management tool (RSVPs and/or fee tracking per date) without its
  league or division being on Central Portal.
  - **"Team Tracking"** is one public parent Organization explaining the
    service. Each team is a child Organization (no hosted site) with the tool
    turned on, using a simple Organization Type such as "Team" (its words set
    on the Terminology tab).
  - **Asking for a team:** a signed-in user fills in a short request that
    creates the team as `Pending`. The requester becomes its leader once it's
    approved (by the Team Tracking admins at first; maybe automatic later).
  - **Listed or not:** each team chooses `Public` (shown in the Community
    Directory) or `Private` (not listed; only invited members find it).
  - **Privacy:** Team Tracking's admins approve teams but see nothing inside
    them (roster, RSVPs, fees) unless a team grants it through a
    `ParentAccessGrant`. Nothing cascades from parent to child (CLAUDE.md §1a).
  - **The league** a team plays in (e.g. APA) is text and a link only, not a
    parent Organization.

## Future idea: Community Partners directory

_Captured 2026-11-19 as "Fundraising Partners"; reframed 2026-12-05. Post-launch, not in scope now._

**Framing:** a PTA isn't a fundraiser. Its purpose is to bring parents and
teachers together for children, and to connect families, schools and the wider
community. The portal presents this as **community partners**, not fundraising.
Spirit Nights are one kind of partnership among several: sponsorships, volunteers
and expertise (career days, workshops), donated space or supplies, and joint
community events.

Central Portal could host a directory of local community partners, focused on
small businesses and organizations near each group but open to anyone.

**Example:** "Big Apple Pizzeria" partners with Central Portal to run a "Spirit
Night". The school community is invited to order from the business on a set night,
and the business donates x% of those sales to the group.

**What the platform adds:**
- **Directory:** businesses near a group, with what they offer (percentage, which
  days, any rules such as mentioning the school or using a flyer or code).
- **Scheduling:** many businesses don't want to manage dates. Central Portal (or the
  directory) can handle requests, avoid two schools claiming the same night, and run
  a recurring weekly rotation across schools.
- **Promotion:** a booked Spirit Night shows up automatically on the unit site as a
  PTA-tagged item in Coming Up.
- **Follow-up (later):** a record of results, such as the amount raised, to help the
  group and the business decide whether to repeat it.

**Fit:** This would likely be a Tool (per ToolsArchitecture.md), plus a portal-level
directory of businesses shared across Organizations. It also gives Central Portal a
reason for businesses to know about it, which supports the "who do we serve" story.

**Already possible at launch:** a volunteer can post a Spirit Night by hand as a
PTA-tagged Coming Up event. No new work is needed to support the basic case.

A new idea gets in before launch only if it helps a parent answer one of the
unit site questions above.

## Future idea: Workplace groups, unions and buying groups

_Captured 2026-12-15 from the inbox. Post-launch, not in scope now._

**Jonathan's note:** "Business is a group. Employees need tools too. While there
are many, many tools out there, I am sure there might be a gap for Business
Groups somewhere. We could even make it for Unions. We could also do a buying
group, shared prices of other stores, etc. Nothing too fancy, as the market for
some of it is already full."

**Claude's thoughts:**

- **The model already fits.** Each of these is just a new Organization Type with
  its own words and levels (CLAUDE.md §1a), not new architecture. A union local
  under a district council under an international union is the same shape as a
  school PTA under a council under a state PTA.
- **Where the gap is:** not the business itself, which is well served by HR,
  payroll and chat tools. The gap is the **volunteer-run groups inside a
  workplace**: social committees, charity and giving campaigns, employee
  resource groups, sports and hobby clubs. They have the same problem as a PTA.
  Leaders change every year or two, and what they know leaves with them. That's
  §0b (organizational memory) exactly, and the home page's "groups that run on
  volunteers" still holds.
- **Unions fit best of the three.** Locals are run by elected volunteers, with
  officers who change, elections, meetings and minutes, dues, and yearly filings
  (in the US, reports to the Department of Labor). All of that is the Milestones
  idea above.
- **Ground rules unions would need:**
  - Union membership is sensitive personal data (a special category under GDPR),
    so it gets md/DataRights.md's strictest handling.
  - A union must be fully separate from any employer. It is never a child of a
    business Organization, no `ParentAccessGrant` ever joins them, and nothing
    about who belongs is ever visible to an employer.
  - Grievance case tracking (stewards' work) is the most sensitive part. Leave it
    out unless a union asks and we're sure we can protect it.
- **Buying groups:** comparing prices across stores is a crowded market, as you
  said. A lighter version that fits any group is a **Member perks** list:
  discounts a group's members get (a local business gives PTA families 10% off).
  It sits naturally next to the Community Partners directory above, and works for
  PTAs, unions and workplace groups alike.
- **Funding link:** businesses can pay where volunteers can't. An optional paid
  plan for workplace groups could help keep Central Portal free for volunteer
  groups (see Funding Central Portal below).

**Neighborhoods (added 2026-12-15):** an HOA, a civic league or just a
neighborhood may want to share local businesses **and people who do things**:
the handyman everyone uses, a lawn service, a sitter, a plumber who answered on a
Sunday. That's the Community Partners directory widened from "businesses that
help the group" to "who we'd recommend to each other". Things to settle when it's
built:

- People listed are private individuals, so they're listed only with their own
  OK, can ask to be removed, and are covered by md/DataRights.md.
- Recommendations, not reviews: no star ratings or complaints about named people.
- Shown to the group's members only, unless the business itself asks to be public.

**Decided 2026-12-15:**

1. **Organization Types get the same treatment as tools** (status, shown or
   hidden, copied from live). Built 2026-12-15: md/OrganizationTypes.md.
2. **Member perks** waits.
3. **Workplace group** and **Labor union** (levels: International union,
   Council, Local) are in as **hidden** Concept types (done 2026-12-15).
4. Talk to one real union local or workplace committee before building anything
   for them, as Luxford PTA is the real first user for the PTA side.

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

## Future idea: Business websites with client logins (decided 2026-12-15)

_From a talk about a house cleaner's clients:_ a one-person service business
(house cleaner, tutor, dog walker) keeps its **clients, schedule, visit timers
and money owed in MoneyWeb** ("Clients & Work", jedelfraisse/moneyweb#121,
optional and free for now). The money stays in MoneyWeb.

If the business wants **a website with client logins** (clients see their
visits and balance, maybe book), that website comes from Central Portal: a
business is an Organization of a new type, its clients sign in as People, and
the site shows what MoneyWeb holds for them. Without client logins, the
business just uses money.delfraisse.com and needs nothing here.

Open questions for when it's built: how Central Portal reads MoneyWeb's
records for a client (an integration tool, §6, with source per §0a), and the
type's words ("Clients" rather than "Members").

**Paying for services:** anything paid, for any delfraisse.com project
(Central Portal, MoneyWeb, others), is paid at **delfraisse.com**, one place.

## Future idea: Funding Central Portal

_Captured 2026-12-05. Post-launch; needs more research before any decision._

**Goal: free for groups to use.** Some platforms charge each unit a fee. Central
Portal should stay available without really costing a group anything.

**Main idea: sponsors of Central Portal itself.** Community partners (see the
directory idea above) could sponsor the platform, not just one group, and be
recognised on the portal with tasteful sponsor messages or ads.

Ground rules (to check during research):

- **In good taste:** no pop-ups, auto-play or anything that gets in the way of
  what a page is for. A sponsor message never looks like part of a group's own
  content.
- **No ads where young members are** (md/YoungMembers.md), and no ad tracking or
  behaviour-based targeting anywhere. Ad networks that profile visitors are out;
  a sponsor's message is shown the same to everyone.
- **Sponsoring the platform buys no say** over any group, and no access to
  members or their data.
- **Groups could opt out** of platform sponsor messages on their own pages.

Open questions for research: whether to show sponsor recognition only or real
ads; which pages carry them (portal pages only, or unit sites too); how other
free community platforms fund themselves (donations, grants, a nonprofit or
fiscal sponsor, an optional paid tier for extras); and what running costs
(hosting, email sending) need to be covered.

## Future idea: Outreach

Keeping track of groups we're reaching out to about joining Central Portal or
getting a website: a small pipeline of our own, like a CRM, without assuming
HubSpot or any other tool (CLAUDE.md §0a).

**Built (bare minimum):** an **Outreach** tab on each Organization (Global Admin
only) with a **stage** (Not tracking, Prospect, Contacted, Interested, Setting
up, Active, Not interested), a **next follow-up** date and free-text **notes**.
The Organizations list shows the stage as a badge and can filter to "Being
tracked" or "Follow-ups due". A prospect we don't want listed yet is set to
Directory Visibility **Private**; outreach and listing are separate on purpose.

**Ground rules:** it's our data about them, not theirs. It never appears on
the group's page or to its members, and it's separate from their member list.
Contact details we keep are personal data, so they're covered by export and
deletion (md/DataRights.md).

**To build on it:**

- **Contacts:** the people we talk to (name, role, email, phone), separate from
  the group's public contact in its Info.
- **A notes log** of dated entries recording who wrote each, instead of one text
  box; later, logging emails sent from Central Portal automatically.
- **Owner** per group, when more than one person does outreach.
- **Import as prospects:** an option on Import a list to add rows as Private
  prospects (e.g. all 78 Virginia Beach schools in one go).
- **A "Follow-ups due" reminder** on the Global Admin overview, and an email
  digest.
- **Hand-off:** when a prospect becomes Active, offer to create its website
  (Website & branding tab) and invite its first admin.
- **A CRM integration** as a Tool, if we ever use one, with records carrying
  their source.
