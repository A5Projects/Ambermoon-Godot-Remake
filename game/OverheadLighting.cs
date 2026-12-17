using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

internal sealed class OverheadLighting
{
    const int MaxFires=32;
    static Texture2D? _macroTex, _waterTex;
    readonly ShaderMaterial _light;
    Vector3[] _fires=[];
    readonly Vector3[] _nearby=new Vector3[MaxFires];
    Vector2I _lastCell=new(-9999,-9999);
    int _lastFireCount=-1;
    bool _hasState;
    Vector3 _lastAmbient, _lastLightColor;
    float _lastRadius, _lastTile, _lastPhase, _lastDay;
    Vector2 _lastFeet, _lastOrigin, _lastWorldOrigin;
    bool _lastBlind, _lastRedrawn;
    int _lastWorldKind;
    internal OverheadLighting(CanvasItem canvas)
    {
        _light=new ShaderMaterial{Shader=GD.Load<Shader>("res://art/world/overhead_light.gdshader")};
        _macroTex ??= ResourceLoader.Exists("res://art/world/overworld/ow_world_macro.png")
            ? GD.Load<Texture2D>("res://art/world/overworld/ow_world_macro.png") : null;
        _waterTex ??= ResourceLoader.Exists("res://art/world/overworld/ow_world_water.png")
            ? GD.Load<Texture2D>("res://art/world/overworld/ow_world_water.png") : null;
        if (_macroTex != null) _light.SetShaderParameter("macro_tex", _macroTex);
        if (_waterTex != null) _light.SetShaderParameter("water_tex", _waterTex);
        canvas.Material=_light;
    }

    internal void ReadFixtures(WorldMap room)
    {
        // The upper icon of each candle and the centre icon of each hearth
        // identify one actual flame, even when its furniture spans several tiles.
        var sources=new List<Vector3>();
        var spaced=new List<Vector2>();
        void AddSpaced(float x,float y,float radius,float minSpacing)
        {
            var pos=new Vector2(x,y);
            float minSq=minSpacing*minSpacing;
            for(int k=0;k<spaced.Count;k++)
                if(spaced[k].DistanceSquaredTo(pos)<minSq) return;
            spaced.Add(pos);
            sources.Add(new(x,y,radius));
        }

        for(int i=0;i<room.Front.Length;i++)
        {
            int id=room.Front[i];
            if(id<=0) continue;
            float radius=room.Tileset switch
            {
                4 => id switch {505 or 657 or 660=>2.8f,985 or 987 or 977 or 608 or 609=>1.7f,973 or 356=>1.35f,_=>0},
                5 => id switch {358=>2.8f,360=>2.0f,522 or 523=>1.7f,_=>0},
                6 => id switch {401 or 546=>2.1f,545=>1.6f,_=>0},
                7 when CampaignEdition.Advanced => id switch {639 or 641 or 647 or 648=>1.9f,_=>0},
                8 => id switch {257 or 375 or 378=>2.6f,318 or 320 or 321=>2.2f,322 or 323=>1.75f,_=>0},
                _ => 0
            };
            if(radius>0) sources.Add(new(i%room.Width+.5f,i/room.Width+.7f,radius));
        }

        if(room.Tileset is 7 or 10)
        {
            for(int i=0;i<room.Back.Length;i++)
            {
                int id=room.Back[i];
                float radius=room.Tileset switch
                {
                    7 => id is >=70 and <=77 ? 2.2f : 0,
                    10 => id is 17 or 18 or 19 or 20 or 132 or 133 or 156 or 157 or 161 ? 2.5f : 0,
                    _ => 0
                };
                if(radius>0) AddSpaced(i%room.Width+.5f,i/room.Width+.5f,radius,2.2f);
            }
        }
        _fires=sources.ToArray(); _lastCell=new(-9999,-9999); _lastFireCount=-1;
    }

    internal void Update(JourneyLight state,string environment,Vector2 feet,Vector2 origin,float tile,double seconds,
        bool flying=false,bool redrawnSurface=false,Vector2 worldOrigin=default,int worldKind=0)
    {
        var cell=(Vector2I)feet.Floor();
        if(cell!=_lastCell)
        {
            _lastCell=cell;
            int count=Math.Min(MaxFires,_fires.Length);
            if(count>0)
            {
                IEnumerable<Vector3> fires=_fires.Length<=MaxFires ? _fires : _fires.OrderBy(p=>feet.DistanceSquaredTo(new(p.X,p.Y)));
                int i=0;
                foreach(var fire in fires.Take(count)) _nearby[i++]=fire;
                _light.SetShaderParameter("fires",_nearby);
            }
            if(count!=_lastFireCount)
            {
                _lastFireCount=count;
                _light.SetShaderParameter("fire_count",count);
            }
        }
        bool outdoor=environment=="Outdoor",cave=environment=="Dungeon";
        float day=outdoor && !flying ? state.Day : 1;
        Vector3 color;
        if (state.Blind && !flying)
            color=new(.008f,.008f,.008f);
        else if (cave)
            color=new(.022f,.024f,.036f);
        else if (outdoor && day<1f)
        {
            // Keep deep 2D overworld night basically black outside the player's light circle
            // (matching the original game's pitch-black night mask), rising through twilight at dawn/dusk.
            var night=new Vector3(.014f,.017f,.026f);
            var dusk=new Vector3(.26f,.29f,.42f);
            color=day<=.45f
                ? night.Lerp(dusk,day/.45f)
                : dusk.Lerp(Vector3.One,(day-.45f)/.55f);
        }
        else
            color=Vector3.One;

        float radius=state.Blind || flying ? 0f : cave ? (state.Level>0 ? .65f+state.Level*1.55f : 0f) :
            outdoor && day<1f ? 1.85f+day*3.5f+state.Level*1.45f : 0f;
        Vector3 lightColor=state.Level>0
            ? new Vector3(1.0f,.90f,.74f).Lerp(Vector3.One,Mathf.Clamp(day*1.2f,0f,1f))
            : new Vector3(.88f,.91f,.97f).Lerp(Vector3.One,day);

        bool blindFlag=state.Blind && !flying;
        bool redrawnFlag=redrawnSurface && _macroTex!=null && _waterTex!=null;
        float phase=(_lastFireCount>0 || redrawnFlag) ? (float)(seconds%120) : 0f;

        if(!_hasState || _lastAmbient!=color) { _lastAmbient=color; _light.SetShaderParameter("ambient",color); }
        if(!_hasState || _lastLightColor!=lightColor) { _lastLightColor=lightColor; _light.SetShaderParameter("light_color",lightColor); }
        if(!_hasState || _lastRadius!=radius) { _lastRadius=radius; _light.SetShaderParameter("light_radius",radius); }
        if(!_hasState || _lastFeet!=feet) { _lastFeet=feet; _light.SetShaderParameter("position_tiles",feet); }
        if(!_hasState || _lastOrigin!=origin) { _lastOrigin=origin; _light.SetShaderParameter("view_origin",origin); }
        if(!_hasState || _lastTile!=tile) { _lastTile=tile; _light.SetShaderParameter("tile_pixels",tile); }
        if(!_hasState || _lastPhase!=phase) { _lastPhase=phase; _light.SetShaderParameter("flame_phase",phase); }
        if(!_hasState || _lastBlind!=blindFlag) { _lastBlind=blindFlag; _light.SetShaderParameter("blind",blindFlag); }
        if(!_hasState || _lastRedrawn!=redrawnFlag) { _lastRedrawn=redrawnFlag; _light.SetShaderParameter("redrawn_surface",redrawnFlag); }
        if(!_hasState || _lastWorldOrigin!=worldOrigin) { _lastWorldOrigin=worldOrigin; _light.SetShaderParameter("world_origin",worldOrigin); }
        if(!_hasState || _lastWorldKind!=worldKind) { _lastWorldKind=worldKind; _light.SetShaderParameter("world_kind",worldKind); }
        if(!_hasState || _lastDay!=day) { _lastDay=day; _light.SetShaderParameter("day_factor",day); }
        _hasState=true;
    }
}
