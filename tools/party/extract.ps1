param([switch]$Advanced,[string]$Raw)
$ErrorActionPreference='Stop'
$port=Split-Path (Split-Path $PSScriptRoot)
$workspace=Split-Path $port
$art=if($Advanced){ Join-Path $port 'game/art/advanced' } else { Join-Path $port 'game/art' }
$lab=if($Advanced){ Join-Path $workspace '.tools/ambermoon-advanced-content/lab' } else { Join-Path $workspace 'Ambermoon-Remaster-Lab/amberdata' }

if (!$Raw) {
    $campaign=if($Advanced){'advanced-english'} else {'original-1.22-english'}
    $Raw=Join-Path $workspace ('.tools/ambermoon-port-data/d5c0c68417e9cdb3f7f960febdf4b29cf386668269e563aaaa40188c28eba62a/'+$campaign)
}
$release=Join-Path $workspace 'Ambermoon-immersive-ui'
foreach ($lib in 'Ambermoon.Common','Ambermoon.Data.Common','SonicArranger','Ambermoon.Data.Legacy') {
    [void][Reflection.Assembly]::LoadFrom((Join-Path $release "$lib.dll"))
}
$data=[Ambermoon.Data.Legacy.GameData]::new([Ambermoon.Data.Legacy.GameData+LoadPreference]::ForceExtracted,$null,$false)
$data.Load($Raw)
$manager=[Ambermoon.Data.Legacy.SavegameManager]::new($Raw)
$save=$manager.LoadInitial($data,[Ambermoon.Data.Legacy.Serialization.SavegameSerializer]::new())
$dest=Join-Path $art 'party'
New-Item $dest -ItemType Directory -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $lab 'textures/event_pix/pic80_016.png') -Destination (Join-Path $dest 'stone_head.png')
$homes=@{}
foreach ($map in $data.MapManager.Maps) {
    for ($i=0;$i -lt $map.CharacterReferences.Count;$i++) {
        $ref=$map.CharacterReferences[$i]
        if ($null -eq $ref -or $ref.Type.ToString() -ne 'PartyMember' -or
            $ref.CharacterFlags.HasFlag([Ambermoon.Data.Map+CharacterReference+Flags]::TextPopup)) { continue }
        $homes[[int]$ref.Index]=([int]$map.Index-1)*32+$i
    }
}
$party=foreach ($character in ($save.PartyMembers.Values | Sort-Object Index)) {
    $nodes=@(foreach ($event in $character.Events) {
        $node=[ordered]@{type=[string]$event.Type; next=$(if ($null -ne $event.Next) { $character.Events.IndexOf($event.Next) })}
        switch ($event.Type.ToString()) {
            Conversation { $node.interaction=[string]$event.Interaction; $node.value=[int]$event.Value }
            PrintText { $node.npcTextIndex=[int]$event.NPCTextIndex }
            Condition {
                $node.conditionType=[string]$event.TypeOfCondition; $node.value=[int]$event.Value
                $node.objectIndex=[int]$event.ObjectIndex; $node.count=[int]$event.Count
                $node.falseEventIndex=if ($event.ContinueIfFalseWithMapEventIndex -ne 65535) {[int]$event.ContinueIfFalseWithMapEventIndex}
            }
            Action { $node.actionType=[string]$event.TypeOfAction; $node.value=[int]$event.Value; $node.objectIndex=[int]$event.ObjectIndex; $node.count=[int]$event.Count }
            Create { $node.createType=[string]$event.TypeOfCreation; $node.itemIndex=[int]$event.ItemIndex; $node.amount=[int]$event.Amount }
            Reward { $node.rewardType=[string]$event.TypeOfReward; $node.rewardTypeValue=[int]$event.RewardTypeValue; $node.operation=[string]$event.Operation; $node.random=$event.Random; $node.value=[int]$event.Value; $node.target=[int]$event.Target }
            ChangeTile { $node.mapId=[int]$event.MapIndex; $node.x=[int]$event.X; $node.y=[int]$event.Y; $node.frontTileIndex=[int]$event.FrontTileIndex }
        }
        $node
    })
    $portrait='portrait_{0:000}.png' -f $character.PortraitIndex
    $source=Join-Path $lab "textures/portraits/$portrait"
    if ($character.Index -gt 1) { Copy-Item -LiteralPath $source -Destination (Join-Path $dest $portrait) }
    $homeBit=[int]$character.CharacterBitIndex
    if ($homeBit -in 0,65535 -and $character.Index -gt 1) { $homeBit=$homes[[int]$character.Index] }
    if ($character.Index -gt 1 -and $null -eq $homeBit) { throw "Missing return position for $($character.Name)" }
    [ordered]@{
        id=[int]$character.Index; name=$character.Name; portraitIndex=[int]$character.PortraitIndex
        lookAtTextIndex=[int]$character.LookAtTextIndex
        race=[string]$character.Race; gender=[string]$character.Gender; vocation=[string]$character.Class; level=[int]$character.Level
        age=[int]$character.Attributes[[Ambermoon.Data.Attribute]::Age].CurrentValue; homeBit=$homeBit
        languages=[int]$character.SpokenLanguages; extendedLanguages=[int]$character.SpokenExtendedLanguages
        hp=[int]$character.HitPoints.CurrentValue; maxHp=[int]$character.HitPoints.MaxValue
        sp=[int]$character.SpellPoints.CurrentValue; maxSp=[int]$character.SpellPoints.MaxValue
        eventEntries=@(foreach ($entry in $character.EventList) { @{eventIndex=$character.Events.IndexOf($entry)} })
        events=$nodes; texts=@($character.Texts)
    }
}
[IO.File]::WriteAllText((Join-Path $dest 'companions.json'),(ConvertTo-Json -Compress -Depth 10 $party))
[IO.File]::WriteAllText((Join-Path $dest 'clock.json'),(ConvertTo-Json -Compress @{hour=$save.Hour;minute=$save.Minute}))

# Ambermoon.net's CharacterCreator exposes nine portraits for each gender.
# The house already contains portrait 2. Most others also appear in dialogue.
foreach($index in 25,7,23,3,16,9,17,21,31,38,44,51,39,40,41,47,52) {
    $name='portrait_{0:000}.png' -f $index
    if (!(Test-Path (Join-Path $port "game/art/interface/portraits/$name"))) {
        Copy-Item -LiteralPath (Join-Path $lab "textures/portraits/$name") -Destination (Join-Path $dest $name)
    }
}
