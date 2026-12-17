using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

internal sealed record EncounterLootSave(int Map,int Slot,int X,int Y,InventoryChestStock Stock);

internal sealed class EncounterSpoils
{
    readonly Dictionary<(int Map,int X,int Y),EncounterLootSave> _piles=new();
    internal IEnumerable<EncounterLootSave> OnMap(int map)=>_piles.Values.Where(p=>p.Map==map);
    internal EncounterLootSave? At(int map,Vector2I cell)=>_piles.GetValueOrDefault((map,cell.X,cell.Y));

    internal EncounterLootSave Drop(int map,int actorSlot,Vector2I cell,IReadOnlyList<InventorySlot> items,int gold,int food)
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
        int size=Math.Max(24,6*((items.Count+5)/6));
        var slots=new InventorySlot[size];
        for(int i=0;i<items.Count;i++) slots[i]=items[i];
        var pile=new EncounterLootSave(map,actorSlot,cell.X,cell.Y,new(slots,gold,food));
        if (!Empty(pile)) _piles[(map,cell.X,cell.Y)]=pile;
        return pile;
    }

    static bool Empty(EncounterLootSave p)=>p.Stock.Gold==0 && p.Stock.Food==0 && p.Stock.Slots.All(s=>s.Empty);
    internal void Update(EncounterLootSave pile,InventoryChestStock stock)
    {
        var key=(pile.Map,pile.X,pile.Y);
        pile=pile with {Stock=stock};
        if (Empty(pile)) _piles.Remove(key);
        else _piles[key]=pile;
    }
    internal EncounterLootSave[] Capture()=>_piles.Values.Select(Clone).ToArray();
    static EncounterLootSave Clone(EncounterLootSave p)=>p with {Stock=p.Stock with {Slots=(InventorySlot[])p.Stock.Slots.Clone()}};
    internal static bool Valid(EncounterLootSave[]? piles)=>piles==null || piles.All(p=>p!=null &&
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
