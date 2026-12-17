param([switch]$Advanced,[string]$Raw)
$ErrorActionPreference='Stop'
$port=Split-Path (Split-Path $PSScriptRoot)
$workspace=Split-Path $port
$art=if($Advanced){ Join-Path $port 'game/art/advanced' } else { Join-Path $port 'game/art' }

if (!$Raw) {
    $campaign=if($Advanced){'advanced-english'} else {'original-1.22-english'}
    $Raw=Join-Path $workspace ('.tools/ambermoon-port-data/d5c0c68417e9cdb3f7f960febdf4b29cf386668269e563aaaa40188c28eba62a/'+$campaign)
}
$release=Join-Path $workspace '.tools/releases/immersive-v1.2.0/Ambermoon-ImmersiveEdition-1.2.0-Windows-x64'
foreach ($lib in 'Ambermoon.Common','Ambermoon.Data.Common','SonicArranger','Ambermoon.Data.Legacy') {
    [void][Reflection.Assembly]::LoadFrom((Join-Path $release "$lib.dll"))
}
$data=[Ambermoon.Data.Legacy.GameData]::new([Ambermoon.Data.Legacy.GameData+LoadPreference]::ForceExtracted,$null,$false)
$data.Load($Raw)
$save=([Ambermoon.Data.Legacy.SavegameManager]::new($Raw)).LoadInitial($data,[Ambermoon.Data.Legacy.Serialization.SavegameSerializer]::new())
$patrols=@{}
$inns=@{}
$restMaps=@{}
foreach ($map in $data.MapManager.Maps) {
    if ($map.CanCamp) { $restMaps[[string]$map.Index]=!$map.Flags.HasFlag([Ambermoon.Data.MapFlags]::NoSleepUntilDawn) }
    for($i=0;$i -lt $map.CharacterReferences.Count;$i++){
        $a=$map.CharacterReferences[$i]
        if ($a -and $a.Type.ToString() -eq 'Monster') {
            $patrols[[string](($map.Index-1)*32+$i)]=[ordered]@{collision=[int]$a.CollisionClass;chaseOnly=$a.OnlyMoveWhenSeePlayer}
        }
    }
    foreach($e in $map.Events) {
        if ($e.Type.ToString() -ne 'EnterPlace' -or $e.PlaceType.ToString() -ne 'Inn') {continue}
        $inn=[Ambermoon.Data.Places+Inn]::new($data.Places.Entries[$e.PlaceIndex-1])
        $inns[[string]$e.PlaceIndex]=[ordered]@{name=$inn.Name;cost=$inn.Cost;x=$inn.BedroomX;y=$inn.BedroomY;map=$inn.BedroomMapIndex;healing=$inn.Healing}
    }
}
$record=[ordered]@{patrols=$patrols;camp=$restMaps;inns=$inns;awake=[int]$save.HoursWithoutSleep}
$record | ConvertTo-Json -Compress -Depth 6 | Set-Content -Encoding utf8 -LiteralPath (Join-Path $art 'combat/encounters.json')
Write-Output "Exported $($patrols.Count) patrols, $($inns.Count) inns and $($restMaps.Count) camp maps."
