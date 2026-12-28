param([switch]$Export,
      [switch]$PackageRelease,
      [string]$WindowsDirectory = (Join-Path $PSScriptRoot 'Windows'),
      [string]$ReleaseDirectory = (Join-Path $PSScriptRoot 'Release\Ambermoon'))
$ErrorActionPreference = 'Stop'
$workspace = Split-Path $PSScriptRoot
$project = Join-Path $PSScriptRoot 'game'
$outputDir = [IO.Path]::GetFullPath($WindowsDirectory)
$releaseDir = [IO.Path]::GetFullPath($ReleaseDirectory)
$sdk = Join-Path $workspace '.tools/dotnet'
$editorDir = Join-Path $workspace '.tools/godot-net/Godot_v4.7.2-stable_mono_win64'
$editor = Join-Path $editorDir 'Godot_v4.7.2-stable_mono_win64_console.exe'
$env:PATH = "$sdk;$env:PATH"
$env:DOTNET_ROOT = $sdk
$env:DOTNET_CLI_HOME = Join-Path $workspace '.tools/dotnet-home'
$env:DOTNET_NOLOGO = '1'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:NUGET_PACKAGES = Join-Path $workspace '.tools/dotnet-home/.nuget/packages'
$env:APPDATA = Join-Path $workspace '.tools/ambermoon-port-lighting/profile'
$env:LOCALAPPDATA = Join-Path $workspace '.tools/ambermoon-port-lighting/local'
$env:MSBUILDDISABLENODEREUSE = '1'
New-Item -ItemType Directory -Force $env:APPDATA,$env:LOCALAPPDATA | Out-Null

function Test-ExecutableUnlocked([string]$ExecutablePath) {
    if (Test-Path -LiteralPath $ExecutablePath) {
        # Check before Godot writes the managed files alongside the executable.
        $probe = [IO.File]::Open($ExecutablePath, 'Open', 'ReadWrite', 'None')
        $probe.Dispose()
    }
}

$prevExcludeChecks = $env:ExcludeChecks
Push-Location $project
try {
    $runDevBuild = (-not $PackageRelease) -or $Export
    $imported = $false

    if ($runDevBuild) {
        $env:ExcludeChecks = 'false'
        & (Join-Path $sdk 'dotnet.exe') build Ambermoon.csproj --nologo -m:1 -nodeReuse:false -p:ExcludeChecks=false
        if ($LASTEXITCODE) { exit $LASTEXITCODE }
        & $editor --headless --import --path $project
        if ($LASTEXITCODE) { exit $LASTEXITCODE }
        $imported = $true
        if ($Export) {
            New-Item -ItemType Directory -Force $outputDir | Out-Null
            $executable = Join-Path $outputDir 'Ambermoon.exe'
            Test-ExecutableUnlocked $executable
            & $editor --headless --path $project --export-release 'Windows Desktop' $executable
            if ($LASTEXITCODE) { exit $LASTEXITCODE }
            Copy-Item -Recurse -Force -LiteralPath (Join-Path $PSScriptRoot 'notices') -Destination $outputDir
        }
    }

    if ($PackageRelease) {
        if ($releaseDir.TrimEnd('\') -ieq $outputDir.TrimEnd('\')) {
            throw "ReleaseDirectory must not equal WindowsDirectory ('$outputDir') to keep local Saves and screenshots untouched."
        }
        $env:ExcludeChecks = 'true'
        & (Join-Path $sdk 'dotnet.exe') build Ambermoon.csproj -c Release --nologo -m:1 -nodeReuse:false -p:ExcludeChecks=true
        if ($LASTEXITCODE) { exit $LASTEXITCODE }
        if (-not $imported) {
            & $editor --headless --import --path $project
            if ($LASTEXITCODE) { exit $LASTEXITCODE }
            $imported = $true
        }

        New-Item -ItemType Directory -Force $releaseDir | Out-Null
        $releaseExe = Join-Path $releaseDir 'Ambermoon.exe'
        Test-ExecutableUnlocked $releaseExe

        # Refresh managed data and notices cleanly without touching any user Saves/ or screenshots/.
        foreach ($stale in @('data_Ambermoon_windows_x86_64', 'notices')) {
            $stalePath = Join-Path $releaseDir $stale
            if (Test-Path -LiteralPath $stalePath) { Remove-Item -Recurse -Force -LiteralPath $stalePath }
        }

        & $editor --headless --path $project --export-release 'Windows Desktop Release' $releaseExe
        if ($LASTEXITCODE) { exit $LASTEXITCODE }

        # Strip debug symbols and crash/diagnostic binaries from the clean release payload.
        $dataDir = Join-Path $releaseDir 'data_Ambermoon_windows_x86_64'
        if (Test-Path -LiteralPath $dataDir) {
            $stripPatterns = @(
                '*.pdb',
                'createdump.exe',
                'mscordaccore*.dll',
                'mscordbi.dll',
                'Microsoft.DiaSymReader.Native.amd64.dll'
            )
            foreach ($pat in $stripPatterns) {
                Get-ChildItem -Path $dataDir -Filter $pat -File -ErrorAction SilentlyContinue | Remove-Item -Force
            }
        }

        Copy-Item -Recurse -Force -LiteralPath (Join-Path $PSScriptRoot 'notices') -Destination $releaseDir

        $releaseReadme = @"
AMBERMOON GODOT REMAKE v0.4.0 (Beta) — Godot 4.7.2 .NET / Advanced 1.33 Campaign
================================================================================
https://github.com/A5Projects/Ambermoon-Godot-Remake

BETA NOTICE
-----------
This is very much a BETA version, although feature complete. Feel free to report
issues, bugs and ideas at:
  https://github.com/A5Projects/Ambermoon-Godot-Remake/issues
At least the first two will quickly be checked and addressed.

This is the next step from my previous, up-to-date Ambermoon Immersive Edition —
an extended version based on Ambermoon.net. It is not a beta version and is a
very good way to experience the game in a somewhat modernized way:
  https://github.com/A5Projects/Ambermoon.net/tree/main

HOW TO PLAY
-----------
Run Ambermoon.exe. Keep the adjacent data_Ambermoon_windows_x86_64 folder beside
the executable — it contains the managed game assembly and self-contained .NET 8
runtime.

On launch, choose English or Deutsch. Your selection is remembered automatically
and opens the floating title menu over the original Lyramion panorama, where you
can create your hero (name, gender, and 18 portraits with optional HD portraits)
or continue / load an existing journey.

KEY CONTROLS (all remappable in Esc -> Settings -> Keybindings)
---------------------------------------------------------------
  WASD / Arrows      Walk / strafe (hold left mouse in 2D to steer seamlessly
                     across overworld map borders)
  Mouse / Q & E      Look / turn in first person
  Shift / CapsLock   Sprint / toggle sprint
  Space / Enter      Interact, talk, open chest/door, or confirm (closed shop
                     dialogs default to Leave on Enter so time is not skipped)
  Right Mouse        Context menu for nearby interactions
  X (hold) / C       Free mouse cursor in first-person views (or switch anytime
                     in Esc -> Settings -> Controls -> First-person mouse)
  Tab / Middle Mouse Centered action wheel (radial quick menu)
  H / Num 1-9        Toggle / use bottom-right 9-block quick action HUD
  1 - 6              Select party member 1-6 portrait
  Alt+1 - Alt+6      Open party member 1-6 inventory directly
  I / F8             Inventory & character sheet (with Sort stack combiner and
                     double-click to Use/Equip) / Party & formation
  Right-click - / +  Jump straight to Min (1) or Max in Trade / Chest / Drop /
                     Gold & Ration quantity pickers
  J (or F7)          Quest journal
  M / G              Local automap in 3D towns & dungeons, or painted Lyramion
                     World Map on the overworld (when carried) / Fast travel
  R / T              Camp (magic, scrolls, portrait status icons, and item
                     transfers always available) / Wait (1 hour)
  F                  Board or dismount transport
  F5 / Ctrl+S        Quicksave (dedicated top-pinned Quicksave slot)
  F9                 Quickload (works in exploration, combat, and Game Over)
  U                  Toggle Auto-Battle in combat (skips 2D spell/death FX)
  F10 / Esc          Party menu, Save/Load, Settings, or Close
  F12                Save screenshot to screenshots/

GRAPHICS, COMBAT & GAMEPLAY OPTIONS
-----------------------------------
  B                  Toggle Redrawn HD artwork vs Classic artwork in place
  P                  Switch Classic mode between Classic 2x and Original pixels
  V                  Toggle 3D scenery sprites between New 2D and Classic 2D
  Escape menu locks  Toggle and lock 2D, 3D, Scenery, and Portraits independently
  Settings -> Controls -> First-person mouse:
                     Toggle directly between Mouse look (3D) and Free cursor
                     (click mode) anytime.
  Settings -> Display -> Dungeon GI:
                     High (SDFGI) enables dynamic dungeon bounce lighting (default);
                     Standard uses lighter clustered firelight for mid-range GPUs.
  Settings -> Gameplay -> Combat speed:
                     Choose Slow / Normal / Fast / Very fast manual combat pacing
                     (with original 1993 2D spell & monster death flame animations).
  Settings -> Gameplay -> Combat difficulty:
                     Choose Story / Normal / Hard (with live summary): scales
                     enemy strength, physical miss rates, canonical 40-item
                     equipment breakage (0% / 1/4 / 1/2 classic), spell & scroll
                     fail chances, and carry limits (2.0 / 1.0 / 0.5 kg/STR).
  Settings -> Gameplay -> Autosave:
                     Configure automatic exploration saves (Off / 10 / 20 / 30 min;
                     default 10 min).
  Title Screen / Esc -> Info -> Check for updates:
                     Optional manual check against GitHub Releases (never connects
                     automatically in the background).

DEVELOPER TOOLS & CONSOLE (OPT-IN)
----------------------------------
Developer tools are OFF by default for a clean playthrough. Enable them anytime
in Esc -> Settings -> Gameplay -> Developer tools (or launch with -- --dev) to
unlock the Escape-menu Dev panel (including Town / Landmark shortcuts) and keys:
  F11                Two-column clickable Exploration / Battle console with live
                     active indicators (godmode, notired, noencounters, noclip,
                     fly, heal, cure, gold, food, light, clairvoyance, explore...)
  Ctrl+M             Teleport atlas (all 479 maps)

PORTABLE SAVES & AMBERMOON.NET COMPATIBILITY
--------------------------------------------
Saves are stored in native Ambermoon.net Advanced 1.33 format beside Ambermoon.exe:
  Saves/advanced_english/Save.XX
  Saves/advanced_german/Save.XX
Manual saves use Save.01-Save.28; dedicated Quicksave (Save.29) and Autosave
(Save.30) are pinned at the top of every Save/Load list without overwriting
manual slots, and remain 100% readable in Ambermoon.net.
If the game folder is read-only (e.g. Program Files), saves and screenshots
automatically fall back to %APPDATA%\Ambermoon Godot Port\.

Use Esc -> Load -> Browse... (or Esc -> Save -> Other save folders...) to import
or export journeys directly with Ambermoon.net (Advanced 1.33).

CREDITS & LICENSES
------------------
See notices/CREDITS-AND-ASSETS.txt and the license files inside notices/ for
full attributions (Thalion Software, Matthias Steinwachs, Pyrdacor/Ambermoon.net,
A5Projects Immersive Edition, Godot Engine 4.7.2, and .NET 8).
"@
        $utf8NoBom = New-Object System.Text.UTF8Encoding($false)
        [IO.File]::WriteAllText((Join-Path $releaseDir 'README.txt'), $releaseReadme, $utf8NoBom)
    }
} finally {
    if ($null -eq $prevExcludeChecks) {
        Remove-Item Env:ExcludeChecks -ErrorAction SilentlyContinue
    } else {
        $env:ExcludeChecks = $prevExcludeChecks
    }
    Pop-Location
}
