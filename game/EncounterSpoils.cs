using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

internal sealed record EncounterLootSave(int Map,int Slot,int X,int Y,InventoryChestStock Stock,double DroppedAt=-1);

internal sealed class EncounterSpoils
{
    // Unlooted non-quest battle spoils despawn after 24 in-game hours (288 five-minute slots × 8s/slot).
    internal const double DespawnDuration=24*12*8;
    readonly Dictionary<(int Map,int X,int Y),EncounterLootSave> _piles=new();
    internal IEnumerable<EncounterLootSave> OnMap(int map)=>_piles.Values.Where(p=>p.Map==map);
    internal EncounterLootSave? At(int map,Vector2I cell)=>_piles.GetValueOrDefault((map,cell.X,cell.Y));

    internal EncounterLootSave Drop(int map,int actorSlot,Vector2I cell,IReadOnlyList<InventorySlot> items,int gold,int food,double elapsed=-1)
    {
        // Two patrols can reach the same field. Both sets of spoils must be
        // accessible from the one marker, including when a pack is already full.
        if (At(map,cell) is {} previous)
        {
            actorSlot=previous.Slot;
            items=items.Concat(previous.Stock.Slots.Where(i=>!i.Empty)).ToArray();
            gold+=previous.Stock.Gold;
            food+=previous.Stock.Food;
        }
        var merged=CombatBattle.MergeLoot(items);
        int size=Math.Max(24,6*((merged.Length+5)/6));
        var slots=new InventorySlot[size];
        for(int i=0;i<merged.Length;i++) slots[i]=merged[i];
        var pile=new EncounterLootSave(map,actorSlot,cell.X,cell.Y,new(slots,gold,food),elapsed);
        if (!Empty(pile)) _piles[(map,cell.X,cell.Y)]=pile;
        return pile;
    }

    static bool Empty(EncounterLootSave p)=>p.Stock.Gold==0 && p.Stock.Food==0 && p.Stock.Slots.All(s=>s.Empty);
    static bool ContainsImportantItem(EncounterLootSave p)=>
        p.Stock.Slots.Any(s=>!s.Empty && Items.Exists(s.Id) && (Items.Get(s.Id).Flags & 2)==0);

    internal bool PruneExpired(double now)
    {
        if (_piles.Count==0 || !double.IsFinite(now)) return false;
        bool removedAny=false;
        List<(int Map,int X,int Y)>? expired=null;
        List<((int Map,int X,int Y) Key,EncounterLootSave Updated)>? stamped=null;
        foreach (var (key,pile) in _piles)
        {
            if (pile.DroppedAt<0)
            {
                // Legacy saves or calls without an explicit timestamp start their 24h clock from now.
                (stamped??=new()).Add((key,pile with {DroppedAt=now}));
                continue;
            }
            if (now-pile.DroppedAt>=DespawnDuration && !ContainsImportantItem(pile))
            {
                (expired??=new()).Add(key);
                removedAny=true;
            }
        }
        if (stamped!=null)
            foreach (var (key,updated) in stamped) _piles[key]=updated;
        if (expired!=null)
            foreach (var key in expired) _piles.Remove(key);
        return removedAny;
    }

    internal void Update(EncounterLootSave pile,InventoryChestStock stock,double? touchedAt=null)
    {
        var key=(pile.Map,pile.X,pile.Y);
        pile=pile with {Stock=stock,DroppedAt=touchedAt ?? pile.DroppedAt};
        if (Empty(pile)) _piles.Remove(key);
        else _piles[key]=pile;
    }
    internal EncounterLootSave[] Capture()=>_piles.Values.Select(Clone).ToArray();
    static EncounterLootSave Clone(EncounterLootSave p)=>p with {Stock=p.Stock with {Slots=(InventorySlot[])p.Stock.Slots.Clone()}};
    internal static bool Valid(EncounterLootSave[]? piles)=>piles==null || piles.All(p=>p!=null &&
        double.IsFinite(p.DroppedAt) &&
        WorldAtlas.Find(p.Map)!=null && WorldAtlas.Map(p.Map).Contains(new(p.X,p.Y)) &&
        SourceExists(WorldAtlas.Map(p.Map),p.Slot) &&
        p.Stock is {Gold:>=0,Food:>=0} && p.Stock.Slots is {Length:>=24} &&
        p.Stock.Slots.Length%6==0 && p.Stock.Slots.All(s=>s.Empty ? s==default : Items.Exists(s.Id) &&
            s.Amount is >=1 and <=99 && s.Flags is >=0 and <=255 && s.Charges is >=0 and <=255))
        && piles.DistinctBy(p=>(p.Map,p.X,p.Y)).Count()==piles.Length;
    static bool SourceExists(WorldMap map,int slot)=>slot>0 ? map.Characters.Any(a=>a.Type=="Monster" && a.Slot==slot) :
        (uint)~slot<map.Events.Length && map.Events[~slot].Type=="StartBattle";
    internal void Restore(EncounterLootSave[]? piles)
    {
        _piles.Clear();
        foreach (var pile in piles??[]) _piles.Add((pile.Map,pile.X,pile.Y),Clone(pile));
    }
}
