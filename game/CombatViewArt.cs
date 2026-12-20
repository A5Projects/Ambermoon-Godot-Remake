using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;
using static Interface;

// Draw with the original 320x200 layout coordinates at the port's 3x UI scale.
internal static class CombatViewArt
{
    internal const string Art="res://art/combat/";
    internal static readonly Color Ink=new("#262820"), Amber=new("#ffd05a"), Ivory=new("#f4efcf");
    sealed record MonsterSprite(int Id,int Width,int Height,int DisplayWidth,int DisplayHeight,int[][] Animations);
    static readonly EditionResource<Dictionary<int,MonsterSprite>> Sprites=new(()=>JsonSerializer.Deserialize<MonsterSprite[]>(
        FileAccess.GetFileAsString(CampaignEdition.Path(Art+"sprites.json")),new JsonSerializerOptions{PropertyNameCaseInsensitive=true})!.ToDictionary(m=>m.Id));
    internal static bool HasAnimation(Combatant unit,int animation)=>
        Sprites.Value.TryGetValue(unit.Id,out var sprite) && (uint)animation<sprite.Animations.Length && sprite.Animations[animation].Length!=0;
    internal sealed record FxSheet(Texture2D Texture,int Frames,int Width,int Height);
    sealed record FxMeta(int Frames,int Width,int Height);
    static readonly Dictionary<(int Id,bool Redrawn,int Palette),SpriteFrames> Sheets=new();
    static readonly Dictionary<(BattleScenery Scene,bool Redrawn),Texture2D> Backgrounds=new();
    static readonly Dictionary<string,byte[]> PaletteTables=new();
    static readonly Dictionary<string,FxSheet> FxSheets=new();
    static Dictionary<string,FxMeta>? _fxManifest;
    static ZipReader? _archive;
    static ZipReader? _advancedArchive;
    static ZipReader? _fxArchive;
    static CombatViewArt() => CampaignEdition.Changed+=Release;
    static byte[] Read(string path)
    {
        if (_archive==null)
        {
            _archive=new();
            if (_archive.Open(Art+"encounters.bin")!=Error.Ok) throw new InvalidOperationException("Missing campaign combat artwork");
        }
        if (CampaignEdition.Advanced)
        {
            if (_advancedArchive==null)
            {
                _advancedArchive=new();
                if (_advancedArchive.Open(CampaignEdition.Path(Art+"encounters.bin"))!=Error.Ok)
                    throw new InvalidOperationException("Missing Advanced combat artwork");
            }
            if (_advancedArchive.FileExists(path)) return _advancedArchive.ReadFile(path);
        }
        return _archive.ReadFile(path);
    }
    static Texture2D Decode(byte[] png)
    {
        using var img=new Image();
        if (img.LoadPngFromBuffer(png)!=Error.Ok) throw new InvalidOperationException("Invalid combat image");
        return ImageTexture.CreateFromImage(img);
    }
    internal static void Background(Control view,BattleScenery scene,bool redrawn)
    {
        if (!Backgrounds.TryGetValue((scene,redrawn),out var texture))
            Backgrounds[(scene,redrawn)]=texture=Decode(Read($"{(redrawn?"redrawn":"native")}/bg_g{scene.Graphic:00}_p{scene.Palette:00}.png"));
        Put(view,new TextureRect{Texture=texture,TextureFilter=CanvasItem.TextureFilterEnum.Nearest,
            MouseFilter=Control.MouseFilterEnum.Ignore,ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize},0,0,960,285);
    }
    internal static FxSheet? Fx(string key)
    {
        if (FxSheets.TryGetValue(key,out var cached)) return cached;
        if (_fxArchive==null)
        {
            _fxArchive=new();
            if (_fxArchive.Open(Art+"fx.bin")!=Error.Ok) { _fxArchive.Dispose(); _fxArchive=null; return null; }
            string manifestJson=System.Text.Encoding.UTF8.GetString(_fxArchive.ReadFile("manifest.json"));
            _fxManifest=JsonSerializer.Deserialize<Dictionary<string,FxMeta>>(manifestJson,new JsonSerializerOptions{PropertyNameCaseInsensitive=true});
        }
        if (_fxManifest==null || !_fxManifest.TryGetValue(key,out var meta)) return null;
        string path=key+".png";
        if (!_fxArchive.FileExists(path)) return null;
        var sheet=new FxSheet(Decode(_fxArchive.ReadFile(path)),Math.Max(1,meta.Frames),meta.Width,meta.Height);
        return FxSheets[key]=sheet;
    }

    internal static (Vector2 Ground,Vector2 Center,Vector2 Top,float RowScale) MonsterPanoramaAnchor(int cell,int monsterId)
    {
        int clamped=Math.Clamp(cell,0,23);
        int row=clamped/6,col=clamped%6;
        float distance=row switch {0=>.7f,1=>.8f,2=>1f,_=>1.25f};
        int spacing=Mathf.RoundToInt(40*distance);
        int x=160-(3-col)*spacing+spacing/2, y=row switch {0=>81,1=>88,2=>98,3=>111,_=>124};
        float displayH=Sprites.Value.TryGetValue(monsterId,out var m) ? 3f*Mathf.RoundToInt(m.DisplayHeight*distance) : 132f*distance;
        var ground=new Vector2(3f*x,3f*y);
        var top=new Vector2(ground.X,Math.Clamp(ground.Y-displayH,12f,240f));
        var center=new Vector2(ground.X,Math.Clamp(ground.Y-displayH*0.5f,30f,245f));
        return (ground,center,top,distance);
    }

    internal static void Release()
    {
        foreach (var sheet in Sheets.Values) sheet.Dispose();
        Sheets.Clear();
        foreach (var bg in Backgrounds.Values) bg.Dispose();
        Backgrounds.Clear();
        foreach (var fx in FxSheets.Values) fx.Texture.Dispose();
        FxSheets.Clear();
        _fxManifest=null;
        PaletteTables.Clear();
        if (_advancedArchive!=null) { _advancedArchive.Close(); _advancedArchive.Dispose(); _advancedArchive=null; }
        if (_archive!=null) { _archive.Close(); _archive.Dispose(); _archive=null; }
        if (_fxArchive!=null) { _fxArchive.Close(); _fxArchive.Dispose(); _fxArchive=null; }
    }
    internal static TextureRect Image(Control p,string file,int x,int y,int w,int h)=>
        Picture(p,file,x*3,y*3,w*3,h*3);
    internal static void Solid(Control p,int x,int y,int w,int h,Color color)=>
        Put(p,new ColorRect{Color=color,MouseFilter=Control.MouseFilterEnum.Ignore},x*3,y*3,w*3,h*3);
    internal static void Frame(Control p,int x,int y,int w,int h,Color color)
    {
        Solid(p,x,y,w,1,color); Solid(p,x,y+h-1,w,1,color);
        Solid(p,x,y,1,h,color); Solid(p,x+w-1,y,1,h,color);
    }

    static SpriteFrames Frames(MonsterSprite m,bool redrawn,int palette)
    {
        if (Sheets.TryGetValue((m.Id,redrawn,palette),out var cached)) return cached;
        string mode=redrawn?"redrawn":"native";
        byte[] png=Read($"{m.Id}/{mode}.png");
        string palettePath=redrawn?$"{m.Id}/redrawn.pal":"native.pal";
        if (!PaletteTables.TryGetValue(palettePath,out var colors)) PaletteTables[palettePath]=colors=Read(palettePath);
        // All bank PNGs have a 256-entry PLTE immediately after IHDR. Each
        // prepared row includes the replacement palette bytes and its PNG CRC.
        int palOffset=palette*772;
        if (palOffset<0 || palOffset+772>colors.Length || png.Length<41+772)
            throw new InvalidOperationException($"Invalid combat palette {palette} for monster {m.Id}.");
        Buffer.BlockCopy(colors,palOffset,png,41,772);
        var tex=Decode(png);
        var frames=new SpriteFrames();
        int sourceScale=tex.GetHeight()/m.Height;
        for(int i=0;i<m.Animations.Length;i++)
        {
            string key=i.ToString();
            frames.AddAnimation(key);
            frames.SetAnimationLoopMode(key,i==0?SpriteFrames.LoopMode.Linear:SpriteFrames.LoopMode.None);
            frames.SetAnimationSpeed(key,i==0?4:11);
            var sequence=m.Animations[i];
            foreach(int n in sequence.Length==0?new[]{0}:sequence)
                frames.AddFrame(key,new AtlasTexture{Atlas=tex,Region=new(n*m.Width*sourceScale,0,m.Width*sourceScale,m.Height*sourceScale)});
        }
        return Sheets[(m.Id,redrawn,palette)]=frames;
    }

    internal static AnimatedSprite2D? Monster(Control view,Combatant unit,int cell,bool redrawn,int palette,int animation)
    {
        if (!Sprites.Value.TryGetValue(unit.Id,out var m)) return null;
        int row=cell/6,col=cell%6;
        float distance=row switch {0=>.7f,1=>.8f,2=>1f,_=>1.25f};
        int spacing=Mathf.RoundToInt(40*distance);
        int x=160-(3-col)*spacing+spacing/2, y=row switch {0=>81,1=>88,2=>98,3=>111,_=>124};
        var frames=Frames(m,redrawn,palette);
        var sprite=new AnimatedSprite2D{SpriteFrames=frames,Centered=false,TextureFilter=CanvasItem.TextureFilterEnum.Nearest};
        string key=animation.ToString();
        var frame=frames.GetFrameTexture(key,0);
        float width=3*Mathf.RoundToInt(m.DisplayWidth*distance),height=3*Mathf.RoundToInt(m.DisplayHeight*distance);
        sprite.Position=new(Mathf.Round(3*x-width/2),Mathf.Round(3*y-height));
        sprite.Scale=new(width/frame.GetWidth(),height/frame.GetHeight());
        view.AddChild(sprite);
        sprite.Play(key);
        if (animation==6) sprite.AnimationFinished+=()=>sprite.Play("0");
        if (animation==0) sprite.Frame=(cell*3)%frames.GetFrameCount(key);
        return sprite;
    }

    internal static Button Hit(Control p,string name,string tip,int x,int y,int w,int h,Action action)
    {
        var b=Put(p,new Button{Name=name,TooltipText=GameText.T(tip),Flat=true,FocusMode=Control.FocusModeEnum.None,
            MouseDefaultCursorShape=Control.CursorShape.PointingHand},3*x,3*y,3*w,3*h);
        b.AddThemeStyleboxOverride("normal",new StyleBoxEmpty());
        b.AddThemeStyleboxOverride("disabled",new StyleBoxEmpty());
        b.AddThemeStyleboxOverride("hover",Box(new Color(.96f,.86f,.55f,.13f),new Color(.97f,.88f,.58f,.8f),2));
        b.AddThemeStyleboxOverride("pressed",Box(new Color(.96f,.86f,.55f,.19f),Amber,2));
        b.Pressed+=action;
        return b;
    }

    internal static void Command(Control p,int slot,int icon,string name,string tip,Action action,bool enabled=true,bool selected=false)
    {
        int x=208+slot%3*32,y=143+slot/3*17;
        Solid(p,x,y,32,17,new("#6b6b59"));
        Solid(p,x,y,32,1,new("#acac91")); Solid(p,x,y,1,16,new("#b1b19b"));
        Solid(p,x+31,y,1,17,Ink); Solid(p,x,y+16,32,1,Ink);
        var texture=new AtlasTexture{Atlas=GD.Load<Texture2D>("res://art/interface/buttons.png"),
            Region=new(icon%8*32,icon/8*13,32,13)};
        var art=Put(p,new TextureRect{Texture=texture,TextureFilter=CanvasItem.TextureFilterEnum.Nearest,
            MouseFilter=Control.MouseFilterEnum.Ignore,ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize},3*x,3*(y+2),96,39);
        if (!enabled) art.Modulate=new Color(.58f,.58f,.58f);
        if (selected) Frame(p,x,y,32,17,Amber);
        Hit(p,name,tip,x,y,32,17,action).Disabled=!enabled;
    }
}
