using System.Collections.Generic;
using Godot;

// The release projects upright sprites slightly in front of their map anchor.
// Each successive piece in a composite uses a smaller offset for depth sorting.
internal sealed class TownBillboards(float depthBias = 0)
{
    readonly List<(Node3D Layer, Vector3 Anchor, float Extrude)> _layers = new();
    Vector3 _lastDirection;

    public void Add(Node3D layer, int subobject)
    {
        _layers.Add((layer, layer.Position, depthBias + .05f * (8 - subobject) / 8));
    }

    public void Update(Camera3D camera)
    {
        if (_layers.Count == 0) return;
        // All of this set's parents share the town's basis, including its Y
        // correction. Resident nodes translate as they walk under that basis.
        var basis = _layers[0].Layer.GetParent<Node3D>().GlobalBasis;
        var direction = basis.Inverse() * camera.GlobalBasis.Z.Normalized();
        if (direction.IsEqualApprox(_lastDirection)) return;
        _lastDirection = direction;
        foreach (var (sprite, anchor, offset) in _layers)
            sprite.Position = anchor + direction * offset;
    }
}
