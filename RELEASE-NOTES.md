# Ambermoon Godot Remake v0.4.0 (Beta)

**Ambermoon Godot Remake** is a faithful Godot 4.7.2 (C# / Forward+ Vulkan) remake of Thalion Software’s 1993 Amiga RPG classic **Ambermoon**, running the complete **Ambermoon.net Advanced 1.33** campaign in English and German with real-time lighting, all-new optional HD artwork, instant Classic/HD art switching in multiple combinations, modern Dusk Stone UI, and bidirectional **Ambermoon.net** save compatibility.

> ### This is very much a BETA version, although feature complete. Feel free to report issues, bugs and ideas.
> At least the first two will quickly be checked and addressed.

> ### This is the next step from my previous, up-to-date Ambermoon Immersive Edition — an extended version based on Ambermoon.net. It is not a beta version and is a very good way to experience the game in a somewhat modernized way: https://github.com/A5Projects/Ambermoon.net/tree/main

---

## What’s New Since `v0.3.1`

### 3-Tier Difficulty Overhaul, Equipment Breakage & Progression
- **Rebalanced 3-Tier Difficulty (`Story` / `Normal` / `Hard`) + Live Settings Summary**: Renamed `Original` display label to **`Normal`** (DE: **`Story` / `Normal` / `Schwer`**, 100% backwards-compatible with existing `settings.ini`) and added a live summary directly under **Settings → Gameplay → Combat difficulty** that updates immediately when cycling:
  - **Enemy Strength**: **Story** keeps gentle Story damage/hit scaling; **Normal** uses authentic base enemy stats (`1.0×`); **Hard** boosts enemy damage (`+25%`) and enemy hit chance (`+10`).
  - **Party Physical Miss Rates**: **Story** floors hit chance at `85%`; **Normal** cuts classic miss rate to `¼`; **Hard** cuts classic miss rate to `½`.
  - **Canonical 40-Item Equipment Breakage + Repair Support**: Extracted all 40 canonical breakable weapons, shields, armor, and tools directly from Original 1.22 / Advanced 1.33 `Objects.amb` — scaled to **`0%`** (Story), **`¼`** classic (Normal), and **`½`** classic (Hard). Broken gear persists in `Worn` slots with zero stat bonuses until repaired, and **Repair Item** (`Spell 56`) now lists **`Equipped (broken):`** items directly alongside pack items.
  - **Spell Casting & Scroll Learning**: Unified across combat spells, field spells, and spell scrolls — **`100%`** success on Story, **`½`** classic fail chance on Normal, and **classic** probability on Hard.
  - **Difficulty-Scaled Carry Weight Limit**: **`2.0 kg/STR`** (Story), **`1.0 kg/STR`** (Normal), and **`0.5 kg/STR`** (Hard, `+999 g`), updating immediately when toggling difficulty while preserving the lighter item, gold, and food weights.
- **Hero 2nd Attack at Level 16 & APR Progression Fix**: Fixed the Attacks-Per-Round formula (`1 + level / aprLevels`) so companions unlock additional attacks on schedule, granted the Hero a 2nd attack per round at **Level 16** across Original & Advanced campaigns, and added automatic APR synchronization when loading existing Level 16+ saves.

### UI, Shop Inspection & Quality-of-Life
- **Prominent Dusk Stone Level-Up Dialog (`LEVEL UP!` / `STUFENAUFSTIEG!`) & Combat Victory Banner**:
  - Added a celebratory Dusk Stone Level-Up modal (`page: "level-up"`) showing Redrawn/Classic companion portraits, `Level X → Y` / `Stufe X → Y` pills, color-coded `+HP`/`+LP`, `+SP`, `+SLP`, and `+TP` stat chips, and a golden **`★ Attacks per round: 1 → 2!`** (`★ Angriffe pro Runde: 1 → 2!`) milestone bar whenever APR increases — scrollable for multi-companion level-ups and cleanly dismissible via `Continue ↵`, `Enter`, `Space`, or `Esc`.
  - Added a golden **`★ LEVEL UP!`** (`★ STUFENAUFSTIEG!`) banner above the rolling combat log on Victory and automatic popup display after combat, spoils, dialogue, or exploration XP gains.
- **Companion Dismissal Confirmation With `Cancel` Button**: Asking a companion to leave now opens a clear confirmation step with side-by-side **`Cancel Esc`** (`Abbrechen Esc`) and crimson **`Dismiss ↵`** (`Entlassen ↵`) buttons — clicking **Cancel**, clicking the Exit door icon, or pressing **`Esc`** safely aborts with the companion’s party slot, inventory, worn gear, and vitals 100% untouched.
- **Trader / Shop Full Item Details & Magic Effects**: Shops and chests now share Inventory’s full item-inspection layout right inside the top detail card — displaying **`ATK`/`DEF`/`M-ATK`/`M-DEF`**, **`1-handed`/`2-handed`** & finger slots, **`HP`/`SP`**, **Attribute & Skill bonuses**, **armor/weapon skill penalties**, **Spell/Potion/Scroll effects, schools, charges & SLP costs** (e.g. *Moon Amulet* / *Mond Amulett* at Theresa’s Jewelry Shop), and color-coded **Allowed Classes & Gender** for the active companion. Merchant wares show full identified stats, while player backpack items in Sell & Chest modes respect the identified flag (hiding unrevealed magic properties on unidentified loot until identified).
- **Manual “Check for updates” Button (Title Screen & `Esc → Info`)**: Added a strictly opt-in **`Check for updates`** button on both the Title Screen and the in-game **Info** screen that checks GitHub Releases only when clicked (zero automatic background network traffic), showing up-to-date status or a clickable link to the latest release.

### HD Visual Polish & Sprite Parity
- **Modern Bandit 1:1 Standing Height Parity**: Reframed Modern Bandit sprites in *Rogue’s Wine Cellar* (`p06/object053.png`), sibling bandit creatures (`p06/object039.png`), and outdoor towns (`p05/object332.png`) so standing height and foot grounding match Classic sprites **1:1**.
- **Robed Old Man / Elder HD Sprites**: Installed height-matched 3-frame HD sprites (`object316.png`) across all matching palettes (`p05` Burnville, Newlake, Illien, Cavetown; `p06` cellars/libraries; and `p16` Gadlon Cellars).
- **Newlake Classical Granite Statue HD Sprites**: Installed crisp classical carved-granite HD statue sprites (`object035.png`, with draped cobalt-blue & terracotta sash and mosaic plinth, zero fringe) across all 4 palettes (`p04`, `p05`, `p06`, `p26`) including Newlake, Illien, Temple of Gala, Baron’s Palace, Luminor’s & Lebab’s Towers, Sansri’s Temple, and Gral Temple.

---

## Download & Install (Windows x64)

1. Download **`Ambermoon-Godot-Remake-v0.4.0-win64.zip`** (`501.55 MiB`) below.
2. Extract the archive to any folder (it unpacks cleanly into `Ambermoon-Godot-Remake-v0.4.0/`).
3. Launch **`Ambermoon.exe`** (keep `data_Ambermoon_windows_x86_64` in the same folder — the .NET 8 runtime is self-contained).

---

## Checksum Verification (`SHA-256`)

```text
0653d36356d8bbdc6a954d4c3831142c1fd316b24dea432cd0db0f75cf7d8abd  Ambermoon-Godot-Remake-v0.4.0-win64.zip
```

Verify in Windows PowerShell:

```powershell
Get-FileHash .\Ambermoon-Godot-Remake-v0.4.0-win64.zip -Algorithm SHA256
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
| `Esc` / `F10` | Party menu (2D/3D/Scenery/Portraits locks & manual **Check for updates** in Info), Save/Load, Settings (**Story / Normal / Hard** difficulty & Combat speed) |

---

## Credits & Licensing

- **Code**: GNU GPL v3.0 (`LICENSE`).
- **Original Ambermoon (1993)**: Thalion Software GmbH & the original Ambermoon team; original soundtrack by Matthias Steinwachs (SonicArranger).
- **Ambermoon Advanced 1.33 & Ambermoon.net**: Pyrdacor ([Ambermoon.net](https://github.com/Pyrdacor/Ambermoon.net), GPL-3.0) & A5Projects ([Ambermoon Immersive Edition](https://github.com/A5Projects/Ambermoon.net/tree/main)).
- **Engine & Runtime**: Godot Engine 4.7.2 .NET (MIT) and Microsoft .NET 8 Runtime (MIT). See `notices/CREDITS-AND-ASSETS.txt` inside the archive.

---

## Feedback & Bug Reports

Found a bug, visual glitch, quest edge case, or save-import issue? Please open an issue at [github.com/A5Projects/Ambermoon-Godot-Remake/issues](https://github.com/A5Projects/Ambermoon-Godot-Remake/issues) with your language (EN/DE), map/location, and steps to reproduce!
