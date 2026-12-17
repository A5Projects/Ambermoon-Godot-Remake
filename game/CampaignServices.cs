using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using static Interface;

internal static class CampaignServices
{
    internal sealed record Place(string Name, int[] Words);
    static readonly EditionResource<Dictionary<int, Place>> CachedPlaces = new(() => JsonSerializer.Deserialize<Dictionary<int, Place>>(
        FileAccess.GetFileAsString(CampaignEdition.TextPath(Items.Art + "services.json")), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!);
    internal static Dictionary<int, Place> Places => CachedPlaces.Value;
    internal static readonly string[] Skills = ["Attack", "Parry", "Swimming", "Critical hit", "Find traps", "Disarm traps", "Lockpicking", "Searching", "Read magic", "Use magic"];
    internal static readonly CombatCondition[] Ailments = [CombatCondition.Lamed, CombatCondition.Poisoned, CombatCondition.Petrified,
        CombatCondition.Diseased, CombatCondition.Aging, CombatCondition.DeadCorpse, CombatCondition.DeadAshes, CombatCondition.DeadDust,
        CombatCondition.Crazy, CombatCondition.Blind, CombatCondition.Drugged];
}

public partial class Expedition
{
    void OpenService(WorldEvent e, int member = 0)
    {
        if (!Journal.Party.Contains(member)) member = SelectedMemberId;
        var place = CampaignServices.Places[e.PlaceIndex];
        var price = place.Words;
        var pack = Journal.Inventory;
        var memberPack = Journal.Vitals.InventoryFor(member);
        var vitals = Journal.Vitals;
        string placeTitle = Items.Title(place.Name);

        var (stage, w, h, hover) = BeginStoneOverlay(
            "service",
            placeTitle,
            Items.Title(WorldAtlas.Find(MapId)?.Name ?? ""),
            onRailPick: id => { SelectMember(id); OpenService(e, id); },
            activeRailId: member,
            showFundsInTopBar: true,
            onResize: () => OpenService(e, member));

        const int pad = 10, gap = 8;
        int leftW = 248;
        int rightX = pad + leftW + gap;
        int rightW = w - rightX - pad;
        int panelH = h - pad * 2;

        // Left Dusk Stone Art & Patron Card
        var artPanel = StoneUi.Panel(stage, pad, pad, leftW, panelH, inset: false, brass: true);
        string picPath = Items.Art + (e.PlaceType switch
        {
            "Blacksmith" => "pic80_009.png",
            "HorseDealer" => "pic80_020.png",
            "ShipDealer" or "RaftDealer" => "pic80_021.png",
            _ => "pic80_007.png"
        });
        int artBox = leftW - 24;
        var artWell = StoneUi.Well(artPanel, 12, 12, artBox, artBox);
        var pic = Picture(artWell, picPath, 4, 4, artBox - 8, artBox - 8);
        pic.StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered;

        StoneUi.Rule(artPanel, 12, artBox + 22, artBox);
        StoneUi.Heading(artPanel, Journal.Party.Describe(member).Title, 14, artBox + 30, artBox - 4, 22, 14, StoneUi.Amber, translate: false);
        StoneUi.Body(artPanel, "Click a portrait on the left to switch party members.", 14, artBox + 58, artBox - 4, 52, 12, StoneUi.Muted);
        int availableGold = pack.AvailableGoldFor(member);
        StoneUi.CounterChip(artPanel, "gold", availableGold, 14, panelH - 50, artBox - 4, 34, StoneUi.Ivory,
            InventoryState.UseGlobalFunds ? "Party gold" : "Personal gold");

        // Right Dusk Stone Panel: Service Offers + Optional Member Dropdown + Exit
        var rightPanel = StoneUi.Panel(stage, rightX, pad, rightW, panelH, inset: false, brass: true);
        StoneUi.Heading(rightPanel, placeTitle, 18, 14, rightW - 240, 26, 14, StoneUi.Amber, translate: false);
        if (e.PlaceType is "Healer" or "Trainer" or "Blacksmith" or "Sage" or "Enchanter")
        {
            var members = Put(rightPanel, new OptionButton(), rightW - 210, 12, 192, 30);
            StoneUi.StyleOptionButton(members, 13);
            foreach (int id in Journal.Party.Members) members.AddItem(Journal.Party.Describe(id).Title, id);
            members.Select(members.GetItemIndex(member));
            members.ItemSelected += index => { int picked = members.GetItemId((int)index); SelectMember(picked); OpenService(e, picked); };
        }
        StoneUi.Rule(rightPanel, 18, 48, rightW - 36);

        var listWell = StoneUi.Well(rightPanel, 16, 58, rightW - 32, panelH - 134);
        var scroll = Put(listWell, new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled },
            10, 10, rightW - 52, panelH - 154);
        StoneUi.StyleScrollBar(scroll);
        var rows = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        rows.AddThemeConstantOverride("separation", 6);
        scroll.AddChild(rows);

        void Offer(string label, int cost, Action apply, bool available = true)
        {
            var button = new Button
            {
                Text = GameText.F($"{label}     {cost:N0} gold"),
                Disabled = !available || availableGold < cost,
                CustomMinimumSize = new Vector2(0, 38),
                Alignment = HorizontalAlignment.Left,
                FocusMode = FocusModeEnum.None,
                MouseDefaultCursorShape = CursorShape.PointingHand
            };
            button.AddThemeFontSizeOverride("font_size", 13);
            button.AddThemeColorOverride("font_color", StoneUi.Ivory);
            button.AddThemeColorOverride("font_hover_color", StoneUi.Amber);
            button.AddThemeColorOverride("font_disabled_color", new Color("#797969"));
            button.AddThemeStyleboxOverride("normal", StoneUi.MakeBarStyle(StoneUi.TileBg, StoneUi.BevelHi, false));
            button.AddThemeStyleboxOverride("hover", StoneUi.MakeBarStyle(StoneUi.HoverBg, StoneUi.Amber, false));
            button.AddThemeStyleboxOverride("pressed", StoneUi.MakeBarStyle(StoneUi.PressedBg, StoneUi.Amber, true));
            button.AddThemeStyleboxOverride("disabled", StoneUi.MakeBarStyle(StoneUi.DisabledBg, new Color("#4c4e41"), false));
            rows.AddChild(button);
            button.Pressed += () =>
            {
                if (!pack.TrySpendGoldFor(member, cost, memberPack)) return;
                apply();
                RefreshParty();
                OpenService(e, member);
            };
        }

        if (e.PlaceType == "Trainer")
        {
            int skill = price[0];
            var d = vitals.Development(member);
            Offer(GameText.F($"Train {GameText.T(CampaignServices.Skills[skill])}   {d.Skills[skill]}/{d.MaxSkills[skill]}   ·   {d.Tp} TP"), price[1], () =>
            {
                vitals.Reward(member, "TrainingPoints", "Decrease", 0, 1, false);
                vitals.Reward(member, "Skill", "Increase", skill, 1, false);
            }, d.Tp > 0 && d.Skills[skill] < d.MaxSkills[skill] && vitals.Current(member).Hp > 0);
        }
        else if (e.PlaceType == "Healer")
        {
            var state = vitals.Current(member);
            int missing = vitals.MaxHp(member) - state.Hp;
            if (state.Hp > 0 && missing > 0)
            {
                int points = Math.Min(missing, price[11] == 0 ? missing : availableGold / price[11]);
                if (points > 0) Offer(GameText.F($"Restore {points} HP"), points * price[11], () => vitals.Reward(member, "HitPoints", "Increase", 0, points, false));
            }
            for (int i = 0; i < CampaignServices.Ailments.Length; i++)
            {
                var condition = CampaignServices.Ailments[i];
                if (state.Conditions.HasFlag(condition)) Offer(GameText.F($"Treat {GameText.Conditions(condition)}"), price[i], () => vitals.Heal(member, condition.ToString()));
            }
            for (int i = 0; i < memberPack.Worn.Length; i++)
            {
                int slot = i;
                var item = memberPack.Worn[i];
                if ((item.Flags & 4) != 0) Offer(GameText.F($"Remove cursed {Items.Get(item.Id).Title}"), price[12], () => { memberPack.Worn[slot] = default; memberPack.SaveMemberItems(); });
            }
        }
        else if (e.PlaceType is "HorseDealer" or "ShipDealer" or "RaftDealer")
        {
            string type = e.PlaceType switch { "HorseDealer" => "Horse", "RaftDealer" => "Raft", _ => "Ship" };
            int x = price[1] - 1, y = price[2] - 1, map = price[3];
            int count = type == "Horse" ? Math.Max(1, Journal.Party.Members.Count(id => vitals.Current(id).Hp > 0 && Journal.Party.Describe(id).Race != "Animal")) : 1;
            string vehicle = GameText.German ? GameText.T(type) : type.ToLowerInvariant();
            Offer(count == 1 ? GameText.F($"Buy {vehicle}") : GameText.F($"Buy {count} horses"), count * price[0],
                () => Journal.Travel.Spawn(type, map, x, y), Journal.Travel.CanSpawn(map, x, y));
        }
        else
        {
            foreach (var slots in new[] { memberPack.Bag, memberPack.Worn })
                for (int i = 0; i < slots.Length; i++)
                {
                    int slot = i;
                    var item = slots[i];
                    if (item.Empty) continue;
                    var def = Items.Get(item.Id);
                    if (e.PlaceType == "Blacksmith" && (item.Flags & 2) != 0)
                        Offer(GameText.F($"Repair {def.Title}"), price[0] * def.Price / 100, () => { slots[slot] = item with { Flags = item.Flags & ~2 }; memberPack.SaveMemberItems(); });
                    if (e.PlaceType == "Sage" && (item.Flags & 1) == 0)
                        Offer(GameText.F($"Identify {def.Title}"), price[0], () => { slots[slot] = item with { Flags = item.Flags | 1 }; memberPack.SaveMemberItems(); });
                    if (e.PlaceType == "Enchanter" && def.SpellIndex > 0 && def.MaxCharges > item.Charges)
                        Offer(GameText.F($"Recharge {def.Title}   {item.Charges}/{def.MaxCharges}"), price[0], () => { slots[slot] = item with { Charges = item.Charges + 1 }; memberPack.SaveMemberItems(); });
                }
        }

        if (rows.GetChildCount() == 0)
        {
            var emptyLbl = new Label { Text = GameText.T("There is nothing to treat or service here."), AutowrapMode = TextServer.AutowrapMode.WordSmart };
            emptyLbl.AddThemeFontSizeOverride("font_size", 13);
            emptyLbl.AddThemeColorOverride("font_color", StoneUi.Muted);
            rows.AddChild(emptyLbl);
        }

        StoneUi.ActionTile(rightPanel, rightW - 98, panelH - 66, 82, 52, StoneUi.UiIcon("exit"),
            "Return", ClosePage, hover, name: "Leave", shortcut: "Esc");
    }
}
