# Young members, guardians and youth protection

Status: design only, except the base it stands on: **Person is split from Account** (2026-12-15, `Person`, `PersonLookup`). Guardianship and the young-member settings aren't built. This belongs in the membership move from Sites to
Organizations (CLAUDE.md §1a): splitting Person from Account is easy during that move and hard after it.
It doesn't block the first PTA unit site.

The public promise is the `/young-members` page. Whatever we build must keep every rule on that page.

## Who has young members

- **Scouts and youth sports:** young members are the core of the group.
- **PTA:** students can be members too ("PTA needs everyone's voice, including students").
  See PTA's [student membership poster](https://www.pta.org/docs/default-source/files/why-pta/2025/pta_studentmembership_poster_en.pdf).
- **Booster clubs and similar:** possibly.

Each Organization Type decides whether it has young members, and what it calls them ("Scout", "Player", "Student")
on its Terminology tab.

## Model

- **Person**: someone a group keeps a record of: name, member ID (e.g. BSA Member ID) and memberships. A Person may
  have no login.
- **Account**: a login, linked to at most one Person, who is the account holder.
- **Guardianship**: an explicit link from a guardian Person to a young Person, with the relationship (parent, legal
  guardian…) and whether the guardian can manage the record.
  - A young person can have several guardians, and a guardian can have several young people.
  - One guardian can't remove another; only an admin can.
- **Membership** belongs to a Person, in an Organization, for an Operational Cycle, with a role (young member, adult
  leader, parent…). A guardian doesn't have to be a member.
- **Access is explicit**, like `ParentAccessGrant`:
  - A guardian manages only the young people they're linked to.
  - Leaders see their own group's young members because of their role there.
  - Nothing cascades.
- **Imported records carry their source** (§0a). For example, a Scoutbook sync brings parent–youth links with it.

## How a young person joins

- **Usually a guardian adds them**, from the guardian's own account.
- **A teen (13+) with their own email can sign up and join on their own**, if the Organization Type allows it.
  - They can link a guardian at any time.
  - A type can require a guardian link before membership is active.
- **Under 13: never an own login.** An adult always manages the record. This keeps us from collecting personal
  information directly from children under 13 (COPPA). Have this checked before launch, since state laws add more.

## Organization Type settings (next to Terminology)

- Young members allowed? (No / Yes)
- What a young member is called.
- Teens may join on their own? (No / Yes / Yes, but a guardian must be linked)
- What information is collected: age group or grade by default; birth date only if the type truly needs it.

## Protections (fixed, not optional)

1. **Never public:** young members don't appear on community pages, directories, Fast info or anything anonymous
   visitors see. They're visible only to their linked guardians and their group's leaders.
2. **No private adult-to-young-member messages.**
   - Anything sent to a young member also goes to every linked guardian.
   - A teen with no linked guardian only gets group-wide messages, never one-to-one messages from an adult.
3. **No own login under 13.** A teen login is visible to any linked guardian.
4. **Collect as little as possible.** Photo and media consent is tracked per young member and set by a guardian
   (or by the teen if none is linked, and the group's rules allow it).
5. **Turning 18:** guardian management ends (view-only, or the link closes), and the young adult can claim the record
   with their own login.

## Guardians act for their young members

The common case is a guardian doing things for the young people they're linked to, from their own login,
e.g. RSVPing their young pool players to each match date (see "Events with RSVPs" in md/PostLaunchTasks.md).

- **One place for the whole family:** a guardian with two young members sees both and answers for each.
- **A record is often just a name**, plus a member number if the group uses one (the Organization Type's
  Member ID on its Terminology tab). Nothing else is needed for this to work.
- **Teen with their own login:** acts for themselves. A linked guardian can see what they did and change it.
- **Organizers** see names and answers only for their own group's young members, because of their role there.
