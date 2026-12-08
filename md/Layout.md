# Layout Architecture
## Shared Layout Primitives + Type/Level Configuration

## Status

Target design, mostly unbuilt. What exists (2026-12-08): **one layout for every
organization site**, `OrganizationLayout`, at any level (md/OrganizationSites.md).
The Division layout, `SiteShellLayout`, `HeaderLayoutStyle` and the per-logo
masthead sizing are retired. See §2.

## Purpose
Layouts should not be hard-coded per organization type. Instead, Central Portal uses **shared layout primitives** that adapt based on OrganizationType and OrganizationLevel configuration.

This allows:
- PTA National → structured masthead with affiliation  
- PTA school → school‑colored masthead with crest  
- Scouts Pack → simple masthead with uploaded logo  
- Booster Club → school‑branded masthead with stadium background  
- Pool League → sponsor‑branded masthead  

All using the **same underlying layout engine**.

(The names above — "PTA National", "PTA school", etc. — are `OrganizationLevel`s.
`SiteType` only says Portal vs organization site; it never encodes a level.)

---

# 1. Layout Inheritance Model

Layout configuration flows through the same tiers as [Branding.md](Branding.md):

Site override (existing, expanded in future)
→ Ancestor sites (existing: the site's Organization's parent's site, any depth)
→ Organization override (future)
→ OrganizationLevel layout config (future)
→ OrganizationType layout config (future)
→ Shared layout primitives

**Ancestor sites** are the fallback that exists in code: a site with an unset
color or image takes it from the nearest ancestor Organization that has a site
and sets it (`SiteAncestry`, `SiteThemeExtensions`). It stands in for the
Organization-level tier until Organizations carry their own layout config.


---

# 2. Existing Layout Code (Today)

The primitives model below is a generalization of code that already exists. The
migration converts these into configuration rather than replacing them wholesale.

- **`SiteLayoutBase`** — shared base for the site layouts: role, members-only and
  not-live gates, footer quick links and terminology, theme CSS variables.
- **`PortalLayout`** — Central Portal's own pages.
- **`OrganizationLayout`** — every organization site, at any level: centred
  masthead with every logo that's set (generated, variant, school crest, district,
  partner) at one size, one menu (`MenuItemsFor`: the standard pages, plus
  "Our {children}" when the Organization has child organizations listed), banner,
  and a footer whose quick links come only from the Organization's links.
- **`SiteLayoutSelector`** — Portal → `PortalLayout`, everything else →
  `OrganizationLayout`. **`SharedPages/Home.razor`** likewise picks `PortalHome`
  or `OrganizationHome`.

**Layout variation will come from Type/Level configuration**, not from new site
types: `OrganizationLayout` reads what it shows from the Organization.

---

# 3. Shared Layout Primitives

These are the building blocks of every page.

## 3.1 Masthead Primitives
- Primary logo slot  
- Secondary logo slot (district/partner)  
- Affiliation lockup slot  
- Title/subtitle slot  
- Masthead background image  
- Accent bar  

## 3.2 Navigation Primitives
- Horizontal nav  
- Vertical nav  
- Collapsible mobile nav  
- Icon-only nav  

## 3.3 Footer Primitives
- Multi-column footer  
- Simple footer  
- Disclaimer slot  
- Social links slot  

## 3.4 Page Primitives
- Hero section  
- Content section  
- Sidebar section  
- Card grid  
- Directory list  
- Announcement bar  

These primitives are shared across all types.

---

# 4. Layout Configuration

## 4.1 OrganizationType (future)
Defines:
- Default masthead structure  
- Default footer variant  
- Default navigation style  
- Optional layout presets  

## 4.2 OrganizationLevel (Phase 2)
Defines:
- Level-specific masthead structure  
- Whether affiliation appears  
- Whether partner/district logos appear  
- Navigation style  
- Footer variant  
- Background image behavior (show/hide, position, overlay)  

## 4.3 Site (existing, expanded in future)
Per-Site layout overrides already exist (masthead logo-box sizing). Future work adds
the rest: masthead structure, nav style, footer variant.

---

## Background image ownership

The background image is split between the two documents:

- **Brand kit** ([Branding.md](Branding.md)) owns the asset — the image URL itself.
- **Layout** owns the render behavior — show/hide, position, and overlay, configurable per level.

---

# 5. Examples

> These rows are **OrganizationLevels**, configured per type; every one renders
> through `OrganizationLayout`.

### PTA National
- Masthead: primary logo + affiliation  
- Footer: multi-column + disclaimer  
- Nav: horizontal  

### PTA school
- Masthead: generated logo + school crest  
- Footer: simple  
- Nav: horizontal  

### Scouts Pack
- Masthead: uploaded logo only  
- Footer: simple  
- Nav: horizontal  

### Booster Club
- Masthead: uploaded logo + stadium background  
- Footer: simple  
- Nav: vertical  

All using the same primitives.

---

# 6. Phase Summary

### Phase 1 (done)
- One shared `OrganizationLayout` for every organization site at any level;
  Division layout, `SiteShellLayout` and per-logo sizing retired

### Phase 2+
- Introduce Type/Level layout configuration
- Convert PTA layouts into configuration presets
- Site-level overrides (masthead arrangement, nav style, footer variant) as
  options on `OrganizationLayout`, not separate shells
- Add theme presets and layout variants
