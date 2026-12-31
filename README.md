## Ambermoon Godot Remake

**Ambermoon Godot Remake** is a faithful Godot 4.7.2 (C# / Forward+ Vulkan) remake of Thalion Software’s 1993 Amiga RPG classic **Ambermoon**, running the complete **Ambermoon.net Advanced 1.33** campaign in English and German with real-time lighting, all-new optional HD artwork, instant Classic/HD art switching in multiple combinations, modern Dusk Stone UI, and bidirectional **Ambermoon.net** save compatibility.

> ### This is still a BETA version. But there should be no major bugs or any crashes of performance issues anymore.  The game is completely working. All locations, quests and the UI are finished. The game is complete.  Remaining issues should only be minor quest or graphics fixes and UI improvements. Also basic controller support is in work.
But I have not played through to the very end yet and there might be ways to play quests  that would return issues i don't encounter. Thus still BETA.

Previous, Immersive Edition release, based on Ambermoon.net but with better world view and modern controls:  https://github.com/A5Projects/Ambermoon.net/releases (Immersive Edition 1.2.x, saves fully interchangeable) 

![Ambermoon Title Screen](docs/screenshots/title-screen.png)

---

## Visual Showcase

### Instant Redrawn HD ↔ Classic Switching (`B`, `V`, `P`) - New HD graphics are fully optional

Press **`B`** at any moment during exploration or combat to toggle between Redrawn HD and Classic artwork from the exact same camera angle — or lock **2D**, **3D**, **Scenery**, and **Portraits** independently in the Escape menu.

| New 3D HD (Forward+ Lighting & Roofs) | Classic 3D (Original Palette & Pixels) |
|---|---|
| ![Spannenberg in New 3D HD](docs/screenshots/spannenberg-hd.png) | ![Spannenberg in Classic 3D](docs/screenshots/spannenberg-classic.png) |

### Towns, Dungeons & Overworld

| Illien — HD Walls, Golden Columns & Leafy Hedges | Old Crypt — Dynamic Forward+ Torch & Candlelight |
|---|---|
| ![Illien HD](docs/screenshots/illien-hd.png) | ![Old Crypt Lighting](docs/screenshots/old-crypt-lighting.png) |
| **Rogue’s Wine Cellar — Dark SDFGI Torchlight & HD Floor** | **Lyramion Overworld — HD Daylight & Compass HUD** |
| ![Wine Cellar HD](docs/screenshots/wine-cellar-hd.png) | ![Lyramion Overworld Day](docs/screenshots/overworld-day.png) |

### Dusk Stone Interface

| New Game Character Creation — 18 Portraits, Gender & Custom Name | Dual-Pane Chest & Pack — Items, Gold & Rations |
|---|---|
| ![Dusk Stone Character Creation](docs/screenshots/character-creation.png) | ![Dusk Stone Treasure Chest](docs/screenshots/ui-chest.png) |
| **Inventory, Equipment & Party Portrait Rail** | **Tactical 6×5 Combat, Panorama & Auto-Battle** |
| ![Dusk Stone Inventory](docs/screenshots/ui-inventory.png) | ![Dusk Stone Combat](docs/screenshots/ui-combat.png) |

---

## What’s New in 0.4.0 (Beta)

Highlights since `v0.3.1` (see [`RELEASE-NOTES.md`](RELEASE-NOTES.md) for the full list):

- **3-Tier Difficulty Overhaul (`Story` / `Normal` / `Hard`) & Equipment Breakage**: Rebalanced combat & exploration scaling across **Story**, **Normal**, and **Hard** — covering enemy damage & hit rates, party physical miss rates (`¼` classic in Normal / `½` classic in Hard), canonical 40-item weapon/shield/armor breakage (`0%` / `¼` / `½` classic, with **Repair Item** supporting equipped broken gear), spell-cast & scroll-learning success (`100%` Story / `½` fail Normal / original Hard), and carry weight limit (`2.0 / 1.0 / 0.5 kg/STR` while keeping lighter item/gold/food weights) — with a live summary directly in **Settings → Gameplay**.
- **Hero 2nd Attack at Level 16, Dusk Stone Level-Up Dialog & Victory Banner**: Fixed the Attacks-Per-Round progression formula (`1 + level / aprLevels`, unlocking the Hero’s 2nd attack at **Level 16** with automatic mid-campaign save sync) and added a celebratory Dusk Stone **`LEVEL UP!`** (`STUFENAUFSTIEG!`) dialog with portraits, `+HP`/`+SP`/`+SLP`/`+TP` chips, golden `★ Attacks per round` callouts, and a golden Combat Victory banner.
- **Companion Dismiss Cancel & Full Trader Item Details**: Added a safe **`Cancel`** (`Abbrechen` / `Esc`) confirmation step before dismissing companions so no one is removed accidentally, and upgraded shops & chests to display full item stats (`ATK`/`DEF`/`M-ATK`/`M-DEF`, `HP`/`SP`, attribute/skill bonuses & penalties, spells/charges/SLP, and color-coded class/gender eligibility).
- **HD Sprite Upgrades & Manual Update Checker**: Matched Modern Bandit standing height 1:1 with Classic, added HD Robed Old Man sprites (Burnville, Newlake, Illien, Cavetown, cellars & Gadlon Cellars) and classical granite HD Newlake Statue sprites across 4 palettes, and added a strictly manual **`Check for updates`** button on the Title Screen and in-game **Esc → Info** screen (zero automatic background network calls).

---

## Key Features

- **Full Ambermoon.net Advanced 1.33 Campaign**: All 479 maps across Lyramion, the Forest Moon, and Morag (107 first-person towns & dungeons, 64 overhead interiors, 308 world sections), 51 quest journal chapters (209 authored steps), 154 monster formations, 96 animated monsters, and all 35 original SonicArranger music tracks.
- **New Game Character Creation**: Original-style floating Title Screen over the Lyramion panorama leading into a Dusk Stone Character Creation screen with custom hero naming (up to 15 characters with full native accent round-trip), Male/Female gender selection, and 18 selectable portraits (with optional redrawn HD hero portraits, including Mando and Monika).
- **Forward+ Dynamic Lighting, HD Dungeons & Seamless Town Horizons**:
  - Real-time sunlight, twilight/night cycles, clustered firelight, torches, lanterns, Light spells, true dark interior SDFGI without outdoor sky-light leakage, and optional **Dungeon GI** (**High (SDFGI)** default vs **Standard** in Display Settings for mid-range GPUs).
  - Updated HD artwork across **Temple of Gala** (seamless mossy ashlar walls, gothic windows, and rose window), **Orc Cave & Old Cave** (HD rocks, cages, crates, and barrels), **Burnville, Newlake & open-gate 3D towns** (extended exterior road meeting a seamless alpine horizon, height-matched Modern Bandits, HD Robed Old Man NPCs, and classical granite HD Newlake Statues across 4 palettes), universal outside-doorstep triggering for hollow-shell 3D town trader doors, and consistent **Modern HD 2D player sprites** with crisp 4× interior tiles across all 2D interiors (including Burnville interiors and Luminor Tower’s *Folterkeller*).
- **Instant Graphics Controls (`B` / `V` / `P` + Per-Layer Locks)**:
  - **`B`** toggles Redrawn HD vs Classic artwork in place.
  - **`P`** switches Classic mode between **Classic 2×** and **Original** pixels.
  - **`V`** swaps 3D scenery billboards between **New 2D** and **Classic 2D**.
  - Individual **New / Classic** toggles and **Lock** checkboxes in the Escape menu let you mix and match **2D**, **3D**, **Scenery**, and **Portraits** freely.
- **Tactical Combat Overhaul & Authentic 1993 2D Effects**:
  - Original 1993 Amiga **2D combat spell animations** and **14-frame monster death flame** (43 sprite sheets mapped across all 95 battle spells) playing directly on the battlefield panorama in manual combat (automatically skipped during Auto-Battle for speed).
  - True **multi-target Row & All-Enemy / All-Party spells** with full row/grid aiming highlights and click-anywhere confirmation (no need to click directly on a monster sprite).
  - Configurable **Settings → Gameplay → Combat difficulty** (**`Story` / `Normal` / `Hard`** with live summary covering enemy scaling, physical miss rates, canonical 40-item equipment breakage + **Repair Item** equipped-broken support, spell/scroll fail scaling, and `2.0 / 1.0 / 0.5 kg/STR` carry limits), **Combat speed** (**`Slow` / `Normal` / `Fast` / `Very fast`**), scrollable **rolling Combat Log**, Hero 2nd attack at **Level 16** (`1 + level / aprLevels`), mixed melee+ranged Auto-Battle advance, automatic **ranged ammo refill**, and **Combat Inventory drag-and-drop** onto party portraits.
- **Dusk Stone UI, Top-Bar HUD & Modern Quality of Life**:
  - Unified full-screen Dusk Stone overlays with flush-left party portrait rail, **unoccluded live status effect badges** visible in exploration, Camp (`RAST`), Inventory, Combat, and all overlays, persistent dead party member skull portraits (Classic + optional HD), and instant **`FULL` / `HEAVY`** (`VOLL` / `SCHWER`) portrait drag-block markers.
  - Top-bar **Active Light** indicator (flame emblem + live remaining-duration bar) and **Monster Eye** indicator (calm closed eyelid vs glowing alert eye when watched) flanking the compass in 3D and 2D.
  - **Inventory `Sort` / `Sortieren`** button (merges stackable items up to 99 while keeping broken items separate and compacts gaps) and **double-click** to directly use potions, torches, or spell scrolls (or equip gear).
  - Dual-pane **Treasure Chest & Container UI** allowing you to store items, split stacks, and deposit gold or rations back into chests right alongside the active party member’s pack.
  - **Camp / Rest** always opens for Camp Magic & Spell Scrolls even when resting is blocked, checks the 8-hour rest cooldown upfront, and supports drag-to-portrait item transfers and right-click portrait Inventory shortcuts.
  - Press **`M`** (or click the Map quick-slot/radial button) on the Lyramion 2D overworld while carrying the **Map of Lyramion** to open the **painted 1993 World Map** (with localized EN/DE calligraphy, zoom, and pan), plus clear **Exit** icons for dungeon ladders and stairs on the 3D automap.
  - Prominent Dusk Stone **`LEVEL UP!`** (`STUFENAUFSTIEG!`) dialog & Combat Victory banner showing companion portraits, exact `+HP`/`+SP`/`+SLP`/`+TP` gains, and golden `★ Attacks per round` callouts; safe **`Cancel`** (`Abbrechen` / `Esc`) confirmation on companion dismissals; and full item-inspection details (magic effects, spells, charges, bonuses/penalties, and color-coded class/gender usability) directly inside **Shops / Traders** and **Chests**.
  - Strictly manual **`Check for updates`** button on the Title Screen and in-game **Esc → Info** screen (opt-in GitHub Releases check; zero automatic background network calls).
  - Bottom-right **9-block quick action HUD** (`H` / `Num 1–9`), centered **radial action wheel** (`Tab` / Middle Mouse), **right-click `-` / `+`** Min/Max steppers, authentic **party-wide 1993 runic text** unlocked by carrying the Rune-Table (`Item 145`), NPC item/gold exchanges targeting the selected party member, and seamless **2D overworld mouse-hold steering** across map chunk borders.
- **Dedicated Quicksave, Autosave & Game Over Flow**:
  - Dedicated **Quicksave** (`F5` / `Ctrl+S`) and **Autosave** slots pinned cleanly at the top of every Save/Load list — 100% `Ambermoon.net`-compatible without ever overwriting manual slots.
  - Configurable **Settings → Gameplay → Autosave** (`Off` / `10 min` / `20 min` / `30 min`, default **`10 min`**) that saves only during safe exploration (deferring cleanly while in combat or menus).
  - Dedicated Dusk Stone **Game Over ("YOU HAVE DIED" / "IHR SEID GESTORBEN")** screen across combat defeat, drowning, and fatal traps, featuring the original Game Over music (`song_032`), **Quick Load (`F9`)**, **Load Game**, and **Main Menu**.
- **Full English & German Localization**: Select **English** or **Deutsch** on launch with complete translated UI, tooltips, item names, quest journal, dialogue, intro video, and German-aware dictionary sorting.
- **Remappable Controls & Power Shortcuts**: Full keybinding editor supporting keyboard keys, mouse thumb buttons (`M4`/`M5`/MMB), and gamepad slots, plus **`1–6`** instant party-member selection, **`Alt+1`–`Alt+6`** direct character inventory switching, **`T`** Wait (1 hour), **`F`** board/leave transport, `Caps Lock` sprint toggle, `X`/`C` free-mouse cursor (with an explicit **`Settings → Controls → First-person mouse`** toggle), and closed trader/service dialogs safely defaulting to **`Leave`** on `Enter`.
- **Opt-In Developer Tools**: Disabled by default for a clean player experience; enable anytime in **Settings → Gameplay → Developer tools** (or launch with `-- --dev`) to unlock the Escape-menu Dev panel (Town & Landmark buttons), the structured two-column clickable **`F11` Cheat Console** (with live active toggle markers for `godmode`, `notired`, `noencounters`, `noclip`, `fly`, `light`, `clairvoyance`, `heal`, `cure`, `gold`, `food`, `explore`, `teleport`, `win`, and more), and **`Ctrl+M`** teleport atlas.
- **Bidirectional Ambermoon.net Save Compatibility**: Native `Save.XX` slots compatible with **Ambermoon.net** (Advanced 1.33), stored portably beside `Ambermoon.exe` with automatic read-only fallback.

---

## Download & Play (Windows x64)

1. Download **`Ambermoon-Godot-Remake-v0.4.0-win64.zip`** from the [GitHub Releases](https://github.com/A5Projects/Ambermoon-Godot-Remake/releases) page.
2. Extract the archive to any folder (e.g. `C:\Games\Ambermoon-Godot-Remake-v0.4.0\`).
3. Run **`Ambermoon.exe`**. Keep the adjacent `data_Ambermoon_windows_x86_64` folder next to `Ambermoon.exe` (it contains the game assembly and self-contained .NET 8 runtime — no separate .NET or Godot installation is required).

> **Tip**: Verify download integrity against `SHA256SUMS.txt` using PowerShell:
> ```powershell
> Get-FileHash .\Ambermoon-Godot-Remake-v0.4.0-win64.zip -Algorithm SHA256
> ```

---

## Controls Reference

All exploration & menu actions can be rebound in **Esc → Settings → Keybindings** (supports keyboard, mouse `M4`/`M5`/MMB, and gamepad).

| Action | Default Control |
|---|---|
| Move / strafe | **`W A S D`** or **Arrow keys** (hold Left Mouse in 2D to steer seamlessly across overworld borders) |
| Look / turn (first person) | **Mouse** or **`Q` / `E`** |
| Sprint / toggle sprint | Hold **`Shift`** / **`Caps Lock`** |
| Free mouse cursor (3D) | Hold **`X`** / toggle **`C`** · or toggle in **Settings → Controls → First-person mouse** |
| Interact / confirm | **`Space`** or **`Enter`** (closed shops default to **Leave**) · **Right Mouse** for nearby context menu |
| Action wheel / Quick HUD | **`Tab`** or **Middle Mouse** (wheel) · **`H`** toggle HUD · **`Num 1–9`** direct slots |
| Party menu / back | **`Esc`** (cycle menu tabs with **`Q` / `E`** or **`LB` / `RB`**) |
| Select party member | **`1`–`6`** (top number row) or click portrait on left rail |
| Inventory & Character | **`I`** (selected member; **`Sort`** button & double-click Use/Equip) · **`Alt+1`–`Alt+6`** (members 1–6 directly) |
| Quantity steppers (Trade / Chest / Drop) | Left-click **`-` / `+`** (`±1`) · **Right-click `-` / `+`** (jump to **Min `1`** / **Max**) |
| Party & formation | **`F8`** |
| Quest journal | **`J`** or **`F7`** |
| Automap / World Map / Fast travel | **`M`** (3D local automap, or painted Lyramion World Map on overworld when carried) · **`G`** (fast-travel list) |
| Camp / Wait / Transport | **`R`** (camp — magic, scrolls, status icons & transfers) · **`T`** (wait 1 hour) · **`F`** (board / dismount) |
| Quicksave / Quickload | **`F5`** or **`Ctrl+S`** (dedicated Quicksave slot) · **`F9`** (load in exploration, combat, or Game Over) |
| Combat orders | **`A`** Attack · **`M`** Move · **`P`** Parry · **`S`** Spells/Items (click any cell in row/grid for area spells) · **`F`** Flee · **`U`** Auto-Battle · **`Tab`** Cycle · **`Backspace`** Clear |
| Graphics switches | **`B`** Redrawn HD ↔ Classic · **`P`** Classic 2× ↔ Original · **`V`** New 2D ↔ Classic 2D scenery · **Esc** per-layer **2D / 3D / Scenery / Portraits** locks |
| Settings, Updates & Screenshots | **`F10`** Settings (**First-person mouse**, **Combat speed** & **`Story / Normal / Hard`** difficulty) · **Title / Esc → Info** manual **Check for updates** · **`F12`** Save PNG screenshot to `screenshots/` |
| Developer tools *(opt-in)* | Enable in **Settings → Gameplay → Developer tools** (`-- --dev`): **`F11`** Clickable Console · **`Ctrl+M`** Teleport Atlas · **Esc → Dev** Town / Landmark shortcuts |

---

## Save Compatibility (`Ambermoon.net`)

- **Portable saves**: Stored in native Ambermoon.net Advanced 1.33 format right next to `Ambermoon.exe`:
  - `Saves/advanced_english/Save.XX` (English)
  - `Saves/advanced_german/Save.XX` (Deutsch)
  - Manual saves use slots `Save.01`–`Save.28`; **Quicksave** (`Save.29`) and **Autosave** (`Save.30`) are pinned at the top of every Save/Load list and remain 100% readable in Ambermoon.net.
- **Read-only install fallback**: If installed in a non-writable folder (such as `Program Files`), saves and `screenshots/` automatically fall back to `%APPDATA%\Ambermoon Godot Port\`.
- **Import / Export with Ambermoon.net**: Use **Esc → Load → Browse…** (or **Esc → Save → Other save folders…**) to load or write directly into any existing Ambermoon.net Advanced save folder. Optional `Godot-journey.json` sidecar files preserve fine camera positions and journal history when returning to Godot while keeping all 5 native Ambermoon files fully compatible.

---

## Building From Source

### Requirements
- **Godot 4.7.2 .NET (Mono)** (`windows_release_x86_64.exe` mono export template for Windows export) — [Godot 4.7.2 Releases](https://github.com/godotengine/godot-builds/releases/tag/4.7.2-stable)
- **.NET 8 SDK**

Open [`game/project.godot`](game/project.godot) directly in Godot 4.7.2 .NET, or use the included PowerShell scripts (configured for local workspace tools under `../.tools/`):

```powershell
# Compile C# & re-import Godot assets
.\Build.ps1

# Dev build & export to Windows\Ambermoon.exe (keeps test harnesses & local Windows\Saves intact)
.\Build.ps1 -Export

# Clean standalone player release into Release\Ambermoon\ (strips test harnesses, PDBs & crash tools)
.\Build.ps1 -PackageRelease
```

In a local dev workspace, you can also launch directly via [`Play-Ambermoon.cmd`](Play-Ambermoon.cmd) (or the dev shortcuts [`Play-Spannenberg.cmd`](Play-Spannenberg.cmd) and [`Play-Reg.cmd`](Play-Reg.cmd)).

### Automated Verification (`Check.ps1`)

All automated checks run with muted audio (`--audio-driver Dummy`) against isolated diagnostic profiles:

```powershell
.\Check.ps1 ui-fixes
.\Check.ps1 ui-fixes -Language de -Advanced
.\Check.ps1 chest-loot
.\Check.ps1 chest-loot -Language de -Advanced
.\Check.ps1 title
.\Check.ps1 title -Language de -Advanced
.\Check.ps1 exchange
.\Check.ps1 lighting
.\Check.ps1 lighting -Language de -Advanced
.\Check.ps1 city-cave-visuals -Advanced
.\Check.ps1 quick-menu
.\Check.ps1 explore-menu
.\Check.ps1 combat-screen
.\Check.ps1 town
.\Check.ps1 cellar
.\Check.ps1 campaign
```

Additional art-pipeline notes live in [`tools/house/README.md`](tools/house/README.md), [`tools/cellar/ART.md`](tools/cellar/ART.md), [`tools/world/README.md`](tools/world/README.md), and [`tools/classic2x/README.md`](tools/classic2x/README.md).

---

## Credits & Licensing

- **Source Code License**: This repository’s C# / GDScript / shader source code is licensed under the **GNU General Public License v3.0** — see [`LICENSE`](LICENSE).
- **Original Ambermoon (1993)**: Original maps, story, dialogue, mechanics, illustrations, and palette art are the work of **Thalion Software GmbH** and the original Ambermoon team.
- **Original Soundtrack**: Composed by **Matthias Steinwachs** (SonicArranger modules rendered for the port).
- **Ambermoon.net & Ambermoon Advanced 1.33**: Built with gameplay, data, and save-format compatibility referencing Pyrdacor’s [Ambermoon.net](https://github.com/Pyrdacor/Ambermoon.net) (GPL-3.0) and A5Projects’ [Ambermoon Immersive Edition](https://github.com/A5Projects/Ambermoon.net/tree/main).
- **Engine & Runtime**: **Godot Engine 4.7.2 .NET** (MIT) and **Microsoft .NET 8 Runtime** (MIT).

Full third-party attributions and license texts are bundled in [`notices/`](notices/) and [`notices/CREDITS-AND-ASSETS.txt`](notices/CREDITS-AND-ASSETS.txt).
