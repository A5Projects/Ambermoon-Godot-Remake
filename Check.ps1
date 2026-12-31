param([ValidateSet('route','walk','riddle','art','bed','cellar','house','doors','town','hedge','pixels','aspect','roofs','mouse','screenshots','audio','campaign','world','inventory','story','party','locks','equipment','decisions','combat','combat-screen','blink','swimming','travel','quest-journal','campaign-events','reg-start','encounters','party-packs','visual-fixes','pointer-actions','explore-menu','npc-gait','lighting','chest-loot','instruments','exchange','native-codec','automap','advanced-import','advanced-native','advanced-world','advanced-house-pets','advanced-event-sites','advanced-event-timing','advanced-map-texts','advanced-language','title','floor-effects','ui-fixes','city-cave-visuals','quick-menu','gamepad')][string]$Mode = 'route',
      [ValidateSet(60,120)][int]$Cap = 60,
      [switch]$Headless,
      [switch]$Audible,
      [switch]$FromProject,
      [switch]$Advanced,
      [ValidateSet('en','de')][string]$Language = 'en',
      [switch]$Film,
      [string]$NativeSlot,
      [string]$WindowsDirectory = (Join-Path $PSScriptRoot 'Windows'))
$ErrorActionPreference = 'Stop'
$directory = Join-Path (Split-Path $PSScriptRoot) '.tools/ambermoon-port-lighting'
$testName = if ($Language -eq 'de') { "$Mode-de" } else { $Mode }
$profileDir = Join-Path $directory "test-profile/$testName"
$localDir = Join-Path $directory "test-local/$testName"
New-Item -ItemType Directory -Force $profileDir,$localDir | Out-Null
$result = Join-Path $directory "$testName-captures"
if ($Mode -eq 'art') {
    if ($Headless) { throw 'The art check reads rendered world pixels and needs a game window.' }
    $result = Join-Path $PSScriptRoot 'comparison/surfaces'
}
if ($Mode -eq 'cellar') {
    if ($Headless) { throw 'The cellar check measures the visible maximized window.' }
    $result = Join-Path $directory 'cellar-view'
}
if ($Mode -eq 'house' -and $Headless) { throw 'The house check compares in-game artwork and requires a game window.' }
if ($Mode -eq 'town' -and $Headless) { throw 'The town check compares rendered street views and requires a game window.' }
if ($Mode -in 'hedge','pixels','aspect','roofs','mouse','screenshots','audio','campaign','world','inventory','advanced-world','quick-menu' -and $Headless) { throw "The $Mode check requires a rendered game window." }
$log = if ($Mode -eq 'advanced-language') { Join-Path $directory "$Mode-$Language-$Cap.log" } elseif ($Language -eq 'de') { Join-Path $directory "$Mode-de-$Cap.log" } else { Join-Path $directory "$Mode-$Cap.log" }
$game = Join-Path ([IO.Path]::GetFullPath($WindowsDirectory)) 'Ambermoon.exe'
$workingDir = Split-Path $game
$options = @('--max-fps',"$Cap",'--disable-vsync','--log-file',('"' + $log + '"'),
             '--',("--check=" + $Mode),('"--out=' + $result + '"'))
if ($FromProject) {
    $workspace = Split-Path $PSScriptRoot
    $game = Join-Path $workspace '.tools/godot-net/Godot_v4.7.2-stable_mono_win64/Godot_v4.7.2-stable_mono_win64.exe'
    $workingDir = Join-Path $PSScriptRoot 'game'
    $options = @('--path',('"' + $workingDir + '"')) + $options
}
if ($Headless) {
    $options = @('--headless') + $options
    if ($Mode -in 'story','party','equipment','locks','decisions','combat','combat-screen','blink','swimming','travel','quest-journal','campaign-events','reg-start','encounters','party-packs','visual-fixes','pointer-actions','explore-menu','npc-gait','lighting','chest-loot','instruments','exchange','native-codec','automap','advanced-import','advanced-native','advanced-house-pets','advanced-event-sites','advanced-event-timing','advanced-map-texts','advanced-language','floor-effects','ui-fixes','city-cave-visuals','gamepad') { $options = @('--fixed-fps','60') + $options }
}
if ($Mode -eq 'reg-start') { $options += '--reg' }
if ($Advanced) { $options += '--advanced' }
if ($Mode -in 'advanced-language','title') { $options += "--pick-language=$Language" }
elseif ($Language -eq 'de') { $options += '--language=de' }
if ($NativeSlot) { $options += ('"--native-slot=' + (Resolve-Path -LiteralPath $NativeSlot).Path + '"') }
if (!$Audible) { $options = @('--audio-driver','Dummy') + $options }
if ($Film -and $Mode -in 'cellar','house','town','npc-gait') { $options += '--film' }
$previousRoaming = $env:APPDATA
$previousLocal = $env:LOCALAPPDATA
$previousDotnet = $env:DOTNET_ROOT
try {
    $env:APPDATA = $profileDir
    $env:LOCALAPPDATA = $localDir
    if ($FromProject) { $env:DOTNET_ROOT = Join-Path $workspace '.tools/dotnet' }
    $proc = Start-Process -FilePath $game -ArgumentList $options -WorkingDirectory $workingDir -PassThru
} finally {
    $env:APPDATA = $previousRoaming
    $env:LOCALAPPDATA = $previousLocal
    $env:DOTNET_ROOT = $previousDotnet
}
$timeout = if ($Mode -eq 'world') { 1200000 } elseif ($Film -or $Mode -in 'story','party','equipment') { 300000 } else { 90000 }
if (-not $proc.WaitForExit($timeout)) {
    $proc.Kill()
    throw "The $Mode playtest timed out."
}
$logLines = if (Test-Path -LiteralPath $log) { @(Get-Content -LiteralPath $log) } else { @() }
$logLines
$engineErrors = @()
for ($i = 0; $i -lt $logLines.Count; $i++) {
    $line = [string]$logLines[$i]
    if ($line -match '^(ERROR|SCRIPT ERROR):') {
        $nextLine = if ($i + 1 -lt $logLines.Count) { [string]$logLines[$i + 1] } else { '' }
        if ($line -match 'get_system_dir' -or $nextLine -match 'get_system_dir') { continue }
        $engineErrors += $line
    }
}
if ($proc.ExitCode -ne 0 -or -not (Select-String -Quiet -SimpleMatch "PASS $Mode" -LiteralPath $log)) {
    throw "The $Mode playtest failed."
}
if ($engineErrors.Count -gt 0) {
    throw "The $Mode playtest logged Godot engine error(s): $($engineErrors -join '; ')"
}
if ($Mode -eq 'art') {
    Copy-Item -LiteralPath $log -Destination (Join-Path $result 'playtest.log')
    & python (Join-Path $result 'make_comparison.py')
    if ($LASTEXITCODE) { throw 'Failed to assemble the artwork comparison.' }
}
