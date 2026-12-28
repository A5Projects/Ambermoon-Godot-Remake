using Godot;
using System;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;

internal sealed class Dialogue
{
    const string Root = "res://art/interface/";
    readonly Dictionary<int,JsonElement> _speakers;
    readonly Dictionary<int,string> _words;
    readonly Dictionary<int,JsonElement> _profiles;
    readonly Quest? _journey;
    readonly string _bedside;
    internal string Bedside =>Format(_bedside);
    string Format(string source)=>_journey?.FormatText(source)??Quest.Typeset(source);
    internal sealed record Reply(string Text, int[] Keywords, Action Acknowledge, bool EndsConversation=false,WorldExit? Passage=null,bool TakeItems=false,bool LeavesParty=false);
    internal event Action<int>? MusicRequested;
    internal int OfferPrice(int speaker,string verb)=>_speakers[speaker].GetProperty("events").EnumerateArray()
        .Where(e=>e.TryGetProperty("interaction",out var action) && action.GetString()==verb)
        .Select(e=>Number(e,"value")??0).FirstOrDefault();

    public Dialogue(Quest? journey=null)
    {
        _journey=journey;
        using var house = JsonDocument.Parse(FileAccess.GetFileAsString("res://art/house/dialogue.json"));
        _bedside=CampaignEdition.German ? WorldAtlas.Map(258).GetText(1) : house.RootElement.GetProperty("bedside").GetString()!;
        using var people = JsonDocument.Parse(FileAccess.GetFileAsString(CampaignEdition.TextPath(Root+"npcs.json")));
        _speakers = people.RootElement.EnumerateArray().ToDictionary(n => n.GetProperty("id").GetInt32(),n => n.Clone());
        using var dict = JsonDocument.Parse(FileAccess.GetFileAsString(CampaignEdition.TextPath(Root+"dictionary.json")));
        _words = dict.RootElement.EnumerateArray().ToDictionary(w => w.GetProperty("index").GetInt32(),
            w => Display(w.GetProperty("word").GetString()!));
        using var profiles = JsonDocument.Parse(FileAccess.GetFileAsString(CampaignEdition.Path(Items.Art+"speakers.json")));
        _profiles=profiles.RootElement.EnumerateArray().ToDictionary(p=>p.GetProperty("id").GetInt32(),p=>p.Clone());
        using var party = JsonDocument.Parse(FileAccess.GetFileAsString(CampaignEdition.TextPath("res://art/party/companions.json")));
        foreach (var member in party.RootElement.EnumerateArray())
        {
            int id=member.GetProperty("id").GetInt32();
            if (id>1) _profiles[-id]=_speakers[-id]=member.Clone();
        }
    }
    static string Display(string text) => Items.Title(text);
    public string Word(int id) => _words.GetValueOrDefault(id,"");
    public int? WordId(string word) => _words.Where(w => w.Value.Equals(word.Trim(),StringComparison.OrdinalIgnoreCase)).Select(w=>(int?)w.Key).FirstOrDefault();
    public int? SpeakerId(string name) => _speakers.Where(n => n.Value.GetProperty("name").GetString()!.Equals(name,StringComparison.OrdinalIgnoreCase)).Select(n=>(int?)n.Key).FirstOrDefault();
    public string Name(int id) => Display(_speakers[id].GetProperty("name").GetString()!);
    internal string? LookAt(int id)
    {
        var speaker=_speakers[id];
        if(!speaker.TryGetProperty("lookAtTextIndex",out var field)) return null;
        var texts=speaker.GetProperty("texts");
        int index=field.GetInt32();
        return (uint)index<texts.GetArrayLength() ? Format(texts[index].GetString()!) : null;
    }
    internal bool SharesLanguage(Quest state,int speaker)
    {
        var profile=_profiles[speaker];
        int languages=profile.GetProperty("languages").GetInt32(), extended=profile.GetProperty("extendedLanguages").GetInt32();
        return state.Party.Members.Any(id=>state.Vitals.Current(id).Hp>0 &&
            (((state.Vitals.Development(id).Languages | (id==1 ? state.Party.LearnedLanguages : 0)) & languages)!=0 ||
             (PartyRoster.Get(id).ExtendedLanguages & extended)!=0));
    }
    public string Profile(int id)
    {
        var p=_profiles[id];
        string Kind(string property)=>GameText.T(p.GetProperty(property).GetString()!);
        var age=GameText.F($"Age {p.GetProperty("age").GetInt32()}");
        return $"{Kind("race")}\n{Kind("gender")}\n{age}\n{Kind("vocation")} {p.GetProperty("level").GetInt32()}";
    }
    public string? Portrait(int id,bool redrawn=false)
    {
        int p = _speakers[id].GetProperty("portraitIndex").GetInt32();
        if (p == 0) return null;
        if (redrawn)
        {
            if (p == 2) return "res://art/house/redrawn_hero.png";
            if (p == 84) return "res://art/party/redrawn_valdyn.png";
            string hd = $"res://art/party/redrawn/portrait_{p:000}.png";
            if (ResourceLoader.Exists(hd)) return hd;
        }
        return CampaignEdition.Path(id<0 ? $"res://art/party/portrait_{p:000}.png" : Root+$"portraits/portrait_{p:000}.png");
    }

    public Reply Resolve(Quest state,int speaker,string interaction,int word=0,int bagIndex=-1,int owner=1,int activeMember=1)
    {
        var npc = _speakers[speaker];
        var events = npc.GetProperty("events");
        var texts = npc.GetProperty("texts");
        var lines = new List<string>();
        var words = new List<int>();
        var changes = new Dictionary<int,bool>();
        var characters = new Dictionary<int,bool>();
        var eventBits = new Dictionary<int,bool>();
        var rewards = new List<Action>();
        bool itemAction = interaction is "ShowItem" or "GiveItem";
        static Reply Message(string text) => new(GameText.T(text),Array.Empty<int>(),()=>{});
        if (itemAction && (!state.Party.Contains(owner) || (uint)bagIndex>=24 || state.Vitals.ReadSlots(owner)[bagIndex].Id!=word))
            return Message("Choose an item from your pack.");
        if (interaction=="JoinParty" && (speaker>=0 || state.Party.Contains(-speaker) || state.Party.Full))
            return Message(state.Party.Full ? "Your party is full." : "This companion already travels with you.");
        if (interaction=="LeaveParty" && (speaker>=0 || !state.Party.Contains(-speaker)))
            return Message("This companion is not in your party.");
        ConversationExchange? exchange=null;
        ConversationExchange Exchange()=>exchange??=new ConversationExchange(state);
        bool goldOffer=interaction=="GiveGold";
        bool resourceOffer=goldOffer || interaction=="GiveFood";
        int offerPrice=resourceOffer ? OfferPrice(speaker,interaction) : 0;
        if(resourceOffer && (offerPrice<=0 || word<offerPrice || Exchange().Funds(activeMember,goldOffer)<offerPrice))
            return Message(goldOffer ? "There is not enough gold for that offer." : "There is not enough food for that offer.");
        string partner=speaker<0 ? "PartyMember" : "NPC";
        WorldExit? passage=null;
        bool accepted = false, unsupported = false, ended = false, leavesParty = false;
        bool Hidden(int bit)
        {
            if (characters.TryGetValue(bit,out bool hidden)) return hidden;
            int map=1+(bit>>5), slot=bit&31;
            bool initial=WorldAtlas.Map(map).Characters.FirstOrDefault(a=>a.Slot==slot+1)?.Hidden ?? false;
            return state.Events.CharacterHidden(map,slot,initial);
        }
        bool EventBit(int bit)
        {
            if (eventBits.TryGetValue(bit,out bool disabled)) return disabled;
            int map=1+bit/64, entryIdx=1+bit%64;
            bool initial=WorldAtlas.Map(map).DisabledEntries.Contains(entryIdx);
            return state.Events.EventDisabled(map,entryIdx,initial);
        }
        bool SetValue(bool current,int operation)=>operation==2 ? !current : operation!=0;
        var gifts = new List<(string Type,int Id,int Amount)>();
        var entry=npc.GetProperty("eventEntries").EnumerateArray().Select(e=>events[e.GetProperty("eventIndex").GetInt32()])
            .Where(e=>e.TryGetProperty("interaction",out var verb) && verb.GetString()==interaction && e.GetProperty("value").GetInt32()==(resourceOffer ? offerPrice : word))
            .FirstOrDefault();
        bool matched=entry.ValueKind==JsonValueKind.Object;
        int? next=matched ? Number(entry,"next") : null;
        var visited = new HashSet<int>();
        while (next is int i && i >= 0 && i < events.GetArrayLength() && visited.Add(i))
        {
            var e = events[i];
            next = Number(e,"next");
            int id = Number(e,"objectIndex") ?? 0;
            bool value = Number(e,"value") != 0;
            switch (e.GetProperty("type").GetString())
            {
                case "PrintText":
                    lines.Add(state.FormatText(texts[e.GetProperty("npcTextIndex").GetInt32()].GetString()!));
                    break;
                case "Condition":
                    bool? condition = e.GetProperty("conditionType").GetString() switch {
                        "GlobalVariable" => changes.GetValueOrDefault(id,state.Variable(id)),
                        "CharacterBit" => Hidden(id),
                        "EventBit" => EventBit(id),
                        "PartyMember" => state.Party.Contains(id) &&
                            ((int)state.Vitals.Current(id).Conditions & (Number(e,"disallowedAilments")??0))==0,
                        "HasGold" => Exchange().Funds(activeMember,true)>=id,
                        "HasFood" => Exchange().Funds(activeMember,false)>=id,
                        "ItemOwned" => (exchange?.ItemCount(id)??state.PartyItemCount(id)) >= (value ? Math.Max(1,Number(e,"count") ?? 1) : 1),
                        _ => null
                    };
                    if (!condition.HasValue) { next = null; unsupported=true; }
                    else if (condition != value) next = Number(e,"falseEventIndex");
                    break;
                case "PartyMemberCondition":
                    bool? memberCondition = EvaluatePartyMemberCondition(state,e,activeMember);
                    if (!memberCondition.HasValue) { next = null; unsupported=true; }
                    else if (!memberCondition.Value) next = Number(e,"falseEventIndex");
                    break;
                case "Action" when e.GetProperty("actionType").GetString()=="AddKeyword":
                    words.Add(id);
                    break;
                case "Action" when e.GetProperty("actionType").GetString()=="SetGlobalVariable":
                    changes[id] = SetValue(changes.GetValueOrDefault(id,state.Variable(id)),Number(e,"value")??0);
                    break;
                case "Action" when e.GetProperty("actionType").GetString()=="SetCharacterBit":
                    characters[id]=SetValue(Hidden(id),Number(e,"value")??0);
                    break;
                case "Action" when e.GetProperty("actionType").GetString()=="SetEventBit":
                    eventBits[id]=SetValue(EventBit(id),Number(e,"value")??0);
                    break;
                case "Action" when e.GetProperty("actionType").GetString()=="SetGameOption":
                    int flag=id, change=Number(e,"value")??0;
                    rewards.Add(()=>state.SetGameOption(flag,change));
                    break;
                case "Spawn":
                    string type=e.GetProperty("travelType").GetString()!;
                    int world=Number(e,"mapId")!.Value, x=Number(e,"x")!.Value-1, y=Number(e,"y")!.Value-1;
                    rewards.Add(()=>state.Travel.Spawn(type,world,x,y));
                    break;
                case "Teleport":
                    passage=new(Number(e,"mapId")!.Value,new(Number(e,"x")!.Value-1,Number(e,"y")!.Value-1),
                        WorldAtlas.Direction(e.GetProperty("direction").GetString()!));
                    ended=true;
                    break;
                case "ChangeMusic":
                    int song=Number(e,"musicIndex")!.Value;
                    rewards.Add(()=>MusicRequested?.Invoke(song));
                    break;
                case "ChangeTile" when Number(e,"mapId") is >0:
                    int map=Number(e,"mapId")!.Value, front=Number(e,"frontTileIndex")!.Value;
                    var cell=new Vector2I(Number(e,"x")!.Value-1,Number(e,"y")!.Value-1);
                    rewards.Add(()=>state.Events.SetFront(map,cell,front));
                    break;
                case "Interact":
                    if (interaction=="GiveItem" && !accepted)
                    {
                        accepted = Exchange().Pack(owner).TakeOffered(bagIndex,word);
                        if (!accepted) return Message("This item cannot be handed over.");
                    }
                    else if (resourceOffer && !accepted)
                    {
                        accepted=Exchange().Pay(activeMember,offerPrice,goldOffer);
                        if (!accepted) return Message(goldOffer ? "There is not enough gold." : "There is not enough food.");
                    }
                    else if (interaction=="JoinParty") rewards.Add(()=>state.Party.Join(-speaker));
                    else if (interaction=="LeaveParty") { leavesParty=true; rewards.Add(()=>state.Party.Leave(-speaker)); }
                    break;
                case "Action" when e.GetProperty("actionType").GetString()=="AddItem":
                    int count = Math.Max(1,Number(e,"count")??1);
                    if (!value) Exchange().Remove(id,count,owner,interaction=="GiveItem" && !accepted && word==id ? bagIndex : -1);
                    else gifts.Add(("Item",id,count));
                    break;
                case "Action" when e.GetProperty("actionType").GetString() is "AddGold" or "AddFood":
                    bool gold=e.GetProperty("actionType").GetString()=="AddGold";
                    if (value) gifts.Add((gold ? "Gold" : "Food",0,id));
                    else Exchange().RemoveFunds(id,gold,activeMember);
                    break;
                case "Create":
                    gifts.Add((e.GetProperty("createType").GetString()!, Number(e,"itemIndex")??0,Number(e,"amount")??1));
                    break;
                case "Reward":
                    string rewardType=e.GetProperty("rewardType").GetString()!, op=e.GetProperty("operation").GetString()!;
                    int subtype=Number(e,"rewardTypeValue")??0,amount=Number(e,"value")??0,target=Number(e,"target")??0;
                    bool random=e.GetProperty("random").GetBoolean();
                    rewards.Add(()=>state.ApplyReward(rewardType,op,subtype,amount,random,target,activeMember));
                    break;
                case "Exit": next=null; ended=true; break;
                default:
                    // Stop at a campaign operation whose owning system has not run.
                    next = null;
                    unsupported = true;
                    break;
            }
        }
        if (lines.Count == 0 && interaction == "Keyword") lines.Add("“I know nothing special about that.”");
        if (unsupported)
        {
            lines.Add("This encounter needs a world event that has not been ported.");
            return Message(string.Join("\n\n",lines));
        }
        if (itemAction && lines.Count==0 && !accepted && gifts.Count==0) return Message("“That does not interest me.”");
        // Ferdinand's final greeting offers an item the player takes from the conversation.
        bool takeItems=speaker==40 && interaction=="Talk" && gifts.Any(gift=>gift.Type=="Item");
        if (gifts.Count>0) Exchange();
        if (exchange != null)
        {
            int recipient=state.Party.Contains(activeMember) ? activeMember : 1;
            foreach (var gift in gifts)
            {
                var pack=exchange.Pack(recipient);
                bool ok = gift.Type switch { "Item"=>pack.TryGiveItem(gift.Id,gift.Amount,out _),
                    "Gold"=>pack.TryGiveGold(gift.Amount), "Food"=>pack.TryGiveFood(gift.Amount), _=>false };
                if (!ok) return Message("There is no room for the exchange. Make space in your pack first.");
                string label = gift.Type=="Item" ? Items.Get(gift.Id).Title : GameText.T(gift.Type.ToLowerInvariant());
                if(!takeItems) lines.Add(GameText.F($"Received {label} ×{gift.Amount}."));
            }
            rewards.Insert(0,exchange.Commit);
        }
        foreach (var id in words) rewards.Add(()=> {state.Learn(id); state.ObserveKeyword(partner,Math.Abs(speaker),id);});
        foreach (var (id,value) in changes) rewards.Add(()=>state.SetVariable(id,value));
        foreach (var (id,hidden) in characters) rewards.Add(()=>state.Events.SetCharacterBit(id,hidden));
        foreach (var (id,disabled) in eventBits) rewards.Add(()=>state.Events.SetEventBit(id,disabled));
        bool committed=false;
        return new(string.Join("\n\n",lines),words.ToArray(),()=> {
            if (committed) return;
            committed=true;
            if (matched) state.ObserveConversation(partner,Math.Abs(speaker),interaction,word);
            using var batch=state.Events.Batch();
            foreach (var reward in rewards) reward();
            if (exchange != null) state.Campaign.Refresh();
        },ended,passage,takeItems,leavesParty);
    }
    static bool? EvaluatePartyMemberCondition(Quest state,JsonElement e,int activeMember)
    {
        string? kind=e.TryGetProperty("conditionType",out var ct) ? ct.GetString() : null;
        int idx=Number(e,"conditionValueIndex")??0;
        int threshold=Number(e,"value")??0;
        int disallowed=Number(e,"disallowedAilments")??0;
        if (kind==null) return null;
        Func<int,int>? extract=kind switch
        {
            "Level"=>m=>state.Vitals.Level(m),
            "Attribute" when idx is >=0 and <8=>m=>state.Vitals.Attribute(m,idx)+(idx==7 ? state.BuffLevel(3) : 0),
            "Skill" when idx is >=0 and <10=>m=>state.Vitals.Skill(m,idx)+(idx==7 && CampaignEdition.Advanced ? state.BuffLevel(4) : 0),
            "TrainingPoints"=>m=>state.Vitals.Development(m).Tp,
            "Language"=>m=>(state.Vitals.Development(m).Languages | (m==1 ? state.Party.LearnedLanguages : 0)) | (PartyRoster.Get(m).ExtendedLanguages<<8),
            _=>null
        };
        if (extract==null) return null;
        bool Compare(double v)=>kind=="Language" ? ((((uint)v)>>idx)&1)!=0 : v>=threshold;
        bool Allowed(int m)=>disallowed==0 || ((int)state.Vitals.Current(m).Conditions & disallowed)==0;
        var members=state.Party.Members;
        string targetStr=e.TryGetProperty("target",out var t)
            ? (t.ValueKind==JsonValueKind.Number ? t.GetInt32().ToString() : t.GetString()??"")
            : "";
        int targetCode=targetStr switch
        {
            "ActivePlayer"=>0,
            "All"=>1,
            "Any"=>2,
            "Min"=>3,
            "Max"=>4,
            "Average"=>5,
            "Random"=>6,
            "FirstCharacter"=>7,
            "ActiveInventory"=>255,
            _=>int.TryParse(targetStr,out int parsed) ? parsed : -1
        };
        if (targetCode<0) return null;
        switch (targetCode)
        {
            case 0 or 255:
                return state.Party.Contains(activeMember) && Allowed(activeMember) && Compare(extract(activeMember));
            case 1:
                return members.Count>0 && members.All(m=>Allowed(m) && Compare(extract(m)));
            case 2:
                return members.Where(Allowed).Any(m=>Compare(extract(m)));
            case 3:
            {
                var vals=members.Where(Allowed).Select(m=>(double)extract(m)).ToList();
                return vals.Count>0 && Compare(vals.Min());
            }
            case 4:
            {
                var vals=members.Where(Allowed).Select(m=>(double)extract(m)).ToList();
                return vals.Count>0 && Compare(vals.Max());
            }
            case 5:
            {
                var vals=members.Where(Allowed).Select(m=>(double)extract(m)).ToList();
                return vals.Count>0 && Compare(vals.Average());
            }
            case 6:
            {
                var possible=members.Where(Allowed).ToList();
                return possible.Count>0 && Compare(extract(possible[Random.Shared.Next(possible.Count)]));
            }
            case >=7 and <255:
            {
                int memberId=1+(targetCode-7);
                return state.Party.Contains(memberId) && Allowed(memberId) && Compare(extract(memberId));
            }
            default:
                return null;
        }
    }
    static int? Number(JsonElement e,string key) => e.TryGetProperty(key,out var n) && n.ValueKind==JsonValueKind.Number ? n.GetInt32() : null;
}

