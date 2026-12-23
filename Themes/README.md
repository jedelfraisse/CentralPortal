# Themes (source folders)

Each folder here is a theme in the import format (md/GroupsAndBusinesses.md,
"Themes"). The app doesn't read this folder: zip a theme's folder and import
it on live at Global Admin → Branding → Themes, then show it and set its
status. Dev and stage get it with **Copy from live**.

To change a theme, export it from live (or edit it here), change it, and
import the zip again: it becomes the next version, and the old one stays.

Rules the import checks: `theme.json` is valid and its options are ones the
layout offers (`SiteEngine/Entities/LayoutOptions.cs`); only `theme.json`,
`theme.css`, `preview.*`, `fonts/*.woff2|woff` and `images/*`; the CSS uses
only the theme's own files (no outside `url()`, no `@import`). No HTML,
script or SVG. Use self-hosted fonts with a license that allows it.
