using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

public partial class RouteCheck
{
    async Task CheckAdvancedEventTiming()
    {
        var g=_game;
        var q=g.Journal;
        Check(g.GoTo(469,At(10,7),0),"Enter the Desert Temple with no light source");
        g.TryStoryStep(469,At(10,9));
        Check(g.Page=="map-story" && QuestText("pitch black"),"The unlit temple describes what the party can feel");
        await ReadQuestPopups();
        Check(q.Events.EventDisabled(469,12) && !q.Events.EventDisabled(469,32),"The darkness branch leaves the visible arrival event available");
        q.ChangeBuffs(0,true,3,200);
        g.TryStoryStep(469,At(10,8));
        Check(g.Page=="map-story" && QuestText("cave under the sand"),"The lit temple describes the room and walls");
        await ReadQuestPopups();
        Check(q.Events.EventDisabled(469,32),"Reading the visible arrival text advances that branch");

        Check(g.GoTo(286,At(28,6),0),"Reach the walkway at the Burnville library");
        await WalkToCell(Key.W,28,5);
        Check(g.Page=="map-story" && QuestText("library of the healers"),"First step onto the library sign shows its plaque");
        await ReadQuestPopups();
        await WalkToCell(Key.D,29,5);
        Check(g.Page=="","Adjacent square sharing the library event stays quiet");
        await WalkToCell(Key.W,29,4);
        Check(g.Page=="map-story","The next distinct movement event can still open a popup");
        await ReadQuestPopups();

        q.Vitals.Reward(1,"Conditions","Add",4,1,false);
        Check(g.GoTo(286,At(28,6),0),"Return to the signs while the active member is blind");
        await WalkToCell(Key.W,28,5);
        Check(g.Page=="","An ordinary movement sign is hidden from a blind member");
        Check(g.GoTo(259,At(4,5),2),"Reach the cellar entrance while blind");
        g.TryStoryStep(259,At(4,5));
        Check(g.Page=="map-story" && QuestText("appetising odour"),"A popup explicitly marked for blindness still plays");
        await ReadQuestPopups();
        q.Vitals.Reward(1,"Conditions","Remove",4,1,false);

        Check(g.GoTo(378,At(14,12),2),"Approach the platform in the Wasps’ Nest");
        g.TryStoryStep(378,At(14,14));
        Check(g.Page=="story-sequence" && q.Events.Front(378,At(14,11),0)!=55,"The platform begins with a 700 ms wait");
        Vector2 start=g.World!.Feet;
        KeyState(Key.W,true);
        await Tap(Key.Escape);
        await Frames(25);
        KeyState(Key.W,false);
        Check(g.Page=="story-sequence" && g.World.Feet==start,"Movement and Escape cannot interrupt the sequence");
        await Frames(23);
        Check(g.Page=="story-sequence" && q.Events.Front(378,At(14,11),0)==55,"The first tile change precedes the second pause");
        await Until(()=>g.Page=="map-story","Wait for the threat popup");
        Check(QuestText("threatening hum"),"The queen's approach appears after both delays");
        await Tap(Key.Enter);
        await Frames(20);
        Check(g.Page=="story-sequence" && q.Events.Front(378,At(14,12),0)!=55,"The queen's next movement waits for its own delay");
        await Until(()=>g.Page=="map-story","Wait for the platform to give way");
        Check(QuestText("platform beneath you gives way"),"The second popup follows the visible movement");
        await Tap(Key.Enter);
        await Frames(20);
        Check(g.Page=="story-sequence" && g.MapId==378,"The party cannot fall before the last pause ends");
        await Until(()=>g.MapId==379,"Fall into the descending room");
        Check(g.Page=="story-sequence" && !q.Events.EventDisabled(379,4),"The destination starts its own authored delay");
        await Until(()=>g.Page=="map-story","Wait for the descending room's narration");
        Check(QuestText("moving downward"),"The descending room explains what happened");
        await ReadQuestPopups();
        Check(q.Events.EventDisabled(378,18) && q.Events.EventDisabled(378,19) && q.Events.EventDisabled(379,4),
            "The original event bits advance only after the platform and descent play out");
        var queen=q.Events.Apply(WorldAtlas.Map(379)).ActiveActors.Single(a=>a.Type=="Monster");
        var queenCell=queen.At(q.Party.TimeSlot);
        await FaceQuestTile(379,queenCell);
        if(g.Page=="") await Tap(Key.Space);
        await FinishQuestBattle(133);
        if(g.Page=="battle-loot") await Tap(Key.Escape);
        await StepQuestTile(379,5,10);
        await TriggerQuestUse(379,5,11,"Use");
        Check(g.MapId==380,"Defeat the queen, stop the room and open the Ancient Vault route");

        await OpenQuestStock(257,2,21);
        await TakeQuestStock(426);
        await Tap(Key.Escape);
        Check(q.PartyItemCount(426)==1,"Take the Fire Crystal from the reference test cache");
        await FaceQuestTile(118,At(38,22));
        g.OpenFacingContext();
        await QuestLabel("Use Fire Crystal");
        Check(g.Page=="map-story" && QuestText("suddenly starts to glow"),"Use the Fire Crystal at the original mountainside event");
        await Tap(Key.Enter);
        Check(g.Page=="story-sequence" && !q.Events.EventDisabled(118,3),"The eight-shake sequence starts before its tile and flag changes");
        var view=g.GetChildren().OfType<TextureRect>().Single(p=>p.IsVisibleInTree() && p.Texture is ViewportTexture);
        await Frames(18);
        Check(g.Page=="story-sequence" && !q.Events.EventDisabled(118,3),"The mountainside still waits partway through the quake");
        Check(view.OffsetTop!=0 && view.OffsetBottom==view.OffsetTop,"The quake shifts the exploration picture vertically");
        await Until(()=>g.Page=="","Wait for the mountainside quake");
        Check(view.OffsetTop==0 && view.OffsetBottom==0 && q.Events.EventDisabled(118,3) &&
            !q.Events.EventDisabled(118,4) && q.Events.Front(118,At(38,20),0)==1331,
            "The quake finishes and opens the actual mountainside entrance");

        q.Vitals.Reward(1,"Skill","Decrease",7,65535,false);
        await FaceQuestTile(368,At(3,20));
        g.OpenFacingContext();
        await QuestLabel("Look");
        Check(g.Page=="map-story" && !q.HasPartyItem(363),"Searching below threshold shows the failure branch");
        await ReadQuestPopups();
        q.Vitals.Reward(1,"MaxSkill","Increase",7,50,false);
        q.Vitals.Reward(1,"Skill","Increase",7,49,false);
        Check(q.Vitals.Skill(1,7)==49,"Set Searching one point below the gate");
        q.ChangeBuffs(4,true,1,100);
        g.OpenFacingContext();
        await QuestLabel("Look");
        await ReadQuestPopups();
        await TakeQuestStock(363);
        await Tap(Key.Escape);
        Check(q.PartyItemCount(363)==1,"Clairvoyance provides the missing Searching point and the actual loot");

        await CheckAdvancedAltarConditions();
        await CheckAdvancedChestCondition();
        await CheckMysticQuake();

        async Task WalkToCell(Key key,int x,int y)
        {
            KeyState(key,true);
            try { await Until(()=>g.World!.Feet==(Vector2)At(x,y)+Vector2.One*.5f,$"Walk to ({x},{y})"); }
            finally { KeyState(key,false); }
            await Frames(2);
        }
    }

    async Task CheckAdvancedAltarConditions()
    {
        var g=_game;
        var q=g.Journal;
        var nelvin=q.Events.Apply(WorldAtlas.Map(282)).ActiveActors.Single(a=>a.Type=="PartyMember" && a.ActorId==10);
        await FaceQuestTile(282,nelvin.At(q.Party.TimeSlot));
        await Tap(Key.Space);
        Check(g.Page=="greeting","Speak to Nelvin in the Alchemist Tower");
        await QuestLabel("Ask to join");
        await Tap(Key.Enter);
        Check(q.Party.Contains(10) && q.Variable(80),"Nelvin joins through his authored dialogue");
        if(g.Page!="") await Tap(Key.Escape);
        await FaceQuestTile(468,At(6,3));
        g.SelectMember(1);
        g.OpenFacingContext();
        await QuestLabel("Look");
        Check(QuestText("symbol of the wind"),"Examining the Eyrie altar describes its symbol without activating it");
        await ReadQuestPopups();
        await Tap(Key.Space);
        Check(QuestText("only intended for magicians"),"The same altar rejects the active Adventurer");
        await ReadQuestPopups();
        g.SelectMember(10);
        await Tap(Key.Space);
        Check(QuestText("strong gust of wind"),"Selecting Nelvin opens the Mage branch");
        await ReadQuestPopups();
        Check((q.Vitals.Development(10).Flags&32)!=0 && (q.Vitals.Development(1).Flags&32)==0,
            "The wind empowerment applies to Nelvin alone");
        await Tap(Key.Space);
        Check(QuestText("already enhanced"),"The altar recognizes previously empowered wind spells");
        await ReadQuestPopups();
        var slot=Checkpoint.Capture(g);
        Check(g.RestoreJourney(slot) && g.SelectedMemberId==10 && (q.Vitals.Development(10).Flags&32)!=0,
            "The selected member and altar blessing survive a reload");
    }

    async Task CheckAdvancedChestCondition()
    {
        var g=_game;
        var q=g.Journal;
        g.SelectMember(1);
        bool StatueText(int index,string english)=>GameText.German ?
            QuestText(q.FormatText(WorldAtlas.Map(473).GetText(index))) : QuestText(english);
        await FaceQuestTile(473,At(7,22));
        g.OpenFacingContext();
        await QuestLabel("Look");
        await TakeQuestStock(444);
        await ReadQuestPopups();
        Check(q.Variable(268),"Read and take the knowledge needed at Gunbar's statue");
        await FaceQuestTile(473,At(10,3));
        await Tap(Key.Space);
        await ReadQuestPopups();
        await TakeQuestStock(443);
        Check(g.Page=="map-story" && StatueText(30,"a voice speaks from the stone"),
            "Claiming Gunbar's Essence shows the statue's restored introduction");
        await Tap(Key.Enter);
        Check(g.Page=="map-story" && StatueText(31,"search the wine cellar") && !QuestText(GameText.German?"Brosche":"brooch"),
            "Before the chest is opened, the voice gives the general cellar clue");
        await ReadQuestPopups();
        Check(q.Variable(269) && q.Variable(400) && !q.Locks.ChestOpen(172),"The actual essence reward is complete while the Crystal Wine Cellar chest remains locked");

        await OpenQuestStock(258,28,24);
        await TakeQuestStock(138);
        await Tap(Key.Escape);
        await FaceQuestTile(470,At(28,3));
        g.OpenFacingContext();
        await QuestLabel("Search");
        Check(g.Page=="locked","The Crystal Wine Cellar chest's lock is still active");
        await PressQuestButton(b=>b.Text.StartsWith(GameText.F($"Use {Items.Get(138).Title}"),StringComparison.Ordinal));
        await Tap(Key.Escape);
        Check(q.Locks.ChestOpen(172) && !q.HasPartyItem(434),"The chest is open and the brooch is still inside");
        await FaceQuestTile(473,At(10,3));
        await Tap(Key.Space);
        Check(g.Page=="map-story" && StatueText(32,"return the wine cellar brooch"),
            "Opening the chest switches the statue to the specific brooch clue");
        await ReadQuestPopups();
        Check(q.PartyItemCount(443)==1,"The statue cannot grant another essence after the quest moves on");

        await OpenQuestStock(470,28,3);
        await TakeQuestStock(434);
        await Tap(Key.Escape);
        await TalkQuestActor(266,5);
        await OfferQuestItem("Give item",434);
        await Tap(Key.Escape);
        Check(q.Variable(54) && !q.HasPartyItem(434),"Sandra accepts her brooch and advances the quest");
        await FaceQuestTile(473,At(10,3));
        await Tap(Key.Space);
        Check(g.Page=="map-story" && StatueText(33,"Sandra, the healer in Spannenberg"),
            "Returning the brooch changes the statue's instruction to taking the essence to Sandra");
        await ReadQuestPopups();
        Check(q.Events.EventDisabled(473,15),"The final advice completes the statue's event");

        var reference=OS.GetCmdlineUserArgs().FirstOrDefault(arg=>arg.StartsWith("--native-slot=",StringComparison.Ordinal))?[14..];
        if(reference==null || GameText.German) return;
        var wind=NativeSaveSlots.Import(Path.Combine(reference,"Save.22"));
        var before=NativeSaveSlots.Import(Path.Combine(reference,"Save.23"));
        var after=NativeSaveSlots.Import(Path.Combine(reference,"Save.24"));
        Check(wind.Vitals![10].Development is { } mage && (mage.Flags&32)!=0 && (wind.Vitals[1].Development!.Flags&32)==0,
            "The published Eyrie save carries exactly the same active Mage blessing");
        Check(!before.Locks!.Chests.Contains(172) && after.Locks!.Chests.Contains(172) &&
            before.Variables!.Contains(400) && after.Variables!.Contains(400),
            "The published guild saves record the same closed-to-open chest bit after the essence quest reward");
        Check(g.RestoreJourney(after) && q.Locks.ChestOpen(172) && q.Variable(400),
            "Godot loads the published Advanced chest and guild state together");
    }

    async Task CheckMysticQuake()
    {
        var g=_game;
        var q=g.Journal;
        var targor=q.Events.Apply(WorldAtlas.Map(410)).ActiveActors.Single(a=>a.Type=="PartyMember" && a.ActorId==13);
        await FaceQuestTile(410,targor.At(q.Party.TimeSlot));
        await Tap(Key.Space);
        await QuestLabel("Ask to join");
        await Tap(Key.Enter);
        Check(q.Party.Contains(13) && q.PartyItemCount(507)==1,"Recruit Targor and get his notes in the Inn of the Shaft");
        if(g.Page!="") await Tap(Key.Escape);
        await StepQuestTile(85,45,29);
        Check(q.Events.EventDisabled(85,1),"Targor finds the first symbol at the pond");
        await StepQuestTile(102,33,27);
        Check(q.Events.EventDisabled(102,1),"Targor finds the second symbol at the lonely tree");
        await FaceQuestTile(134,At(6,36));
        g.TryStoryStep(134,At(6,36));
        Check(g.Page=="map-story" && QuestText("strange energy"),"Targor recognizes the final symbol in the mountain pass");
        await Tap(Key.Enter);
        await Frames(53);
        Check(g.Page=="story-sequence" && !q.Events.EventDisabled(134,1),"The Mystic Tower's 15-shake sequence is still running after the shorter quake would finish");
        await Until(()=>g.Page=="map-story","Wait for the Mystic Tower quake to finish");
        Check(QuestText("entire island starts to shudder"),"The island text follows the quake");
        await ReadQuestPopups();
        Check(q.Events.EventDisabled(134,1) && q.Events.Front(133,At(48,25),0)==1413,
            "The third symbol raises the Mystic Tower and reveals its original entrance");
        await StepQuestTile(133,48,25);
        Check(g.MapId==478,"Enter the Mystic Tower through the entrance Targor uncovered");
        await TriggerQuestUse(478,10,14,"Look");
        Check(q.Events.EventDisabled(478,2),"The tower's stone head opens the route for Targor");
    }
}
