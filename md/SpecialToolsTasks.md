# Special Tools Tasks: businesses and their customers

_Created 2026-12-22. Post-launch, alongside [PostLaunchTasks.md](PostLaunchTasks.md).
These are tools for **private businesses and their customers**, not community
groups: an auto repair shop, and one-person professionals (handyman, instructor,
cleaner). Every tool here is a Central Portal Tool ([ToolsArchitecture.md](ToolsArchitecture.md)),
turned on per Organization._

## Why this is here, not in MoneyWeb

Decided 2026-12-22. This replaces the 2026-12-15 decision
(PostLaunchTasks.md, "Business websites with client logins"):

- **All business work lives in Central Portal:** clients, schedules,
  check-in, status, requests, **and who owes money**. Central Portal already
  has sign-in, Organizations with types, roles, per-Organization tools with
  their own data, and group websites.
- **MoneyWeb is for personal money** (loans, roommates), not business. The
  old "Clients & Work" issue moved here as
  [CentralPortal#4](https://github.com/jedelfraisse/CentralPortal/issues/4).
  Linking the two may come later, but not now.
- **Paying for the service** happens at delfraisse.com, as for every other
  delfraisse.com service.

## Rules: set by the type, changed per business

Each business type carries **rules** in its package, with defaults. Each
business can change them for itself (CLAUDE.md §0b: templates per type,
applied per Organization). Changes to the type's defaults are offered to a
business that has changed a rule, never forced on it (as with premade roles).

| Rule | Example default | Types |
|---|---|---|
| How customers are charged | Hourly, or per visit / per job | Professional, Shop |
| Cancellation notice, and whether a late cancel is charged | 24 hours, not charged | Professional |
| How far ahead customers can request a change or a special appointment | 2 days | Professional, Shop |
| Time slots with limits | State inspections: on the hour, 2 per slot | Shop |
| Reminder timing (once texting exists) | Day before | Professional, Shop |
| Payment terms | Due at pickup / at the visit | Professional, Shop |

## Branding: community groups *and* businesses

Central Portal now says it is for community groups. It must also speak to
private businesses and their customers. **Plan: [GroupsAndBusinesses.md](GroupsAndBusinesses.md)**
(front page, a Community group / Business setting per type, a word for
members, and each type's own looks: layouts and uploadable themes a group picks from).

- [ ] Rework the portal home, `/organizations` and the About text so that both
      audiences see themselves: "groups and their members, businesses and
      their customers".
- [ ] Update CLAUDE.md §0 (Project Identity) and the PortalHome requirements
      there, which describe Central Portal as being for community groups only.
- [ ] Organization Type words do the rest: a business type says "Customers"
      or "Clients", not "Members". _The Terminology tab has no such word yet;
      adding it is section 2 of GroupsAndBusinesses.md._
- [ ] Decide whether business tools are sold under their own product name,
      served by Central Portal underneath. This doesn't block the demo.
- [ ] Sponsor messages (PostLaunchTasks.md, "Funding Central Portal") never
      appear on a paying business's pages.

## New Organization Types

Each starts **hidden, as a Concept** ([OrganizationTypes.md](OrganizationTypes.md)).

| Type | Levels | Words | Tools |
|---|---|---|---|
| Auto repair shop | Shop | Customers, Vehicles, Bays, Technicians | Shop Queue, Customers & Messages, Balances, Customer Portal |
| Professional (Handyman, Instructor, Cleaner…; CentralPortal#4) | Business | Clients, Visits, Lessons/Jobs | Appointments, Customers & Messages, Balances, Customer Portal |

Open question: one "Professional" type with a trade field, or one type per
trade (Handyman, Instructor, Cleaner). A type per trade gives each its own words
("Lessons", "Students") but means more types to keep up.

## Tools

Shared pieces come first, so both kinds of business use them (`Requires` in the
tool manifest).

### 1. Customers & Messages (shared)

- Customer: name, phone, email, notes. For a shop, also vehicles (year, make,
  model, plate, VIN optional).
- **Text opt-in** per customer, recorded with date and how it was given. With
  no opt-in, the customer's phone number shows with a tap-to-call link, and
  the business calls from its own phone.
- **SMS texts (built last):** "Checked in", "Your start time is 10:30",
  "Ready for pickup", "Request approved". Replying STOP ends texts.
- **Provider:** to be chosen when texting is built. Twilio is one option but
  may be pricey; compare cheaper SMS services first. Before any real texts go
  out: US business-texting registration (A2P 10DLC), and a cost per text that
  the price covers.
- Customer data rights: export and delete (md/DataRights.md) must work for
  tool data **before real customers' details are stored**.

### 2. Shop Queue (auto repair shop)

The first business tool, and the one to demo. It replaces the notepad at the
counter. **The tool is generic, the type is specific** (decided 2026-12-22):
`ShopQueue` is meant for any walk-in service shop (tire, bike, phone,
computer or small-engine repair), the way PTAs and troops share the
Calendar. The Auto repair shop type supplies the words. What's brought in is
an **item** whose type says what it's called and how it's identified: a car
by license plate (year, make, model), a computer or bike by serial number
(brand, model), a phone by IMEI or serial. A shop could take more than one
kind (a car shop that also does bikes). For now the code assumes cars
(vehicle, plate, bay); those words move to the type when a second kind of
shop asks for it, not before. Not named "CheckIn", which would clash with event
tickets and check-in (CentralPortal#3). **Priority (Jonathan, 2026-12-22): check-in and car status first.**
Quotes for extra work next; repair history later.

- **Service list:** the shop keeps a simple list of its services, each with
  a **price range** and a typical time (oil change $40–$70, about 30 min;
  state inspection; brake check...). Customers pick from it at check-in.
- **Self check-in on the customer's own phone** (the story, Jonathan
  2026-12-22): the shop opens at 7:00, a customer arrives at 6:30 and scans
  the QR code on the door.
  1. They enter their **email** and get a **confirmation code** by email
     (Central Portal's normal sign-in, so they're now a Person of the shop's
     Organization).
  2. They enter the **license plate** of the car they're bringing, or, as a
     returning customer, **pick one of their cars**.
  3. They pick the **services** they want from the shop's list, see the price
     ranges, and say whether they'll wait or drop it off.
  4. At 7:00 they tell the counter who they are. The worker opens their
     check-in, checks the list with them and **schedules** the car.
- **Counter check-in** on the register computer or a tablet, for those who
  don't use their phone: the same steps, typed in by the worker.
- **Approving and scheduling:** check-ins land in an "Arrived" list in the
  order they came in. The worker approves each one, sets the estimated time,
  then places the car in the queue.
- **Quotes for extra work:** in the bay, the mechanic finds more work. The
  shop writes a **quote as a list of lines**, each with its price. The
  customer picks the lines they want. Work the shop only sells together (a
  bundle) goes on **one line**, so it's picked or skipped as a whole. The
  quote shows on the customer's page on the shop's website, and the car's
  status becomes "Waiting on customer OK".
  - **"Let the customer agree online"** is an option the shop sets **on each
    quote**. When it's on, the customer ticks the lines they want and
    presses **I agree**: the quote is **approved**, becomes an **order**, and
    the shop is **alerted** (on the register and worker pages, and later by
    text) so it starts now or **schedules the work for later**, for example
    when parts must be ordered or the bays are full.
  - When it's off, the customer can read the quote but not agree to it
    online; the page says the shop will call them. The shop talks it through
    with them, then marks the lines agreed and approves it itself.
  - A line the customer didn't pick stays on record and is never done. Quotes and orders are estimates only: the shop's own invoicing
  software still does invoices.
- **Parking directions** (asked 2026-12-22, later): parking can be hard to
  find, so the shop writes where to park (text, maybe a photo or a map
  link). Shown on the check-in page, on the "You're checked in" screen, on
  the customer's page and on the shop's website.
- **How customers check in: the shop's choice** (asked 2026-12-22, later).
  A generic sign-in or sign-up, with a setting per shop:
  - **Phone number only:** check in with name, phone and car, no code and
    no account. The confirmation screen gives a private status link
    (bookmark it) instead of an account page.
  - **Email code:** the normal Central Portal sign-in, as built now.
  - **Phone code:** a code by text, once SMS exists (texting comes last).
  Anything tied to an account (registered cars, past visits, quotes, I agree)
  always needs a code. Phone-only check-ins can be linked to an account later
  when the customer signs in with a code.
- **Time slots with limits:** some work (state inspections) has fixed slots and
  a number per slot. Other work goes in the order it arrived. The queue shows
  each car's estimated start and finish, and the customer gets that start time
  so they can wait, leave, or come back.
- **Worker view (phone):** big buttons to move a car into a bay (check in),
  "Waiting on parts", "Write a quote" (→ "Waiting on customer OK"), and
  "Done" (check out).
- **Lobby board:** a full-screen page for a TV in the shop, like a pizza order
  board. It shows a first name or the plate's last 3 characters, the status
  and the estimated time. No phone numbers or full names. Shop Queue is a
  **source for SignalHub** (Tools/SignalHub/README.md): the board is a
  SignalHub screen kind, paired once like any screen, and Shop Queue doesn't
  reference SignalHub.
- **Hardware:** the lobby TV gets its **own Raspberry Pi** (a SignalHub
  screen: paired once, never signs in, `Tools/SignalHub/Pi/`). The counter
  needs no new hardware: the **register computer** and the owner's **phone or
  tablet** run the counter and worker pages in a browser, signed in as shop
  roles, since they show phone numbers.
- **Pis are resold at cost, no markup** (decided 2026-12-22), from pishop.us
  (Dec 2026 prices): Raspberry Pi 5 starter kit **1GB, $99.65**, or **2GB,
  $139.45**. Each kit has a case, active cooler, 27W power supply,
  micro-HDMI cable and a 64GB card with Raspberry Pi OS. 1GB should be enough
  for one full-screen board page; check it stays smooth during the demo, and
  use the 2GB kit if it doesn't.
- **End of day:** what was done, and which cars carry over to tomorrow.

### 3. Appointments (professionals)

Details in [CentralPortal#4](https://github.com/jedelfraisse/CentralPortal/issues/4).

- Visits per client, one-off or repeating, with a day and week view. Skip or
  move one visit without changing the repeat.
- A timer per visit (start, pause, stop) that survives the phone locking.
- Finished visits become amounts owed in Balances.

### 3b. Balances (shared)

Who owes the business money. Details in CentralPortal#4.

- Each finished visit or job becomes an amount owed (hours × rate, or the
  flat fee, per the charging rule).
- Per customer: owed, paid, balance. One list of everyone who owes, and for
  how long.
- Record a payment (cash, check, Zelle, Venmo...); it clears the oldest first,
  and partial payments are fine.
- A simple statement per customer to show or send.

### 4. Customer Portal (shared)

The business's website with customer logins. Customers sign in as People of
that Organization.

- **Sign in with the email** given at check-in (Central Portal's normal
  sign-in; a customer is a Person of the shop's Organization).
- Shop: **their cars** (one or several), what's checked in today, the
  services they picked with price ranges, its status and estimated time, and
  any **quote** for extra work, with an **I agree** button when the shop allows it on that quote. This
  comes right after check-in and status.
- Professionals: their upcoming visits.
- **Request a change** (move a visit, cancel) or **a special appointment**. The
  business approves, suggests another time or declines, and the customer is
  told by text or on the site.
- Later: each car's **repair history** (past visits and work done).

## The first shop: National Car Care

The first real auto repair shop site, as Bayside MS PTA and Luxford ES PTA are
for PTAs ([LaunchFocus.md](LaunchFocus.md)). The shop has **no website today**,
so it gets one: its Organization site (hours, services such as oil changes and
state inspections, location, phone, "Check in") plus the Shop Queue. The
owner's name and contact details stay out of this repo; it's public.

**Two Organizations, never mixed:**
- **National Car Care preview** (decided 2026-12-22): the pitch is a site as
  close to real as possible, at nationalcarcare.centralportal.org, with the
  shop's public details (hours, services, address) and made-up cars in the
  queue. It stays **Private and unlisted** (Directory Visibility Private,
  shown only to people invited to preview it) until the owner says yes. If
  he says yes, the made-up cars are cleared and it goes live; if not, it's
  retired. Real customers only once data rights for tool data work.
- **Demo shop** (made-up name, fake customers and cars): shown to other
  shops later. Fits "Demo sites" in PostLaunchTasks.md.

The offer itself (price, terms, domain) is in the proposal, kept out of this
public repo (`md/proposals/`, ignored by git; later Outreach → Proposals in
PostLaunchTasks.md). His invoicing software stays: Shop Queue tracks cars in
and out of the shop, not invoices.

**Domain names:** a business can buy its own name through us, registered
through Hover's reseller program (https://www.hover.com/resell-domains) and
pointed at its Central Portal site.

**Steps:**
1. [ ] Auto repair shop type (hidden Concept): levels, words, Info fields
       (hours, services), suggested home boxes, rules.
2. [ ] National Car Care preview Organization (Private) with its website and made-up cars.
3. [x] Shop Queue: self check-in, counter check-in, approving and
       scheduling, line-up, status buttons, lobby board, made-up cars.
       _Built 2026-12-22 (Tools/ShopQueue/README.md); inspection time slots
       with limits still to do._
4. [ ] Customer page: their cars, today's check-in, status (_built
       2026-12-22, `/shop/my-cars`_), and quotes for extra work (quote →
       approved → order; still to do).
5. [ ] Lobby board on its own Raspberry Pi. The board needs
       SignalHub's screens and pairing; if SignalHub isn't in Central Portal
       yet, the demo shows the board page full screen on the Pi instead.
6. [ ] Customers & Messages without real texts: show what the text would say.
7. [ ] Show the owner his preview site. Write down what he changes.
8. [ ] If he says yes: clear the made-up cars from the preview and make it live, with his
       own content; his own domain name if he wants one.

Then: data rights for tool data, Customer Portal, Appointments and Balances
for professionals, and **SMS texting last**.

## Pricing

Prices and terms are in the proposals, not here: this repo is public and the
founding price isn't advertised. Texting costs must fit inside the price, or
be a stated add-on. Paid at delfraisse.com.
