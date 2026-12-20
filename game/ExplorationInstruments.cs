using System;
using Godot;
using static Interface;

public partial class Expedition
{
    Control _instruments=null!;
    BearingStrip _compass=null!;
    ActiveLightIndicator _lightHud=null!;
    MonsterEyeIndicator _monsterEyeHud=null!;
    Label _clockText=null!, _placeText=null!;
    int _hudMap=-1, _hudSlot=-1;

    float ExplorationHeading => AtHouse ? House.Facing*Mathf.Pi/2 :
        InWorld ? World!.Heading : InTown ? Town!.Heading : Cellar.Heading;

    bool InstrumentHudHit(Vector2 point) =>
        (_lightHud != null && _lightHud.IsVisibleInTree() && _lightHud.GetGlobalRect().HasPoint(point)) ||
        (_monsterEyeHud != null && _monsterEyeHud.IsVisibleInTree() && _monsterEyeHud.GetGlobalRect().HasPoint(point));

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

        _lightHud=new ActiveLightIndicator{Name="ActiveLightHud",MouseFilter=MouseFilterEnum.Stop,Visible=false};
        _instruments.AddChild(_lightHud);
        _lightHud.AnchorLeft=_lightHud.AnchorRight=.5f;
        _lightHud.OffsetTop=1; _lightHud.OffsetBottom=25;

        _monsterEyeHud=new MonsterEyeIndicator{Name="MonsterEyeHud",MouseFilter=MouseFilterEnum.Stop,Visible=false};
        _instruments.AddChild(_monsterEyeHud);
        _monsterEyeHud.AnchorLeft=_monsterEyeHud.AnchorRight=.5f;
        _monsterEyeHud.OffsetTop=1; _monsterEyeHud.OffsetBottom=25;

        _clockText=Caption("Clock");
        _clockText.AnchorLeft=_clockText.AnchorRight=1;
        _clockText.OffsetLeft=-120; _clockText.OffsetRight=-58;
        _clockText.HorizontalAlignment=HorizontalAlignment.Center;
        UpdateInstruments();
    }

    void LayoutTopIndicators(bool compassVisible, bool lightVisible, bool eyeVisible)
    {
        const float badgeW = 30f;
        const float compassEdge = 104f;
        const float gap = 6f;
        if (compassVisible)
        {
            _lightHud.OffsetLeft = -(compassEdge + gap + badgeW);
            _lightHud.OffsetRight = -(compassEdge + gap);
            _monsterEyeHud.OffsetLeft = compassEdge + gap;
            _monsterEyeHud.OffsetRight = compassEdge + gap + badgeW;
            return;
        }
        if (lightVisible && eyeVisible)
        {
            _lightHud.OffsetLeft = -(gap * 0.5f + badgeW);
            _lightHud.OffsetRight = -(gap * 0.5f);
            _monsterEyeHud.OffsetLeft = gap * 0.5f;
            _monsterEyeHud.OffsetRight = gap * 0.5f + badgeW;
        }
        else if (lightVisible)
        {
            _lightHud.OffsetLeft = -badgeW * 0.5f;
            _lightHud.OffsetRight = badgeW * 0.5f;
        }
        else if (eyeVisible)
        {
            _monsterEyeHud.OffsetLeft = -badgeW * 0.5f;
            _monsterEyeHud.OffsetRight = badgeW * 0.5f;
        }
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

        int lightLevel=Journal.BuffLevel(0);
        double lightRemaining=lightLevel>0 ? Math.Max(0,Journal.BuffExpiry[0]-Journal.Party.Elapsed) : 0;
        _lightHud.UpdateState(lightLevel,lightRemaining);

        bool eyeActive=Journal.Travel.IsActive(386);
        _monsterEyeHud.UpdateState(eyeActive,MonsterWatching);

        LayoutTopIndicators(_compass.Visible,_lightHud.Visible,_monsterEyeHud.Visible);

        _clockText.Visible=Journal.Travel.IsActive(137);
        int slot=Journal.Party.TimeSlot;
        if (_clockText.Visible && _hudSlot!=slot)
        {
            _hudSlot=slot;
            _clockText.Text=$"{slot/12:00}:{slot%12*5:00}";
        }
    }
}

internal partial class ActiveLightIndicator : Control
{
    internal int LightLevel { get; private set; }
    internal float FillRatio { get; private set; }
    float _peakSlots;
    float _drawnFill = -1f;
    int _drawnLevel = -1;
    int _tipLevel = -1;
    int _tipMinutes = -1;
    bool _tipGerman;

    internal void UpdateState(int level, double remainingUnits)
    {
        bool active = level > 0 && remainingUnits > 0.001;
        Visible = active;
        if (!active)
        {
            LightLevel = 0;
            FillRatio = 0f;
            _peakSlots = 0f;
            _drawnLevel = 0;
            _drawnFill = 0f;
            return;
        }
        double slots = remainingUnits / 8.0;
        float expectedPeak = level switch
        {
            1 => slots <= 30.1 ? 30f : slots <= 60.1 ? 60f : Math.Min(200f, (float)slots),
            2 => Math.Max(120f, Math.Min(200f, (float)slots)),
            _ => Math.Max(180f, Math.Min(200f, (float)slots))
        };
        if (_peakSlots <= 0f || level > LightLevel || slots > _peakSlots + 0.05)
            _peakSlots = MathF.Max(expectedPeak, (float)Math.Min(200.0, slots));

        LightLevel = level;
        FillRatio = Math.Clamp((float)(slots / Math.Max(1f, _peakSlots)), 0f, 1f);

        int totalMinutes = Math.Max(1, Mathf.CeilToInt((float)(remainingUnits * 5.0 / 8.0)));
        if (_tipLevel != level || _tipMinutes != totalMinutes || _tipGerman != GameText.German)
        {
            _tipLevel = level;
            _tipMinutes = totalMinutes;
            _tipGerman = GameText.German;
            int hours = totalMinutes / 60;
            int mins = totalMinutes % 60;
            TooltipText = hours > 0
                ? GameText.F($"Light (Lv {level}) · {hours}h {mins:00}m left")
                : GameText.F($"Light (Lv {level}) · {mins}m left");
        }

        if (_drawnLevel != LightLevel || MathF.Abs(FillRatio - _drawnFill) >= 0.008f)
        {
            _drawnLevel = LightLevel;
            _drawnFill = FillRatio;
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        if (LightLevel <= 0) return;
        float w = Size.X, h = Size.Y;
        float cx = w * 0.5f;
        bool strong = LightLevel >= 2;
        bool radiant = LightLevel >= 3;

        // Dusk Stone recessed badge frame matching the top HUD bar
        var bgCol = new Color(0.025f, 0.030f, 0.040f, 0.88f);
        var borderCol = radiant ? new Color(0.95f, 0.82f, 0.46f, 0.78f)
            : strong ? new Color(0.86f, 0.72f, 0.42f, 0.68f)
            : new Color(0.74f, 0.63f, 0.41f, 0.56f);
        DrawRect(new Rect2(0, 0, w, h), bgCol);
        DrawRect(new Rect2(0.5f, 0.5f, w - 1f, h - 1f), borderCol, false, 1f);
        DrawLine(new Vector2(1.5f, 1.5f), new Vector2(w - 1.5f, 1.5f), new Color(1f, 0.94f, 0.78f, 0.14f), 1f);

        // Warm radial halo behind the flame (scales with Light level 1..3)
        float glowR = radiant ? 9.2f : strong ? 8.0f : 6.6f;
        float glowA = radiant ? 0.30f : strong ? 0.22f : 0.15f;
        DrawCircle(new Vector2(cx, 8.8f), glowR, new Color(1.0f, 0.72f, 0.24f, glowA));
        DrawCircle(new Vector2(cx, 8.8f), glowR * 0.58f, new Color(1.0f, 0.88f, 0.45f, glowA * 1.1f));

        // Subtle cardinal sparkle rays for stronger light spells (Lv 2 / Lv 3)
        if (strong)
        {
            var rayCol = new Color(1.0f, 0.90f, 0.56f, radiant ? 0.68f : 0.42f);
            float rayLen = radiant ? 4.2f : 3.0f;
            DrawLine(new Vector2(cx - 5.2f, 8.5f), new Vector2(cx - 5.2f - rayLen, 8.5f), rayCol, 1f, true);
            DrawLine(new Vector2(cx + 5.2f, 8.5f), new Vector2(cx + 5.2f + rayLen, 8.5f), rayCol, 1f, true);
            if (radiant)
            {
                DrawLine(new Vector2(cx - 4.2f, 4.8f), new Vector2(cx - 6.8f, 2.6f), rayCol, 1f, true);
                DrawLine(new Vector2(cx + 4.2f, 4.8f), new Vector2(cx + 6.8f, 2.6f), rayCol, 1f, true);
            }
        }

        // Compact bronze torch/candle sconce base under the flame
        DrawRect(new Rect2(cx - 2.5f, 13.4f, 5f, 1.6f), new Color(0.62f, 0.50f, 0.30f, 0.95f));
        DrawRect(new Rect2(cx - 1.5f, 15.0f, 3f, 2.3f), new Color(0.42f, 0.32f, 0.20f, 0.95f));

        // Sculpted outer, middle, and incandescent core teardrop flame
        Vector2[] outerFlame =
        [
            new(cx, 2.4f),
            new(cx + 2.5f, 5.8f),
            new(cx + 3.9f, 9.6f),
            new(cx + 2.7f, 12.9f),
            new(cx, 13.7f),
            new(cx - 2.7f, 12.9f),
            new(cx - 3.9f, 9.6f),
            new(cx - 2.5f, 5.8f)
        ];
        DrawColoredPolygon(outerFlame, new Color(0.95f, 0.52f, 0.14f, 0.98f));

        Vector2[] midFlame =
        [
            new(cx, 4.2f),
            new(cx + 1.8f, 7.1f),
            new(cx + 2.6f, 10.1f),
            new(cx + 1.6f, 12.6f),
            new(cx, 13.2f),
            new(cx - 1.6f, 12.6f),
            new(cx - 2.6f, 10.1f),
            new(cx - 1.8f, 7.1f)
        ];
        DrawColoredPolygon(midFlame, new Color(1.0f, 0.82f, 0.28f, 0.98f));

        Vector2[] coreFlame =
        [
            new(cx, 7.2f),
            new(cx + 1.2f, 9.8f),
            new(cx + 0.9f, 12.2f),
            new(cx, 12.8f),
            new(cx - 0.9f, 12.2f),
            new(cx - 1.2f, 9.8f)
        ];
        DrawColoredPolygon(coreFlame, new Color(1.0f, 0.97f, 0.84f, 1.0f));

        // Compact remaining-duration bar directly beneath the flame
        float barX = 3f, barW = w - 6f, barY = h - 5f, barH = 3f;
        DrawRect(new Rect2(barX - 0.5f, barY - 0.5f, barW + 1f, barH + 1f), new Color(0.06f, 0.07f, 0.09f, 0.96f));
        float fillW = MathF.Max(2f, barW * FillRatio);
        Color fillCol = FillRatio > 0.40f ? new Color(0.94f, 0.77f, 0.34f, 0.98f)
            : FillRatio > 0.18f ? new Color(0.92f, 0.54f, 0.18f, 0.98f)
            : new Color(0.88f, 0.28f, 0.18f, 0.98f);
        Color hiCol = FillRatio > 0.40f ? new Color(1.0f, 0.92f, 0.66f, 0.85f)
            : FillRatio > 0.18f ? new Color(1.0f, 0.76f, 0.44f, 0.82f)
            : new Color(1.0f, 0.54f, 0.42f, 0.82f);
        DrawRect(new Rect2(barX, barY, fillW, barH), fillCol);
        DrawRect(new Rect2(barX, barY, fillW, 1f), hiCol);
    }
}

internal partial class MonsterEyeIndicator : Control
{
    internal bool Alert { get; private set; }
    bool _drawnAlert;
    bool _drawnOnce;
    bool _tipAlert;
    bool _tipSet;
    bool _tipGerman;
    ulong _lastPulseMs;

    internal void UpdateState(bool active, bool monsterWatching)
    {
        Visible = active;
        Alert = active && monsterWatching;
        if (!active)
        {
            _drawnOnce = false;
            return;
        }
        if (!_tipSet || _tipAlert != Alert || _tipGerman != GameText.German)
        {
            _tipSet = true;
            _tipAlert = Alert;
            _tipGerman = GameText.German;
            TooltipText = Alert
                ? GameText.T("Monster Eye · A monster sees you!")
                : GameText.T("Monster Eye · No monsters see you");
        }
        if (!_drawnOnce || _drawnAlert != Alert)
        {
            _drawnOnce = true;
            _drawnAlert = Alert;
            _lastPulseMs = Time.GetTicksMsec();
            QueueRedraw();
        }
        else if (Alert)
        {
            ulong now = Time.GetTicksMsec();
            if (now - _lastPulseMs >= 50)
            {
                _lastPulseMs = now;
                QueueRedraw();
            }
        }
    }

    public override void _Draw()
    {
        float w = Size.X, h = Size.Y;
        float cx = w * 0.5f, cy = h * 0.5f;

        if (!Alert)
        {
            // Calm closed eye inside Dusk Stone badge
            DrawRect(new Rect2(0, 0, w, h), new Color(0.025f, 0.030f, 0.040f, 0.86f));
            DrawRect(new Rect2(0.5f, 0.5f, w - 1f, h - 1f), new Color(0.62f, 0.57f, 0.46f, 0.48f), false, 1f);
            DrawLine(new Vector2(1.5f, 1.5f), new Vector2(w - 1.5f, 1.5f), new Color(1f, 0.94f, 0.78f, 0.10f), 1f);

            // Subtle closed upper-eyelid contour
            Vector2[] lidFill =
            [
                new(5.2f, cy - 0.5f),
                new(9.5f, cy - 4.4f),
                new(cx, cy - 5.4f),
                new(w - 9.5f, cy - 4.4f),
                new(w - 5.2f, cy - 0.5f),
                new(w - 9.5f, cy + 2.2f),
                new(cx, cy + 3.0f),
                new(9.5f, cy + 2.2f)
            ];
            DrawColoredPolygon(lidFill, new Color(0.13f, 0.14f, 0.17f, 0.92f));

            // Faint upper brow line
            Vector2[] brow =
            [
                new(6.0f, cy - 2.0f),
                new(10.0f, cy - 4.8f),
                new(cx, cy - 5.6f),
                new(w - 10.0f, cy - 4.8f),
                new(w - 6.0f, cy - 2.0f)
            ];
            DrawPolyline(brow, new Color(0.46f, 0.44f, 0.39f, 0.70f), 1.0f, true);

            // Crisp closed eyelid seam curving gently downward
            Vector2[] seam =
            [
                new(4.8f, cy - 0.5f),
                new(8.8f, cy + 1.8f),
                new(cx, cy + 2.8f),
                new(w - 8.8f, cy + 1.8f),
                new(w - 4.8f, cy - 0.5f)
            ];
            DrawPolyline(seam, new Color(0.68f, 0.65f, 0.57f, 0.92f), 1.6f, true);

            // Three tiny calm eyelash ticks beneath the closed crease
            var lashCol = new Color(0.54f, 0.51f, 0.44f, 0.78f);
            DrawLine(new Vector2(cx - 4.5f, cy + 2.0f), new Vector2(cx - 5.4f, cy + 4.0f), lashCol, 1.1f, true);
            DrawLine(new Vector2(cx, cy + 2.8f), new Vector2(cx, cy + 4.9f), lashCol, 1.1f, true);
            DrawLine(new Vector2(cx + 4.5f, cy + 2.0f), new Vector2(cx + 5.4f, cy + 4.0f), lashCol, 1.1f, true);
            return;
        }

        // Open / Alert Monster Eye with subtle rhythmic glow pulse
        float pulse = 0.5f + 0.5f * MathF.Sin(Time.GetTicksMsec() * 0.006f);
        DrawRect(new Rect2(0, 0, w, h), new Color(0.15f + 0.04f * pulse, 0.042f, 0.032f, 0.94f));
        DrawRect(new Rect2(0.5f, 0.5f, w - 1f, h - 1f), new Color(0.98f, 0.54f + 0.18f * pulse, 0.20f, 0.88f + 0.10f * pulse), false, 1.2f);

        // Warm alert radial aura
        DrawCircle(new Vector2(cx, cy), 10.0f, new Color(1.0f, 0.34f, 0.10f, 0.20f + 0.12f * pulse));

        // Wide-open almond sclera
        Vector2[] eyeOutline =
        [
            new(3.8f, cy),
            new(8.2f, cy - 4.8f),
            new(cx, cy - 6.4f),
            new(w - 8.2f, cy - 4.8f),
            new(w - 3.8f, cy),
            new(w - 8.2f, cy + 4.8f),
            new(cx, cy + 6.4f),
            new(8.2f, cy + 4.8f)
        ];
        DrawColoredPolygon(eyeOutline, new Color(0.96f, 0.91f, 0.78f, 0.98f));

        // Glowing amber-crimson iris
        DrawCircle(new Vector2(cx, cy), 4.8f, new Color(0.84f, 0.24f, 0.09f, 0.98f));
        DrawCircle(new Vector2(cx, cy), 3.6f, new Color(1.0f, 0.68f, 0.16f, 0.98f));

        // Vertical reptilian slit pupil
        Vector2[] pupil =
        [
            new(cx, cy - 4.1f),
            new(cx + 1.35f, cy),
            new(cx, cy + 4.1f),
            new(cx - 1.35f, cy)
        ];
        DrawColoredPolygon(pupil, new Color(0.08f, 0.03f, 0.02f, 1.0f));

        // Crisp sclera rim outline (closes cleanly around the open almond)
        Vector2[] rimClosed = [.. eyeOutline, eyeOutline[0]];
        DrawPolyline(rimClosed, new Color(0.96f, 0.56f, 0.18f, 0.95f), 1.3f, true);

        // Bright specular catchlight
        DrawCircle(new Vector2(cx + 1.9f, cy - 1.9f), 1.15f, new Color(1.0f, 0.98f, 0.90f, 0.96f));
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
