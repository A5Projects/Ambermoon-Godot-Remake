using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

// Spannenberg's active characters use three-cel, front-facing object sheets.
// The same Sprite3D owns both textures so camera angle, feet and phase survive B.
internal sealed class TownPeople
{
    const string Root = "res://art/town/";
    const double SlotSeconds = 8; // normal game clock, five in-game minutes
    const int HalfDay = 144;
    sealed record Drawing(Sprite3D Sprite, Texture2D Original, Texture2D Twice, Texture2D Painted, float Width, float Height);
    sealed record Actor(int Slot,string Name, bool Resident, int CollisionClass, Node3D Root, Drawing[] Layers, Vector2I[] Walk);
    readonly List<Actor> _actors = new();
    // Break exact depth ties with static scenery while keeping the actor behind
    // genuinely nearer objects. The release measures these offsets in 1/512 tiles.
    readonly TownBillboards _billboards = new(2f / 512);
    double _elapsed;
    public int Count => _actors.Count;
    public IReadOnlyList<(string Name, Vector2 Feet,int Slot)> Residents => _actors.Where(a => a.Resident && a.Root.Visible)
        .Select(a => (a.Name, new Vector2(a.Root.Position.X + .5f, a.Root.Position.Z + .5f),a.Slot)).ToArray();
    public Vector2? VisibleResidentFeet => Residents.Count > 0 ? Residents[0].Feet : null;
    internal void RefreshVisibility(WorldMap map)
    {
        foreach (var actor in _actors)
            actor.Root.Visible = !(map.Characters.FirstOrDefault(c => c.Slot == actor.Slot)?.Hidden ?? false);
    }
    public double Elapsed
    {
        get => _elapsed;
        set
        {
            if (!double.IsFinite(value) || value < 0) throw new ArgumentOutOfRangeException(nameof(value));
            _elapsed = value % (SlotSeconds * HalfDay * 2);
            PlaceActors();
        }
    }

    public TownPeople(Node3D world, JsonElement map, TownProps scenery)
    {
        var groups = map.GetProperty("objects").EnumerateArray().ToDictionary(v => v.GetProperty("id").GetInt32());
        var sheets = map.GetProperty("textures").EnumerateArray().ToDictionary(v => v.GetProperty("id").GetInt32());
        float wallHeight = map.GetProperty("wallHeight").GetSingle() / 512f;
        foreach (var person in map.GetProperty("people").EnumerateArray())
        {
            if (!person.GetProperty("active").GetBoolean() || person.GetProperty("type").GetString()=="Monster") continue;
            var origin = person.GetProperty("path")[0];
            var start = new Vector2I(origin[0].GetInt32(), origin[1].GetInt32());
            if (start.X < 0 || start.Y < 0) continue;
            var node = new Node3D { Name = $"Citizen_{person.GetProperty("slot").GetInt32()}" };
            world.AddChild(node);
            var layers = new List<Drawing>();
            foreach (var part in groups[person.GetProperty("group").GetInt32()].GetProperty("parts").EnumerateArray())
            {
                var art = sheets[part.GetProperty("info").GetInt32()];
                string filename = art.GetProperty("texture").GetString()!;
                float height = wallHeight * art.GetProperty("height").GetSingle() / 341f;
                var sprite = new Sprite3D {
                    Name = "Billboard", PixelSize = 1, Hframes = art.GetProperty("frames").GetInt32(),
                    Billboard = BaseMaterial3D.BillboardModeEnum.FixedY,
                    TextureFilter = BaseMaterial3D.TextureFilterEnum.NearestWithMipmapsAnisotropic,
                    AlphaCut = SpriteBase3D.AlphaCutMode.Discard, Shaded = true,
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                    Position = new(part.GetProperty("x").GetSingle()/512f, height/2 + part.GetProperty("z").GetSingle()*wallHeight/341f,
                                   1 - part.GetProperty("y").GetSingle()/512f)
                };
                node.AddChild(sprite);
                _billboards.Add(sprite, layers.Count);
                layers.Add(new Drawing(sprite, GD.Load<Texture2D>(Root+"original/"+filename),ClassicPixels.Texture("town",filename),
                    GD.Load<Texture2D>(Root+"people/"+filename), art.GetProperty("width").GetSingle()/512f, height));
            }
            var walk = new Vector2I[HalfDay + 1];
            walk[0] = start;
            _actors.Add(new Actor(1+person.GetProperty("slot").GetInt32(),person.GetProperty("name").GetString()!, person.GetProperty("type").GetString() == "NPC",
                person.GetProperty("collisionClass").GetInt32(), node, layers.ToArray(), walk));
        }
        BuildWalks(map,scenery);
        SetArtwork(Artwork.Redrawn);
        PlaceActors();
    }

    void BuildWalks(JsonElement map,TownProps scenery)
    {
        // All twelve character references on map 263 use random movement from one
        // recorded start. Seed a repeatable day for this visual study and its saves.
        var random = new Random(263);
        int width = map.GetProperty("width").GetInt32(), height = map.GetProperty("height").GetInt32();
        int[] pass = map.GetProperty("cells").EnumerateArray().Select(c => c.GetProperty("residentPass").GetInt32()).ToArray();
        Vector2I[] cardinal = [Vector2I.Up, Vector2I.Left, Vector2I.Down, Vector2I.Right];
        for (int step = 1; step <= HalfDay; step++)
        {
            var occupied = _actors.Select(a => a.Walk[step-1]).ToHashSet();
            foreach (var actor in _actors)
            {
                var previous = actor.Walk[step-1];
                var next = previous;
                var offset = random.Next(cardinal.Length);
                for (int i = 0; i < cardinal.Length; i++)
                {
                    var target = previous + cardinal[(offset + i) % cardinal.Length];
                    if (target.X < 0 || target.Y < 0 || target.X >= width || target.Y >= height) continue;
                    if ((pass[target.X + target.Y * width] & (1 << actor.CollisionClass)) == 0 || occupied.Contains(target)) continue;
                    // The town's map flags allow residents on the column tiles.
                    // Use the physical prop footprints along their actual walk.
                    var center = (Vector2)previous + Vector2.One * .5f;
                    var stepDirection = (Vector2)(target - previous);
                    if (Enumerable.Range(1,4).Any(i=>scenery.Blocks(center + stepDirection*(i*.25f), FirstPersonWalk.BodyRadius))) continue;
                    next = target;
                    break;
                }
                occupied.Add(next);
                actor.Walk[step] = next;
            }
        }
    }

    public void SetArtwork(Artwork artwork)
    {
        foreach (var actor in _actors)
        foreach (var layer in actor.Layers)
        {
            var texture = artwork switch { Artwork.Redrawn => layer.Painted, Artwork.Classic2x => layer.Twice, _ => layer.Original };
            layer.Sprite.Texture = texture;
            layer.Sprite.Scale = new Vector3(layer.Width * layer.Sprite.Hframes / texture.GetWidth(),
                layer.Height / texture.GetHeight(), 1);
        }
    }

    public void Advance(double delta)
    {
        double previous = _elapsed;
        _elapsed = (_elapsed + delta) % (SlotSeconds * HalfDay * 2);
        // The schedule holds for six seconds, then moves for two. Avoid touching
        // every citizen's transform and frame each render while everyone waits.
        if (previous <= _elapsed && (int)(previous/SlotSeconds) == (int)(_elapsed/SlotSeconds)
            && _elapsed % SlotSeconds < SlotSeconds-2) return;
        PlaceActors();
    }
    public void UpdateBillboards(Camera3D camera) => _billboards.Update(camera);
    void PlaceActors()
    {
        int tick = (int)(_elapsed / SlotSeconds);
        double phase = _elapsed % SlotSeconds;
        int Index(int slot) => HalfDay - Math.Abs(HalfDay - slot % (HalfDay * 2));
        foreach (var actor in _actors)
        {
            Vector2I from = actor.Walk[Index(tick)], to = actor.Walk[Index(tick+1)];
            // Hold the original tile, then walk to the next at one tile in two seconds.
            float t = (float)Math.Clamp((phase - (SlotSeconds-2)) / 2, 0, 1);
            Vector2 pos = ((Vector2)from).Lerp(to,t);
            actor.Root.Position = new(pos.X,0,pos.Y);
            foreach (var layer in actor.Layers)
            {
                var s = layer.Sprite;
                s.Frame = ResidentGait.Frame(s.Hframes, from==to ? 0 : t);
            }
        }
    }
}
