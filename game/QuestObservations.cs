using Godot;

public sealed partial class Quest
{
    internal CampaignJournal Campaign {get;}

    internal void ObserveConversation(string partnerType,int partnerId,string interaction,int value)
    {
        if (!partnerType.Equals("NPC",System.StringComparison.OrdinalIgnoreCase)) return;
        int flag=(partnerId,interaction,value) switch {
            (10,"Keyword",3)=>8191,(1,"ShowItem" or "GiveItem",209)=>8189,
            (8,"GiveItem",268)=>8188,(8,"GiveItem",266 or 267)=>8187,
            (10,"GiveItem",270) when PartyItemCount(270)>=4=>8186,
            (8 or 9,"Keyword",24 or 25)=>8185,(35,"Talk",_)=>8184,
            (3,"Keyword",6) when !Variable(12)=>8183,(6,"Keyword",21) when !Variable(29)=>8182,
            (5,"Talk",_) when Variable(27)=>8181,(28,"Keyword",69 or 102) when !Variable(180)=>8176,
            (58,"Keyword",114) when Variable(45)=>8153,
            (43,"Talk",_) when CampaignEdition.Advanced=>8174,
            (44,"Talk",_) when CampaignEdition.Advanced=>8173,
            (46,"GiveItem",430 or 170) when CampaignEdition.Advanced && PartyItemCount(430)>=7 && PartyItemCount(170)>0=>8175,
            (75,"GiveItem",490) when CampaignEdition.Advanced && PartyItemCount(490)>=5=>8172,_=>0 };
        if (flag!=0) SetVariable(flag);
        if (partnerId==9 && interaction=="Keyword" && value is 24 or 25) SetVariable(8179);
        Campaign.Refresh();
    }
    internal void ObserveKeyword(string partnerType,int partnerId,int word)
    {
        foreach (var source in CampaignJournal.KeywordSources)
            if (source.Word==word && source.Id==partnerId && source.Partner.Equals(partnerType,System.StringComparison.OrdinalIgnoreCase))
                SetVariable(source.Flag);
        Campaign.Refresh();
    }
    internal void ObservePopupActor(int map,int slot)
    {
        if (map==269 && slot==1) { SetVariable(8190); Campaign.Refresh(); }
    }
    internal void ObserveMapEvent(int map,WorldEvent e)
    {
        int flag=(map,e.Type) switch {
            (>=435 and <=437,"Chest") when e.RealChestIndex==112=>8154,
            (342,"Chest") when e.RealChestIndex==256=>8152,
            (369,"Chest") when e.RealChestIndex is >=210 and <=212=>8150,
            (412,"Chest") when e.RealChestIndex==86=>8178,
            (436,"Teleport") when e.MapId is 435 or 437=>8177,
            (369,"MapText") when e.TextIndex==16=>8180,_=>0 };
        if (flag!=0) SetVariable(flag);
        Campaign.Refresh(e);
    }
    internal void ObserveVisit(int map,Vector2I cell)=>Campaign.Visit(map,cell);
    internal void ObserveSpecialItem(int itemId)=>Campaign.ActivateSpecial(itemId);
}
