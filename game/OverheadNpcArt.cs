using System;
using System.Collections.Generic;
using Godot;

internal sealed record OverheadGroup(int First,int Count);
internal sealed record OverheadBank(int Columns,Dictionary<int,OverheadGroup[]> Banks,Dictionary<int,int[]> Flags);

internal static class OverheadNpcArt
{
    static readonly EditionResource<OverheadBank> Data=new(()=>WorldAtlas.Read<OverheadBank>("npc2d.json"));

    internal static Rect2 Region(int bank,int graphic,int map,int slot,Vector2I cell,int tick,Texture2D atlas)
    {
        var data=Data.Value;
        var group=data.Banks[bank][graphic];
        int frame=group.First+Phase(map,slot,cell,tick,group.Count);
        int width=atlas.GetWidth()/data.Columns;
        return new Rect2(frame%data.Columns*width,frame/data.Columns*width*2,width,width*2);
    }

    internal static int Phase(int map,int slot,Vector2I cell,int tick,int count)
    {
        if (count<=1 || tick<2) return 0;
        int flags=Data.Value.Flags[map][slot-1];
        int period=(flags&1)!=0 ? 2*(count-1) : count;
        int phase=tick%period;
        if ((flags&16)!=0 && phase!=0)
        {
            // The release chooses six of sixteen possible start bits (with replacement)
            // for each new cycle. Use a cosmetic seed so drawing or changing B cannot
            // affect combat rolls. A character keeps its rest cel for an unselected cycle.
            uint state=unchecked((uint)(map*102917+count*2957+tick/period*3571+flags));
            int position=(cell.X+cell.Y*11)&15, bits=0;
            for (int i=0;i<6;i++)
            {
                state=unchecked(state*1664525u+1013904223u);
                bits |= 1<<(int)(state>>28);
            }
            if ((bits&(1<<position))==0) return 0;
        }
        return phase<count ? phase : period-phase;
    }
}
