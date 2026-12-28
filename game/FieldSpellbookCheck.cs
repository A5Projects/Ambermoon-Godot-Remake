using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

public partial class RouteCheck
{
    async Task CheckFieldSpellbook()
    {
        var g=_game;
        var q=g.Journal;
        var v=q.Vitals;
        T Visible<T>(string name) where T:Control=>
            g.FindChildren(name,"",true,false).OfType<T>().Single(c=>c.IsVisibleInTree());
        async Task Click(string name)
        {
            var button=Visible<Button>(name);
            Check(!button.Disabled,name+" accepts the command");
            button.EmitSignal(BaseButton.SignalName.Pressed); await Frames(2);
        }
        async Task SelectSpell(int id)
        {
            var list=Visible<ItemList>("FieldSpells");
            int row=Enumerable.Range(0,list.ItemCount).Single(i=>list.GetItemMetadata(i).AsInt32()==id);
            list.Select(row); list.EmitSignal(ItemList.SignalName.ItemSelected,(long)row); await Frames(2);
        }
        async Task SelectMember(string name,int id)
        {
            var list=Visible<OptionButton>(name); int row=list.GetItemIndex(id);
            list.Select(row); list.EmitSignal(OptionButton.SignalName.ItemSelected,(long)row); await Frames(2);
        }

        Check(g.GoTo(258,new(1,14),0),"Return to the house for camp magic");
        q.Party.Join(6); q.Party.Join(5);
        g.SelectMember(6); g.ExecuteCommand("godmode 1");
        await Tap(Key.Escape); await Click("TabMagic");
        await SelectSpell(15);
        Check(Visible<Button>("CastFieldSpell").Disabled,"Wake the Dead is camp-only");
        await Tap(Key.Escape); await Click("MenuResume"); await Tap(Key.R); await Click("CampMagic");
        int sp=v.Current(6).Sp;
        v.SetRemains(8,CombatCondition.DeadDust);
        await SelectSpell(17); await SelectMember("SpellTarget",8); await Click("CastFieldSpell");
        Check(v.Current(8).Hp==0 && v.Current(8).Conditions.HasFlag(CombatCondition.DeadAshes),"Change Dust produces ashes");
        await SelectSpell(16); await Click("CastFieldSpell");
        Check(v.Current(8).Hp==0 && v.Current(8).Conditions.HasFlag(CombatCondition.DeadCorpse),"Change Ashes restores an intact corpse");
        await SelectSpell(15); await Click("CastFieldSpell");
        Check(v.Current(8).Hp==1 && !v.Current(8).Conditions.HasFlag(CombatCondition.DeadCorpse) && v.Current(6).Sp==sp-500,
            "Wake the Dead revives Egil at 1 HP and the three transformations cost 500 SP");
        v.SetRemains(8,CombatCondition.DeadCorpse); v.SetRemains(1,CombatCondition.DeadAshes);
        await SelectSpell(20); await Click("CastFieldSpell");
        Check(v.Current(8).Hp==v.MaxHp(8) && v.Current(1).Hp==0 && v.Current(1).Conditions.HasFlag(CombatCondition.DeadAshes),
            "Resurrection restores full HP to corpses and leaves ashes untouched");
        v.SetRemains(1,CombatCondition.None,true);
        v.SetRemains(8,CombatCondition.DeadCorpse); v.Rest(6);
        v.Reward(6,"Skill","Decrease",9,65535,false); g.ExecuteCommand("godmode 0");
        var prevDiff=g.CurrentDifficulty;
        try
        {
            g.CurrentDifficulty=CombatDifficulty.Story;
            await SelectSpell(15); await Click("CastFieldSpell");
            Check(v.Current(8).Hp==1 && !v.Current(8).Conditions.HasFlag(CombatCondition.DeadCorpse),
                "At Use Magic 0 on Story difficulty, Wake the Dead succeeds without godmode (100% cast chance)");
            v.SetRemains(8,CombatCondition.DeadCorpse); v.Rest(6);
            g.CurrentDifficulty=CombatDifficulty.Hard;
            await SelectSpell(15); await Click("CastFieldSpell"); await SelectSpell(16); await Click("CastFieldSpell");
            Check(v.Current(8).Hp==0 && v.Current(8).Conditions.HasFlag(CombatCondition.DeadDust),
                "At Use Magic 0 on Hard difficulty a failed revival burns the body; a failed Change Ashes then leaves dust");
        }
        finally { g.CurrentDifficulty=prevDiff; }
        await Tap(Key.Escape);
        Check(g.Page=="camp","Escape from camp magic returns to the same camp");
        await Tap(Key.Escape);
        if(g.Page=="explore-menu") await Click("MenuResume");
        g.SelectMember(5); g.ExecuteCommand("godmode 1");
        Check(g.GoTo(263,new(15,28),1),"Reach Spannenberg facing east for the compass");
        await Tap(Key.Escape); await Click("TabMagic");
        await SelectSpell(67); await Click("CastFieldSpell");
        Check(g.Page=="spell-reading" && Visible<Label>("CompassBearing").Text=="Facing east","Magical Compass reports the current town heading");
        await Capture("magical-compass");
        await Tap(Key.Escape); await SelectSpell(66); await Click("CastFieldSpell");
        var texture=Visible<TextureRect>("SpellMap").Texture;
        using(var image=texture.GetImage())
            Check(image.GetSize()==new Vector2I(2*WorldAtlas.Map(263).Width,2*WorldAtlas.Map(263).Height) &&
                image.GetData().Chunk(3).Select(c=>Convert.ToHexString(c)).Distinct().Count()>5,
                "Map View paints this town’s actual wall colours at two by two pixels per cell");
        await Capture("magical-map");
        await Tap(Key.Escape); await Tap(Key.Escape); await Click("MenuResume");
        Check(g.GoTo(156,new(41,36)),"Visit the edge of a world section");
        await Tap(Key.Escape); await Click("TabMagic"); await SelectSpell(66); await Click("CastFieldSpell");
        Check(Visible<TextureRect>("SpellMap").Texture.GetSize()==new Vector2I(144,112),
            "The overland Map View includes neighbouring sections in its 72 by 56 tile area");
        await Tap(Key.Escape); await Tap(Key.Escape); await Click("MenuResume");
        g.ExecuteCommand("godmode 0");
    }
}
