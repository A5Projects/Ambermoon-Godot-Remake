using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

public partial class RouteCheck
{
    async Task CheckPointerActions()
    {
        var g=_game;
        var window=GetViewport();
        TextureRect Picture()=>g.GetChildren().OfType<TextureRect>().Single(p=>p.Visible && p.Texture is ViewportTexture);
        Vector2 HousePoint(Vector2I cell)
        {
            var image=Picture();
            return image.GlobalPosition+(((Vector2)cell+Vector2.One*.5f)*16-House.CameraOrigin)*3*image.Size/House.GetViewportRect().Size;
        }
        void ButtonAt(MouseButton which,bool pressed,Vector2 point)=>window.PushInput(new InputEventMouseButton{
            Position=point,GlobalPosition=point,ButtonIndex=which,Pressed=pressed},true);
        async Task ClickAt(MouseButton which,Vector2 point)
        {
            ButtonAt(which,true,point);ButtonAt(which,false,point); await Frames(2);
        }
        Button[] Options()=>g.FindChild("ExplorationActions",false,false) is Control menu ?
            menu.GetChildren().OfType<Button>().ToArray() : [];
        async Task Choose(string name)=>await ClickAt(MouseButton.Left,Options().Single(b=>b.Text==name).GetGlobalRect().GetCenter());
        bool TextContains(string needle)=>g.FindChildren("*","Label",true,false).OfType<Label>()
            .Any(l=>l.IsVisibleInTree() && l.Text.Contains(needle,StringComparison.OrdinalIgnoreCase));

        var hero=House.PlayerCell;
        var hint=(Control)g.FindChild("InteractionHint",false,false)!;
        await Until(()=>hint.Visible,"The Space keycap appears near Grandfather");
        Check(hint.GetChild<Label>(0).Text=="Space" && hint.MouseFilter==Control.MouseFilterEnum.Ignore &&
            Mathf.IsEqualApprox(hint.GetGlobalRect().GetCenter().X,Picture().GetGlobalRect().GetCenter().X),
            "The exploration hint is a centered, click-through Space keycap");
        await Capture("space-hint");
        await ClickAt(MouseButton.Right,HousePoint(House.GrandfatherCell));
        Check(!hint.Visible,"Opening the context menu hides the Space hint");
        Check(g.Page=="context" && Options().Select(b=>b.Text).SequenceEqual(new[]{"Talk","Look","Party menu"}),
            "Right-clicking Grandfather's bed offers his conversation and authored Look text");
        await Capture("bedside-actions");
        await Choose("Look");
        Check(g.Page=="map-text" && TextContains("cheeks"),"Look opens Grandfather's original description");
        await Tap(Key.Escape);
        await ClickAt(MouseButton.Right,HousePoint(House.OccupiedBedFoot));
        await Choose("Talk");
        Check(g.Page=="greeting","Talk opens Grandfather's word dialogue");
        await Tap(Key.Escape);
        await ClickAt(MouseButton.Right,HousePoint(hero+Vector2I.Down*3));
        Check(Options().Select(b=>b.Text).SequenceEqual(new[]{"Party menu"}),"Out-of-reach squares offer no target verbs");
        await ClickAt(MouseButton.Right,HousePoint(hero));
        Check(g.Page=="","A second right-click dismisses the field menu");
        await ClickAt(MouseButton.Right,HousePoint(hero)); await Tap(Key.Escape);
        Check(g.Page=="","Escape dismisses the field menu directly");
        await ClickAt(MouseButton.Right,HousePoint(hero)); await Tap(Key.S);
        if(g.Page=="bedside") await Tap(Key.Space);
        await Until(()=>!House.IsMoving,"Finish movement after dismissing the field menu");
        Check(g.Page=="" && House.PlayerCell==hero+Vector2I.Down,"Walking dismisses the menu and takes that step");
        await ClickAt(MouseButton.Right,HousePoint(House.PlayerCell)); await Choose("Party menu");
        Check(g.Page=="explore-menu","The field menu reaches the full party menu by mouse"); await Tap(Key.Escape);
        Check(g.GoTo(258,hero,1),"Return to the first bedroom");
        var destination=hero+Vector2I.Down*2;
        var walkPoint=HousePoint(destination);
        ButtonAt(MouseButton.Left,true,walkPoint);
        await Until(()=>House.PlayerCell==destination,"Follow the held mouse through the scrolling 2D house");
        for(int frame=0;frame<24;frame++)
        {
            var cursor=HousePoint(destination);
            window.PushInput(new InputEventMouseMotion{Position=cursor,GlobalPosition=cursor,ButtonMask=MouseButtonMask.Left},true);
            await Frames(1);
        }
        await Frames(8);
        Check(House.PlayerCell==destination,"Holding over the reached square stops at the pointer");
        await Until(()=>!hint.Visible,"The hint disappears away from interactable objects");
        var changed=destination+Vector2I.Up;
        var newPoint=HousePoint(changed);
        window.PushInput(new InputEventMouseMotion{Position=newPoint,GlobalPosition=newPoint,ButtonMask=MouseButtonMask.Left},true);
        await Until(()=>House.PlayerCell==changed,"Steer toward the moved pointer while held");
        ButtonAt(MouseButton.Left,false,newPoint);
        await Frames(35);
        Check(House.PlayerCell==changed && !House.IsMoving,"Releasing the mouse finishes the accepted step");
        Check(g.GoTo(258,hero,1),"Approach the bed");
        ButtonAt(MouseButton.Left,true,HousePoint(House.OccupiedBedFoot)); await Frames(35);
        ButtonAt(MouseButton.Left,false,HousePoint(House.OccupiedBedFoot));
        Check(House.PlayerCell==hero,"Pointer walking respects the occupied bed");

        Check(g.GoTo(156,new(41,36),1),"Enter the 2D overworld on dry ground");
        var world=g.World!;
        var image=Picture();
        var size=world.GetViewport().GetVisibleRect().Size;
        float s=world.MapPoint(new(1,0)).X-world.MapPoint(Vector2.Zero).X;
        var worldClick=image.GlobalPosition+((world.Feet+Vector2.Right-world.MapPoint(Vector2.Zero))/s)*image.Size/size;
        ButtonAt(MouseButton.Left,true,worldClick);
        await Until(()=>world.Feet.X>42.48f,"Hold the mouse east across the real world shoreline");
        ButtonAt(MouseButton.Left,false,worldClick); await Frames(24);
        Check(g.Journal.Travel.Mode==TravelMode.Swim && g.Journal.Vitals.Current(1).Hp<10,
            "Mouse steps in the world use the same swimming and tile-entry rules as keys");

        Check(g.GoTo(263),"Visit Spannenberg"); var town=g.Town!;
        foreach(var (slot,passage) in new[]{(8,"full of bandits"),(11,"old crypt")})
        {
            town.People.Elapsed=0;
            var resident=town.People.Residents.Single(r=>r.Slot==slot);
            Check(new[]{Vector2.Down,Vector2.Right,Vector2.Left,Vector2.Up}.Any(n=>{
                var eye=resident.Feet+n*.88f;
                return town.RestorePose(eye,Mathf.Atan2(-n.X,n.Y),0);
            }),"Face the white-bearded citizen in map slot "+slot);
            await Until(()=>hint.Visible,"A facing resident shows the same keycap in first person");
            await ClickAt(MouseButton.Right,Picture().GetGlobalRect().GetCenter());
            Check(Options().Select(b=>b.Text).SequenceEqual(new[]{"Talk","Party menu"}),
                "The anonymous resident offers the native Mouth action in slot "+slot);
            await Choose("Talk");
            Check(g.Page=="map-text" && TextContains(passage),"The resident opens his own authored popup about "+passage);
            await Capture("citizen-"+slot); await Tap(Key.Escape);
            await Tap(Key.B); await Tap(Key.Space);
            Check(g.Page=="map-text" && TextContains(passage),"Space opens the same popup in the comparison art");
            await Tap(Key.Escape); await ClickAt(MouseButton.Left,Picture().GetGlobalRect().GetCenter());
            Check(g.Page=="map-text" && TextContains(passage),"Left-click activates the facing resident in first person");
            await Tap(Key.Escape); await Tap(Key.B);
        }
        Check(g.GoTo(259,new(4,13),0),"Stand beside the cellar's Eye-triggered chest");
        await ClickAt(MouseButton.Right,Picture().GetGlobalRect().GetCenter());
        Check(Options().Any(b=>b.Text=="Look") && Options().All(b=>b.Text!="Use"),"An Eye gate offers Look alone");
        await Choose("Look"); Check(g.Page=="locked","Look follows the native chest branch before unlocking"); await Tap(Key.Escape);
        Check(g.GoTo(259,new(14,2),1),"Stand beside the cellar lever");
        await ClickAt(MouseButton.Right,Picture().GetGlobalRect().GetCenter());
        Check(Options().Any(b=>b.Text=="Use") && Options().All(b=>b.Text!="Look"),"A Hand gate offers Use alone");
        await Choose("Use"); Check(g.Page=="map-story","Use runs the lever's authored text");
    }
}
