# **CLAUDE.md (Updated with Generic Portal + Rich PortalHome Requirements)**

# Central Portal — Architecture & Conventions

These rules govern all scaffolding, page generation, navigation, permissions, and terminology for this project. Apply them to all future code suggestions unless the user explicitly overrides them.

## **0. Project Identity (Important)**

The system originally began as a **VBPTA‑specific portal**, but has now evolved into a **generic portal for groups at any level** designed for:

- PTA groups  
- school organizations  
- booster clubs  
- councils  
- community groups  
- any future organization, at any depth (a school under a council under a state)  

The **Portal site** is the neutral, central hub that introduces the platform, explains its purpose, and guides visitors to groups, their sites, and tools.  
It must **not** be branded as any single organization (e.g., “VBPTA”) — it's now called **Central Portal**.  
It must feel **inclusive**, **organizational**, and **open to all groups**.

**In short: Central Portal is an operational hub and organizational memory for community groups — not just a CMS, intranet, volunteer system or event system.** Two principles follow from that; check every design against them.

### **0a. Don't assume a specific external platform**

Groups use different tools — GiveBacks, SignUpGenius, Scoutbook, Eventbrite, Membership Toolkit, Google Forms, spreadsheets, or nothing at all. Central Portal provides native modules where they make sense and integrates with external systems elsewhere; the goal is a common hub whatever tools a group uses, not to replace every specialized platform.

- **No platform-specific columns or labels in core entities.** Model the generic thing (a link with a label and a kind, a join/donate link, a membership) and let a specific platform be one value of it. Community links are `OrganizationLink` rows (label, URL, `LinkKind`), any platform. (The old `Site` columns `GiveBacksURL`, `SignUpGeniusURL`, `FaceBookURL`, `TwitterURL`, `InstagramURL` are retired: `SeedData.MoveLegacySiteLinks` copies them once and clears them; drop the columns in a later migration. Still-PTA-specific: `Site.PtaId` — generalize it when touched. The PTA logo generator is used only by types whose logo rule says so (`TypeLogoRule.PtaTemplate`). State/National PTA links are now just a PTA's own `OrganizationLink`s.)
- **Integrations are Tools** (§6): a GiveBacks import or Scoutbook sync is a tool that feeds the same core records.
- **Records that can come from elsewhere carry their source** (members, events, volunteer shifts, tasks, communications): which system it came from, its id there, and a link back. Add this when each feature is built — dashboards and reports must work the same whether data originated in Central Portal or an integration.
- **Use each Organization Type's own words** (Levels, Operational Cycles, Info labels) rather than PTA terms.

### **0b. Help groups stay on track and keep what they know**

Processes and deadlines often live only in current leaders' heads and are lost at every handoff. Central Portal should hold them: configurable **milestones, rules, reminders, checklists, recurring processes, due dates and escalations** — e.g. PTA membership drives, budget approval timelines, board elections, annual filings, Scout rechartering, event planning schedules.

- **Templates per Organization Type** (like Info), with due dates **relative to Operational Cycles** ("30 days after the school year starts"), so each year's dates compute themselves.
- **Instantiated per Organization per cycle**, recording owner, due date, reminders, completion and notes — that history is what the next leaders inherit.
- **Escalation to a parent organization goes through `ParentAccessGrant`** — never an implicit cascade (§1a).
- Post-launch (see [md/PostLaunchTasks.md](md/PostLaunchTasks.md), "Milestones and organizational memory"); it must not delay the first unit site.

### **0c. Young members are protected by design**

Many groups have young members: Scouts, youth sports, and PTA (students can be members). Design in [md/YoungMembers.md](md/YoungMembers.md); public promise at `/young-members`.

- **A Person isn't an Account.** Memberships belong to a Person, who may have no login. Built: `Person` (`People`, SiteEngine/Identity/Person.cs) with an optional account link; one Person per email (`PersonLookup`), so a group can add someone before they sign up and their account connects to that record when they first sign in. A record with no account belongs to the group that added it. Guardians manage young Persons through an explicit guardianship link, never an implied one.
- **Joining:** usually a guardian adds them. A teen with their own email may join on their own if the type allows it. **Never an own login under 13.**
- **Fixed protections:** young members never appear publicly, there are no private adult-to-young-member messages (guardians get a copy), collect as little as possible, and guardian control ends at 18.
- Build this into the membership move to Organizations (§1a); not needed for the first PTA site.

### **0d. Groups and people can take their data and leave**

Any organization or person can get a copy of what we hold and have it deleted, with the copy offered first. Design in [md/DataRights.md](md/DataRights.md) (VCDPA, GDPR and COPPA in mind; we meet the strictest for everyone and answer within 30 days).

- **Every record with personal data belongs to an Organization or a Person**, so it can be found, exported and deleted. A new feature that stores personal data adds itself to md/DataRights.md's "What we hold" table and to export and delete.
- **Groups are retired, not deleted.** An Organization is also our outreach history, so leaving means *retiring* it (reason recorded, hidden, website archived) with a **Bring back** action; a retired group can't be re-added by name or ID, by hand or import. **Permanent deletion is for legal requests only**: it deletes everything the group owns, including its hosted site, after showing what will go, offering the export and confirming by name, and keeps only a deletion record with no personal data. People's accounts stay; their roles in that group go.
- **Collect less, keep less:** no data sales, no ad tracking, sign-in history kept about a year.

---

## **1. Two Kinds of Website**

Central Portal has exactly two kinds of website (`SiteType`, SiteEngine/Enums/SiteType.cs):

- **The Portal** (`SiteType.Portal`, `PortalLayout`, `PortalPages/`): Central Portal's own public pages and the generic admin (Global Admin, Dashboard, sign-in).
- **Organization sites** (`SiteType.Organization`, `OrganizationLayout`, `OrganizationPages/`): one group's own website, **at any level** (a school PTA, a council, a state PTA, a troop, a league). Every organization site uses the same layout and pages; what it shows comes from **its Organization** (its type's words, whether it has child organizations, which features are on), never from a fixed level. A group with child organizations listed gets **"Our {children}"** (e.g. "Our Schools") in its menu and on its home page, and the `/our-groups` page (`/localunits` still works).

There is no Division layer: no `DivisionLayout`, no `DivisionPages/`, no Division/Local Unit site types (retired 2026-12-08; history in [md/OrganizationSites.md](md/OrganizationSites.md)). A site's parent is its Organization's parent's site, any depth (`SiteAncestry`); colors and images a site leaves unset come from the nearest ancestor site that sets them. Never add a `SiteType` per level: depth is the Organization Framework's job (§1a).

**Naming:** code and admin say **Organization** (organization site, child organizations); pages people read say **group** or the type's own words ("school", "troop"). Not "Group" in code names (§2 uses Groups for permission bundles), not "Org" in type names, and never "Division" or "Local Unit" in new code or text.

**A site's look** ([md/GroupsAndBusinesses.md](md/GroupsAndBusinesses.md) section 3): a **layout** (code: `SiteLayouts`, Community or Storefront, each with fixed `LayoutOptions`), a **theme** (database: CSS, fonts, pictures and option values, never HTML or script; imported and exported as a zip at Global Admin → Branding → Themes, versioned, Copy from live; sources in `/Themes`) and the group's own option choices, picked on Site admin → Branding → Look. Pages read it as the cascading `SiteLook`. The group's own colors always win over a theme's.

Hostname/site resolution (`RuntimeSiteContext`, `SiteContextResolver`) resolves directly against `Site`.

---

## **1a. Organization Framework**

This is the source of truth for how communities are modeled; websites (§1) hang off it:

- **Organization** (SiteEngine/Entities/Organization.cs) — the community itself: identity, self-referencing parent/child hierarchy, and an optional 0-or-1 link to a `Site`. Always exists once a community is created, regardless of whether it has a hosted website.
- **OrganizationLevel** — a position within an Organization Type's hierarchy (data-driven, not an enum — "National", "Council", "Unit" for PTA; "Network", "League", "Team" for a billiards community). A level is a classification an Organization references, not a layer it lives under.
- **OrganizationType** — enhanced from its original minimal form; now owns its Levels and Operational Cycles.
- **OperationalCycle** — a structured, dated operating period (StartDate/EndDate/DisplayLabel/Type), generalizing what `SchoolYear` used to assume for everyone. A type can repeat its cycle yearly (name, start date, label style; PTA: School Year from July 1); the running and next cycles make themselves. Roles are one row per cycle, and a group's roles count from its latest started cycle with assignments until it starts the new one (`RoleTerms`, [md/Roles.md](md/Roles.md) "Cycles").
- **ParentAccessGrant** — the *only* mechanism for cross-organization access (View/Participation/Administrative). There is no implicit privilege cascade — holding a role on a parent grants nothing on a child unless a grant row says so. Today an **Administrative** grant makes the parent's admins `SiteAdmin` on the child (`SiteRoleResolver`); grants name any two Organizations at any depth and don't chain.
- **Roles belong to Organizations.** `OrganizationRole` (OrganizationId, PersonId, one of an access level, a premade `TypeRole` or a `CustomRole`, an `OperationalCycle` or none for ongoing, start/end, primary contact), `CustomRole` and `BoardPosition` (being replaced by roles) are Organization-scoped, so a group without a website can have members and admins. A role "on a site" is the role in its Organization, plus Administrative grants, plus Global Admin. **Platform roles** (Global Admin = `SuperAdmin`, Portal admin = `SiteAdmin`) are `PlatformRole` rows, since the Portal isn't an Organization; a Global Admin counts as one on every site. `SiteRole` is stored as int with explicit values (4, the old DivisionAdmin, is retired). Roles belong to a **Person** (§0c), who may not have signed in yet.
- **Code defines actions; data defines roles** ([md/Roles.md](md/Roles.md)). Tools declare actions as permission keys and check only keys; never write code that names a role. A role is an access level plus extra actions. Premade roles (`TypeRole`) are part of the type's package (matched by Key) and read-only to groups; a group copies one into a `CustomRole` to change it, and the copy is offered the premade role's later changes, never given them. People get actions only through roles.

Managed at Global Admin → Organizations (`/globaladmin/organizations/**`, `OrganizationService`).

**Organization Types are packages**, like tools' text: each has a stable **Key** (matched across dev, stage and live), a **status** (`ReleaseStatus`, shared with tools) and **Shown**. Hidden or Retired types never appear publicly (only Global Admin sees them). They're edited on live; dev and stage use **Copy from live** (`OrganizationTypePackageService`), which adds and updates types, levels, Info fields and cycles but never removes anything. Premade roles, suggested home page boxes (`TypeHomeBox`) and the **website starter** (default look, logo rule, starter menu `TypeSiteSection`; the type's Website tab, md/GroupsAndBusinesses.md) are in the package; new per-type rules (§0b) join it, naming roles by Key. Directions: [md/OrganizationTypes.md](md/OrganizationTypes.md).

**How it fits together (the rules — check every design against them):**
- **Type → Organization → Website (optional).** A Type is a *kind* of group (PTA, Civic League, Bowling League): its words, levels, Info fields and, later, its rules and processes, set up once and shared by every group of that kind. An Organization is one group (Random School PTA, Aragona Village Civic League). A Website is something an Organization *may* have.
- **Every Organization has exactly one Type.** "No rules" is a type, not a missing one: a built-in **Community group** type (one level, plain words, no processes) is the catch-all. When several groups of a new kind join (civic leagues), they get their own type.
- **Every Site belongs to exactly one Organization.** Never create a Site on its own: sites are created from an Organization (its **Website & branding** tab, `SiteAdminService.CreateSiteForOrganizationAsync`), which links them in one step. Global Admin → Sites is one flat list of websites; its **+ Site** (`/globaladmin/sites/new`) just picks the Organization (or adds one) and goes to that tab. Membership, roles, Info, tools and processes all hang off the Organization; a site without one couldn't have any of them.
- **Every Organization is always listed** (per its Visibility); a website is extra. Central Portal is both a directory of groups and, for those that want one, their website host.
- **Branding exists only with a hosted Site.** A group we only point to needs at most a logo for its listing.
- **Processes come from the Type** and (when built, §0b) can be switched off per Organization ("Follow PTA processes").
- The public site explains this model in the home page's **How it works** (`PortalHome.razor`); keep the two in step.

**Info** (called Fast info in code: `FastInfo*`) — the at-a-glance details on a community's public page and directory card. Each Organization has optional general information (address, phone, contact email, meetings, join/donate link) and a list of links (`OrganizationLink` — also its hosted site's footer quick links), edited on its **General information** tab. Each Organization Type decides which fields show, in what order, on the page and/or card, and what they're called ("Season" vs "School year", "Troop" vs "Unit") on its **Info** tab (`OrganizationTypeInfoField`; catalog in `SiteEngine/Entities/FastInfoFields.cs`; logic in `FastInfoService`). Only filled-in fields ever show.

**Still to come:** §2's Groups (permission bundles) are still a documented-but-unimplemented concept, unrelated to `ParentAccessGrant`.

Every Site has an Organization (sites are only created from one; the old startup backfill has been retired), and the Portal deliberately has none, since it isn't a community.

---

## **2. Permission Groups**

Groups are permission bundles, not sites.  
They are assigned to users within a site’s scope and are unrelated to the site hierarchy.

Examples: Unit Admins, Council Admins, Event Managers, Membership Importers, Newsletter Editors, Finance Viewers, tool‑scoped groups (e.g., Bingo.Caller).

---

## **3. User Modes**

Anonymous  
Authenticated (Guest)  
Member  
Admin  
SuperAdmin

(Your previous descriptions remain unchanged.)

---

## **4. Navigation by Mode**

(Your previous navigation table remains unchanged.)

---

## **5. Global Admin Navigation**

(Your previous list remains unchanged.)

---

## **6. Tools Pattern (Modular Tool Projects)**

See [md/ToolsArchitecture.md](md/ToolsArchitecture.md) for the full design. In short:

- Every feature beyond the core platform is a **Tool** — its own project under the repo-root `/Tools` folder (`/Tools/<ToolName>/`), a Razor class library compiling to its own DLL (static files, if any, are served at `_content/<ToolName>/`).
- A tool references **`SiteEngine`** only — never `WebApp`. `WebApp`'s code never names a tool; its only link is the project reference (that is what keeps tools modular).
- Each tool ships one **`ToolManifest`** class (implements `SiteEngine`'s `IToolManifest`) declaring: `ToolName`, `DisplayName`, `Version`, `Scope` (`ToolScope`), `Category`, `IconClass`, its permission keys (each with a default `MinimumRole`), the tools it `Requires`, `AdminHref` / `EventLinkTemplate`, and a `RegisterServices(IServiceCollection)` for its own DI. Pages use `@page`; tool pages check access through `IToolAccess`.
- WebApp references each tool with `<ProjectReference … Tool="true" />` (option A for now); its build turns those into `[ToolAssembly]` attributes so the registry knows what to load. No WebApp code names a tool.
- A tool with data has its **own DbContext in its own SQL schema** (e.g. `eventhub`) with its own migrations, run at startup after AppDbContext's (`IToolDatabase`). Links to Organizations are plain ids.
- Each tool folder has a **`README.md`** for developers only. **What visitors read is in the database**, not next to the code: a `ToolListing` row per tool (card, About, features Ready now / Being built / Planned, help), edited at Global Admin → **Tools** (`ToolListingService`). It is edited on **live**; dev and stage use **Copy from live** (adds and updates, never deletes). A concept tool has a row and no code yet. `ToolListings.seed.json` only fills an empty table once. Directions: [md/Tools-HowTo.md](md/Tools-HowTo.md).
- At startup `ToolRegistry` loads those assemblies and their `IToolManifest`s. `/portal-tools`, `/tools/<key>`, the home page's organizer tools, `/api/tools` and each group's `/admin` read the listings. Each has one **status** from a fixed list (`ToolStatus`: Concept, Planning, In development, Preview, Available, Retired) that decides where it's listed; code in the build is only checked against it. `IsCore` marks parts of Central Portal itself (Website) that have no tool project; the Website also has a core manifest (`SiteEngine/Tools/WebsiteManifest.cs`, `IToolManifest.IsCore`) so its actions work like any tool's: the registry always includes it, it's on wherever a group has a hosted site, and it is never a switch on the Tools tab. Its actions are `Website.PostContent`, `Website.EditHomeBoxes`, `Website.EditSchedule` (the Calendar's schedule: A/B or game days and days off, `ScheduleDay`), `Website.EditPages` and `Website.EditMenu` (plus each section's "Roles that can edit", checked through `WebsiteRights`); its pages are in WebApp (`OrganizationPages/Admin/`, `/admin`). No hand-seeded `PortalTools` rows.
- Tools are **per organization**: an `OrganizationTools` row (`OrganizationId`, `ToolName`, `ToolConfigJson`, `Enabled`) turns a tool on for an Organization and stores its configuration. Managed at Global Admin → Organizations → Tools tab.
- `<ToolName>` is one stable string used for the folder, the project, `ToolManifest.ToolName`, `OrganizationTools.ToolName`, `_content/<ToolName>/` and (lower case) `/tools/<toolname>`.

The old `PortalTools` / `ToolPermission` / `ToolRule` entities are legacy: `PortalTools` (hand-seeded catalog) is superseded by manifest scanning; `ToolPermission` / `ToolRule` remain the intended backing for the (still unbuilt) per-organization permission-check layer that manifests' permission keys feed.

---

## **7. Page Folder Structure (Important)**

Inside `WebApp` (core UI, compiled into the app):

SharedPages/  
PortalPages/  
OrganizationPages/  

Tool UI does **not** live here. Each tool is a separate project at the repo root — `/Tools/<ToolName>/` with its own `Pages/`, `Services/`, `Models/`, `wwwroot/` — see §6 and [md/ToolsArchitecture.md](md/ToolsArchitecture.md). Its DLL reaches `WebApp` through the project reference; its static files are served at `_content/<ToolName>/`.

`OrganizationPages/` holds every organization site's pages (`OrganizationHome`, News, Calendar, Contact, `OurGroups`, and `SectionView` for every menu section of pages and its pages, Members included), framed by `OrganizationPage.razor`. The menu and pages are the group's own data (`SiteSection`, `SitePage`, `SiteMenuService`; edited on Site admin → Menu & pages): don't add a page file for a section a group could make itself.

---

## **7a. Every Page Answers a Question (Important)**

Each page exists to answer one or more questions for the person looking at it. Design the content around those questions, and write them in a header comment at the very top of the page file (below the `@page` lines) so anyone working on it knows what it's for. Example:

```razor
@page "/portal-tools"
@* Questions this page answers:
   - What tools does Central Portal offer (or plan to)?
   - What could my group use them for?
   - Can my group ask for a tool it needs? *@
```

If a page's purpose is better stated than asked, a one-line `Purpose:` is fine. Apply this to every new page, and add it to an existing page whenever you substantially change it. The portal and unit-site questions in [md/LaunchFocus.md](md/LaunchFocus.md) are the starting list.

---

## **7b. Placeholders Are Examples**

A text box's `placeholder` is a real example value ("VA", "2026-2027", "(757) 555-0123"): pressing Right arrow in an empty box fills it in (`wwwroot/fill-example.js`). Put instructions in a label or help text instead. Placeholders that are instructions ("Leave blank to…", "Search by…", a sentence ending in ".") or unfinished ("https://...") are skipped; "e.g. X" fills X; `data-no-fill` opts a box out.

---

## **7c. Long Edit Pages Use Tabs or Sub-pages**

When an edit page gets long (about more than a screen of fields, or clearly separate parts), split it rather than letting it scroll: **tabs** when the parts are edited together and saved with one Save (e.g. a tool's Card, Public page and Help), **sub-pages** when each part has its own list or its own save (e.g. Users and Banned emails). Use the pattern already in Global Admin: Bootstrap `nav-tabs` with an enum `Tab`, a `?tab=` query that opens a tab directly, and each tab's panel as its own component once it has its own logic (`OrganizationDetail`, `OrganizationTypeDetail`). **Adding is a button, never a form that's always showing.** A list leads its page or tab; a **+ Add …** button (top right of the list, `btn-primary btn-sm`) opens the form, and Edit opens the same form. Short forms go in a pop-up (`Shared/Dialog.razor`, as on a type's Levels and Operational Cycles tabs and Organization Types); a long form opens in place or on its own page. Errors show inside the form that caused them. Where it can, the form starts filled with the likely next entry (the next cycle's dates, the next rank). The same goes for lists: page them (`Pager`) and keep an overview page short by linking to where the detail lives (Roles & Permissions points to each type's and group's Roles tab).

---

## **SharedPages/Home.razor**

SharedPages/Home.razor is the universal entry point for both kinds of website.  
It loads PortalHome.razor on the Portal and OrganizationHome.razor on every organization site.

SharedPages/Home.razor must not contain site‑specific content directly.

---

# **PortalPages/PortalHome.razor (Expanded Requirements)**

PortalHome.razor is the home component for the **Central Portal**, the main entry point for PTA groups, school organizations, and community groups.

This page must be **rich, descriptive, and welcoming**.  
It should clearly explain what the platform is, who it serves, and how it works — **without requiring the user to click anything**.

### **Anonymous users should see a flowing, multi‑section introduction including:**

• A welcoming headline introducing the Central Portal  
• A short narrative explaining that the platform supports PTA groups, school organizations, booster clubs, councils, and community groups  
• A description of how groups fit together at any level (a school under a council under a state; a troop under a council), each with its own site if it wants one  
• A section explaining what visitors can do here:  
 – browse groups and their sites  
 – explore public information  
 – learn about tools  
 – understand how memberships work  
• A section explaining what registered users can do:  
 – apply for a site for their group  
 – access member‑only content  
 – use tools  
 – manage their memberships  
• Clear call‑to‑action buttons:  
 – Browse Unit Sites  
 – Explore Tools  
 – Login / Create Account

### **Authenticated users should also see:**

• A “Go to Dashboard” button  
• A brief explanation of what the Dashboard provides

### **Styling and structure requirements:**

• Use headings, subheadings, and short paragraphs  
• Use friendly, inclusive language  
• Use placeholder text where needed  
• Do not implement business logic  
• Do not hard‑code any single organization's branding  
• The page should feel like a real landing page, not a placeholder

---

## 8. Example Tool: GiveBacks Membership Import Tool

Illustrative only — packaged as a modular tool project per §6 and [md/ToolsArchitecture.md](md/ToolsArchitecture.md). The first tool actually being built is `SchoolCafeTool` (`/Tools/SchoolCafe/`); see that doc's §4 for the worked example.

Purpose:  
Import a CSV of member emails for a Local Unit for the current school year (GiveBacks CSV export).

Scope: LocalUnit  
Access: Local Unit Admins only

Behavior:  
Upload CSV → parse emails → create/update membership records → mark admins if CSV includes admin emails → log import history

Project structure (repo-root `/Tools`, one project per tool):  
/Tools/GiveBacksImportTool/  
 GiveBacksImportTool.csproj — references SiteEngine only  
 ToolManifest.cs  
 Pages/ImportPage.razor  
 Services/ImportService.cs  
 Models/ImportModel.cs, GiveBacksImportConfig.cs
 wwwroot/

ToolManifest declares:  
ToolName "GiveBacksImportTool", DisplayName "GiveBacks Membership Import Tool",  
Scope ToolScope.LocalUnit, Category "Membership",  
IconClass "fa-solid fa-file-import",  
RequiredPermissions [ "GiveBacksImport.Run" ],  
ConfigSchemaType typeof(GiveBacksImportConfig) — or null if the tool needs no per-org config.  

Enabled per Local Unit via an `OrganizationTools` row; any configuration lives in that row's `ToolConfigJson`.
