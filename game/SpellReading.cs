using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;
using static Interface;

public partial class Expedition
{
    static readonly EditionResource<Dictionary<string,string[]>> MapColours=new(()=>
        JsonSerializer.Deserialize<Dictionary<string,string[]>>(FileAccess.GetFileAsString(CampaignEdition.Path("res://art/interface/map-colours.json")))!);

    void OpenSpellReading(int spell)
    {
        var place = WorldAtlas.Find(MapId)!;
        var here = (Vector2I)CurrentFeet.Floor();
        string heading = spell == 66 ? "Map view" : "Magical compass";
        var (stage, w, h, _) = BeginStoneOverlay(
            "spell-reading",
            heading,
            Items.Title(place.Name),
            activeRailId: SelectedMemberId,
            onResize: () => OpenSpellReading(spell));

        int pw = Math.Min(w - 28, 660), ph = Math.Min(h - 24, 486);
        var panel = StoneUi.Panel(stage, (w - pw) / 2, (h - ph) / 2, pw, ph, inset: false, brass: true);
        StoneUi.Heading(panel, heading, 22, 16, pw - 44, 26, 14, StoneUi.Amber);
        StoneUi.Rule(panel, 22, 48, pw - 44);

        int wellH = Math.Max(220, ph - 176);
        var well = StoneUi.Well(panel, 22, 58, pw - 44, wellH);
        int ww = pw - 44;

        if (spell == 66)
        {
            using var image = ReadSpellMap(place, here);
            Put(well, new TextureRect
            {
                Name = "SpellMap",
                Texture = ImageTexture.CreateFromImage(image),
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                TextureFilter = TextureFilterEnum.Nearest
            }, 10, 10, ww - 20, wellH - 20);
            StoneUi.Body(panel, GameText.F($"{Items.Title(place.Name)}   ·   Party at ({here.X + 1},{here.Y + 1})"),
                22, 58 + wellH + 12, ww, 34, 15, StoneUi.Ivory, wrap: false, translate: false,
                align: HorizontalAlignment.Center, valign: VerticalAlignment.Center);
        }
        else
        {
            float angle = ExplorationHeading;
            int bearing = Mathf.PosMod(Mathf.RoundToInt(angle / (Mathf.Pi / 4)), 8);
            string[] names = ["North", "Northeast", "East", "Southeast", "South", "Southwest", "West", "Northwest"];
            int compSz = Math.Min(196, wellH - 24);
            Picture(well, "res://art/interface/magical-compass.png", (ww - compSz) / 2, (wellH - compSz) / 2, compSz, compSz);
            StoneUi.Heading(well, BearingStrip.Bearing(bearing), (ww - 160) / 2, (wellH - 36) / 2, 160, 36, 21,
                StoneUi.Ivory, HorizontalAlignment.Center, translate: false);
            string direction = GameText.German ? GameText.T(names[bearing]) : names[bearing].ToLowerInvariant();
            var line = StoneUi.Body(panel, GameText.F($"Facing {direction}"), 22, 58 + wellH + 12, ww, 34, 16,
                StoneUi.Amber, wrap: false, translate: false, align: HorizontalAlignment.Center, valign: VerticalAlignment.Center);
            line.Name = "CompassBearing";
        }

        _primary = DrawFieldMagic;
        StoneUi.BarButton(panel, "Return   Esc", (pw - 196) / 2, ph - 54, 196, 38, DrawFieldMagic, accent: true);
    }

    Image ReadSpellMap(WorldPlace place,Vector2I here)
    {
        var baseMap=WorldAtlas.Map(MapId);
        int width=place.Surface ? 72 : Math.Min(72,baseMap.Width);
        int height=place.Surface ? 56 : Math.Min(56,baseMap.Height);
        var first=here-new Vector2I(width/2,height/2);
        if(!place.Surface) first=first.Clamp(Vector2I.Zero,new(baseMap.Width-width,baseMap.Height-height));
        var maps=new Dictionary<int,(WorldMap Map,Dictionary<int,Color> Colours)>();
        var result=Image.CreateEmpty(width*2,height*2,false,Image.Format.Rgb8);
        for(int y=0;y<height;y++)
        for(int x=0;x<width;x++)
        {
            var tile=first+new Vector2I(x,y);
            int mapId=MapId;
            if(!baseMap.Contains(tile))
            {
                var offset=new Vector2I(Mathf.FloorToInt((float)tile.X/baseMap.Width),Mathf.FloorToInt((float)tile.Y/baseMap.Height));
                mapId=WorldAtlas.Adjacent(place,offset)!.Value;
                tile=new(Mathf.PosMod(tile.X,baseMap.Width),Mathf.PosMod(tile.Y,baseMap.Height));
            }
            if(!maps.TryGetValue(mapId,out var bank))
            {
                var map=Journal.Events.Apply(WorldAtlas.Map(mapId));
                var kind=place.Is3D?"3d":place.Surface?"surface":"2d";
                var palette=MapColours.Value[$"{kind}-{map.Palette}"].Select(v=>new Color(v)).ToArray();
                var lookup=place.Is3D
                    ? WorldAtlas.Read<WorldLab>($"labs/{map.Labdata}-{map.Palette}.json").Walls.ToDictionary(v=>v.Index,v=>palette[v.ColorIndex%16])
                    : WorldAtlas.Read<WorldTiles>($"tiles/{map.Tileset}-{map.Palette}.json").Icons.ToDictionary(v=>v.Index,v=>palette[v.ColorIndex%16]);
                lookup[0]=palette[0];
                maps[mapId]=bank=(map,lookup);
            }
            int i=bank.Map.Index(tile);
            int ground=place.Is3D ? (bank.Map.Kind[i]==2 ? bank.Map.Element[i] : 0) : bank.Map.Back[i];
            var colour=bank.Colours.GetValueOrDefault(ground,bank.Colours[0]);
            result.FillRect(new(2*x,2*y,2,2),colour);
            if(!place.Is3D && bank.Map.Front[i]!=0 && bank.Colours.TryGetValue(bank.Map.Front[i],out var front))
            {
                result.SetPixel(2*x+1,2*y,front);
                result.SetPixel(2*x,2*y+1,front);
            }
        }
        var mark=(here-first)*2;
        result.FillRect(new(mark.X-2,mark.Y,6,2),Colors.Black);
        result.FillRect(new(mark.X,mark.Y-2,2,6),Colors.Black);
        result.FillRect(new(mark.X-1,mark.Y,4,1),Gold);
        result.FillRect(new(mark.X,mark.Y-1,1,4),Gold);
        return result;
    }
}
