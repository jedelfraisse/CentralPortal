# One Organization Site at Every Level

_Decided 2026-12-07. **Built 2026-12-08** (all four steps); kept as the record
of what changed and why. Deploy notes at the end._

## The decision

Central Portal has exactly two kinds of website:

1. **The Portal**: Central Portal's own public pages and the generic admin
   (Global Admin, Dashboard, sign-in).
2. **Organization sites**: one group's own website, **at any level**: a PTA
   unit, a council, a state PTA, a Scout troop, a league, a team. Every
   organization site uses the same layout and the same pages.

What an organization site shows comes from **its Organization** (its type's words,
whether it has child groups, which features are switched on), never from a
fixed level. There is no Division layer any more: no `DivisionLayout`, no
`DivisionPages/`, no `SiteType.Division`/`LocalUnit`.

Why: the Organization model already supports any depth (Organization Types
define their own Levels; Organizations link parent to child at any depth;
CLAUDE.md §1a). Only the websites assumed two levels. Adding a site type per
depth would mean another layout and page set each time.

### Naming (use these everywhere)

Code and admin say **Organization**, matching the entity and Global Admin →
Organizations / Organization Types. Pages people read say **group**, or the
type's own words ("school", "troop"), as they already do ("Your groups",
"Find your group").

| Concept | In code and docs | On pages people read |
|---|---|---|
| A group's website | **organization site**: `SiteType.Organization`, `OrganizationLayout`, `OrganizationPages/`, `OrganizationHome` | "the group's site", or its name |
| The groups under a group | **child organizations**: `Terms.ChildLevelPlural` | the type's words: "Our Schools", "Our Troops" |
| Central Portal's own site | **the Portal**: `SiteType.Portal`, `PortalLayout`, `PortalPages/` | Central Portal |

- **Not "Group" in code names:** CLAUDE.md §2 uses Groups for Permission
  Groups (bundles like Unit Admins), and §1 says "Group" is never a site type.
- **Not "Org" abbreviations in type names:** existing classes use the full
  word (`OrganizationService`, `OrganizationLevel`); `orgId` style is fine
  for variables.
- Never "Division" or "Local Unit" in new code or text. (Parents never saw
  them anyway: md/LaunchFocus.md.)

## Before (what had to change)

About 50 places in 16 files branch on `SiteType.Division`/`LocalUnit` or
`SiteContext.IsDivisionContext`/`IsUnitContext`:

| Where | What it does today |
|---|---|
| `Layout/SiteLayoutSelector.razor` | Picks `DivisionLayout` or `UnitLayout` |
| `Layout/DivisionLayout.razor`, `wwwroot/CityWideLayout.css` | The older Division masthead/menu/footer (hardcoded Programs, Awards, Sponsors, State/National PTA links) |
| `Layout/UnitLayout.razor` | The new site frame (menu from `UnitLayout.MenuItems`, pinned menu and footer) |
| `SharedPages/Home.razor` | Picks `DivisionHome` or `UnitHome` |
| `DivisionPages/` | `DivisionHome` (`/division/overview`), `LocalUnits` (`/localunits`, Division only), `Programs` (`/cityprograms`, block-rendered pages), `Only` |
| `UnitPages/` | `UnitHome`, the standard pages (News, Calendar, Get Involved, Good to Know, About Us, Contact, Members), `GroupPage`, `VisibilityTag` |
| `SiteEngine/Entities/SiteTheme.cs` | A Local Unit with unset colors inherits from its parent Division **site** (`Site.ParentSite`) |
| `Services/SiteRoleResolver.cs` | A DivisionAdmin role on the parent **site** cascades to its units |
| `Services/SiteAdminService.cs` | Creating a site: Division vs Local Unit, parent site must be a Division; school crest only on Local Units |
| `Services/DashboardService.cs` | Counts and directory lists split by Division/Local Unit |
| `GlobalAdmin/WebsitePanel.razor` | "Division (has groups under it)" / "Local Unit" picker when creating a site |
| `GlobalAdmin/SiteDetail.razor`, `SiteRow.razor` | Branding preview and footer text differ by type; "Local Unit" label |
| `PortalPages/UnitSites/Details.razor` | Directory stub shows Division vs Local Unit |
| `Dashboard/MembershipsBox.razor` | "Local Unit" fallback label |
| `Authentication/PasswordlessSignInService.cs` | Membership lookup only on Division/Unit context |
| `SiteEngine/Data/SeedData.cs` | Organization backfill by site type |
| `Layout/SiteShellLayout.razor`, `/dev/layout-preview` | An earlier generic shell (md/Layout.md), never wired in |

Roles: `SiteUserRole` (`SiteEngine/Identity/`) holds `SiteId`, `SiteUserId`,
`Role` (`SiteRole`), `CustomRoleId`, `SchoolYear`, start/end, primary contact.
`CustomRole` and `BoardPosition` are site-scoped too. Global Admin is
`SuperAdmin` held on the Portal site.

## Step 1: One layout for every organization site

- Rename `UnitLayout` → **`OrganizationLayout`** (and its CSS);
  `SiteLayoutSelector` returns `PortalLayout` for the Portal and
  `OrganizationLayout` for everything else.
- **Child groups in the menu:** when the site's Organization has listed child
  Organizations, the menu gets **"Our {ChildLevelPlural}"** (e.g. "Our
  Schools") right after Home, linking to the child-groups page (step 2).
- **Footer:** quick links come only from the Organization's links
  (`OrganizationLink`). The hardcoded State PTA / National PTA links and the
  "PTA trademarks are acknowledged" line go: a PTA adds those as its own links
  (CLAUDE.md §0a).
- **Logos:** every logo field (generated, variant, school crest, district,
  partner) and the banner are available on every organization site; the
  masthead shows whichever are set. One sizing rule (the current one), so
  `LogoBoxStyle` per-logo sizing can retire unless a real site needs it.
- **Delete** `DivisionLayout.razor` and `wwwroot/CityWideLayout.css` (check
  for other users of its classes first, e.g. `.unit-home-card`, `.city-*`).
- **`SiteShellLayout` / `HeaderLayoutStyle`:** fold what's useful (Inline vs
  Stacked masthead) into `OrganizationLayout` or retire it; don't keep two generic
  shells. Update md/Layout.md to match.
- **Global Admin branding preview** (`SiteDetail.razor`): one preview, the
  organization-site one.

## Step 2: Pages and home page from data

- Move `UnitPages/` → **`OrganizationPages/`** (namespace follows).
  `DivisionPages/` goes away. `GroupPage.razor` (the shared page frame)
  becomes `OrganizationPage.razor`.
- **Child groups page:** `/localunits` becomes **`/our-groups`** (keep
  `/localunits` as a second route so old links work), shown on any
  organization site whose Organization has child organizations, titled in the type's words. Reuses
  `LocalUnits.razor`'s directory cards.
- **Home page:** `UnitHome` → **`OrganizationHome`**, for every level. Add an **"Our
  {ChildLevelPlural}"** section (a few cards plus "See all") when the group has
  child groups. `DivisionHome` goes.
- **Programs:** `/cityprograms` (block-rendered pages) becomes a feature any
  group can switch on, not a Division page. Look at what it actually renders
  first; if nothing real uses it, drop it rather than port it.
- **Awards, Sponsors** (dead `#` links today): drop. They come back later as
  features or Tools if wanted.
- **Content flowing down:** an organization site can also show items its parent
  groups posted for their children (walking up `ParentOrganizationId`, any
  depth). Post-launch on its own (PostLaunchTasks "Not yet"); just don't design
  anything that assumes one hop.
- `SharedPages/Home.razor`: Portal → `PortalHome`, otherwise `OrganizationHome`.

## Step 3: Roles belong to Organizations

Membership moves from `Site` to `Organization` (CLAUDE.md §1a said this was
analysis-only; this is it).

- **Organization roles:** `SiteUserRole.SiteId` → **`OrganizationId`** (same table, or
  a renamed `OrganizationRole`; pick one name and use it everywhere).
  `CustomRole` and `BoardPosition` move to the Organization too. Backfill each
  row from its site's Organization (`Organization.SiteId`). A group without a
  website can then have members and roles, as the model always intended.
- **Platform roles stay off Organizations:** the Portal isn't an Organization
  (deliberately, §1a). Global Admin (`SuperAdmin`) and Portal admin move to a
  small **platform role** home (e.g. `PlatformRole`: user, role), backfilled
  from the Portal site's rows. `SiteRoleResolver` keeps "a Global Admin counts
  as one on every organization site".
- **No implicit cascade:** the DivisionAdmin-on-parent cascade in
  `SiteRoleResolver` is replaced by **`ParentAccessGrant`** (Administrative),
  at any depth. To keep today's behavior, the migration **creates an
  Administrative grant for each existing Division → Local Unit pair** where
  someone holds DivisionAdmin, so the access becomes explicit and visible.
  `SiteRole.DivisionAdmin` then retires (map existing holders to `SiteAdmin`
  on their own Organization).
- **Resolving a role on a site** = the role on the site's Organization, plus
  any Administrative grant from an ancestor where the person is an admin, plus
  Global Admin. Update `SiteRoleResolverTests` (the cascade tests become grant
  tests) and keep the "roles don't lapse at a school-year boundary" test.
- **Callers:** `SiteLayoutBase`, `SiteAdmin.razor`, `Members.razor`,
  `UnitHome`, `DashboardService.GetMembershipsAsync` ("Your groups" lists
  Organizations; sites with a website get **Open site** via `/go/{siteId}`),
  `MembershipLookupService`, `PasswordlessSignInService`,
  `LoginTrackingService`, Global Admin Users/role pages.
- **Out of scope for this step, but don't block it:** splitting Person from
  Account and guardianship (CLAUDE.md §0c, md/YoungMembers.md), and
  `SchoolYear` → Operational Cycles. Keep the role row shaped so a `PersonId`
  can replace `SiteUserId` later without another re-key.
- **Data rights:** update md/DataRights.md's "What we hold" (`SiteUserRoles`
  row) to the new table names.

## Step 4: Retire the old site types

- `SiteType` becomes **`Portal = 0, Organization = 3`**; a migration sets
  every Division (1) and Local Unit (2) row to Organization. (New value rather than reusing
  1 or 2, so nothing old silently means the wrong thing.)
- Remove `SiteContext.IsDivisionContext`/`IsUnitContext`.
- **`Site.ParentSiteId`** goes: a site's parent is its Organization's parent's
  site. `SiteTheme` color inheritance follows the Organization chain (nearest
  ancestor with a site and a set value), any depth.
- **Creating a website** (`WebsitePanel`, `SiteAdminService
  .CreateSiteForOrganizationAsync`): no Division/Local Unit picker; whether a
  level may have a site is `OrganizationLevel.IsSiteEligible`.
- **Directory and counts** (`DashboardService`, `/unit-sites`,
  `UnitSites/Details`): by Organization and level (type's words), not site
  type. Global Admin stats: "organization sites", optionally split by level.
- **SeedData:** the backfill branches on site type; simplify or retire it
  once every site has an Organization (it should already).
- Rename leftovers (`SiteRow.KindName`, "Local Unit" labels) to the type's
  level name via `TerminologyService`.

## Docs to update when done

- **CLAUDE.md:** §1 (only the Portal and organization sites; drop "Portal → Division →
  Local Unit"), §1a (roles now Organization-scoped; ParentAccessGrant
  replaces the cascade), §7 (`PortalPages/`, `OrganizationPages/`, `SharedPages/`),
  the `SharedPages/Home.razor` section, and the PortalHome wording about
  "Division → Local Unit structure" (describe groups at any level instead).
- **PortalHome "How it works"** and `/portal-tools` / directory text that say
  Division or Local Unit.
- **md/Layout.md:** `OrganizationLayout` is the shared layout; remove the Division
  references.
- **md/LaunchFocus.md, md/Summary.md:** any Division/Local Unit wording.

## Checks

- Bayside (`baysidemspta`) looks and works the same after step 1, apart from
  any wording.
- A Division site (e.g. a city council of PTAs) renders with `OrganizationLayout`,
  shows "Our Schools" in its menu and home page, and its old `/localunits`
  link still works.
- A three-level chain (state → council → school) shows the right child groups
  at each level and inherits colors down the chain.
- Someone who was DivisionAdmin can still administer each unit, now via a
  visible grant; removing the grant removes the access.
- Tests: role resolution (grants at any depth, Global Admin everywhere,
  no cascade without a grant), the Organization backfill, and the
  `SiteType` migration.
- Deploy through stage first: steps 3 and 4 carry data migrations.

## What was built (2026-12-08)

- **Step 1:** `OrganizationLayout` (was `UnitLayout`) for every organization
  site; menu from `OrganizationLayout.MenuItemsFor(terms)`, with "Our
  {children}" after Home when `SiteTerms.HasChildren`. Footer quick links only
  from `OrganizationLink`. Every logo on every site, one sizing rule.
  `DivisionLayout`, `CityWideLayout.css`, `SiteShellLayout`,
  `/dev/layout-preview`, `HeaderLayoutStyle` and the per-logo sizing columns
  are gone. Global Admin's branding preview mirrors `OrganizationLayout`.
- **Step 2:** `OrganizationPages/` (was `UnitPages/`), `OrganizationPage`
  (was `GroupPage`), `OrganizationHome` (was `UnitHome`) with an "Our
  {children}" section, `/our-groups` (and `/localunits`) via `OurGroups` and the
  shared `ChildOrganizationCards`. `DivisionHome`, `Only` and `Programs`
  (hardcoded test data, nothing real used it) are deleted; Awards/Sponsors dropped.
- **Step 3:** `OrganizationRole` (table `OrganizationRoles`; same Ids as the old
  `SiteUserRoles` rows), `PlatformRole`, and Organization-scoped `CustomRole` /
  `BoardPosition`. `SiteRoleResolver`: own roles, plus `SiteAdmin` through an
  Administrative grant from an Organization the person administers (any
  depth, no chaining), plus Global Admin everywhere. `SiteRole` values are
  explicit; 4 (DivisionAdmin) is retired. "Your groups" lists Organizations.
  Migration `MoveRolesToOrganizations`.
- **Step 4:** `SiteType` is `Portal = 0, Organization = 3`; `Site.ParentSiteId`
  is gone (`SiteAncestry` walks the Organization chain into
  `Site.AncestorSites` for theme inheritance); no site-type picker when
  creating a website; stats by level. `SeedData.BackfillOrganizations` is
  retired (a fresh install seeds the PTA type with Council and School levels).
  Migration `RetireDivisionSiteTypes`.

## Deploy notes

- **Stage first, with a backup.** Both migrations move data and their `Down`
  refuses to run: restore from backup to go back.
- Both stop with a clear error (and change nothing) if any website, role,
  custom role or board position belongs to a site with no Organization. Fix
  by linking the site under Global Admin → Organizations, then redeploy.
- `MoveRolesToOrganizations`: Portal roles become `PlatformRoles` (Global
  Admin, Portal admin); each Division → Local Unit pair where someone held
  DivisionAdmin on the Division gets an Administrative grant (an existing
  grant between them is raised to Administrative); DivisionAdmin and a
  SuperAdmin held on a group's own site become SiteAdmin there.
- `RetireDivisionSiteTypes`: a parent link only the site had
  (`ParentSiteId` set, Organization parent empty) is copied onto the
  Organization before the column goes.
- Not run locally (LocalDB wouldn't start on the dev machine): verify on stage
  that Global Admin still works, a former DivisionAdmin can administer each
  school (Global Admin → Organizations → the council → grants lists them), and
  Bayside looks the same.

