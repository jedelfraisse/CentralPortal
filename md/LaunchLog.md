# Launch Log: what was built and decided on the way

_Moved out of [LaunchFocus.md](LaunchFocus.md) on 2026-12-16, so LaunchFocus
holds only the main goal and what's left for it. Newest notes sit beside the
item they finish. Ideas here that aren't built yet (logos for pages, a
picture library, boxes beside section pages, menus per type, the foundation
list) wait until after launch unless LaunchFocus lists them._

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
  pages has its own pages (`SitePage`), listed on the section's own page
  (and in a drop-down under it in the menu only if the group turns that on,
  `ShowPagesInMenu`: Jonathan, 2026-12-16, so visitors click "Good to Know"
  and see every page, rather than skip it for the drop-down). Built-in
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
   _Jonathan (2026-12-16): the library also shows **where each picture is
   used** (the pages and home page boxes whose text has its address) and
   lets an admin **delete** one: straight away when nothing uses it, else
   only after seeing the pages it would leave without a picture. Pictures
   nothing uses are marked, so old ones can be cleared out._
   _Jonathan (2026-12-17): pictures live in **four places**, each marked
   with who it's shared with:_
   - _**Central Portal's** pictures, which Jonathan shares with everyone;_
   - _the **Organization Type's** (shared with every PTA, say);_
   - _the **group's own**;_
   - _its **parent group's** (the council's, for a school PTA)._

   _A group can use all four but change only its own; the rest are read
   only to it (CLAUDE.md §1a: a parent's pictures reach a child to use,
   not to edit). An **Images** tab in Site admin, and one in Global Admin
   for Central Portal's and each type's. Global Admin also tracks sizes,
   with limits: a largest size for one picture and a total per group. The
   editor's **Picture** button opens a chooser over the four, with upload
   (into the group's own pictures, or the level the person administers).
   Since 2026-12-17 a picture can be sized and placed in the text with
   Markdig's generic attributes, kept to pictures: pixels,
   `![Logo](url){width=40}`, or our own classes (Jonathan's idea: predefined
   classes, not styles), `{.icon}`, `{.small}`, `{.medium}`, `{.large}`,
   `{.left}`, `{.right}`, `{.center}`, `{.round}`, combined as
   `{.small .right}` (`PageMarkdown.PictureClasses`, drawn as `pic-*`).
   A picture gets one size and one place: `{.left .right}` keeps the last
   written. Anything else written in braces is dropped. The editor's help
   lists them. `{.logo}` (Jonathan's layout for the apps page): a logo two
   lines tall, the bold name after it on the first line and the links on
   the second; in a table it sits in the cell's left padding, and on phones
   a table of logos stacks, one item at a time. On phones any other wide
   table scrolls sideways (links kept on one line with `&nbsp;·&nbsp;`)._
   _**First step built 2026-12-17:** `PictureFile` (one stored file per
   SHA-256 fingerprint, at `/uploads/pictures/{hash}.ext`), `Picture` (each
   owner's entry: Central Portal, a type or a group) and `PictureLimit` (a
   default row: uploads up to 10 MB, shrunk past 2,000px on the longest
   side, 200 MB per group; a row per group overrides it). Uploads are
   cleaned first (`PictureCleaner`: saved again from the pixels, so GPS,
   date, device and other hidden details go; turned upright; shrunk), and
   the fingerprint is taken after cleaning, so the same picture uploaded
   again is reused, not kept twice ("Your group already had that
   picture"). The editor's **Picture** button opens a chooser of the
   group's own pictures with **Upload**, and says what upload does; the
   privacy page has "Pictures you upload". Earlier uploads in
   `page-images` are cleaned in place at startup and given to the groups
   whose pages use them. Still to come: Central Portal's, the type's and
   the parent's pictures in the chooser, the Images tabs, where-used and
   delete._
5. **A Site admin link for everyone who can edit something,** in the account
   bar, not just officers and admins (e.g. a section's "Roles that can edit"
   roles). Site admin already shows each person only the tabs and controls
   they can use.
   _Built 2026-12-16: the link shows to admins, anyone who can post, and
   anyone with a website edit right (`WebsiteRights.Any`)._
6. **The group's own colors on Branding? (asked 2026-12-16)** Today only
   Global Admin sets a site's colors (Sites → a site: primary, accent, top
   bar, four footer shades); Site admin → Branding has the name and logos
   only. Recommendation: **yes, a group's admins set their own colors**, with
   fewer choices than Global Admin so a site can't become unreadable:
   - **Branding becomes sub-pages** (tabs, CLAUDE.md §7c): *Name & logos*
     (today's), and *Colors*; item 3's logo choices and item 4's picture
     library fit beside them.
   - **Two colors to pick:** a *main color* (dark: the menu, the footer,
     titles; white text sits on it) and an *accent* (the active menu item,
     the band's line and tint, highlights). The top bar and the four footer
     shades are worked out from the main color; Global Admin keeps every
     setting for the rare site that needs them.
   - **A live preview** (the masthead, menu and a title band, like the
     name's preview) and a **contrast check**: a main color too light for
     white text is refused with a darker suggestion.
   - **"Use our parent group's colors"** clears them, so the site follows
     its council's colors again (they already pass down, `SiteThemeExtensions`).
   _Built 2026-12-16: Branding → **Name & logos** | **Colors**
   (`?tab=branding&part=colors`, `BrandingColors`). The shades come from
   `SiteColors.From` (top bar and footer darker steps of the main color);
   the main color needs 4.5:1 with white text and the accent 3:1, else a
   warning offers a darker color to try. Global Admin's own color fields
   are unchanged._ _A warning, never a stop (Jonathan, 2026-12-16): if a
   group picks colors that are hard to read, that's its choice._
   _Inbox (2026-12-16), built: **black menu text** for a bright main color
   white doesn't read well on (#ED1C24). Colors has **Menu text: White |
   Black**; a too-light color's warning offers "Use black menu text". Black
   needs 4.5:1 too. It covers the menu, the footer's first strip, and buttons
   and date tiles in the main color (`--menu-text-color`); the lower footer
   strips start from a shade white reads on. Saved as `Site.MenuTextColor`
   and inherited with the main color._
   _Also built 2026-12-16 (Jonathan): a **name at the top** on Name & logos
   (`Site.HeaderName`), for a long name like "Bayside Elementary School
   Parent Teacher Association" shown as "Bayside Elementary PTA"; page
   titles and listings keep the full name. And a logo a parent group's site
   provides (school crest, district, partner) can be hidden on a unit's
   site: **Remove** beside it, then **Put it back** (`Site.Hide*`).
   Removing the unit's own upload brings the parent's back. The masthead
   no longer shows the same picture twice (a parent's district logo used
   to fill both the crest and the district slots)._

**The Calendar's Schedule: A/B days, game days and days off (2026-12-16,
built; ahead of the launch tasks at Jonathan's word).** A school runs on an
A/B rotation; a league could have Game 1 on 12/16 and Game 2 on 12/17. So
each weekday on the schedule has a **label** ("A", "B", "Game 1") or is a
day off, with a note (`ScheduleDay`, `ScheduleService`). It's part of the
Calendar: Site admin → Menu & pages → the Calendar row's **Schedule** button
(`?tab=pages&part=schedule`, `SchedulePanel`), for the Website's
`EditSchedule` action (officers by default; the PTA and the school office
both keep it). **+ Add a day** adds one at a time. **+ Read in a calendar**
takes a school's A/B calendar PDF and, optionally, the district's calendar
PDF (`DayCalendarPdf`, with PdfPig): the A/B file is read by position (day
numbers give the grid; each box's bold letter and labels), the district
file by its legend ("Labor Day: Sept. 4 and 7", lists under a "closed"
heading). The two are checked against each other
(`ScheduleService.Combine`) and shown as months, with anything odd flagged,
to fix before **Save** (it replaces only those dates). Click any day later
to change it; on a rotation (labels of one or two characters), "Move the
letters along after this day" handles a snow day. Bayside's 2026-27 files
read cleanly: 180 school days (90 A, 90 B), 39 days off, no flags. Shown on
the group's home page band ("Wednesday, December 16 · A day", "Game 2")
and the Calendar page's **Schedule** (months from now on). Next for it:
SignalHub's lobby board (md/SignalHub/DevFestPresentation.md).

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

**From the inbox (2026-12-16, third round):**
- **Pictures on pages: already there.** The page editor's **Picture**
  button uploads a PNG, JPG, GIF or WEBP (up to 5 MB, never SVG) and puts
  it in the text at the cursor; Preview shows it.
- **Save goes back where you came from (built).** "Edit this page" and
  "Add a page" on the website open the editor with `?from=page`; Save
  returns to the page (at its new address if its title or section
  changed), Cancel and Back return to the page (or its section for a new
  one), and Delete to the section. Opened from Menu & pages, all return to
  the list as before.
- **"See the list" beside "Add a page" (built).** A section's page on the
  website, and each page in it, has a **See the list** link for editors:
  Menu & pages showing that section only (`?section=`), with **Show all
  sections**. Its pages can still be put in order there.
- **Sort a section's pages A–Z (built).** A section's edit form has **Sort
  its pages A–Z by title** (`SiteSection.SortPagesByTitle`). When it's on,
  the section's page list, its menu drop-down and Menu & pages all list
  pages by title (case ignored); new and renamed pages fall into place, the
  up/down arrows are hidden and the section shows an **A–Z** badge. Off, the
  order set with the arrows comes back.
- **Policy pages on a group's site say whose they are (built, inbox).** A
  group's footer links Privacy and Young members, which are Central Portal's
  pages. On a group's site each now opens with a note (`HostPolicyNote`):
  this is Central Portal's policy as the website's host, not the group's or
  any group it belongs to or works with. Young members drops its "Coming
  soon" panel and directory button there (Central Portal's own plans). The
  footer links now read **Central Portal privacy** and **How Central Portal
  protects young members**.
- **Title band subtitle wraps on group sites (inbox).** It was cut to one
  line with "…"; now it wraps like on Central Portal. Phones still show the
  title only. Then (2026-12-17, Jonathan's sketch) the band has two rows:
  the way back, title, page buttons and signed-in box on the first, the
  subtitle on its own row under them, full width on a group's site and as
  long as it needs (Central Portal keeps a reading width).
- **App logos for Bayside's "School Apps & Online Resources" page (inbox,
  asked 2026-12-17).** Jonathan asked whether the logos on VBCPS's App
  Central flyer could be cut out for free use. Answer: they aren't free to
  use; each is its company's trademark (ParentVUE, ParentSquare, Zūm,
  Seesaw, SchoolCafé, Securly, SignUpGenius, SchoolCash Online, Canvas). A
  PTA showing a logo beside the app's name to say "this is the app the
  school uses" is ordinary nominative use, as long as it doesn't suggest
  the company backs the PTA. The flyer's copies are too small (about 60px)
  to look good; each company's own press or brand page has proper ones.
  Then Jonathan found VBCPS's newer one-pager (OnePager.pdf, with GoFan):
  its 10 icons were rendered from the PDF at about 230px into the
  workspace's `app-logos/` folder for him to upload. And a picture inside
  a table in page text now shows as a small icon (2.5rem) beside its text,
  for any group; the editor's help says so. The page keeps a note at the
  bottom that the names and logos belong to their companies.
- **Removing a partner logo also took the district logo (inbox, already
  fixed).** Fixed in b541dff on 2026-12-16: a parent's district logo was
  filling both the crest and district slots, and an inherited logo now has
  its own **Remove** and **Put it back**. Live Bayside shows its crest and
  district logo with the partner logo gone.
- **Tabs in page text (built).** For Bayside's bell schedule (one tab per
  grade), but any page can use them. Jonathan chose Markdig's own syntax,
  custom containers, over one of our own:

  ```
  ::::tabs
  :::tab 6th Grade
  ...any formatting: tables, lists, links, pictures, headings...
  :::
  :::tab 7th Grade
  ...
  :::
  ::::
  ```

  Four colons around the tabs, three around each: Markdig closes every
  open container with three colons at a bare `:::`, so the first tab's end
  would end the group (checked; a test keeps it). Safety: only the block
  containers are on (Markdig's inline `::text::` would have changed
  existing pages), and our renderer replaces Markdig's, which made the word
  after `:::` a CSS class; `tabs` is the only name known, any other
  container shows its text with no wrapper, tab names are escaped, ids are
  ours (`pt1-6th-grade`, unique per page, across boxes). The HTML shows
  each tab's name as a heading over its text (no script, print);
  `wwwroot/page-tabs.js` makes WAI-ARIA tabs (← → Home End, Tab into the
  panel), remembers the tab last opened per page on the device, and opens
  the tab a link points into. Tab names stay out of "In this article"; a
  `---` inside a tab is a line, not a new box. On phones the tab row
  scrolls sideways. The editor has a **Tabs** button (inserts an example)
  and a "How tabs work" note under the text box. Tested in
  `PageMarkdownTabsTests` and in Edge (two groups on a page, keys,
  remembering, links, no script).

**The Calendar page (2026-12-16, built).** Posted events and to-dos
used to reach only Home's "Coming up"; the Calendar page now shows them,
in views like Google Calendar's (LaunchFocus.md, "The Calendar"):
**Today**, **‹ ›**, the range, and a menu with **List** (four weeks from
the day; the default on phones), **Week** and **Month** (the default on
wider screens) and **Show weekends**. Every day carries its A/B letter
or "No school" from the Schedule (List joins a break into one line:
"No school: Winter Break, through Fri, Jan 1"); a multi-day event shows on
each of its days, a to-do on its due date in red. A date opens a pop-up
(when, where, description, tag, link); a full Month day has "+N more".
The view and day are in the address (`?view=month&date=…&weekends=0`),
the last view is remembered on the device, and T, L, W, M and ← → work
(`wwwroot/calendar.js`). Today is drawn in the menu bar's colors, since
a group's primary color can be white (Bayside's is). Members-only dates
show only to members. Logic in `CalendarView` (tested), dates from
`SiteContentService.ListDatedAsync`. The month-by-month Schedule section
is gone from the page (its days are in every view); Site admin's
Schedule keeps it.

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

**From the inbox (2026-12-16, third round), built:**
- **Sub-items in lists.** The page editor has **Indent** and **Outdent**
  buttons, and Tab / Shift+Tab in the text box indent and outdent instead
  of leaving it (two spaces: a list item indented under another is its
  sub-item). Esc, then Tab, leaves the box, so keyboard users aren't stuck.
- **A page's one-line summary is in its title band,** under the title (and
  still in the section's list).
- **Text color?** Markdown has none, and pages don't allow HTML (it could
  carry script), so there's no free color. Instead there's **Highlight**
  (`==text==`, the editor's Highlight button), drawn in a tint of the
  site's own accent color, so it always matches the site and stays
  readable. If a group needs more, add named styles later (e.g. "Important"
  in the accent color), never a free color picker.

**From the inbox (2026-12-16, fourth round), built:**
- **The browser tab's title follows the page.** It only changed on a full
  reload: the page title outlet (`HeadOutlet`) wasn't interactive like the
  pages (`App.razor`).
- **Admin pages get the title band** like every other page, with the
  signed-in box on it: Site admin ("The tabs you see come from the roles
  your group's admins gave you…"), Global Admin, Portal's Site admin, and
  the page and post editors. Their sections sit under the band on a bar in
  the menu's color (`.admin-tabs`), the one you're on in yellow, as in
  Jonathan's sketch. No admin page falls back to the old sign-in strip now.
- **LaunchFocus is the main goal** (Jonathan's two sites, no "coming soon"
  anywhere) and what's left for it; this log took the rest.

**From the inbox (2026-12-16, fifth round):**
- **News is hidden on both sites for now** (each site's Menu & pages); News
  from posts moves to after launch.
- **Luxford is live** at its centralportal.org address; the luxfordpta.org
  domain moves over once its content is in.
- **Admin wording and colors:** clearer subtitles ("You see the tabs that
  your roles in this group allow…"). The tab you're on is now in the site's
  own colors (menu text color behind, main color for its words), not the
  sketch's yellow.

**Several calendars per group, shared whole (2026-12-17, built).** As
designed in LaunchFocus.md, "The Calendar":
- **Calendars** (`SiteCalendar`, `CalendarService`): every site has at
  least one, named for its type ("PTA Calendar"); a group adds more on
  Site admin → Menu & pages → Calendar → **Calendars** (the Calendar row's
  button, for the Website's EditSchedule). Each has a name, **Show only
  the title on its days** and **Share with our {children}**.
- **Each date is on a calendar.** Events and to-dos pick one on the post
  editor when there's more than one; days (A/B letters, game days, days
  off) are kept per calendar: each calendar's **Days** button opens the
  Schedule screen for it, read-in included. The migration
  (`SiteCalendars`) put each site's posted dates on its own calendar and
  its schedule's days on a titles-only **A/B Calendar** ("Schedule" for
  a league's game days).
- **Sharing:** a calendar shared by any group above (any depth, like
  `SiteAncestry`) shows on the Calendar page and home page of each group
  under it, tagged with the calendar's name, unless that group unticks
  **Show on our calendar** (`HiddenSharedCalendar`). Only public dates go
  down; members-only stay home. Nothing is copied.
- **The Calendar page** draws all shown calendars together; when there's
  more than one, the view menu lists them with checkboxes, remembered on
  the device. A titles-only calendar's dates have no pop-up. "Today" comes
  from the group's own calendars before a parent's.
- Not yet: per-calendar "Roles that can edit", subscribing from a phone
  (iCal), a School year view, and the Site checker's warning when a
  group's day and a parent's day off fall on the same date (both show).
- **Menu & pages** sections start folded; **Show all sections** keeps the
  one being looked at open.

Later:
- **Menus per Organization Type**: the premade sections come from the type's
  package (a PTA's, a league's), not one fixed list.
- **Lists with their own fields** (clubs, teams: a generic list type whose
  fields the group defines). An idea, not designed yet.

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
