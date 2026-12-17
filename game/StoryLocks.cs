using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

internal sealed record StoryLockSave(int[] Doors,int[] Chests,int[]? Relocked=null,int[]? RelockedChests=null);

internal sealed class StoryLocks
{
    internal event Action? Unlocked;
    const int Lockpick=138;
    readonly HashSet<int> _doors=new(), _chests=new(), _relocked=new(), _relockedChests=new();
    sealed record Initial(string DoorUnlockHex);
    static readonly EditionResource<byte[]> InitialDoors=new(()=>Convert.FromHexString(WorldAtlas.Read<Initial>("initial.json").DoorUnlockHex));
    internal bool ChestOpen(int id)=>_chests.Contains(id) || !_relockedChests.Contains(id) && WorldAtlas.ChestUnlocked(id-1);
    internal bool DoorOpen(int bit)=>!_relocked.Contains(bit) && (_doors.Contains(bit) ||
        (uint)(bit/8)<InitialDoors.Value.Length && (InitialDoors.Value[bit/8] & (1<<(bit%8)))!=0);
    internal void SetDoorOpen(int bit,bool open)
    {
        if (open) { _relocked.Remove(bit); _doors.Add(bit); }
        else { _doors.Remove(bit); _relocked.Add(bit); }
        if (open) Unlocked?.Invoke();
    }

    internal bool Locked(WorldEvent e)
    {
        if (e.Type=="Door") return !DoorOpen(e.DoorIndex);
        return e.Type=="Chest" && e.LockpickingChanceReduction!=0 && !ChestOpen(e.RealChestIndex);
    }

    internal bool Blocks(WorldMap map,Vector2I cell,JourneyEvents events)
    {
        if (!map.Contains(cell)) return false;
        var index=map.Event[map.Index(cell)];
        if ((uint)(index-1)>=map.EventEntries.Length ||
            events.EventDisabled(map.Id,index,Array.IndexOf(map.DisabledEntries,index)>=0)) return false;
        var e=map.Events[map.EventEntries[index-1].EventIndex];
        return e.Type=="Door" && Locked(e);
    }

    internal static int Key(WorldEvent e)=>e.KeyIndex==0 ? Lockpick:e.KeyIndex;
    internal static int KeyOwner(Quest journey,WorldEvent e)=>journey.Party.Members.FirstOrDefault(id=>
        journey.Vitals.ReadSlots(id).Any(s=>s.Id==Key(e) && s.Amount>0 && !s.Immovable));

    internal void Unlock(WorldEvent e)
    {
        if (e.Type=="Door") SetDoorOpen(e.DoorIndex,true);
        else { _relockedChests.Remove(e.RealChestIndex); _chests.Add(e.RealChestIndex); }
    }

    internal bool Use(InventoryState bag,WorldEvent e)
    {
        if (!Locked(e)) return true;
        int key=Key(e);
        var slot=Array.FindIndex(bag.Bag,s=>s.Id==key && s.Amount>0 && !s.Immovable);
        if (slot<0) return false;
        // A physical lockpick opens a keyless lock deterministically in the release.
        // Consumption follows the definition of the key, including reusable keys.
        if ((Items.Get(key).Flags & 0x10)!=0 && !bag.TakeOffered(slot,key)) return false;
        if (e.Type=="Door") SetDoorOpen(e.DoorIndex,true);
        else { _relockedChests.Remove(e.RealChestIndex); if (_chests.Add(e.RealChestIndex)) Unlocked?.Invoke(); }
        return true;
    }

    internal StoryLockSave Capture()=>new(_doors.Order().ToArray(),_chests.Order().ToArray(),_relocked.Order().ToArray(),_relockedChests.Order().ToArray());
    internal static bool Valid(StoryLockSave? s)=>s==null ||
        s.Doors!=null && s.Chests!=null && s.Doors.All(i=>i>=0 && i<128) &&
        s.Chests.All(i=>Items.Catalog.Chests.ContainsKey(i)) && (s.Relocked==null || s.Relocked.All(i=>i>=0 && i<128 && !s.Doors.Contains(i))) &&
        (s.RelockedChests==null || s.RelockedChests.All(i=>Items.Catalog.Chests.ContainsKey(i) && !s.Chests.Contains(i)));
    internal void Restore(StoryLockSave? s)
    {
        _doors.Clear(); _chests.Clear(); _relocked.Clear(); _relockedChests.Clear();
        if (s==null) return;
        _doors.UnionWith(s.Doors); _chests.UnionWith(s.Chests);
        if (s.Relocked!=null) _relocked.UnionWith(s.Relocked);
        if (s.RelockedChests!=null) _relockedChests.UnionWith(s.RelockedChests);
    }
}

public partial class Expedition
{
    bool StoryLocked(WorldEvent e)=>Journal.Locks.Locked(e);

    void RequestUnlock(WorldMap map,Vector2I cell,WorldEvent e,Action opened,Action? springTrap)
    {
        string title=e.Type=="Door" ? "Locked door":"Locked chest";
        int key=StoryLocks.Key(e);
        int owner=StoryLocks.KeyOwner(Journal,e);
        bool hasKey=owner!=0;
        string name=Items.Get(key).Title;
        bool found=false,disarmed=false;
        int locksmith=Journal.Party.Members.Where(id=>Journal.Vitals.Current(id).Hp>0)
            .OrderByDescending(id=>Journal.Vitals.Skill(id,6)).FirstOrDefault(1);
        void Opened()
        {
            if (e.Type=="Door")
            {
                if (map.Kind.Length!=0 && map.Kind[map.Index(cell)]==2)
                {
                    var lab=WorldAtlas.Read<WorldLab>($"labs/{map.Labdata}-{map.Palette}.json");
                    if (lab.Walls.Any(w=>w.Index==map.Element[map.Index(cell)] && w.AutomapType=="Wall"))
                        Journal.Events.SetFront(map.Id,cell,0);
                }
                int entry=map.Event[map.Index(cell)];
                if (e.Next==null && entry>0 && ReferenceEquals(map.Events[map.EventEntries[entry-1].EventIndex],e))
                    Journal.Events.SetEventBit((map.Id-1)*64+entry-1,true);
            }
            ClosePage();
            RefreshStoryMaps();
            opened();
        }
        void Attempt(bool disarming)
        {
            int skill=disarming ? 5 : 6;
            int chance=Math.Clamp(Journal.Vitals.Skill(locksmith,skill),0,100)-(disarming ? 0 : e.LockpickingChanceReduction);
            if (Random.Shared.Next(100)<chance)
            {
                if (disarming) { disarmed=true; Tools("The trap is disarmed."); }
                else { Journal.Locks.Unlock(e); Opened(); }
            }
            else if (!disarmed && springTrap!=null && Random.Shared.Next(100)>=Journal.Vitals.Attribute(locksmith,2))
            {
                ClosePage(); springTrap();
            }
            else Tools(disarming ? "The trap resists." : "The lock resists.");
        }
        void Tools(string message)
        {
            string note=GameText.F($"{Journal.Party.Describe(locksmith).Title} examines the lock. {GameText.T(message)}");
            ShowPage("lock-tools",title,note,null,"Pick the lock",()=>Attempt(false),
                disarmed ? "Leave" : found ? "Disarm trap" : "Find trap",()=>
                {
                    if (disarmed) ClosePage();
                    else if (found) Attempt(true);
                    else
                    {
                        found=springTrap!=null && Random.Shared.Next(100)<Journal.Vitals.Skill(locksmith,4);
                        Tools(found ? "There is a trap." : "No trap found.");
                    }
                });
        }
        Action primary=hasKey ? ()=> { if (Journal.Locks.Use(Journal.Vitals.InventoryFor(owner),e)) Opened(); } : ClosePage;
        string hint=hasKey ? GameText.F($"{Journal.Party.Describe(owner).Title} carries the {(GameText.German ? name : name.ToLowerInvariant())}.") :
            e.KeyIndex==0 ? "You can pick this lock or use a lockpick." : "This lock needs its matching key.";
        ShowPage("locked",title,hint,null,hasKey ? GameText.F($"Use {name}") : "Close",primary,
            e.LockpickingChanceReduction<100 || springTrap!=null ? "Examine lock" : null,()=>Tools(""));
    }
}
