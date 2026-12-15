# Bingo (tool)

**Status: notes only (2026-12-14).** No project yet. First real use: Luxford PTA Bingo Night, **Jan 20, 2027, 5–7 PM**. The night itself is described in [md/SignalHub/eventscenarios.md §10](../../md/SignalHub/eventscenarios.md); this file is how the tool is built. Public description: [about.md](about.md) (see [ToolsArchitecture §7a](../../md/ToolsArchitecture.md)).

## What it is
A tool **added to an event** (EventHub) that runs a bingo night: the list of games, calling numbers, checking a "Bingo!", and a main board people can see. It's the first tool built on EventHub, and smaller than the talent show, so it also proves the tool framework.

- **Needs:** EventHub (the event it belongs to).
- **Can use, never needs:** SignalHub. With SignalHub on, the main board is a screen role and follows the screen's rotation rules. Without it, the controller has an **Open board** link: a full-screen board page for a laptop on a projector, the same way the movie night ran.
- **Hosted Organizations only**, like EventHub and SignalHub.

## The night, as the tool sees it
1. **Before the night:** the organizer sets up the **games**: number, pattern, prize, and "final / jackpot" for the last one. Copy last time's list to start.
2. **Doors open:** the board shows "Welcome", card prices and the first game's prize. (With SignalHub: the event's slides rotate as usual.)
3. **Each game:** the caller starts it, the board clears and shows game number, pattern and prize. Each number called lights up and shows big.
4. **"Bingo!"** pauses calling. The checker sees the called numbers in order and by letter, and can type the card's numbers to see if the pattern is complete. Good → "Winner!" on the board (no names) → next game. Not good → back to calling.
5. **Undo** takes back the last call (a mis-tap or a misheard ball).
6. **Breaks and wrap-up:** the board can hand back to slides (SignalHub) or show a fixed "Break" / "Thank you" card.

## Permissions (proposed keys)
| Key | Who | Can |
|---|---|---|
| `Bingo.Manage` | organizer | set up games, patterns and prizes; reset a game |
| `Bingo.Call` | caller, board runner | start games, call and undo numbers, mark a Bingo, next game |
| `Bingo.Check` | card checkers | see the called list and use the card checker (read-only) |

Board viewers need nothing: the board page shows only numbers, patterns and prizes. No names, so nothing about young members ever shows.

## Data (first cut)
- **BingoGame**: EventId, Order, Pattern, Prize, IsFinal, Status (NotStarted / Calling / Paused / Won / Done), StartedAt, EndedAt.
- **BingoCall**: GameId, Number (1–75), Order, CalledAt, UndoneAt. Undo marks a row, it doesn't delete it, so the night's history is kept.
- **Patterns**: a 5×5 mask. Built-in: any line, four corners, X, postage stamp, blackout. Custom patterns drawn on a grid and kept for the Organization.
- Optional: amount raised, entered at the end, shown on the wrap-up card if the PTA wants.

## Build order
1. Tool project + manifest, games set-up page, controller (call, undo, Bingo, next game), board page. Live updates over SignalR, the way MainPortal's screens work.
2. Card checker and pattern picker.
3. Plug into the SiteEngine "share with screens" connection so SignalHub can show the board.
4. Later, if wanted: app draws the numbers, phone cards.

**Decided (Jonathan, 2026-12-14): build in Central Portal.** The tool framework and EventHub's events are now there (md/ToolsArchitecture.md, "Built: Phase 1 foundation"). Bingo is a tool that `Requires` EventHub, sets `EventLinkTemplate` to `/events/manage/{eventId}/bingo`, and keeps its games and calls in its own `bingo` schema.

## Open questions (for Jonathan / the organizer)
- **Draw:** physical cage with numbers typed in (assumed), or the app draws?
- **Cards:** paper only (assumed)? Phone cards add sign-ins, cheating checks and kids' phones.
- **Games:** which patterns and prizes, and how many games? Is the last one a jackpot that grows?
- **Checking:** is reading the numbers out against the board enough, or is the card checker worth building for Jan 20?
- **Screens:** one projector, or a second TV for ads and refreshments?
