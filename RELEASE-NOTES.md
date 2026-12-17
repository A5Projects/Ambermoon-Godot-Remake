# Ambermoon Godot Remake v0.1.0

First public beta of **Ambermoon Godot Remake** — a faithful Godot 4.7.2 (C# / Forward+ Vulkan) remake of Thalion Software’s 1993 Amiga RPG classic **Ambermoon**, running the complete **Ambermoon Advanced 1.33** campaign in English and German with bidirectional **Ambermoon.net** save compatibility.

---

## Highlights

- **Complete Ambermoon Advanced 1.33 Campaign**: All 479 maps across Lyramion, the Forest Moon, and Morag, 51 quest journal chapters (209 authored steps), 154 monster formations, 96 animated monsters, and all 35 original SonicArranger music tracks.
- **Forward+ Real-Time Lighting & Optional Dungeon GI**: Dynamic sun/twilight/night cycles, warm clustered firelight (torches, braziers, wall flames, lava, lanterns, and Light spells), and a **Display → Dungeon GI** toggle (**High (SDFGI)** default vs **Standard** for mid-range GPUs).
- **Hand-Crafted HD Artwork & Instant Classic Switching**:
  - Over 450 HD labyrinth walls and normal maps across towns, dungeons, ruins, and Morag palaces, upgraded 512×512 HD floors, painted alpine/forest/desert sky horizons, and VRAM-compressed 3D surfaces.
  - Press **`B`** anytime to toggle Redrawn HD ↔ Classic in place, **`P`** for Classic 2× ↔ Original pixels, and **`V`** for New 2D ↔ Classic 2D scenery sprites (with per-layer **Lock** checkboxes in the Escape menu).
- **Unified Dusk Stone UI**: Full-screen Dusk Stone dialogs, flush-left party portrait rail with live status ailment badges in exploration and combat, bottom-right 9-block quick bar (`H` / `Num 1–9`), radial action wheel (`Tab` / Middle Mouse), **Auto-Battle** (`U`), item/gold/ration dropping, and custom save naming & renaming.
- **Full English & German Localization**: Complete EN/DE UI, tooltips, items, quests, dialogue, intro videos, and German-aware dictionary sorting.
- **Modern Controls & Quality of Life**: Remappable keyboard, mouse (`M4`/`M5`/MMB), and gamepad bindings, `Caps Lock` sprint toggle, `X`/`C` free-mouse cursor, and **`Alt+1`–`Alt+6`** direct character inventory switching.
- **Opt-In Developer Tools**: Off by default for a clean playthrough; enable anytime under **Settings → Gameplay → Developer tools** (or `-- --dev`) for the **`F11`** console (with reference cheats including `notired`, `noencounters`, `heal`, `cure`, `gold`, `food`, `light`, `clairvoyance`, `explore`, `teleport`, `fly`, `noclip`, `godmode`, `win`), **`Ctrl+M`** teleport atlas, **`F6`** Spannenberg shortcut, and **`F4`** landmark tour.
- **Bidirectional Ambermoon.net Save Compatibility**: Portable native `Save.XX` slots beside `Ambermoon.exe` (with automatic `%APPDATA%\Ambermoon Godot Port\` fallback on read-only folders) and **Browse…** import/export for Ambermoon.net Advanced 1.33.

---

## Installation (Windows x64)

1. Download **`Ambermoon-Godot-Remake-v0.1.0-win64.zip`** (`477.39 MiB`) below.
2. Extract the archive to any folder (it unpacks cleanly into `Ambermoon-Godot-Remake-v0.1.0/`).
3. Launch **`Ambermoon.exe`** (keep `data_Ambermoon_windows_x86_64` in the same folder — the .NET 8 runtime is self-contained).

---

## Controls Quick-Card

| Keys | Action |
|---|---|
| `W A S D` / Arrows | Walk & strafe (hold Left Mouse in 2D to steer) |
| Mouse / `Q` & `E` | Look / turn in first person (`X` hold / `C` toggle free mouse) |
| `Shift` / `Caps Lock` | Sprint / toggle sprint |
| `Space` / `Enter` / Right Mouse | Interact, confirm, or open context menu |
| `Tab` / MMB · `H` / `Num 1–9` | Radial action wheel · 9-block quick HUD |
| `I` · `Alt+1`–`Alt+6` · `F8` | Inventory · Member 1–6 inventory directly · Party & formation |
| `J` / `F7` · `M` · `G` | Quest journal · Local 3D automap · Fast travel points |
| `R` · `5` · `T` | Camp & rest · Wait hours · Board / dismount transport |
| `F5` / `Ctrl+S` · `F9` | Quicksave · Quickload (exploration & combat) |
| `U` · `B` / `P` / `V` · `F12` | Auto-Battle · HD/Classic/Scenery toggles · Screenshot |
| `Esc` / `F10` | Party menu, Save/Load, Settings, or Close |

---

## Checksum Verification (`SHA-256`)

```text
47a8400b34fb8c6577e6cdcc0841921afc32218423739ed485c9a5b6b392cc32  Ambermoon-Godot-Remake-v0.1.0-win64.zip
```

Verify in Windows PowerShell:

```powershell
Get-FileHash .\Ambermoon-Godot-Remake-v0.1.0-win64.zip -Algorithm SHA256
```

---

## Credits & Licensing

- **Code**: GNU GPL v3.0 (`LICENSE`).
- **Original Ambermoon (1993)**: Thalion Software GmbH & the original Ambermoon team; original soundtrack by Matthias Steinwachs (SonicArranger).
- **Ambermoon Advanced 1.33 & Ambermoon.net**: Pyrdacor ([Ambermoon.net](https://github.com/Pyrdacor/Ambermoon.net), GPL-3.0) & A5Projects ([Immersive Edition 1.2.0](https://github.com/A5Projects/Ambermoon.net/releases/tag/immersive-v1.2.0)).
- **Engine & Runtime**: Godot Engine 4.7.2 .NET (MIT) and Microsoft .NET 8 Runtime (MIT). See `notices/CREDITS-AND-ASSETS.txt` inside the archive.

---

## Feedback & Bug Reports

Found a bug, visual glitch, quest edge case, or save-import issue? Please open an issue at [github.com/A5Projects/Ambermoon-Godot-Remake/issues](https://github.com/A5Projects/Ambermoon-Godot-Remake/issues) with your language (EN/DE), map/location, and steps to reproduce!
