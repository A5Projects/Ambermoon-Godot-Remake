using System;
using System.Linq;
using Godot;
using static Interface;

public partial class Expedition
{
    WorldEvent? ShopAt(Vector2I tile)
    {
        var e=WorldAtlas.EventAt(MapId,tile,Journal.Events);
        return e is { Type:"EnterPlace" } ? e : null;
    }

    WorldEvent? FacingStore()
    {
        var tile=(Vector2I)CurrentFeet.Floor();
        return ShopAt(tile+WorldAtlas.Neighbor(CurrentFacing))??ShopAt(tile);
    }

    void WalkIntoStore(Vector2 previous,Vector2 walk)
    {
        if (walk.IsZeroApprox()) return;
        var feet=CurrentFeet;
        var tile=(Vector2I)feet.Floor();
        WorldEvent? shop=(Vector2I)previous.Floor()!=tile ? ShopAt(tile) : null;
        if (shop==null)
        {
            void Contact(Vector2I cell)
            {
                if (ShopAt(cell) is {} service) { EnterStore(service); return; }
                var map=WorldAtlas.Map(MapId);
                if (ObjectContact(map,cell) is {} objEv && !Journal.Travel.IgnoresEvents &&
                    !(objEv.Type=="MapText" && (objEv.PopupTrigger&1)==0))
                {
                    _awaitNeutral=MovingKeyHeld();
                    RunMovementStory(map,cell,objEv,-1-objEv.Index);
                    return;
                }
                // Trigger hollow-shell exterior service/conditional town doors (e.g. Burnville's
                // shops & burned houses) right from the outside street face before stepping in.
                if (InWorld && !Journal.Travel.IgnoresEvents &&
                    World!.GetChildren().OfType<WorldLabyrinth>().FirstOrDefault()?.IsHollowServiceDoor(cell)==true &&
                    WorldAtlas.EventAt(MapId,cell,Journal.Events) is {} doorEv &&
                    !(doorEv.Type=="MapText" && (doorEv.PopupTrigger&1)==0))
                {
                    _awaitNeutral=MovingKeyHeld();
                    RunMovementStory(map,cell,doorEv,map.Event[map.Index(cell)]);
                }
            }
            if (FirstPerson)
            {
                float heading=InWorld ? World!.Heading : InTown ? Town!.Heading : Cellar.Heading;
                var forward=new Vector2(Mathf.Sin(heading),-Mathf.Cos(heading));
                var aim=(forward*walk.Y+new Vector2(-forward.Y,forward.X)*walk.X).Normalized();
                // Trigger hollow-shell service/trader doors comfortably at the doorstep (~0.44 tiles
                // outside the closed door) so closing the trader UI frames the full exterior door
                // cleanly instead of pressing the camera nose-first into the wood planks.
                var doorstep=(Vector2I)(feet+aim*(FirstPersonWalk.BodyRadius+.30f)).Floor();
                if (doorstep!=tile)
                {
                    if (ShopAt(doorstep) is {} nearService) { EnterStore(nearService); return; }
                    if (InWorld && !Journal.Travel.IgnoresEvents &&
                        World!.GetChildren().OfType<WorldLabyrinth>().FirstOrDefault()?.IsHollowServiceDoor(doorstep)==true &&
                        WorldAtlas.EventAt(MapId,doorstep,Journal.Events) is {} nearDoorEv &&
                        !(nearDoorEv.Type=="MapText" && (nearDoorEv.PopupTrigger&1)==0))
                    {
                        var map=WorldAtlas.Map(MapId);
                        _awaitNeutral=MovingKeyHeld();
                        RunMovementStory(map,doorstep,nearDoorEv,map.Event[map.Index(doorstep)]);
                        return;
                    }
                }
                // A walled counter stops the player's body before its event tile.
                var contact=(Vector2I)(feet+aim*(FirstPersonWalk.BodyRadius+.05f)).Floor();
                if (contact==tile) return;
                Contact(contact);
            }
            else if (InWorld)
            {
                var next=tile+new Vector2I(Math.Sign(walk.X),-Math.Sign(walk.Y));
                if (!World!.CanStep2D(next)) Contact(next);
            }
        }
        if (shop!=null) EnterStore(shop);
    }

    void EnterStore(WorldEvent shop)
    {
        _awaitNeutral=MovingKeyHeld();
        var pack=Journal.Inventory;
        var food=shop.PlaceType=="FoodDealer" ? Items.Catalog.FoodDealers[shop.PlaceIndex] : null;
        int stock=shop.MerchantDataIndex+1;
        string title=Items.Title(CampaignServices.Places[shop.PlaceIndex].Name);
        int closing=shop.ClosingHour==0 ? 24 : shop.ClosingHour;
        int hour=Journal.Party.TimeSlot/12;
        bool closed=shop.OpeningHour<=closing ? hour<shop.OpeningHour || hour>=closing : hour>=closing && hour<shop.OpeningHour;
        if (closed)
        {
            var texts=WorldAtlas.Map(MapId).Texts;
            string message=shop.ClosedTextIndex is int n && (uint)n<texts.Length ? Journal.FormatText(texts[n]) : GameText.T("The shop is closed.");
            ShowPage("store-closed",title,GameText.F($"{message}\n\nHours   {shop.OpeningHour:00}:00 – {closing:00}:00"),null,
                "Leave",ClosePage,
                "Wait until opening",()=>
                {
                    int slots=(288+shop.OpeningHour*12-Journal.Party.TimeSlot)%288;
                    if(AdvanceWaitingTime(slots)) return;
                    _awaitNeutral=MovingKeyHeld();
                    EnterStore(shop);
                });
            return;
        }
        if (shop.PlaceType is "Merchant" or "Library") { OpenTrader(stock); return; }
        if (shop.PlaceType=="Inn") { EnterInn(shop); return; }
        if (food==null) { OpenService(shop); return; }
        OpenFoodDealer(shop,title,food);
    }

    void OpenFoodDealer(WorldEvent shop,string title,FoodDealer food,string status="",bool statusError=false)
    {
        var pack=Journal.Inventory;
        var buyerPack=Journal.Vitals.InventoryFor(SelectedMemberId);
        var buyerPurse=pack.Purse(SelectedMemberId);
        int availableGold=pack.AvailableGoldFor(SelectedMemberId);
        var (stage,w,h,hover)=BeginStoneOverlay(
            "food-dealer",
            title,
            Items.Title(WorldAtlas.Find(MapId)?.Name ?? ""),
            onRailPick:id=>{ SelectMember(id); OpenFoodDealer(shop,title,food,""); },
            activeRailId:SelectedMemberId,
            showFundsInTopBar:true,
            onResize:()=>OpenFoodDealer(shop,title,food,status,statusError));

        const int pad=10, gap=8;
        const int artW=248, rightW=286;
        int topH=244;
        int botY=pad+topH+gap;
        int botH=h-botY-pad;
        int infoX=pad+artW+gap;
        int infoW=w-infoX-pad;
        int leftBotW=w-pad*2-rightW-gap;

        // Top-Left: Original Food/Provisions keeper art
        var artPanel=StoneUi.Panel(stage,pad,pad,artW,topH,inset:false,brass:true);
        int artBox=Math.Min(artW-22,topH-22);
        var artWell=StoneUi.Well(artPanel,(artW-artBox)/2,(topH-artBox)/2,artBox,artBox);
        var pic=Picture(artWell,Items.Art+"pic80_006.png",4,4,artBox-8,artBox-8);
        pic.StretchMode=TextureRect.StretchModeEnum.KeepAspectCovered;

        // Top-Right: Shop info, Gold & Rations icon counters, status
        var infoPanel=StoneUi.Panel(stage,infoX,pad,infoW,topH,inset:false,brass:true);
        StoneUi.Heading(infoPanel,title,18,14,infoW-36,26,15,StoneUi.Amber,translate:false);
        StoneUi.Rule(infoPanel,18,44,infoW-36);

        StoneUi.Body(infoPanel,GameText.F($"One ration costs {food.Cost} gold."),18,56,infoW-36,26,14,StoneUi.Ivory,translate:false);

        StoneUi.CounterChip(infoPanel,"gold",availableGold,18,90,126,34,StoneUi.Ivory,
            InventoryState.UseGlobalFunds ? "Party gold" : "Personal gold");
        StoneUi.CounterChip(infoPanel,"rations",pack.Food,154,90,126,34,StoneUi.Sage,"Party rations");

        var statusWell=StoneUi.Well(infoPanel,18,140,infoW-36,86);
        string msg=status.Length>0 ? status : GameText.T("Buy rations for your party or distribute carried rations evenly among companions.");
        var statusLbl=StoneUi.Body(statusWell,msg,12,12,infoW-60,62,13,status.Length>0 ? (statusError ? StoneUi.Warn : StoneUi.Good) : StoneUi.Muted,translate:false);
        statusLbl.Name="FoodDealerStatus";

        // Bottom-Left: Per-member ration cards with mini portraits & carried counts
        var membersPanel=StoneUi.Panel(stage,pad,botY,leftBotW,botH,inset:false,brass:true);
        StoneUi.Heading(membersPanel,"Party rations",16,12,leftBotW-32,22,13,StoneUi.Amber);
        StoneUi.Rule(membersPanel,16,38,leftBotW-32);

        int cols=2;
        int cardGap=8;
        int cardW=(leftBotW-32-cardGap)/cols;
        int cardH=58;
        int idx=0;
        foreach (int id in Journal.Party.Members)
        {
            var desc=Journal.Party.Describe(id);
            int foodOwned=pack.Purse(id).Food;
            int col=idx%cols, row=idx/cols;
            int cx=16+col*(cardW+cardGap);
            int cy=48+row*(cardH+cardGap);
            var card=StoneUi.Well(membersPanel,cx,cy,cardW,cardH);
            if (id==SelectedMemberId) card.AmberGlow=true;
            string pPath=MemberPortrait(id,PortraitsRedrawn);
            var pTex=StoneUi.Tex(pPath);
            if (pTex!=null)
            {
                Put(card,new TextureRect
                {
                    Texture=pTex,
                    ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode=TextureRect.StretchModeEnum.KeepAspectCentered,
                    TextureFilter=Interface.PortraitFilter(pTex,pPath),
                    MouseFilter=MouseFilterEnum.Ignore
                },8,8,40,42);
            }
            StoneUi.Body(card,desc.Title,54,8,cardW-132,20,13,id==SelectedMemberId ? StoneUi.Amber : StoneUi.Ivory,wrap:false,translate:false);
            string loadStr=$"{Journal.Vitals.CarriedWeightOf(id)/1000.0:0.0}/{Journal.Vitals.WeightLimitOf(id)/1000} kg";
            StoneUi.Body(card,loadStr,54,30,cardW-132,18,11,StoneUi.Muted,wrap:false,translate:false);
            StoneUi.CounterChip(card,"rations",foodOwned,cardW-76,14,68,30,foodOwned>0 ? StoneUi.Sage : StoneUi.Warn);
            idx++;
        }

        var breakdown=string.Join("   ·   ",Journal.Party.Members.Select(id=>
            $"{Journal.Party.Describe(id).Title}: {pack.Purse(id).Food}"));
        var membersLbl=StoneUi.Body(membersPanel,breakdown,16,botH-28,leftBotW-32,20,11,StoneUi.Muted,wrap:false,translate:false);
        membersLbl.Name="FoodDealerBreakdown";

        // Bottom-Right: Buy 1, Buy 10, Distribute evenly & Exit tile
        var actionsPanel=StoneUi.Panel(stage,pad+leftBotW+gap,botY,rightW,botH,inset:false,brass:true);
        StoneUi.Heading(actionsPanel,"Provisions",16,12,rightW-32,22,13,StoneUi.Amber);
        StoneUi.Rule(actionsPanel,16,38,rightW-32);

        StoneUi.BarButton(actionsPanel,"Buy one ration",14,50,rightW-28,40,()=>
        {
            bool ok=pack.BuyRations(food.Cost,1,buyerPack,out string buyMsg);
            RefreshParty();
            OpenFoodDealer(shop,title,food,GameText.T(buyMsg),!ok);
        },name:"BuyOneRation",disabled:availableGold<food.Cost || buyerPurse.Food==ushort.MaxValue,accent:true,iconUiName:"rations");

        StoneUi.BarButton(actionsPanel,"Buy 10 rations",14,98,rightW-28,40,()=>
        {
            bool ok=pack.BuyRations(food.Cost,10,buyerPack,out string buyMsg);
            RefreshParty();
            OpenFoodDealer(shop,title,food,GameText.T(buyMsg),!ok);
        },name:"BuyTenRations",disabled:availableGold<food.Cost*10 || buyerPurse.Food>ushort.MaxValue-10,iconUiName:"rations");

        int activeCount=EligibleFoodCarriers().Count;
        StoneUi.BarButton(actionsPanel,"Distribute rations evenly",14,146,rightW-28,40,()=>
        {
            string res=DistributeRationsEvenly();
            RefreshParty();
            OpenFoodDealer(shop,title,food,res);
        },name:"DistributeFood",disabled:activeCount<2 || pack.Food==0);

        StoneUi.ActionTile(actionsPanel,rightW-98,botH-68,84,54,StoneUi.UiIcon("exit"),
            "Leave",ClosePage,hover,name:"Leave",shortcut:"Esc");
    }

    System.Collections.Generic.List<int> EligibleFoodCarriers()
    {
        const CombatCondition unavailable=CombatCondition.DeadCorpse|CombatCondition.DeadAshes|
            CombatCondition.DeadDust|CombatCondition.Petrified;
        var list=new System.Collections.Generic.List<int>();
        foreach(int id in Journal.Party.Members)
            if((Journal.Vitals.Current(id).Conditions & unavailable)==0) list.Add(id);
        return list;
    }

    internal string DistributeRationsEvenly()
    {
        var pack=Journal.Inventory;
        var members=EligibleFoodCarriers();
        if(members.Count<2) return GameText.T("Need at least two active party members.");
        int total=0;
        var cap=new System.Collections.Generic.Dictionary<int,int>();
        var alloc=new System.Collections.Generic.Dictionary<int,int>();
        int foodW=Items.FoodWeight;
        foreach(int id in members)
        {
            int cur=pack.Purse(id).Food;
            total+=cur;
            int nonFoodWeight=Math.Max(0,Journal.Vitals.CarriedWeightOf(id)-cur*foodW);
            int maxCarry=foodW<=0 ? ushort.MaxValue : Math.Clamp((Journal.Vitals.WeightLimitOf(id)-nonFoodWeight)/foodW,0,ushort.MaxValue);
            cap[id]=maxCarry;
            alloc[id]=0;
        }
        if(total==0) return GameText.T("No rations to distribute.");

        int remaining=total;
        while(remaining>0)
        {
            var receivers=members.Where(id=>alloc[id]<cap[id]).ToList();
            if(receivers.Count==0) break;
            if(remaining<receivers.Count)
            {
                for(int i=0;i<remaining;i++) alloc[receivers[i]]++;
                remaining=0;
                break;
            }
            int share=remaining/receivers.Count;
            int moved=0;
            foreach(int id in receivers)
            {
                int add=Math.Min(share,cap[id]-alloc[id]);
                alloc[id]+=add;
                moved+=add;
            }
            remaining-=moved;
            if(moved==0) break;
        }
        // If total rations exceed combined weight capacity, return excess without ever losing rations.
        foreach(int id in members)
        {
            if(remaining<=0) break;
            int add=Math.Min(remaining,ushort.MaxValue-alloc[id]);
            alloc[id]+=add;
            remaining-=add;
        }

        bool changed=false;
        foreach(int id in members)
        {
            var purse=pack.Purse(id);
            if(purse.Food!=alloc[id])
            {
                pack.SetPurse(id,purse with { Food=alloc[id] });
                changed=true;
            }
        }
        return GameText.T(changed ? "Rations distributed evenly across the party." : "Party rations are already balanced.");
    }
}
