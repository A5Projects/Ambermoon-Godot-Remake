using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

internal partial class WorldLabyrinth : Node3D
{
    const float Height = 341f/512f;
    static readonly Vector2I[] Cardinal = [Vector2I.Up,Vector2I.Right,Vector2I.Down,Vector2I.Left];
    readonly WorldMap _map;
    readonly WorldLab _lab;
    readonly WorldPlace _place;
    readonly PartyRoster _party;
    readonly Func<Vector2I,bool>? _doorLocked;
    readonly Dictionary<Vector2I,CellarDoor> _cellarDoors=[];
    readonly List<(WorldActor Actor,Sprite3D Sprite,Vector3 Offset)> _actorImages=[];
    readonly HashSet<Sprite3D> _walkingCels=[];
    int _actorTimeSlot=-1;
    readonly Dictionary<int,WorldWall> _walls;
    readonly Dictionary<int,WorldDrawing> _drawings;
    readonly Dictionary<int,WorldGroup> _groups;
    readonly HashSet<Vector2I> _landingCells;
    readonly HashSet<Vector2I> _hollowServiceDoors=[];
    internal bool IsHollowServiceDoor(Vector2I cell)=>_hollowServiceDoors.Contains(cell);
    readonly List<(Sprite3D Sprite,WorldDrawing Drawing,float Width,float Height,int Phase)> _sprites=[];
    readonly List<(Vector2 Center,float Radius)> _obstacles=[];
    readonly Dictionary<(string Path,bool Cutout,bool Ceiling),SurfaceTool> _batches=[];
    readonly List<(ShaderMaterial Mat,string Path,bool Cutout,bool Ceiling)> _materials=[];
    readonly Dictionary<(Artwork Mode,string Path),Texture2D> _textures=[];
    readonly Camera3D _eye=new(){Current=true,Near=.04f,Far=76};
    readonly Node3D _roofs=new(){Name="TownRoofs"};
    readonly TownBillboards _billboards=new();
    readonly Dictionary<int,Node3D> _layers=[];
    readonly HashSet<Sprite3D> _flameSprites=[];
    readonly HashSet<Sprite3D> _lavaSprites=[];
    readonly HashSet<Sprite3D> _fakeLightDiscs=[];
    readonly Dictionary<Sprite3D,ShaderMaterial> _billboardMats=[];
    static Shader? _billboardLitShader;
    static Shader BillboardLitShader => _billboardLitShader ??= GD.Load<Shader>("res://art/world/billboard_lit.gdshader");
    static Shader? _labGroundShader;
    static Shader LabGroundShader => _labGroundShader ??= GD.Load<Shader>("res://art/world/lab_ground.gdshader");
    static Shader? _labWallShader;
    static Shader LabWallShader => _labWallShader ??= GD.Load<Shader>("res://art/world/lab_wall.gdshader");
    sealed record LabSurface(string DiffusePath,string NormalPath,Color Tint,float NormalDepth,float Roughness,Vector2 UvOffset);
    Godot.Environment _lighting=null!;
    SceneLighting _sceneLight=null!;
    internal void Light(JourneyLight state,double seconds)=>_sceneLight.Update(state,seconds);
    DirectionalLight3D? _sun, _skyFill;
    ShaderMaterial? _sky;
    double _clock;
    float _skyPitch=float.NaN, _skyHeading=float.NaN;
    int _tick=-1;
    bool Outdoor=>_place.Environment=="Outdoor";
    public WorldLabyrinth(WorldMap map,WorldPlace place,PartyRoster party,Func<Vector2I,bool>? doorLocked=null)
    {
        _map=map;
        _party=party;
        _place=place;
        _doorLocked=doorLocked;
        _lab=WorldAtlas.Read<WorldLab>($"labs/{map.Labdata}-{map.Palette}.json");
        _walls=_lab.Walls.ToDictionary(w=>w.Index);
        _drawings=_lab.ObjectDescriptions.ToDictionary(o=>o.Index);
        _groups=_lab.Objects.ToDictionary(g=>g.Index);
        _landingCells=_map.Landings.Select(l=>new Vector2I(l.X-1,l.Y-1)).ToHashSet();
    }

    public override void _Ready()
    {
        Name="Labyrinth";
        AddChild(_eye);
        AddChild(_roofs);
        Environment();
        Plane(false);
        if (!Outdoor) Plane(true);
        Dictionary<string,(ArrayMesh Frame,ArrayMesh Leaf)>? swingingDoors=null;
        for (int z=0;z<_map.Height;z++)
        for (int x=0;x<_map.Width;x++)
        {
            var cell=new Vector2I(x,z);
            int i=_map.Index(cell);
            if (_map.Kind[i]==1) AddGroup(cell,_map.Element[i],true);
            if (Wall(cell) is not {} wall || wall.Texture==null) continue;
            if (DetectHollowServiceDoor(cell,wall)) _hollowServiceDoors.Add(cell);
            // A passable internal door or transparent archway/web is one plane down the middle of the
            // opening. Rendering both opposite tile edges makes a double-face "airlock" gap.
            if ((wall.AutomapType is "DoorOpen" or "Door" || wall.Transparent) && (wall.AllowedCollisionClasses&1)!=0)
            {
                bool passNS=Passable(cell+Vector2I.Up) && Passable(cell+Vector2I.Down);
                bool passEW=Passable(cell+Vector2I.Left) && Passable(cell+Vector2I.Right);
                bool openNS=Open(cell+Vector2I.Up) && Open(cell+Vector2I.Down);
                bool openEW=Open(cell+Vector2I.Left) && Open(cell+Vector2I.Right);
                if (passNS || passEW || openNS || openEW)
                {
                    // Solid cutout walls (like Illien's hedges) are Open for face culling,
                    // so orient archways along the passable walkway axis first.
                    bool northSouth=passNS!=passEW ? passNS : openNS;
                    // Reuse Grandfather's Cellar's animated swinging oak door for matching brick cellar sets (lab 1 & lab 30).
                    if (wall.Texture is "textures/p06/lab01_wall103.png" or "textures/p06/lab01_wall121.png" or "textures/p06/lab30_wall103.png")
                    {
                        swingingDoors??=new();
                        if (!swingingDoors.TryGetValue(wall.Texture,out var parts))
                        {
                            var doorMat=new ShaderMaterial();
                            _materials.Add((doorMat,wall.Texture,false,false));
                            parts=swingingDoors[wall.Texture]=CellarDoor.BuildMeshes(Height,doorMat);
                        }
                        _cellarDoors[cell]=new CellarDoor(this,cell,!northSouth,parts.Frame,parts.Leaf);
                        continue;
                    }
                    var doorBatch=Batch(wall.Texture,wall.Transparent);
                    Face(doorBatch,cell,northSouth ? Vector2I.Up : Vector2I.Left,0);
                    continue;
                }
            }
            SurfaceTool? batch=null;
            foreach (var direction in Cardinal)
                if (Open(cell+direction)) Face(batch??=Batch(wall.Texture,wall.Transparent),cell,direction,.5f);
        }
        foreach (var actor in _map.ActiveActors)
        {
            int first=_sprites.Count;
            AddGroup(Vector2I.Zero,actor.GraphicIndex,false);
            for (int i=first;i<_sprites.Count;i++)
            {
                var (sprite,art,_,_,_) = _sprites[i];
                _actorImages.Add((actor,sprite,sprite.Position));
                // These three-cel humanoids have a neutral stance between footfalls.
                // Other figures can have authored idle animations of their own.
                if (actor.Type is "NPC" or "PartyMember" && art.FrameCount==3 && art.WaveAnimation)
                    _walkingCels.Add(sprite);
            }
        }
        PositionActors();
        if (Outdoor) BuildRoofs();
        foreach (var (key,batch) in _batches)
        {
            batch.GenerateTangents();
            var target=key.Path.StartsWith("res://") ? _roofs : this;
            bool isFloor=!key.Ceiling && (key.Path==_lab.FloorTexture || key.Path=="@floor");
            var cast=(key.Ceiling || isFloor) ? GeometryInstance3D.ShadowCastingSetting.Off
                : key.Cutout ? GeometryInstance3D.ShadowCastingSetting.On
                : GeometryInstance3D.ShadowCastingSetting.DoubleSided;
            target.AddChild(new MeshInstance3D {Mesh=batch.Commit(), CastShadow=cast});
            batch.Dispose();
        }
        _batches.Clear();
    }

    private void Environment()
    {
        _lighting = new Godot.Environment {
            BackgroundMode=Godot.Environment.BGMode.Color,
            BackgroundColor=WorldAtlas.Colour(_lab.CeilingColor,Colors.Black),
            AmbientLightSource=Godot.Environment.AmbientSource.Color,
            AmbientLightColor=Outdoor ? new Color("#dde5e4") : new Color("#e1cbb1"),
            AmbientLightEnergy=Outdoor ? .76f : .68f,
            ReflectedLightSource=Godot.Environment.ReflectionSource.Disabled,
            FogEnabled=true,FogMode=Godot.Environment.FogModeEnum.Depth,
            FogDepthBegin=Outdoor ? 16:3.5f,FogDepthEnd=Outdoor ? 84:20,FogDensity=Outdoor ? .52f:.75f,
            FogLightColor=Outdoor ? new Color("#b5c2ba") : new Color("#121012"),FogSkyAffect=0
        };
        if (Outdoor)
        {
            _sky=new ShaderMaterial{Shader=GD.Load<Shader>("res://art/world/horizon.gdshader")};
            int world=_place.World switch {"ForestMoon"=>1,"Morag"=>2,_=>0};
            _sky.SetShaderParameter("ridge",WorldAtlas.Texture($"textures/p{_map.Palette:00}/horizon{world}.png",false));
            _sky.SetShaderParameter("ridge_painted",GD.Load<Texture2D>($"res://art/world/sky/horizon{world}_hd.png"));
            _sky.SetShaderParameter("panorama",GD.Load<Texture2D>("res://art/town/redrawn/summer-sky.png"));
            _sky.SetShaderParameter("bands",WorldAtlas.Texture($"sky/{_map.Id}.png",false));
            _sky.SetShaderParameter("ground_color",WorldAtlas.Colour(_lab.FloorColor,new Color("#6e6b58")));
            _lighting.BackgroundMode=Godot.Environment.BGMode.Sky;
            _lighting.Sky=new Sky{SkyMaterial=_sky};
            _skyFill=new DirectionalLight3D {
                Name="SkyFill", RotationDegrees=new(-32,146,0),
                LightColor=new Color("#cfe2ff"), LightEnergy=.26f, ShadowEnabled=false
            };
            AddChild(_skyFill);
        }
        _sun=new DirectionalLight3D {
            RotationDegrees=new(-48,-34,0),LightEnergy=Outdoor ? .90f : 0f,
            LightColor=new Color("#fff4df"),ShadowEnabled=Outdoor,
            DirectionalShadowMaxDistance=58,DirectionalShadowBlendSplits=true,
            DirectionalShadowSplit1=.08f,DirectionalShadowSplit2=.22f,DirectionalShadowSplit3=.48f,
            ShadowBias=.025f,ShadowNormalBias=.45f,ShadowBlur=1.5f
        };
        AddChild(_sun);
        _eye.Environment=_lighting;
        _sceneLight=new SceneLighting(_eye,_lighting,_sun,_place.Environment,painted:true,mapName:_place.EnglishName,skyFill:_skyFill,mapId:_map.Id);
    }

    bool DetectHollowServiceDoor(Vector2I p,WorldWall wall)
    {
        if (wall.Transparent || (wall.AllowedCollisionClasses&1)==0) return false;
        int entry=_map.Event[_map.Index(p)];
        if (entry<=0) return false;
        // Hollow-shell exterior doors have walkable street/floor on one side and map border '#'
        // (hollow building interior void) on the opposite side — never an open walkthrough room.
        bool Border(Vector2I q)=>!_map.Contains(q) || _map.Kind[_map.Index(q)]==3;
        bool Street(Vector2I q)=>_map.Contains(q) && _map.Kind[_map.Index(q)] is 0 or 1;
        bool backedByVoid=(Street(p+Vector2I.Up) && Border(p+Vector2I.Down))
            || (Street(p+Vector2I.Down) && Border(p+Vector2I.Up))
            || (Street(p+Vector2I.Left) && Border(p+Vector2I.Right))
            || (Street(p+Vector2I.Right) && Border(p+Vector2I.Left));
        if (!backedByVoid) return false;
        var mapEntry=_map.EventEntries.FirstOrDefault(e=>e.Index==entry);
        if (mapEntry==null || (uint)mapEntry.EventIndex>=_map.Events.Length) return false;
        var seen=new HashSet<int>();
        var queue=new Queue<int>();
        queue.Enqueue(mapEntry.EventIndex);
        while (queue.Count>0)
        {
            int ei=queue.Dequeue();
            if (!seen.Add(ei) || (uint)ei>=_map.Events.Length) continue;
            var ev=_map.Events[ei];
            if (ev.Type is "EnterPlace" or "Condition") return true;
            if (ev.Next is int n) queue.Enqueue(n);
            if (ev.FalseEventIndex is int f) queue.Enqueue(f);
        }
        return false;
    }

    WorldWall? Wall(Vector2I p)=>_map.Contains(p) && _map.Kind[_map.Index(p)]==2 ?
        _walls.GetValueOrDefault(_map.Element[_map.Index(p)]) : null;
    bool Passable(Vector2I p)=>_map.Contains(p) && _map.Kind[_map.Index(p)]!=3 && (Wall(p) is not {} w || (w.AllowedCollisionClasses&1)!=0);
    bool Open(Vector2I p)=>_map.Contains(p) && _map.Kind[_map.Index(p)]!=3 && (Wall(p) is not {} w || w.Transparent || (w.AllowedCollisionClasses&1)!=0);
    public bool CanStand(Vector2 feet)
    {
        const float radius=FirstPersonWalk.BodyRadius;
        if (feet.X<radius || feet.Y<radius || feet.X>=_map.Width-radius || feet.Y>=_map.Height-radius) return false;
        for (int z=Mathf.FloorToInt(feet.Y-radius);z<=Mathf.FloorToInt(feet.Y+radius);z++)
        for (int x=Mathf.FloorToInt(feet.X-radius);x<=Mathf.FloorToInt(feet.X+radius);x++)
        {
            var p=new Vector2I(x,z);
            if (_cellarDoors.TryGetValue(p,out var door) && door.HitsJamb(feet,radius)) return false;
            bool solid=_map.Kind[_map.Index(p)]==3 || _hollowServiceDoors.Contains(p) || (Wall(p) is {} w && (w.AllowedCollisionClasses&1)==0);
            if (!solid) continue;
            if (feet.DistanceSquaredTo(feet.Clamp(p,(Vector2)(p+Vector2I.One)))<radius*radius) return false;
        }
        foreach (var (center,r) in _obstacles)
            if (feet.DistanceSquaredTo(center)<(radius+r)*(radius+r)) return false;
        return true;
    }
    internal Vector2 FitDoorPose(Vector2 feet) =>
        _cellarDoors.TryGetValue((Vector2I)feet.Floor(),out var door)
            ? door.FitSavedPose(feet,FirstPersonWalk.BodyRadius)
            : feet;
    SurfaceTool Batch(string path,bool cutout=false,bool ceiling=false)
    {
        var key=(path,cutout,ceiling);
        if (_batches.TryGetValue(key,out var batch)) return batch;
        var mat=new ShaderMaterial();
        _materials.Add((mat,path,cutout,ceiling));
        batch=new SurfaceTool(); batch.Begin(Mesh.PrimitiveType.Triangles); batch.SetMaterial(mat);
        return _batches[key]=batch;
    }
    static void Vertex(SurfaceTool t,Vector3 a,Vector2 uv,Vector3 normal,float ao=1f)
    {
        t.SetColor(new Color(ao,ao,ao,1f)); t.SetNormal(normal); t.SetUV(uv); t.AddVertex(a);
    }
    static void Quad(SurfaceTool t,Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 normal,Vector2 max,float aoTop=1f,float aoBot=1f)
        => QuadUv(t,a,b,c,d,normal,Vector2.Zero,max,aoTop,aoBot);
    static void QuadUv(SurfaceTool t,Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 normal,Vector2 min,Vector2 max,float aoTop=1f,float aoBot=1f)
    {
        bool flip=(b-a).Cross(c-a).Dot(normal)>0;
        if (flip)
        {
            Vertex(t,a,min,normal,aoTop); Vertex(t,c,max,normal,aoBot); Vertex(t,b,new(max.X,min.Y),normal,aoTop);
            Vertex(t,a,min,normal,aoTop); Vertex(t,d,new(min.X,max.Y),normal,aoBot); Vertex(t,c,max,normal,aoBot);
        }
        else
        {
            Vertex(t,a,min,normal,aoTop); Vertex(t,b,new(max.X,min.Y),normal,aoTop); Vertex(t,c,max,normal,aoBot);
            Vertex(t,a,min,normal,aoTop); Vertex(t,c,max,normal,aoBot); Vertex(t,d,new(min.X,max.Y),normal,aoBot);
        }
    }
    void Face(SurfaceTool t,Vector2I p,Vector2I d,float offset)
    {
        var n=new Vector3(d.X,0,d.Y);
        var mid=new Vector3(p.X+.5f,0,p.Y+.5f)+n*offset;
        var side=Vector3.Up.Cross(n)*.5f;
        Quad(t,mid-side+Vector3.Up*Height,mid+side+Vector3.Up*Height,mid+side,mid-side,n,Vector2.One,
            aoTop:Outdoor ? 1.0f : 0.93f, aoBot:0.83f);
    }
    void Plane(bool ceiling)
    {
        float y=ceiling ? Height:0;
        // Extend outdoor town ground beyond the map borders (matching Ambermoon.net's
        // extended ground plane) so open town gates (Burnville, Newlake, Gemstone Ruins,
        // Illien) look out onto continuous road/countryside running to the horizon instead
        // of dropping off a cliff right outside the archway.
        float skirt=!ceiling && Outdoor ? 84f : 0f;
        string? path=ceiling ? _lab.CeilingTexture : _lab.FloorTexture;
        var t=Batch(path ?? (ceiling ? "@ceiling" : "@floor"),false,ceiling);
        QuadUv(t,new(-skirt,y,-skirt),new(_map.Width+skirt,y,-skirt),new(_map.Width+skirt,y,_map.Height+skirt),new(-skirt,y,_map.Height+skirt),
            ceiling ? Vector3.Down:Vector3.Up,new(-skirt,-skirt),new(_map.Width+skirt,_map.Height+skirt));
    }
    void AddGroup(Vector2I p,int index,bool solid)
    {
        if (!_groups.TryGetValue(index,out var group)) return;
        int ordinal=0, floorLayer=0, ceilLayer=0;
        float tileParity=((p.X&1)*2+(p.Y&1))*0.00014f;
        Vector3 flameSum=Vector3.Zero;
        FlameSpec? primaryFlame=null;
        int flameCount=0;
        foreach (var part in group.Parts)
        {
            if (!_drawings.TryGetValue(part.Description,out var d) || d.Texture==null || d.DisplayWidth==0 || d.DisplayHeight==0) continue;
            float w=d.DisplayWidth/512f,h=d.DisplayHeight/512f;
            float x=p.X+part.X/512f,z=p.Y+1-part.Y/512f;
            float top=part.Z+(part.Z+d.FrameHeight<341 ? d.DisplayHeight : d.FrameHeight);
            var flameSpec=solid ? SceneLighting.GetFlameSpec(d.Texture) : null;
            bool isFlame=flameSpec.HasValue;
            if(flameSpec is {} spec)
            {
                float lx=p.X+Mathf.Clamp(part.X/512f,0.06f,0.94f);
                float lz=p.Y+Mathf.Clamp(1f-part.Y/512f,0.06f,0.94f);
                float ly=d.IsFloorObject
                    ? (part.Z>=170 ? Height-0.09f : Mathf.Clamp(part.Z/512f+0.14f,0.12f,Height-0.09f))
                    : Mathf.Clamp(top/512f-0.04f,0.10f,Height-0.07f);
                flameSum+=new Vector3(lx,ly,lz);
                flameCount++;
                if (primaryFlame==null || spec.Energy>primaryFlame.Value.Energy)
                    primaryFlame=spec;
            }
            float yPos;
            if (d.IsFloorObject)
            {
                float baseY=Mathf.Clamp(part.Z,1,340)/512f;
                // Micro-stagger coplanar floor/ceiling decals within a tile and across neighboring tiles
                // so overlapping lava pools and puddles never Z-fight.
                yPos=part.Z>=170
                    ? MathF.Max(0.01f, baseY - ceilLayer++*0.00032f - tileParity)
                    : MathF.Min(Height-0.01f, baseY + floorLayer++*0.00032f + tileParity);
            }
            else yPos=top/512f-h*.5f;
            var sprite=new Sprite3D {Shaded=!isFlame,PixelSize=1,Position=new(x,yPos,z),
                Vframes=Math.Max(1,d.FrameCount),TextureFilter=BaseMaterial3D.TextureFilterEnum.NearestWithMipmapsAnisotropic,
                Billboard=d.IsFloorObject ? BaseMaterial3D.BillboardModeEnum.Disabled : BaseMaterial3D.BillboardModeEnum.FixedY,
                AlphaCut=SpriteBase3D.AlphaCutMode.Discard,
                CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};
            if(isFlame)
            {
                if (flameSpec!.Value.RedrawnOnly) _lavaSprites.Add(sprite);
                else _flameSprites.Add(sprite);
            }
            else if (d.IsFloorObject && System.IO.Path.GetFileName(d.Texture)=="object201.png")
            {
                _fakeLightDiscs.Add(sprite);
            }
            else if (!d.IsFloorObject)
            {
                var bmat=new ShaderMaterial{Shader=BillboardLitShader};
                sprite.MaterialOverride=bmat;
                _billboardMats[sprite]=bmat;
            }
            if (d.IsFloorObject) sprite.Rotation=new(-Mathf.Pi/2,0,0);
            if (d.IsFloorObject) AddChild(sprite);
            else
            {
                if (!_layers.TryGetValue(ordinal,out var layer))
                {
                    _layers[ordinal]=layer=new Node3D();
                    AddChild(layer);
                    _billboards.Add(layer,ordinal);
                }
                layer.AddChild(sprite);
                ordinal++;
            }
            _sprites.Add((sprite,d,w,h,p.X*3+p.Y));
            if (solid && !d.IsFloorObject && (d.AllowedCollisionClasses&1)==0 && w>.16f && !_landingCells.Contains(p))
                _obstacles.Add((new(x,z),Math.Clamp(w*.22f,.04f,.42f)));
        }
        if (flameCount>0 && primaryFlame is {} merged)
        {
            float energyMul=merged.MinSpacing>0f ? 1f : MathF.Min(1.42f,1f+0.15f*(flameCount-1));
            float rangeMul=merged.MinSpacing>0f ? 1f : MathF.Min(1.20f,1f+0.07f*(flameCount-1));
            var combined=merged with { Energy=merged.Energy*energyMul, Range=merged.Range*rangeMul };
            _sceneLight.AddFire(this,flameSum/flameCount,combined);
        }
    }
    Texture2D Texture(Artwork mode,string path)
    {
        if (path.StartsWith("res://")) return GD.Load<Texture2D>(path);
        var key=(mode,path);
        if (_textures.TryGetValue(key,out var texture)) return texture;
        if (path.StartsWith('@'))
        {
            using var img=Image.CreateEmpty(1,1,false,Image.Format.Rgba8);
            img.Fill(WorldAtlas.Colour(path=="@ceiling" ? _lab.CeilingColor : _lab.FloorColor,Colors.Black));
            texture=ImageTexture.CreateFromImage(img);
        }
        else
        {
            string painting="res://art/world/surfaces/"+(path.StartsWith("textures/") ? path[9..] : path);
            texture=mode==Artwork.Redrawn && ResourceLoader.Exists(painting)
                ? GD.Load<Texture2D>(painting) : WorldAtlas.Texture(mode+"/"+path,true);
        }
        return _textures[key]=texture;
    }
    LabSurface? ResolveLabSurface(bool ceiling)
    {
        // Keep outdoor towns on ground.gdshader and preserve lab 1's timber-beam ceiling.
        if (Outdoor || (_map.Labdata==1 && ceiling)) return null;

        string? floorKey=_lab.FloorTexture switch {
            "textures/p04/floor016.png" => "p04/floor016",
            "textures/p06/floor001.png" => "p06/floor001",
            "textures/p06/floor005.png" => "p06/floor005",
            "textures/p06/floor006.png" => "p06/floor006",
            "textures/p06/floor014.png" => "p06/floor014",
            "textures/p06/floor016.png" => "p06/floor016",
            "textures/p11/floor004.png" => "p11/floor004",
            "textures/p11/floor012.png" => "p11/floor012",
            "textures/p12/floor012.png" or "textures/p20/floor012.png" or "textures/p51/floor012.png" => "p12/floor012",
            "textures/p15/floor003.png" => "p15/floor003",
            _ => null
        };
        if (floorKey==null) return null;

        // Apply Lab 512x512 HD floors & ceilings to all Palaces/Castles/Temples, Crypts, Ruins/Antique Vaults, and Caves/Tunnels/Mines.
        bool targetLab=_map.Labdata is
            1 or 4 or 9 or 10 or 12 or 19 or 40
            or 2 or 6 or 26 or 14 or 15 or 17 or 29 or 36 or 37 or 41
            or 7
            or 5 or 30 or 32 or 35;
        if (!targetLab) return null;

        bool darkMood=SceneLighting.IsDarkMap(_place.Environment,_place.EnglishName,_map.Id);
        if (!ceiling)
        {
            return new(
                $"res://art/world/lab_floors/{floorKey}.png",
                $"res://art/world/lab_floors/{floorKey}_n.png",
                Colors.White,
                0.78f,
                0.84f,
                Vector2.Zero
            );
        }

        string ceilKey=_map.Labdata==7 ? "p06/floor007" : floorKey;
        bool caveRock=_map.Labdata is 2 or 6 or 26 or 14 or 15 or 17 or 29 or 37 or 41;
        Color ceilTint=_map.Labdata==7
            ? new Color(0.68f,0.70f,0.66f)
            : darkMood
                ? new Color(0.66f,0.63f,0.60f)
                : new Color(0.84f,0.81f,0.76f);

        return new(
            $"res://art/world/lab_floors/{ceilKey}.png",
            $"res://art/world/lab_floors/{ceilKey}_n.png",
            ceilTint,
            caveRock ? 0.72f : 0.84f,
            caveRock ? 0.90f : 0.87f,
            new Vector2(0.5f,0.5f)
        );
    }

    public void SetArtwork(Artwork mode) => SetArtwork(mode, mode);

    public void SetArtwork(Artwork mode, Artwork sceneryMode)
    {
        bool drawn=mode==Artwork.Redrawn;
        bool drawnScenery=sceneryMode==Artwork.Redrawn;
        var shader=GD.Load<Shader>(drawn ? "res://art/town/daylight.gdshader" : "res://assets/cellar/pixel_surface.gdshader");
        foreach (var (mat,path,cutout,ceiling) in _materials)
        {
            bool ground=ceiling || path==_lab.FloorTexture || path=="@floor";
            var labSurf=drawn && ground ? ResolveLabSurface(ceiling) : null;
            if (labSurf is {} ls && ResourceLoader.Exists(ls.DiffusePath))
            {
                mat.Shader=LabGroundShader;
                mat.SetShaderParameter("artwork",GD.Load<Texture2D>(ls.DiffusePath));
                bool hasNorm=ResourceLoader.Exists(ls.NormalPath);
                mat.SetShaderParameter("has_normal_map",hasNorm);
                if (hasNorm) mat.SetShaderParameter("normal_tex",GD.Load<Texture2D>(ls.NormalPath));
                mat.SetShaderParameter("tiling",new Vector2(1f,-1f));
                mat.SetShaderParameter("uv_offset",ls.UvOffset);
                mat.SetShaderParameter("tint",ls.Tint);
                mat.SetShaderParameter("normal_depth",ls.NormalDepth);
                mat.SetShaderParameter("roughness",ls.Roughness);
                mat.SetShaderParameter("specular",0.34f);
                continue;
            }
            if (drawn && !ground && !path.StartsWith("res://") && !path.StartsWith('@'))
            {
                string rel=path.StartsWith("textures/") ? path[9..] : path;
                string hdWall="res://art/world/lab_walls/"+rel;
                if (ResourceLoader.Exists(hdWall))
                {
                    mat.Shader=LabWallShader;
                    mat.SetShaderParameter("artwork",GD.Load<Texture2D>(hdWall));
                    string hdNorm=hdWall[..^4]+"_n.png";
                    bool hasNorm=ResourceLoader.Exists(hdNorm);
                    mat.SetShaderParameter("has_normal_map",hasNorm);
                    if (hasNorm) mat.SetShaderParameter("normal_tex",GD.Load<Texture2D>(hdNorm));
                    mat.SetShaderParameter("cutout",cutout);
                    mat.SetShaderParameter("normal_depth",0.72f);
                    mat.SetShaderParameter("roughness",0.84f);
                    mat.SetShaderParameter("specular",0.30f);
                    continue;
                }
            }
            mat.Shader=drawn && ground ? GD.Load<Shader>("res://art/world/ground.gdshader") : shader;
            mat.SetShaderParameter("cutout",cutout);
            mat.SetShaderParameter("artwork",Texture(mode,path));
            if (ground)
            {
                mat.SetShaderParameter("tint",Colors.White);
                mat.SetShaderParameter("enhanced_lighting",drawn);
                // Native art repeats once per map tile. The new floor studies
                // contain a two-tile field; the town paving and ceiling joists
                // were painted for four, and the original port's flags for one.
                float span=!drawn ? 1 : path switch {
                    "textures/p05/floor010.png"=>4,
                    "textures/p06/floor016.png" or "textures/p05/floor009.png"=>1,
                    "release/ceiling-1-6.png" or "release/ceiling-4-6.png" or
                    "release/ceiling-9-6.png" or "release/ceiling-33-6.png"=>4,
                    _=>2
                };
                mat.SetShaderParameter("tiling",new Vector2(1/span,-1/span));
            }
        }
        foreach (var (sprite,art,w,h,_) in _sprites)
        {
            var tex=Texture(sceneryMode,art.Texture!);
            sprite.Texture=tex;
            sprite.Scale=new(w/tex.GetWidth(),h*sprite.Vframes/tex.GetHeight(),1);
            if (_billboardMats.TryGetValue(sprite,out var bmat))
            {
                bmat.SetShaderParameter("tex",tex);
                sprite.MaterialOverride=(drawn || drawnScenery) ? bmat : null;
            }
            if (_flameSprites.Contains(sprite))
                sprite.Modulate=drawnScenery ? (art.IsFloorObject ? new Color(1.10f,1.00f,0.92f) : new Color(1.22f,1.14f,1.06f)) : Colors.White;
            if (_lavaSprites.Contains(sprite))
            {
                sprite.Shaded=!drawnScenery;
                sprite.Modulate=drawnScenery ? new Color(1.10f,1.00f,0.92f) : Colors.White;
            }
            if (_fakeLightDiscs.Contains(sprite))
            {
                sprite.AlphaCut=drawnScenery ? SpriteBase3D.AlphaCutMode.Disabled : SpriteBase3D.AlphaCutMode.Discard;
                sprite.Shaded=!drawnScenery;
                sprite.Modulate=drawnScenery ? new Color(0.75f,0.44f,0.22f,0.22f) : Colors.White;
            }
        }
        _roofs.Visible=drawn;
        _sun!.Visible=Outdoor;
        _sky?.SetShaderParameter("painted",drawn);
        _sceneLight.SetPainted(drawn);
    }
    internal void WarmComparison(Artwork other)
    {
        foreach (var path in _materials.Select(m=>m.Path).Concat(_sprites.Select(s=>s.Drawing.Texture!)).Distinct())
            Texture(other,path);
    }
    public void MakeCurrent()=>_eye.MakeCurrent();
    internal void SetViewSettings(FirstPersonView settings)
    {
        float tangent=settings.ApplyFov(_eye,_lab.WallHeight);
        _sky?.SetShaderParameter("fov_tan",tangent);
    }

    public void Camera(Vector2 feet,float heading,float pitch)
    {
        _eye.Position=new(feet.X,.46f*341/512*341/_lab.WallHeight,feet.Y);
        _eye.Rotation=new(pitch,-heading,0);
        if (_sky!=null && (!Mathf.IsEqualApprox(pitch,_skyPitch) || !Mathf.IsEqualApprox(heading,_skyHeading)))
        {
            _skyPitch=pitch;
            _skyHeading=heading;
            var forward=new Vector3(Mathf.Sin(heading),0,-Mathf.Cos(heading));
            _sky.SetShaderParameter("camera_axis",forward*Mathf.Cos(pitch)+Vector3.Up*Mathf.Sin(pitch));
            _sky.SetShaderParameter("camera_up",Vector3.Up*Mathf.Cos(pitch)-forward*Mathf.Sin(pitch));
            _sky.SetShaderParameter("pitch_tan",Mathf.Tan(pitch));
        }
        foreach (var (cell,door) in _cellarDoors)
            door.Approach(_doorLocked?.Invoke(cell)==true ? new Vector2(9999f,9999f) : feet);
        _billboards.Update(_eye);
    }
    public void Animate(double delta)
    {
        if (_walkingCels.Count!=0 || _actorTimeSlot!=_party.TimeSlot) PositionActors();
        _clock+=delta;
        int tick=(int)(_clock*60/Math.Max(1,_map.Ticks));
        if (tick==_tick) return;
        _tick=tick;
        foreach (var (sprite,d,_,_,phase) in _sprites)
        {
            int n=sprite.Vframes;
            if (n<2 || _walkingCels.Contains(sprite)) continue;
            int f=(_tick+phase)%(d.WaveAnimation ? 2*(n-1):n);
            sprite.Frame=f<n ? f:2*(n-1)-f;
        }
    }
    internal void PositionActors()
    {
        _actorTimeSlot=_party.TimeSlot;
        foreach (var (actor,sprite,offset) in _actorImages)
        {
            var cell=actor.At(_actorTimeSlot);
            sprite.Visible=_map.Contains(cell) && (actor.Type!="PartyMember" || actor.Popup || !_party.Contains(actor.ActorId));
            if (_walkingCels.Contains(sprite))
            {
                var (feet,phase)=ResidentGait.Scheduled(actor,_map,_actorTimeSlot,_party.Elapsed);
                sprite.Position=offset+new Vector3(feet.X,0,feet.Y);
                sprite.Frame=ResidentGait.Frame(sprite.Vframes,phase);
                continue;
            }
            sprite.Position=offset+(_monsterPositions.TryGetValue(actor.Slot,out var p)
                ? new Vector3(p.X-.5f,0,p.Y-.5f) : new Vector3(cell.X,0,cell.Y));
        }
    }
    public override void _ExitTree()
    {
        // The archive cache owns the image textures. Release each retired
        // labyrinth's local shader objects promptly when travelling repeatedly.
        foreach (var (material,_,_,_) in _materials)
        {
            material.SetShaderParameter("artwork",default(Variant));
            material.SetShaderParameter("normal_tex",default(Variant));
            material.Dispose();
        }
        _materials.Clear();
        foreach (var bmat in _billboardMats.Values)
        {
            bmat.SetShaderParameter("tex",default(Variant));
            bmat.Dispose();
        }
        _billboardMats.Clear();
        _sprites.Clear();
        _textures.Clear();
        if (_sky!=null)
        {
            _sky.SetShaderParameter("ridge",default(Variant));
            _sky.SetShaderParameter("ridge_painted",default(Variant));
            _sky.SetShaderParameter("bands",default(Variant));
            _sky.SetShaderParameter("panorama",default(Variant));
            _sky.Dispose();
        }
        _lighting?.Dispose();
    }
}
