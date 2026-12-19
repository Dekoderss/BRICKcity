# Brick City Prison: handoff for the next AI

Read this whole file before changing anything. It explains how the plugin is built, the rules the owner cares about,
what is unfinished, and how to turn a new idea from the owner into working code.

## 1. What this is

- **Brick's City** is a Rust game server (Oxide / Carbon plugins). The prison roleplay runs on ONE plugin:
  `plugins/BrickCityPrison.cs` (about 3.6 MB). It contains the backend (jobs, cash, law, apartments, doors, NPCs,
  quests, zones, Piano Man...) and all 56 menus.
- Repo: `github.com/Dekoderss/BRICKcity`. Work branch so far: `claude/project-thread-mnugin` (PR 2, on top of PR 1).
  `main` also hosts public files the plugin downloads: `images/` (menu pictures for ImageLibrary) and `audio/`
  (Piano Man vocals). Those raw URLs must stay public.
- The owner tests on their own server and sends screenshots. Nothing can be run in game from a cloud session.

## 2. NEVER hand-edit plugins/BrickCityPrison.cs

It is generated. The sources are:

| Path | What |
|---|---|
| `tools/prison-plugin/src/*.cs` | Hand-written backend, one file per module (class-body fragments, concatenated in name order). |
| `tools/prison-plugin/template.cs` | The plugin shell (usings, class header). The sources and menus get pasted into it. |
| `tools/prison-plugin/export.json` | The 56 menus exported from the owner's menu editor (MENUEshop). Don't edit by hand. |
| `tools/prison-plugin/patches.py` | Changes made on top of the exported menus at build time (restyles, removed parts, extra parts). |
| `tools/prison-plugin/gen.py` | Builds the plugin: src + menus (after patches) -> `plugins/BrickCityPrison.cs`. |
| `PROJECTSV2/MENUEshopV22/projects/Brick City Prison/project.json` | The editor project (gen.py reads part names from it). |

Build:

```bash
cd tools/prison-plugin
python3 gen.py "../../PROJECTSV2/MENUEshopV22/projects/Brick City Prison/project.json" export.json ../../plugins/BrickCityPrison.cs
```

Check (syntax only; there are no Unity DLLs in the cloud, so a real compile can't run). Use a small Roslyn console
app (`Microsoft.CodeAnalysis.CSharp`, `CSharpSyntaxTree.ParseText`, print the error diagnostics) with dotnet-sdk-8.0
(`apt-get update && apt-get install -y dotnet-sdk-8.0`). Zero syntax errors is the bar, then review the types by hand.
To check a Rust API, decompile `Assembly-CSharp.dll` from the Oxide.Rust release zip on GitHub
(`releases/latest/download/Oxide.Rust.zip`) with `ilspycmd` 8.2 (`DOTNET_ROLL_FORWARD=Major ilspycmd -t CodeLock ...`).
Look up hook names and their argument order there (`Interface.CallHook("...")`). Never guess them.

Deliver: commit with a plain message, push the branch, and give the owner `plugins/BrickCityPrison.cs`. Say clearly
what was NOT tested in game.

## 3. How the code works

- **Menus from the editor** (`00_engine.cs`). Every exported menu has a filler: `Fill("menu_id", (p, v) => ...)`.
  The filler sets parts by their 6-letter editor id, the suffix of the part name (`rules_s1omvr` -> `"s1omvr"`):
  `v.Text(id, ..)`, `v.TextColor`, `v.Color`, `v.Hidden(id)`, `v.Move(id, dx, dy)`, `v.Bar(id, 0..1)`,
  `v.Command(id, "bcp.c ...")`, `v.Input`. Use `Open(p, id)`, `Close`, `Refresh(p, id)`, `Popup(p, id, seconds)`
  and `CloseTop(p)` to show and hide them.
- **Menus built in code** (newer windows: `/bca settings`, `/pianoman`, `/doors`, `/mydoors`). They use the helpers in
  `15_settings.cs` and `72_pianoui.cs`: `E(name, parent, comps)`, `Img(color)`, `Tx(text, size, color, align, font)`,
  `Rt(left, top, right, bottom)` (top-left pixel offsets), `Button(...)`, `PmScroll`, `PmToggle`, `PmCardBg`. Copy
  the pattern of `DoorsDraw` (22_doors.cs) for a new window.
- **Commands**: chat `/word` and console `bcp.c word args` both go to `Route("word", handler, adminOnly)`. Buttons send
  `bcp.c word ...`, and an input field adds the typed text as extra args.
- **Data**: `Load<T>("name")` / `Save("name", obj)` write JSON under `oxide/data/BrickCityPrison/`. Settings live in
  `cfg` (class `Cfg`, a partial class spread over the modules). Every cfg field shows up in `/bca settings` on its own;
  add a line to `SetText` in `15_settings.cs` to give it a category, label and hint.
- **Players**: `D(p)` = the saved record (`Cash`, `Rep`, `Level`, `Stars`, `Job`...). Use `TakeCash` / `GiveCash` for
  money, `ReportCrime(p, "act.xxx")` for crimes (keys are listed in `40_zones.cs`), and `Msg(p, text)` for chat.
- **Hooks**: Rust hooks shared by several modules go through `90_hooks.cs` (one handler that calls each module).
  Before adding a hook, grep all of `src/` for it: a second method with the same hook name won't compile.
- **Timers**: `Tick60` (01_life.cs) runs every minute. Add module ticks there.

## 4. The owner's rules (important)

- **Style**: one calm palette that feels native to Rust, with depth. Use the `/bca` colours (`Pm*` constants in
  72_pianoui.cs; `ACCENT`, `GOOD`, `RED`, `TEXT`, `DIM`, `PANEL`, `CARD`, `GOLD` in patches.py): warm near-black
  panels, burnt orange accent `0.808 0.376 0.208`, brass for money, olive for good, muted red. No random
  bright green, orange or red. No white glow outlines. No hard square shadow corners on rounded panels (use a darker
  copy of the same rounded shape underneath, as `hud()` in patches.py does). Accent bars sit inset, never on the
  rounded edge. Close buttons say BACK, not X.
- **Admin first**: every setting must be editable in game from `/bca` (no config-file editing), in clickable,
  scrollable menus.
- The owner writes quick, informal messages. Read for intent, pick the most likely meaning, say which one you picked.
  When they send a screenshot with blue scribbles, each scribble marks something to fix or remove.
- They like: short replies, a list of what changed, and what to check in game.

## 5. Unfinished work and open guesses (do these first)

1. **Old APS designer not ported.** The old plugin `BrickCityAPS.cs` (8000 lines; the owner has it and attached it
   before) has a free-build apartment designer: squares AND triangles, an ENTRANCE tool that places the airlock,
   templates, and a picture of the layout. The current designer is the grid build editor in `25_build.cs` (squares
   only, 10x8 grid). The owner asked to "reuse the same logic for apartment building and designing as the old plugin".
   Ask them whether the whole designer is wanted or only triangles, then port it into 25_build.cs.
2. **Nothing below is tested in game yet.** Ask the owner for screenshots or console errors after each load:
   - APS doors rework (22_doors.cs): city code lock on every city door, `CanUseLockedEntity` gating, `/aps select`
     with E, the DOORS window, business rent, `/mydoors`.
   - MOVE LOCK: which way the lock faces on the back side of a door is a guess
     (`Quaternion.Euler(0,180,0)` in `LockSpot` / `PlaceTick`). If it ends up backwards, swap the axis.
   - Apartments moved to the NW/NE/SE map corners: `Origin()` in 20_aps.cs. Old apartments (`Apt.SkyV < 2`) are moved
     by `SkyMove` on load. Check this on the first restart.
   - Airlock + dark wall behind the gate (`ShellParts` in 20_aps.cs).
   - HUD restyle (`hud()` in patches.py) and rent window cleanup.
3. **A "\n" showed up as literal text** in a menu. Its cause was never found: the engine writes real JSON `\n`, which
   should work. The rent rules text was changed to avoid it. If it shows up again, check how CUI text with newlines
   reaches the client.
4. **AddUI crash** (`RPC Error in AddUI: Object reference`) after the Piano Man window. The guessed fix (no skin id
   on item icons) is unconfirmed.
5. **APARTMENTS ADMIN rework** (21_apsadmin.cs, `aps_admin()` in patches.py): the table, filter/sort dropdown, SELECT,
   DELETE, RELOAD (moves the room to a new sky slot with MoveRoom, repairs the shell, checks walls/things/items after 10 s),
   ACTIONS (bulk tools, BACKUPS of what was inside) and RENT SINCE WIPE (WipeCheck keys on SaveRestore.SaveCreatedTime;
   every rent payment goes through RentPaid). /apsadmin, /aps admin and the /bca APS card open it; DOORS rules = /doors.
   SELECT clicks redraw only the row mark, toolbar and footer so the scroll list keeps its place. Untested in game.
   Round 2: the filter is one cycling button (12 filters, < goes back); right column tabs EDIT / LAYOUT (2D room plan
   from Apt.Pieces) / RULES (door type, profile + room, door rules of the ticked doors, then server cfg via reflection)
   / CITY (RentScalePct, happy hour = apsData.HappyUntil + HappyPct in RentFor, RentFreeze in ApsTick60, AutoEvict,
   amnesty, +1 day for all, advertise, evict overdue). Door rules added: clock (game/server hours), tpin (E teleports
   to R["in"] or the venue room; door itself stays shut), once (one E-entry per 24 h, apsData.Shift), pickable/picklevel/
   pickalarm/pickin (lockpick minigame from 30_props.cs, PickEnd calls AaPicked for Def.Id "citydoor").
   23_venues.cs: a public door with a PROFILE (restaurant/store/hotel/event/club/gym/office presets) + layout Design
   (+ optional Design.Interior, a list of DThing prefabs relative to the room origin) gets its own sky room: an Apt with
   Venue=true, Owner 0, PaidUntil far ahead, linked by R["venue"]. Interior missing -> DESIGN NOW builds a Staging Apt,
   the admin goes in, /aps design done saves ThingsIn (no building blocks/drops/children) and builds the waiting doors.
   Staging rooms are removed on load. Non-admins can't place things in venue rooms (CanBuild).
   Round 3 (in-game test): CUI text/icons drawn over a button as siblings eat the click: make them children. A Text whose
   rect is shorter than the font needs is hidden. patches.py bca_round() gives the APS/build windows the BCA look: rounded
   buttons = caps named <menu>.rcapX_<id> (same id as the button, so View.Color/Hidden/Move reach them; engine keeps
   ById[id][0] = the button and never recolours a see-through button). aps_rent body is code-drawn (FillApsRent): a
   crooked taped note (CUI RectTransform "rotation"), day picker, design line. Rent flow: DESIGN & RENT opens the editor
   on a virtual Apt (BuildSession.Virtual; base layout free, added pieces paid at rent, limit = door rule "pieces" or
   PieceLimit + skill effect build.pieces), SAVE DESIGN goes back, RENT pays, builds, then teleports in (RentBuildThenEnter).
   Rent logic: overdue days must be paid (no longer forgiven), refund is capped at TotalPaid, a bigger layout charges
   the rent difference for the paid days, /aps home refuses jailed players.
6. **Piano Man instruments** (70_piano.cs, 72_pianoui.cs): each profile has `Instrument` (item shortname, default
   `piano`), each song has `Instrument` too, and a pianist only plays songs for his own instrument. Placed instruments
   (ItemModDeployable with StaticInstrument) are spawned and he sits at them; held ones (InstrumentTool) go into his
   belt and he plays standing. The held path on an NPC is untested in game.
7. `tools/prison-plugin/export.json` hard-codes the old fade-in fix. A new export from MENUEshop must keep `fadeIn`
   only on each menu's first element, or menus open black.

## 6. How to add a new idea from the owner

1. Restate the idea in one line and choose the module (`src/NN_name.cs`). If it's new, add a file with the next free
   number and a 3-line header comment saying what it does and which menus it owns.
2. Reuse what exists: helpers in 00_engine/01_life/10_core, the View filler for exported menus, the code-drawn window
   pattern for new windows, `Route` for commands, `cfg` + `SetText` for settings.
3. If a menu from the editor needs a different look or a removed part, change it in `patches.py`
   (an `apply()` branch for that menu id), not in export.json.
4. Look up every Rust API and hook in the decompiled server code (section 2).
5. Build, run the syntax check, commit, push, deliver the .cs. Tell the owner what to test.
6. Save lasting facts (decisions, where things live) where the next AI will find them, e.g. in this file.

## 7. Where things are on the owner's PC (for reference)

- Menu editor and projects: `M:\projectV3\PROJECTSV2\MENUEshopV22` (MENUEshop.exe, projects\Brick City Prison).
- Old plugins to borrow logic from: BrickCityAPS, Limits, Link, NPC, PROF, Props, Quests, Zones (.cs). The owner
  can send them again.

## Round 5 (2026-12-18): build editor redesign
- build_editor window is 1160 x 640 (patches.py build_editor_layout). The plugin draws the pieces panel, tool row, piece limit, floor tabs, 10 x 8 grid (57 px cells) and LVL panel in FillBuildEditor (src/25_build.cs); the export keeps header, cost box and bottom buttons.
- Palette = foundation (Square), triangle, maindoor (Door + airlock: spawns 2 side walls, BPiece.Net3/Net4, killed by KillPiece), stairs.
- Drag and drop: each piece tile has 3 stacked Draggable copies (filter "bpiece", name bcp.build_editor.dg.<piece>.<n>); each grid cell has a Slot child (bcp.build_editor.L.g<x>_<y>.sl). OnCuiDraggableDrop places the piece. Untested in game: check the argument order (draggedSlot) and that clicks still reach the cells.
- Floors above 1 open only with stairs below (FloorOpen); removing stairs drops planned pieces upstairs (BuildPrune).
- LVL = wood free, stone/metal/HQM need Mason rank 1/2/3 (skill homestead.mason, effect build.tier, tier II col 0). TierOpen checks it in the editor and BuildUpgrade.
- CanChangeGrade returns false inside any apartment for non-admins: hand-built blocks stay at their grade.
- Rent window: red X, summary card with chips. Doors: MOVE LOCK saves to every ticked door; SHIFT + E in /aps select = all map doors of that model; admin FIX LOCK moves the lock of the picked doors (none picked = re-apply locks everywhere).

## Round 6 (2026-12-18): the player's floor plan
- Floor-1 "foundation" pieces = the room (FootMode / FootSet in 20_aps.cs). FootShell builds a floor + roof per square and walls on every outward edge for each storey (keys f<x>_<z>, r<x>_<z>_<h>, w<x>_<y>_<rot>_<storey>). Rooms without floor-1 squares keep the old full box.
- One main door per room, floor 1, on an outside edge: it is the only entrance and exit (key "gf" frame + "gate"); its square is the airlock (side walls + inner cell door "air_f"/"air_door"). Entrance(), InsideSpot(), InAirlock() follow it. ShellPiece() pieces aren't spawned by SpawnPieces; LinkFoot() points them at shell nets after BuildRoutine.
- Door rules: squares (room size, 0 = half the lot), storage (renter's storage points base), airsafe (no damage in the airlock), airclear (squares kept clear behind the airlock, default 2; CanBuild refuses there).
- Skills: APS tree (was Cell Block). Floor Plan (apt.squares, replaces Decorator), Mason (build.tier), Stash/Hoarder storage.extra now add to the storage budget.
- Rent planning starts empty; SAVE DESIGN needs squares + the door. Drops are logged to the console as "[build drop]".

## Round 7 (2026-12-19): prison zones preset and door tags

- `src/41_prisonzones.cs`. `/zone prison` adds one zone per room of the RustEdit prison (192 rooms from the
  generator's `export-v20b/rooms.txt`, embedded as `PrisonRooms`) plus `prison_all` over the whole building. Zones stop
  0.15 m inside the wall centre lines (wall faces), start 0.25 m under the floor (feet count) and end 0.05 m under the
  ceiling. Type custom, no rules = default settings, `Preset = "prison"`. Cells prio 7, rooms 6, hallways/dayrooms 5,
  whole prison 3. `build` keeps zones that exist (your /zadmin edits), `reset` rebuilds, `clear` removes them.
- `/zone prison doors` or PRISON DOORS in `/doors`: every ownerless map door inside `prison_all` goes into APS as a
  public door (rented ones keep their category), Block = its room, label = room name, tags `prison` + one of
  cell, solitary, staff, intake, work, medical, hallway, common (`PrisonTag`). The room is the smaller room 0.8 m to
  either side of the door. Guess: the room table matches the v22+ map; if the prison moves, regenerate the table.
- Tags: `AptDoor.Tags`. DOORS window: TAG cycles the filter, TICK TAG GROUP ticks the whole group (then any rule
  change hits all of them), tag chips on the right (click = remove from the focused/ticked doors), input = add.
  Search also finds tags. Not tested in game.
