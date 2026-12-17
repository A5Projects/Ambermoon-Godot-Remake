using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

public partial class RouteCheck
{
    private async Task CheckPassages()
    {
        var g=_game;
        var state=g.Journal;
        var door=new Vector2I(9,25);
        var hint=(Control)g.FindChild("InteractionHint",false,false)!;
        bool Prompt(int map,Vector2I target,int destination) => hint.IsVisibleInTree() &&
            WorldAtlas.ExitAt(map,target,state,use:true)?.MapId==destination;
        Check(g.GoTo(263,new(10,25),3),"Face the guarded Spannenberg entrance");
        Check(WorldAtlas.ExitAt(263,door,state,use:true)==null,"Variable 32 guards the town entrance");
        await Tap(Key.Space);
        Check(g.MapId==263 && !Prompt(263,door,271),"Use keeps the locked Spannenberg gate closed");
        Check(g.Page=="map-story","Captain Torle's apprentice explains why the boatyard office is closed");
        await Tap(Key.Enter);
        Check(g.Page=="" && g.MapId==263,"After the explanation the party is back outside the office");
        state.SetVariable(32,true);
        await Until(()=>Prompt(263,door,271),"The open gate exposes its destination");
        await Tap(Key.Space);
        Check(g.MapId==271,"The prompted Spannenberg entrance follows the original false branch to map 271");
        state.SetVariable(32,false);
        var stairs=new Vector2I(22,2);
        Check(WorldAtlas.ExitAt(340,stairs,state)?.MapId==344,"Ferrin's open cellar stairs lead to Dor Kiredon");
        Check(g.GoTo(340,new(22,3),0),"Stand one pace before Ferrin's cellar stairs");
        await Until(()=>Prompt(340,stairs,344) && g.World!.InteractionTarget()?.Exit?.MapId==344,
            "The generic interior advertises the same resolved route");
        KeyState(Key.W,true);
        try { await Until(()=>g.MapId==344,"Walking onto the guarded stairs enters map 344"); }
        finally { KeyState(Key.W,false); }
        state.SetVariable(94,true);
        Check(WorldAtlas.ExitAt(340,stairs,state)?.MapId==359,"Variable 94 changes those stairs to their later destination");
        state.SetVariable(94,false);
    }
}
