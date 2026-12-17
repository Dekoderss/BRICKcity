# Brick City Prison (all-in-one plugin)

One plugin runs the whole server: where players go, which menus they see, apartments and rent, the build editor, zones and their rules, crimes, stars, fines, permits and jail, NPCs (talk, taxis, guards), jobs, levels and skills, quests, the mission board, the quest maker and the two story missions.

## Install
1. Install ImageLibrary (pictures). Menus also work without it.
2. Put `BrickCityPrison.cs` in `oxide/plugins` (or `carbon/plugins`). Remove the older `BrickCityPrisonMenus.cs`: it uses the same menu names.
3. In game, as admin: `/bca setup`. It makes the groups (default, vip, guard, admin), loads every preset and lists what is still left to do by hand.

## The few things done by hand (`/bca setup` lists what is missing)
- Rentable doors: look at a door, `/aps admin adddoor`.
- NPCs: `/npcadmin`, pick one, stand where it lives, MOVE HOME HERE.
- Zones: `/zadmin`, pick one, SET SIZE (two corners).
- Jail: stand in a cell, `/npc jail add`; outside, `/npc jail release`.
- Mission 2: stand at the docks, `/story rizzo add` (a few spots).
- Mission 1 stash: look at a box in flat C-14, `/prop mark m1-stash`.

## Settings
`/bca` opens the Control Room. SETTINGS (top right, or `/bca settings`) shows every number, switch and item list in 10 tabs. Type a value and press Enter, use - / +, or click a switch. It saves at once. A changed value is orange and has RESET. The bottom line shows how many hours of work a day of rent costs.

## Default economy
- A new player starts with $500. Roll call pays $50 every 2 h.
- Jobs pay $40 to $60 every 30 min, plus $5 for each job level. That is about $200/h at job level 10.
- Daily rent: cell $120, apartment $240, VIP $400. Moving in also takes a 1-day deposit. Eviction comes 24 h after rent runs out, and the locker keeps the items for 3 days.
- Quests pay $80 to $400. A pistol permit costs $800 and needs level 5.
- Offline players get no paychecks, so going AFK earns nothing.

## Rebuilding from source
`tools/prison-plugin`: `python3 gen.py <project.json> export.json BrickCityPrison.cs` puts `src/*.cs` together with the menu export.
