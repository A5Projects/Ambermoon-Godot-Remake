param([string]$Raw,[switch]$Advanced)
# Original conversation frame from the same English executable and Layouts.amb as the playable maps.
$ErrorActionPreference = 'Stop'
$port = Split-Path (Split-Path $PSScriptRoot)
$workspace = Split-Path $port
$art=if($Advanced){ Join-Path $port 'game/art/advanced' } else { Join-Path $port 'game/art' }

foreach ($lib in 'Ambermoon.Common','Ambermoon.Data.Common','SonicArranger','Ambermoon.Data.Legacy') {
    [void][Reflection.Assembly]::LoadFrom((Join-Path $workspace "Ambermoon-immersive-ui/$lib.dll"))
}
if (!$Raw) {
    $campaign=if($Advanced){'advanced-english'} else {'original-1.22-english'}
    $Raw=Join-Path $workspace ('.tools/ambermoon-port-data/d5c0c68417e9cdb3f7f960febdf4b29cf386668269e563aaaa40188c28eba62a/'+$campaign)
}
$data = [Ambermoon.Data.Legacy.GameData]::new([Ambermoon.Data.Legacy.GameData+LoadPreference]::ForceExtracted,$null,$false)
$data.Load($raw)
$provider = $data.GraphicInfoProvider
$frame = $provider.GetGraphics([Ambermoon.Data.GraphicType]::Layout)[7]
$palette = $provider.Palettes[[int]$provider.PrimaryUIPaletteIndex]
$bitmap = [Drawing.Bitmap]::new($frame.Width,$frame.Height)
try {
    for ($y=0; $y -lt $frame.Height; ++$y) {
        for ($x=0; $x -lt $frame.Width; ++$x) {
            $i = $frame.Data[$x+$y*$frame.Width]
            if ($i -eq 0) { continue }
            $offset = ($i % 32)*4
            $bitmap.SetPixel($x,$y,[Drawing.Color]::FromArgb(255,$palette.Data[$offset],$palette.Data[$offset+1],$palette.Data[$offset+2]))
        }
    }
    $bitmap.Save((Join-Path $art 'inventory/conversation.png'),[Drawing.Imaging.ImageFormat]::Png)
} finally { $bitmap.Dispose() }
$speakers = Get-Content -Raw (Join-Path $art 'interface/npcs.json') | ConvertFrom-Json
$profiles = foreach ($speaker in $speakers) {
    $character = $data.CharacterManager.GetNPC([uint32]$speaker.id)
    [ordered]@{
        id=$speaker.id; race=[string]$character.Race; gender=[string]$character.Gender
        vocation=[string]$character.Class; level=[int]$character.Level
        languages=[int]$character.SpokenLanguages; extendedLanguages=[int]$character.SpokenExtendedLanguages
        age=[int]$character.Attributes[[Ambermoon.Data.Attribute]::Age].CurrentValue
    }
}
[IO.File]::WriteAllText((Join-Path $art 'inventory/speakers.json'),(ConvertTo-Json -Compress $profiles))
