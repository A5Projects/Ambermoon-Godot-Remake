# Ambermoon Godot Remake v0.2.0 (Beta)

Second public beta of **Ambermoon Godot Remake** — a faithful Godot 4.7.2 (C# / Forward+ Vulkan) remake of Thalion Software’s 1993 Amiga RPG classic **Ambermoon**, running the complete **Ambermoon.net Advanced 1.33** campaign in English and German with real-time lighting, all-new optional HD artwork, instant Classic/HD art switching in multiple combinations, modern Dusk Stone UI, and bidirectional **Ambermoon.net** save compatibility.

> ### This is very much a BETA version, although feature complete. Feel free to report issues, bugs and ideas.
> At least the first two will quickly be checked and addressed.

> ### This is the next step from my previous, up-to-date Ambermoon Immersive Edition — an extended version based on Ambermoon.net. It is not a beta version and is a very good way to experience the game in a somewhat modernized way: https://github.com/A5Projects/Ambermoon.net/tree/main

---

## What’s New Since `v0.1.0`

### New Features
- **New Game Character Creation & Optional HD Hero Portraits**: Customize your hero on a new quest with an editable name (up to 15 characters with full native accent round-trip), **Male / Female** gender selection, and **18 selectable portraits** (9 Male + 9 Female), including 17 new optional redrawn HD hero portraits (with Mando and Monika).
- **Independent Lockable Portraits Toggle**: New **Portraits** (`New` / `Classic`) switch and **Lock** checkbox in the Escape menu alongside **2D**, **3D**, and **Scenery**, letting you mix and match Classic and HD layers freely.
- **Original-Style Floating Title Screen**: Boxless floating title menu directly over the classic Lyramion panorama, plus direct GitHub project links on the Title Screen and in the in-game Info screen.
- **Dedicated Top-Pinned Quicksave & Autosave + Configurable Interval**:
  - **Quicksave** (`Save.29`) and **Autosave** (`Save.30`) are now dedicated slots pinned at the top of every Save/Load list (localized EN/DE, no `Slot 29`/`30` numbering), 100% compatible with **Ambermoon.net** and never overwriting manual slots `Save.01`–`Save.28`.
  - Autosave is read-only on the Save tab so it cannot be overwritten manually, while Title **Continue** always picks the most recently saved slot across manual, Quicksave, and Autosave.
  - New **Settings → Gameplay → Autosave** option (**`Off` / `10 min` / `20 min` / `30 min`**, default **`10 min`**) saves cleanly only during safe exploration and defers while busy in combat or menus.
- **Dedicated "You Died" (Game Over) Screen & Music**: Atmospheric Dusk Stone memorial screen (**`YOU HAVE DIED`** / DE **`IHR SEID GESTORBEN`**) across combat defeat, drowning, and fatal traps, featuring the original Ambermoon Game Over music (`song_032`), framed skull crest (Classic + optional HD), **Quick Load (`F9`)** (Quicksave → Autosave fallback, cleanly disabled when unavailable), **Load Game** (`Esc` returns to Game Over), and **Main Menu**.
- **Dual-Pane Treasure Chest & Container UI**: Store items, split stacks, and deposit **gold** and **rations** back into chests directly alongside the active party member’s pack (**`Put in chest`**, **`Store gold`**, **`Store rations`**).
- **Right-Click Min / Max on All Quantity Steppers**: Right-click **`-`** to jump straight to **`1`** or right-click **`+`** to jump straight to **Max** across Traders (Buy/Sell), Chests (Take / Put in chest / Store gold & rations), Inventory (Drop gold & rations), and Companion Transfers.

### Visual & Lighting Fixes
- **True Dark Dungeon SDFGI Lighting**: Fixed outdoor sky-light leakage and over-bright GI bounce in Rogue’s Wine Cellar (`Map 265`) and 62 dark interior dungeons so torchlight falls off naturally into deep shadow while keeping dungeon details readable.
- **Bandit House (`Haus - Keller`, Lab 04) Overhaul**: Fixed striped wall rendering and upgraded 17 HD wall textures and 23 HD sprites (including the Bandit Boss).
- **Spannenberg Cemetery & Crypt HD Upgrade**: Replaced blurry cemetery gravestone and wooden cross upscales with crisp HD gravestones, carved slabs, upright/tilted crosses, Grandfather’s event-spawned wildflower grave, and stone rubble — also upgrading Old Crypt (`Map 283`), Crypt of Newlake (`Map 428`), and Paladin Guild 2 (`Map 473`) automatically while keeping Classic mode untouched.
- **Spannenberg & Dungeon Passage Fixes**: Fixed the Spannenberg cemetery and park hedge airlock blocking movement, plus 30 dungeon archway alignment/clipping fixes.

### Gameplay & UX Fixes
- **Dead Party Member Skull Portraits Everywhere**: Party members at 0 HP or killed in combat, drowning, or traps reliably display the classic or optional HD skull portrait across the party rail, character sheet, inventory, companions, formation, camping, and combat.
- **Centered Radial Action Wheel**: Fixed a double canvas-transform bug that slammed the mouse cursor to the bottom-right when opening the radial wheel (`Tab` / Middle Mouse) at 1080p/1440p; the cursor now opens cleanly in the neutral center hub.
- **Camp / Rest Always Opens When Resting Is Blocked**: Opening Camp (`R` / Quick HUD / Radial) while resting is disallowed (nearby enemies, water, mounted, flying, or restricted map) still opens the Camp screen with Sleep cleanly disabled and an inline explanation so **Camp Magic** and **Spell Scrolls** remain accessible everywhere.
- **Spannenberg Sign & `UseItem` Event Gating**: Fixed the `"Karsten was here"` sign in Spannenberg and game-wide `UseItem` triggers to properly require their authored key item (e.g. Netsrak’s Staff).
- **Loot Stacking & Floor Spoils Lifecycle**: Post-combat stackable loot (arrows, bolts, slingstones, consumables) automatically merges into stacks up to 99; unclaimed floor loot despawns after 24 in-game hours while permanently protecting quest items.
- **Polish, Stability & Build Hygiene**: Trimmed the obsolete Advanced balance list from Grandfather’s secret room book; ensured developer cheats (`godmode`, `notired`, `noencounters`) reset cleanly on **`F9`** / Load and Return to Title; disabled MSBuild SourceLink queries for full compatibility with SHA-256 Git repositories.

---

## Download & Install (Windows x64)

1. Download **`Ambermoon-Godot-Remake-v0.2.0-win64.zip`** (`481.35 MiB`) below.
2. Extract the archive to any folder (it unpacks cleanly into `Ambermoon-Godot-Remake-v0.2.0/`).
3. Launch **`Ambermoon.exe`** (keep `data_Ambermoon_windows_x86_64` in the same folder — the .NET 8 runtime is self-contained).

---

## Checksum Verification (`SHA-256`)

```text
5a7ea6cb4256eadcda43aef75501623fa4f210ad66f5118e3fa101e04d737d3b  Ambermoon-Godot-Remake-v0.2.0-win64.zip
```

Verify in Windows PowerShell:

```powershell
Get-FileHash .\Ambermoon-Godot-Remake-v0.2.0-win64.zip -Algorithm SHA256
```

---

## Controls Quick-Card

| Keys | Action |
|---|---|
| `W A S D` / Arrows | Walk & strafe (hold Left Mouse in 2D to steer) |
| Mouse / `Q` & `E` | Look / turn in first person (`X` hold / `C` toggle free mouse) |
| `Shift` / `Caps Lock` | Sprint / toggle sprint |
| `Space` / `Enter` / Right Mouse | Interact, confirm, or open context menu |
| `Tab` / MMB · `H` / `Num 1–9` | Centered radial action wheel · 9-block quick HUD |
| `I` · `Alt+1`–`Alt+6` · `F8` | Inventory · Member 1–6 inventory directly · Party & formation |
| Right-click `-` / `+` | Jump to Min (`1`) or Max in Trade / Chest / Drop / Transfer pickers |
| `J` / `F7` · `M` · `G` | Quest journal · Local 3D automap · Fast travel points |
| `R` · `5` · `T` | Camp (magic & scrolls always usable) · Wait hours · Board / dismount |
| `F5` / `Ctrl+S` · `F9` | Dedicated Quicksave · Quickload (exploration, combat, & Game Over) |
| `U` · `B` / `P` / `V` · `F12` | Auto-Battle · HD/Classic/Scenery toggles · Screenshot |
| `Esc` / `F10` | Party menu (with 2D/3D/Scenery/Portraits locks), Save/Load, Settings |

---

## Credits & Licensing

- **Code**: GNU GPL v3.0 (`LICENSE`).
- **Original Ambermoon (1993)**: Thalion Software GmbH & the original Ambermoon team; original soundtrack by Matthias Steinwachs (SonicArranger).
- **Ambermoon Advanced 1.33 & Ambermoon.net**: Pyrdacor ([Ambermoon.net](https://github.com/Pyrdacor/Ambermoon.net), GPL-3.0) & A5Projects ([Ambermoon Immersive Edition](https://github.com/A5Projects/Ambermoon.net/tree/main)).
- **Engine & Runtime**: Godot Engine 4.7.2 .NET (MIT) and Microsoft .NET 8 Runtime (MIT). See `notices/CREDITS-AND-ASSETS.txt` inside the archive.

---

## Feedback & Bug Reports

Found a bug, visual glitch, quest edge case, or save-import issue? Please open an issue at [github.com/A5Projects/Ambermoon-Godot-Remake/issues](https://github.com/A5Projects/Ambermoon-Godot-Remake/issues) with your language (EN/DE), map/location, and steps to reproduce!
