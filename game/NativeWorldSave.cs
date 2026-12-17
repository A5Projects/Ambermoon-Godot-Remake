using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;

internal static partial class NativeSave
{
    const int Variables=0x104, Events=0x504, Characters=0x2504, Words=0x3504, Gotos=0x3584,
        ChestLocks=0x35a4, Doors=0x35c4, ExtendedChests=0x35d4, Formation=0x35e4, Tiles=0x35ea;
    static readonly int[] SpecialItemIds=[132,386,133,134,136,137];
    static int[] Bits(byte[] data,int at,int count)=>Enumerable.Range(0,count).Where(i=>Bit(data,at,i)).ToArray();
    static void WriteBits(byte[] data,int at,int count,int[] bits)
    {
        Array.Clear(data,at,count/8);
        foreach(int id in bits) { Require((uint)id<count,"A campaign flag exceeds the native save range."); Bit(data,at,id,true); }
    }
    static long Clock(byte[] d)
    {
        int month=Word(d,2),day=Word(d,4),hour=Word(d,6),minute=Word(d,8);
        Require(month is >=1 and <=12 && day is >=1 and <=31 && hour<24 && minute<60,"Invalid native calendar.");
        return ((((long)Word(d,0)*12+month-1)*31+day-1)*24+hour)*12+minute/5;
    }
    static Dictionary<int,bool> Changes(byte[] d,int at,int perMap)
    {
        var changes=new Dictionary<int,bool>();
        var baseline=Initial.Value.Files[Names[0]];
        foreach(var map in WorldAtlas.Maps)
        {
            int first=(map.Id-1)*perMap;
            for(int i=first;i<first+perMap;i++)
                if(Bit(d,at,i)!=Bit(baseline,at,i)) changes.Add(i,Bit(d,at,i));
        }
        return changes;
    }
    readonly record struct NativeTile(int Map,int X,int Y,int Value);
    static IEnumerable<NativeTile> ReadTiles(byte[] data)
    {
        for(int p=Tiles;p<data.Length;)
        {
            Require(p+2<=data.Length,"Truncated native map change.");
            int map=Word(data,p);
            if(map==0) yield break;
            Require(p+6<=data.Length && map<768,"Invalid native map change.");
            yield return new(map,data[p+2]-1,data[p+3]-1,Word(data,p+4)); p+=6;
        }
    }
    static bool IsSupported(NativeTile t)=>WorldAtlas.Find(t.Map)!=null && WorldAtlas.Map(t.Map) is {} map &&
        map.Contains(new(t.X,t.Y)) && WorldTileChanges.Contains(map,t.Value);
    static int[] ReadPartySlots(byte[] data)=>Enumerable.Range(0,PartyRoster.Capacity).Select(i=>Word(data,46+2*i)).ToArray();

    static Dictionary<int,int> NativeFormation(byte[] data,int[] slots,int[] members,Dictionary<int,int>? saved=null)
    {
        var positions=saved?.ToDictionary()??new Dictionary<int,int>();
        for(int i=0;i<slots.Length;i++)
        {
            int member=slots[i],cell=data[Formation+i];
            if(members.Contains(member) && cell<12 && !positions.ContainsValue(cell))
                positions.TryAdd(member,cell);
        }
        return PartyRoster.BattlePositions(members,positions);
    }

    static void WritePartySlots(byte[] data,Checkpoint state)
    {
        var members=state.Party??[1];
        Require(PartyRoster.Valid(members) && PartyRoster.ValidFormation(state.Formation,members),"Invalid party or formation.");
        var original=ReadPartySlots(data);
        var slots=original.Select(id=>members.Contains(id)?id:0).ToArray();
        var survivors=slots.Where(id=>id!=0).ToArray();
        var added=members.Except(survivors).ToArray();
        foreach(int member in added) slots[Array.IndexOf(slots,0)]=member;
        // Recruitment appends in Godot but takes the first free native slot.
        // An explicitly rearranged roster takes precedence over that default.
        if(!members.SequenceEqual(survivors.Concat(added)))
        {
            int next=0;
            for(int i=0;i<slots.Length;i++) if(slots[i]!=0) slots[i]=members[next++];
        }
        var positions=NativeFormation(data,original,members,state.Formation);
        int selected=members.Contains(state.SelectedMember)?state.SelectedMember:members[0];
        Word(data,42,members.Length);
        Word(data,44,1+Array.IndexOf(slots,selected));
        for(int i=0;i<slots.Length;i++)
        {
            Word(data,46+2*i,slots[i]);
            if(slots[i]!=0) data[Formation+i]=(byte)positions[slots[i]];
        }
    }

    static JourneyTile[] MapChanges(IEnumerable<NativeTile> original)
    {
        var changes=new Dictionary<(int,int,int),JourneyTile>();
        foreach(var t in original.Where(IsSupported))
        {
            var map=WorldAtlas.Map(t.Map);
            var key=(t.Map,t.X,t.Y);
            var tile=new JourneyTile(t.Map,t.X,t.Y,t.Value);
            changes[key]=map.Front.Length==0 ? tile : WorldTileChanges.Overhead(map,tile,changes.GetValueOrDefault(key));
        }
        return changes.Values.ToArray();
    }
    static Checkpoint Decode(Dictionary<string,byte[]> files)
    {
        var d=files[Names[0]]; var initial=Initial.Value.Files[Names[0]];
        Require(d.Length>=Tiles,"Incomplete native party data.");
        var people=Records(files[Names[1]]); var chests=Records(files[Names[2]]); var shops=Records(files[Names[3]]);
        Require(people.Length==InitialParty.Value.Length,"The native party roster belongs to a different campaign edition.");
        var slots=ReadPartySlots(d);
        var members=slots.Where(id=>id!=0).ToArray();
        Require(PartyRoster.Valid(members),"Invalid party in native slot.");
        // The base writer compacts member IDs but keeps the pre-save active slot and battle cells.
        int selectedSlot=Word(d,44)-1;
        int selected=selectedSlot>=0 && selectedSlot<slots.Length && slots[selectedSlot]!=0 ? slots[selectedSlot] : 1;
        int map=Word(d,10), x=Word(d,12)-1, y=Word(d,14)-1, facing=Word(d,16);
        Require(WorldAtlas.Find(map)!=null && WorldAtlas.Map(map).Contains(new(x,y)) && facing<=3,"Unsupported native map position.");
        double elapsed=Math.Max(0,Clock(d)-Clock(initial))*8;
        var formations=NativeFormation(d,slots,members);
        var vitals=ReadParty(people);
        var inventory=ReadInventory(people,chests,shops,vitals[1]);
        var words=Bits(d,Words,1024); var variables=Bits(d,Variables,8192);
        var events=new JourneyEventSave(Changes(d,Events,64),Changes(d,Characters,32),MapChanges(ReadTiles(d)));
        var doors=Bits(d,Doors,128);
        var unlocked=Bits(d,ChestLocks,256).Concat(Bits(d,ExtendedChests,128).Select(i=>i+256))
            .Select(i=>i+1).Where(Items.Catalog.Chests.ContainsKey).ToArray();
        var locks=new StoryLockSave(doors,unlocked,Bits(initial,Doors,128).Except(doors).ToArray(),
            RelockedChests:Items.Catalog.Chests.Keys.Where(i=>WorldAtlas.ChestUnlocked(i-1) && !unlocked.Contains(i)).ToArray());
        var points=Initial.Value.Gotos.Where(p=>Bit(d,Gotos,p.Bit)).Select(p=>new VisitedPoint(p.Map,p.X,p.Y)).Distinct().ToArray();
        var vehicles=new List<ParkedTransport>();
        for(int pos=68;pos<Variables;pos+=6)
            if(d[pos]!=0) vehicles.Add(new(((TravelMode)d[pos]).ToString(),Word(d,pos+4),d[pos+1]-1,d[pos+2]-1));
        var transport=new TransportSave(((TravelMode)Word(d,60)).ToString(),vehicles.ToArray(),SpecialItemIds.Where((id,i)=>(Word(d,62)&(1<<i))!=0).ToArray());
        Require(CampaignTransport.Valid(transport),"Invalid native travel data.");
        float heading=facing*Mathf.Pi/2;
        return new Checkpoint(1,map,map==258?x:1,map==258?y:14,map==258?facing:1,
            map==259?x+.5f:3.5f,map==259?y+.5f:2.5f,map==259?heading:Mathf.Pi/2,
            words.Contains(0),words.Contains(1),Bit(d,Events,(259-1)*64+10),Bit(d,Events,(258-1)*64+2),
            map==263?new TownVisit(x+.5f,y+.5f,heading,0,elapsed,false):null,inventory,words,variables,
            map is 258 or 259 or 263?null:new WorldVisit(map,x+.5f,y+.5f,heading,0,transport.Mode=="Fly"),
            events,members,people[1][8]&~InitialParty.Value[1][8],elapsed,locks,vitals,TravelPoints:points,
            LastSleep:elapsed-Word(d,66)*96d,GameOptions:Word(d,64),
            Buffs:Enumerable.Range(0,6).Select(i=>Word(d,18+i*4)==0?0:elapsed+Word(d,18+i*4)*8d).ToArray(),
            Transport:transport,BuffLevels:Enumerable.Range(0,6).Select(i=>Word(d,20+i*4)).ToArray(),Formation:formations,
            SelectedMember:selected,NativeFiles:files,AutomapMarks:ReadAutomaps(files),
            HeroAppearance:new(NativeName(people[1]),people[1][1]==1?"Female":"Male",people[1][10]));
    }
    static void WriteState(Dictionary<string,byte[]> files,Checkpoint state)
    {
        var initial=Initial.Value.Files[Names[0]];
        var d=files[Names[0]];
        int map=state.Map, facing=state.Facing,x=state.HouseX,y=state.HouseY;
        if(map!=258)
        {
            (float px,float py,float angle)=map switch {
                259=>(state.CellarX,state.CellarY,state.Heading),
                263 when state.Town!=null=>(state.Town.X,state.Town.Y,state.Town.Heading),
                _ when state.World!=null=>(state.World.X,state.World.Y,state.World.Heading),
                _=>throw new InvalidDataException("Missing native save location.")};
            x=(int)MathF.Floor(px); y=(int)MathF.Floor(py);
            facing=Mathf.PosMod(Mathf.RoundToInt(angle/(Mathf.Pi/2)),4);
        }
        Word(d,10,map); Word(d,12,x+1); Word(d,14,y+1); Word(d,16,facing);
        long clock=Clock(initial)+(long)(state.PartyClock/8);
        Word(d,8,(int)(clock%12*5)); clock/=12; Word(d,6,(int)(clock%24)); clock/=24;
        Word(d,4,(int)(1+clock%31)); clock/=31; Word(d,2,(int)(1+clock%12)); clock/=12;
        int year=(int)(clock&65535);
        Word(d,58,Math.Clamp(Word(d,58)+year-Word(d,0),0,65535)); Word(d,0,year);
        Word(d,64,state.GameOptions); Word(d,66,Math.Clamp((int)((state.PartyClock-state.LastSleep)/96),0,65535));
        for(int i=0;i<6;i++)
        {
            int duration=Math.Clamp((int)Math.Ceiling(((state.Buffs?[i]??0)-state.PartyClock)/8),0,65535);
            Word(d,18+i*4,duration); Word(d,20+i*4,duration==0?0:state.BuffLevels?[i]??0);
        }
        WritePartySlots(d,state);
        WriteBits(d,Words,1024,state.Words??(state.Wine?[0,1]:state.Hello?[0]:[]));
        WriteBits(d,Variables,8192,state.Variables??Bits(initial,Variables,8192));
        if(state.Events is {} events)
        {
            const int maxEventBits=(Characters-Events)*8, maxCharBits=(Words-Characters)*8;
            foreach(var (id,value) in events.EventBits)
                if((uint)id<maxEventBits) Bit(d,Events,id,value);
            foreach(var (id,value) in events.CharacterBits)
                if((uint)id<maxCharBits) Bit(d,Characters,id,value);
        }
        Bit(d,Events,(259-1)*64+10,state.StoneOpened); Bit(d,Events,(258-1)*64+2,state.BedsideSeen);
        foreach(int id in state.Locks?.Doors??[]) if((uint)id<128) Bit(d,Doors,id,true);
        foreach(int id in state.Locks?.Relocked??[]) if((uint)id<128) Bit(d,Doors,id,false);
        void Chest(int id,bool on)
        {
            int i=id-1;
            if((uint)i>=384) return;
            Bit(d,i<256?ChestLocks:ExtendedChests,i<256?i:i-256,on);
        }
        foreach(int id in state.Locks?.Chests??[]) Chest(id,true);
        foreach(int id in state.Locks?.RelockedChests??[]) Chest(id,false);
        var visited=(state.TravelPoints??[]).ToHashSet();
        foreach(var p in Initial.Value.Gotos) Bit(d,Gotos,p.Bit,visited.Contains(new(p.Map,p.X,p.Y)));
        if(state.Transport is {} transport)
        {
            Word(d,60,(int)(Enum.TryParse<TravelMode>(transport.Mode,out var mode) ? mode : TravelMode.Walk));
            int special=Word(d,62)&~63;
            for(int i=0;i<6;i++) if(transport.ActiveItems.Contains(SpecialItemIds[i])) special|=1<<i;
            Word(d,62,special);
            for(int i=0;i<32;i++)
            {
                int pos=68+i*6;
                if(i>=transport.Parked.Length) { if(d[pos]!=0) Array.Clear(d,pos,6); continue; }
                var p=transport.Parked[i];
                if(!Enum.TryParse<TravelMode>(p.Type,out var parkedMode)) { Array.Clear(d,pos,6); continue; }
                d[pos]=(byte)parkedMode;
                d[pos+1]=(byte)Math.Clamp(p.X+1,0,255); d[pos+2]=(byte)Math.Clamp(p.Y+1,0,255); Word(d,pos+4,p.Map);
            }
        }
        files[Names[0]]=WriteTiles(d,state.Events?.Tiles??[]);
        WriteInventory(files,state);
    }

    static byte[] WriteTiles(byte[] d,JourneyTile[] tiles)
    {
        var original=ReadTiles(d).ToArray();
        var known=MapChanges(original).ToDictionary(t=>(t.Map,t.X,t.Y));
        var changed=tiles.Where(t=>known.GetValueOrDefault((t.Map,t.X,t.Y))!=t).ToArray();
        if(changed.Length==0) return d;
        var kept=original.Where(t=>!changed.Any(c=>c.Map==t.Map && c.X==t.X && c.Y==t.Y)).ToList();
        foreach(var t in changed)
        {
            var map=WorldAtlas.Map(t.Map);
            if(map.Back.Length!=0 && t.Back is int back && back!=map.Back[map.Index(new(t.X,t.Y))])
                kept.Add(new(t.Map,t.X,t.Y,back));
            if(map.Front.Length==0 || t.Front!=map.Front[map.Index(new(t.X,t.Y))]) kept.Add(new(t.Map,t.X,t.Y,t.Front));
        }
        var result=new byte[Tiles+kept.Count*6+2]; Array.Copy(d,result,Tiles);
        int offset=Tiles;
        foreach(var t in kept)
        {
            Word(result,offset,t.Map); result[offset+2]=(byte)(t.X+1); result[offset+3]=(byte)(t.Y+1);
            Word(result,offset+4,t.Value); offset+=6;
        }
        return result;
    }
}
