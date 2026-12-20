using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

public partial class Expedition
{
    bool _followingPointer;
    Vector2 _walkPointer;
    internal bool FollowingPointer => _followingPointer;
    TextureRect ExplorationImage=>AtHouse ? _upImage : InWorld ? _worldImage! : InTown ? _townImage! : _downImage;
    Vector2 ViewPoint(Vector2 point,TextureRect picture,SubViewport view)=>
        (point-picture.GlobalPosition)*(Vector2)view.Size/picture.Size;
    Vector2 PointerMapPoint(Vector2 point)=>AtHouse ? House.MapPoint(ViewPoint(point,_upImage,_up)) :
        _world!.MapPoint(ViewPoint(point,_worldImage!,_worldView!));

    Vector2I PointerWalkDirection()
    {
        if(!_followingPointer || Page!="" || FirstPerson)
            return Vector2I.Zero;
        var rect=ExplorationImage.GetGlobalRect();
        if(rect.Size.X<=0 || rect.Size.Y<=0)
            return Vector2I.Zero;
        // On 2D overworld maps the camera tracks the party directly, so compare the cursor offset
        // against CurrentFeet (not integer-floored cells) and never drop movement if dragged near edges.
        if(InWorld && _world!.IsSurface)
        {
            var delta=PointerMapPoint(_walkPointer)-CurrentFeet;
            return new Vector2I(
                MathF.Abs(delta.X)>=.5f ? Math.Sign(delta.X) : 0,
                MathF.Abs(delta.Y)>=.5f ? Math.Sign(delta.Y) : 0);
        }
        var clamped=new Vector2(
            Math.Clamp(_walkPointer.X,rect.Position.X,rect.End.X-.5f),
            Math.Clamp(_walkPointer.Y,rect.Position.Y,rect.End.Y-.5f));
        var goal=(Vector2I)PointerMapPoint(clamped).Floor();
        return (goal-(Vector2I)CurrentFeet.Floor()).Sign();
    }

    public override void _UnhandledInput(InputEvent input)
    {
        // Godot delivers a click to controls first. A press on a portrait, shop or inventory slot belongs to that control.
        if(input is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.WheelUp or MouseButton.WheelDown} wheel &&
            Page=="" && InWorld && !_world!.Is3D && ExplorationImage.GetGlobalRect().HasPoint(wheel.Position))
        {
            if(_world.Zoom2D(wheel.ButtonIndex==MouseButton.WheelUp ? .15f : -.15f))
                GetViewport().SetInputAsHandled();
            return;
        }
        if(input is InputEventMouseButton{Pressed:true} && Page=="" && ExplorationPointerInput(input,true))
            GetViewport().SetInputAsHandled();
    }

    bool ExplorationPointerInput(InputEvent input,bool afterGui)
    {
        if(input is InputEventMouseMotion motion && _followingPointer)
            _walkPointer=motion.Position;
        if(input is InputEventKey{Pressed:true,Echo:false} key && Page=="context" &&
            (key.Keycode==Key.Escape || key.Keycode is Key.W or Key.A or Key.S or Key.D or Key.Q or Key.E or
                Key.Up or Key.Down or Key.Left or Key.Right))
        {
            ClosePage();
            return true;
        }
        if(input is not InputEventMouseButton click) return false;
        if(click.ButtonIndex==MouseButton.Left && !click.Pressed) _followingPointer=false;
        if(!click.Pressed || Page is not ("" or "context") || click.ButtonIndex is not (MouseButton.Left or MouseButton.Right))
            return false;
        if(Page=="" && !afterGui) return false;
        var picture=ExplorationImage.GetGlobalRect();
        // Captured input is aimed at the camera centre. On ultrawide windows the world excludes the party rail.
        bool captured=FirstPerson && Input.MouseMode==Input.MouseModeEnum.Captured;
        Vector2 point=captured ? picture.GetCenter() : click.Position;
        if(_radialOpen) return false;
        if(!picture.HasPoint(point) || !captured && (_menuButton.IsVisibleInTree() && _menuButton.GetGlobalRect().HasPoint(point) || QuickBarHit(point) || PartyHudHit(point) || InstrumentHudHit(point)))
        {
            if(Page=="context") ClosePage();
            return false;
        }
        if(Page=="context")
        {
            if(click.ButtonIndex==MouseButton.Right) { ClosePage(); return true; }
            if(_overlay?.GetGlobalRect().HasPoint(point)==true) return false;
            ClosePage();
            if(FirstPerson) return true;
        }
        if(click.ButtonIndex==MouseButton.Right)
        {
            ShowContext(point,FirstPerson ? null : (Vector2I)PointerMapPoint(point).Floor());
            return true;
        }
        if(FirstPerson) { Interact(); return true; }
        _walkPointer=point;
        _followingPointer=true;
        return true;
    }

    internal void OpenFacingContext()
    {
        if(Page=="") ShowContext(ExplorationImage.GetGlobalRect().GetCenter(),null);
    }

    WorldActor? FacingResident()
    {
        var town=Town!;
        var forward=new Vector2(Mathf.Sin(town.Heading),-Mathf.Cos(town.Heading));
        var map=Journal.Events.Apply(WorldAtlas.Map(263));
        var residents=town.People.Residents.Where(r=>{
            var delta=r.Feet-town.Feet;
            return delta.LengthSquared()<=1.4f*1.4f &&
                (delta.LengthSquared()<.04f || forward.Dot(delta.Normalized())>=.55f) &&
                ClearRay(map,town.Feet,r.Feet);
        }).OrderBy(r=>town.Feet.DistanceSquaredTo(r.Feet));
        foreach(var resident in residents)
            if(map.ActiveActors.FirstOrDefault(a=>a.Slot==resident.Slot) is {} actor) return actor;
        return null;
    }

    static bool ClearRay(WorldMap map,Vector2 from,Vector2 to)
    {
        // Compare traversed grid cells, including short diagonal rays past a wall corner.
        var cell=(Vector2I)from.Floor();
        var end=(Vector2I)to.Floor();
        var ray=to-from;
        var step=ray.Sign();
        float deltaX=ray.X==0 ? float.PositiveInfinity : Math.Abs(1/ray.X);
        float deltaY=ray.Y==0 ? float.PositiveInfinity : Math.Abs(1/ray.Y);
        float edgeX=ray.X==0 ? float.PositiveInfinity : (cell.X+(step.X>0 ? 1:0)-from.X)/ray.X;
        float edgeY=ray.Y==0 ? float.PositiveInfinity : (cell.Y+(step.Y>0 ? 1:0)-from.Y)/ray.Y;
        bool Wall(Vector2I at)=>!map.Contains(at) || map.Kind[map.Index(at)] is 2 or 3;
        while(cell!=end)
        {
            if(Mathf.IsEqualApprox(edgeX,edgeY))
            {
                if(Wall(cell+new Vector2I((int)step.X,0)) && Wall(cell+new Vector2I(0,(int)step.Y))) return false;
                cell+=(Vector2I)step; edgeX+=deltaX; edgeY+=deltaY;
            }
            else if(edgeX<edgeY) { cell.X+=(int)step.X; edgeX+=deltaX; }
            else { cell.Y+=(int)step.Y; edgeY+=deltaY; }
            if(cell!=end && Wall(cell)) return false;
        }
        return true;
    }

    void TalkToActor(WorldActor actor)
    {
        if(!actor.Popup) { TalkTo(actor.Type=="PartyMember" ? -actor.ActorId : actor.ActorId); return; }
        var map=WorldAtlas.Map(MapId);
        if(WorldAtlas.Entry(map,actor.EventIndex,Journal.Events) is {} entry)
        {
            RunStory(new(map,actor.At(Journal.Party.TimeSlot),entry,Gesture.Mouth));
            return;
        }
        Journal.ObservePopupActor(map.Id,actor.Slot);
        ShowPage("map-text",Items.Title(map.Name),Journal.FormatText(map.GetText(actor.ActorId)),null,"Continue",ClosePage);
    }

    sealed record FieldAction(string Label,Action Apply,bool IsItemUse=false);
    void ShowContext(Vector2 point,Vector2I? pointed)
    {
        var actions=FieldActions(pointed);
        if(InWorld && _world!.TransportOption(pointed) is {} label)
            actions.Insert(0,new(label,()=>Notify(_world.ToggleTransport(pointed))));
        _followingPointer=false;
        _freeMouseHold=false;
        // Only this panel intercepts input. The surrounding world and the party portraits stay accessible.
        RemoveOverlay();
        Page="context";
        House.InputEnabled=false;
        UpdatePointer();
        ApplyFrameRateCap();
        const int row=32,pad=8;
        float maxLabelW=ThemeDB.FallbackFont.GetStringSize(GameText.T("Party menu"),fontSize:13).X;
        foreach(var option in actions)
            maxLabelW=MathF.Max(maxLabelW,ThemeDB.FallbackFont.GetStringSize(GameText.T(option.Label),fontSize:13).X);
        int width=Math.Clamp(Mathf.CeilToInt(maxLabelW)+44,174,290);
        int height=pad*2+(actions.Count+1)*row-2;
        var screen=GetViewportRect().Size;
        int x=(int)Math.Clamp(point.X+4,8,Math.Max(8,screen.X-width-6));
        int y=(int)Math.Clamp(point.Y+4,28,Math.Max(28,screen.Y-height-6));
        _veil=_overlay=StoneUi.Panel(this,x,y,width,height,inset:false,brass:true);
        _overlay.Name="ExplorationActions";
        _overlay.MouseFilter=MouseFilterEnum.Stop;
        int i=0;
        void Entry(string text,Action choose,bool accent=false)
        {
            var button=StoneUi.BarButton(_overlay,text,pad,pad+i*row,width-pad*2,row-3,()=>{ ClosePage(); choose(); },
                accent:accent,fontSize:13);
            button.Alignment=HorizontalAlignment.Left;
            i++;
        }
        foreach(var option in actions) Entry(option.Label,option.Apply,accent:i==0);
        Entry("Party menu",OpenExplorationMenu);
    }

    List<FieldAction> FieldActions(Vector2I? pointed)
    {
        var map=Journal.Events.Apply(WorldAtlas.Map(MapId));
        var feet=(Vector2I)CurrentFeet.Floor();
        var actions=new List<FieldAction>();
        void Speaker(int id,Action talk)
        {
            actions.Add(new("Talk",talk));
            if(_dialogue.LookAt(id) is {Length:>0} words)
                actions.Add(new("Look",()=>ShowPage("map-text",_dialogue.Name(id),words,_dialogue.Portrait(id,PortraitsRedrawn),"Continue",ClosePage)));
        }
        void Actor(WorldActor actor)
        {
            if(actor.Popup) actions.Add(new("Talk",()=>TalkToActor(actor)));
            else Speaker(actor.Type=="PartyMember" ? -actor.ActorId : actor.ActorId,()=>TalkToActor(actor));
        }
        if(InTown && FacingResident() is {} resident) { Actor(resident);return actions; }
        if(!pointed.HasValue && Below && !InTown)
        {
            if(Cellar.NearRiddle) { actions.Add(new("Talk",Riddle)); return actions; }
            if(Cellar.NearStairs) { actions.Add(new("Go upstairs",Cellar.Interact)); return actions; }
        }
        if(!pointed.HasValue && AtHouse && House.Prompt.Length>0)
        {
            var actor=map.ActiveActors.FirstOrDefault(a=>a.Type=="NPC" && House.SpeakerAt(a.At(Journal.Party.TimeSlot))!=null);
            if(actor!=null) { Actor(actor);return actions; }
        }
        Vector2I[] targets=pointed is {} hit ? [hit] : [feet+WorldAtlas.Neighbor(CurrentFacing),feet];
        Vector2I? checkedStoryCell=null;
        foreach(var cell in targets)
        {
            if(!map.Contains(cell)) continue;
            if(AtHouse && House.SpeakerAt(cell) is int houseId) { Speaker(houseId,()=>TalkTo(houseId));break; }
            if(InWorld)
            {
                var actor=map.ActiveActors.Where(a=>a.Type=="NPC" || a.Type=="PartyMember" &&
                    (a.Popup || !Journal.Party.Contains(a.ActorId))).FirstOrDefault(a=>{
                    var pos=a.At(Journal.Party.TimeSlot);
                    return InReach(pos) && (pos==cell || pointed.HasValue && !FirstPerson && !a.UseTileset && pos+Vector2I.Up==cell);
                });
                if(actor!=null) Actor(actor);
            }
            if(!InReach(cell)) continue;
            if(Journal.Spoils.At(map.Id,cell) is {} pile)
                actions.Add(new("Search spoils",()=>OpenBattleLoot(pile)));
            var first=ObjectContact(map,cell)??WorldAtlas.EventAt(map.Id,cell,Journal.Events);
            if(first!=null) { checkedStoryCell=cell; actions.AddRange(ContextStoryActions(map,cell,first)); }
            if(actions.Count>0) break;
        }
        // Surface underfoot UseItem events (e.g. Spannenberg sign + Netsrak's Staff on the standing square)
        // alongside facing Look/Chest/Riddlemouth actions without letting Space auto-trigger them.
        if(checkedStoryCell!=feet && map.Contains(feet))
        {
            var footFirst=ObjectContact(map,feet)??WorldAtlas.EventAt(map.Id,feet,Journal.Events);
            if(footFirst!=null)
            {
                foreach(var itemAction in ContextStoryActions(map,feet,footFirst,itemOnly:true))
                    if(!actions.Any(a=>a.Label==itemAction.Label)) actions.Add(itemAction);
            }
        }
        return actions;

        bool InReach(Vector2I cell)
        {
            if(!map.Contains(cell)) return false;
            var delta=(cell-feet).Abs();
            if(delta.X>1 || delta.Y>1) return false;
            if(FirstPerson) return ClearRay(map,CurrentFeet,(Vector2)cell+Vector2.One*.5f);
            if(delta.X==0 || delta.Y==0) return true;
            return map.Walk[map.Index(new(feet.X,cell.Y))]!=0 || map.Walk[map.Index(new(cell.X,feet.Y))]!=0;
        }
    }

    IEnumerable<FieldAction> ContextStoryActions(WorldMap map,Vector2I cell,WorldEvent first,bool itemOnly=false)
    {
        var choices=new List<(Gesture Gesture,int Item)>();
        if(!itemOnly)
        {
            choices.Add((Gesture.Look,0));
            choices.Add((Gesture.Touch,0));
            choices.Add((Gesture.Mouth,0));
            if(Journal.Party.Members.Any(Journal.Vitals.CanLevitate)) choices.Add((Gesture.Levitate,0));
        }
        foreach(int id in map.Events.Where(e=>e.ConditionType=="UseItem").Select(e=>e.ObjectIndex).Distinct())
            if(Journal.HasPartyItem(id)) choices.Add((Gesture.Item,id));
        foreach(var (gesture,item) in choices)
        {
            var trigger=gesture;
            bool matched=false,result=false;
            var e=first;
            for(int i=0;e!=null && i<=map.Events.Length;i++)
            {
                if(e.Type=="Condition" && e.ConditionType is not ("SayWord" or "EnterNumber"))
                {
                    result=StoryCondition(e,trigger,item,result,map,cell);
                    matched|=result && e.Value!=0 && e.ConditionType is "Eye" or "Hand" or "Mouth" or "UseItem" or "Levitating" or "MultiCursor";
                    var index=result ? e.Next : e.FalseEventIndex;
                    e=index is int n && (uint)n<map.Events.Length ? map.Events[n]:null;
                    if(result && e?.ConditionType is not ("Eye" or "Hand" or "Mouth")) trigger=Gesture.Always;
                    continue;
                }
                if (e.Type=="MapText" && !CanOpenMapText(map,e,trigger)) break;
                string? label=matched ? gesture switch {
                    Gesture.Look=>"Look",Gesture.Touch=>"Use",Gesture.Mouth=>"Talk",Gesture.Levitate=>"Levitate",
                    Gesture.Item=>GameText.F($"Use {Items.Get(item).Title}"),_=>null
                } : (e.Type,gesture) switch {
                    ("Riddlemouth",Gesture.Mouth)=>"Talk",("Chest",Gesture.Look)=>"Search",
                    ("Door",Gesture.Touch)=>"Open",("EnterPlace",Gesture.Touch)=>"Enter",
                    ("Decision",Gesture.Touch)=>"Use",("Condition",Gesture.Touch) when e.ConditionType=="EnterNumber"=>"Enter number",
                    ("Condition",Gesture.Mouth) when e.ConditionType=="SayWord"=>"Speak",
                    ("MapText",Gesture.Look)=>"Look",
                    ("Teleport",Gesture.Touch) when WorldAtlas.ExitAt(map.Id,cell,Journal,use:true)!=null ||
                        e.Transition is "WindGate" or "Outro"=>"Enter",_=>null
                };
                if(label!=null)
                {
                    var chosen=ReferenceEquals(first,e) && e.Type=="Teleport" ? Gesture.Move:gesture;
                    yield return new(label,()=>{
                        if(chosen==Gesture.Levitate && !Journal.Party.Members.Any(Journal.Vitals.TryLevitate)) return;
                        RunStory(new(map,cell,first,chosen,item));
                    },IsItemUse:gesture==Gesture.Item);
                }
                break;
            }
        }
    }
}
