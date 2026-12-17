param([Parameter(Mandatory)][string]$Scenario,
      [ValidateSet('English','German')][string]$Language = 'English')
$ErrorActionPreference = 'Stop'
$port = Split-Path (Split-Path $PSScriptRoot)
$workspace = Split-Path $port
$archive = Join-Path $workspace '.tools/releases/immersive-v1.2.0/Ambermoon-ImmersiveEdition-1.2.0-Windows-x64.zip'
if ((Get-FileHash -LiteralPath $archive).Hash -ne '62938D47D44B17DDEA4C91C86C55406CF75229504BC0D7908B426F826B9C5D70') {
    throw 'The scenario requires the published Immersive Edition 1.2.0 Windows x64 archive.'
}
$run = New-Item -ItemType Directory -Force (Join-Path $workspace ".tools/ambermoon-event-parity/replay-$([Guid]::NewGuid().ToString('N'))")
Expand-Archive -LiteralPath $archive -DestinationPath $run.FullName
$game = Join-Path $run.FullName 'Ambermoon-ImmersiveEdition-1.2.0-Windows-x64'
$version = if ($Language -eq 'German') { '5' } else { '6' }
$config = @{Width=960;Height=600;WindowMode=0;GameVersionIndex=[int]$version;UsePatcher=$false;Music=$false;Volume=0;SaveOption=0;BattleSpeed=100}
[IO.File]::WriteAllText((Join-Path $game 'ambermoon.cfg'),(ConvertTo-Json -Compress $config))
Copy-Item -LiteralPath $Scenario -Destination (Join-Path $game 'scenario.txt')
$stdout = Join-Path $run.FullName 'scenario.log'
$stderr = Join-Path $run.FullName 'stderr.log'
$oldRoaming = $env:APPDATA
$oldLocal = $env:LOCALAPPDATA
try {
    $env:APPDATA = (New-Item -ItemType Directory (Join-Path $run.FullName 'roaming')).FullName
    $env:LOCALAPPDATA = (New-Item -ItemType Directory (Join-Path $run.FullName 'local')).FullName
    $process = Start-Process (Join-Path $game 'Ambermoon.net.exe') -ArgumentList @('--version',$version,'--skip-intro','--load','0','--no-patcher','--script','scenario.txt','--exit-after','420') -WorkingDirectory $game -WindowStyle Hidden -PassThru -RedirectStandardOutput $stdout -RedirectStandardError $stderr
} finally {
    $env:APPDATA = $oldRoaming
    $env:LOCALAPPDATA = $oldLocal
}
Write-Output "Published $Language Advanced replay at $stdout"
if (!$process.WaitForExit(435000)) { $process.Kill(); throw "Scenario timed out. See $stdout" }
$lines = Get-Content -LiteralPath $stdout
$lines | Select-Object -Last 25
$exitCode = $process.ExitCode
if (($null -ne $exitCode -and $exitCode -ne 0) -or !($lines -match '^Script finished: [1-9]\d* of [1-9]\d* checks passed, 0 failed\.$') -or
    ($lines -match '^\s*(FAIL |no event was triggered)')) { throw "Scenario failed. See $stdout" }
