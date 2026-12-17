using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

// Keep the newly explored tiles separately from the original slot, including any
// unknown maps or padding it came with. One bit per tile, least significant first.
internal sealed class AutomapProgress
{
    readonly Dictionary<int,byte[]> _marks=[];
    readonly Dictionary<(int Lab,int Palette),HashSet<int>> _opaque=[];

    internal void Reveal(WorldMap map,Vector2I feet,JourneyLight light)
    {
        if(!map.Contains(feet) || light.Blind || (map.MapFlags&4)!=0 && light.Level==0) return;
        if(!_marks.TryGetValue(map.Id,out var marks))
            _marks.Add(map.Id,marks=new byte[(map.Width*map.Height+7)/8]);
        var key=(map.Labdata,map.Palette);
        if(!_opaque.TryGetValue(key,out var walls))
            _opaque[key]=walls=WorldAtlas.Read<WorldLab>($"labs/{key.Labdata}-{key.Palette}.json")
                .Walls.Where(w=>w.BlockSight).Select(w=>w.Index).ToHashSet();
        void Mark(Vector2I cell)
        {
            if(!map.Contains(cell)) return;
            int index=map.Index(cell);
            marks[index/8]|=(byte)(1<<(index%8));
        }
        for(int y=-1;y<=1;y++)
        for(int x=-1;x<=1;x++)
        {
            var p=feet+new Vector2I(x,y);
            if(!map.Contains(p)) continue;
            Mark(p);
            int i=map.Index(p);
            if(map.Kind[i]==3 || map.Kind[i]==2 && walls.Contains(map.Element[i])) continue;
            for(int offset=-1;offset<=1;offset++)
            {
                if(x!=0) Mark(p+new Vector2I(x,offset));
                if(y!=0) Mark(p+new Vector2I(offset,y));
            }
            if(x!=0 && y!=0) Mark(p+new Vector2I(x,y));
        }
    }

    internal Dictionary<int,byte[]> Capture()=>_marks.ToDictionary(p=>p.Key,p=>p.Value.ToArray());
    internal bool Any(int id)=>_marks.TryGetValue(id,out var marks) && marks.Any(b=>b!=0);
    internal bool Explored(int id,int x,int y)
    {
        if (!_marks.TryGetValue(id,out var marks)) return false;
        var map=WorldAtlas.Map(id);
        int i=x+y*map.Width;
        return (uint)i<(uint)(marks.Length*8) && (marks[i/8]&(1<<(i%8)))!=0;
    }
    internal void Restore(Dictionary<int,byte[]>? marks)
    {
        _marks.Clear();
        if(marks!=null) foreach(var (id,bits) in marks) _marks[id]=bits.ToArray();
    }
    internal static bool Valid(Dictionary<int,byte[]>? marks)=>marks==null || marks.All(p=>
        WorldAtlas.Find(p.Key) is {Is3D:true} && WorldAtlas.Map(p.Key) is {} map && p.Value?.Length==(map.Width*map.Height+7)/8);
}

internal static partial class NativeSave
{
    static Dictionary<int,byte[]> ReadAutomaps(Dictionary<string,byte[]> files)
    {
        var entries=Records(files["Automap.amb"]);
        var known=new Dictionary<int,byte[]>();
        foreach (var place in WorldAtlas.Maps)
        {
            if (!place.Is3D || place.Id>=entries.Length || !entries[place.Id].Any(b=>b!=0)) continue;
            var map=WorldAtlas.Map(place.Id);
            var marks=new byte[(map.Width*map.Height+7)/8];
            entries[place.Id].AsSpan(0,Math.Min(marks.Length,entries[place.Id].Length)).CopyTo(marks);
            known.Add(place.Id,marks);
        }
        return known;
    }
    static void MergeAutomaps(Dictionary<string,byte[]> files,Dictionary<int,byte[]>? marks)
    {
        if(marks==null || marks.Count==0) return;
        Require(AutomapProgress.Valid(marks),"Invalid Godot automap dimensions.");
        var entries=Records(files["Automap.amb"]);
        int last=marks.Keys.Max();
        if(last>=entries.Length)
        {
            int old=entries.Length;
            Array.Resize(ref entries,last+1);
            for(int i=old;i<entries.Length;i++) entries[i]=[];
        }
        foreach(var (id,bits) in marks)
        {
            // Preserve a legacy record's size and padding until its first new discovery.
            if (!bits.Where((v,i)=>i>=entries[id].Length ? v!=0 : (v&~entries[id][i])!=0).Any()) continue;
            if (entries[id].Length<bits.Length) Array.Resize(ref entries[id],bits.Length);
            for(int i=0;i<bits.Length;i++) entries[id][i]|=bits[i];
        }
        files["Automap.amb"]=Container(entries);
    }
}
