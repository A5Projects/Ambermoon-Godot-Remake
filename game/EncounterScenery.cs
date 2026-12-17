using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

// The bespoke cellar and town retain their own scenery. Their mobile hostiles
// use the same release object bank, scale and camera-facing sheets as other maps.
internal partial class EncounterScenery : Node3D
{
    sealed record Layer(int Slot,Sprite3D Sprite,WorldDrawing Art,Vector3 Offset);
    readonly List<Layer> _layers=[];
    readonly Dictionary<(Artwork,string),Texture2D> _textures=[];
    Artwork? _mode;
    internal EncounterScenery(WorldLab lab,WorldMap map)
    {
        var drawings=lab.ObjectDescriptions.ToDictionary(o=>o.Index);
        var groups=lab.Objects.ToDictionary(o=>o.Index);
        foreach (var actor in map.Characters.Where(a=>a.Type=="Monster"))
        {
            foreach (var part in groups[actor.GraphicIndex].Parts)
            {
                var art=drawings[part.Description];
                if(art.Texture==null || art.DisplayHeight<=0 || art.DisplayWidth<=0) continue;
                var sprite=new Sprite3D{Shaded=true,PixelSize=1,Vframes=Math.Max(1,art.FrameCount),
                    Billboard=BaseMaterial3D.BillboardModeEnum.FixedY,AlphaCut=SpriteBase3D.AlphaCutMode.Discard,
                    CastShadow=GeometryInstance3D.ShadowCastingSetting.Off,
                    TextureFilter=BaseMaterial3D.TextureFilterEnum.NearestWithMipmapsAnisotropic};
                var top=part.Z+(part.Z+art.FrameHeight<341?art.DisplayHeight:art.FrameHeight);
                var offset=new Vector3(part.X/512f-.5f,(top-art.DisplayHeight*.5f)/512f,.5f-part.Y/512f);
                AddChild(sprite);
                _layers.Add(new(actor.Slot,sprite,art,offset));
            }
        }
    }
    internal void ShowActors(WorldMap map,EncounterPatrols patrols,Artwork mode,double elapsed)
    {
        int tick=(int)(elapsed*60/Math.Max(1,map.Ticks));
        foreach(var layer in _layers)
        {
            var actor=map.Characters.First(a=>a.Slot==layer.Slot);
            var sprite=layer.Sprite;
            sprite.Visible=!actor.Hidden;
            if(mode!=_mode)
            {
                var key=(mode,layer.Art.Texture!);
                if(!_textures.TryGetValue(key,out var tex))
                    tex=_textures[key]=WorldAtlas.Texture(mode+"/"+layer.Art.Texture,true);
                sprite.Texture=tex;
                sprite.Scale=new(layer.Art.DisplayWidth/(512f*tex.GetWidth()),
                    layer.Art.DisplayHeight*sprite.Vframes/(512f*tex.GetHeight()),1);
            }
            if(actor.Hidden) continue;
            var pos=patrols.Position(actor);
            sprite.Position=layer.Offset+new Vector3(pos.X,0,pos.Y);
            if(sprite.Vframes>1)
            {
                int n=sprite.Vframes;
                int frame=(tick+actor.Slot)%(layer.Art.WaveAnimation?2*n-2:n);
                sprite.Frame=frame<n?frame:2*n-2-frame;
            }
        }
        _mode=mode;
    }
}
