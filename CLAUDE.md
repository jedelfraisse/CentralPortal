# **CLAUDE.md (Updated with Generic Portal + Rich PortalHome Requirements)**

# Central Portal — Architecture & Conventions

These rules govern all scaffolding, page generation, navigation, permissions, and terminology for this project. Apply them to all future code suggestions unless the user explicitly overrides them.

## **0. Project Identity (Important)**

The system originally began as a **VBPTA‑specific portal**, but has now evolved into a **generic Division/Local Unit portal** designed for:

- PTA groups  
- school organizations  
- booster clubs  
- councils  
- community groups  
- any future organization that needs a Division → Local Unit structure  

The **Portal site** is the neutral, central hub that introduces the platform, explains its purpose, and guides visitors to Divisions, Local Units, and tools.  
It must **not** be branded as any single organization (e.g., “VBPTA”) — it's now called **Central Portal**.  
It must feel **inclusive**, **organizational**, and **open to all groups**.

**In short: Central Portal is an operational hub and organizational memory for community groups — not just a CMS, intranet, volunteer system or event system.** Two principles follow from that; check every design against them.

### **0a. Don't assume a specific external platform**

Groups use different tools — GiveBacks, SignUpGenius, Scoutbook, Eventbrite, Membership Toolkit, Google Forms, spreadsheets, or nothing at all. Central Portal provides native modules where they make sense and integrates with external systems elsewhere; the goal is a common hub whatever tools a group uses, not to replace every specialized platform.

- **No platform-specific columns or labels in core entities.** Model the generic thing (a link with a label and a kind, a join/donate link, a membership) and let a specific platform be one value of it. Community links are `OrganizationLink` rows (label, URL, `LinkKind`), any platform. (The old `Site` columns `GiveBacksURL`, `SignUpGeniusURL`, `FaceBookURL`, `TwitterURL`, `InstagramURL` are retired: `SeedData.MoveLegacySiteLinks` copies them once and clears them; drop the columns in a later migration. Still-PTA-specific: `Site.PtaId`, the PTA logo generator, Division footers' State/National PTA links — generalize them when touched.)
- **Integrations are Tools** (§6): a GiveBacks import or Scoutbook sync is a tool that feeds the same core records.
- **Records that can come from elsewhere carry their source** (members, events, volunteer shifts, tasks, communications): which system it came from, its id there, and a link back. Add this when each feature is built — dashboards and reports must work the same whether data originated in Central Portal or an integration.
- **Use each Organization Type's own words** (Levels, Operational Cycles, Info labels) rather than PTA terms.

### **0b. Help groups stay on track and keep what they know**

Processes and deadlines often live only in current leaders' heads and are lost at every handoff. Central Portal should hold them: configurable **milestones, rules, reminders, checklists, recurring processes, due dates and escalations** — e.g. PTA membership drives, budget approval timelines, board elections, annual filings, Scout rechartering, event planning schedules.

- **Templates per Organization Type** (like Info), with due dates **relative to Operational Cycles** ("30 days after the school year starts"), so each year's dates compute themselves.
- **Instantiated per Organization per cycle**, recording owner, due date, reminders, completion and notes — that history is what the next leaders inherit.
- **Escalation to a parent organization goes through `ParentAccessGrant`** — never an implicit cascade (§1a).
- Post-launch (see [md/LaunchFocus.md](md/LaunchFocus.md)); it must not delay the first unit site.

### **0c. Young members are protected by design**

Many groups have young members: Scouts, youth sports, and PTA (students can be members). Design in [md/YoungMembers.md](md/YoungMembers.md); public promise at `/young-members`.

- **A Person isn't an Account.** Memberships belong to a Person, who may have no login. Guardians manage young Persons through an explicit guardianship link, never an implied one.
- **Joining:** usually a guardian adds them. A teen with their own email may join on their own if the type allows it. **Never an own login under 13.**
- **Fixed protections:** young members never appear publicly, there are no private adult-to-young-member messages (guardians get a copy), collect as little as possible, and guardian control ends at 18.
- Build this into the membership move to Organizations (§1a); not needed for the first PTA site.

### **0d. Groups and people can take their data and leave**

Any organization or person can get a copy of what we hold and have it deleted, with the copy offered first. Design in [md/DataRights.md](md/DataRights.md) (VCDPA, GDPR and COPPA in mind; we meet the strictest for everyone and answer within 30 days).

- **Every record with personal data belongs to an Organization or a Person**, so it can be found, exported and deleted. A new feature that stores personal data adds itself to md/DataRights.md's "What we hold" table and to export and delete.
- **Groups are retired, not deleted.** An Organization is also our outreach history, so leaving means *retiring* it (reason recorded, hidden, website archived) with a **Bring back** action; a retired group can't be re-added by name or ID, by hand or import. **Permanent deletion is for legal requests only**: it deletes everything the group owns, including its hosted site, after showing what will go, offering the export and confirming by name, and keeps only a deletion record with no personal data. People's accounts stay; their roles in that group go.
- **Collect less, keep less:** no data sales, no ad tracking, sign-in history kept about a year.

---

## **1. Site Hierarchy**

> **Being replaced (decided 2026-12-07):** only two kinds of website, the **Portal** and **organization sites** at any level, with one layout and page set driven by the Organization (`OrganizationLayout`, `OrganizationPages/`). The Division layer goes. Plan, naming and steps: [md/OrganizationSites.md](md/OrganizationSites.md). Until that work lands, the description below is still how the code works.

`SiteType` (SiteEngine/Enums/SiteType.cs) still has exactly two real levels today, unchanged:

Portal → Division → Local Unit

Division — e.g., Chesapeake, Norfolk, VB
Local Unit — e.g., Luxford ES, Tallwood ES
“Group” is never a site type. Always say “Division” when referring to a site.

This is still literally how hostname/site resolution works (`RuntimeSiteContext`, `SiteContextResolver`) — that hasn't changed. But it is **no longer the source of truth for organizational modeling**. See §1a — a PTA's real hierarchy (or a Scout troop's, or a billiards league's) is now expressed through `Organization`/`OrganizationLevel`, which supports any depth and any Organization Type, not just this fixed two-level shape. Don't add a third `SiteType` value to model a deeper hierarchy — that's what the Organization Framework is for.

---

## **1a. Organization Framework**

As of Phase 1 (complete — this section is the current source of truth; the original design/implementation-plan docs it was drafted from have been retired), the portal has a second, richer model layered on top of Site:

- **Organization** (SiteEngine/Entities/Organization.cs) — the community itself: identity, self-referencing parent/child hierarchy, and an optional 0-or-1 link to a `Site`. Always exists once a community is created, regardless of whether it has a hosted website.
- **OrganizationLevel** — a position within an Organization Type's hierarchy (data-driven, not an enum — "National", "Council", "Unit" for PTA; "Network", "League", "Team" for a billiards community). A level is a classification an Organization references, not a layer it lives under.
- **OrganizationType** — enhanced from its original minimal form; now owns its Levels and Operational Cycles.
- **OperationalCycle** — a structured, dated operating period (StartDate/EndDate/DisplayLabel/Type), generalizing what `SchoolYear` used to assume for everyone.
- **ParentAccessGrant** — the *only* mechanism for cross-organization access (View/Participation/Administrative). There is no implicit privilege cascade — holding a role on a parent grants nothing on a child unless a grant row says so.

Managed at Global Admin → Organizations (`/globaladmin/organizations/**`, `OrganizationService`).

**How it fits together (the rules — check every design against them):**
- **Type → Organization → Website (optional).** A Type is a *kind* of group (PTA, Civic League, Bowling League): its words, levels, Info fields and, later, its rules and processes, set up once and shared by every group of that kind. An Organization is one group (Random School PTA, Aragona Village Civic League). A Website is something an Organization *may* have.
- **Every Organization has exactly one Type.** "No rules" is a type, not a missing one: a built-in **Community group** type (one level, plain words, no processes) is the catch-all. When several groups of a new kind join (civic leagues), they get their own type.
- **Every Site belongs to exactly one Organization.** Never create a Site on its own: sites are created from an Organization (its **Website & branding** tab, `SiteAdminService.CreateSiteForOrganizationAsync`), which links them in one step. Global Admin → Sites is one flat list of websites; its **+ Site** (`/globaladmin/sites/new`) just picks the Organization (or adds one) and goes to that tab. Membership, roles, Info, tools and processes all hang off the Organization; a site without one couldn't have any of them.
- **Every Organization is always listed** (per its Visibility); a website is extra. Central Portal is both a directory of groups and, for those that want one, their website host.
- **Branding exists only with a hosted Site.** A group we only point to needs at most a logo for its listing.
- **Processes come from the Type** and (when built, §0b) can be switched off per Organization ("Follow PTA processes").
- The public site explains this model in the home page's **How it works** (`PortalHome.razor`); keep the two in step.

**Info** (called Fast info in code: `FastInfo*`) — the at-a-glance details on a community's public page and directory card. Each Organization has optional general information (address, phone, contact email, meetings, join/donate link) and a list of links (`OrganizationLink` — also its hosted site's footer quick links), edited on its **General information** tab. Each Organization Type decides which fields show, in what order, on the page and/or card, and what they're called ("Season" vs "School year", "Troop" vs "Unit") on its **Info** tab (`OrganizationTypeInfoField`; catalog in `SiteEngine/Entities/FastInfoFields.cs`; logic in `FastInfoService`). Only filled-in fields ever show.

**What Phase 1 deliberately did NOT touch** — still working exactly as before, don't assume otherwise:
- `SiteUser`/`SiteUserRole`/`CustomRole`/`BoardPosition` and `SiteRoleResolver` — still `Site`-scoped, still keyed by the `SchoolYear` string. Membership migration to Organization-scoping is analysis-only so far, a later phase's work.
- Site/hostname resolution (`RuntimeSiteContext`, `SiteContextResolver`) — still resolves directly against `Site`, not through `Organization`.
- §2's Groups (permission bundles) — still a documented-but-unimplemented concept, unrelated to `ParentAccessGrant`.

Existing Division/Local Unit `Site` rows are backfilled into Organizations automatically on startup (`SeedData.BackfillOrganizations`) — the Portal site is deliberately excluded, since it isn't a community in this model.

---

## **2. Permission Groups**

Groups are permission bundles, not sites.  
They are assigned to users within a site’s scope and are unrelated to the site hierarchy.

Examples: Unit Admins, Division Admins, Event Managers, Membership Importers, Newsletter Editors, Finance Viewers, tool‑scoped groups (e.g., Bingo.Caller).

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

- Every feature beyond the core platform is a **Tool** — its own project under the repo-root `/Tools` folder (`/Tools/<ToolName>/`), compiling to its own DLL plus a `wwwroot/` of UI assets.
- A tool references **`SiteEngine`** only — never `WebApp`. `WebApp` holds no compile-time reference to a tool (that is what keeps tools modular).
- Each tool ships one **`ToolManifest`** class (implements `SiteEngine`'s `IToolManifest`) declaring: `ToolName`, `Version`, `Scope` (`ToolScope`), `Category`, `IconClass`, the routes it exposes, the permission keys it requires, its per-organization configuration schema type, and a `RegisterServices(IServiceCollection)` for its own DI.
- On build, MSBuild targets in the tool `.csproj` copy the DLL to `WebApp/bin` and the UI assets to `WebApp/wwwroot/Tools/<ToolName>/`. Works with plain `dotnet build`.
- At startup SiteEngine scans the build output for `IToolManifest` implementations and populates an in-process `ToolRegistry` (routes, permissions, config schema). Nav / dashboard / `/portal-tools` read that registry — no hardcoded tool list, no hand-seeded `PortalTools` rows.
- Tools are **per organization**: an `OrganizationTools` row (`OrganizationId`, `ToolName`, `ToolConfigJson`, `Enabled`) turns a tool on for an Organization and stores its configuration. Managed at Global Admin → Organizations → Tools tab.
- `<ToolName>` is one stable string used for the folder, the project, `ToolManifest.ToolName`, `OrganizationTools.ToolName`, and the `wwwroot/Tools/<ToolName>/` path.

The old `PortalTools` / `ToolPermission` / `ToolRule` entities are legacy: `PortalTools` (hand-seeded catalog) is superseded by manifest scanning; `ToolPermission` / `ToolRule` remain the intended backing for the (still unbuilt) per-organization permission-check layer that manifests' permission keys feed.

---

## **7. Page Folder Structure (Important)**

Inside `WebApp` (core UI, compiled into the app):

SharedPages/  
PortalPages/  
DivisionPages/  
UnitPages/  

Tool UI does **not** live here. Each tool is a separate project at the repo root — `/Tools/<ToolName>/` with its own `Pages/`, `Services/`, `Models/`, `wwwroot/` — see §6 and [md/ToolsArchitecture.md](md/ToolsArchitecture.md). Its build output lands in `WebApp/bin` and `WebApp/wwwroot/Tools/<ToolName>/`.

(Your previous descriptions of the `WebApp` folders remain unchanged.)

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

## **SharedPages/Home.razor**

SharedPages/Home.razor is the universal entry point for all site types.  
It detects the current SiteType and loads:

PortalHome.razor  
DivisionHome.razor  
UnitHome.razor

SharedPages/Home.razor must not contain site‑specific content directly.

---

# **PortalPages/PortalHome.razor (Expanded Requirements)**

PortalHome.razor is the home component for the **Central Portal**, the main entry point for PTA groups, school organizations, and community groups.

This page must be **rich, descriptive, and welcoming**.  
It should clearly explain what the platform is, who it serves, and how it works — **without requiring the user to click anything**.

### **Anonymous users should see a flowing, multi‑section introduction including:**

• A welcoming headline introducing the Central Portal  
• A short narrative explaining that the platform supports PTA groups, school organizations, booster clubs, councils, and community groups  
• A description of the Division → Local Unit structure  
• A section explaining what visitors can do here:  
 – browse Divisions and Local Units  
 – explore public information  
 – learn about tools  
 – understand how memberships work  
• A section explaining what registered users can do:  
 – apply for Division or Local Unit sites  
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
