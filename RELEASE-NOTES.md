# Ambermoon Godot Remake v0.3.1 (Beta)

**v0.3.1 fixes scrambled tiles in 36 Advanced interiors when using Modern 2D graphics**, including Burnville’s *Haus der Künste* and *Taverne zum Kaktus*. The notes below cover both v0.3.0 and v0.3.1.

**Ambermoon Godot Remake** is a faithful Godot 4.7.2 (C# / Forward+ Vulkan) remake of Thalion Software’s 1993 Amiga RPG classic **Ambermoon**, running the complete **Ambermoon.net Advanced 1.33** campaign in English and German with real-time lighting, all-new optional HD artwork, instant Classic/HD art switching in multiple combinations, modern Dusk Stone UI, and bidirectional **Ambermoon.net** save compatibility.

> ### This is very much a BETA version, although feature complete. Feel free to report issues, bugs and ideas.
> At least the first two will quickly be checked and addressed.

> ### This is the next step from my previous, up-to-date Ambermoon Immersive Edition — an extended version based on Ambermoon.net. It is not a beta version and is a very good way to experience the game in a somewhat modernized way: https://github.com/A5Projects/Ambermoon.net/tree/main

---

## What’s New Since `v0.2.0` (`v0.3.0` + `v0.3.1`)

### Combat Overhaul & Original 2D Spell Effects
- **Authentic 1993 Amiga 2D Spell Animations & Monster Death Flame**: Bundled all 43 original 2D combat effect sprite sheets (mapped across all 95 Original + Advanced battle spells — including *IceBlock*, *Whirlwind*, *FireBall*, *BigFlame*, *LargeStone*, *Landslide*, *Lightning*, *Waterdrop*, *HolyBeam*, *HealingStar*, *SpellBlock*, and all curse icons) plus the iconic **14-frame fiery monster death animation** directly on the battlefield panorama in manual combat (automatically skipped during **Auto-Battle** for fast resolution).
- **True Multi-Target Row & All-Enemy / All-Party Casting + Click-Anywhere Aiming**: Row spells (*Icestorm*, *Whirlwind*, etc.) now highlight all 6 cells of the target row and confirm when clicking **any cell in that row** (occupied or empty), resolving against **every living target in that row**; battlefield-wide spells (*Earthquake*, *AllFriends* heals/buffs) highlight all valid targets and confirm when clicking **anywhere on the tactical grid**, hitting every valid target cleanly.
- **Configurable Combat Speed**: Added **Settings → Gameplay → Combat speed** (**`Slow` / `Normal` / `Fast` / `Very fast`**) to tune manual combat animation and turn pacing without affecting Auto-Battle speed.
- **Scrollable Rolling Combat Log**: Replaced single-beat combat flashes with a scrollable multi-round combat log (with clear round dividers and subtle new-entry highlights) so you can inspect damage rolls, misses, resists, and spell outcomes across turns.
- **Mixed Melee + Ranged Auto-Battle Advance**: Auto-Battle now advances melee fighters toward enemies even when ranged party members are already in firing range, preventing stalled mixed-party formations.
- **Ranged Ammo Auto-Refill**: When an equipped arrow, bolt, or slingstone stack runs out mid-battle, the next matching stack from the fighter’s backpack automatically equips so ranged attackers keep firing smoothly.
- **Combat Inventory Drag-and-Drop**: Drag items directly from a fighter’s right-click Combat Inventory onto any living party member’s portrait on the left rail, immediately syncing both combatants in battle.
- **Story-Difficulty Guaranteed Spell-Scroll Learning**: On **Story** difficulty, learning spell scrolls from Inventory or Camp now succeeds 100% of the time (while **Original** and **Hard** difficulties preserve authentic Read Magic probability checks).

### UI, HUD, Controls & Quality-of-Life
- **Quick Party Selection (`1–6`), `T` Wait (1 hour) & `F` Transport (`v0.3.1`)**:
  - Top-row number keys **`1`–`6`** now select party member 1–6 directly during exploration and portrait-rail menus (while **`Alt+1`–`Alt+6`** continues opening character Inventory directly and **`Num 1–9`** keeps triggering the 9-block quick HUD).
  - Moved **`Wait (1 hour)`** default binding from `5` to **`T`** and moved **`Board / leave transport`** default binding from `T` to **`F`** (non-destructively migrating existing default keybind profiles without overwriting custom bindings).
- **Settings → Controls Mouse-View Toggle (`v0.3.1`)**: Added a live **`First-person mouse`** toggle button (**`Mouse look (3D)`** ↔ **`Free cursor (click mode)`**) inside **Settings → Controls** synced with `C`, so players can switch straight back to 3D mouse look from the menu anytime.
- **Closed Trader / Service Dialog Defaults to `Leave` (`v0.3.1`)**: Pressing `Enter` on a closed shop or service dialog now safely selects **`Leave`** instead of accidentally fast-forwarding time; **`Wait until opening`** remains an explicit clickable secondary button.
- **Top-Bar Active Light & Monster Eye HUD**: Added Dusk Stone indicators flanking the top-bar compass (and neatly centered when the compass is inactive, never overlapping location name or clock):
  - **Active Light** (left of compass): Sculpted torch/flame emblem scaling with Light Lv 1–3 plus a live remaining-duration bar and localized time-left tooltip.
  - **Monster Eye** (right of compass): Visible whenever the Monster Eye special item (`386`) is active — calm closed eyelid when safe, wide-open glowing alert eye when a live monster watches the party.
- **Status Effect Icons Visible in Camp (`RAST`) & All Overlays**: Party condition badges (Poisoned, Diseased, Petrified, Blind, Lamed, Dead, Overloaded, etc.) now remain crisp, tooltip-ready, and completely unoccluded alongside portraits inside Camp, Inventory, Trade, Field Magic, Combat, Automap, Journal, and Escape menus in both EN and DE.
- **Painted 1993 Lyramion World Map on `M`**: Pressing **`M`** (or clicking the **Map** button in the 9-block HUD / Radial wheel) while exploring the Lyramion 2D overworld with the **Map of Lyramion** carried by any party member opens the full painted 1993 World Map (`3090×2368`, EN & DE calligraphy overlays) with smooth scroll-wheel zoom and drag panning (graphic-only, no "I’m here" pin).
- **Instant Portrait Drag-Block Markers**: Dragging items in Inventory, Camp, or Chests immediately tags portraits that cannot accept the drop with clear localized **`FULL` / `HEAVY`** (`VOLL` / `SCHWER`) indicators (while allowing stackable items into matching partial stacks) and clears cleanly on drop or `Esc`.
- **Inventory `Sort` (`Sortieren`) & Double-Click Use**: Added a one-click **`Sort`** button in Inventory that merges stackable items up to 99 (keeping broken stacks separate), sorts logically, and compacts backpack gaps; **double-clicking** usable items (potions, torches, spell scrolls) now triggers Use/Target/Learn directly while double-clicking gear equips it.
- **Camp Transfers, Inventory Shortcut & Upfront Rest Cooldown**: Drag backpack items onto companion portraits inside Camp, jump straight to Inventory via the new **Camp Inventory** button or right-clicking a portrait (`Esc` returns to Camp), and see the 8-hour rest cooldown upfront before attempting to sleep.
- **Automap Exit Icons for Ladders & Stairs**: 3D dungeon ladders and stairs (e.g. Old Cave, Alchemist Tower) now display the proper **Exit** icon on the automap instead of teleporter sparkles.
- **Redesigned Clickable Cheat Console (`F11`)**: Structured two-column console (clickable toggles, instant actions, and pre-fill commands on the left; scrollable output on the right) with live active state markers, full EN/DE localization, and opt-in Dev gating.
- **Removed Accidental `F4` / `F6` Direct Teleport Hotkeys**: Removed `F4` and `F6` keyboard shortcuts adjacent to `F5` Quicksave to prevent accidental teleports (Town & Landmark buttons remain cleanly inside the opt-in Escape Dev panel, alongside `Ctrl+M` Teleport Atlas).

### World, Quests, Lighting & Visual Upgrades
- **Edition-Exact Advanced 1.33 2D Interior Tilesets & Grid-Parity Guard (`v0.3.1`)**: Added matching 4× Modern 2D interior HD tilesets specifically built from **Advanced 1.33** (`ts05_p08`, `ts06_p09`, `ts07_p09`, `ts08_p10`) and enforced strict tile-grid & cross-edition provenance guards in `WorldInterior.cs` — fixing scrambled Modern 2D tiles across 36 Advanced interiors (including Burnville’s *Haus der Künste* and *Taverne zum Kaktus*, verified across all 6,893 active Advanced tiles and 5,212 Original tiles with 0 mismatches).
- **Consistent Modern HD 2D Player Sprite & 4× Interior Tiles**: All 2D interiors across the game (including Burnville interiors and Luminor Tower’s *Folterkeller*) now consistently use the Modern HD player sprite alongside crisp 4× higher-density interior tilesets in Modern 2D mode (Classic mode untouched).
- **Universal Outside-Doorstep 3D Town Trader Doors**: All 27 Original / 30 Advanced hollow-shell 3D town trader and service doors (Burnville, Snakesign, Illien, Newlake, Cavetown, S’Angrila, Dor Grestin, etc.) now open their shop/service UI cleanly from outside the closed door without stepping inside an empty building shell.
- **Burnville & Open-Gate Town Extended Roads + Seamless Alpine Horizon**: Extended the outdoor ground plane past open town gate archways (Burnville, Newlake, Gemstone Ruins, Illien) and fixed the below-horizon vertical scanline smear in both Modern and Classic sky/horizon shaders.
- **Authentic Party-Wide 1993 Thalion Runes**: Runic signs, statues, and walls now render with authentic 1993 Thalion rune glyphs until any party member carries the **Rune-Table** (`Item 145`), automatically translating readable runic inscriptions party-wide.
- **Spannenberg Bandit Spawn Fix**: Bandits in Spannenberg now stop respawning once Nagier’s deal or defeat is completed — including retroactive cleanup for existing saves.
- **NPC Exchanges Honor Selected Party Member**: NPC item, gold, and food exchanges (such as Sandire’s Monster Eye trade or Baron Karsten’s gifts) now deliver into the currently selected party member’s pack and purse instead of failing whenever the hero’s pack is full.
- **Seamless 2D Overworld Mouse-Hold Movement**: Holding Left Mouse to walk in 2D overworlds now continues seamlessly across 50×50 map chunk borders and viewport edges until released or blocked.
- **Temple of Gala HD Walls**: Replaced blurry upscaled masonry in Temple of Gala (`Lab 05`) with crisp seamless HD mossy ashlar stone, gothic windows, bronze double doors, and rose window with matching normal maps.
- **Orc Cave & Old Cave HD Props + Cave Bat Lighting Fix**: Upgraded cave boulders, crates, barrels, and zero-fringe iron cages to crisp HD sprites, and fixed ceiling bats so they no longer emit phantom warm light pools.

---

## Download & Install (Windows x64)

1. Download **`Ambermoon-Godot-Remake-v0.3.1-win64.zip`** (`500.21 MiB`) below.
2. Extract the archive to any folder (it unpacks cleanly into `Ambermoon-Godot-Remake-v0.3.1/`).
3. Launch **`Ambermoon.exe`** (keep `data_Ambermoon_windows_x86_64` in the same folder — the .NET 8 runtime is self-contained).

---

## Checksum Verification (`SHA-256`)

```text
684945b0a8d3a411d34de5ec106dbded1c14c06aab93cf14935fd82576bf309d  Ambermoon-Godot-Remake-v0.3.1-win64.zip
```

Verify in Windows PowerShell:

```powershell
Get-FileHash .\Ambermoon-Godot-Remake-v0.3.1-win64.zip -Algorithm SHA256
```

---

## Controls Quick-Card

| Keys | Action |
|---|---|
| `W A S D` / Arrows | Walk & strafe (hold Left Mouse in 2D to steer seamlessly across overworld borders) |
| Mouse / `Q` & `E` | Look / turn in first person (`X` hold / `C` toggle free mouse · or **Settings → Controls**) |
| `Shift` / `Caps Lock` | Sprint / toggle sprint |
| `Space` / `Enter` / Right Mouse | Interact, confirm (closed shops default to **Leave**), or open context menu |
| `Tab` / MMB · `H` / `Num 1–9` | Centered radial action wheel · 9-block quick HUD |
| `1–6` · `Alt+1`–`Alt+6` | Select party member 1–6 · Open member 1–6 inventory directly |
| `I` · `F8` | Inventory (`Sort` & double-click Use/Equip) · Party & formation |
| Right-click `-` / `+` | Jump to Min (`1`) or Max in Trade / Chest / Drop / Transfer pickers |
| `J` / `F7` · `M` · `G` | Quest journal · Local 3D automap or overworld World Map · Fast travel points |
| `R` · `T` · `F` | Camp (magic, scrolls, status icons & transfers) · Wait (1 hour) · Board / dismount |
| `F5` / `Ctrl+S` · `F9` | Dedicated Quicksave · Quickload (exploration, combat, & Game Over) |
| `U` · `B` / `P` / `V` · `F12` | Auto-Battle · HD/Classic/Scenery toggles · Screenshot |
| `Esc` / `F10` | Party menu (with 2D/3D/Scenery/Portraits locks), Save/Load, Settings (Mouse view, Combat speed & Difficulty) |

---

## Credits & Licensing

- **Code**: GNU GPL v3.0 (`LICENSE`).
- **Original Ambermoon (1993)**: Thalion Software GmbH & the original Ambermoon team; original soundtrack by Matthias Steinwachs (SonicArranger).
- **Ambermoon Advanced 1.33 & Ambermoon.net**: Pyrdacor ([Ambermoon.net](https://github.com/Pyrdacor/Ambermoon.net), GPL-3.0) & A5Projects ([Ambermoon Immersive Edition](https://github.com/A5Projects/Ambermoon.net/tree/main)).
- **Engine & Runtime**: Godot Engine 4.7.2 .NET (MIT) and Microsoft .NET 8 Runtime (MIT). See `notices/CREDITS-AND-ASSETS.txt` inside the archive.

---

## Feedback & Bug Reports

Found a bug, visual glitch, quest edge case, or save-import issue? Please open an issue at [github.com/A5Projects/Ambermoon-Godot-Remake/issues](https://github.com/A5Projects/Ambermoon-Godot-Remake/issues) with your language (EN/DE), map/location, and steps to reproduce!
