using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text.Json;
using Godot;

public partial class Expedition
{
    int _beforeEndingSong;
    internal void ShowCampaignEnding()
    {
        BeginOverlay("campaign-ending");
        ((ColorRect)_veil!).Color=Colors.Black;
        var ending=new CampaignEnding(Journal.Party.Contains(12) ? Journal.GameOption(15)?1:0 : 2,FinishCampaign);
        _overlay!.AddChild(ending);
        _primary=()=>ending.Click(false);
        _beforeEndingSong=_sound.Song;
        _sound.PlaySong(34);
    }

    void FinishCampaign()
    {
        ShowPage("campaign-complete","The End","The journey is complete.",null,"Load journey",LoadJourney,
            "Restart",()=>GetTree().ReloadCurrentScene());
        if (_veil is ColorRect cr) cr.Color=Colors.Black;
    }
}

internal sealed partial class CampaignEnding : Control
{
    sealed record Picture(int Width,int Height,byte[] Indices,byte[] Palette);
    sealed record Glyphs(int Width,int Height,int[] Advances,byte[] Mask);
    sealed record Sequence(Picture[] Pictures,Glyphs[] Fonts,string[] Texts,int[][][] Variants);
    sealed record Line(int X,int Y,int Font,string Text);
    readonly Sequence _source;
    readonly int[][] _actions;
    readonly Action _finish;
    readonly List<Line> _lines=[];
    readonly Texture2D[] _fonts=new Texture2D[2];
    readonly Dictionary<int,Texture2D> _pictures=[];
    static readonly int[] Rates=[0,6,12,24,48,96];
    int _index,_remaining,_speed=2,_picture=-1;
    double _fraction,_fade;
    bool _wait,_finished;
    internal int Variant{get;}
    public CampaignEnding(int variant,Action finish)
    {
        Name="Epilogue";
        Variant=variant;
        string path=CampaignEdition.German ? CampaignEdition.GermanArt+"combat/epilogue.bin" : "res://art/combat/epilogue.bin";
        using var buffer=new MemoryStream(Godot.FileAccess.GetFileAsBytes(path));
        using var data=new GZipStream(buffer,CompressionMode.Decompress);
        _source=JsonSerializer.Deserialize<Sequence>(data)!;
        _actions=_source.Variants[variant];
        _finish=finish;
        TextureFilter=TextureFilterEnum.Nearest;
        Size=new(320,200);
        Scale=new(3,3);
        ClipContents=true;
        for(int i=0;i<2;i++) _fonts[i]=FontAtlas(_source.Fonts[i]);
    }

    static Texture2D Texture(int width,int height,byte[] pixels)
    {
        using var image=Image.CreateFromData(width,height,false,Image.Format.Rgba8,pixels);
        return ImageTexture.CreateFromImage(image);
    }
    static Texture2D FontAtlas(Glyphs font)
    {
        int w=font.Width,h=font.Height;
        int count=font.Advances.Length,rows=(count+15)/16;
        var pixels=new byte[16*rows*w*h*4];
        for(int glyph=0;glyph<count;glyph++)
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            if(font.Mask[(glyph*h+y)*w+x]==0) continue;
            int offset=4*((glyph/16*h+y)*16*w+glyph%16*w+x);
            Array.Fill(pixels,(byte)255,offset,4);
        }
        return Texture(16*w,rows*h,pixels);
    }
    void ShowPicture(int index)
    {
        _picture=index;
        if(_pictures.ContainsKey(index)) return;
        var info=_source.Pictures[index];
        var pixels=new byte[info.Width*info.Height*4];
        for(int i=0;i<info.Indices.Length;i++)
        {
            Array.Copy(info.Palette,4*info.Indices[i],pixels,i*4,3);
            pixels[i*4+3]=255;
        }
        _pictures.Add(index,Texture(info.Width,info.Height,pixels));
    }

    internal void Click(bool right)
    {
        if(_wait) _wait=false;
        else _speed=Math.Clamp(_speed+(right?-1:1),0,Rates.Length-1);
    }
    public override void _GuiInput(InputEvent e)
    {
        if(e is InputEventMouseButton {Pressed:true} button && (button.ButtonIndex is MouseButton.Left or MouseButton.Right))
        { Click(button.ButtonIndex==MouseButton.Right); AcceptEvent(); }
    }
    public override void _Process(double delta)
    {
        if(_finished || _wait) return;
        if(_fade>0)
        {
            double old=_fade;
            _fade=Math.Max(0,_fade-delta);
            if(old>.75 && _fade<=.75)
            {
                _lines.Clear();
                ShowPicture(_actions[_index-1][1]);
            }
            QueueRedraw();
            return;
        }
        if(_speed==0) return;
        if(_remaining>0)
        {
            _fraction+=delta*Rates[_speed];
            int pixels=Math.Min(_remaining,(int)_fraction);
            if(pixels==0) return;
            _fraction-=pixels;
            _remaining-=pixels;
            for(int i=_lines.Count-1;i>=0;i--)
            {
                var line=_lines[i] with {Y=_lines[i].Y-pixels};
                if(line.Y+_source.Fonts[line.Font].Height<0) _lines.RemoveAt(i);
                else _lines[i]=line;
            }
            QueueRedraw();
            return;
        }
        if(_index==_actions.Length) { _finished=true; _finish(); return; }
        var a=_actions[_index++];
        switch(a[0])
        {
            case 2: _fade=1.5;break;
            case 1: _wait=true;break;
            case 0:
                if(a[2]>=0) _lines.Add(new(a[4],199,a[3],_source.Texts[a[2]]));
                _remaining=a[5];break;
        }
        QueueRedraw();
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(0,0,320,200),Colors.Black);
        if(_picture>=0)
        {
            var tex=_pictures[_picture];
            DrawTexture(tex,((Size-tex.GetSize())/2).Floor());
        }
        foreach(var line in _lines)
        {
            int x=line.X;
            var font=_source.Fonts[line.Font];
            var size=new Vector2(font.Width,font.Height);
            foreach(char ch in line.Text)
            {
                int g=ch-32;
                if((uint)g>=font.Advances.Length) continue;
                if(g>0) DrawTextureRectRegion(_fonts[line.Font],new Rect2(new Vector2(x,line.Y),size),
                    new Rect2(new Vector2(g%16*font.Width,g/16*font.Height),size));
                x+=font.Advances[g];
            }
        }
        if(_fade>0) DrawRect(new Rect2(0,0,320,200),new Color(0,0,0,(float)(1-Math.Abs(_fade-.75)/.75)));
    }
    public override void _ExitTree()
    {
        foreach(var atlas in _fonts) atlas.Dispose();
        foreach(var tex in _pictures.Values) tex.Dispose();
    }
}
