using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;

internal sealed class TownProps
{
    private const float Units=512f, ReferenceHeight=341f;
    private const string Original="res://art/town/original/";
    private sealed record Art(int Id,string File,int Frames,float Width,float Height,int PixelHeight,bool Floor,bool Wave,bool Solid);
    private readonly Node3D _scenery = new() { Name="ScenerySprites" };
    private readonly List<(Sprite3D Sprite, Art Art)> _animated = new();
    private readonly TownBillboards _billboards = new();
    private readonly Dictionary<(Node3D Parent,int Stack),Node3D> _spriteLayers = new();
    private readonly List<(Sprite3D Sprite, Texture2D Native, Texture2D Twice, Texture2D Painted, float Width, float Height, int Frames)> _drawings = new();
    private readonly Dictionary<Vector2I,List<(Vector2 Center,float Radius)>> _obstacles = new();
    private int _animationTick = -1;
    public int ModelCount => 0;
    public int TreeCount => 0;

    internal void FreeNodes() { _scenery.Free(); }
    public void Build(Node3D world, JsonElement map,WorldMap? current=null)
    {
        world.AddChild(_scenery);
        float wallHeight=map.GetProperty("wallHeight").GetSingle()/Units;
        int mapWidth=map.GetProperty("width").GetInt32();
        var groups=map.GetProperty("objects").EnumerateArray().ToDictionary(o=>o.GetProperty("id").GetInt32());
        var art=map.GetProperty("textures").EnumerateArray().Select(t=>new Art(
            t.GetProperty("id").GetInt32(),t.GetProperty("texture").GetString()!,t.GetProperty("frames").GetInt32(),
            t.GetProperty("width").GetSingle(),t.GetProperty("height").GetSingle(),t.GetProperty("pixelHeight").GetInt32(),
            t.GetProperty("floor").GetBoolean(),t.GetProperty("wave").GetBoolean(),t.GetProperty("solid").GetBoolean()))
            .ToDictionary(t=>t.Id);
        int index=0;
        foreach (var cell in map.GetProperty("cells").EnumerateArray())
        {
            int x=index%mapWidth,z=index/mapWidth;
            index++;
            int group=cell.GetProperty("group").GetInt32();
            if (current!=null) group=current.Kind[index-1]==1 ? current.Element[index-1] : 0;
            if (group==0) continue;
            if (!groups.ContainsKey(group))
            {
                AddStoryGroup(current!,group,x,z,wallHeight);
                continue;
            }
            int subobject=0;
            foreach (var part in groups[group].GetProperty("parts").EnumerateArray())
            {
                var a=art[part.GetProperty("info").GetInt32()];
                float px=x+part.GetProperty("x").GetSingle()/Units, pz=z+1-part.GetProperty("y").GetSingle()/Units;
                float elevation=part.GetProperty("z").GetSingle();
                float height=a.Floor ? a.Height/Units : wallHeight*a.Height/ReferenceHeight;
                float width=a.Width/Units;
                float top=elevation + (elevation+a.PixelHeight<ReferenceHeight ? a.Height : a.PixelHeight);
                float y=a.Floor ? Mathf.Clamp(elevation,1,ReferenceHeight-1)*wallHeight/ReferenceHeight
                    : top*wallHeight/ReferenceHeight-height*.5f;
                var position=new Vector3(px,y,pz);
                var sprite = Sprite(_scenery,Original+a.File,a,position,width,height,subobject);
                _drawings.Add((sprite,sprite.Texture,ClassicPixels.Texture("town",a.File),
                    GD.Load<Texture2D>("res://art/town/scenery/"+a.File),width,height,Math.Max(1,a.Frames)));
                if (a.Solid)
                {
                    // A crown overhangs its narrow, solid trunk. Keep the same
                    // footprint in both modes so B or V can be pressed mid-step.
                    float radius=width*(a.Id switch { 1 or 2 => .105f, 3 or 4 => .14f,
                        17 => .30f, 18 => .45f, 14 => .23f, _ => .27f });
                    // Store every tile a walking body could intersect with this
                    // trunk. A forward/strafe sweep now tests its local tile.
                    float reach = radius + FirstPersonWalk.BodyRadius;
                    for (int tileZ = Mathf.FloorToInt(pz-reach); tileZ <= Mathf.FloorToInt(pz+reach); tileZ++)
                    for (int tileX = Mathf.FloorToInt(px-reach); tileX <= Mathf.FloorToInt(px+reach); tileX++)
                    {
                        var tile = new Vector2I(tileX,tileZ);
                        if (!_obstacles.TryGetValue(tile,out var local)) _obstacles.Add(tile,local=new());
                        local.Add((new(px,pz),radius));
                    }
                }
                subobject++;
            }
        }
    }

    // Some original scenery such as Grandfather's grave is introduced by an
    // event and has no instance in the bespoke town's initial object sheet.
    private void AddStoryGroup(WorldMap map,int group,int x,int z,float wallHeight)
    {
        var lab=WorldAtlas.Read<WorldLab>($"labs/{map.Labdata}-{map.Palette}.json");
        var parts=lab.Objects.Single(g=>g.Index==group).Parts;
        for (int i=0;i<parts.Length;i++)
        {
            var part=parts[i];
            var drawing=lab.ObjectDescriptions.Single(a=>a.Index==part.Description);
            if (drawing.Texture==null) continue;
            var a=new Art(drawing.Index,drawing.Texture,drawing.FrameCount,drawing.DisplayWidth,drawing.DisplayHeight,
                drawing.FrameHeight,drawing.IsFloorObject,drawing.WaveAnimation,(drawing.AllowedCollisionClasses&1)==0);
            float w=a.Width/Units,h=a.Floor?a.Height/Units:wallHeight*a.Height/ReferenceHeight;
            float top=part.Z+(part.Z+a.PixelHeight<ReferenceHeight?a.Height:a.PixelHeight);
            var position=new Vector3(x+part.X/Units,a.Floor?Mathf.Clamp(part.Z,1,340)/Units:top*wallHeight/ReferenceHeight-h*.5f,z+1-part.Y/Units);
            var native=WorldAtlas.Texture("Original/"+a.File,true);
            var twice=WorldAtlas.Texture("Classic2x/"+a.File,true);
            string painting="res://art/world/surfaces/"+(a.File.StartsWith("textures/") ? a.File[9..] : a.File);
            var painted=ResourceLoader.Exists(painting)
                ? GD.Load<Texture2D>(painting) : WorldAtlas.Texture("Redrawn/"+a.File,true);
            var sprite=Sprite(_scenery,"",a,position,w,h,i,native);
            _drawings.Add((sprite,native,twice,painted,w,h,Math.Max(1,a.Frames)));
            if (a.Solid)
            {
                var cell=new Vector2I(x,z);
                if (!_obstacles.TryGetValue(cell,out var local)) _obstacles[cell]=local=new();
                local.Add((new(position.X,position.Z),w*.27f));
            }
        }
    }

    private Sprite3D Sprite(Node3D parent,string path,Art art,Vector3 position,float width,float height,int subobject,Texture2D? packed=null)
    {
        var texture=packed??GD.Load<Texture2D>(path);
        var sprite=new Sprite3D {Shaded=true,
            Texture=texture,Hframes=art.Frames,PixelSize=1,Position=position,
            TextureFilter=BaseMaterial3D.TextureFilterEnum.NearestWithMipmapsAnisotropic,
            Billboard=art.Floor ? BaseMaterial3D.BillboardModeEnum.Disabled : BaseMaterial3D.BillboardModeEnum.FixedY,
            AlphaCut=SpriteBase3D.AlphaCutMode.Discard,
            CastShadow=GeometryInstance3D.ShadowCastingSetting.Off,
            Scale=new(width*art.Frames/texture.GetWidth(),height/texture.GetHeight(),1),
        };
        if (art.Floor) sprite.Rotation=new(-Mathf.Pi/2,0,0);
        if (!art.Floor)
        {
            // Upright sprites in the same composite layer use exactly the same
            // depth offset. Move their shared parent once when the camera turns.
            if (!_spriteLayers.TryGetValue((parent,subobject),out var layer))
            {
                layer = new Node3D { Name = $"Layer{subobject}" };
                parent.AddChild(layer);
                _spriteLayers.Add((parent,subobject),layer);
                _billboards.Add(layer,subobject);
            }
            layer.AddChild(sprite);
        }
        else parent.AddChild(sprite);
        if (art.Frames>1) _animated.Add((sprite,art));
        return sprite;
    }

    public void SetArtwork(Artwork artwork, bool _) => SetScenery(artwork);

    public void SetScenery(Artwork sceneryArtwork)
    {
        _scenery.Visible = true;
        foreach (var drawing in _drawings)
        {
            var texture = sceneryArtwork switch {
                Artwork.Redrawn => drawing.Painted, Artwork.Classic2x => drawing.Twice, _ => drawing.Native };
            drawing.Sprite.Texture = texture;
            drawing.Sprite.PixelSize = 1;
            drawing.Sprite.Scale = new Vector3(
                drawing.Width * drawing.Frames / texture.GetWidth(),
                drawing.Height / texture.GetHeight(),
                1);
        }
    }
    public void UpdateBillboards(Camera3D camera) => _billboards.Update(camera);
    public bool Blocks(Vector2 feet,float radius)
    {
        if (!_obstacles.TryGetValue(new(Mathf.FloorToInt(feet.X),Mathf.FloorToInt(feet.Y)),out var local)) return false;
        foreach (var obstacle in local)
            if (feet.DistanceSquaredTo(obstacle.Center)<(radius+obstacle.Radius)*(radius+obstacle.Radius)) return true;
        return false;
    }

    public void Animate(double elapsedSeconds)
    {
        int tick=(int)(elapsedSeconds*6);
        if (tick==_animationTick) return;
        _animationTick=tick;
        foreach (var (sprite,art) in _animated)
        {
            int cycle=art.Wave ? art.Frames*2-2 : art.Frames;
            int step=tick%cycle;
            sprite.Frame=step<art.Frames ? step : cycle-step;
        }
    }
}
