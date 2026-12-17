using System;
using System.Collections.Generic;
using System.Linq;

internal sealed partial class Combatant
{
    long _totalHitDamage;
    int _hits;
    internal int Morale { get; private set; }
    internal int AverageHitDamage=>_hits==0 ? 0 : (int)(_totalHitDamage/_hits);

    internal void TrackDamage(int damage)
    {
        _totalHitDamage+=damage;
        _hits++;
    }
}

internal sealed partial class CombatBattle
{
    const int PassiveFlag=0x80;

    internal int RelativeDamageEfficiency()
    {
        int Sum(bool enemies)=>Math.Clamp(_units.Where(u=>u.Enemy==enemies && u.Alive).Sum(u=>u.AverageHitDamage),1,0x7fff);
        return Math.Min(Sum(false)*50/Sum(true),100);
    }

    internal int RetreatChance(Combatant enemy,int efficiency)
    {
        if(!enemy.Enemy || (enemy.Source.Flags&(4|PassiveFlag))!=0) return 0;
        if(enemy.Has(CombatCondition.Panic)) return 100;
        if(enemy.Has(CombatCondition.Crazy)) return 0;
        int initial=_units.Count(u=>u.Enemy);
        int living=_units.Count(u=>u.Enemy && u.Alive);
        int allies=initial==1 ? 0 : (living-1)*40/(initial-1)-25;
        int wounds=(enemy.MaxHp-enemy.Hp)*75/Math.Max(1,enemy.MaxHp);
        int fear=Math.Clamp(wounds+(efficiency-50)/4-allies,0,100);
        return Math.Max(0,fear-enemy.Morale);
    }

    Dictionary<Combatant,CombatOrder?> PlanRoundOrders(Combatant[] actors,out HashSet<Combatant> retreating)
    {
        // All monster destinations are reserved before the first actor moves.
        var plans=new Dictionary<Combatant,CombatOrder?>();
        retreating=[];
        var monsterMoves=new HashSet<int>();
        var partyMoves=actors.Where(u=>!u.Enemy && u.Order?.Kind==CombatOrderKind.Move).Select(u=>u.Order!.TargetCell).ToHashSet();
        int efficiency=RelativeDamageEfficiency();
        foreach(var actor in actors)
        {
            bool panicked=actor.Has(CombatCondition.Panic);
            int chance=actor.Enemy ? RetreatChance(actor,efficiency) : 0;
            bool wantsToFlee=actor.Enemy ? chance>0 && (panicked || _random.Next(100)<chance) : panicked;
            var reserved=actor.Enemy ? monsterMoves : partyMoves;
            CombatOrder? order;
            if(wantsToFlee)
            {
                retreating.Add(actor);
                order=RetreatOrder(actor,reserved);
                if(order==null && actor.Enemy) order=EnemyOrder(actor,reserved,holdPosition:true);
            }
            else if(actor.Has(CombatCondition.Crazy) && (!actor.Enemy || (actor.Source.Flags&PassiveFlag)==0))
                order=ForcedOrder(actor);
            else if(actor.Enemy && !actor.Has(CombatCondition.Sleep)) order=EnemyOrder(actor,reserved);
            else continue;
            plans.Add(actor,order);
            if(order?.Kind==CombatOrderKind.Move) reserved.Add(order.TargetCell);
        }
        return plans;
    }

    CombatOrder? RetreatOrder(Combatant actor,HashSet<int> reserved)
    {
        if(Legal(actor,CombatOrderKind.Flee,-1,0)) return new(CombatOrderKind.Flee,-1);
        if(actor.Has(CombatCondition.Sleep|CombatCondition.Lamed)) return null;
        int row=actor.Cell/6,column=actor.Cell%6;
        IEnumerable<int> EmptySquares(int range)
        {
            for(int y=actor.Enemy ? Math.Max(0,row-range) : 4;y<=(actor.Enemy ? row-1 : 4);y++)
            for(int x=Math.Max(0,column-range);x<=Math.Min(5,column+range);x++)
                if(At(y*6+x)==null) yield return y*6+x;
        }
        int reach=Math.Clamp(actor.Source.Speed/40,1,3);
        if(!EmptySquares(reach).Any(c=>!reserved.Contains(c))) return null;
        var choices=EmptySquares(actor.Enemy ? actor.Source.Speed>=80 ? 2 : 1 : reach).ToArray();
        // GetBestMoveSpot rechecks only occupancy for an enemy's straight retreat.
        // Two enemies can plan the same square; the one arriving second loses its move.
        int straight=Array.FindIndex(choices,c=>c%6==column && (actor.Enemy || !reserved.Contains(c)));
        if(straight>=0) return new(CombatOrderKind.Move,choices[straight]);
        var alternates=choices.Where(c=>!reserved.Contains(c)).ToArray();
        return new(CombatOrderKind.Move,alternates.Length==0 ? actor.Cell : alternates[_random.Next(alternates.Length)]);
    }

    void CloseDistanceFromRearRow()
    {
        var party=_units.Where(u=>!u.Enemy && u.Alive).ToArray();
        if(party.Count(u=>u.CanFight)<=1 || _units.Any(u=>u.Alive && u.Cell/6==3) ||
            _units.Any(u=>u.Enemy && u.Alive && ((u.Source.Flags&PassiveFlag)!=0 ||
                u.Has(CombatCondition.Sleep|CombatCondition.Lamed|CombatCondition.Petrified|CombatCondition.Crazy|CombatCondition.Panic)))) return;
        foreach(var ally in party)
        {
            InvalidateOrders(ally);
            ally.Cell-=6;
            Log(GameText.F($"The enemies close in on {ally.Name}."),ally,kind:CombatOrderKind.Move);
        }
    }
}
