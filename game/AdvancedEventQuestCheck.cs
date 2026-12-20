using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

public partial class RouteCheck
{
    static Vector2I At(int x,int y)=>new(x-1,y-1);
    Button QuestButton(Func<Button,bool> matches)=>_game.FindChildren("*","Button",true,false).OfType<Button>()
        .Last(b=>b.IsVisibleInTree() && matches(b));
    static string QuestButtonLabel(Button button) =>
        button.Text.Length>0 ? button.Text
            : button.HasMeta("action_label") ? button.GetMeta("action_label").AsString()
            : button.Name.ToString();
    static bool QuestButtonMatches(Button button,string raw,string localized)
    {
        if (button.Text==localized || button.Text==localized+"   ↵" || button.Text==raw || button.Text==raw+"   ↵") return true;
        if (!button.HasMeta("action_label")) return false;
        string meta=button.GetMeta("action_label").AsString();
        return meta.Equals(raw,StringComparison.OrdinalIgnoreCase) ||
            meta.Equals(localized,StringComparison.OrdinalIgnoreCase) ||
            meta.Equals(raw+"   ↵",StringComparison.OrdinalIgnoreCase) ||
            meta.Equals(localized+"   ↵",StringComparison.OrdinalIgnoreCase);
    }
    async Task PressQuestButton(Func<Button,bool> matches)
    {
        var button=QuestButton(matches);
        Check(!button.Disabled,QuestButtonLabel(button)+" is available");
        button.EmitSignal(BaseButton.SignalName.Pressed);
        await Frames(2);
    }
    Task QuestControl(string name)=>PressQuestButton(b=>b.Name.ToString()==name);
    async Task QuestLabel(string text)
    {
        string localized=GameText.T(text);
        bool Matches(Button b)=>QuestButtonMatches(b,text,localized);
        if(!_game.FindChildren("*","Button",true,false).OfType<Button>().Any(b=>b.IsVisibleInTree() && Matches(b)))
            throw new InvalidOperationException($"Missing '{localized}' on {_game.Page}: "+
                string.Join(", ",_game.FindChildren("*","Button",true,false).OfType<Button>().Where(b=>b.IsVisibleInTree()).Select(QuestButtonLabel)));
        await PressQuestButton(Matches);
    }
    bool QuestText(string text)=>_game.FindChildren("*","Label",true,false).OfType<Label>()
        .Any(l=>l.IsVisibleInTree() && l.Text.Contains(text,StringComparison.OrdinalIgnoreCase));
    async Task ReadQuestPopups()
    {
        for(int i=0;i<24 && _game.Page is "map-story" or "map-text" or "map-trap";i++) await Tap(Key.Enter);
    }
    async Task FaceQuestTile(int map,Vector2I tile)
    {
        Check(Enumerable.Range(0,4).Any(d=>_game.GoTo(map,tile-WorldAtlas.Neighbor(d),d)),
            $"Approach map {map} ({tile.X+1},{tile.Y+1})");
        await Frames(3);
    }
    async Task TalkQuestActor(int map,int npc)
    {
        var q=_game.Journal;
        var actor=q.Events.Apply(WorldAtlas.Map(map)).ActiveActors.Single(a=>a.Type=="NPC" && a.ActorId==npc);
        await FaceQuestTile(map,actor.At(q.Party.TimeSlot));
        await Tap(Key.Space);
        Check(_game.Page=="greeting","Spoke to "+new Dialogue().Name(npc));
    }
    Task SayQuestWord(int word)=>QuestLabel(new Dialogue().Word(word));
    async Task OfferQuestItem(string verb,int id)
    {
        await QuestLabel(verb);
        var pack=_game.Journal.Inventory;
        int slot=Array.FindIndex(pack.Bag,i=>i.Id==id);
        Check(slot is >=0 and <12,"Found "+Items.Get(id).Title+" in the offer grid");
        await QuestControl("Offer"+slot);
    }
    async Task OpenQuestStock(int map,int x,int y)
    {
        await FaceQuestTile(map,At(x,y));
        await Tap(Key.Space);
        await ReadQuestPopups();
    }
    async Task TakeQuestStock(int item,bool one=false)
    {
        Check(_game.Page is "chest" or "trader" or "battle-loot","Opened the authored stock");
        await PressQuestButton(b=>b.Name.ToString().StartsWith("Stock",StringComparison.Ordinal) &&
            b.TooltipText.Contains(Items.Get(item).Title,StringComparison.OrdinalIgnoreCase));
        if (one)
            while (!QuestButton(b=>b.Name=="AmountDown").Disabled)
                await QuestControl("AmountDown");
        await QuestControl("Exchange");
    }
    void QuestHour(int hour)
    {
        var party=_game.Journal.Party;
        party.Elapsed+=((hour*12-party.TimeSlot+288)%288)*8;
    }
    async Task StepQuestTile(int map,int x,int y)
    {
        var target=At(x,y);
        await FaceQuestTile(map,target);
        Check(_game.TryStoryStep(map,target),"Trigger the authored tile-entry event");
        await ReadQuestPopups();
    }
    async Task TriggerQuestUse(int map,int x,int y,string action)
    {
        await FaceQuestTile(map,At(x,y));
        await ClearRouteEncounter();
        _game.OpenFacingContext();
        await QuestLabel(action);
        await ReadQuestPopups();
    }
    async Task FinishQuestBattle(int? group=null)
    {
        var g=_game;
        await Until(()=>g.ActiveBattle!=null || g.Page=="encounter","The authored fight starts");
        if(g.Page=="encounter") await Tap(Key.Enter);
        Check(g.ActiveBattle!=null,"Accept the real battle prompt");
        if(group is int expected) Check(g.ActiveBattle!.GroupId==expected,"Original monster group "+expected);
        Check(g.ExecuteCommand("win")=="Battle won.","Resolve the actual encounter in the replay");
        await Tap(Key.Enter);
        await ReadQuestPopups();
    }

    async Task CheckHouseAndPets()
    {
        var g=_game;
        var q=g.Journal;
        var pack=q.Inventory;
        q.Party.LearnLanguage(7); // Prepared hero speaks to animals. Quest flags start untouched.

        await CheckEquipmentJourney(untilCollapse:true);
        await OpenQuestStock(258,25,26);
        await TakeQuestStock(205);
        await Tap(Key.Escape);
        await OpenQuestStock(258,10,16);
        Check(g.Page=="locked","Grandfather's cupboard has its original lock");
        await Tap(Key.Enter);
        await ReadQuestPopups();
        await TakeQuestStock(206);
        await Tap(Key.Escape);
        Check(q.PartyItemCount(206)==1,"The key from the house opens the actual testament chest");

        await StepQuestTile(263,5,27);
        Check(g.MapId==456,"Enter the carpenter's shop by the Spannenberg door");
        await TalkQuestActor(456,37);
        await OfferQuestItem("Show item",206);
        await SayQuestWord(116);
        Check(QuestText("gold is not sufficient") && !q.Variable(225),"Theodorus refuses an unfunded contract");
        await Tap(Key.Escape);
        Check(q.Variable(224) && q.PartyItemCount(206)==1,"The carpenter has seen the will and the player keeps it");

        Check(pack.TryGiveGold(26000),"Fund the construction and supplies in the test purse");
        int gold=pack.Gold;
        await TalkQuestActor(456,37);
        await SayQuestWord(116);
        await Tap(Key.Escape);
        Check(q.Variable(225) && pack.Gold==gold-2500,"Refurbishment costs 2500 gold and completes once");
        await TalkQuestActor(456,37);
        await SayQuestWord(116);
        Check(QuestText("already completed") && pack.Gold==gold-2500,"Repeated refurbishment leaves the purse intact");
        await Tap(Key.Escape);

        await StepQuestTile(258,2,4);
        Check(g.MapId==259,"Take Grandfather's original staircase to the cellar");
        Check(g.GoTo(259,At(4,3),3),"Face the west cellar stair");
        await Tap(Key.Space);
        Check(g.MapId==458 && g.Page=="map-story","The cellar stair enters the renovated house and shows its welcome");
        await ReadQuestPopups();
        Check(g.GoTo(259,At(4,3),3),"Return to the cellar to test walking");
        KeyState(Key.W,true);
        await WalkUntil(()=>g.MapId==458,"Walk up into the refurbished house");
        KeyState(Key.W,false);
        await ReadQuestPopups();

        await TalkQuestActor(421,45);
        await SayQuestWord(127);
        await Tap(Key.Escape);
        Check(q.Variable(226),"Gustav's conversation unlocks the windgate subject");
        await TalkQuestActor(456,37);
        await SayQuestWord(115);
        await SayQuestWord(117);
        await Tap(Key.Escape);
        Check(q.Variable(227) && pack.Gold==gold-10500 && q.Events.Front(157,At(26,16),0)==1337,
            "The windgate contract charges 8000 and changes the overworld");
        await TalkQuestActor(456,37);
        await SayQuestWord(115);
        await SayQuestWord(118);
        await Tap(Key.Escape);
        Check(q.Variable(228) && pack.Gold==gold-20500 && !q.Events.EventDisabled(157,5,true),
            "Excavation costs 10000 and enables the cave entrance");

        await StepQuestTile(157,33,9);
        Check(g.MapId==459,"Enter the commissioned cave through its new overworld entrance");
        await StepQuestTile(459,5,16);
        Check(g.MapId==460,"Take the cave's authored route to the lower level");
        await StepQuestTile(460,7,6);
        Check(q.Events.EventDisabled(460,19),"The lower cave's warning reveals the giant spider");
        var spider=q.Events.Apply(WorldAtlas.Map(460)).ActiveActors.Single(a=>a.Type=="Monster");
        await FaceQuestTile(460,spider.At(q.Party.TimeSlot));
        if(g.Page=="") await Tap(Key.Space);
        if(g.Page=="encounter") await Tap(Key.Enter);
        await FinishQuestBattle();
        if(g.Page=="battle-loot") await Tap(Key.Escape);
        await OpenQuestStock(460,8,5);
        await TakeQuestStock(407);
        if(g.Page=="chest") await Tap(Key.Escape);
        Check(q.PartyItemCount(407)==1,"The real spider encounter leads to Gustav's ring");

        QuestHour(12);
        await StepQuestTile(263,17,24);
        Check(g.MapId==457,"Enter Ferdinand's hut through the Spannenberg door");
        await OpenQuestStock(457,14,9);
        Check(g.Page=="trader","Ferdinand's shop is open");
        await TakeQuestStock(404);
        await TakeQuestStock(405);
        await TakeQuestStock(406);
        await Tap(Key.Escape);
        await TalkQuestActor(273,36);
        await OfferQuestItem("Give item",406);
        await Tap(Key.Escape);
        Check(q.Variable(53) && !q.HasPartyItem(406) && !q.Events.CharacterHidden(273,3,true),
            "Pet food from the shop feeds the hungry Kasimir");
        await TalkQuestActor(457,40);
        await SayQuestWord(17);
        int beforeCat=pack.Gold;
        await QuestControl("GiveGold");
        await Tap(Key.Escape);
        Check(q.Variable(230) && pack.Gold==beforeCat-1000,"Ferdinand delivers the adopted cat for 1000 gold");

        await TriggerQuestUse(458,26,23,"Use Cat Toy");
        Check(q.Variable(232) && !q.HasPartyItem(404),"The bought toy befriends the cat and is used up");
        await StepQuestTile(263,24,17);
        Check(g.Page=="food-dealer","Use the Spannenberg food dealer");
        await QuestLabel("Buy one ration");
        await Tap(Key.Escape);
        await TalkQuestActor(458,38);
        int rations=pack.Food;
        await QuestControl("GiveFood");
        await Tap(Key.Escape);
        Check(q.Variable(236) && pack.Food==rations-1,"A ration feeds the adopted cat through the food option");

        await TalkQuestActor(457,40);
        await SayQuestWord(119);
        await Tap(Key.Escape);
        Check(q.Variable(231),"Ferdinand grants the dog after the cat is befriended");
        await TriggerQuestUse(458,14,23,"Use Dog Toy");
        Check(q.Variable(233) && !q.HasPartyItem(405),"The bought toy befriends the dog and is used up");
        await TalkQuestActor(457,40);
        Check(q.PartyItemCount(208)==0 && !q.Variable(234),"The reward awaits collection");
        await Tap(Key.Escape);
        await TalkQuestActor(457,40);
        await QuestLabel("Take items");
        await Tap(Key.Escape);
        Check(q.Variable(234) && q.PartyItemCount(208)==1,"Collect Ferdinand's Silver Cutlery exactly once");

        // Regression: Grandfather's secret-room bookshelf (Map 262 text[3]) strips General Changes / Generelle Änderungen
        await FaceQuestTile(262,At(8,2));
        await Tap(Key.Space);
        Check(g.Page=="map-decision","Grandfather's secret-room bookshelf prompts to read the Episode III book");
        await Tap(Key.Enter);
        Check(g.Page=="map-story" && QuestText("green jewel") && QuestText("Spannenberg") && QuestText("Burnville") &&
            !QuestText("general changes") && !QuestText("attacks per round"),
            "Secret-room bookshelf note keeps Episode III quest remarks and omits the General Changes balance list");
        await ReadQuestPopups();
        using (var deDoc=System.Text.Json.JsonDocument.Parse(FileAccess.GetFileAsString("res://art/advanced/german/world/map-texts.json")))
        {
            string deRaw=deDoc.RootElement.GetProperty("262").GetProperty("Texts")[3].GetString()!;
            string deFiltered=Expedition.FilterStoryMapText(262,3,deRaw);
            Check(deFiltered.Contains("EPISODE III - THE GREEN JEWEL",StringComparison.OrdinalIgnoreCase) &&
                deFiltered.Contains("SPANNENBERG",StringComparison.OrdinalIgnoreCase) &&
                deFiltered.Contains("BURNVILLE",StringComparison.OrdinalIgnoreCase) &&
                !deFiltered.Contains("GENERELLE ÄNDERUNGEN",StringComparison.OrdinalIgnoreCase) &&
                !deFiltered.Contains("ATTACKEN PRO RUNDE",StringComparison.OrdinalIgnoreCase),
                "German secret-room bookshelf note keeps Episode III quest remarks and omits Generelle Änderungen");
            string deSign233=deDoc.RootElement.GetProperty("233").GetProperty("Texts")[0].GetString()!;
            string deSignRunic=Quest.Typeset(deSign233,decodeRunes:false);
            string deSignReadable=Quest.Typeset(deSign233,decodeRunes:true);
            Check(RuneText.ContainsRunes(deSignRunic) && deSignRunic.Contains((char)(RuneText.FirstRune+27)) &&
                !deSignRunic.Contains('$') && !deSignRunic.Contains("SNAKESIGN",StringComparison.OrdinalIgnoreCase) &&
                !RuneText.ContainsRunes(deSignReadable) && deSignReadable.Contains("SNAKESIGN",StringComparison.OrdinalIgnoreCase) &&
                !deSignReadable.Contains('$'),
                "German runic signpost encodes Ü/letters to authentic runes without Rune-Table and decodes cleanly with it");
        }
        string unclosedOrb=q.FormatText(WorldAtlas.Map(465).GetText(2));
        Check(!q.HasRuneAlphabet && RuneText.ContainsRunes(unclosedOrb) &&
            unclosedOrb.Contains("discover some runes",StringComparison.OrdinalIgnoreCase) &&
            !unclosedOrb.Contains("map is the key",StringComparison.OrdinalIgnoreCase),
            "Unclosed Advanced ~RUN1~ glass orb text still renders its runic clue as runes");

        Checkpoint.Save(g);
        await Tap(Key.F9);
        Check(q.PartyItemCount(407)==1 && q.PartyItemCount(208)==1 &&
            new[]{224,225,226,227,228,230,231,232,233,234,236}.All(id=>q.Variable(id)),
            "Construction, pets and both earned rewards survive a native save and reload");
    }

    async Task CheckAdvancedEventSites()
    {
        var g=_game;
        var q=g.Journal;
        var pack=q.Inventory;
        // Set the hero's adventure stats for the dungeon fixtures. Quest flags and stock come from play.
        q.Vitals.Reward(1,"MaxHitPoints","Increase",0,250,false);
        q.Vitals.Reward(1,"HitPoints","Fill",0,0,false);
        q.Vitals.Reward(1,"MaxAttribute","Increase",0,100,false);
        q.Vitals.Reward(1,"MaxAttribute","Increase",2,100,false);
        q.Vitals.Reward(1,"Attribute","Increase",2,90,false);

        await OpenQuestStock(258,6,5);
        await TakeQuestStock(130);
        await Tap(Key.Escape);
        await StepQuestTile(258,2,4);
        Check(g.MapId==259 && q.Events.EventDisabled(259,2),"The cellar entrance message runs and is acknowledged");
        q.ActivateBuff(1,10,100);
        int torches=q.PartyItemCount(130);
        await TriggerQuestUse(259,6,17,"Use Torch");
        Check(q.Events.EventDisabled(259,9) && q.BuffLevel(0)==1 && q.BuffLevel(1)==10 &&
            q.PartyItemCount(130)==torches-1,"The torch removes the web, grants Light, preserves Shield and spends one torch");

        await OpenQuestStock(258,28,24);
        await TakeQuestStock(138);
        await Tap(Key.Escape);
        await OpenQuestStock(366,19,10);
        Check(g.Page=="locked","The Antique Book is in locked native chest 222");
        await Tap(Key.Enter);
        await ReadQuestPopups();
        await TakeQuestStock(362);
        if(g.Page=="chest") await Tap(Key.Escape);
        await TriggerQuestUse(380,11,14,"Use Antique Book");
        Check(q.Variable(328),"Place the book on the real vault pedestal");

        await TriggerQuestUse(380,13,22,"Use");
        Check(!q.Variable(329),"Strength below 50 cannot push the trial wall");
        q.Vitals.Reward(1,"Attribute","Increase",0,85,false);
        await TriggerQuestUse(380,10,21,"Use");
        await TriggerQuestUse(380,13,22,"Use");
        Check(q.Variable(329),"Strength above 50 opens the wall through the authored event");
        await TriggerQuestUse(380,14,15,"Use");
        Check(q.Variable(330),"Dexterity opens the lightning panel");
        await TriggerQuestUse(380,14,15,"Use");
        Check(q.Variable(336) && q.PartyItemCount(489)==1,"The opened panel yields a Lightning Core");

        foreach(var (tile,flag,stat) in new[]{(At(5,24),344,1),(At(17,24),345,2),(At(11,18),346,0)})
        {
            int before=q.Vitals.Development(1).MaxAttributes[stat];
            await TriggerQuestUse(380,tile.X+1,tile.Y+1,"Look");
            Check(g.Page=="map-decision","The green light requests a choice");
            await Tap(Key.Enter);
            await ReadQuestPopups();
            Check(q.Variable(flag) && q.Vitals.Development(1).MaxAttributes[stat]==before+5,
                "The chosen trial advances and raises the named attribute limit");
        }
        await TriggerQuestUse(380,17,4,"Look");
        await TakeQuestStock(488);
        if(g.Page=="chest") await Tap(Key.Escape);
        Check(q.Variable(347) && q.PartyItemCount(488)==1,"The guardian gives the earned green sphere");

        await OpenQuestStock(466,28,3);
        await TakeQuestStock(432);
        if(g.Page=="chest") await Tap(Key.Escape);
        Check(q.PartyItemCount(432)==1,"Take the Magic Raft from the Black Mountains chest");
        await StepQuestTile(464,14,2);
        Check(g.MapId==467 && !q.HasPartyItem(432) && q.Travel.At(467,29,21)?.Type=="Raft",
            "The real route to the Lava Stream unfolds the raft in the river");
        Check(g.GoTo(467,At(30,23),0),"Stand on the shore facing the raft");
        KeyState(Key.W,true);
        await WalkUntil(()=>g.World!.Feet.Y<21.99f,"Step onto the raft's authored square");
        KeyState(Key.W,false);
        await Frames(18);
        await Tap(Key.T);
        Check(q.Travel.Mode==TravelMode.Raft && q.Travel.At(467,29,21)==null,
            "Board the placed raft through the normal controls");

        Checkpoint.Save(g);
        await Tap(Key.F9);
        Check(q.Travel.Mode==TravelMode.Raft && g.MapId==467,"Reload on the raft in the Lava Stream");
        var channel=new (int X,int Y)[]{(30,21),(29,21),(29,20),(29,19),(28,19),(28,18),(28,17),
            (27,17),(27,16),(26,16),(26,15),(25,15),(24,15),(23,15),(23,16)};
        foreach(var (x,y) in channel)
        {
            var next=At(x,y);
            var current=(Vector2I)g.World!.Feet.Floor();
            var step=next-current;
            Key key=step.X<0 ? Key.A : step.X>0 ? Key.D : step.Y<0 ? Key.W : Key.S;
            KeyState(key,true);
            try { await Until(()=>(Vector2I)g.World!.Feet.Floor()==next,$"Sail to ({x},{y})"); }
            finally { KeyState(key,false); }
            await Frames(21);
        }
        await Tap(Key.T);
        Check(q.Travel.Mode==TravelMode.Walk && q.Travel.At(467,22,15)?.Type=="Raft",
            "Sail to the next landing and leave the raft there");
        await TriggerQuestUse(377,3,6,"Use");
        Check(q.Variable(292),"Isdir's crystal asks for a restless soul");
        QuestHour(12);
        await FaceQuestTile(263,At(9,6));
        g.OpenFacingContext();
        await QuestLabel("Look");
        Check(QuestText("can't find out why"),"The grave gives its daytime clue");
        await ReadQuestPopups();
        QuestHour(23);
        await FaceQuestTile(263,At(9,6));
        g.OpenFacingContext();
        await QuestLabel("Look");
        Check(QuestText("bluish glow"),"The same grave shows its night clue");
        await ReadQuestPopups();
        await TriggerQuestUse(263,9,6,"Use");
        await FinishQuestBattle(128);
        await TakeQuestStock(453);
        if(g.Page=="battle-loot") await Tap(Key.Escape);
        Check(q.Variable(295) && q.PartyItemCount(453)==1,"The nighttime ambush yields the Restless Soul");
        await TriggerQuestUse(377,3,6,"Use");
        Check(q.Variable(288) && !q.HasPartyItem(453),"Return the earned soul to Isdir's crystal");
    }
}
