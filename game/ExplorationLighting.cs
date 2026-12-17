using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;

// The original outdoor intensity bands are 32, 80, 128 and 255. Interpolate
// around sunrise/sunset so accelerated game time never flashes between palettes.
internal readonly record struct JourneyLight(float Hour,float Day,int Level,bool Blind)
{
    internal static JourneyLight Read(Quest journey,int member)
    {
        var party=journey.Party;
        // The minute is also the cache key for switching B without shifting shadows.
        float hour=(party.TimeSlot*5+(int)(party.Elapsed%8*5/8))/60f;
        float sun=hour switch {
            <5.5f or >=20 => 0,
            <6.5f => Mathf.Lerp(0,48f/223,hour-5.5f),
            <7.5f => Mathf.Lerp(48f/223,96f/223,hour-6.5f),
            <8 => Mathf.Lerp(96f/223,1,(hour-7.5f)*2),
            <16.5f => 1,
            <17.5f => Mathf.Lerp(1,96f/223,hour-16.5f),
            <18.5f => 96f/223,
            <19 => Mathf.Lerp(96f/223,48f/223,(hour-18.5f)*2),
            _ => Mathf.Lerp(48f/223,0,hour-19)
        };
        var fallbackConditions=CombatBattle.Profiles.TryGetValue(member,out var profile)
            ? (CombatCondition)profile.Conditions : (CombatCondition)0;
        bool blind=(journey.Vitals.Get(member)?.Conditions??fallbackConditions).HasFlag(CombatCondition.Blind);
        return new(hour,sun,journey.BuffLevel(0),blind);
    }

    internal Color SkyTint => Blind ? Colors.Black : new Color(.16f,.23f,.40f).Lerp(
        new Color(1f,.77f,.60f),Mathf.SmoothStep(0,.52f,Day)).Lerp(Colors.White,Mathf.SmoothStep(.35f,1,Day));
}

internal readonly record struct FlameSpec(Color Color,float Energy,float Range,bool Shadow,bool Flicker,float MinSpacing=0f,bool RedrawnOnly=false);

internal sealed class SceneLighting
{
    sealed record FireEntry(OmniLight3D Light,float BaseEnergy,bool Flicker,float Phase,bool RedrawnOnly);

    readonly OmniLight3D _carried;
    readonly Godot.Environment _env;
    readonly DirectionalLight3D? _sun;
    readonly DirectionalLight3D? _skyFill;
    readonly ShaderMaterial? _sky;
    readonly string _environment;
    readonly bool _darkMood;
    bool _painted;
    readonly List<FireEntry> _fires=[];
    readonly List<Vector3> _shadowFirePositions=[];
    readonly List<Vector3> _spacedFirePositions=[];
    internal static int TownFogLevel = 2; // 0=Off, 1=Light, 2=Medium (default), 3=Heavy
    internal static bool DungeonGiEnabled = true; // true=High (SDFGI+SSIL), false=Standard (clustered firelight+ambient)
    internal static Action? OnGiActivated;
    (int Time,int Level,bool Blind,bool Painted,int FireCount,int Fog,bool Gi) _previous=(-1,-1,false,false,-1,-1,false);

    internal static bool IsDarkMap(string environment,string mapName,int mapId=0)
    {
        if (environment=="Dungeon") return true;
        if (environment=="Outdoor") return false;
        if (mapId is 338 or 342 or 350 or 366 or 367 or 368 or 369 or 380) return true;
        if (string.IsNullOrWhiteSpace(mapName)) return false;
        string upper=mapName.ToUpperInvariant();
        return upper.Contains("CRYPT") || upper.Contains("CAVE") || upper.Contains("TUNNEL")
            || upper.Contains("CELLAR") || upper.Contains("MINE") || upper.Contains("LABYRINTH")
            || upper.Contains("BLACK MOUNTAINS") || upper.Contains("RUINS") || upper.Contains("VAULT")
            || upper.Contains("KRYPTA") || upper.Contains("GRUFT") || upper.Contains("HÖHLE")
            || upper.Contains("KELLER") || upper.Contains("SCHWARZBERGE") || upper.Contains("GEWÖLBE");
    }

    internal SceneLighting(Node3D eye,Godot.Environment env,DirectionalLight3D? sun,string environment,
        bool painted=true,string mapName="",DirectionalLight3D? skyFill=null,int mapId=0)
    {
        _env=env; _sun=sun; _skyFill=skyFill; _environment=environment; _painted=painted;
        _darkMood=IsDarkMap(environment,mapName,mapId);
        _sky=env.Sky?.SkyMaterial as ShaderMaterial;
        if (environment != "Outdoor")
        {
            // Interior environments must never sample BackgroundColor as an outdoor sky dome in SDFGI.
            _env.SdfgiReadSkyLight=false;
            if (_darkMood)
            {
                _env.BackgroundMode=Godot.Environment.BGMode.Color;
                _env.BackgroundColor=Colors.Black;
                _env.BackgroundEnergyMultiplier=0f;
            }
        }
        _carried=new OmniLight3D{Name="PartyLight",LightColor=new Color("#ffc88a"),Visible=false,
            Position=new Vector3(0,.035f,.03f),OmniAttenuation=1.08f,LightSpecular=.30f,
            ShadowEnabled=true,ShadowBias=.06f,ShadowNormalBias=.45f,ShadowBlur=1.6f};
        eye.AddChild(_carried);
    }

    internal void SetPainted(bool painted)
    {
        if (_painted==painted) return;
        _painted=painted;
        _previous=(-1,-1,false,false,-1,-1,false);
    }

    // Universal fixture light table covering all 29 Ambermoon labdata banks (torches,
    // campfires, braziers, standing candles, chandeliers, cave candle niches, teleporters,
    // and glowing crystals). Only placed map fixtures emit light; monsters never glow.
    internal static FlameSpec? GetFlameSpec(string path) => Path.GetFileName(path) switch {
        "object016.png" => new(new("#ff9642"),1.65f,2.85f,true,true),
        "object144.png" => new(new("#ff923c"),1.90f,3.20f,true,true),
        "object061.png" => new(new("#ff8636"),1.60f,2.65f,true,true),
        "object141.png" => new(new("#ff9038"),2.10f,3.45f,true,true),
        "object142.png" => new(new("#ffb060"),1.45f,2.75f,false,true),
        "object149.png" => new(new("#ffba6a"),1.55f,3.45f,false,true),
        "object151.png" => new(new("#ffa650"),1.55f,2.70f,true,true),
        "object031.png" => new(new("#b48cff"),1.75f,2.40f,false,true),
        "object202.png" => new(new("#ffaa48"),1.80f,2.95f,true,true),
        "object203.png" or "object204.png" => new(new("#ffb45a"),1.40f,2.50f,false,true),
        "object205.png" => new(new("#d4f5cf"),1.30f,2.40f,false,false),
        "object257.png" or "object258.png" => new(new("#72ef88"),1.55f,2.75f,false,true),
        "object266.png" => new(new("#ff9c50"),1.60f,2.70f,false,true),
        "object275.png" or "object276.png" => new(new("#ff9238"),1.90f,3.00f,true,true),
        "object346.png" => new(new("#ffc868"),1.70f,2.90f,true,false),
        "object356.png" => new(new("#ffa860"),1.65f,2.65f,false,true),
        "object363.png" or "object364.png" or "object365.png" => new(new("#ff9e44"),1.30f,2.30f,false,true),
        "object089.png" or "object090.png" or "object091.png" => new(new("#ff621c"),1.08f,3.05f,false,true,MinSpacing:2.15f,RedrawnOnly:true),
        "object376.png" => new(new("#ff641e"),1.05f,2.95f,false,true,MinSpacing:2.15f,RedrawnOnly:true),
        "object398.png" => new(new("#ff7224"),1.18f,3.15f,false,true,MinSpacing:2.15f,RedrawnOnly:true),
        "object377.png" => new(new("#5ee8ff"),1.65f,2.95f,true,true),
        "object262.png" or "object390.png" => new(new("#ffb866"),1.50f,3.30f,false,false),
        "object121.png" => new(new("#ff7e30"),1.45f,2.65f,false,true),
        "object138.png" => new(new("#ff6e28"),1.35f,2.45f,false,true),
        "object314.png" => new(new("#ff8c3a"),1.25f,2.50f,false,false),
        "object360.png" or "object361.png" => new(new("#ff8e3c"),1.35f,2.60f,false,false),
        "object389.png" => new(new("#72ef88"),1.45f,2.65f,false,true),
        _ => null
    };

    internal static float FlameRange(string path) => GetFlameSpec(path)?.Range ?? 0;

    internal void HideCarried() { _carried.Hide(); _previous=(-1,-1,false,false,-1,-1,false); }

    internal void AddFire(Node3D parent,Vector3 position,float range) =>
        AddFire(parent,position,new FlameSpec(new("#ffaa58"),1.5f,range,true,true));

    internal void AddFire(Node3D parent,Vector3 position,FlameSpec spec)
    {
        if (spec.MinSpacing>0f)
        {
            float minSq=spec.MinSpacing*spec.MinSpacing;
            if (_spacedFirePositions.Any(p=>p.DistanceSquaredTo(position)<minSq)) return;
            _spacedFirePositions.Add(position);
        }
        // With Forward+ clustered lighting, keep EVERY fixture light active with smooth
        // distance fading instead of hard-culling to 5 lights. Limit static shadow casters
        // to well-spaced major fixtures so shadows never churn or snap while walking.
        bool castShadow = spec.Shadow && _shadowFirePositions.Count < 8
            && _shadowFirePositions.All(p => p.DistanceSquaredTo(position) >= 10f);
        if (castShadow) _shadowFirePositions.Add(position);

        var light=new OmniLight3D{
            Position=position,
            OmniRange=spec.Range,
            LightColor=spec.Color,
            LightEnergy=spec.Energy,
            LightSpecular=.32f,
            OmniAttenuation=1.15f,
            DistanceFadeEnabled=true,
            DistanceFadeBegin=12.0f,
            DistanceFadeShadow=5.5f,
            DistanceFadeLength=5.0f,
            ShadowEnabled=castShadow,
            ShadowBias=.06f,
            ShadowNormalBias=.45f,
            ShadowBlur=1.8f,
        };
        parent.AddChild(light);
        float phase=Mathf.Abs((position.X*2.71f+position.Z*4.13f+position.Y*1.37f)%6.283f);
        _fires.Add(new(light,spec.Energy,spec.Flicker,phase,spec.RedrawnOnly));
    }

    internal void Update(JourneyLight frame,double seconds)
    {
        if(_fires.Count!=0)
        {
            float t=(float)seconds;
            bool showFires=!frame.Blind;
            float energyScale=_painted ? 1.0f : 0.72f;
            foreach(var fire in _fires)
            {
                bool show=showFires && (_painted || !fire.RedrawnOnly);
                if (fire.Light.Visible!=show) fire.Light.Visible=show;
                if (!show) continue;
                float mod=fire.Flicker
                    ? 0.94f + 0.055f*Mathf.Sin(t*6.2f+fire.Phase) + 0.030f*Mathf.Sin(t*10.7f+fire.Phase*1.9f)
                    : 1.0f;
                fire.Light.LightEnergy=fire.BaseEnergy*energyScale*mod;
            }
        }

        bool outdoors=_environment=="Outdoor", cave=_environment=="Dungeon";
        int fogLevel=outdoors ? TownFogLevel : 2;
        var state=(outdoors?Mathf.RoundToInt(frame.Hour*60):0,frame.Level,frame.Blind,_painted,_fires.Count,fogLevel,DungeonGiEnabled);
        if(state==_previous) return;
        _previous=state;

        float daylight=outdoors ? frame.Day : 1;

        // Post-processing & Indirect Illumination (Forward+): keep Linear tonemapping so
        // Ambermoon's palette hues stay exact (matching Ambermoon-Remaster-Lab Classic+),
        // with subtle HDR flame glow (>1.12), crisp SSAO, and SDFGI/SSIL in dark dungeons.
        _env.TonemapMode=Godot.Environment.ToneMapper.Linear;
        _env.TonemapExposure=1.0f;
        _env.GlowEnabled=_painted && !frame.Blind;
        if (_env.GlowEnabled)
        {
            _env.GlowNormalized=false;
            _env.GlowBloom=0.05f;
            _env.GlowIntensity=0.38f;
            _env.GlowHdrThreshold=1.12f;
            _env.GlowBlendMode=Godot.Environment.GlowBlendModeEnum.Softlight;
        }

        _env.SsaoEnabled=_painted && !frame.Blind;
        if (_env.SsaoEnabled)
        {
            _env.SsaoRadius=0.18f;
            _env.SsaoIntensity=outdoors ? 0.85f : 1.05f;
            _env.SsaoPower=1.40f;
            _env.SsaoDetail=0.35f;
            _env.SsaoHorizon=0.16f;
            _env.SsaoSharpness=0.98f;
        }

        bool hasActiveLights=_fires.Count>0 || frame.Level>0;
        // Enable SDFGI/SSIL in dark dungeons & crypts when active lights exist so firelight
        // bounces warmly across stone rooms; keep non-dark architectural halls (Baron's Palace,
        // temples) on warm AmbientLight + clustered chandeliers so perimeter walls stay legible.
        bool wasGi=_env.SdfgiEnabled;
        bool wantGi=DungeonGiEnabled && _painted && !outdoors && !frame.Blind && _darkMood && hasActiveLights;
        _env.SdfgiEnabled=wantGi;
        _env.SsilEnabled=wantGi;
        if (!wasGi && wantGi) OnGiActivated?.Invoke();
        if (wantGi)
        {
            // Dungeon floor/ceiling planes have CastShadow=Off, so SDFGI MUST NOT sample
            // BackgroundColor as sky light, and bounce feedback must stay <= 0.50 to avoid
            // runaway light accumulation across rooms.
            _env.SdfgiReadSkyLight=false;
            _env.SdfgiUseOcclusion=true;
            _env.SdfgiYScale=Godot.Environment.SdfgiyScale.Scale50Percent;
            _env.SdfgiMinCellSize=0.14f;
            _env.SdfgiCascades=4;
            _env.SdfgiEnergy=0.80f;
            _env.SdfgiBounceFeedback=0.38f;
            _env.SsilRadius=1.10f;
            _env.SsilIntensity=0.55f;
        }

        if (outdoors)
        {
            _env.BackgroundEnergyMultiplier=1f;
            if (_painted)
            {
                _env.AmbientLightSource=Godot.Environment.AmbientSource.Sky;
                _env.AmbientLightSkyContribution=0.60f;
                _env.AmbientLightColor=new Color("#7b90c2").Lerp(new Color("#dce7f8"),daylight);
                _env.AmbientLightEnergy=frame.Blind ? 0.008f : Mathf.Lerp(0.24f,0.80f,daylight);
                _env.ReflectedLightSource=Godot.Environment.ReflectionSource.Sky;
            }
            else
            {
                _env.AmbientLightSource=Godot.Environment.AmbientSource.Color;
                _env.AmbientLightColor=new Color("#91a1d0").Lerp(Colors.White,daylight);
                _env.AmbientLightEnergy=frame.Blind ? 0.008f : Mathf.Lerp(0.36f,1.0f,daylight);
                _env.ReflectedLightSource=Godot.Environment.ReflectionSource.Disabled;
            }

            if (_sun!=null)
            {
                float sunPitch=-18-38*Mathf.Sin(Mathf.Pi*Mathf.Clamp((frame.Hour-6)/14,0,1));
                float sunYaw=(frame.Hour-12)*12-34;
                _sun.RotationDegrees=new(sunPitch,sunYaw,0);
                _sun.LightColor=new Color("#ff9860").Lerp(new Color("#fff4df"),daylight);
                _sun.LightEnergy=frame.Blind ? 0 : (_painted ? 0.90f : 0.08f)*daylight;
                _sun.ShadowEnabled=_painted && daylight>0.05f;
                _sun.DirectionalShadowMaxDistance=58f;
                _sun.DirectionalShadowBlendSplits=true;
                _sun.DirectionalShadowSplit1=0.08f;
                _sun.DirectionalShadowSplit2=0.22f;
                _sun.DirectionalShadowSplit3=0.48f;
                _sun.ShadowBias=0.015f;
                _sun.ShadowNormalBias=0.14f;
                _sun.ShadowBlur=1.6f;
            }
            if (_skyFill!=null)
            {
                float sunYaw=(frame.Hour-12)*12-34;
                _skyFill.Visible=_painted && !frame.Blind;
                _skyFill.RotationDegrees=new(-32f,sunYaw+180f,0);
                _skyFill.LightColor=new Color("#7a95cc").Lerp(new Color("#cfe2ff"),daylight);
                _skyFill.LightEnergy=Mathf.Lerp(0.06f,0.26f,daylight);
            }

            _sky?.SetShaderParameter("day_tint",frame.SkyTint);
            bool enableFog = frame.Blind || fogLevel > 0;
            _env.FogEnabled=enableFog;
            if (enableFog)
            {
                _env.FogMode=Godot.Environment.FogModeEnum.Depth;
                var (fogBegin, fogEnd, fogDensity) = fogLevel switch
                {
                    1 => _painted ? (24.0f, 115.0f, 0.28f) : (12.0f, 42.0f, 0.45f),
                    3 => _painted ? (8.0f,  40.0f,  0.78f) : (4.5f,  16.0f, 0.96f),
                    _ => _painted ? (16.0f, 84.0f,  0.52f) : (7.0f,  24.0f, 0.88f),
                };
                _env.FogDepthBegin=frame.Blind ? 1.0f : fogBegin;
                _env.FogDepthEnd=frame.Blind ? 4.0f : fogEnd;
                _env.FogDensity=frame.Blind ? 1.0f : fogDensity;
                _env.FogLightColor=frame.Blind ? Colors.Black : new Color("#121c30").Lerp(new Color("#b5c2ba"),daylight);
                _env.FogSkyAffect=0f;
            }
        }
        else if (_painted ? _darkMood : cave)
        {
            _env.SdfgiReadSkyLight=false;
            _env.BackgroundMode=Godot.Environment.BGMode.Color;
            _env.BackgroundColor=Colors.Black;
            _env.BackgroundEnergyMultiplier=0f;
            _env.AmbientLightSource=Godot.Environment.AmbientSource.Color;
            _env.ReflectedLightSource=Godot.Environment.ReflectionSource.Disabled;
            bool playerLit = frame.Level > 0;
            bool roomFires = _fires.Count > 0;
            // Unlit dungeons stay genuinely dark (just vague near-field visibility) so torches,
            // lanterns, and Light spells matter; fixture-lit halls and carried lights contrast richly.
            _env.AmbientLightColor = playerLit ? new Color("#7480a2")
                : roomFires ? new Color("#606b88")
                : new Color("#56607a");
            float standardBoost = !DungeonGiEnabled && _painted && (playerLit || roomFires) ? 0.025f : 0f;
            _env.AmbientLightEnergy = frame.Blind ? 0.004f
                : playerLit ? (_painted ? 0.125f + standardBoost : 0.115f)
                : roomFires ? (_painted ? 0.075f + standardBoost : 0.070f)
                : (_painted ? 0.038f : 0.034f);
            if (_sun!=null) { _sun.LightEnergy=0; _sun.ShadowEnabled=false; }
            if (_skyFill!=null) _skyFill.Visible=false;
            _env.FogEnabled=true;
            _env.FogMode=Godot.Environment.FogModeEnum.Depth;
            if (frame.Blind)
            {
                _env.FogDepthBegin=0.6f;
                _env.FogDepthEnd=3.0f;
                _env.FogDensity=1.0f;
                _env.FogLightColor=Colors.Black;
            }
            else if (playerLit)
            {
                _env.FogDepthBegin=3.0f+frame.Level*1.1f;
                _env.FogDepthEnd=14.5f+frame.Level*3.5f;
                _env.FogDensity=0.80f;
                _env.FogLightColor=new Color("#06060a");
            }
            else if (roomFires)
            {
                _env.FogDepthBegin=2.0f;
                _env.FogDepthEnd=11.5f;
                _env.FogDensity=0.88f;
                _env.FogLightColor=new Color("#030306");
            }
            else
            {
                _env.FogDepthBegin=0.9f;
                _env.FogDepthEnd=5.4f;
                _env.FogDensity=0.96f;
                _env.FogLightColor=new Color("#020204");
            }
            _env.FogSkyAffect=0f;
        }
        else
        {
            // Architectural interiors (Baron's Palace, temples, towers, libraries)
            _env.SdfgiReadSkyLight=false;
            if (_painted)
            {
                _env.BackgroundMode=Godot.Environment.BGMode.Color;
                _env.BackgroundColor=new Color("#1e1a16");
                _env.BackgroundEnergyMultiplier=0f;
            }
            _env.AmbientLightSource=Godot.Environment.AmbientSource.Color;
            _env.ReflectedLightSource=Godot.Environment.ReflectionSource.Disabled;
            _env.AmbientLightColor=_painted ? new Color("#eadac4") : Colors.White;
            _env.AmbientLightEnergy=frame.Blind ? 0.008f : (_painted ? (_fires.Count>0 ? 0.48f : 0.72f) : 0.92f);
            // Never shine a shadowless fake directional light through palace walls.
            if (_sun!=null) { _sun.LightEnergy=0; _sun.ShadowEnabled=false; }
            if (_skyFill!=null) _skyFill.Visible=false;
            _env.FogEnabled=_painted;
            if (_painted)
            {
                _env.FogMode=Godot.Environment.FogModeEnum.Depth;
                _env.FogDepthBegin=10.0f;
                _env.FogDepthEnd=48.0f;
                _env.FogDensity=0.28f;
                _env.FogLightColor=frame.Blind ? Colors.Black : new Color("#1e1a16");
                _env.FogSkyAffect=0f;
            }
        }

        _carried.Visible=!frame.Blind && frame.Level>0 && ((_painted ? _darkMood : cave) || (outdoors && daylight<.99f));
        _carried.LightColor=frame.Level<=1 ? new Color("#ffba70") : new Color("#ffd49e");
        _carried.OmniRange=3.4f+frame.Level*1.55f;
        _carried.LightEnergy=(1.30f+frame.Level*0.44f)*(outdoors ? 1-daylight : 1);
    }
}
