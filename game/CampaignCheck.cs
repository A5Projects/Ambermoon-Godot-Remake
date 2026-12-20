using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;

public partial class RouteCheck
{
    private async Task CheckCampaign()
    {
        var g=_game;
        await Tap(Key.Space);
        Check(g.Page=="greeting","Bedside opens Grandfather's original greeting");
        await Capture("grandfather-dictionary");
        Button("Hello").EmitSignal(BaseButton.SignalName.Pressed);
        await Frames(2);
        Check(g.Page=="story" && Button("Wine").GetThemeColor("font_color")==StoneUi.Amber,
            "Choosing Hello highlights Wine in this conversation");
        await Tap(Key.Enter); await Tap(Key.Enter);
        Check(g.Page=="" && g.Journal.KnowsWine && g.Journal.Introduced,"Acknowledging the story commits its reward");
        g.ToggleTown(); await Frames(2);
        var town=g.Town!;
        Check(town.GetViewport().GetVisibleRect().Size.Y==GetWindow().Size.Y,"Town uses full window height");
        await Capture("spannenberg-sidebar");
        var otram=town.People.Residents.First(r=>r.Name=="OTRAM");
        bool faced=false;
        foreach (var direction in new[]{Vector2.Up,Vector2.Down,Vector2.Right,Vector2.Left})
        {
            var eye=otram.Feet+direction*.75f;
            if (town.RestorePose(eye,Mathf.Atan2(-direction.X,direction.Y),0)) {faced=true;break;}
        }
        Check(faced,"Approach Otram on his real town route");
        await Tap(Key.Space);
        Check(g.Page=="greeting","Speak to Otram");
        var old=Button("Wine");
        Check(old.GetThemeColor("font_color")==StoneUi.Ivory && Button("Journey").GetThemeColor("font_color")==StoneUi.Amber,
            "Otram marks Journey in amber and keeps previously learned Wine ivory");
        var entry=g.FindChildren("*","LineEdit",true,false).OfType<LineEdit>().Single(c=>c.IsVisibleInTree());
        entry.GrabFocus();
        entry.Text="jOuRnEy";
        await Tap(Key.Enter);
        Check(g.Page=="keyword" && Button("Newlake").IsVisibleInTree(),"Typed Journey runs Otram's keyword event");
        await Capture("otram-dictionary");
        await Tap(Key.Enter); await Tap(Key.Enter);
        Check(g.Journal.Knows(10) && g.Journal.Knows(11),"Otram's Newlake and Brotherhood IDs are learned");

        Check(town.RestorePose(new(27.5f,16.5f),-Mathf.Pi/2,0),"Face the shop door from the east alley");
        await Tap(Key.Space);
        if (g.Page=="store-closed") { PressPartyButton("Wait until opening"); await Frames(2); }
        Check(g.Page=="trader","The Spannenberg merchant opens from its original map entrance");
        await Capture("spannenberg-trader");
        await Tap(Key.Escape);
        Check(town.RestorePose(new(15.5f,26.5f),0,0),"Face the Limping Rogue entrance");
        await Tap(Key.Space);
        Check(g.MapId==264 && g.InWorld,"The door opens the authored inn interior");
        await Capture("limping-rogue");
        var origin=g.World!.Feet;
        await Tap(Key.B); await Tap(Key.B);
        Check(g.World.Feet==origin,"Comparing the inn preserves map position");

        await Tap(Key.F11);
        Check(g.Page=="console","F11 opens the in-game console");
        await Submit("give gold 5");
        Check(g.Journal.Inventory.Gold==21,"Console gold reached the actual inventory");
        await Submit("items torch");
        await Submit("noclip 1");
        Check(town.NoClip && g.Cellar.NoClip && g.World.NoClip,"No-clip uses gameplay collision settings");
        await Submit("noclip 0");
        Check(!g.World.NoClip,"A second console command restores wall collision");
        await Submit("teleport 283");
        Check(g.MapId==283 && g.Page=="" && g.World.Is3D,"Console travel opens the Old Crypt in first person");
        await Capture("old-crypt");
        var crypt=g.World.Feet;
        Checkpoint.Save(g);
        Check(g.GoTo(258),"Return to the house");
        await Tap(Key.F9);
        Check(g.MapId==283 && g.World.Feet.DistanceTo(crypt)<.001f && g.Journal.Knows(11) && g.Journal.Inventory.Gold==21,
            "Checkpoint restores the dungeon, exact feet, new vocabulary and purse");
        var bad=Checkpoint.Read()! with {World=new(283,float.NaN,7,0,0)};
        Check(!bad.Apply(g) && g.MapId==283 && g.World.Feet==crypt,"Invalid world checkpoint keeps the current journey");
        Input.ParseInputEvent(new InputEventKey { Keycode = Key.M, PhysicalKeycode = Key.M, CtrlPressed = true, Pressed = true });
        Input.FlushBufferedEvents();
        await Frames(1);
        Input.ParseInputEvent(new InputEventKey { Keycode = Key.M, PhysicalKeycode = Key.M, CtrlPressed = true, Pressed = false });
        Input.FlushBufferedEvents();
        await Frames(2);
        Check(g.Page=="atlas","Ctrl+M opens the in-game atlas");
        var search=g.FindChildren("*","LineEdit",true,false).OfType<LineEdit>().Single(c=>c.IsVisibleInTree());
        search.Text="burnville";
        search.EmitSignal(LineEdit.SignalName.TextChanged,search.Text);
        var list=g.FindChildren("*","ItemList",true,false).OfType<ItemList>().Single(c=>c.IsVisibleInTree());
        int index=Enumerable.Range(0,list.ItemCount).Single(i=>list.GetItemMetadata(i).AsInt32()==285);
        list.Select(index); list.EmitSignal(ItemList.SignalName.ItemSelected,index);
        await Capture("atlas");
        Button("Travel").EmitSignal(BaseButton.SignalName.Pressed);
        await Frames(4);
        Check(g.MapId==285 && g.Page=="","Selecting the Town of Burnville enters its street");
        await Capture("burnville");
        await CheckPassages();
        await Tap(Key.F11);
        await Submit("carryweight 50");
        Check(InventoryState.ExtraCarryKg==50,"The console changes Thalion's carrying capacity");
        var torch=Items.All.Single(i=>i.Name.Equals("Torch",StringComparison.OrdinalIgnoreCase));
        int torches=g.Journal.Inventory.CountItem(torch.Id);
        await Submit("give torch 1");
        Check(g.Journal.Inventory.CountItem(torch.Id)==torches+1,"An item given by name reaches the pack");
        int previousMap=g.MapId;
        await Submit("teleport 65535");
        Check(g.MapId==previousMap && g.Page=="console","An invalid teleport keeps the console and current location");
        await Submit("fly 1");
        await Submit("teleport lyramion 0 1");
        Check(g.MapId==previousMap && g.Page=="console","Invalid world coordinates keep the current location");
        await Submit("teleport lyramion 1 1 east");
        Check(g.MapId==1 && g.World.Flying && g.World.Facing==1,"World coordinates reach the ocean in flight");
        var airborne=g.World.Feet;
        await Tap(Key.F11);
        await Submit("fly 0");
        Check(g.World.Flying,"Landing over open water keeps the party airborne");
        await Tap(Key.Escape);
        Checkpoint.Save(g);
        Check(g.GoTo(258),"Leave the ocean checkpoint");
        g.World.Flying=false;
        await Tap(Key.F9);
        Check(g.MapId==1 && g.World.Flying && g.World.Feet==airborne && g.World.Facing==1,
            "Loading an ocean checkpoint restores flight, exact feet and direction");
        async Task Submit(string text)
        {
            var field=g.FindChildren("*","LineEdit",true,false).OfType<LineEdit>().Single(c=>c.IsVisibleInTree());
            field.Text=text; field.GrabFocus();
            await Tap(Key.Enter);
            if (g.Page=="console") Check(field.Text.Length==0,"Submitted console command: "+text);
        }
        Button Button(string name)=>g.FindChildren("*","Button",true,false).OfType<Button>().Single(b=>b.Text==name && b.IsVisibleInTree());
    }
}

