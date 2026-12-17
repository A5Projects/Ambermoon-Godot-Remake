using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;
using static Interface;

public partial class Expedition
{
    internal void OpenAutomap()
    {
        if (!FirstPerson)
        {
            Notify("Local map is only available in towns and dungeons.");
            return;
        }
        int id = MapId;
        var map = Journal.Events.Apply(WorldAtlas.Map(id));
        var lab = WorldAtlas.Read<WorldLab>($"labs/{map.Labdata}-{map.Palette}.json");
        var walls = lab.Walls.ToDictionary(w => w.Index);
        var discovered = map.GotoPoints.Where(p => Journal.TravelPoints.Contains(id, p)).ToArray();
        var feet = CurrentFeet;
        var cell = (Vector2I)feet.Floor();
        float heading = ExplorationHeading;

        string mapTitle = Items.Title(map.Name);
        var (stage, stageW, stageH, _) = BeginStoneOverlay(
            "automap",
            "Local map",
            mapTitle,
            onRailPick: memberId => SelectMember(memberId),
            activeRailId: SelectedMemberId,
            showFundsInTopBar: false,
            onResize: OpenAutomap);

        const int pad = 10, gap = 8;
        int legendW = Math.Clamp((int)(stageW * 0.30f), 252, 286);
        int mapPanelW = stageW - pad * 2 - legendW - gap;
        int panelH = stageH - pad * 2;

        // Left Dusk Stone map panel
        var mapPanel = StoneUi.Panel(stage, pad, pad, mapPanelW, panelH, inset: false, brass: true);
        StoneUi.Heading(mapPanel, mapTitle, 16, 12, mapPanelW - (map.GotoPoints.Length > 0 ? 236 : 32), 24, 14, StoneUi.Amber, translate: false);
        if (map.GotoPoints.Length > 0)
        {
            StoneUi.Body(mapPanel, GameText.F($"Travel points {discovered.Length}/{map.GotoPoints.Length}"),
                mapPanelW - 220, 14, 204, 22, 12, StoneUi.Sage, wrap: false, translate: false, align: HorizontalAlignment.Right);
        }
        StoneUi.Rule(mapPanel, 16, 40, mapPanelW - 32);

        var mapWell = StoneUi.Well(mapPanel, 14, 48, mapPanelW - 28, panelH - 62);
        var canvas = Put(mapWell, new AutomapCanvas(), 4, 4, mapPanelW - 36, panelH - 70);
        canvas.Name = "AutomapCanvas";

        // Right Dusk Stone legend & position sidebar
        var legend = StoneUi.Panel(stage, pad + mapPanelW + gap, pad, legendW, panelH, inset: false, brass: true);
        StoneUi.Heading(legend, "Legend", 16, 12, legendW - 32, 24, 14, StoneUi.Amber, align: HorizontalAlignment.Center);
        StoneUi.Rule(legend, 16, 40, legendW - 32);

        (string Icon, string Label, Color TextColor)[] legendRows = [
            ("Riddlemouth", "Riddlemouth", StoneUi.Ivory),
            ("Teleport", "Teleporter", StoneUi.Ivory),
            ("DoorClosed", "Door", StoneUi.Ivory),
            ("ChestClosed", GameText.German ? "Truhe" : "Chest", StoneUi.Ivory),
            ("Spinner", "Spinner", StoneUi.Ivory),
            ("Merchant", "Merchant", StoneUi.Ivory),
            ("Inn", "Inn", StoneUi.Ivory),
            ("Exit", "Exit", StoneUi.Ivory),
            ("Special", "Special", StoneUi.Ivory),
            ("GotoPoint", "Travel point", StoneUi.Amber),
        ];
        int rowH = Math.Clamp((panelH - 256) / legendRows.Length, 23, 28);
        int legH = rowH * legendRows.Length + 12;
        var legWell = StoneUi.Well(legend, 14, 48, legendW - 28, legH);
        for (int i = 0; i < legendRows.Length; i++)
        {
            var row = legendRows[i];
            int y = 6 + i * rowH;
            var iconTex = AutomapIcons.Frame(row.Icon, 0);
            if (iconTex != null)
                InventorySurface.Image(legWell, iconTex, 10, y + (rowH - 20) / 2, 20, 20);
            StoneUi.Body(legWell, row.Label, 38, y, legendW - 76, rowH, 13, row.TextColor,
                wrap: false, valign: VerticalAlignment.Center);
        }

        int posY = 48 + legH + 8;
        const int posH = 64;
        var posWell = StoneUi.Well(legend, 14, posY, legendW - 28, posH);
        StoneUi.Heading(posWell, "Position", 12, 8, legendW - 96, 20, 14, StoneUi.Amber);
        var posLbl = StoneUi.Body(posWell, $"X:{cell.X + 1:00}  Y:{cell.Y + 1:00}", 12, 34, legendW - 96, 22, 13,
            StoneUi.Ivory, wrap: false, translate: false);
        posLbl.Name = "AutomapPosition";

        // Blue directional player pin beside coordinates (just like OG)
        int dir8 = AutomapCanvas.HeadingToDir8(heading);
        var pinBottom = AutomapIcons.Frame("PinLowerHalf", 0);
        var pinTop = AutomapIcons.Frame(AutomapCanvas.PinDirName(dir8), 0);
        if (pinTop != null) InventorySurface.Image(posWell, pinTop, legendW - 76, 4, 34, 34);
        if (pinBottom != null) InventorySurface.Image(posWell, pinBottom, legendW - 76, 28, 34, 34);

        int statusY = posY + posH + 8;
        int statusH = Math.Max(48, panelH - statusY - 56);
        var statusWell = StoneUi.Well(legend, 14, statusY, legendW - 28, statusH);
        string defaultHint = discovered.Length > 0
            ? GameText.T("Click a glowing travel point to fast travel.")
            : GameText.T("Scroll to zoom · Drag to pan");
        var status = StoneUi.Body(statusWell, defaultHint, 10, 8, legendW - 48, statusH - 16, 12,
            StoneUi.Sage, wrap: true, translate: false);
        status.Name = "AutomapStatus";

        string mapKey = _preferences.Bindings.PrimaryLabel(BindAction.Automap);
        StoneUi.BarButton(legend, "Leave", 14, panelH - 48, legendW - 28, 36, ReturnFromMenuPage,
            name: "Leave", iconUiName: "exit", tip: GameText.F($"Close ({mapKey} / Esc)"), fontSize: 13);

        // Build per-tile icon grid for explored tiles
        var markers = new string?[map.Width * map.Height];
        var wallGrid = new bool[map.Width * map.Height];
        var exploredGrid = new bool[map.Width * map.Height];
        var revealed = new HashSet<Vector2I>();
        for (int y = 0; y < map.Height; y++)
        for (int x = 0; x < map.Width; x++)
        {
            int idx = x + y * map.Width;
            bool seen = Journal.Automap.Explored(id, x, y) || (x == cell.X && y == cell.Y);
            exploredGrid[idx] = seen;
            if (!seen) continue;
            revealed.Add(new(x, y));

            int kind = map.Kind[idx];
            string? icon = null;
            if (kind == 3)
            {
                wallGrid[idx] = true;
            }
            else if (kind == 2 && walls.TryGetValue(map.Element[idx], out var w))
            {
                switch (w.AutomapType)
                {
                    case "Wall": wallGrid[idx] = true; break;
                    case "Riddlemouth": wallGrid[idx] = true; icon = "Riddlemouth"; break;
                    case "Door": wallGrid[idx] = true; icon = "DoorClosed"; break;
                    case "DoorOpen": wallGrid[idx] = true; icon = "DoorOpen"; break;
                    case "Exit": wallGrid[idx] = true; icon = "Exit"; break;
                    case "Chest": icon = "ChestClosed"; break;
                    case "ChestOpened": icon = "ChestOpen"; break;
                }
            }

            var ev = WorldAtlas.EventAt(id, new(x, y), Journal.Events);
            if (ev != null)
            {
                string? evIcon = ev.Type switch
                {
                    "EnterPlace" => ev.PlaceType == "Inn" ? "Inn" : "Merchant",
                    "Riddlemouth" => "Riddlemouth",
                    "Spinner" => "Spinner",
                    "Trap" => "Trap",
                    "Chest" => (ev.RealChestIndex > 0 && Journal.Locks.ChestOpen(ev.RealChestIndex) && IsChestEmpty(ev.ChestIndex))
                        ? "ChestOpen" : "ChestClosed",
                    "Door" => Journal.Locks.DoorOpen(ev.DoorIndex) ? "DoorOpen" : "DoorClosed",
                    "Teleport" => icon is "DoorClosed" or "DoorOpen" or "Exit" ? icon : "Teleport",
                    "Action" or "Question" or "ChangeTile" => icon ?? "Special",
                    _ => null,
                };
                if (evIcon != null) icon = evIcon;
            }

            if (icon == null && Journal.Spoils.At(id, new(x, y)) != null)
                icon = "Pile";

            markers[idx] = icon;
        }

        // Overlay active NPCs / monsters standing on explored tiles
        int slot = Journal.Party.TimeSlot;
        var actors = new List<(Vector2 Pos, string Icon)>();
        if (InTown && Town?.People != null)
        {
            foreach (var r in Town.People.Residents)
            {
                var c = (Vector2I)r.Feet.Floor();
                if (revealed.Contains(c)) actors.Add((r.Feet, "Person"));
            }
        }
        else
        {
            foreach (var actor in map.ActiveActors)
            {
                var pos = actor.At(slot);
                if (!revealed.Contains(pos)) continue;
                if (actor.Type is "NPC" or "PartyMember") actors.Add((new Vector2(pos.X + .5f, pos.Y + .5f), "Person"));
                else if (actor.Type == "Monster") actors.Add((new Vector2(pos.X + .5f, pos.Y + .5f), "Monster"));
            }
        }

        canvas.Setup(map.Width, map.Height, exploredGrid, wallGrid, markers, actors, discovered, feet, heading,
            hover =>
            {
                if (hover == null)
                {
                    status.Text = defaultHint;
                    status.AddThemeColorOverride("font_color", StoneUi.Sage);
                }
                else
                {
                    bool here = cell == new Vector2I(hover.X - 1, hover.Y - 1);
                    status.Text = here
                        ? $"{Items.Title(hover.Name)}\n{GameText.T("You are already here.")}"
                        : $"{Items.Title(hover.Name)}\n({hover.X}, {hover.Y})";
                    status.AddThemeColorOverride("font_color", here ? StoneUi.Muted : StoneUi.Amber);
                }
            },
            clicked =>
            {
                if (!TryFastTravel(clicked, out string err))
                {
                    status.Text = $"{Items.Title(clicked.Name)}\n{err}";
                    status.AddThemeColorOverride("font_color", StoneUi.Warn);
                }
            });
    }

    bool IsChestEmpty(int chestId)
    {
        if (!Items.Catalog.Chests.ContainsKey(chestId)) return false;
        var stock = Journal.Inventory.Chest(chestId);
        return stock.Gold == 0 && stock.Food == 0 && stock.Slots.All(s => s.Empty);
    }
}

internal static class AutomapIcons
{
    static Texture2D? _sheet;
    static Dictionary<string, int[]>? _rects;
    static Texture2D Sheet => _sheet ??= GD.Load<Texture2D>("res://art/interface/automap_icons.png");
    static Dictionary<string, int[]> Rects => _rects ??= JsonSerializer.Deserialize<Dictionary<string, int[]>>(
        FileAccess.GetFileAsString("res://art/interface/automap_icons.json"))!;

    internal static void Release()
    {
        _sheet = null;
        _rects = null;
    }

    internal static (Texture2D Sheet, Rect2 Region)? Region(string name, int frame)
    {
        if (!Rects.TryGetValue(name, out var r) || r.Length < 4) return null;
        int w = r[2], h = r[3];
        int frames = Math.Max(1, w / Math.Max(1, h));
        int f = ((frame % frames) + frames) % frames;
        int fw = w / frames;
        return (Sheet, new Rect2(r[0] + f * fw, r[1], fw, h));
    }

    internal static AtlasTexture? Frame(string name, int frame)
    {
        if (Region(name, frame) is not var (sheet, rect)) return null;
        return new AtlasTexture { Atlas = sheet, Region = rect };
    }
}

internal partial class AutomapCanvas : Control
{
    int _w, _h;
    bool[] _explored = [], _walls = [];
    string?[] _markers = [];
    List<(Vector2 Pos, string Icon)> _actors = [];
    WorldGoto[] _gotos = [];
    Vector2 _playerFeet;
    float _playerHeading;
    Action<WorldGoto?>? _onHover;
    Action<WorldGoto>? _onClick;
    WorldGoto? _hovered;
    float _zoom = 1f;
    Vector2 _pan = Vector2.Zero;
    bool _dragging;
    Vector2 _dragStart, _panStart;
    double _animTime;
    int _animTick = -1;

    internal static int HeadingToDir8(float radians) => Mathf.PosMod(Mathf.RoundToInt(radians / (Mathf.Pi / 4f)), 8);
    internal static string PinDirName(int dir8) => dir8 switch
    {
        0 => "PinDirectionUp",
        1 => "PinDirectionUpRight",
        2 => "PinDirectionRight",
        3 => "PinDirectionDownRight",
        4 => "PinDirectionDown",
        5 => "PinDirectionDownLeft",
        6 => "PinDirectionLeft",
        _ => "PinDirectionUpLeft",
    };

    internal void Setup(int width, int height, bool[] explored, bool[] walls, string?[] markers,
        List<(Vector2 Pos, string Icon)> actors, WorldGoto[] gotos, Vector2 feet, float heading,
        Action<WorldGoto?> onHover, Action<WorldGoto> onClick)
    {
        _w = width; _h = height;
        _explored = explored; _walls = walls; _markers = markers;
        _actors = actors; _gotos = gotos;
        _playerFeet = feet; _playerHeading = heading;
        _onHover = onHover; _onClick = onClick;
        _zoom = 1f; _pan = Vector2.Zero;
        MouseFilter = MouseFilterEnum.Stop;
        ClipContents = true;
        TextureFilter = TextureFilterEnum.Nearest;
        QueueRedraw();
    }

    float TileSize()
    {
        float pad = 16f;
        float fit = MathF.Min((Size.X - pad * 2f) / Math.Max(1, _w), (Size.Y - pad * 2f) / Math.Max(1, _h));
        return Math.Clamp(fit, 10f, 22f) * _zoom;
    }

    Vector2 MapOrigin(float tile)
    {
        float mw = _w * tile, mh = _h * tile;
        float ox = (Size.X - mw) * .5f + _pan.X;
        float oy = (Size.Y - mh) * .5f + _pan.Y;
        return new Vector2(Mathf.Round(ox), Mathf.Round(oy));
    }

    void ClampPan()
    {
        float tile = TileSize();
        float maxX = MathF.Max(0f, (_w * tile - Size.X) * .5f + 24f);
        float maxY = MathF.Max(0f, (_h * tile - Size.Y) * .5f + 24f);
        _pan = new Vector2(Math.Clamp(_pan.X, -maxX, maxX), Math.Clamp(_pan.Y, -maxY, maxY));
    }

    internal Rect2? GotoScreenRect(WorldGoto point)
    {
        float tile = TileSize();
        var orig = MapOrigin(tile);
        var local = new Rect2(orig.X + (point.X - 1) * tile, orig.Y + (point.Y - 1) * tile, tile, tile);
        return new Rect2(GetGlobalRect().Position + local.Position, local.Size);
    }

    WorldGoto? HitGoto(Vector2 localPos)
    {
        float tile = TileSize();
        var orig = MapOrigin(tile);
        float bestDist = MathF.Max(14f, tile * .85f);
        WorldGoto? best = null;
        foreach (var g in _gotos)
        {
            var center = orig + new Vector2((g.X - .5f) * tile, (g.Y - .5f) * tile);
            float d = localPos.DistanceTo(center);
            if (d <= bestDist) { bestDist = d; best = g; }
        }
        return best;
    }

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree()) return;
        _animTime += delta;
        int tick = (int)(_animTime * 6.0);
        if (tick != _animTick) { _animTick = tick; QueueRedraw(); }
    }

    public override void _GuiInput(InputEvent ev)
    {
        if (ev is InputEventMouseButton mb)
        {
            if (mb.Pressed && mb.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
            {
                float oldZoom = _zoom;
                _zoom = Math.Clamp(_zoom + (mb.ButtonIndex == MouseButton.WheelUp ? .22f : -.22f), 1f, 2.4f);
                if (!Mathf.IsEqualApprox(oldZoom, _zoom))
                {
                    if (_zoom <= 1.01f) _pan = Vector2.Zero;
                    ClampPan();
                    QueueRedraw();
                }
                AcceptEvent();
                return;
            }
            if (mb.ButtonIndex == MouseButton.Left)
            {
                if (mb.Pressed)
                {
                    var hit = HitGoto(mb.Position);
                    if (hit != null) { _onClick?.Invoke(hit); AcceptEvent(); return; }
                    if (_zoom > 1.01f) { _dragging = true; _dragStart = mb.Position; _panStart = _pan; AcceptEvent(); }
                }
                else _dragging = false;
            }
        }
        else if (ev is InputEventMouseMotion mm)
        {
            if (_dragging)
            {
                _pan = _panStart + (mm.Position - _dragStart);
                ClampPan();
                QueueRedraw();
                AcceptEvent();
                return;
            }
            var hit = HitGoto(mm.Position);
            MouseDefaultCursorShape = hit != null ? CursorShape.PointingHand : _zoom > 1.01f ? CursorShape.Drag : CursorShape.Arrow;
            if (hit != _hovered)
            {
                _hovered = hit;
                _onHover?.Invoke(hit);
                QueueRedraw();
            }
        }
    }

    public override void _Draw()
    {
        // Classic Ambermoon warm parchment backdrop
        var parchmentDark = new Color("#855b33");
        var parchment = new Color("#aa7744");
        var wallInk = new Color("#552704");
        var wallShadow = new Color("#361500");
        var wallEdge = new Color("#774416");

        DrawRect(new Rect2(Vector2.Zero, Size), parchmentDark);
        if (_w <= 0 || _h <= 0) return;

        float tile = TileSize();
        var orig = MapOrigin(tile);
        var mapRect = new Rect2(orig, new Vector2(_w * tile, _h * tile));
        DrawRect(mapRect.Grow(4), new Color("#6e4621"), false, 2f);

        // 1. Explored floor tiles
        for (int y = 0; y < _h; y++)
        for (int x = 0; x < _w; x++)
        {
            int idx = x + y * _w;
            if (!_explored[idx]) continue;
            DrawRect(new Rect2(orig.X + x * tile, orig.Y + y * tile, tile + .5f, tile + .5f), parchment);
        }

        // 2. Crisp connected dark-brown wall lines (matching original Ambermoon automap style)
        float stroke = MathF.Max(2.2f, tile * .24f);
        float half = tile * .5f;
        bool IsWall(int x, int y) => x >= 0 && y >= 0 && x < _w && y < _h && _explored[x + y * _w] && _walls[x + y * _w];
        void DrawWallSegment(Vector2 a, Vector2 b)
        {
            var sh = new Vector2(1.2f, 1.2f);
            DrawLine(a + sh, b + sh, wallShadow, stroke);
            DrawLine(a, b, wallInk, stroke);
        }

        for (int y = 0; y < _h; y++)
        for (int x = 0; x < _w; x++)
        {
            if (!IsWall(x, y)) continue;
            var center = orig + new Vector2(x * tile + half, y * tile + half);
            bool n = IsWall(x, y - 1), s = IsWall(x, y + 1), w = IsWall(x - 1, y), e = IsWall(x + 1, y);
            if (e) DrawWallSegment(center, center + new Vector2(tile, 0));
            if (s) DrawWallSegment(center, center + new Vector2(0, tile));
            if (!n && !s && !w && !e)
            {
                var dot = new Rect2(center - Vector2.One * (stroke * .7f), Vector2.One * (stroke * 1.4f));
                DrawRect(new Rect2(dot.Position + new Vector2(1, 1), dot.Size), wallShadow);
                DrawRect(dot, wallInk);
            }
            else
            {
                // Clean corner fill so 90-degree joints never look notched
                var joint = new Rect2(center - Vector2.One * (stroke * .5f), Vector2.One * stroke);
                DrawRect(joint, wallInk);
                DrawRect(new Rect2(center - Vector2.One * (stroke * .5f), new Vector2(stroke * .45f, stroke * .45f)), wallEdge);
            }
        }

        int frame4 = Math.Max(0, _animTick) % 4;
        // Smooth pulsing triangle wave over the 8 GotoPoint glow frames (0..7..0)
        int raw14 = Math.Max(0, _animTick) % 14;
        int gotoFrame = raw14 <= 7 ? raw14 : 14 - raw14;

        void DrawIcon(string name, Vector2 center, float size, int frame = 0)
        {
            if (AutomapIcons.Region(name, frame) is not var (sheet, src)) return;
            var dst = new Rect2(Mathf.Round(center.X - size * .5f), Mathf.Round(center.Y - size * .5f), size, size);
            DrawTextureRectRegion(sheet, dst, src);
        }

        float iconSize = MathF.Max(14f, tile * 1.05f);

        // 3. Explored feature icons (doors, chests, merchants, inns, riddlemouths, teleporters, spinners, exits)
        for (int y = 0; y < _h; y++)
        for (int x = 0; x < _w; x++)
        {
            int idx = x + y * _w;
            if (!_explored[idx] || _markers[idx] is not string icon) continue;
            var center = orig + new Vector2(x * tile + half, y * tile + half);
            DrawIcon(icon, center, iconSize, frame4);
        }

        // 4. Explored NPCs / Monsters (green Person orbs / red Monster orbs)
        foreach (var (pos, icon) in _actors)
        {
            var center = orig + pos * tile;
            DrawIcon(icon, center, iconSize * .92f, frame4);
        }

        // 5. Discovered Fast Travel Points (pulsing glowing GotoPoint orbs, clickable!)
        foreach (var g in _gotos)
        {
            var center = orig + new Vector2((g.X - .5f) * tile, (g.Y - .5f) * tile);
            bool hovered = g == _hovered;
            float orbSize = iconSize * (hovered ? 1.25f : 1.08f);
            if (hovered)
                DrawArc(center, orbSize * .66f, 0, Mathf.Tau, 24, new Color("#ffdf80"), 2.2f);
            DrawIcon("GotoPoint", center, orbSize, hovered ? 0 : gotoFrame);
        }

        // 6. Player blue directional pin (on top!)
        var playerCenter = orig + _playerFeet * tile;
        int dir8 = HeadingToDir8(_playerHeading);
        float pinSize = MathF.Max(16f, tile * 1.15f);
        DrawIcon("PinLowerHalf", playerCenter, pinSize);
        DrawIcon(PinDirName(dir8), playerCenter - new Vector2(0, pinSize * .62f), pinSize);

        // 7. Floating hovered travel point label
        if (_hovered != null)
        {
            var center = orig + new Vector2((_hovered.X - .5f) * tile, (_hovered.Y - .5f) * tile);
            string tag = Items.Title(_hovered.Name);
            var font = GetThemeDefaultFont();
            var textSize = font.GetStringSize(tag, HorizontalAlignment.Left, -1, 13);
            float bw = textSize.X + 14f, bh = 22f;
            float bx = Math.Clamp(center.X - bw * .5f, 6f, Size.X - bw - 6f);
            float by = center.Y - tile - bh - 4f;
            if (by < 6f) by = center.Y + tile * .8f;
            DrawRect(new Rect2(bx, by, bw, bh), new Color(.09f, .09f, .07f, .92f));
            DrawRect(new Rect2(bx, by, bw, bh), new Color("#e2be6c"), false, 1.2f);
            DrawString(font, new Vector2(bx + 7f, by + 15f), tag, HorizontalAlignment.Left, -1, 13, new Color("#fff4d2"));
        }
    }
}
