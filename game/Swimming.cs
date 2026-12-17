using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static Interface;

internal sealed partial class PartyVitals
{
    internal int SwimmingSkill(int id)=>Skill(id,2);

    internal int Swim(int id,int ticks)
    {
        var state=Current(id);
        if(ticks<=0 || state.Hp<=0 || (state.Conditions&(Dead|CombatCondition.Petrified))!=0) return 0;
        int skill=SwimmingSkill(id);
        if(skill>=99) return 0;
        int hp=state.Hp, factor=(100-skill)/2;
        for(int i=0;i<ticks && hp>0;i++)
            hp-=Math.Max(1,factor*hp/100);
        Put(id,state with {Hp=hp,Conditions=hp==0 ? CombatCondition.DeadCorpse : state.Conditions});
        return state.Hp-hp;
    }
}

public partial class Expedition
{
    bool Swimming=>InWorld && !World!.Flying && CampaignTransport.Uses(MapId) && Journal.Travel.Mode==TravelMode.Swim;
    bool _chargedSwimArrival;
    int _swimMoveTicks;
    internal void ResetSwimmingMovement()=>_swimMoveTicks=0;

    // Surface movement and the five-minute timer share each hit. Restoring a pose or redrawing a map never enters a tile.
    bool SurfaceArrival(bool walked)
    {
        bool swimming=Swimming;
        if(!swimming)
        {
            // Walking and swimming share the native two-square movement counter at a shoreline.
            if(walked && InWorld && !World!.Flying)
            {
                if(Journal.Travel.Mode==TravelMode.Walk)
                {
                    _swimMoveTicks=(_swimMoveTicks+1)%2;
                    // Outdoor 2D walking advances 50 min per 20 steps (Classic) or 35 min per 20 steps (Advanced, 30% slower).
                    Journal.Party.Elapsed+=CampaignEdition.Advanced ? 2.8 : 4.0;
                }
                else
                {
                    _swimMoveTicks=0;
                    Journal.Party.Elapsed+=CampaignEdition.Advanced ? 1.4 : 2.0;
                }
            }
            else _swimMoveTicks=0;
            return false;
        }
        _chargedSwimArrival=true;
        if(walked && ++_swimMoveTicks==2)
        {
            _swimMoveTicks=0;
            Journal.Party.Elapsed=(Math.Floor(Journal.Party.Elapsed/8)+1)*8;
        }
        return DamageSwimmers(1);
    }

    bool DamageSwimmers(int ticks)
    {
        if(ticks<=0 || !Swimming || BattleGodMode) return false;
        List<string> hits=[], drowned=[];
        var vitals=Journal.Vitals;
        foreach(int id in Journal.Party.Members)
        {
            int lost=vitals.Swim(id,ticks);
            if(lost==0) continue;
            string name=Journal.Party.Describe(id).Title;
            if(vitals.Current(id).Hp==0) drowned.Add(name);
            else hits.Add($"{name} −{lost} {GameText.T("HP")}");
        }
        if(drowned.Count==0)
        {
            if(hits.Count>0) Notify(GameText.F($"Swimming · {string.Join(", ",hits)}"));
            return false;
        }
        _awaitNeutral=MovingKeyHeld();
        const CombatCondition incapacitated=CombatCondition.Crazy|CombatCondition.Sleep|CombatCondition.Panic|
            CombatCondition.Petrified|CombatCondition.DeadCorpse|CombatCondition.DeadAshes|CombatCondition.DeadDust;
        bool survivor=Journal.Party.Members.Any(id=>vitals.Current(id) is {Hp:>0} member &&
            (member.Conditions&incapacitated)==0);
        string message=GameText.F($"{string.Join(", ",drowned)} drowned.");
        if(survivor) ShowPage("swim-loss","Swimming",message,null,"Continue",ClosePage);
        else ShowPage("drowned","The party has fallen",message,null,"Load journey",LoadJourney,
            "Start again",()=>GetTree().ReloadCurrentScene());
        return true;
    }

    bool AdvanceWaitingTime(int slots)
    {
        if(slots==0) return false;
        // Waiting advances full game-clock slots and restarts the eight-second idle timer.
        Journal.Party.Elapsed=(Math.Floor(Journal.Party.Elapsed/8)+slots)*8;
        bool drowned=DamageSwimmers(slots);
        if(!drowned) UpdateFatigue();
        return drowned;
    }

    void OpenWait()
    {
        if (MonsterWatching) { Notify("It is too dangerous to wait here."); return; }
        var (stage, w, h, _) = BeginStoneOverlay(
            "wait",
            "Wait",
            Items.Title(WorldAtlas.Find(MapId)?.Name ?? ""),
            onRailPick: id => SelectMember(id),
            activeRailId: SelectedMemberId,
            onResize: OpenWait);

        int pw = Math.Min(w - 40, 480), ph = 264;
        var panel = StoneUi.Panel(stage, (w - pw) / 2, (h - ph) / 2, pw, ph, inset: false, brass: true);
        StoneUi.Heading(panel, "Wait how many hours?", 22, 16, pw - 44, 26, 14, StoneUi.Amber);
        StoneUi.Rule(panel, 22, 48, pw - 44);

        var well = StoneUi.Well(panel, 22, 60, pw - 44, 124);
        int ww = pw - 44;
        var hours = Put(well, new SpinBox
        {
            MinValue = 0,
            MaxValue = 24,
            Step = 1,
            Alignment = HorizontalAlignment.Center,
            Name = "WaitHours"
        }, (ww - 160) / 2, 22, 160, 42);
        var spinEdit = hours.GetLineEdit();
        StoneUi.StyleLineEdit(spinEdit, 16);
        spinEdit.Alignment = HorizontalAlignment.Center;

        int startSlot = Journal.Party.TimeSlot;
        string ClockText(int slot) => $"{slot / 12:00}:{slot % 12 * 5:00}";
        var preview = StoneUi.Body(well, "", 16, 78, ww - 32, 28, 14, StoneUi.Amber,
            wrap: false, translate: false, align: HorizontalAlignment.Center, valign: VerticalAlignment.Center);
        void UpdatePreview(double v)
        {
            int hrs = Math.Clamp((int)v, 0, 24);
            int targetSlot = (startSlot + hrs * 12) % 288;
            preview.Text = hrs == 0 ? ClockText(startSlot) : $"{ClockText(startSlot)}   →   {ClockText(targetSlot)}";
        }
        UpdatePreview(hours.Value);
        hours.ValueChanged += UpdatePreview;

        StoneUi.BarButton(well, "−", (ww - 160) / 2 - 54, 22, 44, 42,
            () => hours.Value = Math.Max(hours.MinValue, hours.Value - 1), fontSize: 18, translate: false);
        StoneUi.BarButton(well, "+", (ww + 160) / 2 + 10, 22, 44, 42,
            () => hours.Value = Math.Min(hours.MaxValue, hours.Value + 1), fontSize: 18, translate: false);

        void Wait() { int value = (int)hours.Value; ClosePage(); AdvanceWaitingTime(value * 12); }
        spinEdit.TextSubmitted += _ => Wait();
        _primary = Wait;

        int btnW = (pw - 56) / 2;
        StoneUi.BarButton(panel, "Return   Esc", 22, ph - 54, btnW, 38, ReturnFromMenuPage);
        StoneUi.BarButton(panel, "Wait   ↵", pw - 22 - btnW, ph - 54, btnW, 38, Wait, name: "WaitConfirm", accent: true);
    }
}
