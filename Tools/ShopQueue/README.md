# Shop Queue (tool)

**Status: started (2026-12-22).** Cars in and out of an auto repair shop during the day. Plan, order of work and decisions: [md/SpecialToolsTasks.md](../../md/SpecialToolsTasks.md). First real shop: National Car Care, shown first as a private preview site with made-up cars.

## Built so far: check-in and car status (the priority)
| Page | Who | What |
|---|---|---|
| `/shop/checkin` | Any signed-in person (a customer has no role in the shop) | Check in from the phone, even before opening: sign in with email and code (the normal `/login`), pick a car or enter its plate (VIN optional: a known VIN finds the car even after a plate change), pick services from the shop's list (price ranges), wait or drop off. Shows "#3, tell us your name at the counter". Name and phone are filled in from last time. |
| `/shop/my-cars` | The customer | Today's check-ins with status and estimated times, and their registered cars. Refreshes every 30 s. |
| `/shop/counter` | Staff (`ShopQueue.Work`, Officer and up) | Checked-in list (approve and schedule with a suggested start and minutes), the line-up (move up/down, status buttons, picked up), done today. Works on a phone for mechanics. Refreshes every 15 s. Owners also get **Fill with made-up cars / Clear made-up cars**. |
| `/shop/services` | Owner (`ShopQueue.Manage`, SiteAdmin) | The service list: name, low and high price, typical minutes, offered or not. A bundle is one line. |
| `/shop/board` | Anyone (the TV doesn't sign in) | Lobby TV, own bare layout: Checked in / In line / Being worked on / Ready for pickup. First name and the plate's last 3 only. Refreshes every 10 s. |

**Made-up data:** rows have `IsDemo`. Fill adds cars at every stage (and a starter service list if the shop has none); Clear removes only `IsDemo` rows. That's how the preview goes live without leftovers.

**Time:** `ShopClock` is Eastern time, like the PTA sites' `SchoolClock`, until there's a time zone per Organization.

## Data
Own schema `shopqueue` (`Data/ShopQueueDbContext.cs`): `Services`, `Vehicles` (owned by the customer's account id), `CheckIns` (one car, one day; arrival number, status, line-up position, estimated start and minutes), `CheckInServices` (a copy of each picked service, so later price changes don't change what the customer saw). Links to Organizations and accounts are plain ids.

**Personal data** (names, phones, emails, plates) must be added to md/DataRights.md's "What we hold" and to export and delete **before real customers use it** (CLAUDE.md §0d). The preview uses made-up cars only.

## Next (md/SpecialToolsTasks.md)
1. **Quotes for extra work:** a list of lines with prices; the customer picks lines; per quote, "Let the customer agree online" (I agree button, alerts the shop) or the shop calls; approved quote becomes an order.
2. **Time slots with limits** (state inspections: on the hour, N per slot).
3. **Lobby board as a SignalHub screen kind**, once SignalHub is in Central Portal (Pi pairing). For now the Pi opens `/shop/board` full screen.
4. **Parking directions** from the shop, on check-in, confirmation, the customer's page and the website.
5. **Check-in options per shop:** phone number only (no code, private status link), email code (built), phone code (needs SMS). Account details always need a code.
6. Data rights for tool data; then repair history; SMS last.

## Turning it on
1. Live, Global Admin → Tools → **+ Tool**: key `ShopQueue`, hidden, status In development (md/Tools-HowTo.md).
2. Global Admin → Organizations → the shop → **Tools** tab → Shop Queue on (needs a hosted site).
3. On the shop's site: Site admin → Branding → **Look** → Storefront, so Check in is the main button in the header and on the home page (from `VisitorActions` in ToolManifest.cs).
4. `/shop/counter` → **Fill with made-up cars**.
