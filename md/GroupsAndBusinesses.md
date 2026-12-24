# Groups and businesses: the front page, and websites that look like their kind

_Created 2026-12-22. Central Portal now hosts businesses and their customers as
well as community groups ([SpecialToolsTasks.md](SpecialToolsTasks.md)). Two
things follow: the portal's front page must speak to both, and **a website
starts from its type's look**, not a PTA's: we build layouts and themes for
each type behind the scenes (more than one per type), and each group picks
from them. Pricing and privacy are already updated (2026-12-22)._

## What's PTA-shaped today

| Where | What | Status |
|---|---|---|
| Generated masthead logo | The global logo template and the fallback badge are both PTA logos | **Fixed 2026-12-22:** only PTA-type sites get one; Global Admin → Branding → "Create/Recreate Logos" removes it from other sites |
| New site's menu (`SiteSection.Defaults`) | Get Involved, Good to Know, Members: one list for every type | Plan below |
| Masthead logo slots | "School crest", "District logo", "Partner logo" | Plan below |
| `Site.PtaId` | Required; non-PTA sites get a placeholder | Generalize (CLAUDE.md §0a) |
| Calendar's Schedule | A/B days and days off (school) | Fine as an option; a shop needs opening hours instead |
| Home page arrangement | "This week", "Coming up", To do, boxes, "Our {children}": the same for everyone, can't be rearranged | Plan below (layouts) |
| Unused site fields | Header text, menu and page background images: settable in Global Admin, never shown | **Removed 2026-12-22** (migration `RemoveUnusedSiteFields`) |
| Words | No word for "members": a shop's customers are called Members | Plan below |
| Front page (`PortalHome.razor`) | "For PTAs, booster clubs, councils & community groups", "Find your school or group" | Plan below |
| CLAUDE.md §0 and its PortalHome requirements | "a generic portal for … community groups" | Update with the front page |

## 1. A type is a Community group or a Business

One new setting on each Organization Type (Description tab): **Community
group** or **Business**. It decides:
- **Price:** community groups are free; businesses pay a monthly price (/pricing).
- **Website starter** (below): which starter and looks a new type begins with.
- **The front page:** the business section shows only once at least one
  Business type is **Shown** and **Available or Preview**, so the home page
  never promises what isn't ready.
- **No sponsor messages** on a paying business's pages.

PTA, Scouts, leagues, civic leagues: Community group. Auto repair shop,
Professional: Business.

## 2. Words for members

Add to each type's **Terminology** tab: **what a member is called**,
singular and plural (Member/Members, Customer/Customers, Client/Clients,
Player/Players). Used for:
- the default title of the members-only section ("Members" or "Customers");
- the role names people read ("Member" access level shown as "Customer");
- the Dashboard ("Your groups" lists you as a customer of a shop).

Default "Member / Members", so nothing changes for existing types.

## 3. Each type's look: layouts and themes we make, picked by the group

A website starts from **its type's look**. Behind the scenes we (developers)
make **layouts** and **themes** for each type, more than one per type. A
group's site starts with its type's default, and the group can pick another
from the list (Site admin → Branding → **Look**). That gives groups real
choice without anyone building a site from scratch, and keeps sites from
all looking the same.

### Layouts (code): the structure

A **layout** is how the page is put together. Layouts are Razor components
in the code, because page structure has to be compiled and tested. A small
set to start:

| Layout | Masthead and menu | Home page arrangement | Suits |
|---|---|---|---|
| **Community** (today's) | Name centered over the menu, logos beside it | This week, Coming up, side column (To do, boxes, Questions?), Our {children} | PTAs, councils, leagues, troops |
| **Storefront** | Logo left, menu right, a big "Check in" or contact button | Hours and "Check in" up front, Where to park, Services and prices, Good to Know articles, Contact and map | Shops, professionals |
| **Photo hero** | A large photo under a slim bar | A big photo with the name, then boxes in a grid | Groups or businesses with good pictures |

Every layout reads the same content (sections, pages, boxes, calendar,
tool links), so switching layouts never loses anything. A layout simply
leaves out what it doesn't show.

### Themes (stored in the database, imported and exported as a zip): the style

A **theme** is how a layout looks: colors, fonts, spacing, corners,
background textures, menu style, and the **options its layout offers**
(below). Themes are **stored in the database**, not in the code's folders,
so new looks don't need a release and every server has the same ones.
Global Admin → **Themes** (a theme manager) **imports** a theme from a zip
and **exports** any theme back to one, in this format:

```
garage-classic.zip
  theme.json     name, description, which types it suits, which layout it
                 uses, default colors (main, accent), fonts, layout options
  theme.css      styles, scoped to the theme (CSS variables first)
  fonts/         self-hosted font files (no Google Fonts: /privacy promises
                 pages load nothing from other companies)
  images/        backgrounds, textures, placeholder pictures
  preview.png    shown in the picker
```

On import, each file becomes a row (the theme, then its files with their
bytes), and the site serves them at `/themes/{key}/{file}`. Export writes
the same zip back out, so a theme can be edited on a computer and imported
again (importing a theme whose key already exists makes a new version and
keeps the old one, so a bad import can be undone).

Rules for themes:
- **Only Global Admins import** themes. Groups pick from the ones offered
  to their type; they never upload code or CSS.
- **No code in a theme:** HTML structure stays in layouts (Razor, compiled
  and tested). A theme carries CSS, fonts, pictures and settings only, so a
  theme can't break a page or run anything.
- **Checked on import:** `theme.json` must be valid, the layout it names
  must exist, every option must be one that layout offers, and the CSS may
  not load anything from outside the theme (no outside `url()` or
  `@import`), to keep the privacy promise. Size limits per file and theme.
- Themes are **edited on live and brought to dev and stage with Copy from
  live**, like tools' text and Organization Types. Each has a status
  (Concept … Available) and Shown, like types.
- A group's **own colors and logo still win** over the theme's defaults
  (Site admin → Branding → Colors), so two shops with the same theme still
  look like themselves.
- Later, possibly: a theme can be offered to any type, and groups could
  get a "preview this look" before switching.

### Layout options: what a theme (and a group) can arrange

Each layout offers a fixed set of **options** in code; a theme's
`theme.json` picks values for them, and the group can change some of them on
Site admin → Branding → Look. That is how a theme gets a different hero or
a status bar without carrying any HTML. For example, Storefront might offer:

| Option (`key`) | Values |
|---|---|
| Top of the home page (`hero`) | `plain`, `photo-behind`, `photo-beside` (the theme's `heroImage`), `none` |
| Height of the top (`heroHeight`) | `short`, `tall` |
| Bar under the header (`statusBar`) | `off`, `hours` (the first line of the hours). "Open now" waits for opening hours |
| Main button (`mainButton`) | `both`, `header`, `hero` |
| First on the home page (`first`) | `facts`, `boxes`, `articles` |
| Menu style (`menuStyle`) | `bar`, `pills`, `underline` |

Community offers `sideColumn` (`right`, `left`) and `menuStyle`. The list is
`SiteEngine/Entities/LayoutOptions.cs`.

```json
{
  "key": "garage-classic",
  "name": "Garage classic",
  "layout": "Storefront",
  "suits": ["AutoRepairShop"],
  "colors": { "main": "#1f3a5f", "accent": "#e8a33d" },
  "heroImage": "images/bays.jpg",
  "options": {
    "hero": "photo-behind",
    "heroHeight": "tall",
    "statusBar": "hours",
    "mainButton": "both",
    "first": "facts",
    "menuStyle": "bar"
  }
}
```

Fonts are `@font-face` rules in `theme.css` pointing at `fonts/`. The
theme's main and accent colors come after the group's own and before a
parent group's; the main color also shades the menu and footer. Every rule
in `theme.css` should start with `.theme-{key}`.

A new option (a "split hero", say) is a small code change in the layout;
after that every theme and group can use it. Community gets its own options
the same way (side column on the left or right, "This week" on or off).

### What each type sets (its website starter)

Kept in the type's package (a new **Website** tab), copied with Copy from
live:
- **Looks offered** (layout + theme pairs) and the **default** one.
- **Menu sections** a new site gets: titles, addresses, introductions.
- **Home page boxes:** already per type (`TypeHomeBox`).
- **Logo rule:** generated from the PTA template (PTA only) or none.
- **Extra logo slots** and what they're called ("School crest"; none for a shop).
- **Schedule:** school days (A/B), opening hours, or neither.

**When an Organization's site is created** it copies its type's starter and
uses the type's default look. From then on the site's menu is its own; its
look can be switched any time from the type's list. Later changes to a
type's starter are offered to existing sites, never forced.

**The first starters:**

| | Community group | Business (any) | Auto repair shop | PTA (today's setup, kept) |
|---|---|---|---|---|
| Default look | Community layout, plain theme | Storefront layout, plain theme | Storefront layout, a garage theme | Community layout, today's PTA look |
| Menu | Home, News, Calendar, About Us, Contact, Members (off) | Home, Services, About Us, Contact | Home, Services, **Good to Know** ("car care tips": upkeep and maintenance articles), About Us, Contact, plus "Check in" when Shop Queue is on | Home, News, Calendar, Get Involved, Good to Know, About Us, Contact, Members |
| Home boxes | Meetings, Join | Hours, Services and prices | Hours, Where to park, Services and prices, Check in | As now (School hours…) |
| Logo | None (name only) | None | None | Generated from the PTA template |
| Extra logo slots | Partner logo | None | None | School crest, District logo, Partner logo |
| Schedule | None | Opening hours | Opening hours | School days (A/B) |

**Moving to it:** a one-time step copies today's defaults into the PTA
type's starter and makes today's look the "Community" layout with a "PTA"
theme, so PTA sites look exactly as now. Every other existing type gets the
Community group starter. Existing sites keep what they have.

## 4. The front page

Questions it must answer now (header of `PortalHome.razor`):
- What is Central Portal, and is it for a group like mine **or a business like mine**?
- What does it cost? (Free for nonprofits and volunteer groups; businesses pay.)
- How do I find a group or business, or get a site for mine?

Changes:
1. **Hero:** "Websites and tools for community groups and local businesses".
   Pill: "For PTAs, leagues, community groups & local businesses". Buttons:
   **Find a group or business** and **Get a site for yours**.
2. **Two audiences, side by side** under the hero:
   - *Community groups:* "Free. Your website, calendar and members, in your
     group's own words." → Find your kind of group.
   - *Local businesses:* "Your website, plus tools your customers use:
     check-in from their phone, a status board for the waiting area, quotes
     they agree to online." → Pricing / Talk to us.
   The business card shows only when a Business type is ready (section 1).
3. **How it works** (Type → Organization → Website): add a business example
   ("an auto repair shop and its customers") next to "a council and its
   school PTAs".
4. **Kinds of group:** the chips (PTAs and PTOs, PTA councils…) come from the
   **Shown** types instead of a fixed list, with businesses as their own row.
5. **Words across the portal:** "groups" becomes "groups and businesses"
   where it means both: `/organizations` (title, filters, "Talk to us"
   form), the directory cards, About, and the Tools page (a "Business"
   category: Shop Queue).
6. **CLAUDE.md §0:** Central Portal is an operational hub for community
   groups **and small businesses and their customers**; update the
   PortalHome requirements to match.
7. Tests: PortalHomeTests and PortalPagesTests for the new wording, and that
   the business card is hidden until a Business type is ready.

## Order of work

1. Type kind (Community group / Business) and the Members word (sections 1-2).
   _Built 2026-12-22: Description tab "For", Terminology tab "One member is
   called / More than one", copied by Copy from live; a new site's
   members-only section takes the plural ("Customers"). Front page and
   sponsor rules use the kind in later steps._
2. Layouts: turn today's look into the **Community** layout (no visible
   change), then build **Storefront** for National Car Care.
   _Built 2026-12-22: `Site.Layout` (null = Community; `SiteLayouts`), picked
   on Site admin → Branding → **Look**. Storefront has its own header (logo
   and name left, menu right, the tools' visitor buttons and a call button)
   and home page (hero with the main button, hours / where we are / reach
   us, the home boxes, Good to Know articles). Tools offer visitor buttons
   through `IToolManifest.VisitorActions` (Shop Queue: Check in, Your car's
   status). A business's footer says "Hosted by Central Portal", not "free"._
3. Website starter per type (menu, boxes, logo rule, looks offered), with
   the PTA starter keeping today's look.
   _Built 2026-12-22: a type's **Website** tab sets the default look (unset:
   by kind), the logo rule (`TypeLogoRule`: PTA template or none; the
   migration gives the type keyed PTA the template, replacing the old
   key check) and a starter menu (`TypeSiteSection`). A type with no menu of
   its own uses the built-in one for its kind: a community group gets
   today's menu (so the PTA and other existing types need no step), a
   business gets Services, About Us, Contact, Customers. Every site still
   gets a members-only section and home boxes. All of it is in the package
   (an older live's missing logo rule leaves it as it is). Not yet: logo
   slot names and the schedule kind (opening hours aren't built), and
   "looks offered" waits for themes (step 4)._
4. Themes: layout options in code (Storefront and Community), themes in
   the database, Global Admin → Themes (import and export a zip, check,
   versions, Copy from live), and theme choice in the group's **Look** picker.
   _Built 2026-12-22: `LayoutOptions` (code); `Theme`, `ThemeVersion`,
   `ThemeFile` tables; `ThemeService` (import checks, versions, export,
   Copy from live at `/api/themes/export`); files served at
   `/themes/{key}/{path}`; Global Admin → Branding → **Themes** and its
   Copy from live; the Look card picks layout, theme and options
   (`Site.ThemeKey`, `Site.LayoutOptionsJson`); a type's Website tab picks
   a default theme (`DefaultThemeKey`, used when offered). Starter theme
   source: `Themes/garage-classic/` (a test imports every folder there).
   Not yet: a "preview this look" before switching, a group's own hero
   photo, and "Open now" (needs opening hours)._
5. Front page and portal wording, and CLAUDE.md §0 (section 4).
6. `Site.PtaId` generalized (an ID label from the type, not required).

## Notes from the Inbox

**2026-12-23: "Expand the home page beyond groups, to customers, members, businesses."**
The front page in section 4 is already built: the hero ("Websites and tools
for community groups and local businesses"), the two side-by-side cards, the
business example in How it works, the business chips, "Find a group or
business" and "Built for community groups and local businesses". It stays
hidden, showing the groups-only wording, until at least one Organization Type
is **For: Business**, **Shown**, and **Preview** or **Available**
(`PortalHome.IsReadyBusiness`). That's why the live page still reads as
groups only. To turn it on: Global Admin → Organization Types → the business
type (e.g. auto repair) → Description tab: For = Business, Shown on, status
Preview. Still to do from section 4: point 5 (portal-wide words: `/organizations`,
directory cards, About, the Tools page's Business category) and point 6
(CLAUDE.md §0). The wording ("members" vs "customers") already comes from each
type's Terminology tab.

**2026-12-23: Site notice says "continued development", not "early development".**
Done: the default wording changed, and startup swaps the old wording wherever
it was never edited (Portal-wide and per site). Wording someone changed in
Global Admin → Global Settings is left alone.
