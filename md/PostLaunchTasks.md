# Post-Launch Tasks

_Created 2026-12-16 from LaunchFocus.md: everything that waits until the first
real unit site is live ([LaunchFocus.md](LaunchFocus.md), its main goal). New
post-launch ideas go here; LaunchFocus keeps only what moves the launch
forward._

## Not yet (after launch)

- All Tools (SchoolCafe, GiveBacks import, Event Framework, Poll/Question/Meeting tools)
- Automatic newsletter import or Smore scraping
- A built-in translate button (rely on the browser's translate for now)
- Permission Groups (roles already moved to Organizations: md/OrganizationSites.md)
- Membership expiry per cycle (an option per Organization Type, using Operational Cycles)
- On-Prem profile, CueConnect, other org types' special features
- Content flowing down from parent groups to their child groups (any depth); its first case, a council's school calendar, is a launch task (LaunchFocus.md, "The Calendar")
- **Community Partners directory** (see below)
- **Tools for businesses and their customers** (auto repair Shop Queue,
  professionals' Appointments, Customer Portal, texting): see
  [SpecialToolsTasks.md](SpecialToolsTasks.md)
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

## Future idea: Site checker, and more of Site admin (asked 2026-12-17)

Site admin (`/admin`) has the website's parts today (Menu & pages, posts,
branding). After launch it gets the group's other admin work, e.g. a
**user list** (who has an account and a role here), next to "Manage your
group" above.

**Site checker:** a Site admin tab listing things that may need a look, each
with a link to fix it. Nothing is changed for you; each warning says what
it found and where. First checks:
- **Calendars that disagree** (LaunchFocus.md, "The Calendar"): a day on
  the group's own A/B calendar that a shown parent calendar marks closed
  ("Winter Break" in the School Calendar, but "A" in ours). Both still
  show on the website; the checker says which dates.
- Later: pages with no text, links that no longer work, posts past their
  date still marked current, a section with no one who can edit it.

Until it's built, the calendars show both and say nothing.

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

## Future idea: Ticketed events from GoFan on the calendar (asked 2026-12-17)

Jonathan: a school's GoFan page (Bayside Middle's is
`gofan.co/app/school/VA20293`) lists its ticketed events; could they show
on the group's calendar, each with a link to buy tickets?

- **No public feed or API found** (searched 2026-12-17). GoFan's own page
  loads its events in the browser from a private source; reading that
  isn't something to build on without GoFan's permission.
- **Ask first:** the school's athletics staff (who use GoFan HQ) or the PTA
  ask PlayOn/GoFan for a calendar feed or export for their school.
- **If one comes:** a GoFan tool (CLAUDE.md §6) that brings a school's
  events onto its calendar, each carrying its source, GoFan's id and a
  **Buy tickets** link (§0a), refreshed on a schedule.
- **Until then:** an officer adds the big games to the calendar by hand
  with their GoFan link.

## Future idea: Privacy and young members per Organization Type (asked 2026-12-17)

Jonathan wondered whether privacy and young members should be set per
Organization Type. Not every type has young members: some are adults only
(a workplace group, a bowling league), and there a group's footer link "How
Central Portal protects young members" doesn't fit.

- **A type says whether it has young members** (part of its package, like
  its levels). Adults-only types hide the Young members link and page on
  their groups' sites, and young-member sign-up (§0c) is off for them.
- **Privacy may vary by type** too: what a type collects (a grade, a Scout
  rank, a league handicap) could be listed in Central Portal's privacy page
  for that type's groups. Central Portal's policy stays the base; a type
  only adds to it, never weakens it.
- Today both pages are Central Portal's own, and on a group's site they say
  so (`HostPolicyNote`, built 2026-12-16).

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

## Future idea: Business websites with client logins (decided 2026-12-15)

> **Superseded 2026-12-22:** all business work (clients, schedules, check-in,
> customer logins and money owed) for auto repair shops and professionals now
> lives in Central Portal as Organization Types with tools. MoneyWeb stays
> personal money; moneyweb#121 moved to CentralPortal#4. See
> [SpecialToolsTasks.md](SpecialToolsTasks.md).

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
- **Proposals** (asked 2026-12-22): one or more per Organization on its
  Outreach tab, replacing the private files in `md/proposals/` (kept out of
  git, since prices like a founding rate are never advertised). Each has the
  offer (what's included, monthly price, how long the price holds, domain
  option), the proposal text (Markdown, like pages), a **status** (Draft,
  Sent, Accepted, Declined) with dates, and earlier versions kept. A
  **private link** lets the recipient read it on their phone, print it, and
  press **Accept**; accepting moves the stage to Setting up. Prices and terms
  live only in the database, seen only by Global Admin and that link.
  A **template per Organization Type** (PTA: free website; Auto repair shop:
  website plus Shop Queue) starts each one filled in.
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
