# Organization Types: packages, statuses and Copy from live

An Organization Type is a kind of group: PTA, Scouts, Labor union. It holds everything groups of that kind share: their words, levels, operating cycles and Info fields, and later their rules and processes (CLAUDE.md §0b, §1a). Types are handled the same way as tools' text ([Tools-HowTo.md](Tools-HowTo.md)): **edited on live**, given a **status**, **shown or hidden**, and brought to dev and stage with **Copy from live**.

Types are data, not code: changing a word, a level or an Info field never needs a release.

## What a type holds (its package)

| Part | Edited on | Matched across sites by |
|---|---|---|
| Name, description, icon, order, organization and member ID settings, and **For** (community groups or businesses) | Description tab | the type's **Key** |
| What a member is called ("Customer" / "Customers") | Terminology tab | (part of the type) |
| Status and Shown | Description tab | (part of the type) |
| Levels (e.g. Council, School), their plural names and ID labels | Levels and Terminology tabs | level name |
| Operational cycles (e.g. 2026-2027) | Operational Cycles tab | label and kind |
| Info fields: which show, in what order, under what name | Info tab | field |
| Premade roles | Roles tab | role key |
| Suggested home page boxes ("School hours"): offered to a group when it adds a box, shown nowhere until the group fills one in | Home boxes tab | box key |
| Website starter: the look a new site starts with (by kind if unset: Storefront for a business, Community for a group) and its default theme (used only when that theme is offered), the logo rule (PTA template or none) and the starter menu (none: the built-in one for its kind). Copied once when a site is made | Website tab | section key |

**The Key** (for example `PTA`, `CommunityGroup`, `LaborUnion`) is letters and digits, made from the name when the type is added. It's how dev and stage find "the same type" as live, because the numbers in each database differ. It can't be changed later.

## Status and Shown

Types use the same statuses as tools (`ReleaseStatus`): Concept, Planning, In development, Preview, Available, Retired.

- **Hidden** types appear only in Global Admin. They aren't on `/organizations`, in the directory's and home page's filters, or anywhere a group picks its kind. A Global Admin can still set up a pilot group with a hidden type.
- **Retired** types are no longer offered and aren't listed, even if shown. Groups already using one keep it.
- A shown type that isn't **Available** carries its status as a tag on `/organizations` (for example "Preview").

A type added in Global Admin starts **hidden, as a Concept**. Every type that existed before 2026-12-15 became **Available** and shown.

**Waiting in the wings (hidden, Concept):** Labor union (International union, Council, Local) and Workplace group (Group). See md/PostLaunchTasks.md, "Workplace groups, unions and buying groups".

## A new kind of group

1. On live (https://centralportal.org), go to **Global Admin → Organizations → Organization Types**, and use **Add Organization Type**. It starts hidden, as a Concept.
2. Open it and set it up: its levels, cycles, words (Terminology) and Info fields.
3. Change its status as it moves along, and tick **Shown to visitors** when groups can join as that kind.
4. In **Global Admin → Tools**, tick it under "For these kinds of group" on any tool that suits it. That tool then appears on the type's card on `/organizations`.

## Copy from live (dev and stage)

On dev (`run-local.bat`) or stage: **Global Admin → Organizations → Organization Types → Copy from live**.

- It lists each type that is **new** here or **changed**, and what changed (for example "status; level Council changed").
- **Copy** adds and updates types, levels, Info fields and cycles. It **never removes** anything: a level or field that only exists here stays, because a group here may be using it. Types that exist only here are kept.
- If a type here has the same name as one on live but a different key, it's listed as a conflict and skipped. Fix the key on one of them (add a new type with the right key and move groups to it) and copy again.
- Nothing is ever sent to live. The button isn't shown on live.

Hidden types are only copied when live and this site share the same `ToolSync:Token` in `appsettings.json` (not in git). It's the same token Copy from live uses for tools.

## Where it lives in code

| Piece | Where |
|---|---|
| The type | `SiteEngine/Entities/OrganizationType.cs` (`Key`, `Status`, `IsVisible`, `KeyFrom`) |
| Statuses | `SiteEngine/Enums/ReleaseStatus.cs`, shared with tools |
| Package, export, preview and copy | `WebApp/Services/OrganizationTypePackageService.cs` |
| Suggested home boxes | `SiteEngine/Entities/TypeHomeBox.cs`, `WebApp/Services/TypeHomeBoxService.cs`, `GlobalAdmin/TypeHomeBoxesPanel.razor` |
| Website starter | `OrganizationType.DefaultLayout` / `LogoRule`, `SiteEngine/Entities/TypeSiteSection.cs`, `SiteSection.StarterFor`, `WebApp/Services/TypeWebsiteService.cs`, `GlobalAdmin/TypeWebsitePanel.razor` |
| Export endpoint | `/api/organization-types/export` (`WebApp/Program.cs`) |
| Pages | `GlobalAdmin/OrganizationTypes.razor`, `OrganizationTypeDetail.razor`, `OrganizationTypeCopyFromLive.razor` |
| Starting types | `SeedData` (a fresh database) and the `OrganizationTypePackages` migration (existing ones) |

**Still to come:** rules and processes per type (§0b milestones, checklists, reminders) join the package when they're built, and are copied the same way.

## District rules (notes for later)

Some rules come from outside the type, from a school district, and differ by
district. Keep them on the district's or council's Organization (a link, and
later its own rules and processes, CLAUDE.md §0b), not in the PTA type.

**Virginia Beach City Public Schools, School Board Policy 7-31, "Parent-Teacher
Associations (PTAs)"** (https://schoolboard.vbschools.com/policies/section-7/7-31;
adopted 1992, amended 2014 and 2019, reviewed November 2024):
- The School Board encourages a PTA or PTSA in every school and works with the
  Virginia Beach Council of PTAs; principals are encouraged to cooperate with
  their PTA, and principals and teachers to join it.
- **When a PTA activity conflicts with School Board policy,** the
  Superintendent (or designee) calls a meeting that may include the principal,
  the Council of PTAs president and the school PTA's president to resolve it.
  This is the kind of escalation path §0b means: school PTA → council, through
  a `ParentAccessGrant`, never an implicit cascade.
- Legal references: 8 VAC 20-131-270 (school and community communications) and
  Code of Virginia § 22.1-253.13:6 (Standard 6, planning and public involvement).

Other districts will have their own; add each here when found.
