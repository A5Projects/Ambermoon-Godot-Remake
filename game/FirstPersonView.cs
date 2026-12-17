using Godot;

internal enum PitchLimit { Free, Fixed, TwentyDegrees }

internal readonly record struct FirstPersonView(PitchLimit Pitch, int FovSteps)
{
    private static readonly float TwentyDegrees = Mathf.DegToRad(20f);

    internal float ClampPitch(float radians) => Pitch switch
    {
        PitchLimit.Fixed => 0,
        PitchLimit.TwentyDegrees => Mathf.Clamp(radians,-TwentyDegrees,TwentyDegrees),
        _ => Mathf.Clamp(radians,-.55f,.65f)
    };

    // Keep the map's authored projection at 100%, including its wall-height correction.
    internal float ApplyFov(Camera3D camera,float wallHeight)
    {
        float tangent = Mathf.Tan(.13f*Mathf.Pi) * 341f / wallHeight * (1f + .05f*FovSteps);
        camera.Fov = Mathf.RadToDeg(2*Mathf.Atan(tangent));
        return tangent;
    }
}
