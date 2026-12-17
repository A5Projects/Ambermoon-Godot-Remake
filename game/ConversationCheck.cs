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
    }
}
