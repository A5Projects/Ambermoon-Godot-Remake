param([string]$Raw)
$ErrorActionPreference='Stop'
$port=Split-Path (Split-Path $PSScriptRoot)
$workspace=Split-Path $port
if (!$Raw) { $Raw=Join-Path $workspace '.tools/ambermoon-port-data/d5c0c68417e9cdb3f7f960febdf4b29cf386668269e563aaaa40188c28eba62a/original-1.22-english' }
$release=Join-Path $workspace '.tools/releases/immersive-v1.2.0/Ambermoon-ImmersiveEdition-1.2.0-Windows-x64'
foreach ($lib in 'Ambermoon.Common','Ambermoon.Data.Common','SonicArranger','Ambermoon.Data.Legacy') {
    [void][Reflection.Assembly]::LoadFrom((Join-Path $release "$lib.dll"))
}
$data=[Ambermoon.Data.Legacy.GameData]::new([Ambermoon.Data.Legacy.GameData+LoadPreference]::ForceExtracted,$null,$false)
$data.Load($Raw)
$ending=$data.OutroData
if (!$ending) { throw 'The original Ambermoon_extro data is missing.' }
$pictures=@($ending.GraphicInfos.Values | Sort-Object GraphicIndex | ForEach-Object {
    $g=$ending.Graphics[$_.GraphicIndex]
    [ordered]@{Width=$_.Width;Height=$_.Height;Indices=[Convert]::ToBase64String($g.Data);
        Palette=[Convert]::ToBase64String($ending.OutroPalettes[$_.PaletteIndex].Data)}
})
function FontData($glyphs,$width,$height,$space) {
    $advances=[int[]]::new(96)
    $advances[0]=$space
    $pixels=[byte[]]::new(96*$width*$height)
    foreach($entry in $glyphs.GetEnumerator()) {
        $i=[int]$entry.Key-32
        $advances[$i]=$entry.Value.Advance
        [Array]::Copy($entry.Value.Graphic.Data,0,$pixels,$i*$width*$height,$width*$height)
    }
    return [ordered]@{Width=$width;Height=$height;Advances=$advances;Mask=[Convert]::ToBase64String($pixels)}
}
$variants=@($ending.OutroActions.GetEnumerator() | Sort-Object { [int]$_.Key } | ForEach-Object {
    $actions=@(foreach($a in $_.Value) {
        [int]$pic=if($null -eq $a.ImageOffset){-1}else{$ending.GraphicInfos[$a.ImageOffset].GraphicIndex}
        [int]$line=if($null -eq $a.TextIndex){-1}else{$a.TextIndex}
        ,([int[]]@([int]$a.Command,$pic,$line,[int]$a.LargeText,$a.TextDisplayX,$a.ScrollAmount))
    })
    ,$actions
})
$record=[ordered]@{Pictures=$pictures;Texts=@($ending.Texts);Fonts=@((FontData $ending.Glyphs 16 11 6),(FontData $ending.LargeGlyphs 32 22 10));Variants=$variants}
$bytes=[Text.Encoding]::UTF8.GetBytes(($record | ConvertTo-Json -Compress -Depth 7))
$file=[IO.File]::Create((Join-Path $port 'game/art/combat/epilogue.bin'))
try {
    $zip=[IO.Compression.GZipStream]::new($file,[IO.Compression.CompressionLevel]::Optimal)
    try { $zip.Write($bytes,0,$bytes.Length) } finally { $zip.Dispose() }
} finally { $file.Dispose() }
Write-Output "Exported $($variants.Count) original endings, $($pictures.Count) pictures and $($ending.Texts.Count) lines."
