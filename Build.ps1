param([switch]$Export,
      [switch]$PackageRelease,
      [switch]$ExportLinux,
      [switch]$PackageLinuxRelease,
      [string]$WindowsDirectory = (Join-Path $PSScriptRoot 'Windows'),
      [string]$ReleaseDirectory = (Join-Path $PSScriptRoot 'Release\Ambermoon'),
      [string]$LinuxDirectory = (Join-Path $PSScriptRoot 'Linux'),
      [string]$LinuxReleaseDirectory = (Join-Path $PSScriptRoot 'Release\Ambermoon-Linux'),
      [string]$LinuxArchivePath = '')
$ErrorActionPreference = 'Stop'
$workspace = Split-Path $PSScriptRoot
$project = Join-Path $PSScriptRoot 'game'
$outputDir = [IO.Path]::GetFullPath($WindowsDirectory)
$releaseDir = [IO.Path]::GetFullPath($ReleaseDirectory)
$linuxDir = [IO.Path]::GetFullPath($LinuxDirectory)
$linuxReleaseDir = [IO.Path]::GetFullPath($LinuxReleaseDirectory)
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

function Assert-LinuxExportValid([string]$BinaryPath) {
    if (-not (Test-Path -LiteralPath $BinaryPath)) {
        throw "Linux export binary not found at '$BinaryPath'."
    }
    $header = New-Object byte[] 4
    $fs = [IO.File]::OpenRead($BinaryPath)
    try {
        $read = $fs.Read($header, 0, 4)
    } finally {
        $fs.Dispose()
    }
    if ($read -lt 4 -or $header[0] -ne 0x7F -or $header[1] -ne 0x45 -or $header[2] -ne 0x4C -or $header[3] -ne 0x46) {
        throw "Linux export binary '$BinaryPath' does not have a valid ELF header."
    }
    $parent = Split-Path -Parent $BinaryPath
    $dataDir = Join-Path $parent 'data_Ambermoon_linuxbsd_x86_64'
    if (-not (Test-Path -LiteralPath $dataDir)) {
        throw "Linux managed runtime folder not found at '$dataDir'."
    }
    foreach ($required in @('Ambermoon.dll', 'libcoreclr.so', 'libhostfxr.so', 'libhostpolicy.so')) {
        $reqPath = Join-Path $dataDir $required
        if (-not (Test-Path -LiteralPath $reqPath)) {
            throw "Required Linux runtime file '$required' is missing from '$dataDir'."
        }
    }
}

function Pack-LinuxTarGz([string]$SourceDir, [string]$ArchivePath) {
    $fullArchive = [IO.Path]::GetFullPath($ArchivePath)
    $archiveParent = Split-Path -Parent $fullArchive
    if ($archiveParent) { New-Item -ItemType Directory -Force $archiveParent | Out-Null }
    $fileName = Split-Path -Leaf $fullArchive
    $rootName = $fileName -replace '\.(tar\.gz|tgz)$', ''
    if ([string]::IsNullOrWhiteSpace($rootName)) { $rootName = 'Ambermoon-Godot-Remake-linux-x86_64' }
    $pyCode = @'
import os, sys, tarfile

src_dir = os.path.abspath(sys.argv[1])
archive_path = os.path.abspath(sys.argv[2])
root_name = sys.argv[3]
skip_top = {'saves', 'screenshots'}

with tarfile.open(archive_path, 'w:gz', compresslevel=9) as tf:
    root_info = tarfile.TarInfo(name=root_name)
    root_info.type = tarfile.DIRTYPE
    root_info.mode = 0o755
    root_info.uid = 0
    root_info.gid = 0
    root_info.uname = ''
    root_info.gname = ''
    tf.addfile(root_info)

    for dirpath, dirnames, filenames in os.walk(src_dir):
        rel_dir = os.path.relpath(dirpath, src_dir)
        if rel_dir == '.':
            dirnames[:] = sorted(d for d in dirnames if d.lower() not in skip_top)
        else:
            dirnames.sort()
        filenames.sort()

        for d in dirnames:
            full = os.path.join(dirpath, d)
            rel = os.path.relpath(full, src_dir).replace('\\', '/')
            ti = tf.gettarinfo(full, arcname=f'{root_name}/{rel}')
            ti.mode = 0o755
            ti.uid = 0
            ti.gid = 0
            ti.uname = ''
            ti.gname = ''
            tf.addfile(ti)

        for f in filenames:
            full = os.path.join(dirpath, f)
            if os.path.abspath(full) == archive_path:
                continue
            if rel_dir == '.' and f.lower().endswith(('.tar.gz', '.tgz')):
                continue
            rel = os.path.relpath(full, src_dir).replace('\\', '/')
            ti = tf.gettarinfo(full, arcname=f'{root_name}/{rel}')
            ti.mode = 0o755 if (rel in ('Ambermoon.x86_64', 'play.sh')) else 0o644
            ti.uid = 0
            ti.gid = 0
            ti.uname = ''
            ti.gname = ''
            with open(full, 'rb') as fp:
                tf.addfile(ti, fp)
'@
    & python -c $pyCode $SourceDir $fullArchive $rootName
    if ($LASTEXITCODE) { throw "Failed to pack Linux .tar.gz archive at '$fullArchive'." }
}

$prevExcludeChecks = $env:ExcludeChecks
Push-Location $project
try {
    $anyAction = $Export -or $PackageRelease -or $ExportLinux -or $PackageLinuxRelease
    $runDevBuild = (-not $anyAction) -or $Export -or $ExportLinux
    $imported = $false
    $builtRelease = $false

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
        if ($ExportLinux) {
            New-Item -ItemType Directory -Force $linuxDir | Out-Null
            $linuxBin = Join-Path $linuxDir 'Ambermoon.x86_64'
            Test-ExecutableUnlocked $linuxBin
            foreach ($stale in @('data_Ambermoon_linuxbsd_x86_64', 'notices')) {
                $stalePath = Join-Path $linuxDir $stale
                if (Test-Path -LiteralPath $stalePath) { Remove-Item -Recurse -Force -LiteralPath $stalePath }
            }
            & $editor --headless --path $project --export-release 'Linux' $linuxBin
            if ($LASTEXITCODE) { exit $LASTEXITCODE }
            Copy-Item -Recurse -Force -LiteralPath (Join-Path $PSScriptRoot 'notices') -Destination $linuxDir
            Assert-LinuxExportValid $linuxBin
        }
    }

    if ($PackageRelease) {
        if ($releaseDir.TrimEnd('\') -ieq $outputDir.TrimEnd('\')) {
            throw "ReleaseDirectory must not equal WindowsDirectory ('$outputDir') to keep local Saves and screenshots untouched."
        }
        $env:ExcludeChecks = 'true'
        & (Join-Path $sdk 'dotnet.exe') build Ambermoon.csproj -c Release --nologo -m:1 -nodeReuse:false -p:ExcludeChecks=true
        if ($LASTEXITCODE) { exit $LASTEXITCODE }
        $builtRelease = $true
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

        $releaseReadme = @'
AMBERMOON GODOT REMAKE v0.5.0 (Beta) — Godot 4.7.2 .NET / Advanced 1.33 Campaign
================================================================================
https://github.com/A5Projects/Ambermoon-Godot-Remake
(Deutsche Anleitung weiter unten / German guide below)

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
  Space / Enter      Interact, talk, open chest/door, confirm, or dismount Eagle
                     (closed shops default to Leave on Enter so time is not skipped)
  Right Mouse        Context menu for nearby interactions (or dismount Eagle)
  X (hold) / C       Free mouse cursor in first-person views (or switch anytime
                     in Esc -> Settings -> Controls -> First-person mouse)
  Tab / Middle Mouse Centered action wheel (radial quick menu)
  H / Num 1-9        Toggle / use bottom-right 9-block quick action HUD
  1 - 6              Select party member 1-6 portrait
  Alt+1 - Alt+6      Open party member 1-6 inventory directly
  I / F8             Inventory & character sheet (Sort stack combiner; double-click
                     to Use/Equip pack items or Unequip worn gear) / Party & formation
  Quick double-click Remappable under Settings -> Keybindings (default R3 on
                     controller; unbound on keyboard/mouse by default)
  Right-click - / +  Jump straight to Min (1) or Max in Trade / Chest / Drop /
                     Gold & Ration quantity pickers
  J (or F7)          Quest journal
  M / G              Local automap in 3D towns & dungeons, or painted Lyramion
                     World Map on the overworld (when carried) / Fast travel
  R / T              Camp (magic, scrolls, portrait status icons, and item
                     transfers always available) / Wait (1 hour)
  F                  Board or dismount transport (including Eagle, with safe
                     landing terrain checks)
  F5 / Ctrl+S        Quicksave (dedicated top-pinned Quicksave slot)
  F9                 Quickload (works in exploration, combat, and Game Over)
  U                  Toggle Auto-Battle in combat (preserves Round-1 manual orders;
                     skips 2D spell/death FX for speed)
  F10 / Esc          Party menu, Save/Load, Settings, Info, or Close
  F12                Save screenshot to screenshots/

CONTROLLER / GAMEPAD SUPPORT
----------------------------
Full hybrid controller support works seamlessly alongside keyboard & mouse (open
Esc -> Info -> Controller for the full visual Xbox layout diagram):
  Left Stick / D-Pad Walk / strafe in exploration; move steel-dagger cursor in menus
                     (L3 toggles sprint; hold LT for fine precision cursor)
  Right Stick / R3   3D look / 2D zoom / scroll lists · Quick double-click (R3)
  LB (hold) / RB     Centered Action Wheel / Toggle in-world context menu
                     (LB / RB also cycle tabs inside menus)
  A / B              Interact / Select · Cancel / Back
  X / Y              Inventory & sticky Pick/Drop (with FULL badges) · Map / Right-click
  Start / Back       Party menu / Close · Quest journal
  LT / RT            Switch active party member

To completely disable all controller input (blocking even UI navigation to prevent
stick drift or interference from plugged-in devices), toggle:
  Esc -> Settings -> Controls -> Controller support -> Off

GRAPHICS, COMBAT & GAMEPLAY OPTIONS
-----------------------------------
  B                  Toggle Redrawn HD artwork vs Classic artwork in place
  P                  Switch Classic mode between Classic 2x and Original pixels
  V                  Toggle 3D scenery sprites between New 2D and Classic 2D
  Escape menu locks  Toggle and lock 2D, 3D, Scenery, and Portraits independently
  Settings -> Display -> Quality preset:
                     Quickly switch between Low, Medium, High, or Custom to scale
                     3D resolution, Edge antialiasing, and Dungeon GI (SDFGI).
  Settings -> Controls -> First-person mouse:
                     Toggle directly between Mouse look (3D) and Free cursor
                     (click mode) anytime.
  Settings -> Gameplay -> Combat speed:
                     Choose Slow / Normal / Fast / Very fast manual combat pacing
                     (with original 1993 2D spell & monster death flame animations).
  Settings -> Gameplay -> Combat difficulty:
                     Choose Story / Normal / Hard (with live summary): scales
                     enemy strength, physical miss rates, canonical 40-item
                     equipment breakage (0% / 1/4 / 1/2 classic), spell & scroll
                     fail chances, and carry limits (2.0 / 1.0 / 0.5 kg/STR).
  Settings -> Gameplay -> Level-up popup:
                     Show or hide the celebratory Dusk Stone Level-Up window after
                     gaining a level (enabled by default).
  Settings -> Gameplay -> Autosave:
                     Configure automatic exploration saves (Off / 10 / 20 / 30 min;
                     default 10 min).
  Save / Load list:  Sort manual slots by newest Date or Name (European dd-MM-yyyy
                     HH:mm timestamps), with Quicksave and Autosave pinned on top.
  Forest Moon HD:    Includes seamless mossy woodland flooring in Dor Grestin and
                     height-matched HD sprites for all 7 Forest Moon dwarf NPCs.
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
When a native 3D save places the party on an obstructed tile center, the remake
automatically recovers onto open ground within that same tile (or fails safely
without moving the party if the entire tile is blocked).
If the game folder is read-only (e.g. Program Files), saves and screenshots
automatically fall back to %APPDATA%\Ambermoon Godot Port\.

Use Esc -> Load -> Browse... (or Esc -> Save -> Other save folders...) to import
or export journeys directly with Ambermoon.net (Advanced 1.33).

CREDITS & LICENSES
------------------
See notices/CREDITS-AND-ASSETS.txt and the license files inside notices/ for
full attributions (Thalion Software, Matthias Steinwachs, Pyrdacor/Ambermoon.net,
A5Projects Immersive Edition, Godot Engine 4.7.2, and .NET 8).

================================================================================

DEUTSCHE ANLEITUNG
==================
AMBERMOON GODOT REMAKE v0.5.0 (Beta) — Godot 4.7.2 .NET / Advanced 1.33 Kampagne
https://github.com/A5Projects/Ambermoon-Godot-Remake

BETA-HINWEIS
------------
Dies ist noch ausdrücklich eine BETA-Version, auch wenn das Spiel inhaltlich
vollständig ist. Fehler, Bugs und Ideen können gerne gemeldet werden unter:
  https://github.com/A5Projects/Ambermoon-Godot-Remake/issues
Zumindest Fehler und Bugs werden zügig geprüft und behoben.

Dies ist die Weiterentwicklung meiner vorherigen, aktuellen Ambermoon Immersive
Edition — einer erweiterten Fassung auf Basis von Ambermoon.net. Jene ist keine
Beta-Version und ein sehr guter Weg, das Spiel etwas modernisiert zu erleben:
  https://github.com/A5Projects/Ambermoon.net/tree/main

SPIELSTART
----------
Starte Ambermoon.exe. Behalte den Ordner data_Ambermoon_windows_x86_64 direkt
neben der Anwendung — er enthält das Spiel sowie die eigenständige .NET-8-Laufzeit.

Wähle beim Start Englisch oder Deutsch. Deine Auswahl wird automatisch gespeichert
und öffnet das Titelmenü über dem originalen Lyramion-Panorama. Dort kannst du
deinen Helden erstellen (Name, Geschlecht und 18 Porträts inkl. optionaler
HD-Porträts) oder eine bestehende Reise fortsetzen bzw. laden.

WICHTIGE STEUERUNG (frei belegbar unter Esc -> Einstellungen -> Tastenbelegung)
-------------------------------------------------------------------------------
  WASD / Pfeiltasten Gehen / seitlich bewegen (in 2D linke Maustaste halten, um
                     nahtlos über Weltkartengrenzen zu steuern)
  Maus / Q & E       Umsehen / Drehen in der Ego-Perspektive
  Shift / Feststell  Sprinten / Sprint umschalten
  Leertaste / Enter  Interagieren, reden, Truhe/Tür öffnen, bestätigen oder vom
                     Adler absteigen (geschlossene Läden wählen standardmäßig
                     „Verlassen“, damit keine Zeit versehentlich vorgespult wird)
  Rechte Maustaste   Kontextmenü für nahe Interaktionen (oder Adler absteigen)
  X (halten) / C     Freier Mauszeiger in 3D-Ansichten (oder jederzeit unter
                     Esc -> Einstellungen -> Steuerung -> Maus in 3D-Ansicht)
  Tab / Mittl. Maus  Zentriertes Aktionsrad (Schnellmenü)
  H / Num 1-9        9-Felder-Schnellleiste unten rechts ein-/ausblenden & nutzen
  1 - 6              Gruppenmitglied 1-6 auswählen
  Alt+1 - Alt+6      Inventar von Gruppenmitglied 1-6 direkt öffnen
  I / F8             Inventar & Charakterbogen (Sortieren fasst Stapel zusammen;
                     Doppelklick benutzt/rüstet aus oder legt getragene Ausrüstung
                     ab) / Gruppe & Formation
  Schnellaktion      Frei belegbarer Doppelklick unter Einstellungen -> Tastenbelegung
                     (Standard: R3 am Controller; Tastatur/Maus standardmäßig leer)
  Rechtsklick - / +  Direkt zu Min (1) oder Max in Handel / Truhe / Ablegen /
                     Gold- & Rations-Auswahl springen
  J (oder F7)        Quest-Tagebuch
  M / G              Lokale 3D-Karte in Städten & Dungeons bzw. gemalte Lyramion-
                     Weltkarte auf der Oberwelt (wenn im Gepäck) / Schnellreise
  R / T              Rast (Zauber, Schriftrollen, Status-Symbole & Gegenstands-
                     tausch immer verfügbar) / Warten (1 Stunde)
  F                  Transportmittel besteigen oder verlassen (inkl. Adler mit
                     sicherer Landeplatz-Prüfung)
  F5 / Strg+S        Schnellspeichern (oben angehefteter Quicksave-Platz)
  F9                 Schnellladen (in Erkundung, Kampf und bei Game Over)
  U                  Auto-Kampf umschalten (behält manuelle Befehle aus Runde 1
                     bei; überspringt 2D-Zauber-/Todes-Effekte für hohes Tempo)
  F10 / Esc          Gruppenmenü, Speichern/Laden, Einstellungen, Info / Schließen
  F12                Screenshot im Ordner screenshots/ speichern

CONTROLLER- / GAMEPAD-UNTERSTÜTZUNG
-----------------------------------
Hybride Controller-Steuerung arbeitet nahtlos neben Maus & Tastatur (eine
vollständige visuelle Xbox-Übersicht findest du unter Esc -> Info -> Controller):
  Linker Stick/Steuerkreuz Gehen / seitlich bewegen; Dolch-Mauszeiger in Menüs
                     (L3 schaltet Sprint um; LT halten für Präzisions-Zeiger)
  Rechter Stick / R3 3D-Umsehen / 2D-Zoom / Listen scrollen · Doppelklick (R3)
  LB (halten) / RB   Zentriertes Aktionsrad / Kontextmenü umschalten
                     (LB / RB wechseln in Menüs auch zwischen Reitern)
  A / B              Interagieren / Auswählen · Abbrechen / Zurück
  X / Y              Inventar & Nehmen/Ablegen (mit VOLL-Hinweisen) · Karte / Rechtsklick
  Start / Back       Gruppenmenü / Schließen · Quest-Tagebuch
  LT / RT            Aktives Gruppenmitglied wechseln

Um sämtliche Controller-Eingaben vollständig abzuschalten (inkl. Menüsteuerung,
um Stick-Drift oder Störungen durch angeschlossene Geräte auszuschließen):
  Esc -> Einstellungen -> Steuerung -> Controller-Unterstützung -> Aus

GRAFIK-, KAMPF- & SPIELOPTIONEN
-------------------------------
  B                  HD-Grafik und Klassik-Grafik direkt im Spiel umschalten
  P                  Klassik-Modus zwischen Classic 2x und Original-Pixeln wechseln
  V                  3D-Szenerie-Sprites zwischen Neu 2D und Klassik 2D wechseln
  Esc-Menü-Sperren   2D, 3D, Szenerie und Porträts unabhängig mischen & sperren
  Einstellungen -> Anzeige -> Grafikqualität:
                     Schnellwahl zwischen Niedrig, Mittel, Hoch oder
                     Benutzerdefiniert für 3D-Auflösung, Kantenglättung & Dungeon-GI.
  Einstellungen -> Steuerung -> Maus in 3D-Ansicht:
                     Jederzeit direkt zwischen Mausblick (3D) und freiem
                     Mauszeiger (Klickmodus) umschalten.
  Einstellungen -> Spiel -> Kampfgeschwindigkeit:
                     Langsam / Normal / Schnell / Sehr schnell für den manuellen
                     Kampf (inkl. originaler 1993er 2D-Zauber- & Todesflammen).
  Einstellungen -> Spiel -> Schwierigkeitsgrad:
                     Story / Normal / Schwer (mit Live-Zusammenfassung): skaliert
                     Gegnerstärke, Trefferchancen, kanonischen Waffen-/Rüstungs-
                     bruch (0% / 1/4 / 1/2 Klassik), Zauber-/Lernchancen und
                     Traglast (2,0 / 1,0 / 0,5 kg/STR).
  Einstellungen -> Spiel -> Stufenaufstieg-Fenster:
                     Feierliches Stufenaufstieg-Fenster bei Level-Up ein- oder
                     ausblenden (standardmäßig aktiv).
  Einstellungen -> Spiel -> Autospeichern:
                     Automatisches Speichern beim Erkunden (Aus / 10 / 20 / 30 Min.;
                     Standard: 10 Min.).
  Speichern / Laden: Sortierung nach neuestem Datum oder Name (europäisches
                     Format TT-MM-JJJJ HH:MM), mit angeheftetem Schnell- & Autosave.
  Waldmond-HD:       Enthält nahtlosen Waldboden in Dor Grestin sowie passende
                     HD-Sprites für alle 7 Waldmond-Zwergen-NSCs.
  Titelbild / Esc -> Info -> Nach Updates suchen:
                     Optionale manuelle Prüfung auf GitHub Releases (niemals
                     automatisch im Hintergrund).

ENTWICKLERWERKZEUGE & KONSOLE (OPTIONAL)
----------------------------------------
Entwicklerwerkzeuge sind für ein unverfälschtes Spiel standardmäßig AUS. Aktiviere
sie jederzeit unter Esc -> Einstellungen -> Spiel -> Entwicklerwerkzeuge (oder per
Startparameter -- --dev) für das Dev-Menü (Stadt-/Ort-Schnellwahl) und Tasten:
  F11                Zweispaltige, anklickbare Erkundungs-/Kampf-Konsole mit
                     Aktiv-Markierungen (godmode, notired, noencounters, noclip,
                     fly, heal, cure, gold, food, light, clairvoyance, explore ...)
  Strg+M             Teleport-Atlas (alle 479 Karten)

PORTABLE SPIELSTÄNDE & AMBERMOON.NET-KOMPATIBILITÄT
---------------------------------------------------
Spielstände liegen im nativen Ambermoon.net-Advanced-1.33-Format neben Ambermoon.exe:
  Saves/advanced_english/Save.XX
  Saves/advanced_german/Save.XX
Manuelle Spielstände nutzen Save.01-Save.28; Schnellspeicherung (Save.29) und
Autospeicherung (Save.30) stehen immer ganz oben in jeder Liste, überschreiben
keine manuellen Plätze und bleiben 100 % lesbar in Ambermoon.net.
Liegt ein nativer 3D-Spielstand auf einem blockierten Feldzentrum, sucht das Remake
automatisch freien Boden auf demselben Feld (ist das gesamte Feld blockiert, bricht
der Ladevorgang sicher ab, ohne die Gruppe zu versetzen).
In schreibgeschützten Ordnern (z. B. Programme) weichen Spielstände und Screenshots
automatisch auf %APPDATA%\Ambermoon Godot Port\ aus.

Über Esc -> Laden -> Durchsuchen ... (bzw. Esc -> Speichern -> Andere Speicherordner ...)
lassen sich Spielstände direkt mit Ambermoon.net (Advanced 1.33) austauschen.

CREDITS & LIZENZEN
------------------
Vollständige Angaben und Lizenztexte findest du in notices/CREDITS-AND-ASSETS.txt
sowie im Ordner notices/ (Thalion Software, Matthias Steinwachs, Pyrdacor/
Ambermoon.net, A5Projects Immersive Edition, Godot Engine 4.7.2 und .NET 8).
'@
        $utf8NoBom = New-Object System.Text.UTF8Encoding($false)
        [IO.File]::WriteAllText((Join-Path $releaseDir 'README.txt'), $releaseReadme, $utf8NoBom)
    }

    if ($PackageLinuxRelease) {
        if ($linuxReleaseDir.TrimEnd('\') -ieq $linuxDir.TrimEnd('\')) {
            throw "LinuxReleaseDirectory must not equal LinuxDirectory ('$linuxDir') to keep local dev files untouched."
        }
        $env:ExcludeChecks = 'true'
        if (-not $builtRelease) {
            & (Join-Path $sdk 'dotnet.exe') build Ambermoon.csproj -c Release --nologo -m:1 -nodeReuse:false -p:ExcludeChecks=true
            if ($LASTEXITCODE) { exit $LASTEXITCODE }
            $builtRelease = $true
        }
        if (-not $imported) {
            & $editor --headless --import --path $project
            if ($LASTEXITCODE) { exit $LASTEXITCODE }
            $imported = $true
        }

        New-Item -ItemType Directory -Force $linuxReleaseDir | Out-Null
        $linuxReleaseBin = Join-Path $linuxReleaseDir 'Ambermoon.x86_64'
        Test-ExecutableUnlocked $linuxReleaseBin

        # Refresh managed data and notices cleanly without touching any user Saves/ or screenshots/.
        foreach ($stale in @('data_Ambermoon_linuxbsd_x86_64', 'data_Ambermoon_linux_x86_64', 'notices')) {
            $stalePath = Join-Path $linuxReleaseDir $stale
            if (Test-Path -LiteralPath $stalePath) { Remove-Item -Recurse -Force -LiteralPath $stalePath }
        }

        & $editor --headless --path $project --export-release 'Linux Release' $linuxReleaseBin
        if ($LASTEXITCODE) { exit $LASTEXITCODE }
        Assert-LinuxExportValid $linuxReleaseBin

        # Strip debug symbols and crash/diagnostic binaries while preserving all required .NET 8 runtime .so files.
        $linuxDataDir = Join-Path $linuxReleaseDir 'data_Ambermoon_linuxbsd_x86_64'
        if (Test-Path -LiteralPath $linuxDataDir) {
            $linuxStripPatterns = @(
                '*.pdb',
                '*.dbg',
                'createdump',
                'libmscordaccore.so',
                'libmscordbi.so'
            )
            foreach ($pat in $linuxStripPatterns) {
                Get-ChildItem -Path $linuxDataDir -Filter $pat -File -ErrorAction SilentlyContinue | Remove-Item -Force
            }
        }

        Copy-Item -Recurse -Force -LiteralPath (Join-Path $PSScriptRoot 'notices') -Destination $linuxReleaseDir

        $utf8NoBom = New-Object System.Text.UTF8Encoding($false)

        $playSh = @'
#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
exec ./Ambermoon.x86_64 "$@"
'@
        $playSh = ($playSh -replace "`r`n", "`n").TrimEnd("`n") + "`n"
        [IO.File]::WriteAllText((Join-Path $linuxReleaseDir 'play.sh'), $playSh, $utf8NoBom)

        $linuxReadme = @'
AMBERMOON GODOT REMAKE v0.5.0 (Beta) — Linux x86_64 / Godot 4.7.2 .NET
======================================================================
https://github.com/A5Projects/Ambermoon-Godot-Remake
(Deutsche Anleitung weiter unten / German guide below)

LINUX BETA NOTICE
-----------------
This is the first Linux x86_64 Beta release of Ambermoon Godot Remake (running the
complete Ambermoon.net Advanced 1.33 campaign in English and German). Feel free to
report issues, bugs, GPU/driver feedback, and ideas at:
  https://github.com/A5Projects/Ambermoon-Godot-Remake/issues

Validation note: All 14/14 automated gameplay, combat, controller, and save/load
verification suites plus a WSLg graphical rendering check were verified on Ubuntu
26.04 Linux (ext4), with limited native desktop GPU testing so far.

This is the next step from my previous, up-to-date Ambermoon Immersive Edition —
an extended version based on Ambermoon.net. It is not a beta version and is a very
good way to experience the game in a somewhat modernized way:
  https://github.com/A5Projects/Ambermoon.net/tree/main

QUICK START
-----------
1. Extract the full archive:
     tar -xzf Ambermoon-Godot-Remake-v0.5.0-linux-x86_64.tar.gz
     cd Ambermoon-Godot-Remake-v0.5.0-linux-x86_64
2. Launch via the included wrapper script or directly:
     ./play.sh
   (or ./Ambermoon.x86_64)

Keep the adjacent data_Ambermoon_linuxbsd_x86_64/ folder beside Ambermoon.x86_64 —
it contains the managed game assembly and self-contained .NET 8 Linux runtime.
If your extractor did not preserve POSIX execute permissions, run:
  chmod +x play.sh Ambermoon.x86_64

LINUX REQUIREMENTS & TROUBLESHOOTING
------------------------------------
- Graphics (Vulkan Forward+ default + OpenGL fallback):
  The default Forward+ renderer uses Vulkan (Mesa RADV/ANV or proprietary NVIDIA
  Vulkan drivers). On older GPUs, VMs, or WSL2 without Vulkan acceleration, launch
  with Godot's OpenGL Compatibility renderer:
    ./play.sh --rendering-method gl_compatibility
  (Note: advanced SDFGI dungeon global illumination requires Vulkan.)
- Display servers (Wayland & X11):
  Works on native Wayland and X11. If a Wayland compositor restricts 3D pointer
  capture or radial-wheel centering, run through XWayland instead:
    ./play.sh --display-driver x11
- Minimal distros / WSL system libraries:
  Desktop distributions such as Ubuntu Desktop, Fedora, Arch, and SteamOS ship all
  required libraries by default. On minimal installs or WSL, .NET 8 requires libicu
  (e.g. Debian/Ubuntu: sudo apt install libicu-dev), and if audio is silent, ensure
  PulseAudio/PipeWire or ALSA client libraries are installed (e.g. libpulse0 or
  libasound2t64).
- Steam Deck / Handheld tip:
  Add play.sh as a non-Steam game if desired. Set Esc -> Settings -> Display ->
  Quality preset -> Medium or Low for smooth handheld performance. Full hybrid
  gamepad controls work out of the box (and can be completely disabled under
  Esc -> Settings -> Controls -> Controller support -> Off).

DISPLAY, GRAPHICS & GAMEPLAY OPTIONS
------------------------------------
  B                  Toggle Redrawn HD artwork vs Classic artwork in place
  P                  Switch Classic mode between Classic 2x and Original pixels
  V                  Toggle 3D scenery sprites between New 2D and Classic 2D
  Escape menu locks  Toggle and lock 2D, 3D, Scenery, and Portraits independently
  Settings -> Display -> Quality preset:
                     Switch between Low, Medium, High, or Custom to tune 3D
                     resolution, Edge antialiasing, and Dungeon GI (SDFGI).
  Settings -> Controls -> First-person mouse:
                     Switch between Mouse look (3D) and Free cursor (click mode).
  Settings -> Gameplay:
                     Configure Combat speed (Slow / Normal / Fast / Very fast),
                     Combat difficulty (Story / Normal / Hard with live summary),
                     Level-up popup (On / Off), and Autosave (Off / 10 / 20 / 30 min).
  Save / Load list:  Sort manual slots by newest Date or Name (European dd-MM-yyyy
                     HH:mm timestamps), with Quicksave and Autosave pinned on top.
  Forest Moon HD:    Includes seamless mossy woodland flooring in Dor Grestin and
                     height-matched HD sprites for all 7 Forest Moon dwarf NPCs.
  Title Screen / Esc -> Info -> Check for updates:
                     Optional manual check against GitHub Releases (never connects
                     automatically in the background).

CONTROLS & CONTROLLER SUPPORT
-----------------------------
Keyboard & mouse controls are fully remappable under Esc -> Settings -> Keybindings
(see Esc -> Info -> Keyboard / Controller for full visual reference charts):
  WASD / Arrows      Walk / strafe (hold left mouse in 2D to steer across borders)
  Mouse / Q & E      Look / turn in first person (X hold / C toggle free cursor)
  Shift / CapsLock   Sprint / toggle sprint
  Space / Enter      Interact, confirm (closed shops default to Leave), or dismount
                     Eagle · Right Mouse opens nearby context menu (or dismounts Eagle)
  Tab / Middle Mouse Centered action wheel · H / Num 1-9 quick HUD
  1-6 / Alt+1-6      Select party member 1-6 / Open member 1-6 inventory directly
  I / F8 / J / M / G Inventory (Sort & double-click Use/Equip/Unequip) / Party /
                     Journal / Automap or World Map / Fast travel
  R / T / F          Camp / Wait (1 hour) / Board or dismount transport (terrain-safe)
  F5 / Ctrl+S / F9   Quicksave / Quickload (exploration, combat, and Game Over)
  U / F10 / Esc / F12 Auto-Battle (keeps Round-1 manual orders) / Menu / Screenshot

Hybrid gamepad/controller support works alongside keyboard & mouse:
  Left Stick / D-Pad Walk / strafe (exploration) or move steel-dagger cursor (menus)
                     (L3 sprint toggle; hold LT for precision cursor)
  Right Stick / R3   3D look / 2D zoom / scroll lists · Quick double-click (R3)
  LB (hold) / RB     Centered Action Wheel / Toggle in-world context menu & menu tabs
  A / B / X / Y      Interact/Select · Back/Cancel · Inventory & sticky Pick/Drop · Map/Alt
  Start / Back / LT/RT Party menu · Quest journal · Switch active party member

To completely disable all controller input (blocking even UI navigation to prevent
stick drift or interference from plugged-in devices), toggle:
  Esc -> Settings -> Controls -> Controller support -> Off

DEVELOPER TOOLS & CONSOLE (OPT-IN)
----------------------------------
Developer tools are OFF by default. Enable them anytime in Esc -> Settings ->
Gameplay -> Developer tools (or launch with ./play.sh -- --dev) to unlock the
Escape-menu Dev panel (Town / Landmark shortcuts), F11 clickable console, and
Ctrl+M teleport atlas (all 479 maps).

PORTABLE SAVES & AMBERMOON.NET COMPATIBILITY
--------------------------------------------
Saves are stored in native Ambermoon.net Advanced 1.33 format beside Ambermoon.x86_64:
  Saves/advanced_english/Save.XX
  Saves/advanced_german/Save.XX
Manual saves use Save.01-Save.28; dedicated Quicksave (Save.29) and Autosave
(Save.30) stay pinned at the top and remain 100% readable in Ambermoon.net.
External Ambermoon.net save folders (including mixed-case Windows/classic filenames
such as save.01 or party_data.amb on case-sensitive Linux filesystems) are imported
cleanly via Esc -> Load -> Browse... (export via Esc -> Save -> Other save folders...).
When a native 3D save places the party on an obstructed tile center, the remake
recovers onto open ground within that same tile (or fails safely if fully blocked).
If the game directory is read-only, saves and screenshots automatically fall back to:
  ~/.local/share/Ambermoon Godot Port/

CREDITS & LICENSES
------------------
See notices/CREDITS-AND-ASSETS.txt and the license files inside notices/ for full
attributions (Thalion Software, Matthias Steinwachs, Pyrdacor/Ambermoon.net,
A5Projects Immersive Edition, Godot Engine 4.7.2, and .NET 8).

================================================================================

DEUTSCHE ANLEITUNG
==================
AMBERMOON GODOT REMAKE v0.5.0 (Beta) — Linux x86_64 / Godot 4.7.2 .NET
https://github.com/A5Projects/Ambermoon-Godot-Remake

LINUX-BETA-HINWEIS
------------------
Dies ist die erste Linux-x86_64-Beta-Version von Ambermoon Godot Remake (mit der
vollständigen Ambermoon.net-Advanced-1.33-Kampagne auf Deutsch und Englisch).
Fehler, Bugs, GPU-/Treiber-Rückmeldungen und Ideen können gerne gemeldet werden:
  https://github.com/A5Projects/Ambermoon-Godot-Remake/issues

Prüfhinweis: Alle 14/14 automatisierten Spiel-, Kampf-, Controller- und Spielstand-
Testsuiten sowie eine grafische WSLg-Prüfung wurden erfolgreich unter Ubuntu 26.04
Linux (ext4) verifiziert; native Desktop-GPU-Tests unter Linux waren bislang begrenzt.

Dies ist die Weiterentwicklung meiner vorherigen, aktuellen Ambermoon Immersive
Edition — einer erweiterten Fassung auf Basis von Ambermoon.net. Jene ist keine
Beta-Version und ein sehr guter Weg, das Spiel etwas modernisiert zu erleben:
  https://github.com/A5Projects/Ambermoon.net/tree/main

SCHNELLSTART
------------
1. Gesamtes Archiv entpacken:
     tar -xzf Ambermoon-Godot-Remake-v0.5.0-linux-x86_64.tar.gz
     cd Ambermoon-Godot-Remake-v0.5.0-linux-x86_64
2. Über das Startskript oder direkt starten:
     ./play.sh
   (oder ./Ambermoon.x86_64)

Behalte den Ordner data_Ambermoon_linuxbsd_x86_64/ direkt neben Ambermoon.x86_64 —
er enthält das Spiel sowie die eigenständige .NET-8-Linux-Laufzeit.
Falls dein Entpacker die Ausführungsrechte nicht übernommen hat:
  chmod +x play.sh Ambermoon.x86_64

LINUX-VORAUSSETZUNGEN & FEHLERBEHEBUNG
--------------------------------------
- Grafik (Vulkan Forward+ als Standard + OpenGL-Fallback):
  Standardmäßig nutzt das Spiel Vulkan Forward+ (Mesa RADV/ANV oder proprietäre
  NVIDIA-Vulkan-Treiber). Auf älteren GPUs, in VMs oder unter WSL2 ohne
  Vulkan-Beschleunigung starte mit Godots OpenGL-Kompatibilitäts-Renderer:
    ./play.sh --rendering-method gl_compatibility
  (Hinweis: Erweiterte SDFGI-Dungeon-Beleuchtung setzt Vulkan voraus.)
- Display-Server (Wayland & X11):
  Läuft nativ unter Wayland und X11. Falls ein Wayland-Compositor das Fangen des
  3D-Mauszeigers oder das Zentrieren des Aktionsrads einschränkt, starte über XWayland:
    ./play.sh --display-driver x11
- Minimal-Distributionen / WSL-Bibliotheken:
  Desktop-Distributionen wie Ubuntu Desktop, Fedora, Arch und SteamOS bringen alle
  benötigten Bibliotheken bereits mit. Auf Minimal-Systemen oder unter WSL benötigt
  .NET 8 libicu (z. B. Debian/Ubuntu: sudo apt install libicu-dev); falls kein Ton
  zu hören ist, installiere die PulseAudio-/PipeWire- oder ALSA-Clientbibliotheken
  (z. B. libpulse0 oder libasound2t64).
- Steam Deck / Handheld-Tipp:
  Füge play.sh bei Bedarf als Steam-fremdes Spiel hinzu. Für flüssige Leistung auf
  Handhelds empfiehlt sich Esc -> Einstellungen -> Anzeige -> Grafikqualität ->
  Mittel oder Niedrig. Die hybride Gamepad-Steuerung funktioniert sofort (und lässt
  sich unter Esc -> Einstellungen -> Steuerung -> Controller-Unterstützung -> Aus
  vollständig deaktivieren).

GRAFIK-, ANZEIGE- & SPIELOPTIONEN
---------------------------------
  B                  HD-Grafik und Klassik-Grafik direkt im Spiel umschalten
  P                  Klassik-Modus zwischen Classic 2x und Original-Pixeln wechseln
  V                  3D-Szenerie-Sprites zwischen Neu 2D und Klassik 2D wechseln
  Esc-Menü-Sperren   2D, 3D, Szenerie und Porträts unabhängig mischen & sperren
  Einstellungen -> Anzeige -> Grafikqualität:
                     Wechsle zwischen Niedrig, Mittel, Hoch oder Benutzerdefiniert
                     für 3D-Auflösung, Kantenglättung und Dungeon-GI (SDFGI).
  Einstellungen -> Steuerung -> Maus in 3D-Ansicht:
                     Zwischen Mausblick (3D) und freiem Mauszeiger (Klickmodus) wählen.
  Einstellungen -> Spiel:
                     Kampfgeschwindigkeit (Langsam / Normal / Schnell / Sehr schnell),
                     Schwierigkeitsgrad (Story / Normal / Schwer mit Live-Übersicht),
                     Stufenaufstieg-Fenster (Ein / Aus) und Autospeichern (Aus / 10 /
                     20 / 30 Min.) einstellen.
  Speichern / Laden: Sortierung nach neuestem Datum oder Name (europäisches Format
                     TT-MM-JJJJ HH:MM), mit oben angeheftetem Schnell- & Autosave.
  Waldmond-HD:       Enthält nahtlosen Waldboden in Dor Grestin sowie passende
                     HD-Sprites für alle 7 Waldmond-Zwergen-NSCs.
  Titelbild / Esc -> Info -> Nach Updates suchen:
                     Optionale manuelle Prüfung auf GitHub Releases (niemals
                     automatisch im Hintergrund).

STEUERUNG & CONTROLLER-UNTERSTÜTZUNG
------------------------------------
Tastatur & Maus sind unter Esc -> Einstellungen -> Tastenbelegung frei anpassbar
(vollständige Übersichten findest du unter Esc -> Info -> Tastatur / Controller):
  WASD / Pfeiltasten Gehen / seitlich bewegen (in 2D linke Maustaste halten)
  Maus / Q & E       Umsehen / Drehen in 3D (X halten / C für freien Mauszeiger)
  Shift / Feststell  Sprinten / Sprint umschalten
  Leertaste / Enter  Interagieren, bestätigen (geschlossene Läden wählen Verlassen)
                     oder Adler absteigen · Rechtsklick: Kontextmenü / Adler absteigen
  Tab / Mittl. Maus  Zentriertes Aktionsrad · H / Num 1-9 Schnellleiste
  1-6 / Alt+1-6      Gruppenmitglied 1-6 wählen / Inventar 1-6 direkt öffnen
  I / F8 / J / M / G Inventar (Sortieren & Doppelklick Benutzen/Ausrüsten/Ablegen)
                     / Gruppe / Tagebuch / 3D-Karte bzw. Weltkarte / Schnellreise
  R / T / F          Rast / Warten (1 Stunde) / Transport besteigen oder verlassen
  F5 / Strg+S / F9   Schnellspeichern / Schnellladen (Erkundung, Kampf & Game Over)
  U / F10 / Esc / F12 Auto-Kampf (behält Runde-1-Befehle) / Menü / Screenshot

Hybride Gamepad-/Controller-Steuerung funktioniert parallel zu Maus & Tastatur:
  Linker Stick/Steuerkreuz Gehen / seitlich bewegen; Dolch-Mauszeiger in Menüs
                     (L3 Sprint umschalten; LT halten für Präzisions-Zeiger)
  Rechter Stick / R3 3D-Umsehen / 2D-Zoom / Listen scrollen · Doppelklick (R3)
  LB (halten) / RB   Zentriertes Aktionsrad / Kontextmenü umschalten & Menü-Reiter
  A / B / X / Y      Interagieren/Wählen · Zurück · Inventar & Nehmen/Legen · Karte/Alt
  Start / Back / LT/RT Gruppenmenü · Quest-Tagebuch · Aktives Mitglied wechseln

Um sämtliche Controller-Eingaben vollständig abzuschalten (inkl. Menüsteuerung,
um Stick-Drift oder Störungen durch angeschlossene Geräte auszuschließen):
  Esc -> Einstellungen -> Steuerung -> Controller-Unterstützung -> Aus

ENTWICKLERWERKZEUGE & KONSOLE (OPTIONAL)
----------------------------------------
Entwicklerwerkzeuge sind standardmäßig AUS. Aktiviere sie jederzeit unter Esc ->
Einstellungen -> Spiel -> Entwicklerwerkzeuge (oder via ./play.sh -- --dev) für
das Dev-Menü (Stadt-/Ort-Schnellwahl), die anklickbare F11-Konsole und den
Strg+M-Teleport-Atlas (alle 479 Karten).

PORTABLE SPIELSTÄNDE & AMBERMOON.NET-KOMPATIBILITÄT
---------------------------------------------------
Spielstände liegen im nativen Ambermoon.net-Advanced-1.33-Format neben Ambermoon.x86_64:
  Saves/advanced_english/Save.XX
  Saves/advanced_german/Save.XX
Manuelle Spielstände nutzen Save.01-Save.28; Schnellspeicherung (Save.29) und
Autospeicherung (Save.30) stehen immer ganz oben und bleiben 100 % lesbar in
Ambermoon.net. Externe Ambermoon.net-Ordner (inkl. gemischter Groß-/Kleinschreibung
wie save.01 oder party_data.amb unter Linux) werden über Esc -> Laden ->
Durchsuchen ... sauber importiert (Export: Esc -> Speichern -> Andere Speicherordner ...).
Liegt ein nativer 3D-Spielstand auf einem blockierten Feldzentrum, sucht das Remake
automatisch freien Boden auf demselben Feld (oder bricht sicher ab, falls komplett
blockiert). In schreibgeschützten Ordnern weichen Spielstände & Screenshots aus auf:
  ~/.local/share/Ambermoon Godot Port/

CREDITS & LIZENZEN
------------------
Vollständige Angaben und Lizenztexte findest du in notices/CREDITS-AND-ASSETS.txt
sowie im Ordner notices/ (Thalion Software, Matthias Steinwachs, Pyrdacor/
Ambermoon.net, A5Projects Immersive Edition, Godot Engine 4.7.2 und .NET 8).
'@
        $linuxReadme = ($linuxReadme -replace "`r`n", "`n").TrimEnd("`n") + "`n"
        [IO.File]::WriteAllText((Join-Path $linuxReleaseDir 'README.txt'), $linuxReadme, $utf8NoBom)

        if (-not [string]::IsNullOrWhiteSpace($LinuxArchivePath)) {
            Pack-LinuxTarGz $linuxReleaseDir $LinuxArchivePath
        }
    }
} finally {
    if ($null -eq $prevExcludeChecks) {
        Remove-Item Env:ExcludeChecks -ErrorAction SilentlyContinue
    } else {
        $env:ExcludeChecks = $prevExcludeChecks
    }
    Pop-Location
}
