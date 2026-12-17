param(
    [ValidateSet('original-opening','death-before-return','peaceful-locks','nelvin','reg-orders','campaign-journal','forest-night','swimming-shore','blink')][string]$Scenario = 'original-opening',
    [string]$ReleaseZip
)
$ErrorActionPreference = 'Stop'
$port = Split-Path (Split-Path $PSScriptRoot)
$workspace = Split-Path $port
if (!$ReleaseZip) {
    $ReleaseZip = Join-Path $workspace '.tools/releases/immersive-v1.2.0/Ambermoon-ImmersiveEdition-1.2.0-Windows-x64.zip'
}
$expected = '62938d47d44b17ddea4c91c86c55406cf75229504bc0d7908b426f826b9c5d70'
if ((Get-FileHash -LiteralPath $ReleaseZip).Hash -ne $expected) {
    throw 'This comparison requires the published Immersive Edition 1.2.0 Windows x64 ZIP.'
}
$name = $Scenario + '-' + [Guid]::NewGuid().ToString('N')
$sandbox = New-Item -ItemType Directory -Force (Join-Path $workspace ".tools/ambermoon-story-reference/$name")
Expand-Archive -LiteralPath $ReleaseZip -DestinationPath $sandbox.FullName
$game = Join-Path $sandbox.FullName 'Ambermoon-ImmersiveEdition-1.2.0-Windows-x64'
$category=if ($Scenario -in 'reg-orders','forest-night','swimming-shore','blink') {'combat'} else {'story'}
$settings=@{Width=960;Height=600;WindowMode=0;GameVersionIndex=1;UsePatcher=$false;Music=$false;Volume=0;SaveOption=0}
if ($Scenario -in 'reg-orders','blink') {$settings.BattleSpeed=100}
[IO.File]::WriteAllText((Join-Path $game 'ambermoon.cfg'),(ConvertTo-Json -Compress $settings))
Copy-Item -LiteralPath (Join-Path $port "comparison/$category/$Scenario.txt") -Destination (Join-Path $game 'route.txt')
$log = Join-Path $sandbox.FullName 'scenario.log'
$argsList = @('--version','1','--skip-intro','--load','0','--no-patcher','--script','route.txt','--exit-after','400')
$previousRoaming = $env:APPDATA
$previousLocal = $env:LOCALAPPDATA
try {
    $env:APPDATA = (New-Item -ItemType Directory (Join-Path $sandbox.FullName 'roaming')).FullName
    $env:LOCALAPPDATA = (New-Item -ItemType Directory (Join-Path $sandbox.FullName 'local')).FullName
    $run = Start-Process (Join-Path $game 'Ambermoon.net.exe') -ArgumentList $argsList -WorkingDirectory $game -WindowStyle Hidden -PassThru `
        -RedirectStandardOutput $log -RedirectStandardError (Join-Path $sandbox.FullName 'stderr.log')
} finally {
    $env:APPDATA = $previousRoaming
    $env:LOCALAPPDATA = $previousLocal
}
Write-Host "Running the muted published game. Trace at $log"
if (!$run.WaitForExit(430000)) { $run.Kill(); throw "Reference timed out. See $log" }
$lines = Get-Content -LiteralPath $log
if ($run.ExitCode -ne 0 -or !($lines -match '^Script finished: [1-9]\d* of [1-9]\d* checks passed, 0 failed\.$') -or
    ($lines -match '^\s*(FAIL |no event was triggered)')) { throw "Reference scenario failed. See $log" }
$lines[-1]
if ($Scenario -eq 'blink') {
    Add-Type -AssemblyName System.Drawing
    function Count-EgilPixels([string]$capture,[int]$left) {
        $frame=[Drawing.Bitmap]::new((Join-Path $game "Screenshots/$capture.png"))
        try {
            $count=0
            for ($y=569;$y -lt 595;$y++) {
                for ($x=$left;$x -lt $left+31;$x++) {
                    $pixel=$frame.GetPixel($x,$y)
                    if ($pixel.R -gt 135 -and $pixel.G -gt 75 -and $pixel.B -lt 100 -and $pixel.R -gt 1.17*$pixel.G) { $count++ }
                }
            }
            $count
        } finally { $frame.Dispose() }
    }
    # Check the brown/gold battlefield icon inside the two rear corner squares.
    if ((Count-EgilPixels 'blink-subject' 298) -gt 10 -or (Count-EgilPixels 'blink-subject' 536) -lt 75 -or
        (Count-EgilPixels 'blink-resolved' 298) -lt 75 -or (Count-EgilPixels 'blink-resolved' 536) -gt 10) {
        throw 'Egil did not move from the rear-right square to the rear-left square in the published battle.'
    }
    Write-Output 'PASS published Blink moved Egil from rear right to rear left.'
}
if ($Scenario -eq 'swimming-shore') {
    foreach ($lib in 'Ambermoon.Common','Ambermoon.Data.Common','SonicArranger','Ambermoon.Data.Legacy') {
        [void][Reflection.Assembly]::LoadFrom((Join-Path $game "$lib.dll"))
    }
    $data=[Ambermoon.Data.Legacy.GameData]::new([Ambermoon.Data.Legacy.GameData+LoadPreference]::ForceExtracted,$null,$false)
    $data.Load((Join-Path $workspace 'Ambermoon-Remaster-Lab/amberdata/.raw/English'))
    $manager=[Ambermoon.Data.Legacy.SavegameManager]::new((Join-Path $game 'Saves/english'))
    $reader=[Ambermoon.Data.Legacy.Serialization.SavegameSerializer]::new()
    # Slot, travel mode, x, effective Swim, HP, minutes since the shore checkpoint.
    $shore=$manager.Load($data,$reader,16,30)
    $startMinute=60*$shore.Hour+$shore.Minute
    $samples=@(@(16,'Walk',42,1,10,0),@(17,'Swim',43,0,5,0),@(20,'Swim',44,0,3,5),
               @(21,'Swim',44,0,2,10),@(18,'Swim',43,98,9,0),@(19,'Swim',43,99,10,0))
    foreach ($sample in $samples) {
        $slot,$travel,$x,$skill,$hp,$minutes=$sample
        $state=$manager.Load($data,$reader,$slot,30)
        $hero=$state.PartyMembers[1]
        $observed=$hero.Skills[[Ambermoon.Data.Skill]::Swim].TotalCurrentValue
        $elapsed=(60*$state.Hour+$state.Minute-$startMinute+1440)%1440
        if ($state.CurrentMapIndex -ne 156 -or $state.CurrentMapY -ne 37 -or $state.CurrentMapX -ne $x -or
            [string]$state.TravelType -ne $travel -or $observed -ne $skill -or
            $hero.HitPoints.CurrentValue -ne $hp -or $elapsed -ne $minutes) {
            throw "Unexpected swimming state in published save $slot."
        }
        Write-Output "PASS save $slot, $travel at ($x,37), Swim $observed, HP $hp, elapsed $elapsed game minutes"
    }
}
