# Data Rights: Export and Delete

Central Portal holds information about groups and the people in them. Any group
or person should be able to **get a copy** of what we hold and **have it
deleted**, and get that copy *before* it's deleted. We're early in development,
so this is designed in now rather than bolted on later. Summary in CLAUDE.md §0d.

Status: **principles set; features not built yet.** Not legal advice. Have a
lawyer review this before launch, especially the parts on which laws apply.

## Which laws, roughly

- **Virginia: VCDPA** (Consumer Data Protection Act, in force since 2023). As we
  understand it, it applies to businesses handling the data of 100,000+ Virginia
  residents a year, or 25,000+ when over half their revenue comes from selling
  data. Nonprofits are exempt. Central Portal may well be outside it today
  (small, no data sales), but we'll follow its rules
  anyway: they're reasonable, and growth or a change in setup could bring us in.
  Rights: **access, correct, delete, get a portable copy, and opt out** of
  targeted advertising, data sales and profiling. Answer within **45 days**.
- **GDPR** (EU). We don't serve the EU, but it's the strictest common standard,
  and anyone can visit. Its rights are similar, plus a **one-month** answer time.
- **COPPA** (US, under 13). Already shapes md/YoungMembers.md: no logins under
  13, and guardians manage young members' data. Deletion requests for a young
  member come from their guardian.

**Our working rule:** meet the strictest of these for everyone. Answer within
**30 days**, collect as little as we can, never sell data, and never do ad
tracking (md/PostLaunchTasks.md, "Funding Central Portal").

## What we hold today

| Data | Belongs to | Where |
|---|---|---|
| Organization: name, IDs, description, Info (address, phone, contact email, meetings, join link), links | The organization | `Organizations`, `OrganizationLinks` |
| Outreach notes and contacts (Global Admin only) | The organization (and the contact people) | `Organizations.Outreach*` |
| Hosted site: settings, branding, content, menu and pages, uploaded logos and images | The organization | `Sites`, `SiteContentItems`, `SiteSections`, `SitePages`, `wwwroot/uploads/...` (incl. `page-images`), `generated-logos` |
| Pictures for pages: the file (cleaned on upload: location, date, device and other hidden details removed, turned upright, shrunk past 2,000px), its fingerprint, and each owner's entry (name, who uploaded it, when). One file is shared by every owner that uploaded the same picture | The organization (or the type, or Central Portal); the file is deleted when no entry uses it | `Pictures`, `PictureFiles`, `PictureLimits`, `wwwroot/uploads/pictures/` (and older `page-images`) |
| Account (login) and person record: email, name, phone | The person | `AspNetUsers`, `People` |
| Person records for people who haven't signed in yet (email, name a group entered) | The group that added them, until the person signs in; then the person | `People.AddedByOrganizationId` (deleted with that group unless another group has a role for them; deleted when their last role is removed) |
| Memberships and roles | The person, within an organization | `OrganizationRoles`, `CustomRoles`, `BoardPositions` (deleted with the organization; the person's account stays) |
| Platform roles (Global Admin, Portal admin) | The person | `PlatformRoles` |
| Sign-in history: time, IP address, browser, referring site | The person | `LoginHistory` |
| One-time sign-in links from Central Portal to a group's site: who, which site, when made and used (token stored only as a hash; unused ones deleted after a day, used ones after a year) | The person | `SignInHandoffs` |
| Sign-in email log: the last 100 sign-in code requests (email entered, time, IP address, browser, site, result, mail server reply, and whether it bounced and why; never the code). Older rows are deleted as new ones come in, so it holds days, not months | Nobody: it is a short rolling log for finding mail problems, not part of export | `SignInEmailAttempts` |
| Email failure log (addresses masked) | Nobody identifiable | `logs/email-errors.log` |
| Database backups (host) | Copies of all of the above | Host's backup rotation (period not yet known: see Still to do) |

Keep this table current: **any new feature that stores personal data adds its row
here**, and gets included in export and delete (see "Rules for new features").

## Export ("give me a copy")

- **Organization export:** a single download (`.zip`) with the organization's
  data as JSON (readable and re-importable), a plain-language summary, and its
  files (logos, images, content). It includes its hosted site, links, Info,
  members and roles (names, emails and roles, no sign-in history), and our
  outreach notes about it.
- **Person export:** their account, profile, memberships and roles in every
  group, and their own sign-in history.
- **Who can ask:** a group's admins for an organization export; a person for
  their own; a guardian for a young member's.
- **How:** Global Admin generates it (and later a self-serve button). The download
  link is single-use and expires, and every export is logged.

## Delete

- **Retire, don't delete (built).** Groups are also our outreach and customer
  history, so a group that stops using Central Portal is **retired**, not deleted:
  `OrganizationService.RetireOrganizationAsync` records when and why, hides it
  (Visibility Archived) and archives its website (hidden from search; visitors go
  to the directory listing). **Bring back** restores it, unlisted, with its
  history. A retired group **can't be added again** by hand or by import (same
  type, same name or ID): the admin is pointed to the retired record, so nobody
  restarts a group without knowing what happened. "Take website down" on the
  Website & branding tab archives just the site; the group stays.
- **Permanent delete is for legal requests only** (a data-deletion request under
  the laws above). Today it's allowed only for a retired group with no website
  record, confirmed by typing its name. The full flow below is still to build:
- **Organization delete** (legal request) becomes a deliberate flow, not just a button:
  1. Show **what will be deleted**: its site, content, files, links, members'
     roles in it, grants and child organizations, with counts.
  2. **Offer the export first** (and record whether it was taken).
  3. **Confirm by typing the organization's name.**
  4. Delete everything it owns, **including its hosted site** (today the site is
     left behind, and startup's `BackfillOrganizations` would then recreate an
     Organization for it). People's accounts stay, since they may belong to
     other groups; only their roles in this group go.
  5. Keep a **deletion record** with no personal data: what was deleted, when,
     by whom, and on whose request.
- **Child organizations:** never deleted silently. Delete or reparent each first,
  as today.
- **Person delete:** removes their account, profile, memberships and sign-in
  history. A young member is deleted at their guardian's request. Where a group
  needs a record (e.g. "a board member approved this budget"), the name is
  replaced with "Former member" rather than leaving a gap.
- **Backups:** deleted data disappears from the host's backups as they rotate out.
  State that rotation period in the privacy notice. Never restore a deleted
  group's data from a backup without a new request from them.
- **Soft delete first?** Retiring is the everyday "soft delete". For a legal
  request, a short grace period (e.g. 14 days) before the purge guards against
  mistakes; decide when building, and if used, say so in the notice.

## Keep less to begin with

- **Sign-in history:** keep about 12 months, then summarise or delete (IP
  addresses especially). `LoginHistorySummary` already exists for counts.
- **Arrival cookie** (`cp_arrived_from`, 1 day) and sign-in tracking go in the
  privacy notice (already on the to-do list).
- **Outreach contacts:** delete when a group says it's not interested and asks us
  to stop, or after a period with no contact.

## Rules for new features

1. Every record that holds personal data **belongs to an Organization or a
   Person**, so it can be found, exported and deleted.
2. Add it to the **"What we hold"** table above.
3. Include it in **export** and **delete** when the feature is built.
4. Records from an integration carry their source (CLAUDE.md §0a). Deleting
   ours doesn't delete theirs: say so, and point to the other system.
5. Collect the least that works, especially for young members (§0c).

## Still to do

- ~~Privacy notice page~~: done, `/privacy` (Privacy/Index.razor). Keep it in
  step with the table above. It names the operator (Jonathan Delfraisse, as an
  individual; it hosts community groups, nonprofits and small businesses, so it
  no longer says it will become a nonprofit, 2026-12-22), the contact
  (support@centralportal.org) and who handles data for us (MochaHost: hosting,
  database, email). Pages load nothing from other companies (the font is
  served from wwwroot/fonts); keep it that way, or add the service there.
- **Database backup plan**: how often, where (not only on MochaHost), how long
  kept, and a tested restore. Then state the period on `/privacy`.
- Terms of use page (`/terms`): what groups may post, who owns content, removal
  of abuse, "free for nonprofits and volunteer groups, with notice before any change;
  businesses pay a monthly price" (/pricing). Lawyer review.
- Organization export and the guarded delete flow (above).
- Person export and delete.
- Retention clean-up job (sign-in history).
- Lawyer review before launch.
