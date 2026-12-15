# Tools: how to add one and keep its text in step

How a tool goes from an idea to working code, and how its public text gets from live to dev and stage. The design behind tools is in [ToolsArchitecture.md](ToolsArchitecture.md).

## Two halves of a tool

| Half | Where it lives | Edited at |
|---|---|---|
| **What visitors read:** card, public page `/tools/<key>`, feature lists, help | The database (`ToolListings` table) | Global Admin → **Tools**, on **live** |
| **What it does:** pages, services, its own tables | `Tools/<Key>/` in this repo | Your editor, on **dev** |

The **Key** joins them. It's letters and digits only (`Bingo`, `WeeklyUpdates`), it can't be changed after the tool is added, and it is also:

- the page address, in lower case: `/tools/bingo`;
- the tool project's folder and name, `Tools/Bingo/Bingo.csproj`;
- the manifest's `ToolName`, and `OrganizationTools.ToolName`.

## Statuses

Every tool has one status, picked from a fixed list. The status decides where `/portal-tools` lists it.

| Status | Means | Listed under |
|---|---|---|
| **Concept** | An idea we've written down. No plan or date yet. | Concept tools |
| **Planning** | Being designed; the open questions are being answered. | Planned next |
| **In development** | Being built; groups can't use it yet. | Being built now |
| **Preview** | Working, and being tried by a few groups. | Being built now (yellow tag) |
| **Available** | Any group with a hosted site can turn it on. | Ready to use (green tag) |
| **Retired** | No longer offered. Its page stays up with a note so old links work. | Not listed |

Global Admin → Tools also checks the status against the code in the build. It warns when a tool is **Preview** or **Available** but its code isn't in the build, and when the code is in the build but the tool is still **Concept** or **Planning**. A tool marked **In development** without code is normal: its code may be on dev only.

**Core parts.** Some entries describe Central Portal itself rather than a tool, such as **Website** (any group can add a website here). Tick **Part of Central Portal itself**: it has no `Tools/` project, isn't turned on per group, and never gets a code warning.

## 1. A new idea: add a concept on live

1. Sign in at https://centralportal.org and go to **Global Admin → Tools → + Tool**.
2. Fill in the **Key**, the **Name** and a one-line **Summary**. Status starts as `Concept`.
3. Choose whether visitors see it:
   - **Shown to visitors** off: only Global Admins can see it, with a "hidden" notice. Use this while the idea is rough.
   - **On the home page** puts it in the home page's "For organizers" list.
4. Write the **About** text in Markdown, and the features, one per line, under **Ready now**, **Being built** and **Planned**. Empty lists aren't shown. Leave **Getting started** (the help) empty until there is something to use.

You can edit, hide or show the tool again at any time. Changes show on live straight away.

## 2. Bring it to dev and stage: Copy from live

On dev (`run-local.bat`) or stage, go to **Global Admin → Tools → Copy from live**.

- The page reads live's tools and lists what would change: tools that are **new here**, tools whose text **differs**, and tools that exist **only here**.
- **Copy** adds the new tools and updates the changed ones to match live. Tools that exist only here are **kept**, never deleted, so a tool you are trying out on dev is safe.
- Nothing is ever sent to live.
- The button isn't shown on live itself.

**Hidden tools.** Live only shares the tools it shows to visitors. To copy hidden ones too, put the same secret in `appsettings.json` on live and on each copy (not in git):

```json
"ToolSync": {
  "Token": "a-long-random-string",
  "SourceUrl": "https://centralportal.org"
}
```

`SourceUrl` is optional. It defaults to `https://centralportal.org`; set it only to copy from somewhere else, for example from stage (`https://centralportal.delfraisse.com`).

Edits made on dev or stage stay there. Make lasting changes on live, then copy again.

## 3. Start the code

When it's time to build the tool, on dev:

1. Create `Tools/<Key>/<Key>.csproj`. Copy [Tools/EventHub/EventHub.csproj](../Tools/EventHub/EventHub.csproj): a Razor class library that references `SiteEngine` only, never `WebApp`.
2. Add a `ToolManifest.cs` with a class that implements `IToolManifest`. Its `ToolName` must equal the Key **exactly**. Use [Tools/EventHub/ToolManifest.cs](../Tools/EventHub/ToolManifest.cs) as the example: permission keys start with `<Key>.`; `Requires` lists the tools it needs (Bingo requires `EventHub`); and `RegisterServices` adds its own services.
3. Reference it from `WebApp/WebApp.csproj`, next to EventHub's line:

   ```xml
   <ProjectReference Include="..\Tools\<Key>\<Key>.csproj" Tool="true" />
   ```

   Add the project to `centralportal.slnx` too, so tests and the IDE see it.
4. If it has its own tables, give it its own DbContext in its own SQL schema (`bingo`), like `Tools/EventHub/Data/EventHubDbContext.cs`, and register an `IToolDatabase` so its migrations run at startup.
5. Add `Tools/<Key>/README.md` with the developer notes: how it's built, open questions. README.md is never shown to visitors.

Run `run-local.bat`. Global Admin → Tools now shows **In this build** for it. On live, set its status to **In development**, then **Preview** once a group is trying it, then **Available**, and move its features from Planned to Being built to Ready now as the work goes on. Preview and Available only make sense once its code is deployed; Global Admin warns otherwise.

**Code with no text yet.** If the code exists but the tool hasn't been added in Global Admin, Global Admins see it in the list with a **Write its text** link, and visitors don't see it at all. Add it on live, then copy, rather than writing it on dev.

## 4. Turn it on for a group

Global Admin → Organizations → (the group) → **Tools** tab. A tool needs the group to have a hosted site, and any tool it `Requires` turned on first. The group's admins then find it on their site's `/admin` page, with a Help link to `/tools/<key>/help`.

## Good to know

- **For these kinds of group** in the tool editor lists the Organization Types (hidden ones greyed). Tick the ones a tool suits; none ticked means any group. They're stored by type Key, and the tool shows on those types' cards on `/organizations`. Organization Types are copied from live the same way: [OrganizationTypes.md](OrganizationTypes.md).

- **The first start fills the table once.** When `ToolListings` is empty (a new database, or the first start after this feature arrived), it is filled from `WebApp/Services/ToolListings.seed.json`. After that, the database is the only copy, and the file is never read again. Don't edit the file to change a tool: edit it on live.
- **Markdown only.** HTML typed into About or Help is shown as text, never run.
- **Other sites** read the visible tools from `https://centralportal.org/api/tools` (delfraisse.com's project page does). Copy from live uses `/api/tools/export`, which leaves out hidden tools unless the request carries the `ToolSync:Token`.
- **Deleting** a tool in Global Admin removes only its text. Code in `Tools/<Key>/` stays and shows again as **Write its text**.
