using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

public partial class RouteCheck
{
    // Reposition between source event sites, like the published quest checks.
    // Every item comes from its original stock or conversation.
    private async Task CheckEquipmentJourney(bool untilCollapse=false)
    {
        var g=_game;
        var q=g.Journal;
        var pack=q.Inventory;
        async Task Face(int map,Vector2I target)
        {
            for (int facing=0;facing<4;facing++)
                if (g.GoTo(map,target-WorldAtlas.Neighbor(facing),facing)) { await Frames(3); return; }
            throw new InvalidOperationException($"No open tile beside {map} {target}");
        }
        async Task Use(int map,int x,int y)
        {
            await Face(map,new(x-1,y-1)); await Tap(Key.Space);
        }
        async Task ClickItem(string prefix,int id)
        {
            var button=g.FindChildren(prefix+"*","Button",true,false).OfType<Button>().First(b=>
                b.IsVisibleInTree() && !b.Disabled && b.TooltipText==Items.Get(id).Title);
            button.EmitSignal(BaseButton.SignalName.Pressed); await Frames(2);
        }
        async Task Take(int id)
        {
            await ClickItem("Stock",id); PressPartyButton("Take"); await Frames(3);
        }
        async Task Stock(int map,int x,int y)
        {
            await Use(map,x,y);
            if (g.Page=="locked") await Tap(Key.Enter);
            Check(g.Page=="chest",$"Opened stock on {map} at ({x},{y})");
        }
        async Task Talk(int map,int npc)
        {
            var actor=q.Events.Apply(WorldAtlas.Map(map)).ActiveActors.Single(a=>a.Type=="NPC" && a.ActorId==npc && !a.Popup);
            await Face(map,actor.At(q.Party.TimeSlot)); await Tap(Key.Space);
            Check(g.Page=="greeting",$"Reached {new Dialogue().Name(npc)} in person");
        }
        async Task Say(int id)
        {
            PressPartyButton(new Dialogue().Word(id)); await Frames(2); await Tap(Key.Enter);
            if(g.Page=="farewell") await Tap(Key.Enter);
        }
        async Task GiveHorse()
        {
            PressPartyButton("Give item"); await Frames(2); await ClickItem("Offer",270); await Tap(Key.Escape);
        }

        await Tap(Key.Space); await Say(0);
        await Stock(258,6,5); await TakeQuestStock(130,one:true); await Tap(Key.Escape);
        await LightCarriedTorch();
        await Use(260,25,8); await Tap(Key.Enter);
        Check(q.Knows(2),"The collapsed passage adds Cave-In to the dictionary");
        await Talk(258,1); await Say(2);
        Check(q.Knows(3) && q.Variable(8163),"Grandfather names Tolimar and teaches Tools");
        await Talk(270,10); await Say(3);
        Check(q.Variable(8191),"Tolimar asks for his four stolen horseshoes");
        await Stock(258,28,24); await Take(138); await Tap(Key.Escape);
        await Stock(274,19,5); await Take(270); await Tap(Key.Escape);
        await Stock(275,2,9); await Take(270); await Take(138); await Tap(Key.Escape);
        await Stock(275,9,2); await Take(270); await Tap(Key.Escape);
        await Talk(270,10); await GiveHorse();
        Check(pack.CountItem(270)==3 && !q.Variable(8186),"Offering only three horseshoes leaves them in the pack");

        Check(g.GoTo(276,new(4,17),1),"Approach Nagier’s chamber from outside its locked door");
        await Frames(3); await Tap(Key.Space); await Tap(Key.Enter);
        Check(g.Page=="" && !q.Locks.Blocks(WorldAtlas.Map(276),new(5,17),q.Events),"A recovered pick opens the chamber");
        Input.ActionPress("move_up");
        try { await Until(()=>g.Page=="map-story","Enter Nagier’s chamber on foot"); }
        finally { Input.ActionRelease("move_up"); }
        await Tap(Key.Enter);
        Check(g.Page=="map-decision","Nagier offers peace"); await Tap(Key.Enter);
        while (g.Page=="map-story") await Tap(Key.Enter);
        await Talk(276,16); await Tap(Key.Escape);
        Check(q.Variable(60) && pack.HasItem(267) && pack.HasItem(279),"Sparing Nagier earns his letter and key");
        await Stock(276,11,23); await Take(270); await Tap(Key.Escape);
        Check(pack.CountItem(270)==4,"All four horseshoes came from the bandit house");
        await Talk(270,10); await GiveHorse();
        Check(q.Variable(8186) && pack.CountItem(270)==0 && new[]{141,142,143}.All(pack.HasItem)
            && pack.EarnedExperience>=50,"Tolimar trades the four horseshoes for his three tools and experience");
        await Stock(260,26,7); await Take(209);
        Check(!q.BroughtAmber && pack.HasItem(209),"The amber is in the pack before clearing the cave-in");
        q.Party.Join(8);
        pack.GiveTo(q.Vitals.InventoryFor(8),false,Array.FindIndex(pack.Bag,s=>s.Id==142));
        Check(!pack.HasItem(142) && q.PartyItemCount(142)==1,"Egil carries Tolimar’s only pick-axe");
        await Face(260,new(25,9));
        g.OpenFacingContext();
        PressPartyButton("Use "+Items.Get(142).Title);
        await Frames(2);
        while (g.Page=="map-story") await Tap(Key.Enter);
        Check(q.Variable(11) && q.BroughtAmber && !q.Variable(8189) && q.Events.CharacterHidden(258,0,false)
            && !q.Events.CharacterHidden(258,1,true),"Using the pickaxe opens the cave and activates the alternate amber return");
        if(untilCollapse) return;
        await Face(261,new(12,10));
        await Tap(Key.Space);
        while (g.Page=="map-story") await Tap(Key.Enter);
        Check(!q.Events.EventDisabled(261,21),"Space alone does not auto-use the pickaxe on the second obstruction");
        g.SelectMember(8);
        await Tap(Key.I);
        int pickSlot=Array.FindIndex(q.Vitals.InventoryFor(8).Bag,s=>s.Id==142);
        Check(pickSlot is >=0 and <12,"Pick-Axe is visible in Egil's pack");
        await QuestControl("Bag"+pickSlot);
        Check(QuestButton(b=>b.Name=="UseMagicItem").Text=="Use" && QuestButton(b=>b.Name=="UseItem").Text=="Equip",
            "Equippable map-use item exposes Use alongside Equip in Inventory");
        await QuestControl("UseMagicItem");
        await Frames(2);
        while (g.Page=="map-story") await Tap(Key.Enter);
        g.SelectMember(1);
        Check(q.Events.EventDisabled(261,21),"Using the pickaxe from Egil's Inventory clears the second obstruction");
        await Stock(261,11,11); await Take(Items.All.Single(i=>i.Name=="STEEL HELM").Id); await Tap(Key.Escape);
        await Talk(258,2); await Tap(Key.Enter);
        Check(q.MetAnthony && g.Page=="","Father Anthony departs for the healers after giving the news");
        await Use(263,3,3); await Tap(Key.Enter);
        Check(q.VisitedGrave && q.Events.EventDisabled(263,9),"Reading the grave completes Grandfather’s equipment story");
        Checkpoint.Save(g); await Tap(Key.F9);
        Check(q.VisitedGrave && q.MetAnthony && pack.HasItem(209) && q.Locks.ChestOpen(23),"The grave, priest, amber and equipment chest survive reload");
        await Face(428,new(3,4));
        await Tap(Key.Space);
        while (g.Page=="map-story") await Tap(Key.Enter);
        Check(!q.Variable(193),"Space alone does not auto-use Shandra's Amber at his coffin");
        g.OpenFacingContext();
        PressPartyButton("Use "+Items.Get(209).Title);
        await Frames(2);
        while (g.Page=="map-story") await Tap(Key.Enter);
        Check(g.Page=="chest" && q.Variable(193),"Shandra answers the amber at his coffin");
        await Take(366);
        if (g.Page=="chest") await Tap(Key.Escape);
        Check(q.Events.EventDisabled(428,7) && pack.HasItem(366),"Taking Shandra’s book key advances the story to the library");

        // Regression: Spannenberg Karsten wall sign (263, (11,3)) + underfoot Netsrak's Staff UseItem (263, (11,2))
        Check(g.GoTo(263,new(11,2),2),"Stand before the Karsten wall sign in Spannenberg");
        await Frames(3);
        await Tap(Key.Space);
        Check(g.Page=="map-story" && g.MapId==263 && QuestText("Karsten was here"),
            "Space reads the Karsten wall sign without Netsrak's Staff");
        await Tap(Key.Enter);
        string staffUseLabel="Use "+Items.Get(235).Title;
        g.OpenFacingContext();
        Check(g.Page=="context" &&
            g.FindChildren("*","Button",true,false).OfType<Button>().Any(b=>b.IsVisibleInTree() && b.Text=="Look") &&
            !g.FindChildren("*","Button",true,false).OfType<Button>().Any(b=>b.IsVisibleInTree() && b.Text.Equals(staffUseLabel,StringComparison.OrdinalIgnoreCase)),
            "Context menu offers Look without Netsrak's Staff");
        await Tap(Key.Escape);

        Check(pack.TryGiveItem(235,1,out _),"Add Netsrak's Staff to the hero's pack");
        await Tap(Key.Space);
        Check(g.Page=="map-story" && g.MapId==263 && QuestText("Karsten was here"),
            "Space still reads the Karsten sign instead of silently auto-triggering Netsrak's Staff");
        await Tap(Key.Enter);
        g.ExecuteQuickSlot(Expedition.QuickSlot.Use);
        await Frames(2);
        Check(g.Page=="context" && g.MapId==263 &&
            g.FindChildren("*","Button",true,false).OfType<Button>().Any(b=>b.IsVisibleInTree() && b.Text=="Look") &&
            g.FindChildren("*","Button",true,false).OfType<Button>().Any(b=>b.IsVisibleInTree() && b.Text.Equals(staffUseLabel,StringComparison.OrdinalIgnoreCase)),
            "Hand quick action opens the context menu with both Look and Use Netsrak's Staff");
        PressPartyButton(staffUseLabel);
        await Frames(3);
        Check(g.MapId==257,"Explicit context-menu Use Netsrak's Staff opens the Secret Thalion Office");

        Check(g.GoTo(263,new(11,2),2),"Return before the Karsten wall sign to verify Inventory Use");
        await Frames(3);
        int staffSlot=Array.FindIndex(pack.Bag,s=>s.Id==235);
        Check(staffSlot>=0,"Netsrak's Staff is still in the hero's pack");
        if (staffSlot>=12) { pack.Move(staffSlot,0); staffSlot=0; }
        await Tap(Key.I);
        await QuestControl("Bag"+staffSlot);
        var invUse=QuestButton(b=>b.Name=="UseItem");
        Check(!invUse.Disabled && invUse.Text=="Use","Netsrak's Staff exposes Use in Inventory when standing on its trigger");
        await QuestControl("UseItem");
        await Frames(3);
        Check(g.MapId==257,"Using Netsrak's Staff from Inventory also opens the Secret Thalion Office");

        // Regression: Unlooted post-combat floor spoils merge stacks, despawn after 24h, and protect Important/Quest items
        int monsterSlot=WorldAtlas.Map(259).Characters.First(a=>a.Type=="Monster").Slot;
        var normalCell=new Vector2I(6,17);
        var keyCell=new Vector2I(7,17);
        var legacyCell=new Vector2I(8,17);
        q.Spoils.Restore(null);
        double droppedAt=q.Party.Elapsed;
        q.Spoils.Drop(259,monsterSlot,normalCell,[new(130,3,1,0)],5,1,droppedAt);
        var mergedPile=q.Spoils.Drop(259,monsterSlot,normalCell,[new(130,4,1,0)],7,2,droppedAt);
        Check(mergedPile.Stock.Gold==12 && mergedPile.Stock.Food==3 &&
            mergedPile.Stock.Slots[0].Id==130 && mergedPile.Stock.Slots[0].Amount==7 && mergedPile.Stock.Slots[1].Empty,
            "EncounterSpoils merges stackable items and totals across stacked patrol drops");
        q.Spoils.Drop(259,monsterSlot,keyCell,[new(284,1,1,0)],0,0,droppedAt);
        q.Spoils.Drop(259,monsterSlot,legacyCell,[new(130,1,1,0)],1,0);
        Check(EncounterSpoils.Valid(q.Spoils.Capture()),"EncounterSpoils with DroppedAt timestamps validate cleanly");
        Check(!q.Spoils.PruneExpired(droppedAt+EncounterSpoils.DespawnDuration*.5) &&
            q.Spoils.At(259,normalCell)!=null && q.Spoils.At(259,keyCell)!=null &&
            q.Spoils.At(259,legacyCell)?.DroppedAt==droppedAt+EncounterSpoils.DespawnDuration*.5,
            "Floor spoils remain at 12h and legacy untimed spoils receive a fresh 24h grace timestamp");
        Check(q.Spoils.PruneExpired(droppedAt+EncounterSpoils.DespawnDuration) &&
            q.Spoils.At(259,normalCell)==null && q.Spoils.At(259,keyCell)!=null && q.Spoils.At(259,legacyCell)!=null,
            "Non-quest floor spoils despawn after 24 in-game hours while Important quest items remain protected");
        Check(q.Spoils.PruneExpired(droppedAt+EncounterSpoils.DespawnDuration*1.5) &&
            q.Spoils.At(259,legacyCell)==null && q.Spoils.At(259,keyCell)!=null,
            "Legacy untimed spoils despawn 24h after grace stamp while Important quest items never despawn");
        q.Spoils.Restore(null);

        // Regression (Item #3): Intelligence Potion (226) raises Nelvin (67/70 INT) up to his 70 cap, then refuses without wasting it
        q.Party.Join(10);
        var nelvinBefore=q.Vitals.Development(10);
        Check(nelvinBefore.Attributes[1]==67 && nelvinBefore.MaxAttributes[1]==70,
            "Nelvin starts at 67/70 Intelligence (Half-Elf cap 70)");
        Check(pack.TryGiveItem(226,2,out _),"Add two Intelligence Potions to the hero's pack");
        int intPotSlot=Array.FindIndex(pack.Bag,s=>s.Id==226);
        string firstDrink=q.Vitals.UseInventoryItem(pack,false,intPotSlot,10,q);
        int nelvinAfterFirst=q.Vitals.Development(10).Attributes[1];
        Check(firstDrink.Contains("gained +",StringComparison.OrdinalIgnoreCase) && nelvinAfterFirst>67 && nelvinAfterFirst<=70 && pack.CountItem(226)==1,
            "Intelligence Potion raises Nelvin's Intelligence when below his 70 cap");
        if (nelvinAfterFirst<70) q.Vitals.Reward(10,"Attribute","Increase",1,70-nelvinAfterFirst,false);
        intPotSlot=Array.FindIndex(pack.Bag,s=>s.Id==226);
        string cappedDrink=q.Vitals.UseInventoryItem(pack,false,intPotSlot,10,q);
        Check(cappedDrink.Contains("would gain nothing",StringComparison.OrdinalIgnoreCase) && pack.CountItem(226)==1,
            "At 70/70 cap, Intelligence Potion refuses cleanly without wasting the potion");

        // Regression (Item #9): Runes render as authentic Ambermoon runes unless ANY party member carries Rune-Table (145)
        Check(RuneText.Font!=null && ThemeDB.FallbackFont.Fallbacks.Contains(RuneText.Font),
            "Authentic Ambermoon rune fallback font is built from glyphs.png and attached to ThemeDB.FallbackFont");
        Check(!q.HasRuneAlphabet,"Party starts without the Rune-Table (145)");
        await Face(263,new(6,20));
        await Tap(Key.Space);
        var signLabel=g.FindChildren("*","Label",true,false).OfType<Label>().First(l=>l.IsVisibleInTree() && l.Text.Contains("motto of our family",StringComparison.OrdinalIgnoreCase));
        Check(g.Page=="map-story" && RuneText.ContainsRunes(signLabel.Text) &&
            !signLabel.Text.Contains("Knowledge is power",StringComparison.OrdinalIgnoreCase),
            "Without Rune-Table, Map 263 sign renders its ~RUN1~ span as runes while keeping normal prose readable");
        await Capture("spannenberg-runes-locked");
        await Tap(Key.Enter);
        string banditNoteRunic=q.FormatText(Items.Get(274).ReadText!);
        string galaStatueRunic=q.FormatText(WorldAtlas.Map(285).GetText(15));
        Check(RuneText.ContainsRunes(banditNoteRunic) && !banditNoteRunic.Contains("Left, right",StringComparison.OrdinalIgnoreCase) &&
            RuneText.ContainsRunes(galaStatueRunic) && !galaStatueRunic.Contains('$'),
            "Without Rune-Table, item ReadText and spaced rune statues render as runes with $ hard-spaces decoded");

        Check(pack.TryGiveItem(145,1,out _),"Acquire Rune-Table (145) and hand it to companion Egil");
        pack.GiveTo(q.Vitals.InventoryFor(8),false,Array.FindIndex(pack.Bag,s=>s.Id==145));
        Check(q.HasRuneAlphabet && !pack.HasItem(145),"Rune-Table works party-wide when carried by any companion");
        await Tap(Key.Space);
        var signReadable=g.FindChildren("*","Label",true,false).OfType<Label>().First(l=>l.IsVisibleInTree() && l.Text.Contains("motto of our family",StringComparison.OrdinalIgnoreCase));
        Check(g.Page=="map-story" && !RuneText.ContainsRunes(signReadable.Text) &&
            signReadable.Text.Contains("Knowledge is power",StringComparison.OrdinalIgnoreCase),
            "With Rune-Table in any party member's inventory, the same sign displays readable text");
        await Capture("spannenberg-runes-decoded");
        await Tap(Key.Enter);
        string banditNoteReadable=q.FormatText(Items.Get(274).ReadText!);
        Check(!RuneText.ContainsRunes(banditNoteReadable) && banditNoteReadable.Contains("Left, right, centre, right",StringComparison.OrdinalIgnoreCase),
            "With Rune-Table carried party-wide, runic notes display readable text");
        q.RemovePartyItems(145,1);
        Check(!q.HasRuneAlphabet && RuneText.ContainsRunes(q.FormatText(WorldAtlas.Map(263).GetText(5))),
            "Removing the Rune-Table restores runic display immediately");

        // Regression (#175 Item #3): NPC exchanges (Sandire Monster Eye, GiveItem, gold rewards) target selected companion
        await CheckActiveMemberNpcExchange();
    }

    async Task LightCarriedTorch()
    {
        int slot=Array.FindIndex(_game.Journal.Inventory.Bag,s=>s.Id==130 && s.Amount>0);
        Check(slot is >=0 and <12,"The party took a torch from the house supplies");
        await Tap(Key.I);
        await QuestControl("Bag"+slot);
        await QuestControl("LightItem");
        await Tap(Key.Escape);
        Check(_game.Journal.BuffLevel(0)>0,"The party lights the torch before searching the cave");
    }
}
