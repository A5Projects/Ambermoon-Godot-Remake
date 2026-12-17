using System.Text.Json;
using Ambermoon.Data;
using Ambermoon.Data.Enumerations;
using Ambermoon.Data.Legacy;

internal static class TransportExport
{
    internal static void Write(GameData data,SavegameData save,string output)
    {
        var maps=data.MapManager.Maps.Where(m=>m.UseTravelTypes).ToArray();
        var sets=maps.Select(m=>m.TilesetOrLabdataIndex).Distinct().ToDictionary(i=>i,i=>{
            var set=data.MapManager.GetTilesetForMap(maps.First(m=>m.TilesetOrLabdataIndex==i));
            return set.Tiles.Select(tile=>new {mask=tile.Flags.HasFlag(Tileset.TileFlags.BlockAllMovement) ? 0 : tile.AllowedTravelTypes,
                back=tile.UseBackgroundTileFlags}).ToArray();
        });
        var stored=save.TransportLocations.Where(t=>t!=null).Select(t=>new {type=t.TravelType.ToString(),map=t.MapIndex,
            x=t.Position.X-1,y=t.Position.Y-1}).ToArray();
        var calls=data.ItemManager.Items.Where(i=>i.Type==ItemType.Transportation || i.Spell is Spell.CallEagle or Spell.MountWasp || i.Type==ItemType.SpecialItem)
            .Select(i=>new {id=i.Index,mode=i.Type==ItemType.Transportation ? i.Transportation.ToString() : i.Spell switch {Spell.CallEagle=>"Eagle",Spell.MountWasp=>"Wasp",_=>""},
                special=i.Type==ItemType.SpecialItem ? i.SpecialItemPurpose.ToString() : ""}).ToArray();
        File.WriteAllText(Path.Combine(output,"transport.json"),JsonSerializer.Serialize(new{maps=maps.Select(m=>m.Index),
            noFlying=maps.Where(m=>m.Flags.HasFlag(MapFlags.NoEagleOrBroom)).Select(m=>m.Index),sets,stored,calls}));
        var provider=(IGraphicProvider)data.GraphicInfoProvider;
        var travel=provider.GetGraphics(GraphicType.TravelGfx);
        var stationary=provider.GetGraphics(GraphicType.Transports);
        foreach (int p in maps.Select(m=>(int)m.PaletteIndex).Distinct())
        {
            const int size=48,width=5*size;
            int types=travel.Count/4, height=(types+1)*size;
            var bytes=new byte[width*height];
            void Copy(Graphic g,int x,int y)
            {
                for(int row=0;row<g.Height;row++)
                    Array.Copy(g.Data,row*g.Width,bytes,(y+row)*width+x,g.Width);
            }
            for(int t=0;t<types;t++)
            for(int dir=0;dir<4;dir++)
            {
                var info=data.GetTravelGraphicInfo((TravelType)t,(Ambermoon.CharacterDirection)dir);
                Copy(travel[4*t+dir],dir*size+(int)info.OffsetX,t*size+(int)info.OffsetY);
            }
            for(int i=0;i<5;i++)
            {
                var parked=stationary[i];
                Copy(parked,i*size+(size-parked.Width)/2-2,types*size+(size-parked.Height)/2-2);
            }
            IndexedPng.Write(Path.Combine(output,$"vehicles-{p}.png"),width,height,bytes,data.GraphicInfoProvider.Palettes[p],true,true);
        }
        Console.WriteLine($"Exported native travel masks for {maps.Length} maps, {stored.Length} placed vehicles and {calls.Length} special and transportation items.");
    }
}
