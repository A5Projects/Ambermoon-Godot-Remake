using System;
using Godot;

internal static class FirstPersonWalk
{
    internal const float TurnSpeed = 2.2f;
    internal const float WalkSpeed = 2.4f;
    internal const float SprintMultiplier = 1.45f;
    internal const float BodyRadius = 72f / 512;

    internal static bool SprintToggled { get; set; }
    internal static bool IsSprinting => SprintToggled ^ Input.IsActionPressed("sprint");
    internal static float CurrentWalkSpeed => WalkSpeed * (IsSprinting ? SprintMultiplier : 1f);

    // Sample the arc at its midpoint. Integrating a simultaneous turn and stride
    // from the final angle biases the path to one side on slower displays.
    internal static float TravelHeading(float heading, float turnRadians) => heading + .5f * turnRadians;

    internal static bool InsideMap(Vector2 p, int width, int height) =>
        p.X >= BodyRadius && p.Y >= BodyRadius && p.X < width - BodyRadius && p.Y < height - BodyRadius;

    // Clip each axis independently so a diagonal stride slides along a wall.
    // Small substeps prevent crossing a jamb during a long render frame.
    internal static Vector2 Sweep(Vector2 from, float heading, Vector2 input, float distance,
        Func<Vector2, bool> clear, Func<Vector2, bool>? stopAt = null)
    {
        if (input.IsZeroApprox() || distance <= 0) return from;
        var forward = new Vector2(Mathf.Sin(heading), -Mathf.Cos(heading));
        var right = new Vector2(-forward.Y, forward.X);
        input = input.LimitLength();
        var motion = (right * input.X + forward * input.Y) * distance;
        int count = Math.Max(1, Mathf.CeilToInt(motion.Length() / .08f));
        var increment = motion / count;
        for (int i = 0; i < count; i++)
        {
            var x = from + new Vector2(increment.X, 0);
            if (clear(x)) from = x;
            var y = from + new Vector2(0, increment.Y);
            if (clear(y)) from = y;
            if (stopAt?.Invoke(from) == true) break;
        }
        return from;
    }
}
