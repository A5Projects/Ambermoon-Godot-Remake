using System;
using System.Collections.Generic;
using System.Linq;

internal sealed partial class PartyRoster
{
    Dictionary<int,int> _formation=new();

    internal Dictionary<int,int> BattlePositions()=>BattlePositions(Members,_formation);

    internal static Dictionary<int,int> BattlePositions(IReadOnlyList<int> members,Dictionary<int,int> formation)
    {
        var result=formation.Where(pair=>members.Contains(pair.Key)).ToDictionary();
        int[] original=CombatBattle.Data.Positions;
        for(int i=0;i<members.Count;i++)
        {
            int member=members[i];
            if(result.ContainsKey(member)) continue;
            int position=original[i];
            if(result.ContainsValue(position))
                position=original.Concat(Enumerable.Range(0,12)).First(cell=>!result.ContainsValue(cell));
            result.Add(member,position);
        }
        return result;
    }

    internal void PositionMember(int member,int position)
    {
        if(!Contains(member) || position is <0 or >=12) return;
        var positions=BattlePositions();
        int occupied=positions.FirstOrDefault(pair=>pair.Value==position).Key;
        if(occupied!=0) positions[occupied]=positions[member];
        positions[member]=position;
        _formation=positions;
    }

    internal void RestoreFormation(Dictionary<int,int>? saved)=>_formation=saved==null ? new() : new(saved);
    internal static bool ValidFormation(Dictionary<int,int>? formation,int[]? members)=>formation==null ||
        formation.Count<=Capacity && formation.All(pair=>(members??[1]).Contains(pair.Key) && pair.Value is >=0 and <12) &&
        formation.Values.Distinct().Count()==formation.Count;
}
