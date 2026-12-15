# Event Scenarios

Different sscenarios the event controler on this website can or will cover.

Each scenario says who runs it, which screens it uses, how the day goes, and what isn't built yet.
**Status:** ✅ works today · 🟡 partly works · 💡 idea only.
Names follow today's screen kinds; the planned renames (Main view, Door view, General display) are in DevFestPresentation.md.

---

## 1. Hampton Roads DevFest (one-day conference) 🟡
**Who runs it:** a show runner on a phone or laptop (Controller), plus room organizers.
**Screens:** main stage (projector), lobby, lunch room ("the Studio"), speaker timer at the stage, room signs at the doors.
**How the day goes:**
- 7:30 setup: Pis are placed and approved on the Screens page.
- 8:00 registration: lobby shows welcome, Wi-Fi, sponsors.
- Talks: main stage rotates between talks; the speaker timer counts down; the lobby shows now and next.
- Breaks and the sponsor stage slots: countdown to the next session.
- 12:15 lunch: the lunch room shows "Lunch until…", the lunch sponsor, then a "head back" nudge 10 minutes before the next talk.
- Running late: Start now, Talk finished, ±5 min and catch-up keep every screen on what is really happening.
- 5:00 closing: thank you and sponsors; cleanup until the building closes at 6:00.
**Not built yet:** event phases (setup / doors open / wrap-up), the 2027 sample day, survey/feedback QR after talks.

---

## 2. Monthly user group meetup ✅
**Who runs it:** Jonathan, from a phone; the laptop on the projector can also be a controller.
**Screens:** one TV + Pi in the cafeteria (lunch room kind), the speaker's laptop on the projector (speaker screen).
**How the evening goes:**
- The Pi is set up ahead on the phone's hotspot and pointed at a TV address (`/tv/meetup`), so it never changes month to month; the TV shows whichever event is on that day.
- Pizza and networking: "Pizza & networking until 6:45", countdown, "Provided by" sponsor, up next.
- 10 minutes before the talk: "Please make your way to Room 210."
- In the meeting room, the speaker's laptop opens `/tv/meetup/speaker` (no pairing): announcements, sponsor slides, up next, "Please welcome…", then the speaker takes over with their own slides.
**Not built yet:** a Pi test on a real hotspot.

---

## 3. A very basic event: one screen ✅
**Who runs it:** one person.
**Screens:** a single main screen (TV or projector).
**How it goes:** the screen rotates welcome, schedule, sponsors and up next on its own (Auto). The organizer only steps in for an announcement or to run late.
**Not built yet:** nothing needed; the rename to "Main view" is planned.

---

## 4. Several rooms at once (parallel talks) 🟡
**Who runs it:** a main show runner plus one organizer per room, each with a room controller (`?room=`).
**Screens:** a screen in each room, a room sign at each door, a speaker screen per room.
**How it goes:** each room's screens follow that room's sessions; a room announcement or ±5 only touches that room.
**Not built yet:** a directory view in the hallway (every room's now and next), a lobby that lists all parallel talks, limiting an organizer to their own room.

---

## 5. Demo for the DevFest organizers 🟡
**Who runs it:** Jonathan, presenting.
**Screens:** one laptop on a projector.
**How it goes:** a sample day based on the real schedule; every screen side by side on one page; a clock slider to jump to lunch or play the day at 60× speed. The demo clock never touches a real event.
**Not built yet:** the screen wall page and time travel; the sample day still uses the 2026 shape.

---

## 6. A talk about the system, run on the system 💡
**Who runs it:** Jonathan, as the speaker.
**Screens:** the room's main screen and the speaker's laptop.
**How it goes:** the talk's slides are loaded as an ordinary deck and shown on the same screens it describes, with a live demo.
**Not built yet:** the deck itself (next week's user group talk is in a separate repo).

---

## 7. Games and topic meetings (bingo, trivia, agenda) 💡
**Who runs it:** a host on a phone.
**Screens:** a main screen everyone can see; maybe players' phones later.
**How it goes:** the controller drives a different kind of screen: call bingo numbers, show a trivia question then reveal the answer, or step through a meeting's topics with a timer per topic.
**Not built yet:** all of it. The goal for now is to keep the controller flexible enough that these can be added as new screen kinds.

---

## 8. School PTA family night (movie, crafts, food) 🟡
**Who runs it:** a PTA volunteer, from a phone.
**Screens:** the laptop on the projector (speaker screen, no pairing), maybe a TV by the food table.
**How it goes:** before the movie the screen rotates welcome, cookies and cocoa prices, photo booth, crafts and pizza pickup, with "Movie starts at 4:40", and a slide for upcoming PTA events. At showtime the laptop switches to a movie tab (Hulu or a DVD player), then comes back for "Thanks for coming". First case: Luxford PTA Cookies & Cocoa Movie Night, 2026-12-14.
**How it went (2026-12-14): very well.** The laptop ran an extended desktop at the projector's own resolution with the speaker screen full-screen on it; the slides looked right. At showtime the movie player was dragged onto the projector and full-screened over the slides, then closed afterwards to bring the slides back. No changes needed for this to work again.
**Not built yet:** handing the screen to a movie link by remote (a keystroke on the laptop works today), QR codes for links such as the pizza preorder. In Central Portal this is a PTA (Organization) event with SignalHub added.

---

## Your scenarios

## 9. School PTA Talent Show 💡
*Started in the LuxfordPTA app (May 2026), but not finished: it still needed work. See [FromLuxfordPTA.md](FromLuxfordPTA.md). Next one: Luxford, Mar 25, 2027, 6–7:30 PM.*

**Who runs it:** a set of PTA volunteers, from a computer and phones:
- a **director**, who sees everything and owns the show;
- **helpers** for each stage (sign-up review, try-out sessions, rehearsals), each owning the sessions they create;
- **judges** at try-outs, and possibly at the show;
- on show night, someone running the show from the controller, a **host** (emcee), and **backstage** volunteers lining up acts.

**Screens:**
- **Main board** (audience): the act on stage, intro and intermission screens, sponsor ads, awards.
- **Host prompt** (teleprompter): what to say next, such as "Please welcome Sarah to the stage."
- **Backstage**: who's on now, who's on deck, cues and props for the next act.
- **Front of stage / act timer**: performer names and time left.
- **Judges**: scoring, at try-outs and maybe at the show.
- **Audience view** on people's phones, by QR code: basically a virtual interactive flyer (the program, tonight's acts, sponsors), plus **audience voting** when it's open.
- **General display** in the hallway or lobby: ads, sponsors, "Show starts at 6:00", and the program.

**How it goes:** four stages, each a step in the talent show tool:
1. **Call for acts (sign-ups).** A public form is open for a set window, with a countdown to close. It asks for performer names, grade, teacher, act title and description, a parent contact, and a first tech sheet: music, props, microphone, staging needs. Helpers review each sign-up: *invite to try-outs*, *approve straight to rehearsals*, *needs more info*, or *not this year*.
2. **Try-outs.** Scheduled sessions with time slots (for example 5 minutes each), filled from the invited sign-ups. On the day: sign-in, a main board showing who's on now and next, judges scoring on their phones, and walk-ins added on the spot. The director picks the acts for the show, up to a maximum set during planning.
3. **Rehearsals (2–3 sessions).** The show is actually built here. Acts become **segments** in the running order, and the other segments are added around them: host talk, intermission, sponsor loop, awards, backstage reset, hidden steps. Music and cues are tested, real durations are timed, and each segment gets its screen text (host prompt, backstage, main board, timer).
4. **The show.** The controller steps through the running order. Every screen shows its own part of the current segment. Segments can be skipped, moved or inserted, but not deleted, and there can be as many intermissions as needed. Judges and audience votes are collected, and awards close the show.

**Before and after:** status screens for Setup, Doors open (pre-show), Stand-by, Wrap-up and Done. Each is a template with placeholders, such as "Show starts at {{EventTime}}".

**Not built yet (in Central Portal):** all of it. Planned as a **Talent Show tool** added to an event (EventHub), using SignalHub for pairing, screen roles and the live connection.

**Care needed:** performers are students, so the young-member rules apply (CLAUDE.md §0c). Their names show on screens at a school event, but the sign-up details (grade, teacher, parent contact) are kept to helpers only. The public audience view and its voting never show more than first names and act titles. Check with the PTA what the school allows.

**Questions:**
- Do judges score at the show, or only at try-outs?
- **Jonathan:** That is up to the host.  It could also be different judges for try-outs vs the show and the audience could also be "judges" for the show.
- Is there audience voting at the show? Who sees the results, and when?
- **Jonathan:** Make it optional if audience is allowed and when the results are shown.
- Should acts upload their music (stored, then deleted after the show), or bring it on a device?
- **Jonathan:** This again is optional to the host.  Perhaps a way to upload, then delete after the show.
- **Jonathan:** On the care needed.  Luxford has a sign out sheet on who picks up the kid, we can make it digital to who is staying directly after school, then the school can confirm the pick up parent, and have them digitaly sign them out on a ipad.  Then sent to the school. 
---

## 10. Bingo Night 💡
*Luxford PTA fundraiser, several times a year. Next one: Jan 20, 2027, 5–7 PM, in the cafeteria. Earlier ones raised about $2,500 with 80+ families.*

**Who runs it:**
- one PTA volunteer **runs the board** (the controller, on a phone or laptop);
- one **calls out the numbers**;
- other volunteers sell cards at the door, run refreshments and check winning cards.

**Screens:**
- **Main board** (the big screen): all 75 numbers in a B-I-N-G-O grid, with called numbers lit up; the **last number called**, very large; the game number, the winning pattern (line, four corners, blackout…) and the prize.
- **Ad / info screen**, perhaps a second TV: sponsors, refreshment prices, card prices, upcoming PTA events. Between games, the main board can show the same.
- **The caller's phone**: the controller, with buttons to call a number, undo, "Bingo!", "Check card" and "Next game".

**How it goes:**
1. **Doors open** (30 minutes before): card sales at the door, prizes on display. The screen shows welcome, card and package prices, refreshments, the prizes and sponsors.
2. **Welcome and instructions**: a short "how to play" for new players.
3. **About 10–12 games.** For each game the board shows its number, pattern and prize, and the board starts clear. Each number called lights up on the board and shows big, with the pattern still visible.
4. **"Bingo!"** pauses the game. The volunteer checks the card against the board's called list. The controller can show the full called list in order, so checking is quick. If it's good: the winner is announced on screen (no names needed) and the next game starts. If not: back to calling.
5. **Breaks** for refreshments: sponsor and refreshment slides.
6. **Final game**: the progressive jackpot or grand prize, with its own screen.
7. **Wrap-up**: thank you, how much was raised (if the PTA wants to share it), and upcoming events.

**Not built yet:** all of it. Planned as a **Bingo tool** added to an event (EventHub), using SignalHub screens. Its main board is a new screen role, and the ad screen is an ordinary slide rotation. Smaller than the talent show, so a good first tool.

**Questions:**
- Does someone still draw balls from a physical cage and type them in, or should the app draw the numbers?
- **Jonathan:** This is up to the event planning.  We should have a way to mimic a virtual cage and have them fall out for selection.
- Paper cards only, or cards on phones as well? Paper keeps it simple. Phone cards add accounts, cheating checks and kids' phones.
- **Jonathan:** This is up to the event planning.  Card creation is "simple" as long as there is no duplicates.  In theory, if digital/virtual, any device could connect with a specific qr code, no login required.
- Which patterns and prizes are used, and should they be set up before the night as a list of games?
- **Jonathan:** Yes, but also be flexable, if the host asks the crowd for the next game type, they should be able to pick it.  Its more of a suggestion anyway if playing paper, the host or someone manually checks the paper.  We could have a way to enter the numbers and confirm it.