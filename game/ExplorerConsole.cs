using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using static Interface;

public partial class Expedition
{
    readonly List<string> _consoleHistory = new();
    const string ConsoleHelp =
        "maps [name]     items [name]     where     clear\n" +
        "teleport <map> [x y [direction]]     noclip [0/1]     fly [0/1]\n" +
        "give <item, gold or food> [amount]     gold <n>     food <n>     carryweight <extra kg>\n" +
        "notired [0/1]     noencounters [0/1]     godmode [0/1]     win\n" +
        "heal     cure     revive     xp <n>     level [n]     netsrak\n" +
        "light [0–3]     clairvoyance [0–3]     time <0–23>     explore     unlock     berserk";
    static readonly string[] CurableAilments =
    [
        "Irritated", "Crazy", "Sleep", "Panic", "Blind", "Drugged",
        "Exhausted", "Fleeing", "Lamed", "Poisoned", "Petrified", "Diseased", "Aging"
    ];

    private void OpenConsole()
    {
        if (CombatActive) _inPartyMenu = false;
        string heading = CombatActive ? "Battle console" : "Exploration console";
        var (stage, w, h, _) = BeginStoneOverlay(
            "console",
            heading,
            Items.Title(WorldAtlas.Find(MapId)?.Name ?? ""),
            activeRailId: CombatActive ? (_fighter?.Id ?? SelectedMemberId) : SelectedMemberId,
            onResize: OpenConsole);

        const int pad = 10;
        int pw = w - pad * 2, ph = h - pad * 2;
        var panel = StoneUi.Panel(stage, pad, pad, pw, ph, inset: false, brass: true);
        StoneUi.Heading(panel, heading, 20, 14, pw - 40, 26, 14, StoneUi.Amber);
        StoneUi.Rule(panel, 20, 44, pw - 40);

        int wellH = Math.Max(140, ph - 176);
        var logWell = StoneUi.Well(panel, 20, 54, pw - 40, wellH);
        var log = Put(logWell, new RichTextLabel
        {
            Name = "ConsoleOutput",
            ScrollFollowing = true,
            SelectionEnabled = true
        }, 12, 10, pw - 64, wellH - 20);
        log.AddThemeFontSizeOverride("normal_font_size", 14);
        log.AddThemeColorOverride("default_color", StoneUi.Ivory);
        log.AddThemeStyleboxOverride("normal", StoneUi.EmptyStyle);
        var vbar = log.GetVScrollBar();
        if (vbar != null)
        {
            vbar.CustomMinimumSize = new Vector2(14, 0);
            vbar.MouseDefaultCursorShape = CursorShape.PointingHand;
            vbar.AddThemeStyleboxOverride("scroll", Box(new Color("#1d1f19"), new Color("#565848")));
            vbar.AddThemeStyleboxOverride("grabber", Box(StoneUi.Brass, StoneUi.Amber));
            vbar.AddThemeStyleboxOverride("grabber_highlight", Box(StoneUi.Amber, StoneUi.Ivory));
            vbar.AddThemeStyleboxOverride("grabber_pressed", Box(StoneUi.Amber, StoneUi.Ivory));
        }

        void Refresh() => log.Text = string.Join("\n\n", _consoleHistory);
        if (_consoleHistory.Count == 0) _consoleHistory.Add(GameText.T(ConsoleHelp));
        Refresh();

        int inputY = ph - 110;
        var entry = Put(panel, new LineEdit
        {
            Name = "ConsoleInput",
            PlaceholderText = GameText.T("Enter command…"),
            MaxLength = 160,
            KeepEditingOnTextSubmit = true
        }, 20, inputY, pw - 180, 38);
        StoneUi.StyleLineEdit(entry, 14);

        void Submit(string command)
        {
            if (string.IsNullOrWhiteSpace(command)) return;
            string result = GameText.T(ExecuteCommand(command));
            if (command.Trim().Equals("clear", StringComparison.OrdinalIgnoreCase)) _consoleHistory.Clear();
            else _consoleHistory.Add("› " + command.Trim() + "\n" + result);
            if (_consoleHistory.Count > 64) _consoleHistory.RemoveAt(0);
            if (Page != "console") { Notify(result); return; }
            Refresh();
            entry.Clear();
            entry.GrabFocus();
        }
        entry.TextSubmitted += Submit;
        StoneUi.BarButton(panel, "Run", pw - 150, inputY, 130, 38, () => Submit(entry.Text), name: "ConsoleRun", accent: true);
        StoneUi.Body(panel, "Map coordinates start at 1.", 20, ph - 54, pw - 210, 34, 13, StoneUi.Muted,
            wrap: false, valign: VerticalAlignment.Center);
        StoneUi.BarButton(panel, "Return   Esc", pw - 186, ph - 58, 166, 38, ReturnFromMenuPage, name: "ConsoleReturn");
        entry.GrabFocus();
    }

    internal string ExecuteCommand(string command)
    {
        string[] args = command.Trim().Split(' ',StringSplitOptions.RemoveEmptyEntries);
        if (args.Length==0) return "";
        string rest = string.Join(" ",args.Skip(1));
        if (CombatActive && args[0].Equals("teleport",StringComparison.OrdinalIgnoreCase))
            return "Load a journey or finish the encounter before travelling.";
        switch (args[0].ToLowerInvariant())
        {
            case "help": return ConsoleHelp;
            case "win":
                if (ActiveBattle?.Outcome!=CombatOutcome.Ongoing || args.Length!=1) return "Use win during an ongoing battle.";
                WinCombat();
                return "Battle won.";
            case "godmode":
                if (args.Length>2 || args.Length==2 && args[1] is not ("0" or "1")) return "Use godmode [0/1].";
                BattleGodMode=args.Length==1 ? !BattleGodMode : args[1]=="1";
                return BattleGodMode ? "Combat and swimming godmode enabled." : "Combat and swimming godmode disabled.";
            case "notired":
                if (args.Length>2 || args.Length==2 && args[1] is not ("0" or "1")) return "Use notired [0/1].";
                NoTired = args.Length==1 ? !NoTired : args[1]=="1";
                if (NoTired)
                {
                    ResetFatigueToFresh();
                    foreach (int m in Journal.Party.Members) Journal.Vitals.Heal(m, "Exhausted");
                    RefreshParty();
                }
                return NoTired ? "Fatigue disabled. The party is rested." : "Fatigue enabled.";
            case "noencounters":
                if (args.Length>2 || args.Length==2 && args[1] is not ("0" or "1")) return "Use noencounters [0/1].";
                NoEncounters = args.Length==1 ? !NoEncounters : args[1]=="1";
                return NoEncounters ? "Random encounters disabled." : "Random encounters enabled.";
            case "heal":
                if (args.Length!=1) return "Use heal.";
                if (CombatActive) return "Finish the encounter before using this command.";
                foreach (int m in Journal.Party.Members) Journal.Vitals.Rest(m, 100);
                ResetFatigueToFresh();
                RefreshParty();
                return "Party HP and SP restored.";
            case "cure":
            case "cleanse":
                if (args.Length!=1) return "Use cure.";
                if (CombatActive) return "Finish the encounter before using this command.";
                foreach (int m in Journal.Party.Members)
                    foreach (string ailment in CurableAilments) Journal.Vitals.Heal(m, ailment);
                ResetFatigueToFresh();
                RefreshParty();
                return "All ailments cured.";
            case "revive":
            {
                if (args.Length!=1) return "Use revive.";
                if (CombatActive) return "Finish the encounter before using this command.";
                const CombatCondition deadMask = CombatCondition.DeadCorpse | CombatCondition.DeadAshes | CombatCondition.DeadDust;
                int revived = 0;
                foreach (int m in Journal.Party.Members)
                {
                    var cur = Journal.Vitals.Current(m);
                    if (cur.Hp==0 || (cur.Conditions & deadMask)!=0)
                    {
                        Journal.Vitals.SetRemains(m, CombatCondition.None, true);
                        revived++;
                    }
                }
                if (revived==0) return "No fallen companions to revive.";
                RefreshParty();
                return "All fallen companions revived.";
            }
            case "gold":
            case "food":
            {
                bool isGold = args[0].Equals("gold", StringComparison.OrdinalIgnoreCase);
                if (args.Length!=2 || !int.TryParse(args[1], out int qty) || qty is <1 or >65535)
                    return isGold ? "Use gold <1–65535>." : "Use food <1–65535>.";
                var inv = Journal.Inventory;
                bool ok = isGold ? inv.TryGiveGold(qty) : inv.TryGiveFood(qty);
                if (!ok) return isGold ? "Gold limit reached." : "Food limit reached.";
                RefreshParty();
                return isGold
                    ? GameText.F($"{Journal.Party.Describe(1).Title} now carries {inv.Gold} gold.")
                    : GameText.F($"{Journal.Party.Describe(1).Title} now carries {inv.Food} rations.");
            }
            case "xp":
            {
                if (args.Length!=2 || !int.TryParse(args[1], out int xp) || xp is <1 or >1000000)
                    return "Use xp <1–1000000>.";
                if (CombatActive) return "Finish the encounter before using this command.";
                foreach (int m in Journal.Party.Members)
                    if (Journal.Vitals.Current(m).Hp>0)
                        Journal.Vitals.Reward(m, "Experience", "Increase", 0, xp, false);
                RefreshParty();
                return GameText.F($"Awarded {xp} XP to the party.");
            }
            case "level":
            {
                int levels = 1;
                if (args.Length>2 || args.Length==2 && (!int.TryParse(args[1], out levels) || levels is <1 or >50))
                    return "Use level [1–50].";
                if (CombatActive) return "Finish the encounter before using this command.";
                foreach (int m in Journal.Party.Members)
                    if (Journal.Vitals.Current(m).Hp>0)
                        Journal.Vitals.Reward(m, "Level", "Increase", 0, levels, false);
                RefreshParty();
                return GameText.F($"Party gained {levels} {(levels==1 ? GameText.T("level") : GameText.T("levels"))}.");
            }
            case "light":
            {
                int lv = 3;
                if (args.Length>2 || args.Length==2 && (!int.TryParse(args[1], out lv) || lv is <0 or >3))
                    return "Use light [0–3].";
                Journal.ChangeBuffs(0, lv>0, lv, 180);
                UpdateWorldLight();
                return lv==0 ? "Light buff cleared." : GameText.F($"Light level {lv} enabled.");
            }
            case "clairvoyance":
            {
                int lv = 3;
                if (args.Length>2 || args.Length==2 && (!int.TryParse(args[1], out lv) || lv is <0 or >3))
                    return "Use clairvoyance [0–3].";
                Journal.ChangeBuffs(4, lv>0, lv*20, 180);
                return lv==0 ? "Clairvoyance cleared." : GameText.F($"Clairvoyance level {lv} enabled.");
            }
            case "time":
            {
                if (args.Length!=2 || !int.TryParse(args[1], out int hour) || hour is <0 or >23)
                    return "Use time <0–23>.";
                if (CombatActive) return "Finish the encounter before using this command.";
                int deltaSlots = (hour*12 - Journal.Party.TimeSlot + 288) % 288;
                Journal.Party.Elapsed += deltaSlots * 8;
                if (NoTired) ResetFatigueToFresh();
                UpdateWorldLight();
                return GameText.F($"Time set to {hour:00}:00.");
            }
            case "explore":
            case "reveal":
            {
                if (args.Length!=1) return "Use explore.";
                if (CombatActive) return "Finish the encounter before using this command.";
                if (WorldAtlas.Find(MapId) is not { Is3D: true }) return "Automap reveal is only available on 3D maps.";
                var map = WorldAtlas.Map(MapId);
                int total = map.Width * map.Height;
                var marks = Journal.Automap.Capture();
                var bits = new byte[(total + 7) / 8];
                for (int idx = 0; idx < total; idx++) bits[idx / 8] |= (byte)(1 << (idx % 8));
                marks[MapId] = bits;
                Journal.Automap.Restore(marks);
                return GameText.F($"Revealed automap for {LocationName}.");
            }
            case "unlock":
            {
                if (args.Length!=1) return "Use unlock.";
                if (CombatActive) return "Finish the encounter before using this command.";
                var map = WorldAtlas.Map(MapId);
                int opened = 0;
                foreach (var ev in map.Events)
                {
                    if (ev.Type=="Door" && Journal.Locks.Locked(ev))
                    {
                        Journal.Locks.Unlock(ev);
                        opened++;
                    }
                }
                if (opened==0) return "No locked doors on this map.";
                RefreshStoryMaps();
                return GameText.F($"Unlocked {opened} {(opened==1 ? GameText.T("door") : GameText.T("doors"))}.");
            }
            case "berserk":
            {
                if (args.Length!=1) return "Use berserk.";
                if (CombatActive) return "Finish the encounter before using this command.";
                var map = WorldAtlas.Map(MapId);
                int cleared = 0;
                foreach (var ch in map.Characters)
                {
                    if (ch.Type!="Monster") continue;
                    int slot = ch.Slot - 1;
                    if (!Journal.Events.CharacterHidden(MapId, slot, ch.Hidden))
                    {
                        Journal.Events.SetCharacterBit((MapId - 1) * 32 + slot, true);
                        cleared++;
                    }
                }
                if (cleared==0) return "No active monsters on this map.";
                VisitEncounters();
                return GameText.F($"Cleared {cleared} {(cleared==1 ? GameText.T("monster") : GameText.T("monsters"))} on this map.");
            }
            case "netsrak":
            {
                if (args.Length!=1) return "Use netsrak.";
                if (CombatActive) return "Finish the encounter before using this command.";
                const CombatCondition deadMask = CombatCondition.DeadCorpse | CombatCondition.DeadAshes | CombatCondition.DeadDust;
                foreach (int m in Journal.Party.Members)
                {
                    var cur = Journal.Vitals.Current(m);
                    if (cur.Hp==0 || (cur.Conditions & deadMask)!=0)
                        Journal.Vitals.SetRemains(m, CombatCondition.None, true);
                    foreach (string ailment in CurableAilments) Journal.Vitals.Heal(m, ailment);
                    Journal.Vitals.Rest(m, 100);
                    for (int a = 0; a < 8; a++) Journal.Vitals.Reward(m, "Attribute", "Fill", a, 0, false);
                    for (int s = 0; s < 10; s++) Journal.Vitals.Reward(m, "Skill", "Fill", s, 0, false);
                    for (int b = 0; b < 8; b++)
                    {
                        Journal.Vitals.Reward(m, "Languages", "Add", b, 1, false);
                        Journal.Party.LearnLanguage(b);
                    }
                    for (int sp = 1; sp <= 30; sp++) Journal.Vitals.Reward(m, "Spells", "Add", sp, 1, false);
                }
                ResetFatigueToFresh();
                RefreshParty();
                return "Party stats, spells, and languages maxed.";
            }
            case "clear": return "";
            case "where":
                var cell = (Vector2I)CurrentFeet.Floor() + Vector2I.One;
                return GameText.F($"Map {MapId} · {LocationName} · {cell.X}, {cell.Y}");
            case "maps":
                return Results(WorldAtlas.Maps.Where(p=>Match(p.Id,p.Name,rest)).Select(p=>$"{p.Id}   {p.Name}"));
            case "items":
                return Results(Items.All.Where(i=>Match(i.Id,i.Name,rest)).Select(i=>$"{i.Id}   {i.Title}"));
            case "teleport": return TeleportCommand(args);
            case "fly":
                if (args.Length>2 || args.Length==2 && args[1] is not ("0" or "1")) return "Use fly [0/1].";
                var explorer=LoadWorld();
                bool flight=args.Length==2 ? args[1]=="1" : !explorer.Flying;
                if (!flight && InWorld && WorldAtlas.Find(MapId)?.Surface==true)
                {
                    var m=Journal.Events.Apply(WorldAtlas.Map(MapId));
                    var foot=(Vector2I)explorer.Feet.Floor();
                    if (!m.Contains(foot) || m.Walk[m.Index(foot)]==0) return "Fly to walkable ground before landing.";
                }
                explorer.Flying=flight;
                return flight ? "Flight enabled on the world maps." : "Travelling on foot.";
            case "noclip":
                if (args.Length>2 || args.Length==2 && args[1] is not ("0" or "1")) return "Use noclip [0/1].";
                _noClip = args.Length==2 ? args[1]=="1" : !_noClip;
                Cellar.NoClip = _noClip;
                if (Town!=null) Town.NoClip = _noClip;
                if (_world!=null) _world.NoClip = _noClip;
                return GameText.F($"3D wall collision {(_noClip ? "off" : "on")}.");
            case "carryweight":
                if (args.Length==1) return GameText.F($"Extra carry capacity: {InventoryState.ExtraCarryKg} kg.");
                if (args.Length!=2 || !int.TryParse(args[1],out var kg) || kg is <0 or >10000) return "Use carryweight <0–10000 kg>.";
                InventoryState.ExtraCarryKg=kg;
                return GameText.F($"Extra carry capacity: {kg} kg.");
            case "give":
                if (args.Length<2) return "Use give <item, gold or food> [amount].";
                int amount=1;
                int end=args.Length;
                if (args.Length>2 && int.TryParse(args[^1],out var count)) { amount=count; end--; }
                if (amount<=0 || amount>65535) return "Amount must be between 1 and 65535.";
                string what=string.Join(" ",args,1,end-1);
                var inventory = Journal.Inventory;
                if (what.Equals("gold",StringComparison.OrdinalIgnoreCase))
                {
                    if (!inventory.TryGiveGold(amount)) return "Gold limit reached.";
                    RefreshParty();
                    return GameText.F($"{Journal.Party.Describe(1).Title} now carries {inventory.Gold} gold.");
                }
                if (what.Equals("food",StringComparison.OrdinalIgnoreCase))
                {
                    if (!inventory.TryGiveFood(amount)) return "Food limit reached.";
                    RefreshParty();
                    return GameText.F($"{Journal.Party.Describe(1).Title} now carries {inventory.Food} rations.");
                }
                int id;
                if (!int.TryParse(what,out id))
                {
                    var choices=Items.All.Where(i=>i.Name.Contains(what,StringComparison.OrdinalIgnoreCase)).ToArray();
                    var exact=choices.FirstOrDefault(i=>i.Name.Equals(what,StringComparison.OrdinalIgnoreCase));
                    if (exact==null && choices.Length!=1) return Results(choices.Select(i=>$"{i.Id}   {i.Title}"));
                    id=(exact ?? choices[0]).Id;
                }
                if (!Items.Exists(id)) return "Unknown item.";
                inventory.TryGiveItem(id,amount,out var message);
                RefreshParty();
                return message;
            default: return "Unknown command. Type help for commands.";
        }

        static bool Match(int id,string name,string search) => name.Contains(search,StringComparison.OrdinalIgnoreCase) || id.ToString()==search;
        static string Results(IEnumerable<string> lines)
        {
            var result=string.Join("\n",lines);
            return result.Length==0 ? "No matches." : result;
        }
    }

    private string TeleportCommand(string[] args)
    {
        if (args.Length is not (2 or 4 or 5)) return "Use teleport <map id or world> [x y [direction]].";
        Vector2I? cell=null;
        if (args.Length>=4)
        {
            if (!int.TryParse(args[2],out int x) || !int.TryParse(args[3],out int y) || x<1 || y<1)
                return "Coordinates must be positive whole numbers.";
            cell=new(x-1,y-1);
        }
        if (!int.TryParse(args[1],out int map))
        {
            var (offset,size)=args[1].ToLowerInvariant() switch { "lyramion"=>(1,16),"forestmoon"=>(300,6),"morag"=>(513,4),_=>(0,0) };
            if (size==0 || cell==null) return "Unknown map. Use maps <name> or supply world coordinates.";
            var p=cell.Value;
            map=offset+p.X/50%size+(p.Y/50%size)*size;
            cell=new Vector2I(p.X%50,p.Y%50);
        }
        int facing = args.Length==5 ? args[4].ToLowerInvariant() switch {
            "up" or "north" or "0"=>0,"right" or "east" or "1"=>1,"down" or "south" or "2"=>2,"left" or "west" or "3"=>3,_=>-2
        } : -1;
        if (facing == -2) return "Use up, right, down or left.";
        return GoTo(map,cell,facing) ? GameText.F($"Arrived at {LocationName}.") : "Map or landing unavailable.";
    }
}

