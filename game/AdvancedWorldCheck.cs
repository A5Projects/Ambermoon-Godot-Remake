using System.Linq;
using System;
using System.IO;
using System.Threading.Tasks;
using Godot;

public partial class RouteCheck
{
    void CheckAdvancedWorld()
    {
        Check(WorldAtlas.Maps.Count==479 && WorldAtlas.Maps.Count(m=>m.Is3D)==107 &&
            CampaignJournal.Stages.Count==209 && CampaignJournal.Stages.Select(s=>s.Group).Distinct().Count()==51,
            "The Advanced atlas and journal include all three episodes.");
        var q=_game.Journal;
        var town=WorldAtlas.Map(263);
        Check(town.GotoPoints.Any(p=>p.Name=="CARPENTER") &&
            WorldAtlas.ExitAt(263,new(4,26),q) is {MapId:456} &&
            WorldAtlas.ExitAt(263,new(16,23),q) is {MapId:457},
            "Spannenberg includes the carpenter, gardener and their travel points.");
        Check(_game.GoTo(263) && _game.GoTo(380) && _game.MapId==380,
            "The bespoke Advanced town and the first-person Ancient Vault both load.");
        var start=CampaignJournal.Stages.Single(s=>s.Key=="YourHouse_ShowTheTestamentToTheodorus");
        var next=CampaignJournal.Stages.Single(s=>s.Key=="YourHouse_HaveTheHouseRefurbished");
        q.ObserveKeyword("NPC",37,115);
        Check(q.Campaign.Status(start)==JournalStatus.Active,"Theodorus activates the house quest.");
        q.SetVariable(224);
        Check(q.Campaign.Status(start)==JournalStatus.Completed && q.Campaign.Status(next)==JournalStatus.Active,
            "Showing the testament advances the Advanced journal.");
        var riding=new CampaignTransport();
        Check(CampaignTransport.Item(486)?.Mode=="Wasp" && !riding.Summon("Wasp",156) && riding.Summon("Wasp",300) &&
            riding.IgnoresEvents && !riding.CanCamp && CampaignTransport.Valid(riding.Capture()),
            "The riding tack mounts the wasp on the Forest Moon; mounted travel is a valid native state.");
    }

    async Task CheckAdvancedViews()
    {
        CheckAdvancedWorld();
        Check(_game.GoTo(263,new(3,26),1),"Approach the carpenter's door from the Advanced travel point.");
        await Frames(3);
        await Capture("advanced-carpenter-door");
        Check(_game.GoTo(380),"Enter the Ancient Vault.");
        _game.Journal.ActivateBuff(0,1,30);
        await Frames(3);
        await Capture("advanced-ancient-vault");
        var q=_game.Journal;
        var moon=WorldAtlas.Map(300);
        var cell=Enumerable.Range(0,moon.Width*moon.Height).Select(i=>new Vector2I(i%moon.Width,i/moon.Width))
            .First(p=>q.Travel.Allows(moon,p,TravelMode.Walk) && q.Travel.Allows(moon,p,TravelMode.Wasp) &&
                moon.Event[moon.Index(p)]==0);
        Check(_game.GoTo(300,cell,1) && q.Travel.Summon("Wasp",300),"Mount a wasp on the Forest Moon.");
        await Frames(3);
        string slot=Path.Combine(_out,"mounted-"+Guid.NewGuid().ToString("N"));
        NativeSave.Export(Checkpoint.Capture(_game),slot);
        var mounted=NativeSave.Import(slot);
        Check(mounted.Transport?.Mode=="Wasp" && _game.RestoreJourney(mounted) && q.Travel.Mode==TravelMode.Wasp,
            "The native slot resumes the mounted party on the same moon.");
        await Frames(3);
        await Capture("advanced-wasp");
    }
}
