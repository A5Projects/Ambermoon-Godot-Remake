using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

public partial class RouteCheck
{
    private async Task CheckDoors()
    {
        var cellar = _game.Cellar;
        House.RestorePose(new Vector2I(2, 3), 3);
        KeyState(Key.A, true);
        try { await Until(() => _game.Below, "Descend the house stairs"); }
        finally { KeyState(Key.A, false); }
        await Frames(3);
        await AcknowledgeCellarArrival();

        var room = cellar.GetNode<Node3D>("Labyrinth");
        var doors = room.GetChildren().OfType<Node3D>().Where(n => n.Name.ToString().StartsWith("Door_")).ToArray();
        Check(doors.Length == 8 && !room.HasNode("Wall_3"), "Eight entry-free oak doors; no extra cell-face wall mesh");
        foreach (bool restored in new[] { false, true })
        {
            if (_game.RestoredArtwork != restored) await Tap(Key.B);
            foreach (var door in doors)
            {
                var leaf = door.GetNode<MeshInstance3D>("Leaf");
                Check(door.GetChildCount() == 2 && door.HasNode("Frame") && leaf.Mesh != null,
                    $"{door.Name} has a single leaf and a fixed frame");
                var center = new Vector2(door.Position.X, door.Position.Z);
                var normal = Mathf.Abs(door.Rotation.Y) > 1 ? Vector2.Right : Vector2.Down;
                foreach (float side in new[] { 1f, -1f })
                {
                    var direction = side * normal;
                    var lane = .12f * new Vector2(-direction.Y, direction.X);
                    var start = center - 1.28f * direction + lane;
                    Check(cellar.RestorePose(start, Mathf.Atan2(direction.X, -direction.Y), false) &&
                        Mathf.Abs(leaf.Rotation.Y) < .001f, "Approach a closed leaf from the adjacent room");
                    bool capture = restored && door.Name == "Door_12_9" && side == 1;
                    if (capture) await Capture("door-closed");
                    for (int step = 0; step < 64; ++step)
                    {
                        cellar.Step(Vector2.Down, 0, 1.0 / 60);
                        if (step == 8 && capture) await Capture("door-swing");
                        if (step is 25 or 38)
                            Check(Mathf.Abs(leaf.Rotation.Y) > 1.55f, "The same leaf stays clear on both sides of the threshold");
                        if (step == 19 && capture)
                        {
                            await Capture("door-open");
                            float angle = leaf.Rotation.Y;
                            ToggleArtwork();
                            Check(leaf.Rotation.Y == angle, "B retains the hinge angle in the open doorway");
                            ToggleArtwork();
                        }
                    }
                    Check(cellar.Feet.DistanceTo(center + 1.28f * direction + lane) < .003f && Mathf.Abs(leaf.Rotation.Y) < .001f,
                        "Reached the other room 0.12 tile off-centre and left one closed door behind");
                }
            }
        }

        var middle = new Vector2(12.5f, 9.5f);
        Check(cellar.RestorePose(middle + Vector2.Left * .8f + Vector2.Down * .33f, Mathf.Pi / 2, false),
            "Stand in line with a jamb");
        for (int i = 0; i < 36; ++i) cellar.Step(Vector2.Down, 0, 1.0 / 60);
        Check(cellar.Feet.X < middle.X, "Fixed jambs stop movement into the masonry beside the leaf");
        for (int i = 0; i < 10; ++i) cellar.Step(new Vector2(-1,1), 0, 1.0 / 60);
        for (int i = 0; i < 7; ++i) cellar.Step(Vector2.Down, 0, 1.0 / 60);
        Check(cellar.Feet.X > middle.X && cellar.Feet.X < middle.X + .5f,
            "Diagonal input slides off the jamb and through the opening");
        for (int i = 0; i < 24; ++i) cellar.Step(Vector2.Up, 0, 1.0 / 60);
        Check(cellar.Feet.X < middle.X - .45f && Mathf.IsEqualApprox(cellar.Heading, Mathf.Pi/2),
            "Walk backwards through the same still-open leaf");

        var saved = new Checkpoint(1,259,1,14,1,middle.X,middle.Y + .32f,Mathf.Pi / 2,true,true,true,true);
        Check(saved.Apply(_game) && cellar.Cell == new Vector2I(12,9) && cellar.RiddleSolved && _game.Journal.KnowsWine,
            "A pre-fix checkpoint in the old doorway loads inside the opening with quest progress");
        var resumed = cellar.Feet;
        KeyState(Key.W, true);
        try { await Until(() => cellar.Feet.X > resumed.X + .8f, "Walk out of the doorway after loading"); }
        finally { KeyState(Key.W, false); }
    }
}
