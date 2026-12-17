using Godot;
using static Interface;

public partial class Expedition
{
    Control _instruments=null!;
    BearingStrip _compass=null!;
    Label _clockText=null!, _placeText=null!;
    int _hudMap=-1, _hudSlot=-1;

    float ExplorationHeading => AtHouse ? House.Facing*Mathf.Pi/2 :
        InWorld ? World!.Heading : InTown ? Town!.Heading : Cellar.Heading;

    void BuildInstruments()
    {
        _instruments=new Control{Name="ExplorationInstruments",MouseFilter=MouseFilterEnum.Ignore};
        AddChild(_instruments);
        _instruments.SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide);
        _instruments.OffsetLeft=0; _instruments.OffsetTop=0; _instruments.OffsetBottom=26;
        // Full-width flush-top translucent smoked bar extending cleanly across the entire top edge
        var barBg=new Panel{Name="TopBarBackground",MouseFilter=MouseFilterEnum.Ignore};
        var barStyle=new StyleBoxFlat{
            BgColor=new Color(.035f,.040f,.048f,.50f),
            BorderColor=new Color(.68f,.61f,.45f,.24f),
            BorderWidthBottom=1
        };
        barBg.AddThemeStyleboxOverride("panel",barStyle);
        _instruments.AddChild(barBg);
        barBg.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var hudText=new Color(.84f,.81f,.73f,.90f);
        Label Caption(string name)
        {
            var label=new Label{Name=name,VerticalAlignment=VerticalAlignment.Center,MouseFilter=MouseFilterEnum.Ignore,
                TextOverrunBehavior=TextServer.OverrunBehavior.TrimEllipsis};
            _instruments.AddChild(label);
            var back=new StyleBoxFlat{BgColor=new Color(0,0,0,0),ContentMarginLeft=6,ContentMarginRight=6};
            label.AddThemeStyleboxOverride("normal",back);
            label.AddThemeColorOverride("font_color",hudText);
            label.AddThemeFontSizeOverride("font_size",14);
            label.OffsetTop=0; label.OffsetBottom=25;
            return label;
        }
        _placeText=Caption("PlaceName");
        _placeText.OffsetLeft=4;
        _compass=new BearingStrip{Name="Compass",MouseFilter=MouseFilterEnum.Ignore,ClipContents=true};
        _instruments.AddChild(_compass);
        _compass.AnchorLeft=_compass.AnchorRight=.5f; _compass.OffsetLeft=-104; _compass.OffsetRight=104;
        _compass.OffsetTop=0; _compass.OffsetBottom=25;
        _clockText=Caption("Clock");
        _clockText.AnchorLeft=_clockText.AnchorRight=1;
        _clockText.OffsetLeft=-120; _clockText.OffsetRight=-58;
        _clockText.HorizontalAlignment=HorizontalAlignment.Center;
        UpdateInstruments();
    }

    void UpdateInstruments()
    {
        _instruments.Visible=(Page=="" || _storySpinning) && !CombatActive;
        if (!_instruments.Visible) return;
        if (_hudMap!=MapId)
        {
            _hudMap=MapId;
            _placeText.Text=Items.Title(WorldAtlas.Find(MapId)?.Name??"");
            _placeText.OffsetRight=6+Mathf.Min(235,_placeText.GetThemeFont("font").GetStringSize(_placeText.Text,fontSize:14).X+18);
        }
        _compass.Visible=Journal.Travel.IsActive(132);
        if (_compass.Visible) _compass.SetHeading(ExplorationHeading);
        _clockText.Visible=Journal.Travel.IsActive(137);
        int slot=Journal.Party.TimeSlot;
        if (_clockText.Visible && _hudSlot!=slot)
        {
            _hudSlot=slot;
            _clockText.Text=$"{slot/12:00}:{slot%12*5:00}";
        }
    }
}

internal partial class BearingStrip : Control
{
    static readonly string[] EnglishBearings=["N","NE","E","SE","S","SW","W","NW"];
    static readonly string[] GermanBearings=["N","NO","O","SO","S","SW","W","NW"];
    internal static string Bearing(int point)=>(GameText.German ? GermanBearings : EnglishBearings)[point];
    internal float Degrees {get; private set;}=float.NaN;

    internal void SetHeading(float radians)
    {
        float degrees=Mathf.PosMod(Mathf.RadToDeg(radians),360f);
        if (Mathf.IsEqualApprox(degrees,Degrees)) return;
        Degrees=degrees;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (!float.IsFinite(Degrees)) return;
        // Darker smoked backing band behind the compass (softly tapered at left/right edges)
        // so white cardinal marks and tick lines stand out sharply against any sky or town wall.
        const float fade = 18f;
        int steps = 9;
        for (int s = 0; s < steps; s++)
        {
            float t = (s + 0.5f) / steps;
            float alpha = 0.78f * t * t * (3f - 2f * t);
            float seg = fade / steps;
            var col = new Color(.014f, .017f, .024f, alpha);
            DrawRect(new Rect2(s * seg, 0, seg + 0.5f, Size.Y), col);
            DrawRect(new Rect2(Size.X - (s + 1) * seg, 0, seg + 0.5f, Size.Y), col);
        }
        DrawRect(new Rect2(fade, 0, Size.X - fade * 2f, Size.Y), new Color(.014f, .017f, .024f, .78f));

        float middle=Size.X*.5f;
        int tick=Mathf.FloorToInt(Degrees/15);
        var font=GetThemeDefaultFont();
        var mainCol=new Color(.96f,.94f,.88f,.98f);
        var subCol=new Color(.82f,.80f,.74f,.88f);
        var tickCol=new Color(.86f,.84f,.78f,.84f);
        var outlineCol=new Color(0f,0f,0f,.90f);
        for (int i=tick-5;i<=tick+5;i++)
        {
            float x=Mathf.Round(middle+(15*i-Degrees)*(Size.X-24f)/140f);
            if (x < 10f || x > Size.X - 10f) continue;
            if (i%3!=0)
            {
                DrawRect(new Rect2(x+1,17,1,4),outlineCol);
                DrawRect(new Rect2(x,16,1,4),tickCol);
                continue;
            }
            int point=Mathf.PosMod(i/3,8);
            string label=Bearing(point);
            DrawStringOutline(font,new Vector2(x-16,15),label,HorizontalAlignment.Center,32,12,2,outlineCol);
            DrawString(font,new Vector2(x-16,15),label,HorizontalAlignment.Center,32,12,point%2==0?mainCol:subCol);
            DrawRect(new Rect2(x+1,18,1,4),outlineCol);
            DrawRect(new Rect2(x,17,1,4),new Color(Gold.R,Gold.G,Gold.B,.92f));
        }
        DrawColoredPolygon([new(middle-3.5f,24),new(middle,19.5f),new(middle+3.5f,24)],new Color(Gold.R,Gold.G,Gold.B,.96f));
    }
    internal bool DrawCompassBg=false;
}
