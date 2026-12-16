# Roles

_Built 2026-12-15. Design history: md/LaunchFocus.md, "Roles by Organization Type"._

**Code defines actions. Data defines roles.**

## Actions

An action is something a person can do in a tool, e.g. "Create and edit events".
Each tool declares its actions as permission keys in its `ToolManifest`
(`EventHub.View`, `EventHub.Manage`), and its pages check only those keys
through `IToolAccess`. Adding an action is code; nothing else about roles is.

Each key has a `MinimumRole`: the access level that brings it by default.

The **Website** is part of Central Portal itself (`WebsiteManifest`, `IsCore`):
it's in every build, on for every group with a hosted site, and never shows
as a switch on a group's Tools tab. It declares its actions like any tool:

- `Website.PostContent` (Officer): post the newsletter, deadlines and calendar
  dates on Site admin's **Updates** tab (`/admin/content`). Anyone holding it
  sees **Post an update** in the account bar on the group's site.
- `Website.EditHomeBoxes` (Officer): add and change the home page's boxes on
  Site admin's **Menu & pages** tab.
- `Website.EditSchedule` (Officer): keep the Calendar's **Schedule** (Menu &
  pages → Calendar → Schedule): A/B or game days, read in the A/B and
  district calendars, and close a
  day for snow. Both the PTA and the school office keep them, so give it to a
  "School office" role too.
- `Website.EditPages` (Admin): add and change every page of every section
  (`/admin?tab=pages`, `/admin/pages/...`).
- `Website.EditMenu` (Admin): add, rename, hide, order and delete the menu's
  sections, and pick each section's **Roles that can edit**.

**Roles that can edit** (`SiteSection.EditorRoles`) lets a section's pages be
edited by people in chosen roles, without `Website.EditPages`: tick a
"Volunteer coordinator" role on Get Involved and they can change Get
Involved's pages and no others. The roles are data, picked per section; the
code only checks whether the person holds one of them (`WebsiteRights`). Only
sections of pages (and Members) have it; built-in ones (News, Calendar,
Contact) have no pages to edit.

## Roles

A role is a name, an **access level** (Member, Officer or Admin) and a list of
**extra actions** beyond what that level brings. People only get actions
through roles; no action is given straight to a person.

- **Premade roles** (`TypeRole`) come with an Organization Type, e.g. a PTA's
  President, Vice President, Secretary, Treasurer and Committee Chair. Edit
  them at Global Admin → Organization Types → (type) → **Roles**. They travel
  with the type's package, matched by **Key**: edit on live, and dev and stage
  get them with Copy from live (adds and updates, never removes).
- **A group's own roles** (`CustomRole`) are made on the group's **Roles** tab
  (Global Admin → Organizations → (group) → Roles). A group can't change a
  premade role. It uses one as is, ignores it, or copies it and changes the
  copy: **+ Add custom role** starts blank or from a copy of a premade role
  ("Start from"), and each premade role also has **Copy to our own**. (The
  type's own tab only makes premade roles: custom roles always belong to a group.)
- **A copy remembers the premade role as it was.** When the premade role
  changes later, the copy shows what changed (actions added or removed, a new
  level) with a tick box for each, and **Copy the ticked changes over**.
  Nothing changes by itself, and changes left unticked aren't offered again.
- **An access level on its own** can still be given (Member, Officer, Admin).

Premade roles are per type only for now. A council offering roles to the
groups under it would need a `ParentAccessGrant` and isn't built.

## Who holds a role

`OrganizationRole` rows: a person, a group, an Operational Cycle (or none, for
**ongoing**), and one of an access level, a premade role or one of the
group's own roles. Add and remove them on the group's Roles tab → People. The
person needn't have signed up: a new email gets a Person record (with the name,
if given) shown as "hasn't signed in yet", and their account connects to it
when they first sign in with that email (`PersonLookup`). Their first sign-in always
shows the profile step (the group's name filled in, to confirm), then the groups
that added them, with links to each group's site or public page. A person's roles in every group are on the
User Directory pop-up.

## Cycles

One row per cycle: a Treasurer for two years has two rows, so the group's
history of who held what stays.

- **Cycles make themselves.** A type that "Repeats every year" (its Operational
  Cycles tab: name, start date, label style) gets the running cycle and the
  next one made at startup (`CycleService.EnsureRepeatingCyclesAsync`). PTA is
  a School Year starting July 1. Types that don't repeat add cycles by hand or
  have none.
- **Nothing lapses by date alone.** A group's roles count from the latest cycle
  that has started *and* has assignments (`RoleTerms`). So when July comes, last
  year's board keeps working until the group presses **Start 2026-2027** on its
  People tab and ticks who carries on (`RoleService.StartCycleAsync`); no one is
  locked out over the summer. New roles go into the cycle that counts.
- **Next year early.** In the last 60 days, a group can set up next year's
  roles; they count once that cycle starts.
- **Ongoing roles** (no cycle) always count and are never asked about at
  rollover: a Principal or staff, who stay in place year to year. (From the inbox, 2026-12-15: "a flag to be outside the cycle until changed … a principal or staff doesn't really change per cycle". Their membership is still per cycle when membership records come; ongoing applies to the role only.) A premade or
  own role can be marked "Not renewed each cycle" so it is given as ongoing by
  default; the person can still be given it for one cycle instead.
- **Only the main cycle.** When a type repeats, roles and memberships follow
  that yearly cycle only (`OrganizationType.IsRoleCycle`). Its other kinds of
  cycle are for programs and events: a pool league (APA) has a calendar-year
  membership and Spring, Summer and Fall sessions, the Fall one running past
  New Year. Roles ignore the sessions; a type that doesn't repeat uses all its cycles.
- **Adding a cycle suggests the next one** of its kind (`CycleSuggestion`): the
  main cycle from its yearly pattern; a rotation seen a year before (Spring
  after Fall, on last year's dates, so breaks and seasons that cross New Year
  carry over); otherwise the usual length, gap and start weekday (nine-week
  sessions on Mondays), with "Session 4" after "Session 3".
- A type with no cycles gives every role as ongoing. A cycle anyone holds a role
  in can't be deleted.

## How code uses roles

| Question | Answered by |
|---|---|
| Can this person do X here? | `IToolAccess`: the keys their level brings, plus their roles' actions in this group. Never a role's name. |
| What level are they? | `SiteRoleResolver`: the highest of their levels and their roles' levels. A parent group's Admins reach a child only through an Administrative `ParentAccessGrant`, as admins, without their roles' actions. |
| Who is the Treasurer? | `RoleService.HoldersAsync(group, "Treasurer")`, this cycle and ongoing: by the premade role's Key, including the group's copy of it, so renaming the copy to "Finance Officer" still works. For a type's processes, when built. |
| What do we call it? | The role's Name, from data. |

## Global Admin → Roles & Permissions

Only Central Portal's own roles (Global Admin, Portal admin) and how many
people hold each, with pointers to where groups' roles live. Premade roles
stay on each type's Roles tab and groups' own roles on each group's Roles
tab, so this page stays short however many tools and groups there are. The
actions each level brings show in the role form ("comes with Officer").

## Still to come

- Group admins managing roles from their own site's admin, not only Global Admin.
- The Website's page-editing action, with the page editor.
- `BoardPosition` (no UI, no rows) is replaced by roles and will be dropped.
- Roles per session (an APA team captain may change each session): a role
  could say which kind of cycle it follows. Not built; roles follow the main cycle.
- **Cycle kinds stay flat, not nested** (decided 2026-12-15). A session
  doesn't belong to a membership year: sessions cross the year boundary (APA's
  Fall runs into January), and some groups have sessions with no year or kinds
  that don't nest. Questions like "was this member paid up during this session"
  are answered by overlapping dates. When a second kind is really used, make
  kinds a list on the type (name, its own repeat pattern, whether roles follow
  it) instead of a name typed on each cycle. Check designs against several
  types (PTA, APA, a union, a civic league), not one.
- **The actions list will get crowded** once every tool a type uses adds its
  actions. The role form needs grouping by tool (collapsed, with counts and
  "all of this tool"), a search, and only the tools the type or group has on.
