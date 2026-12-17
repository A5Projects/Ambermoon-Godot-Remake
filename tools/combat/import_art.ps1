param([string]$Raw,[switch]$Advanced)
$ErrorActionPreference='Stop'
$port=Split-Path (Split-Path $PSScriptRoot)
$workspace=Split-Path $port
$lab=Join-Path $workspace 'Ambermoon-Remaster-Lab/amberdata'
if (!$Raw) {
    $campaign=if($Advanced){'advanced-english'} else {'original-1.22-english'}
    $Raw=Join-Path $workspace ('.tools/ambermoon-port-data/d5c0c68417e9cdb3f7f960febdf4b29cf386668269e563aaaa40188c28eba62a/'+$campaign)
}
$release=Join-Path $workspace '.tools/ambermoon-port-v120-test/Ambermoon-ImmersiveEdition-1.2.0-Windows-x64'
$scratch=Join-Path $workspace '.tools/ambermoon-campaign-battle-art'
$dest=Join-Path $port 'game/art/combat'
if ($Advanced) {
    $lab=Join-Path $workspace '.tools/ambermoon-advanced-content/lab'
    $scratch=Join-Path $workspace '.tools/ambermoon-advanced-content/combat'
    $dest=Join-Path $port 'game/art/advanced/combat'
}
New-Item $scratch -ItemType Directory -Force | Out-Null
New-Item $dest -ItemType Directory -Force | Out-Null
foreach ($lib in 'Ambermoon.Common','Ambermoon.Data.Common','SonicArranger','Ambermoon.Data.Legacy') {
    [void][Reflection.Assembly]::LoadFrom((Join-Path $release "$lib.dll"))
}
$data=[Ambermoon.Data.Legacy.GameData]::new([Ambermoon.Data.Legacy.GameData+LoadPreference]::ForceExtracted,$null,$false)
$data.Load($Raw)
$provider=$data.GraphicInfoProvider
$ui=$provider.GetGraphics([Ambermoon.Data.GraphicType]::UIElements)
$uiStart=[Enum]::GetNames([Ambermoon.Data.Enumerations.UICustomGraphic]).Length
$pal=$provider.Palettes[[int]$provider.PrimaryUIPaletteIndex]
function Write-Graphic($graphic,[string]$name) {
    $img=[Drawing.Bitmap]::new($graphic.Width,$graphic.Height)
    try {
        for ($y=0;$y -lt $graphic.Height;$y++) {
            for ($x=0;$x -lt $graphic.Width;$x++) {
                $idx=$graphic.Data[$x+$y*$graphic.Width]
                if ($idx -eq 0) {continue}
                $c=$idx%32*4
                $img.SetPixel($x,$y,[Drawing.Color]::FromArgb(255,$pal.Data[$c],$pal.Data[$c+1],$pal.Data[$c+2]))
            }
        }
        $img.Save((Join-Path $dest "$name.png"),[Drawing.Imaging.ImageFormat]::Png)
    } finally { $img.Dispose() }
}
foreach ($name in 'LeftPortraitBorder','RightPortraitBorder','CharacterValueBarFrames','EmptyCharacterSlot','Skull') {
    if ($name -in [Enum]::GetNames([Ambermoon.Data.Enumerations.UIGraphic])) {
        $id=[int][Enum]::Parse([Ambermoon.Data.Enumerations.UIGraphic],$name)
        Write-Graphic $ui[($uiStart+$id)] $name
    }
}
$sprites=$provider.GetGraphics([Ambermoon.Data.GraphicType]::BattleFieldIcons)
foreach ($id in 0..($sprites.Count-1)) {Write-Graphic $sprites[$id] "token_$id"}
Copy-Item -LiteralPath (Join-Path $lab 'textures/ui/layout_03.png') -Destination (Join-Path $dest 'layout.png')
$monsters=@(foreach($m in $data.CharacterManager.Monsters | Sort-Object Index) {
    $g=$m.CombatGraphic
    [IO.File]::WriteAllBytes((Join-Path $scratch "monster-$($m.Index).raw"),$g.Data)
    [ordered]@{ id=$m.Index; width=$m.FrameWidth; height=$m.FrameHeight; displayWidth=$m.MappedFrameWidth;
        displayHeight=$m.MappedFrameHeight; icon=9+[int]$m.CombatGraphicIndex; frames=$g.Width/$m.FrameWidth;
        animations=@(foreach($a in 0..6){ ,$m.GetAnimationFrameIndices([Ambermoon.Data.Enumerations.MonsterAnimationType]$a) }) }
})
[IO.File]::WriteAllText((Join-Path $dest 'sprites.json'),(ConvertTo-Json -Depth 8 -Compress -InputObject $monsters))
$backgrounds=@{}
$graphics=$provider.GetGraphics([Ambermoon.Data.GraphicType]::CombatBackground)
foreach ($bank in 'Flat','Labyrinth') {
    $backgrounds[$bank]=@(foreach($i in 0..15) {
        $ref=if ($bank -eq 'Flat') {$provider.Get2DCombatBackground($i,$Advanced.IsPresent)} else {$provider.Get3DCombatBackground($i,$Advanced.IsPresent)}
        $g=$graphics[[int]$ref.GraphicIndex-1]
        [IO.File]::WriteAllBytes((Join-Path $scratch "scene-$($ref.GraphicIndex).raw"),$g.Data)
        foreach($p in $ref.Palettes) { [IO.File]::WriteAllBytes((Join-Path $scratch "palette-$p.raw"),$provider.Palettes[[int]$p].Data) }
        [ordered]@{graphic=$ref.GraphicIndex;palettes=$ref.Palettes}
    })
}
[IO.File]::WriteAllText((Join-Path $dest 'backgrounds.json'),(ConvertTo-Json -Depth 4 -Compress -InputObject $backgrounds))
& python (Join-Path $PSScriptRoot 'pack_art.py') $scratch $lab $dest
if ($LASTEXITCODE) {throw 'Campaign art validation failed'}
