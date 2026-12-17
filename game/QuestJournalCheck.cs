using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

public partial class RouteCheck
{
    async Task CheckQuestJournal()
    {
        var q=_game.Journal;
        var book=q.Campaign;
        void Stage(string key,JournalStatus status)
        {
            book.Refresh();
            var actual=book.Status(CampaignJournal.Stages.Single(s=>s.Key==key));
            Check(actual==status,$"{key} is {actual} (expected {status})");
        }
        int stages=CampaignEdition.Advanced ? 209 : 112;
        int chapters=CampaignEdition.Advanced ? 51 : 28;
        Check(CampaignJournal.Stages.Count==stages && CampaignJournal.Stages.Select(s=>s.Group).Distinct().Count()==chapters,
            $"The campaign journal has {chapters} chapters and {stages} authored steps");
        var expedition=new Quest();
        expedition.Party.Join(8);
        var bag=new InventorySlot[24]; bag[0]=new(272,2,0,0);
        var worn=new InventorySlot[9]; worn[1]=new(272,1,0,0);
        expedition.Vitals.Restore(new(){[8]=expedition.Vitals.Current(8) with {Bag=bag,Worn=worn}});
        expedition.Campaign.Refresh();
        Check(expedition.Campaign.Item(272)==2,"The quest counter reads the two trophies in Egil’s pack and excludes equipped items");
        Stage("Grandfather_TalkToGrandfather",JournalStatus.Active);
        Stage("Grandfather_FindHisEquipment",JournalStatus.Inactive);
        q.ObserveKeyword("NPC",10,1);
        Stage("Grandfather_TalkToGrandfather",JournalStatus.Active);
        q.ObserveKeyword("NPC",1,1);
        Stage("Grandfather_TalkToGrandfather",JournalStatus.Completed);
        Stage("Grandfather_GoToWineCellar",JournalStatus.Active);
        q.Inventory.TryGiveItem(209,1,out _);
        q.SetVariable(11);
        Stage("LyramionsFaith_BringShandrasStoneToGrandfather",JournalStatus.Completed);
        q.ObservePopupActor(269,1);
        Stage("Sylphs_TalkToLadyHeidi",JournalStatus.Active);
        q.ObserveConversation("NPC",9,"Keyword",24);
        q.SetVariable(78);
        Stage("Sylphs_RescueSelena",JournalStatus.Active);
        q.SetVariable(79);
        Stage("Sylphs_RescueSelena",JournalStatus.Completed);
        q.ObserveKeyword("PartyMember",8,23);
        Stage("OrcPlague_DefeatTheOrcLeader",JournalStatus.Inactive);
        q.ObserveKeyword("NPC",8,23);
        Stage("OrcPlague_DefeatTheOrcLeader",JournalStatus.Active);
        var dialogue=new Dialogue();
        void Offer(int npc,string verb,int id)
        {
            int slot=Array.FindIndex(q.Inventory.Bag,s=>s.Id==id);
            Check(slot>=0,$"The test party carries {Items.Get(id).Title}");
            dialogue.Resolve(q,npc,verb,id,slot).Acknowledge();
        }
        q.Inventory.TryGiveItem(268,1,out _);
        Offer(9,"GiveItem",268);
        Check(q.Inventory.HasItem(268) && !q.Variable(8188),"Lady Heidi declines a trophy collected for Baron George");
        Offer(8,"ShowItem",268);
        Check(!q.Variable(8188),"Showing the hill giant's head leaves the reward open");
        Offer(8,"GiveItem",268);
        Check(!q.Inventory.HasItem(268) && q.Inventory.HasItem(402),"Baron George takes the offered head and gives treasure key II");
        Stage("OrcPlague_ReturnToGeorg",JournalStatus.Completed);
        Checkpoint.Save(_game);
        foreach (var proof in new[]{266,267})
        {
            q.Inventory.TryGiveItem(proof,1,out _);
            Offer(8,"GiveItem",proof);
            Check(!q.Inventory.HasItem(proof) && q.Inventory.HasItem(401),"The original exchange delivers treasure key I");
            Stage("ThiefPlague_ReturnToGeorg",JournalStatus.Completed);
            await Tap(Key.F9);
            Stage("ThiefPlague_ReturnToGeorg",JournalStatus.Inactive);
        }
        q.SetVariable(55); q.SetVariable(45);
        q.ObserveConversation("NPC",58,"Keyword",114);
        q.SetVariable(219);
        q.ObserveVisit(354,new(15,17));
        Stage("SecretsOfTheForestMoon_OpenTheMetalDoor",JournalStatus.Blocked);
        q.ObserveMapEvent(342,new WorldEvent{Type="Chest",RealChestIndex=256});
        Stage("SecretsOfTheForestMoon_ExploreTheRuins",JournalStatus.Completed);
        Stage("SecretsOfTheForestMoon_OpenTheMetalDoor",JournalStatus.Active);
        q.ObserveMapEvent(354,new WorldEvent{Type="ChangeTile",MapId=354,X=21,Y=17,FrontTileIndex=119});
        q.Events.SetFront(354,new(20,16),119);
        q.Inventory.TryGiveItem(364,1,out _);
        q.ObserveMapEvent(436,new WorldEvent{Type="Teleport",MapId=437});
        Stage("LyramionsFaith_FindAWayToLeaveForestMoon",JournalStatus.Completed);
        q.ObserveMapEvent(369,new WorldEvent{Type="Chest",RealChestIndex=211});
        Stage("SecretsOfTheForestMoon_CreateANavstone",JournalStatus.Completed);
        Checkpoint.Save(_game); await Tap(Key.F9);
        Stage("SecretsOfTheForestMoon_CreateANavstone",JournalStatus.Completed);
        Stage("Sylphs_RescueSelena",JournalStatus.Completed);
        var ending=WorldAtlas.Map(369);
        var valdynText=ending.Events.First(e=>e.Type=="MapText" && e.TextIndex==16);
        q.ObserveMapEvent(368,valdynText);
        Check(!q.Variable(8180),"The yellow sphere records the text only at the Morag teleporter");
        q.ObserveMapEvent(369,valdynText);
        Stage("ValdynsReturn_UseTheYellowSphere",JournalStatus.Completed);
        q.Events.SetEventBit((267-1)*64+5,true);
        Stage("Madman_KillTheMadman",JournalStatus.Completed);
        Check(book.Group(CampaignJournal.Stages.Where(s=>s.Group=="Madman"))==JournalStatus.Completed,"The hostile Madman ending closes the chapter");
        await Tap(Key.F7);
        Check(_game.Page=="journal","F7 opens the campaign journal after reloading");
        PressPartyButton("Secrets of the Forest Moon");
        await Capture("forest-moon-journal");
        PressPartyButton("Sylphs");
        await Capture("selena-journal");
        await Tap(Key.F7);
        Check(_game.Page=="","F7 returns to play");
    }
}
