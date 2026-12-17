using System;
using Godot;

internal static class ResidentGait
{
    internal static int Frame(int frames,float progress)
    {
        if (progress<=0 || frames==1) return frames/2;
        int cycle=2*(frames-1);
        int phase=(frames/2 + (int)(progress*2*cycle))%cycle;
        return Math.Abs(frames-1-phase);
    }

    // Centre an adjacent step on the original schedule change. The visible
    // person crosses the tile boundary just as interaction changes cell.
    internal static (Vector2 Feet,float Phase) Scheduled(WorldActor actor,WorldMap map,int slot,double elapsed,bool diagonal=false)
    {
        Vector2I cell=actor.At(slot);
        double time=elapsed%8;
        if (actor.Path is not {Length:288} || time is >=1 and <=7) return (cell,0);
        Vector2I from = time<1 ? actor.At((slot+287)%288) : cell;
        Vector2I to = time<1 ? cell : actor.At((slot+1)%288);
        var distance=(from-to).LengthSquared();
        if (!map.Contains(from) || !map.Contains(to) || distance<1 || distance>(diagonal ? 2 : 1)) return (cell,0);
        float progress=(float)((time<1 ? time+1 : time-7)/2);
        return (((Vector2)from).Lerp(to,progress),progress);
    }
}
