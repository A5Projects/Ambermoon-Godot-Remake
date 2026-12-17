using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;

internal enum JournalStatus { Inactive,Active,Blocked,Completed }
internal sealed record StageRule(bool Activation,bool Count,Func<CampaignJournal,int> Value);
internal sealed record CampaignStage(string Group,string GroupTitle,string Key,string Title,string Source,int Amount,bool Final,
    bool InitiallyActive,bool Previous,bool Next,string[] Requires,string[] OnActivate,string[] OnComplete,StageRule[] Rules);
internal sealed record JournalProgress(string Key,JournalStatus Status,int Count);
internal sealed record CampaignJournalSave(JournalProgress[] Stages,int[] Visited,int[] Entered,int[] Specials,string[][] Requirements);

internal sealed class CampaignJournal(Quest quest)
{
    static readonly CampaignStage[] AdvancedStages=[..CampaignQuestData.Stages,..AdvancedCampaignQuestData.Stages];
    sealed record StageText(string GroupTitle,string Title,string Source);
    static readonly Lazy<CampaignStage[]> GermanStages=new(() =>
    {
        var labels=JsonSerializer.Deserialize<Dictionary<string,StageText>>(
            Godot.FileAccess.GetFileAsString(CampaignEdition.GermanArt+"journal.json"))!;
        return AdvancedStages.Select(s=> {
            var text=labels[s.Key];
            return s with {GroupTitle=text.GroupTitle,Title=text.Title,Source=text.Source};
        }).ToArray();
    });
    internal static IReadOnlyList<CampaignStage> Stages=>CampaignEdition.German ? GermanStages.Value :
        CampaignEdition.Advanced ? AdvancedStages : CampaignQuestData.Stages;
    internal static IEnumerable<(int Word,string Partner,int Id,int Flag)> KeywordSources=>CampaignEdition.Advanced
        ? CampaignQuestData.KeywordSources.Concat(AdvancedCampaignQuestData.KeywordSources) : CampaignQuestData.KeywordSources;
    static readonly EditionResource<Dictionary<string,int>> StageIndices=new(()=>Stages.Select((s,i)=>(s.Key,i)).ToDictionary(x=>x.Key,x=>x.i));
    static Dictionary<string,int> Indices=>StageIndices.Value;
    static readonly EditionResource<HashSet<int>> LandmarkKeys=new(()=>(CampaignEdition.Advanced
        ? CampaignQuestData.Places.Concat(AdvancedCampaignQuestData.Places) : CampaignQuestData.Places).Select(p=>PlaceKey(p.Map,p.X,p.Y)).ToHashSet());
    static HashSet<int> Landmarks=>LandmarkKeys.Value;
    readonly Dictionary<(int Map,int Slot),bool> DefaultHidden=new();
    readonly Dictionary<(int Map,int Entry),bool> DefaultEvents=new();
    readonly JournalStatus[] _states=Stages.Select(s=>s.InitiallyActive?JournalStatus.Active:JournalStatus.Inactive).ToArray();
    readonly int[] _counts=new int[Stages.Count];
    readonly HashSet<int> _visited=[],_entered=[],_specials=[];
    readonly HashSet<(int Target,int Required)> _needs=[];
    readonly Dictionary<int,int> _itemCounts=new();
    WorldEvent? _executing;
    bool _updating,_countedItems;
    internal JournalStatus Status(CampaignStage s)=>_states[Indices[s.Key]];
    internal int Count(CampaignStage s)=>_counts[Indices[s.Key]];
    internal string? MainObjective=>Stages.FirstOrDefault(s=>s.Group=="LyramionsFaith" && Status(s)==JournalStatus.Active)?.Title;
    internal JournalStatus Group(IEnumerable<CampaignStage> stages)
    {
        var states=stages.Select(Status).ToHashSet();
        if (states.Contains(JournalStatus.Active)) return JournalStatus.Active;
        if (states.Contains(JournalStatus.Blocked)) return JournalStatus.Blocked;
        if (states.Count==1 && states.Contains(JournalStatus.Completed) || stages.Any(s=>s.Final && Status(s)==JournalStatus.Completed))
            return JournalStatus.Completed;
        return states.Contains(JournalStatus.Completed)?JournalStatus.Active:JournalStatus.Inactive;
    }

    static int PlaceKey(int map,int x,int y)=>(map<<16)|(x<<8)|y;
    internal bool Visited(int map,int x,int y)=>_visited.Contains(PlaceKey(map,x,y));
    internal bool Entered(int map)=>_entered.Contains(map);
    internal bool Special(int id)=>_specials.Contains(id);
    internal bool Word(int word)=>quest.Knows(word);
    internal bool InParty(int id)=>quest.Party.Members.Contains(id);
    internal bool Flag(int id)=>_executing is {Type:"Action",ActionType:"SetGlobalVariable"} e && e.ObjectIndex==id ? e.Value!=0:quest.Variable(id);
    internal int Item(int id)
    {
        if (!_countedItems)
        {
            _itemCounts.Clear();
            foreach (int member in quest.Party.Members)
            {
                foreach (var slot in quest.Vitals.ReadSlots(member))
                    if (!slot.Empty) _itemCounts[slot.Id]=_itemCounts.GetValueOrDefault(slot.Id)+slot.Amount;
            }
            _countedItems=true;
        }
        return _itemCounts.GetValueOrDefault(id);
    }
    internal bool EventBit(int map,int entry)
    {
        if (_executing is {Type:"Action",ActionType:"SetEventBit"} e && e.ObjectIndex==(map-1)*64+entry-1) return e.Value!=0;
        if (!DefaultEvents.TryGetValue((map,entry),out bool initial)) DefaultEvents[(map,entry)]=initial=WorldAtlas.Map(map).DisabledEntries.Contains(entry);
        return quest.Events.EventDisabled(map,entry,initial);
    }
    internal bool Hidden(int map,int slot)
    {
        if (_executing is {Type:"Action",ActionType:"SetCharacterBit"} e && e.ObjectIndex==(map-1)*32+slot-1) return e.Value!=0;
        if (!DefaultHidden.TryGetValue((map,slot),out bool initial)) DefaultHidden[(map,slot)]=initial=WorldAtlas.Map(map).Characters.FirstOrDefault(c=>c.Slot==slot)?.Hidden??false;
        return quest.Events.CharacterHidden(map,slot-1,initial);
    }
    internal bool Tile(int map,int x,int y,int front)=>
        _executing is {Type:"ChangeTile"} e && e.MapId==map && e.X==x && e.Y==y && e.FrontTileIndex==front ||
        quest.Events.Front(map,new(x-1,y-1),-1)==front;
    internal bool Door(int id)=>quest.Locks.DoorOpen(id);
    internal bool Chest(int id)=>quest.Locks.ChestOpen(id);
    internal bool Antidote=>Item(253)>0 || Flag(34);
    internal bool MadmanKilled=>EventBit(267,6) && !Flag(29);
    internal bool WindgateRepaired=>Enumerable.Range(115,12).Any(id=>id!=119 && Flag(id));

    internal void Refresh(WorldEvent? e=null)
    {
        if (_updating) return;
        _updating=true; _executing=e; _countedItems=false;
        try
        {
            for(int i=0;i<Stages.Count;i++)
            {
                var s=Stages[i];
                if (_states[i]==JournalStatus.Completed) continue;
                foreach (var rule in s.Rules)
                {
                    if (rule.Activation && _states[i]!=JournalStatus.Inactive) continue;
                    int amount=rule.Value(this);
                    int threshold=rule.Count && !rule.Activation?s.Amount:1;
                    if (threshold>1) _counts[i]=Math.Max(_counts[i],Math.Min(threshold,amount));
                    if (amount<threshold) continue;
                    Change(i,rule.Activation?JournalStatus.Active:JournalStatus.Completed);
                    if (_states[i]==JournalStatus.Completed) break;
                }
            }
        }
        finally { _updating=false; _executing=null; }
    }

    void Change(int i,JournalStatus status)
    {
        var previous=_states[i];
        if (previous==status) return;
        _states[i]=status;
        var s=Stages[i];
        if (status==JournalStatus.Active && previous==JournalStatus.Inactive)
        {
            Apply(i,s.OnActivate);
            if (i>0 && Stages[i-1].Group==s.Group && Stages[i-1].Next) Change(i-1,JournalStatus.Completed);
            UpdateBlock(i);
        }
        if (status!=JournalStatus.Completed) return;
        _counts[i]=s.Amount;
        Apply(i,s.OnComplete);
        for(int j=0;j<_states.Length;j++) UpdateBlock(j);
        if (i+1<_states.Length && Stages[i+1].Group==s.Group && Stages[i+1].Previous && _states[i+1]!=JournalStatus.Completed)
            Change(i+1,JournalStatus.Active);
    }
    void UpdateBlock(int i)
    {
        if (_states[i] is not (JournalStatus.Active or JournalStatus.Blocked)) return;
        bool blocked=Stages[i].Requires.Any(key=>_states[Indices[key]]!=JournalStatus.Completed) ||
            _needs.Any(n=>n.Target==i && _states[n.Required]!=JournalStatus.Completed);
        _states[i]=blocked?JournalStatus.Blocked:JournalStatus.Active;
    }
    void Apply(int stage,string[] changes)
    {
        foreach (var change in changes)
        {
            if (change=="HideAmuletSteps")
            {
                for(int i=0;i<Stages.Count;i++)
                    if (Stages[i].Group=="Madman" && i!=stage && Stages[i].Key!="Madman_VisitTheMadman" && _states[i]!=JournalStatus.Completed)
                        Change(i,JournalStatus.Inactive);
                continue;
            }
            var pair=change.Split(':');
            if (pair[0]=="Set") { quest.SetVariable(int.Parse(pair[1])); continue; }
            int other=Indices[pair[1]];
            switch(pair[0])
            {
                case "Complete": Change(other,JournalStatus.Completed); break;
                case "CompleteActive" when _states[other]!=JournalStatus.Inactive: Change(other,JournalStatus.Completed); break;
                case "Hide" when _states[other] is JournalStatus.Active or JournalStatus.Blocked: Change(other,JournalStatus.Inactive); break;
                case "Activate" when _states[other]==JournalStatus.Inactive: Change(other,JournalStatus.Active); break;
                case "Requires": _needs.Add((other,stage)); UpdateBlock(other); break;
            }
        }
    }
    internal void Visit(int map,Vector2I cell)
    {
        int key=PlaceKey(map,cell.X+1,cell.Y+1);
        bool fresh=map is 346 or 436 or 437 && _entered.Add(map);
        if (Landmarks.Contains(key)) fresh|=_visited.Add(key);
        if (fresh) Refresh();
    }
    internal void ActivateSpecial(int id) { if (id==134 && _specials.Add(id)) Refresh(); }
    internal CampaignJournalSave Capture()
    {
        Refresh();
        return new(Stages.Select((s,i)=>new JournalProgress(s.Key,_states[i],_counts[i])).Where(p=>p.Status!=JournalStatus.Inactive || p.Count>0).ToArray(),
            _visited.Order().ToArray(),_entered.Order().ToArray(),_specials.Order().ToArray(),
            _needs.Select(n=>new[]{Stages[n.Target].Key,Stages[n.Required].Key}).ToArray());
    }
    internal static bool Valid(CampaignJournalSave? s)=>s==null || s.Stages!=null && s.Visited!=null && s.Entered!=null && s.Specials!=null && s.Requirements!=null &&
        s.Stages.DistinctBy(p=>p?.Key).Count()==s.Stages.Length && s.Stages.All(p=>p!=null && Indices.TryGetValue(p.Key,out int i) &&
            Enum.IsDefined(p.Status) && p.Count>=0 && p.Count<=Stages[i].Amount) && s.Visited.All(Landmarks.Contains) &&
        s.Entered.All(m=>m is 346 or 436 or 437) && s.Specials.All(id=>id==134) &&
        s.Requirements.All(a=>a is {Length:2} && a.All(k=>k!=null && Indices.ContainsKey(k)));
    internal void Restore(CampaignJournalSave? save)
    {
        for(int i=0;i<_states.Length;i++) _states[i]=Stages[i].InitiallyActive?JournalStatus.Active:JournalStatus.Inactive;
        Array.Clear(_counts); _needs.Clear(); _visited.Clear(); _entered.Clear(); _specials.Clear();
        if (save!=null)
        {
            foreach(var p in save.Stages) { int i=Indices[p.Key]; _states[i]=p.Status; _counts[i]=p.Count; }
            _visited.UnionWith(save.Visited); _entered.UnionWith(save.Entered); _specials.UnionWith(save.Specials);
            foreach(var pair in save.Requirements) _needs.Add((Indices[pair[0]],Indices[pair[1]]));
        }
        else
        {
            _countedItems=false;
            foreach(int key in Landmarks)
                if(quest.Automap.Explored(key>>16,(key>>8)&255,key&255)) _visited.Add(key);
            foreach(int id in new[]{346,436,437})
                if(quest.Automap.Any(id)) _entered.Add(id);
            if (quest.Automap.Any(437)) quest.SetVariable(8177);
            if (quest.Travel.CanWindGate) _specials.Add(134);
            if (!Flag(8171))
            {
                foreach(var source in KeywordSources)
                    if (Word(source.Word) && (source.Word!=80 || !Flag(53) || Word(81) || Flag(129))) quest.SetVariable(source.Flag);
                quest.SetVariable(8171);
            }
            if (Item(402)>0 || Chest(131)) quest.SetVariable(8188);
            if (Item(401)>0 || Chest(130)) quest.SetVariable(8187);
            if (Flag(11) || Flag(255)) { quest.SetVariable(8191); quest.SetVariable(8186); }
            if (Item(381)>0 || Item(384)>0 || Chest(116)) quest.SetVariable(8154);
        }
        Refresh();
    }
}
