using System;
using System.Collections.Generic;
using System.Linq;

// Convert against both shipped Save.00 datasets. Presence in the source directory
// alone is insufficient: the Original campaign has empty directory entries for
// many chests, merchants and maps which contain real data in Advanced.
internal static partial class NativeSave
{
    const int RedesignedMap=368; // Antique Area 3 was rebuilt from 34x20 to 29x22.

    internal static Checkpoint UpgradeClassic(Checkpoint classic)
    {
        Require(CampaignEdition.Advanced,"Select the Advanced data before converting an Original slot.");
        var saved=classic.NativeFiles??throw new System.IO.InvalidDataException("Missing Original native save files.");
        var from=ClassicTemplate.Value;
        var to=AdvancedBaseline.Value;
        var result=to.Files.ToDictionary(p=>p.Key,p=>p.Value.ToArray());
        var people=Records(result[Names[1]]);
        var original=Records(from.Files[Names[1]]);
        var played=Records(saved[Names[1]]);
        Require(played.Length==original.Length,"Expected the Original party directory.");
        for(int i=1;i<played.Length;i++)
        {
            // Fixed header, equipment and pack travel with every modified or active
            // character. The variable-length script that follows is edition-specific.
            if(!(classic.Party??[1]).Contains(i) && played[i].SequenceEqual(original[i])) continue;
            const int endOfPack=Bag+24*6;
            Require(played[i].Length>=endOfPack && people[i].Length>=endOfPack,"Incomplete native character.");
            played[i].AsSpan(0,endOfPack).CopyTo(people[i]);
            var record=people[i];
            long weight=Slots(record,Gear,9).Concat(Slots(record,Bag,24)).Where(s=>!s.Empty)
                .Sum(s=>(long)s.Amount*Items.Get(s.Id).Weight);
            Long(record,Weight,checked((uint)(weight+Word(record,24)*5+Word(record,26)*Items.FoodWeight)));
        }
        result[Names[1]]=Container(people);
        foreach(string name in new[]{Names[2],Names[3],Names[4]})
        {
            var target=Records(result[name]);
            var baseline=Records(from.Files[name]);
            var source=Records(saved[name]);
            for(int i=1;i<source.Length;i++)
            {
                if(name==Names[4] && i==RedesignedMap) continue;
                if(source[i].Length==0 || i<baseline.Length && source[i].SequenceEqual(baseline[i])) continue;
                if(i>=target.Length)
                {
                    int old=target.Length;
                    Array.Resize(ref target,i+1);
                    for(int j=old;j<i;j++) target[j]=[];
                }
                // A changed stock replaces the complete chest or shop. Combining
                // individual slots could duplicate goods when the edition reordered them.
                target[i]=source[i];
            }
            result[name]=Container(target);
        }

        var sourceParty=saved[Names[0]];
        var baselineParty=from.Files[Names[0]];
        var targetParty=sourceParty.ToArray();
        // Keep the new campaign's defaults on every bit the player never changed.
        for(int p=Variables;p<Formation;p++)
        {
            int difference=sourceParty[p]^baselineParty[p];
            targetParty[p]=(byte)((sourceParty[p]&difference)|(to.Files[Names[0]][p]&~difference));
        }
        // Entry numbers are one-based in the maps. A few script tables were
        // shortened, split or renumbered when Advanced rebuilt these locations.
        RestoreEntries(198,14,[(14,14),(14,15)]);
        RestoreEntries(276,33,[]);
        RestoreEntries(335,1,[]);
        RestoreEntries(440,1,[(3,1),(5,2)]);
        RestoreEntries(455,3,[(4,3),(5,4)]);
        RestoreEntries(520,3,[]);
        RestoreEntries(521,3,[]);
        void RestoreEntries(int map,int firstChanged,(int Original,int Advanced)[] moved)
        {
            int start=(map-1)*64;
            for(int i=firstChanged-1;i<64;i++)
                Bit(targetParty,Events,start+i,Bit(to.Files[Names[0]],Events,start+i));
            foreach(var (oldId,newId) in moved)
            {
                bool was=Bit(sourceParty,Events,start+oldId-1);
                if(was!=Bit(baselineParty,Events,start+oldId-1))
                    Bit(targetParty,Events,start+newId-1,was);
            }
        }
        // Some goto bit numbers moved. Map coordinate is the stable landmark identity.
        to.Files[Names[0]].AsSpan(Gotos,32).CopyTo(targetParty.AsSpan(Gotos));
        var visited=(classic.TravelPoints??[]).ToHashSet();
        foreach(var p in to.Gotos)
            if(visited.Contains(new(p.Map,p.X,p.Y))) Bit(targetParty,Gotos,p.Bit,true);

        // These local cells and creature slots refer to a different dungeon layout.
        // Use the Advanced entrance when the party was standing inside that room.
        foreach(var (offset,bytesPerMap) in new[]{(Events,8),(Characters,4)})
        {
            int at=offset+(RedesignedMap-1)*bytesPerMap;
            to.Files[Names[0]].AsSpan(at,bytesPerMap).CopyTo(targetParty.AsSpan(at));
        }
        var changes=ReadTiles(sourceParty).ToArray();
        if(changes.Any(t=>t.Map==RedesignedMap))
        {
            int count=changes.Count(t=>t.Map==RedesignedMap);
            int end=Tiles+6*changes.Length;
            var trimmed=new byte[targetParty.Length-6*count];
            targetParty.AsSpan(0,Tiles).CopyTo(trimmed);
            int next=Tiles;
            for(int i=0;i<changes.Length;i++) if(changes[i].Map!=RedesignedMap)
            {
                targetParty.AsSpan(Tiles+6*i,6).CopyTo(trimmed.AsSpan(next));
                next+=6;
            }
            targetParty.AsSpan(end).CopyTo(trimmed.AsSpan(next));
            targetParty=trimmed;
        }
        if(classic.Map==RedesignedMap)
        {
            var landing=WorldAtlas.Map(RedesignedMap).Landings.First();
            Word(targetParty,12,landing.X); Word(targetParty,14,landing.Y);
            Word(targetParty,16,landing.Direction switch {"Up"=>0,"Right"=>1,"Down"=>2,_=>3});
        }
        result[Names[0]]=targetParty;
        var advanced=Decode(result);
        return advanced with {JournalProgress=classic.JournalProgress,Spoils=classic.Spoils};
    }
}
