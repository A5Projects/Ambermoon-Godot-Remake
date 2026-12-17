using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

public partial class RouteCheck
{
    async Task CheckPartyPacks()
    {
        var g=_game;
        var q=g.Journal;
        var view=g.GetViewport();
        foreach(int id in new[]{8,9,10,11,14}) q.Party.Join(id);
        g.RefreshParty();
        q.Inventory.TryGiveItem(48,2,out _);
        q.Inventory.Bag[0]=q.Inventory.Bag[0] with {Charges=2};
        q.Inventory.TryGiveItem(249,1,out _);
        var stack=q.Inventory.Bag[0];
        var belt=q.Inventory.Bag[1];
        Button Find(string name)=>g.FindChildren(name,"Button",true,false).OfType<Button>().Single(b=>b.IsVisibleInTree());
        void Motion(Vector2 at,Vector2 relative,MouseButtonMask mask)=>view.PushInput(
            new InputEventMouseMotion{Position=at,GlobalPosition=at,Relative=relative,ButtonMask=mask},true);
        void Mouse(Vector2 at,MouseButton which,bool down,bool twice=false)=>view.PushInput(
            new InputEventMouseButton{Position=at,GlobalPosition=at,ButtonIndex=which,Pressed=down,DoubleClick=down && twice},true);
        async Task Click(string name,MouseButton which=MouseButton.Left,bool twice=false)
        {
            if(twice) await Click(name,which);
            var at=Find(name).GetGlobalRect().GetCenter();
            Motion(at,Vector2.Zero,0); Mouse(at,which,true,twice); await Frames(1); Mouse(at,which,false); await Frames(2);
        }
        async Task Drag(string source,string target)
        {
            var start=Find(source).GetGlobalRect().GetCenter();
            var end=Find(target).GetGlobalRect().GetCenter();
            Motion(start,Vector2.Zero,0); Mouse(start,MouseButton.Left,true); await Frames(2);
            var mid=start+(end-start).Normalized()*24;
            Motion(mid,mid-start,MouseButtonMask.Left); await Frames(2);
            Motion(end,end-mid,MouseButtonMask.Left); await Frames(2);
            Check(view.GuiIsDragging(),"Dragging "+source+" starts a Godot item drag");
            Mouse(end,MouseButton.Left,false); await Frames(3);
        }
        await Frames(3);
        Check(g.FindChildren("PartyPortrait*","Button",true,false).Count==6,"The rail exposes all six party portraits");
        await Capture("exploration-party");
        await Click("PartyPortrait8");
        Check(g.SelectedMemberId==8 && g.Page=="","Left-clicking Egil selects him during exploration");
        await Click("PartyPortrait8",MouseButton.Right);
        Check(g.SelectedMemberId==8 && g.Page=="inventory" && ((InventoryCell)Find("Worn3")).ItemImage!=null,
            "Right-click opens Egil’s inventory with his original equipped sword");
        await Click("PartyPortrait1");
        await Drag("Bag0","PartyPortrait8");
        Check(q.Inventory.Bag[0].Empty && q.Vitals.InventoryFor(8).Bag.Contains(stack),"Dropping a stack on Egil preserves its quantity, flags and charges");
        await Drag("Bag1","PartyPortrait9");
        Check(q.Inventory.Bag[1].Empty && q.Vitals.InventoryFor(9).Bag.Contains(belt),"A second transfer gives the Shadow Belt to Selena");
        await Click("PartyPortrait9");
        int index=Array.FindIndex(q.Vitals.InventoryFor(9).Bag,s=>s.Id==249);
        await Click("Bag"+index,twice:true);
        Check(q.Vitals.InventoryFor(9).Worn[4].Id==249 && q.Vitals.InventoryFor(9).Bag.All(s=>s.Id!=249),
            "Selena equips the thief-only belt and stows her old equipment");
        await Capture("selena-pack");
        await Click("CharacterTab");
        Check(g.Page=="character-sheet" && g.SelectedMemberId==9,"The character tab shows the current pack owner");
        await Capture("selena-character");
        await Click("PartyPortrait8"); await Click("PackTab");
        Check(g.SelectedMemberId==8 && g.Page=="inventory","Switching portraits on the sheet keeps the selected companion on returning to Pack");
        await Click("Leave");
        Checkpoint.Save(g);
        g.SelectMember(1);
        q.Vitals.Restore(null);
        await Tap(Key.F9);
        var egil=q.Vitals.InventoryFor(8);
        var selena=q.Vitals.InventoryFor(9);
        Check(g.SelectedMemberId==8 && egil.Bag.Contains(stack) && selena.Worn[4].Id==249 && !q.Inventory.HasItem(48) && !q.Inventory.HasItem(249),
            "Reload restores the selected companion and the exact owner of both items");
        var battle=new CombatBattle(q,30,CombatDifficulty.Original,19);
        Check(battle.Units.Single(u=>!u.Enemy && u.Id==9).Worn[4].Id==249,"Combat reads Selena’s saved equipment");
        var full=new InventoryState(10,Enumerable.Repeat(new InventorySlot(249,1,0,5),24).ToArray(),new InventorySlot[9],()=>100,_=>{});
        int scrollSlot=Array.IndexOf(egil.Bag,stack);
        Check(egil.GiveTo(full,false,scrollSlot).Contains("no room") && egil.Bag[scrollSlot]==stack,
            "A full destination leaves the entire stack with its owner");
        var heavy=new InventoryState(10,Enumerable.Repeat(new InventorySlot(249,1,0,5),3).Concat(new InventorySlot[21]).ToArray(),new InventorySlot[9],()=>0,_=>{});
        Check(egil.GiveTo(heavy,false,scrollSlot).Contains("weight") && egil.Bag[scrollSlot]==stack,
            "An overweight destination rejects the transfer before removing the item");
        selena.Worn[4]=selena.Worn[4] with {Flags=4};
        Check(selena.GiveTo(egil,true,4).Contains("cannot be removed") && selena.Worn[4].Id==249,
            "Cursed equipment cannot be dragged off its owner");
        Check(g.GoTo(263),"Visit Spannenberg in first person");
        var aim=new Vector2(560,300);
        Motion(aim,Vector2.Zero,0); Mouse(aim,MouseButton.Right,true); Mouse(aim,MouseButton.Right,false);
        await Frames(3);
        Check(g.Page=="context","Right-click frees the pointer in the town");
        await Click("PartyPortrait9",MouseButton.Right);
        Check(g.Page=="inventory" && g.SelectedMemberId==9,"Right-clicking a portrait from the 3D context opens its pack");
        await Click("Leave");

        CheckPartyExchange();
    }

    static void CheckPartyExchange()
    {
        var q=new Quest();
        q.Party.Join(8); q.Party.Join(9);
        foreach(var (id,owner) in new[]{(254,8),(255,9)})
        {
            q.Inventory.TryGiveItem(id,1,out _);
            int from=Array.FindIndex(q.Inventory.Bag,s=>s.Id==id);
            q.Inventory.GiveTo(q.Vitals.InventoryFor(owner),false,from);
        }
        int offered=Array.FindIndex(q.Vitals.ReadSlots(8),s=>s.Id==254);
        var dialogue=new Dialogue();
        Array.Fill(q.Inventory.Bag,new InventorySlot(166,1,0,0));
        dialogue.Resolve(q,2,"GiveItem",254,offered,8).Acknowledge();
        Check(q.PartyItemCount(254)==1 && q.PartyItemCount(255)==1 && !q.HasPartyItem(253),
            "A full reward pack rolls back the exchange across both companions");
        Array.Clear(q.Inventory.Bag);
        var reply=dialogue.Resolve(q,2,"GiveItem",254,offered,8);
        Check(q.PartyItemCount(254)==1 && q.PartyItemCount(255)==1 && !q.HasPartyItem(253),
            "The two companions keep both offerings until Father Anthony’s reply is acknowledged");
        reply.Acknowledge(); reply.Acknowledge();
        Check(!q.HasPartyItem(254) && !q.HasPartyItem(255) && q.PartyItemCount(253)==1,
            "The authored exchange consumes the items from both owners and creates exactly one reward");
    }
}
