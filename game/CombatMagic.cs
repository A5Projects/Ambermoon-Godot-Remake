using System;
using System.Linq;

// Bit positions in the original item class mask.
internal enum CombatItemClass { Adventurer,Warrior,Paladin,Thief,Ranger,Healer,Alchemist,Mystic,Mage,Animal,Monster }

internal sealed partial class CombatBattle
{
    readonly int[] _buffLevels=new int[4];
    readonly int[] _buffDurations=new int[4];
    internal bool MonsterHpRevealed { get; private set; }

    void CastBuff(int slot,int level,int duration)
    {
        _buffLevels[slot]=Math.Max(_buffLevels[slot],level);
        _buffDurations[slot]=Math.Max(_buffDurations[slot],duration);
    }

    internal void CommitBuffs()
    {
        for(int slot=1;slot<_buffDurations.Length;slot++)
            if(_buffDurations[slot]>0) _quest.ActivateBuff(slot,_buffLevels[slot],_buffDurations[slot]);
    }

    void Fall(Combatant target)
    {
        target.Conditions|=CombatCondition.DeadCorpse;
        InvalidateOrders(target);
        Log(GameText.F($"{target.Name} falls."),target,isDeath:true);
    }

    CombatOrder? ForcedOrder(Combatant actor)
    {
        var nearby=_units.Where(u=>Legal(actor,CombatOrderKind.Attack,u.Cell,0)).ToArray();
        return nearby.Length==0 ? null : new(CombatOrderKind.Attack,nearby[_random.Next(nearby.Length)].Cell);
    }

    void CastSpell(Combatant actor,CombatOrder order)
    {
        bool item=order.SpellId<0;
        var spell=item ? Spellbook[actor.Spells.Single(s=>s.Id==order.SpellId).ItemSpell] : Spellbook[order.SpellId];
        var aim=At(order.TargetCell);
        var passenger=order.BlinkSourceCell>=0?actor.OrderedTarget:null;
        if(item) actor.UseCastingItem(order.SpellId);
        else actor.Sp-=spell.Cost;
        if(item || order.BlinkSourceCell>=0) ClearOrder(actor);
        int castChance=SpellCastHitChance(actor.Enemy,actor.Source.Cast,Difficulty);
        if (!item && (!GodMode || actor.Enemy) && castChance<100 && _random.Next(100)>=castChance)
        { Log(GameText.F($"{actor.Name} fails to cast {spell.Name}."),actor,aim,CombatOrderKind.Cast); return; }
        if(spell.Id==39)
        {
            if(passenger==null || passenger!=At(order.BlinkSourceCell) || !CanBlinkMember(order.BlinkSourceCell) || aim!=null)
            { Log(GameText.F($"{actor.Name} casts Blink but misses the target."),actor,kind:CombatOrderKind.Cast); return; }
            InvalidateOrders(passenger);
            passenger.Cell=order.TargetCell;
            Log(GameText.F($"{passenger.Name} has been blinked!"),actor,passenger,CombatOrderKind.Cast,blinkFrom:order.BlinkSourceCell); return;
        }
        if (spell.Target=="None")
        {
            switch(spell.Id)
            {
                case 41:
                    foreach(var u in _units.Where(u=>!u.Enemy && u.Alive)) { u.Fled=true; InvalidateOrders(u); }
                    Outcome=CombatOutcome.Retreat; break;
                case >=44 and <=49:
                    int tier=(spell.Id-44)%3+1;
                    CastBuff(spell.Id<=46 ? 1 : 2,tier*10,tier switch {1=>30,2=>90,_=>180});
                    break;
                case 51: CastBuff(3,15,30); break;
                case 52: CastBuff(3,25,180); break;
                case 77: MonsterHpRevealed=true; break;
            }
            Log(GameText.F($"{actor.Name} casts {spell.Name}."),actor,kind:CombatOrderKind.Cast); return;
        }
        if (spell.Target=="EnemyRow")
        {
            int row=order.TargetCell/6;
            bool targetEnemy=!actor.Enemy;
            var targets=_units.Where(u=>u.Alive && u.Enemy==targetEnemy && u.Cell/6==row).OrderBy(u=>u.Cell).ToArray();
            foreach (var target in targets) ApplySpell(actor,target,spell);
            return;
        }
        if (spell.Target is "AllEnemies" or "AllFriends")
        {
            bool targetEnemy=spell.Target=="AllEnemies" ? !actor.Enemy : actor.Enemy;
            var targets=_units.Where(u=>u.Alive && u.Enemy==targetEnemy).OrderBy(u=>u.Cell).ToArray();
            foreach (var target in targets) ApplySpell(actor,target,spell);
            return;
        }
        if (aim==null) return;
        ApplySpell(actor,aim,spell);
    }

    void ApplySpell(Combatant actor,Combatant target,CombatSpell spell)
    {
        const CombatOrderKind kind=CombatOrderKind.Cast;
        string message=GameText.F($"{actor.Name} casts {spell.Name} on {target.Name}");
        int id=spell.Id;
        if (actor.Enemy==target.Enemy)
        {
            if(id is >=185 and <=189)
            {
                int percent=id switch {185=>10,186=>25,187=>50,188=>75,_=>100};
                int gain=Math.Min(target.MaxSp-target.Sp,target.MaxSp*percent/100);
                target.Sp+=gain; Log(GameText.F($"{message}, restoring {gain} SP."),actor,target,kind); return;
            }
            if(id==190)
            {
                target.Conditions=CombatCondition.None; target.Hp=target.MaxHp;
                Log(GameText.F($"{message}, fully healing {target.Name}."),actor,target,kind); return;
            }
            if(id is >=192 and <=199)
            {
                _quest.Vitals.Reward(target.Id,"Attribute","Increase",id-192,_random.Next(1,6),false);
                Log($"{message}.",actor,target,kind); return;
            }
            if(id==201) { target.Conditions|=CombatCondition.Drugged; Log($"{message}.",actor,target,kind); return; }
            if (id is 1 or 8 or 11 or 18 or 19)
            {
                int percent=id switch {1=>10,11=>50,18=>75,_=>25};
                int restored=Math.Min(target.MaxHp-target.Hp,Math.Max(1,target.MaxHp*percent/100));
                target.Hp+=restored; Log(GameText.F($"{message}, restoring {restored} HP."),actor,target,kind); return;
            }
            if (id is 54 or 55) target.Hurried=true;
            else target.Conditions&=~(id switch {
                2 or 3=>CombatCondition.Panic,4 or 5=>CombatCondition.Blind,6 or 7=>CombatCondition.Diseased,
                9 or 10=>CombatCondition.Poisoned,21 or 22=>CombatCondition.Lamed,26=>CombatCondition.Sleep,
                27=>CombatCondition.Irritated,30=>CombatCondition.Exhausted,_=>CombatCondition.None});
            Log($"{message}.",actor,target,kind); return;
        }
        bool god=GodMode && !actor.Enemy;
        if ((!god && (target.Source.Immune.Contains(id) || _random.Next(100)<target.Source.AntiMagic+(target.Enemy ? 0 : _buffLevels[3]))) ||
            target.Has(CombatCondition.Petrified) && id!=104)
        { Log(GameText.F($"{target.Name} resists {spell.Name}."),actor,target,kind); return; }
        if (id==61) { Log(GameText.F($"{target.Name}: HP {target.Hp}/{target.MaxHp}, SP {target.Sp}/{target.MaxSp}, attack {target.Attack}, defense {target.Defense}."),actor,target,kind); return; }
        if (id is >=93 and <=103)
        {
            var condition=id switch {93=>CombatCondition.Lamed,94=>CombatCondition.Poisoned,95=>CombatCondition.Petrified,
                96=>CombatCondition.Diseased,97=>CombatCondition.Aging,98=>CombatCondition.Irritated,99=>CombatCondition.Crazy,
                100=>CombatCondition.Sleep,101=>CombatCondition.Panic,102=>CombatCondition.Blind,_=>CombatCondition.Drugged};
            if (GodMode && !target.Enemy) {Log(GameText.F($"{target.Name} resists {spell.Name}."),actor,target,kind); return;}
            target.Conditions|=condition;
            if (target.Order is {} current && !StillValid(target,current)) ClearOrder(target);
            Log($"{message}.",actor,target,kind,true); return;
        }
        if (id is 12 or 13 or 14 or 104)
        {
            if (GodMode && !target.Enemy) {Log(GameText.F($"{target.Name} resists {spell.Name}."),actor,target,kind); return;}
            target.Dissolved=true; target.Hp=0;
            Log($"{message}.",actor,target,kind,true); Fall(target); return;
        }
        if (id==59)
        {
            int amount=Math.Min(actor.Source.Level,target.Sp);
            target.Sp-=amount; actor.Sp=Math.Min(actor.MaxSp,actor.Sp+amount);
            Log(GameText.F($"{message}, draining {amount} SP."),actor,target,kind); return;
        }
        int damage=Math.Max(1,actor.Enemy ? actor.Source.Level : actor.Source.Level/2);
        if (id==36) damage=Math.Max(1,actor.Attack);
        if (id==58)
        {
            damage=Math.Min(actor.Source.Level,target.Hp);
            actor.Hp=Math.Min(actor.MaxHp,actor.Hp+damage);
        }
        if (id is >=105 and <=120)
        {
            int index=id-105;
            if (index<12 && (actor.Source.Flags & (16<<(index/4)))!=0) index=12+index%4;
            if ((uint)index<ElementDamage.Length)
            {
                var range=ElementDamage[index]; damage=_random.Next(range.Min,range.Max+1);
            }
        }
        Damage(actor,target,damage,kind,message);
    }
}
