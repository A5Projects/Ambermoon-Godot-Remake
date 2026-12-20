using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

public partial class RouteCheck
{
    async Task CheckSurfaceTransport()
    {
        var g=_game; var q=g.Journal; var travel=q.Travel;
        var raft=travel.Parked.Single(t=>t.Type=="Raft");
        var dock=new Vector2I(raft.X,raft.Y);
        Check(travel.Parked.Count==3 && raft.Map==171 && dock==new Vector2I(20,40),"The release's raft and two ships start at their authored moorings");
        var (shore,facing)=Approach(raft);
        Check(g.GoTo(raft.Map,shore,(facing+2)%4) && travel.Mode==TravelMode.Walk &&
            g.World!.TransportOption()==null,"Turning away from the adjacent raft offers no transport action");
        await Tap(Key.Space);
        Check(travel.Mode==TravelMode.Walk && travel.At(raft.Map,raft.X,raft.Y)==raft,"Space leaves the raft alone when facing away");
        if(g.Page!="") await Tap(Key.Escape);
        Check(g.GoTo(raft.Map,shore,facing),"Face the raft without stepping onto its tile");
        var hint=(Control)g.FindChild("InteractionHint",false,false)!;
        await Until(()=>hint.IsVisibleInTree(),"The keycap appears beside the raft");
        await Capture("raft-space");
        await Tap(Key.Space);
        Check(travel.Mode==TravelMode.Raft && travel.At(171,20,40)==null && g.World!.Feet.Floor()==dock,
            "Space boards the facing raft, lands on its tile and removes its parked sprite");
        await Tap(Key.B); await Tap(Key.B);
        Check(travel.Mode==TravelMode.Raft,"Comparing artwork keeps the current transport");
        Checkpoint.Save(g); await Tap(Key.F); await Tap(Key.F9);
        Check(travel.Mode==TravelMode.Raft && travel.At(171,20,40)==null,"Reload restores the occupied raft without a second copy at its berth");
        var map=WorldAtlas.Map(171);
        var adjacent=WorldAtlas.Adjacent(WorldAtlas.Find(171)!,Vector2I.Right)!.Value;
        var neighbor=WorldAtlas.Map(adjacent);
        int seam=Enumerable.Range(0,map.Height).First(y=>travel.CanMove(map,new(map.Width-1,y)) && travel.CanMove(neighbor,new(0,y)));
        Check(g.GoTo(171,new(map.Width-1,seam),1),"Sail to an open edge of the source map");
        double halfStep=House.WalkSeconds*WorldExplorer.SurfaceWalkScale*travel.WalkDurationScale*.5;
        g.World!.Step(Vector2.Right,0,halfStep);
        g.World!.Step(Vector2.Right,0,halfStep);
        Check(g.MapId==adjacent && travel.Mode==TravelMode.Raft,"A raft crosses a genuine map seam while preserving its travel mode");
        Check(g.GoTo(171,dock),"Return to the native mooring");
        await Tap(Key.Space);
        Check(travel.Mode==TravelMode.Walk && travel.At(171,20,40)?.Type=="Raft" && !travel.CanSpawn(171,20,40),
            "Space disembarks and restores one parked raft at that square");
        await Tap(Key.F);
        Check(travel.Mode==TravelMode.Raft,"F still boards the raft underfoot");
        await Tap(Key.F);

        var ship=travel.Parked.First(t=>t.Type=="Ship");
        (shore,facing)=Approach(ship);
        Check(g.GoTo(ship.Map,shore,facing),"Face an original ship from adjacent dry ground");
        var shipCell=new Vector2I(ship.X,ship.Y);
        await VehicleContext(shipCell,"Board");
        Check(travel.Mode==TravelMode.Ship && travel.At(ship.Map,ship.X,ship.Y)==null,"Right-click boards the parked ship");
        await VehicleContext(shipCell,"Disembark");
        Check(travel.Mode==TravelMode.Walk && travel.At(ship.Map,ship.X,ship.Y)==ship,"Right-clicking the mounted party disembarks and parks the ship");

        var horseCell=new Vector2I(0,9);
        Check(travel.Spawn("Horse",157,horseCell.X,horseCell.Y) && g.GoTo(156,new(49,horseCell.Y),1),
            "Face a parked horse across a surface map boundary");
        await Tap(Key.Space);
        Check(g.MapId==157 && travel.Mode==TravelMode.Horse && travel.At(157,horseCell.X,horseCell.Y)==null &&
            g.World!.Feet.Floor()==horseCell,"Space mounts the horse and crosses into its sector");
        await VehicleContext(horseCell,"Dismount");
        Check(travel.Mode==TravelMode.Walk && travel.At(157,horseCell.X,horseCell.Y)?.Type=="Horse",
            "The horse can be dismounted from the context menu");
        q.Inventory.TryGiveItem(134,1,out _);
        int inventory=Array.FindIndex(q.Inventory.Bag,s=>s.Id==134);
        await Tap(Key.I); await Frames(2);
        for(int i=0;i<Math.Max(0,(inventory-9)/3);i++) PressPartyButton("+");
        var item=g.FindChildren("Bag"+inventory,"BaseButton",true,false).OfType<BaseButton>().First(b=>b.IsVisibleInTree());
        item.EmitSignal(BaseButton.SignalName.Pressed); await Frames(2);
        PressPartyButton("Use"); await Frames(2);
        Check(travel.CanWindGate && !q.Inventory.HasItem(134),"Activating the original wind chain from inventory unlocks wind gates");
        await Tap(Key.Escape);
        foreach (int p in new[]{1,2,3})
        {
            var sheet=GD.Load<Texture2D>($"res://art/transport/vehicles-{p}.png");
            Check(sheet!=null && sheet.GetWidth()==240 && sheet.GetHeight()==576,$"World palette {p} has the eleven native directional vehicle rows and the five parked sprites");
        }

        (Vector2I Cell,int Facing) Approach(ParkedTransport transport)
        {
            var terrain=WorldAtlas.Map(transport.Map);
            var cell=new Vector2I(transport.X,transport.Y);
            return Enumerable.Range(0,4)
                .Select(d=>(Cell:cell-WorldAtlas.Neighbor(d),Facing:d))
                .First(p=>travel.Allows(terrain,p.Cell,TravelMode.Walk) && terrain.Pose[terrain.Index(p.Cell)]!=7 &&
                    WorldAtlas.EventAt(terrain.Id,p.Cell,q.Events)==null);
        }

        async Task VehicleContext(Vector2I cell,string label)
        {
            var view=GetViewport();
            var image=g.GetChildren().OfType<TextureRect>().Single(p=>p.Visible && p.Texture is ViewportTexture);
            var world=g.World!;
            var scale=world.MapPoint(Vector2.One)-world.MapPoint(Vector2.Zero);
            var point=image.GlobalPosition+((Vector2)cell+Vector2.One*.5f-world.MapPoint(Vector2.Zero))/scale*
                image.Size/world.GetViewport().GetVisibleRect().Size;
            foreach(bool pressed in new[]{true,false})
                view.PushInput(new InputEventMouseButton{ButtonIndex=MouseButton.Right,Pressed=pressed,Position=point,GlobalPosition=point},true);
            await Frames(2);
            var context=g.FindChild("ExplorationActions",false,false) as Control;
            var action=context?.GetChildren().OfType<Button>().SingleOrDefault(b=>b.Text==label);
            Check(g.Page=="context" && action!=null,$"Right-click offers {label} at the selected tile");
            action!.EmitSignal(BaseButton.SignalName.Pressed);
            await Frames(2);
        }
    }
}
