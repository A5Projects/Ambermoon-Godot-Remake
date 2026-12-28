using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

public partial class RouteCheck
{
    internal async Task CheckConversationItems()
    {
        var dialogue=new Dialogue();
        var quest=new Quest();
        var inventory=quest.Inventory;
        int Slot(int id) => Array.FindIndex(inventory.Bag,s=>s.Id==id);
        inventory.TryGiveItem(209,1,out _);
        var shown=dialogue.Resolve(quest,1,"ShowItem",209,Slot(209));
        shown.Acknowledge();
        Check(shown.Text.Contains("shimmering amber stone",StringComparison.OrdinalIgnoreCase) && inventory.CountItem(209)==1,
            "Showing Grandfather the amber stone runs his own ShowItem script and keeps the stone");
        var refused=dialogue.Resolve(quest,1,"GiveItem",209,Slot(209));
        refused.Acknowledge();
        Check(refused.Text.Contains("keep it",StringComparison.OrdinalIgnoreCase) && inventory.CountItem(209)==1,
            "Grandfather refuses item 209 and it stays in the original slot");
        inventory.TryGiveItem(254,1,out _);
        dialogue.Resolve(quest,2,"GiveItem",254,Slot(254)).Acknowledge();
        Check(inventory.CountItem(254)==1 && inventory.CountItem(253)==0,
            "Father Anthony declines a lone piece of the quest item");
        inventory.TryGiveItem(255,1,out _);
        var accepted=dialogue.Resolve(quest,2,"GiveItem",254,Slot(254));
        accepted.Acknowledge();
        accepted.Acknowledge();
        Check(inventory.CountItem(254)==0 && inventory.CountItem(255)==0 && inventory.CountItem(253)==1,
            "Father Anthony's AddItem, Create and Interact chain trades both pieces for one reward exactly once");
        inventory.TryGiveItem(238,1,out _);
        dialogue.Resolve(quest,3,"GiveItem",238,Slot(238)).Acknowledge();
        Check(inventory.CountItem(238)==0 && quest.Knows(7) && quest.Variable(12) && inventory.EarnedExperience==50,
            "Aman's accepted gift consumes one item, teaches his keyword, sets his flag and awards experience");

        _game.Journal.Inventory.TryGiveItem(209,1,out _);
        _game.Journal.Party.Join(8);
        _game.Journal.Inventory.GiveTo(_game.Journal.Vitals.InventoryFor(8),false,Array.FindIndex(_game.Journal.Inventory.Bag,s=>s.Id==209));
        _game.RefreshParty();
        await Tap(Key.Space);
        Check(_game.Page=="greeting","Open Grandfather's conversation with the stone in the pack");
        void Button(string text) => _game.FindChildren("*","Button",true,false).OfType<Button>()
            .Single(b=>b.IsVisibleInTree() && (b.Text==text || (b.HasMeta("action_label") && b.GetMeta("action_label").AsString()==text))).EmitSignal(BaseButton.SignalName.Pressed);
        void Portrait(int id) => _game.FindChildren("PartyPortrait"+id,"Button",true,false).OfType<Button>()
            .Single(b=>b.IsVisibleInTree()).EmitSignal(BaseButton.SignalName.Pressed);
        void Stone() => _game.FindChildren("Offer*","Button",true,false).OfType<Button>()
            .Single(b=>b.TooltipText==Items.Get(209).Title && b.IsVisibleInTree()).EmitSignal(BaseButton.SignalName.Pressed);
        Button("Show item"); await Frames(2); Portrait(8); await Frames(2); Stone(); await Frames(2);
        Check(_game.Page=="item-reply" && _game.Journal.MemberItemCount(8,209)==1,"The visible companion item grid reaches the Show reply using Egil’s amber");
        Button("Give item"); await Frames(2);
        Portrait(8); await Frames(2); await Capture("grandfather-offer");
        Stone(); await Frames(2);
        await Capture("grandfather-refuses");
        await Tap(Key.Escape);
        Check(_game.Page=="" && _game.Journal.PartyItemCount(209)==1 && _game.Journal.MemberItemCount(8,209)==1,
            "Leaving the refusal preserves the only stone in Egil’s pack");

        await CheckActiveMemberNpcExchange();
        await CheckCompanionDismissCancel();
    }

    internal async Task CheckCompanionDismissCancel()
    {
        var dialogue=new Dialogue();
        var q=new Quest();
        q.Party.Join(10);
        var leaveReply=dialogue.Resolve(q,-10,"LeaveParty");
        var joinReply=dialogue.Resolve(new Quest(),-10,"JoinParty");
        Check(leaveReply.LeavesParty && !joinReply.LeavesParty,
            "Dialogue.Resolve flags LeaveParty replies with LeavesParty=true and JoinParty with LeavesParty=false");

        var g=_game;
        bool hadNelvin=g.Journal.Party.Contains(10);
        var savedVitals=g.Journal.Vitals.Capture();
        int savedMember=g.SelectedMemberId;
        int savedMap=g.MapId;
        bool savedHomeBit=g.Journal.Events.CharacterHidden(1+(PartyRoster.Get(10).HomeBit>>5),PartyRoster.Get(10).HomeBit&31,false);
        try
        {
            if (!hadNelvin) g.Journal.Party.Join(10);
            var nelvinInv=g.Journal.Vitals.InventoryFor(10);
            var savedBag=nelvinInv.Bag.ToArray();
            var savedWorn=nelvinInv.Worn.ToArray();
            var vitalBefore=g.Journal.Vitals.Current(10);
            int indexBefore=g.Journal.Party.Members.ToList().IndexOf(10);
            g.RefreshParty();

            void ClickBtn(string name) => g.FindChildren(name,"Button",true,false).OfType<Button>()
                .Single(b=>b.IsVisibleInTree()).EmitSignal(BaseButton.SignalName.Pressed);

            // 1. Clicking Cancel on companion dismissal returns to conversation with companion 100% intact
            g.TalkTo(-10);
            await Frames(2);
            ClickBtn("JoinLeave");
            await Frames(2);
            Check(g.Page=="party-reply" && g.Journal.Party.Contains(10)
                && g.FindChildren("ConversationCancel","Button",true,false).OfType<Button>().Any(b=>b.IsVisibleInTree())
                && g.FindChildren("ConversationPrimary","Button",true,false).OfType<Button>().Any(b=>b.IsVisibleInTree()),
                "Asking Nelvin to leave opens confirmation with both Cancel and Dismiss buttons before removing him");
            ClickBtn("ConversationCancel");
            await Frames(2);
            Check(g.Page=="greeting" && g.Journal.Party.Contains(10)
                && g.Journal.Party.Members.ToList().IndexOf(10)==indexBefore
                && g.Journal.Vitals.Current(10).Hp==vitalBefore.Hp
                && g.Journal.Vitals.ReadSlots(10).SequenceEqual(savedBag)
                && g.Journal.Vitals.InventoryFor(10).Worn.SequenceEqual(savedWorn),
                "Clicking Cancel aborts dismissal and keeps Nelvin in the party with inventory, worn gear, vitals, and roster intact");

            // 2. Pressing Escape on companion dismissal aborts safely without removing companion
            ClickBtn("JoinLeave");
            await Frames(2);
            Check(g.Page=="party-reply","Re-opened Nelvin dismissal confirmation before testing Escape abort");
            await Tap(Key.Escape);
            await Frames(2);
            Check(g.Page=="" && g.Journal.Party.Contains(10)
                && g.Journal.Party.Members.ToList().IndexOf(10)==indexBefore
                && g.Journal.Vitals.ReadSlots(10).SequenceEqual(savedBag),
                "Pressing Escape aborts companion dismissal safely with Nelvin still in the party");

            // 3. Clicking Dismiss commits the removal cleanly
            g.TalkTo(-10);
            await Frames(2);
            ClickBtn("JoinLeave");
            await Frames(2);
            ClickBtn("ConversationPrimary");
            await Frames(2);
            Check(g.Page=="" && !g.Journal.Party.Contains(10),
                "Clicking Dismiss confirms removal and cleanly dismisses Nelvin from the party");
        }
        finally
        {
            if (g.Page.Length>0) await Tap(Key.Escape);
            if (hadNelvin && !g.Journal.Party.Contains(10)) g.Journal.Party.Join(10);
            else if (!hadNelvin && g.Journal.Party.Contains(10)) g.Journal.Party.Leave(10);
            g.Journal.Events.SetCharacterBit(PartyRoster.Get(10).HomeBit,savedHomeBit);
            g.Journal.Vitals.Restore(savedVitals);
            g.SelectMember(savedMember);
            g.RefreshParty();
            _ = savedMap;
        }
    }

    internal async Task CheckActiveMemberNpcExchange()
    {
        var dialogue=new Dialogue();
        string noRoom=GameText.T("There is no room for the exchange. Make space in your pack first.");

        // 1. Model: Sandire (NPC 35) Monster Eye (386) for 5,000 gold when Hero pack is full (24/24), global funds ON
        bool prevGlobal=InventoryState.UseGlobalFunds;
        try
        {
            InventoryState.UseGlobalFunds=true;
            var q=new Quest();
            q.Party.Join(8);
            q.Party.Join(10);
            Array.Fill(q.Inventory.Bag,new InventorySlot(166,1,0,0));
            q.Inventory.SetPurse(1,new(5000,0));
            q.Inventory.SetPurse(8,new(0,0));
            q.Inventory.SetPurse(10,new(0,0));

            var heroFull=dialogue.Resolve(q,35,"GiveGold",5000,activeMember:1);
            heroFull.Acknowledge();
            Check(heroFull.Text.Contains(noRoom,StringComparison.Ordinal) && q.Inventory.Gold==5000 && !q.HasPartyItem(386) && !q.Variable(221),
                "Sandire rejects Monster Eye exchange for full hero without spending gold");

            var egilOk=dialogue.Resolve(q,35,"GiveGold",5000,activeMember:8);
            Check(!egilOk.Text.Contains(noRoom,StringComparison.Ordinal) && q.Inventory.Gold==5000 && !q.HasPartyItem(386),
                "Sandire stages Monster Eye into selected companion Egil even when hero pack is 24/24 full");
            egilOk.Acknowledge();
            Check(q.MemberItemCount(8,386)==1 && !q.Inventory.HasItem(386) && q.Inventory.Gold==0 &&
                q.Variable(221) && q.Events.CharacterHidden(263,11,false),
                "Acknowledging Sandire places Monster Eye in Egil’s pack, deducts 5,000 pooled gold and updates story state");

            // 2. Model: Full selected companion pack rejects cleanly; switching to Hero with open space succeeds
            var q2=new Quest();
            q2.Party.Join(8);
            var egilPack=q2.Vitals.InventoryFor(8);
            Array.Fill(egilPack.Bag,new InventorySlot(166,1,0,0));
            egilPack.SaveMemberItems();
            q2.Inventory.SetPurse(1,new(5000,0));
            q2.Inventory.SetPurse(8,new(0,0));
            var compFull=dialogue.Resolve(q2,35,"GiveGold",5000,activeMember:8);
            compFull.Acknowledge();
            Check(compFull.Text.Contains(noRoom,StringComparison.Ordinal) && q2.Inventory.Gold==5000 && !q2.HasPartyItem(386),
                "Full selected companion pack rejects Monster Eye exchange without taking gold");
            var heroOk=dialogue.Resolve(q2,35,"GiveGold",5000,activeMember:1);
            heroOk.Acknowledge();
            Check(q2.Inventory.HasItem(386) && q2.MemberItemCount(8,386)==0 && q2.Inventory.Gold==0,
                "Switching back to Hero with open space completes Monster Eye exchange into Hero’s pack");

            // 3. Model: UseGlobalFunds OFF uses selected companion’s personal purse and places item in their pack
            InventoryState.UseGlobalFunds=false;
            var q3=new Quest();
            q3.Party.Join(10);
            Array.Fill(q3.Inventory.Bag,new InventorySlot(166,1,0,0));
            q3.Inventory.SetPurse(1,new(5000,0));
            q3.Inventory.SetPurse(10,new(100,0));
            var poorNelvin=dialogue.Resolve(q3,35,"GiveGold",5000,activeMember:10);
            poorNelvin.Acknowledge();
            Check(!q3.HasPartyItem(386) && q3.Inventory.Purse(1).Gold==5000 && q3.Inventory.Purse(10).Gold==100,
                "With global funds off, selected companion cannot pay using Hero’s gold");
            q3.Inventory.SetPurse(10,new(5000,0));
            var richNelvin=dialogue.Resolve(q3,35,"GiveGold",5000,activeMember:10);
            richNelvin.Acknowledge();
            Check(q3.MemberItemCount(10,386)==1 && !q3.Inventory.HasItem(386) &&
                q3.Inventory.Purse(10).Gold==0 && q3.Inventory.Purse(1).Gold==5000,
                "With global funds off, Nelvin pays from personal purse and receives Monster Eye into Nelvin’s pack");

            // 4. Model: Baron Karsten (NPC 30) GiveItem (301) grants Item + 10,000 Gold to selected companion even if Hero pack & purse are full
            InventoryState.UseGlobalFunds=true;
            var q4=new Quest();
            q4.Party.Join(8);
            Array.Fill(q4.Inventory.Bag,new InventorySlot(166,1,0,0));
            q4.Inventory.SetPurse(1,new(60000,0));
            q4.Inventory.SetPurse(8,new(0,0));
            var egil4=q4.Vitals.InventoryFor(8);
            Check(egil4.TryGiveItem(301,1,out _),"Place quest item 301 in Egil’s pack");
            egil4.SaveMemberItems();
            int slot301=Array.FindIndex(q4.Vitals.ReadSlots(8),s=>s.Id==301);
            var karsten=dialogue.Resolve(q4,30,"GiveItem",301,slot301,owner:8,activeMember:8);
            karsten.Acknowledge();
            Check(q4.MemberItemCount(8,301)==0 && q4.Inventory.Purse(8).Gold==10000 && q4.Inventory.Purse(1).Gold==60000,
                "NPC item+gold rewards go to selected companion Egil even when Hero pack and purse cannot fit them");

            // 5. Live ConversationScreen UI: Hero 24/24 full -> fail on Hero -> click Egil portrait -> Sandire & Father Anthony succeed into Egil
            var g=_game;
            var savedBag=(InventorySlot[])g.Journal.Inventory.Bag.Clone();
            var savedHeroPurse=g.Journal.Inventory.Purse(1);
            var savedEgilPurse=g.Journal.Inventory.Purse(8);
            int savedMember=g.SelectedMemberId;
            bool hadEgil=g.Journal.Party.Contains(8);
            bool savedVar221=g.Journal.Variable(221);
            bool savedSandireBit=g.Journal.Events.CharacterHidden(263,11,false);
            bool savedAnthonyBit=g.Journal.Events.CharacterHidden(258,1,true);
            try
            {
                if (!hadEgil) g.Journal.Party.Join(8);
                g.Journal.SetVariable(221,false);
                g.Journal.Events.SetCharacterBit(8395,false);
                g.Journal.Events.SetCharacterBit(8225,true);
                Array.Fill(g.Journal.Inventory.Bag,new InventorySlot(166,1,0,0));
                g.Journal.Inventory.SetPurse(1,new(savedHeroPurse.Gold+5000,savedHeroPurse.Food));
                g.SelectMember(1);
                g.RefreshParty();
                int goldBefore=g.Journal.Inventory.Gold;

                void ClickButton(string nameOrLabel) => g.FindChildren("*","Button",true,false).OfType<Button>()
                    .Single(b=>b.IsVisibleInTree() && (b.Name==nameOrLabel || b.Text==nameOrLabel ||
                        (b.HasMeta("action_label") && b.GetMeta("action_label").AsString()==nameOrLabel))).EmitSignal(BaseButton.SignalName.Pressed);
                string VisibleSpeech() => string.Join("\n",g.FindChildren("*","Label",true,false).OfType<Label>()
                    .Where(l=>l.IsVisibleInTree()).Select(l=>l.Text));

                g.TalkTo(35);
                await Frames(2);
                Check(g.Page=="greeting" && g.SelectedMemberId==1,"Opened Sandire’s conversation with Hero selected and pack full");
                ClickButton("GiveGold");
                await Frames(2);
                Check(g.Page=="item-reply" && VisibleSpeech().Contains(noRoom,StringComparison.Ordinal) &&
                    !g.Journal.Variable(221) && g.Journal.Inventory.Gold==goldBefore,
                    "Live Sandire GiveGold shows no-room message when full Hero is selected");

                ClickButton("PartyPortrait8");
                await Frames(2);
                Check(g.SelectedMemberId==8,"Clicking Egil’s portrait on the left rail switches active member during conversation");
                ClickButton("GiveGold");
                await Frames(2);
                Check(g.Page=="item-reply" && !VisibleSpeech().Contains(noRoom,StringComparison.Ordinal) &&
                    VisibleSpeech().Contains(Items.Get(386).Title,StringComparison.OrdinalIgnoreCase),
                    "Live Sandire GiveGold succeeds immediately after switching portrait to Egil");
                await Tap(Key.Escape);
                Check(g.Page=="" && g.Journal.MemberItemCount(8,386)==1 && !g.Journal.Inventory.HasItem(386) &&
                    g.Journal.Variable(221) && g.Journal.Inventory.Gold==goldBefore-5000,
                    "Live Sandire exchange delivers Monster Eye into Egil’s pack and deducts 5,000 gold");

                // Live GiveItem portrait-rail sync while Hero pack is still full
                var liveEgil=g.Journal.Vitals.InventoryFor(8);
                Check(liveEgil.TryGiveItem(254,1,out _) && liveEgil.TryGiveItem(255,1,out _),"Place trade pieces 254+255 in Egil’s pack");
                liveEgil.SaveMemberItems();
                g.SelectMember(1);
                g.TalkTo(2);
                await Frames(2);
                ClickButton("GiveItem");
                await Frames(2);
                ClickButton("PartyPortrait8");
                await Frames(2);
                Check(g.SelectedMemberId==8,"Clicking Egil’s portrait during GiveItem syncs SelectedMemberId to Egil");
                g.FindChildren("Offer*","Button",true,false).OfType<Button>()
                    .Single(b=>b.IsVisibleInTree() && b.TooltipText==Items.Get(254).Title).EmitSignal(BaseButton.SignalName.Pressed);
                await Frames(2);
                await Tap(Key.Escape);
                Check(g.Page=="" && g.Journal.MemberItemCount(8,253)==1 && !g.Journal.Inventory.HasItem(253) &&
                    g.Journal.PartyItemCount(254)==0 && g.Journal.PartyItemCount(255)==0,
                    "Live GiveItem trade after rail switch places reward 253 into Egil’s pack while Hero pack is full");

                g.Journal.RemovePartyItems(386,1);
                g.Journal.RemovePartyItems(253,1);
            }
            finally
            {
                if (g.Page.Length>0) await Tap(Key.Escape);
                Array.Copy(savedBag,g.Journal.Inventory.Bag,savedBag.Length);
                g.Journal.Inventory.SetPurse(1,savedHeroPurse);
                g.Journal.Inventory.SetPurse(8,savedEgilPurse);
                g.Journal.SetVariable(221,savedVar221);
                g.Journal.Events.SetCharacterBit(8395,savedSandireBit);
                g.Journal.Events.SetCharacterBit(8225,savedAnthonyBit);
                if (!hadEgil && g.Journal.Party.Contains(8)) g.Journal.Party.Leave(8);
                g.SelectMember(savedMember);
                g.RefreshParty();
            }
        }
        finally
        {
            InventoryState.UseGlobalFunds=prevGlobal;
        }
    }
}
