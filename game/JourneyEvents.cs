using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

internal sealed record JourneyTile(int Map,int X,int Y,int Front,int? Back=null);
internal sealed record JourneyEventSave(Dictionary<int,bool> EventBits,Dictionary<int,bool> CharacterBits,JourneyTile[] Tiles);

// Event and character IDs use the same zero-based bit offsets as the release save.
// The atlas remains immutable; only maps with a saved change need an adjusted view.
internal sealed class JourneyEvents
{
    readonly Dictionary<int,bool> _events=new(), _characters=new();
    readonly Dictionary<(int Map,Vector2I Cell),JourneyTile> _tiles=new();
    readonly Dictionary<int,WorldMap> _views=new();
    internal event Action? Changed;
    int _batchDepth;
    bool _dirty;
    internal IDisposable Batch() { _batchDepth++; return new ChangeBatch(this); }
    sealed class ChangeBatch(JourneyEvents owner) : IDisposable
    {
        public void Dispose()
        {
            if (--owner._batchDepth==0 && owner._dirty) owner.NotifyChanged();
        }
    }
    void NotifyChanged()
    {
        _dirty=_batchDepth>0;
        if (!_dirty) Changed?.Invoke();
    }
    internal bool EventDisabled(int map,int entry,bool initiallyDisabled=false) =>
        _events.GetValueOrDefault((map-1)*64+entry-1,initiallyDisabled);
    internal bool CharacterHidden(int map,int slot,bool initiallyHidden) =>
        _characters.GetValueOrDefault((map-1)*32+slot,initiallyHidden);
    internal int Front(int map,Vector2I cell,int original) => _tiles.GetValueOrDefault((map,cell))?.Front??original;
    internal void SetEventBit(int encoded,bool disabled) => _events[encoded]=disabled;
    internal void SetCharacterBit(int encoded,bool hidden)
    {
        if (_characters.TryGetValue(encoded,out bool current) && current==hidden) return;
        _characters[encoded]=hidden;
        _views.Remove(1+encoded/32);
        NotifyChanged();
    }
    internal void SyncSpannenbergBandits()
    {
        // Making peace with Nagier (or defeating him after declining) disables Map 276 Entry 28
        // and Spannenberg's random shadow ambushes (Map 263 Entry 36), leaving hostile Nagier
        // (Map 276 slot 5 / 0-based 4) hidden. Also clear Spannenberg's alley bandit ambush
        // (Entry 35) and street bandit patrols (slots 3..7 / 0-based 2..6), leaving cemetery undead (slot 1) untouched.
        if (!EventDisabled(276,28) || !EventDisabled(263,36) || !CharacterHidden(276,4,true)) return;
        SetEventBit((263-1)*64+35-1,true);
        for (int slot=2;slot<=6;slot++) SetCharacterBit((263-1)*32+slot,true);
    }
    internal void SetFront(int map,Vector2I cell,int front)
    {
        var source=WorldAtlas.Map(map);
        if (!source.Contains(cell) || !WorldTileChanges.Contains(source,front)) return;
        var current=_tiles.GetValueOrDefault((map,cell));
        var changed=new JourneyTile(map,cell.X,cell.Y,front);
        if (source.Front.Length!=0) changed=WorldTileChanges.Overhead(source,changed,current);
        if (current==changed) return;
        _tiles[(map,cell)]=changed;
        _views.Remove(map);
        NotifyChanged();
    }
    internal WorldMap Apply(WorldMap original)
    {
        if (_views.TryGetValue(original.Id,out var result)) return result;
        var changes=_tiles.Where(p=>p.Key.Map==original.Id).ToArray();
        if (changes.Length==0 && !_characters.Keys.Any(k=>1+k/32==original.Id)) return _views[original.Id]=original;
        result=original.Copy();
        if (original.Kind.Length!=0)
        {
            result.Kind=(int[])original.Kind.Clone();
            result.Element=(int[])original.Element.Clone();
            foreach (var (key,tile) in changes)
            {
                int idx=original.Index(key.Cell);
                int front=tile.Front;
                result.Kind[idx]=front==0 ? 0 : front<=100 ? 1 : 2;
                result.Element[idx]=front;
            }
        }
        else
        {
            result.Front=(int[])original.Front.Clone();
            result.Back=(int[])original.Back.Clone();
            result.Pose=(byte[])original.Pose.Clone();
            result.Walk=(byte[])original.Walk.Clone();
            foreach (var (_,tile) in changes) WorldTileChanges.ApplyOverhead(result,tile);
        }
        result.Characters=original.Characters.Select(c=>c.WithVisibility(CharacterHidden(original.Id,c.Slot-1,c.Hidden))).ToArray();
        return _views[original.Id]=result;
    }
    internal JourneyEventSave Capture() => new(new(_events),new(_characters),_tiles.Values.ToArray());
    internal static bool Valid(JourneyEventSave? data)
    {
        if (data==null) return true;
        return data.EventBits!=null && data.CharacterBits!=null && data.Tiles!=null &&
            data.EventBits.Keys.All(k=>k>=0 && WorldAtlas.Find(1+k/64)!=null) &&
            data.CharacterBits.Keys.All(k=>k>=0 && WorldAtlas.Find(1+k/32)!=null) &&
            data.Tiles.All(t=>t!=null && WorldAtlas.Find(t.Map)!=null && WorldTileChanges.Valid(WorldAtlas.Map(t.Map),t)) &&
            data.Tiles.DistinctBy(t=>(t.Map,t.X,t.Y)).Count()==data.Tiles.Length;
    }
    internal void Restore(JourneyEventSave? data)
    {
        using (Batch())
        {
            _events.Clear(); _characters.Clear(); _tiles.Clear(); _views.Clear();
            if (data!=null)
            {
                foreach (var (k,v) in data.EventBits) _events[k]=v;
                foreach (var (k,v) in data.CharacterBits) _characters[k]=v;
                foreach (var t in data.Tiles)
                {
                    var map=WorldAtlas.Map(t.Map);
                    _tiles[(t.Map,new(t.X,t.Y))]=map.Front.Length!=0 && !t.Back.HasValue ? WorldTileChanges.Overhead(map,t,null) : t;
                }
            }
            SyncSpannenbergBandits();
            NotifyChanged();
        }
    }
}
