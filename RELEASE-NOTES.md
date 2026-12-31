# Ambermoon Godot Remake v0.5.0 (Beta)

**Ambermoon Godot Remake** is a faithful Godot 4.7.2 (C# / Forward+ Vulkan) remake of Thalion Software’s 1993 Amiga RPG classic **Ambermoon**, running the complete **Ambermoon.net Advanced 1.33** campaign in English and German with real-time lighting, all-new optional HD artwork, instant Classic/HD art switching in multiple combinations, modern Dusk Stone UI, full hybrid controller support, and bidirectional **Ambermoon.net** save compatibility on **Windows x64** and **Linux `x86_64`**.

> ### This is very much a BETA version, although feature complete. Feel free to report issues, bugs and ideas.
> At least the first two will quickly be checked and addressed.

> ### This is the next step from my previous, up-to-date Ambermoon Immersive Edition — an extended version based on Ambermoon.net. It is not a beta version and is a very good way to experience the game in a somewhat modernized way: https://github.com/A5Projects/Ambermoon.net/tree/main

---

## What’s New Since `v0.4.0`

### First Linux `x86_64` Beta Build & Cross-Platform Hardening
- **Native Linux `x86_64` Standalone Release**: Ships as `Ambermoon-Godot-Remake-v0.5.0-linux-x86_64.tar.gz` with a self-contained .NET 8 Linux runtime (`data_Ambermoon_linuxbsd_x86_64/`), convenience `./play.sh` wrapper (explicit POSIX `0755` permissions on both `play.sh` and `Ambermoon.x86_64`), and bilingual English/German install guide.
  - *Validation note*: All 14/14 automated gameplay, combat, controller, and save/load verification suites plus a WSLg graphical rendering check passed on Ubuntu 26.04 Linux (`ext4`), with limited native desktop GPU testing so far.
  - Uses **Vulkan Forward+** by default (Mesa RADV/ANV or proprietary NVIDIA Vulkan), with OpenGL fallback (`./play.sh --rendering-method gl_compatibility`) and XWayland fallback (`./play.sh --display-driver x11`) documented in the bundled `README.txt`.
- **Portable Shader Hardening**: Fixed 4 GLSL/Vulkan `smoothstep()` argument-ordering edge cases across 3D/world shaders for strict Linux/Mesa/Vulkan driver portability.
- **Case-Sensitive Linux `ext4` Save & Import Hardening**: Hardened `Save.XX` directory discovery and external Ambermoon.net save-folder imports so mixed-case Windows/classic filenames (`save.01`, `party_data.amb`, etc.) load and save cleanly on case-sensitive Linux filesystems, with automatic fallback to `~/.local/share/Ambermoon Godot Port/` in read-only directories.

### Hybrid Controller Support & Visual Layout Chart
- **Seamless Gamepad + Keyboard/Mouse Play**: Full hybrid controller support (`GamepadController`) automatically switches between controller and mouse/keyboard without restarting:
  - **Left Stick / D-Pad**: Analog exploration movement & strafing (`L3` toggles sprint) or steel-dagger virtual cursor in menus (hold **`LT`** for precision cursor speed).
  - **Right Stick / `R3`**: 3D look, 2D zoom, scrollable lists, and **`R3`** **Quick action (double-click)**.
  - **`LB` / `RB`**: Hold **`LB`** for the centered radial Action Wheel; tap **`RB`** to toggle the in-world context menu cleanly (and use **`LB` / `RB`** to cycle menu tabs).
  - **`A` / `B` / `X` / `Y` / `Start` / `Back` / `LT` / `RT`**: Interact/Select, Cancel/Back, Inventory & sticky Pick/Drop (with instant `FULL` badge feedback), Map / Right-click, Party menu, Quest journal, and active party-member switching.
- **Remappable Quick Double-Click & Worn-Gear Double-Click Unequip**: Added a remappable **Quick action (double-click)** binding under **Settings → Keybindings** (defaults to **`R3`** on controller; left unbound on keyboard/mouse by default) and enabled double-clicking worn equipment slots to unequip straight into the backpack.
- **In-Game Xbox Layout Diagram (`Esc → Info → Controller`)**: Added localized **Keyboard** / **Controller** tabs inside **Esc → Info** with a clear visual Xbox controller diagram and live controller status footer.
- **Complete Hard-Disable Gate (`Controller support → Off`)**: Added **`Settings → Controls → Controller support`** (`On` / `Off`) and **`Controller sensitivity`**; setting it to **`Off`** blocks 100% of gamepad input — including UI navigation — so plugged-in flight sticks, steering wheels, or drifting pads never interfere.

### Display Quality Presets (`Low` / `Medium` / `High` / `Custom`)
- **One-Click GPU Scaling**: Added **`Settings → Display → Quality preset`** (**`Low` / `Medium` / `High` / `Custom`**) to configure 3D resolution scale, Edge antialiasing, and Dungeon GI (SDFGI) together for desktop GPUs, laptops, and handhelds (such as Steam Deck), automatically switching to **`Custom`** whenever individual settings are adjusted.

### Forest Moon & Dor Grestin HD Artwork
- **Dor Grestin Woodland Floor**: Replaced Dor Grestin’s outdoor floor (`floor011`) with seamless mossy woodland flooring matching the Forest Moon’s HD palette.
- **All 7 Forest Moon HD Dwarf NPCs**: Added height-matched HD sprites for all 7 Forest Moon dwarf NPCs across Dor Grestin and surrounding Forest Moon locations.

### Gameplay, Combat & Save/Load Polish
- **Level-Up Popup Fix & Settings Toggle**: Fixed edge cases where the Dusk Stone `LEVEL UP!` modal could be skipped after combat or exploration XP gains, and added an optional **`Settings → Gameplay → Level-up popup`** (`On` / `Off`) toggle.
- **Auto-Battle Round-1 Manual Order Preservation**: Enabling Auto-Battle (`U`) after already assigning manual Round-1 orders now preserves those orders instead of overwriting them.
- **Savegame Sorting (`Date` / `Name`) & European Dates**: Added a **`Sort: Date`** / **`Sort: Name`** toggle on Save/Load screens and standardized timestamps to European **`dd-MM-yyyy HH:mm`** format while keeping **Quicksave** and **Autosave** pinned at the top.
- **Eagle Dismount & Terrain Safety**: Dismount the Eagle (and other transports) using **`F`**, **`Space`**, or **Right-click**, backed by landing terrain checks that prevent dismounting onto water or impassable tiles.
- **Obstructed 3D Save Tile-Center Recovery**: Native 3D saves that place the party at an obstructed tile center now automatically recover onto open ground within that same tile (failing safely without moving the party if the entire tile is blocked).

---

## Download & Install

### Windows x64

1. Download **`Ambermoon-Godot-Remake-v0.5.0-win64.zip`** (`504.07 MiB`) below.
2. Extract the archive to any folder (it unpacks cleanly into `Ambermoon-Godot-Remake-v0.5.0/`).
3. Launch **`Ambermoon.exe`** (keep `data_Ambermoon_windows_x86_64` in the same folder — the .NET 8 runtime is self-contained).

### Linux `x86_64` (Beta)

1. Download **`Ambermoon-Godot-Remake-v0.5.0-linux-x86_64.tar.gz`** (`494.50 MiB`) below.
2. Extract and launch:
   ```bash
   tar -xzf Ambermoon-Godot-Remake-v0.5.0-linux-x86_64.tar.gz
   cd Ambermoon-Godot-Remake-v0.5.0-linux-x86_64
   ./play.sh
   ```
   (or `./Ambermoon.x86_64`; keep `data_Ambermoon_linuxbsd_x86_64/` beside the binary).
3. If needed, run `./play.sh --rendering-method gl_compatibility` (OpenGL fallback for older GPUs/VMs/WSL2; SDFGI requires Vulkan) or `./play.sh --display-driver x11` (XWayland fallback).

---

## Checksum Verification (`SHA-256`)

```text
2daffca25d6a3c9e2be99e2b6ac831de710d0c782391c175921e89c2848e1ba2  Ambermoon-Godot-Remake-v0.5.0-win64.zip
6f6f11bea17c322f28758a31ff0d109242f69411ea6eb5f1ad78bbc50cbf68d8  Ambermoon-Godot-Remake-v0.5.0-linux-x86_64.tar.gz
```

Verify in Windows PowerShell:

```powershell
Get-FileHash .\Ambermoon-Godot-Remake-v0.5.0-win64.zip -Algorithm SHA256
```

Verify on Linux:

```bash
sha256sum Ambermoon-Godot-Remake-v0.5.0-linux-x86_64.tar.gz
```

---

## Controls Quick-Card

| Keys / Controller | Action |
|---|---|
| `W A S D` / Arrows · `LS` / D-Pad | Walk & strafe (hold Left Mouse in 2D to steer seamlessly across overworld borders) |
| Mouse / `Q` & `E` · `RS` | Look / turn in first person (`X` hold / `C` toggle free mouse · or **Settings → Controls**) |
| `Shift` / `Caps Lock` · `L3` | Sprint / toggle sprint |
| `Space` / `Enter` / Right Mouse · `A` / `RB` | Interact, confirm (closed shops default to **Leave**), dismount Eagle, or toggle context menu |
| `Tab` / MMB · `LB` · `H` / `Num 1–9` | Centered radial action wheel · 9-block quick HUD |
| `1–6` · `Alt+1`–`Alt+6` · `LT` / `RT` | Select party member 1–6 · Open member 1–6 inventory directly |
| `I` · `X` · `R3` · `F8` | Inventory (`Sort`, double-click Use/Equip/Unequip, `X` sticky Pick/Drop, `R3` Quick double-click) · Party & formation |
| Right-click `-` / `+` | Jump to Min (`1`) or Max in Trade / Chest / Drop / Transfer pickers |
| `J` / `F7` (`Back`) · `M` (`Y`) · `G` | Quest journal · Local 3D automap or overworld World Map · Fast travel points |
| `R` · `T` · `F` | Camp (magic, scrolls, status icons & transfers) · Wait (1 hour) · Board / dismount (terrain-safe) |
| `F5` / `Ctrl+S` · `F9` | Dedicated Quicksave · Quickload (exploration, combat, & Game Over) |
| `U` · `B` / `P` / `V` · `F12` | Auto-Battle (preserves Round-1 manual orders) · HD/Classic/Scenery toggles · Screenshot |
| `Esc` / `F10` (`Start`) | Party menu (Save `Date`/`Name` sort, 2D/3D/Scenery/Portraits locks, **Info → Keyboard / Controller** & **Check for updates**), Settings (**Quality preset**, **Controller support**, **`Story / Normal / Hard`** difficulty, **Level-up popup**) |

---

## Credits & Licensing

- **Code**: GNU GPL v3.0 (`LICENSE`).
- **Original Ambermoon (1993)**: Thalion Software GmbH & the original Ambermoon team; original soundtrack by Matthias Steinwachs (SonicArranger).
- **Ambermoon Advanced 1.33 & Ambermoon.net**: Pyrdacor ([Ambermoon.net](https://github.com/Pyrdacor/Ambermoon.net), GPL-3.0) & A5Projects ([Ambermoon Immersive Edition](https://github.com/A5Projects/Ambermoon.net/tree/main)).
- **Engine & Runtime**: Godot Engine 4.7.2 .NET (MIT) and Microsoft .NET 8 Runtime (MIT). See `notices/CREDITS-AND-ASSETS.txt` inside the archive.

---

## Feedback & Bug Reports

Found a bug, visual glitch, Linux GPU/driver quirk, quest edge case, or save-import issue? Please open an issue at [github.com/A5Projects/Ambermoon-Godot-Remake/issues](https://github.com/A5Projects/Ambermoon-Godot-Remake/issues) with your platform (Windows / Linux distro & GPU), language (EN/DE), map/location, and steps to reproduce!
