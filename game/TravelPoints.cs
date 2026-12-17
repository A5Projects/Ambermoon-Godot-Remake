using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static Interface;

internal sealed record VisitedPoint(int Map,int X,int Y);

internal sealed class TravelPoints
{
    readonly HashSet<VisitedPoint> _visited=new();
    internal bool Contains(int map,WorldGoto p)=>_visited.Contains(new(map,p.X,p.Y));
    internal bool Discover(int map,WorldGoto p)=>_visited.Add(new(map,p.X,p.Y));
    internal VisitedPoint[] Capture()=>_visited.OrderBy(p=>p.Map).ThenBy(p=>p.Y).ThenBy(p=>p.X).ToArray();
    internal static bool Valid(VisitedPoint[]? points)=>points==null || points.Distinct().Count()==points.Length && points.All(p=>
        p!=null && WorldAtlas.Find(p.Map) is { Is3D:true } && WorldAtlas.Map(p.Map).GotoPoints.Any(g=>g.X==p.X && g.Y==p.Y));
    internal void Restore(VisitedPoint[]? points)
    {
        _visited.Clear();
        if (points!=null) _visited.UnionWith(points);
    }
}

public partial class Expedition
{
    void ObserveExploration(int map,Vector2I cell,bool reveal=true)
    {
        if (WorldAtlas.Find(map) is not { Is3D:true }) return;
        var original=WorldAtlas.Map(map);
        if(reveal) Journal.Automap.Reveal(Journal.Events.Apply(original),cell,JourneyLight.Read(Journal,SelectedMemberId));
        var point=original.GotoPoints.FirstOrDefault(p=>p.X==cell.X+1 && p.Y==cell.Y+1);
        if (point!=null && Journal.TravelPoints.Discover(map,point))
            Notify(GameText.F($"Travel point saved · {Items.Title(point.Name)}   {_preferences.Bindings.PrimaryLabel(BindAction.Automap)}"));
    }

    internal bool TryFastTravel(WorldGoto point,out string error)
    {
        error="";
        var origin=(Vector2I)CurrentFeet.Floor();
        if (origin==new Vector2I(point.X-1,point.Y-1)) { error=GameText.T("You are already here."); return false; }
        if (MonsterWatching) { error=GameText.T("A monster is watching the party."); return false; }
        var destination=new Vector2(point.X-.5f,point.Y-.5f);
        float direction=WorldAtlas.Direction(point.Direction)*Mathf.Pi/2;
        bool arrived=InTown ? Town!.RestorePose(destination,direction,0) :
            InWorld ? World!.RestorePose(destination,direction,0) : Cellar.RestorePose(destination,direction,Journal.StoneOpened);
        if (!arrived) { error=GameText.T("The destination is blocked."); return false; }
        int distance=Math.Abs(origin.X-point.X+1)+Math.Abs(origin.Y-point.Y+1);
        Journal.Party.Elapsed+=8*Mathf.RoundToInt(distance*.2f);
        ClosePage();
        Notify(Items.Title(point.Name));
        return true;
    }

    void OpenTravelPoints()
    {
        int id = MapId;
        var map = WorldAtlas.Map(id);
        var points = map.GotoPoints.Where(p => Journal.TravelPoints.Contains(id, p)).ToArray();
        var (stage, w, h, _) = BeginStoneOverlay(
            "travel-points",
            "Travel points",
            Items.Title(map.Name),
            activeRailId: SelectedMemberId,
            onResize: OpenTravelPoints);

        int pw = Math.Min(w - 28, 760), ph = Math.Min(h - 28, 490);
        var panel = StoneUi.Panel(stage, (w - pw) / 2, (h - ph) / 2, pw, ph, inset: false, brass: true);
        StoneUi.Heading(panel, "Travel points", 22, 16, pw - 44, 26, 14, StoneUi.Amber);
        StoneUi.Body(panel, Items.Title(map.Name), 22, 46, pw - 44, 22, 13, StoneUi.Muted, wrap: false, translate: false);
        StoneUi.Rule(panel, 22, 74, pw - 44);

        var list = Put(panel, new ItemList(), 22, 86, pw - 44, ph - 206);
        StoneUi.StyleItemList(list, 14);
        foreach (var point in points) list.AddItem(Items.Title(point.Name));
        if (points.Length > 0) list.Select(0);

        var detail = StoneUi.Body(panel, "Walk onto a marked location to remember it.", 22, ph - 108, pw - 44, 34, 13, StoneUi.Muted);
        bool At(WorldGoto p) => (Vector2I)CurrentFeet.Floor() == new Vector2I(p.X - 1, p.Y - 1);
        void Travel()
        {
            if (list.GetSelectedItems() is not [int i]) return;
            if (!TryFastTravel(points[i], out string error)) detail.Text = error;
        }
        var go = StoneUi.BarButton(panel, "Travel", pw - 182, ph - 58, 160, 40, Travel, accent: true);
        StoneUi.BarButton(panel, "Return   Esc", 22, ph - 58, 160, 40, ReturnFromMenuPage);
        void Select()
        {
            var selected = list.GetSelectedItems();
            go.Disabled = selected.Length == 0;
            if (selected.Length != 0)
            {
                var point = points[selected[0]];
                string direction = GameText.German ? GameText.T(point.Direction) : point.Direction.ToLowerInvariant();
                detail.Text = At(point) ? GameText.T("You are already here.") : GameText.F($"({point.X}, {point.Y})   ·   Facing {direction}");
                go.Disabled = At(point);
            }
        }
        list.ItemSelected += _ => Select();
        list.ItemActivated += _ => Travel();
        _primary = Travel;
        Select();
    }
}
