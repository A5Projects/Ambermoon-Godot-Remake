using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static Interface;

public partial class Expedition
{
    int _fieldCaster, _fieldSpell, _fieldTarget;
    int _fieldPackOwner = 1, _fieldPackRow, _fieldItemSlot = -1;
    bool _fieldItemWorn, _fieldItemArmed;
    string _spellMessage = "";
    Action? _returnFromCampMagic;

    void OpenFieldMagic() => OpenFieldMagic(null);

    void OpenFieldMagic(Action? returnToCamp)
    {
        _returnFromCampMagic = returnToCamp;
        int selected = SelectedMemberId;
        _fieldCaster = Journal.Vitals.Development(selected).Spells.Length > 0
            ? selected
            : Journal.Party.Members.FirstOrDefault(id => Journal.Vitals.Current(id).Hp > 0 && Journal.Vitals.Development(id).Spells.Length > 0, selected);
        _fieldTarget = selected;
        _fieldPackOwner = selected;
        _fieldPackRow = 0;
        _fieldItemSlot = -1;
        _fieldItemWorn = false;
        _fieldItemArmed = false;
        _fieldSpell = 0;
        _spellMessage = "";
        DrawFieldMagic();
    }

    bool HandleFieldMagicBack()
    {
        if (Page == "spell-reading") { DrawFieldMagic(); return true; }
        if (Page != "field-magic") return false;
        if (_fieldItemArmed)
        {
            _fieldItemArmed = false;
            DrawFieldMagic();
            return true;
        }
        if (_returnFromCampMagic != null) _returnFromCampMagic();
        else if (_inPartyMenu) OpenExplorationMenu();
        else ClosePage();
        return true;
    }

    static bool IsSupportedItemSpell(int id) => id is 31 or 38 or 56 or 57 or 62;

    static bool IsSlotEligibleForSpell(int spellId, InventorySlot slot, bool worn)
    {
        if (slot.Empty) return false;
        var def = Items.Get(slot.Id);
        return spellId switch
        {
            31 => !worn && def.SpellIndex > 0 && def.MaxCharges > 0 && slot.Charges < def.MaxCharges && slot.Charges < 255,
            38 => (slot.Flags & 4) != 0,
            56 => (slot.Flags & 2) != 0,
            57 => !worn && !slot.Immovable && (def.Flags & 64) != 0,
            62 => (slot.Flags & 1) == 0,
            _ => false
        };
    }

    static string ItemSpellPrompt(int spellId) => spellId switch
    {
        31 => GameText.T("Select a charged magic item to recharge. Click any companion on the left to browse their backpack."),
        38 => GameText.T("Select a cursed item to uncurse. Click any companion on the left to browse their backpack."),
        56 => GameText.T("Select a broken item to repair. Click any companion on the left to browse their backpack."),
        57 => GameText.T("Select a duplicatable item to copy. Click any companion on the left to browse their backpack."),
        62 => GameText.T("Select an unidentified item to identify. Click any companion on the left to browse their backpack."),
        _ => ""
    };

    void DrawFieldMagic()
    {
        var party = Journal.Party;
        var vitals = Journal.Vitals;
        if (!party.Contains(_fieldCaster)) _fieldCaster = SelectedMemberId;
        if (!party.Contains(_fieldTarget)) _fieldTarget = _fieldCaster;
        if (!party.Contains(_fieldPackOwner)) _fieldPackOwner = _fieldCaster;

        var caster = vitals.Current(_fieldCaster);
        var spells = caster.Development!.Spells
            .Select(s => CombatBattle.Spellbook.GetValueOrDefault(s))
            .OfType<CombatSpell>()
            .OrderBy(s => s.Id)
            .ToArray();
        var chosen = spells.FirstOrDefault(s => s.Id == _fieldSpell) ?? spells.FirstOrDefault();
        _fieldSpell = chosen?.Id ?? 0;

        bool isItemSpell = chosen != null && chosen.Target == "Item" && IsSupportedItemSpell(chosen.Id);
        bool isSingleFriend = chosen != null && chosen.Target == "SingleFriend";
        int railActive = isItemSpell ? _fieldPackOwner : isSingleFriend ? _fieldTarget : _fieldCaster;

        var (stage, w, h, hover) = BeginStoneOverlay(
            "field-magic",
            _returnFromCampMagic == null ? "Use magic" : "Camp magic",
            Items.Title(WorldAtlas.Find(MapId)?.Name ?? ""),
            onRailPick: id =>
            {
                if (isItemSpell)
                {
                    // CRITICAL QoL: switching companion portraits lets the player browse & scroll
                    // ANY companion's backpack WITHOUT canceling the readied spell or changing caster!
                    _fieldPackOwner = id;
                    _fieldPackRow = 0;
                    _fieldItemSlot = -1;
                    _fieldItemWorn = false;
                    DrawFieldMagic();
                    return;
                }
                if (isSingleFriend)
                {
                    _fieldTarget = id;
                    _spellMessage = "";
                    DrawFieldMagic();
                    return;
                }
                _fieldCaster = id;
                _fieldSpell = 0;
                _fieldItemArmed = false;
                _spellMessage = "";
                DrawFieldMagic();
            },
            activeRailId: railActive,
            showFundsInTopBar: false,
            onResize: DrawFieldMagic);

        const int pad = 10, gap = 8;
        int leftW = Math.Clamp((int)(w * 0.39f), 336, 392);
        int rightX = pad + leftW + gap;
        int rightW = w - rightX - pad;
        int panelH = h - pad * 2;

        // Left Panel: Caster selector + SP readout + scrollable Spellbook
        var leftPanel = StoneUi.Panel(stage, pad, pad, leftW, panelH, inset: false, brass: true);
        StoneUi.Heading(leftPanel, _returnFromCampMagic == null ? "Spellbook" : "Camp magic", 16, 14, leftW - 140, 24, 14, StoneUi.Amber);
        StoneUi.Heading(leftPanel, $"SP {caster.Sp}/{vitals.MaxSp(_fieldCaster)}", leftW - 134, 14, 118, 24, 12,
            caster.Sp > 0 ? StoneUi.Mana : StoneUi.Warn, HorizontalAlignment.Right, translate: false);
        StoneUi.Rule(leftPanel, 16, 42, leftW - 32);

        StoneUi.Body(leftPanel, "Caster", 16, 52, 64, 28, 12, StoneUi.Muted, wrap: false, valign: VerticalAlignment.Center);
        var casterList = Put(leftPanel, new OptionButton { Name = "SpellCaster" }, 84, 50, leftW - 100, 30);
        StoneUi.StyleOptionButton(casterList, 13);
        foreach (int id in party.Members) casterList.AddItem(party.Describe(id).Title, id);
        casterList.Select(casterList.GetItemIndex(_fieldCaster));
        casterList.ItemSelected += index =>
        {
            _fieldCaster = casterList.GetItemId((int)index);
            _fieldSpell = 0;
            _fieldItemSlot = -1;
            _fieldItemWorn = false;
            _fieldItemArmed = false;
            _spellMessage = "";
            DrawFieldMagic();
        };

        var list = Put(leftPanel, new ItemList { Name = "FieldSpells", AllowReselect = true }, 16, 90, leftW - 32, panelH - 106);
        StoneUi.StyleItemList(list, 13);
        foreach (var spell in spells)
        {
            int row = list.AddItem($"{Items.Title(spell.Name)}   ·   {spell.Cost} SP");
            list.SetItemMetadata(row, spell.Id);
            bool usable = FieldSpellRestriction(spell).Length == 0;
            if (!usable) list.SetItemCustomFgColor(row, new Color("#7f7e6e"));
            if (spell.Id == _fieldSpell) list.Select(row);
        }
        list.ItemSelected += index =>
        {
            _fieldSpell = list.GetItemMetadata((int)index).AsInt32();
            _fieldItemSlot = -1;
            _fieldItemWorn = false;
            _fieldItemArmed = false;
            _spellMessage = "";
            DrawFieldMagic();
        };
        if (chosen == null)
            StoneUi.Body(leftPanel, "No spells learned.", 28, 108, leftW - 56, 40, 13, StoneUi.Muted);

        // Right Panel: Spell details, Target OR Cross-Party Backpack Picker, Cast & Return
        var rightPanel = StoneUi.Panel(stage, rightX, pad, rightW, panelH, inset: false, brass: true);
        if (isItemSpell && _fieldItemArmed) rightPanel.AmberGlow = true;

        if (chosen == null)
        {
            StoneUi.Heading(rightPanel, "No spells available", 18, 16, rightW - 36, 26, 15, StoneUi.Amber);
            StoneUi.Rule(rightPanel, 18, 46, rightW - 36);
            StoneUi.Body(rightPanel, "Choose another caster above or click a companion portrait on the left.", 18, 60, rightW - 36, 60, 13, StoneUi.Muted);
        }
        else
        {
            StoneUi.Heading(rightPanel, Items.Title(chosen.Name), 18, 14, rightW - 140, 26, 15, StoneUi.Amber, translate: false);
            string costTag = GameText.F($"{chosen.Cost} SP");
            StoneUi.Heading(rightPanel, costTag, rightW - 126, 14, 108, 24, 12,
                caster.Sp >= chosen.Cost ? StoneUi.Mana : StoneUi.Warn, HorizontalAlignment.Right, translate: false);
            StoneUi.Rule(rightPanel, 18, 44, rightW - 36);

            string reason = FieldSpellRestriction(chosen);
            int contentY = 54;

            if (isSingleFriend)
            {
                StoneUi.Body(rightPanel, "Target", 18, contentY + 4, 62, 26, 13, StoneUi.Muted, wrap: false, valign: VerticalAlignment.Center);
                var targets = Put(rightPanel, new OptionButton { Name = "SpellTarget" }, 84, contentY, 186, 30);
                StoneUi.StyleOptionButton(targets, 13);
                foreach (int id in party.Members) targets.AddItem(party.Describe(id).Title, id);
                targets.Select(targets.GetItemIndex(_fieldTarget));
                targets.ItemSelected += index => { _fieldTarget = targets.GetItemId((int)index); _spellMessage = ""; DrawFieldMagic(); };
                StoneUi.Body(rightPanel, "Or click a portrait on the left", 280, contentY - 2, rightW - 296, 34, 12, StoneUi.Muted, wrap: true, valign: VerticalAlignment.Center);
                contentY += 40;
            }
            else if (chosen.Target == "AllFriends")
            {
                StoneUi.Body(rightPanel, "Target · whole party", 18, contentY + 2, rightW - 36, 24, 13, StoneUi.Sage, wrap: false);
                contentY += 32;
            }
            else if (isItemSpell)
            {
                // Live item-target banner + cross-party backpack grid!
                string banner = _spellMessage.Length > 0 ? _spellMessage
                    : reason.Length > 0 ? GameText.T(reason)
                    : _fieldItemArmed ? GameText.T("Spell readied — click a highlighted item below, or switch portraits on the left.")
                    : ItemSpellPrompt(chosen.Id);
                var bannerWell = StoneUi.Well(rightPanel, 18, contentY, rightW - 36, 56);
                var bannerLbl = StoneUi.Body(bannerWell, banner, 10, 8, rightW - 56, 40, 12,
                    reason.Length > 0 ? StoneUi.Warn : _spellMessage.Length > 0 ? StoneUi.Good : _fieldItemArmed ? StoneUi.Amber : StoneUi.Ivory,
                    translate: false);
                bannerLbl.Name = "SpellDetailText";
                contentY += 64;

                var ownerInv = vitals.InventoryFor(_fieldPackOwner);
                var ownerTitle = party.Describe(_fieldPackOwner).Title;
                var packBox = StoneUi.Well(rightPanel, 18, contentY, rightW - 36, panelH - contentY - 82);
                if (_fieldItemArmed && reason.Length == 0) packBox.AmberGlow = true;
                int pbW = rightW - 36;
                int pbH = panelH - contentY - 82;

                var packHead = StoneUi.Heading(packBox, GameText.F($"{ownerTitle} · Backpack"), 12, 8, pbW - 24, 22, 12, StoneUi.Amber, translate: false);
                packHead.Name = "FieldPackOwner";
                StoneUi.Rule(packBox, 12, 32, pbW - 24);

                int gridTop = 40;
                // For Remove Curses (38) and Repair Item (56), also surface eligible equipped gear right above the pack.
                if (chosen.Id is 38 or 56)
                {
                    var eligibleWorn = Enumerable.Range(0, ownerInv.Worn.Length)
                        .Where(i => IsSlotEligibleForSpell(chosen.Id, ownerInv.Worn[i], worn: true)).ToArray();
                    if (eligibleWorn.Length > 0)
                    {
                        StoneUi.Body(packBox, chosen.Id == 38 ? "Equipped (cursed):" : "Equipped (broken):", 12, gridTop + 4, 120, 22, 11,
                            chosen.Id == 38 ? StoneUi.Curse : StoneUi.Warn, wrap: false);
                        int wx = 136;
                        foreach (int wi in eligibleWorn)
                        {
                            var wSlot = ownerInv.Worn[wi];
                            int capturedW = wi;
                            var wb = StoneUi.BarButton(packBox, Items.Get(wSlot.Id).Title, wx, gridTop, 118, 24, () =>
                            {
                                _fieldItemWorn = true;
                                _fieldItemSlot = capturedW;
                                if (_fieldItemArmed && reason.Length == 0) CastItemSpell(chosen, capturedW, true);
                                else DrawFieldMagic();
                            }, name: "FieldWorn" + wi, accent: _fieldItemWorn && _fieldItemSlot == wi, fontSize: 11, translate: false);
                            _ = wb;
                            wx += 124;
                            if (wx + 118 > pbW - 12) break;
                        }
                        gridTop += 30;
                    }
                }

                // 6x2 scrollable backpack grid (24 slots = 4 rows of 6 -> _fieldPackRow in 0..2)
                int scrollW = 20;
                int availW = pbW - 24 - scrollW - 8;
                int cellGap = 6;
                int cellW = Math.Clamp((availW - cellGap * 5) / 6, 54, 76);
                int cellH = Math.Clamp((pbH - gridTop - 36 - cellGap) / 2, 62, 82);
                int gridTotalW = cellW * 6 + cellGap * 5;
                int gridStartX = 12 + Math.Max(0, (availW - gridTotalW) / 2);

                var itemFooter = StoneUi.Body(packBox, "", 12, pbH - 26, pbW - 24, 20, 12, StoneUi.Muted, wrap: false, translate: false);
                itemFooter.Name = "FieldItemFooter";

                string DescribeSlot(int idx, bool worn)
                {
                    if (idx < 0) return GameText.T("Click any companion portrait on the left to switch backpacks.");
                    var arr = worn ? ownerInv.Worn : ownerInv.Bag;
                    if (idx >= arr.Length || arr[idx].Empty) return "";
                    var s = arr[idx];
                    var d = Items.Get(s.Id);
                    string extra = d.MaxCharges > 0 ? $" · {s.Charges}/{d.MaxCharges}" : "";
                    if ((s.Flags & 2) != 0) extra += " · " + GameText.T("Broken");
                    if ((s.Flags & 4) != 0) extra += " · " + GameText.T("Cursed");
                    if ((s.Flags & 1) == 0) extra += " · " + GameText.T("Unidentified");
                    return $"{d.Title} · {d.Kind}{extra}";
                }
                itemFooter.Text = DescribeSlot(_fieldItemSlot, _fieldItemWorn);

                for (int i = 0; i < 12; i++)
                {
                    int idx = _fieldPackRow * 6 + i;
                    var slot = ownerInv.Bag[idx];
                    bool elig = IsSlotEligibleForSpell(chosen.Id, slot, worn: false);
                    bool sel = !_fieldItemWorn && _fieldItemSlot == idx;
                    int cx = gridStartX + (i % 6) * (cellW + cellGap);
                    int cy = gridTop + (i / 6) * (cellH + cellGap);
                    int captured = idx;

                    StoneUi.ItemCell(
                        packBox, slot, cx, cy, cellW, cellH,
                        "FieldItem" + idx,
                        InventorySurface.NameOf(slot),
                        selected: sel,
                        onSelect: () =>
                        {
                            if (!elig)
                            {
                                _fieldItemSlot = captured;
                                _fieldItemWorn = false;
                                DrawFieldMagic();
                                return;
                            }
                            if ((_fieldItemArmed || sel) && reason.Length == 0)
                            {
                                CastItemSpell(chosen, captured, worn: false);
                            }
                            else
                            {
                                _fieldItemSlot = captured;
                                _fieldItemWorn = false;
                                _spellMessage = "";
                                DrawFieldMagic();
                            }
                        },
                        onScroll: delta =>
                        {
                            int next = Math.Clamp(_fieldPackRow + delta, 0, 2);
                            if (next != _fieldPackRow) { _fieldPackRow = next; DrawFieldMagic(); }
                        },
                        onDoubleClick: elig && reason.Length == 0 ? () => CastItemSpell(chosen, captured, worn: false) : null,
                        eligible: elig,
                        dimmed: !slot.Empty && !elig,
                        onHoverEnter: () => itemFooter.Text = DescribeSlot(captured, false),
                        onHoverExit: () => itemFooter.Text = DescribeSlot(_fieldItemSlot, _fieldItemWorn),
                        showUnidentifiedMark: chosen.Id == 62);
                }

                StoneUi.ScrollBar(packBox, pbW - 12 - scrollW, gridTop, cellH * 2 + cellGap, _fieldPackRow, 2,
                    delta => { _fieldPackRow = Math.Clamp(_fieldPackRow + delta, 0, 2); DrawFieldMagic(); }, prefix: "FieldPack");
            }

            if (!isItemSpell)
            {
                var detailWell = StoneUi.Well(rightPanel, 18, contentY, rightW - 36, Math.Max(110, panelH - contentY - 90));
                string detailText = _spellMessage.Length > 0 ? _spellMessage
                    : reason.Length > 0 ? reason
                    : GameText.F($"{party.Describe(_fieldCaster).Title} is ready to cast {Items.Title(chosen.Name)}.");
                var detail = StoneUi.Body(detailWell, detailText, 14, 14, rightW - 64, Math.Max(82, panelH - contentY - 118), 14,
                    reason.Length > 0 ? StoneUi.Warn : _spellMessage.Length > 0 ? StoneUi.Good : StoneUi.Ivory, translate: true);
                detail.Name = "SpellDetailText";
            }

            // Bottom action bar: Cast + Return icon tile
            int footY = panelH - 64;
            bool selectedEligible = isItemSpell && _fieldItemSlot >= 0 &&
                IsSlotEligibleForSpell(chosen.Id,
                    (_fieldItemWorn ? vitals.InventoryFor(_fieldPackOwner).Worn : vitals.InventoryFor(_fieldPackOwner).Bag)[_fieldItemSlot],
                    _fieldItemWorn);

            string castCaption = isItemSpell
                ? (selectedEligible ? "Cast" : _fieldItemArmed ? "Choose item…" : "Select item")
                : "Cast";

            var cast = StoneUi.BarButton(rightPanel, castCaption, 18, footY + 8, 176, 40, () =>
            {
                if (isItemSpell)
                {
                    if (selectedEligible)
                        CastItemSpell(chosen, _fieldItemSlot, _fieldItemWorn);
                    else
                    {
                        _fieldItemArmed = true;
                        _spellMessage = "";
                        DrawFieldMagic();
                    }
                }
                else CastFieldMagic(chosen);
            }, name: "CastFieldSpell", disabled: reason.Length != 0, accent: true);
            _ = cast;
        }

        // Bottom-right Exit tile (icon-only Dusk Stone tile with hover tag)
        StoneUi.ActionTile(rightPanel, rightW - 98, panelH - 66, 80, 52, StoneUi.UiIcon("exit"),
            "Return", () => HandleFieldMagicBack(), hover, name: "Leave", shortcut: "Esc");
    }

    string FieldSpellRestriction(CombatSpell spell)
    {
        int id = spell.Id;
        var place = WorldAtlas.Find(MapId)!;
        int flags = WorldAtlas.Map(MapId).MapFlags;
        if ((flags & 2048) == 0) return "Magic cannot be used here.";
        int world = place.World switch { "ForestMoon" => 2, "Morag" => 4, _ => 1 };
        if ((spell.Worlds & world) == 0) return "This spell belongs to another world.";
        bool allowed = _returnFromCampMagic != null ? (spell.Areas & 2) != 0 : (spell.Areas & 1) != 0 ||
            (spell.Areas & 8) != 0 && place.Surface || (spell.Areas & 16) != 0 && FirstPerson && place.Environment != "Outdoor";
        if (!allowed && _returnFromCampMagic != null && (spell.Areas & 1) != 0) return "Leave camp to cast this spell.";
        if (!allowed)
            return (spell.Areas & 2) != 0 ? "Available in camp." : (spell.Areas & 4) != 0 ? "Available in battle." : "This location does not allow the spell.";
        if (id is >= 66 and <= 72 && (flags & 8) == 0) return "The map cannot be read here.";
        if (id is >= 68 and <= 72 && !FirstPerson) return "This spell needs a city or dungeon map.";
        bool supported = id is >= 1 and <= 11 or >= 15 and <= 30 or >= 32 and <= 35 or 37 or >= 44 and <= 53 or >= 63 and <= 67
            || IsSupportedItemSpell(id);
        if (!supported)
            return id is >= 68 and <= 76
                ? "The spell needs the exploration automapper. Its detection effects are not available yet."
                : "This spell’s field effect is not available yet.";
        var state = Journal.Vitals.Current(_fieldCaster);
        if (state.Hp == 0 || (state.Conditions & (CombatCondition.Irritated | CombatCondition.Drugged | CombatCondition.Petrified |
            CombatCondition.Sleep | CombatCondition.Panic | CombatCondition.Crazy)) != 0) return "This party member cannot cast now.";
        if (state.Sp < spell.Cost) return GameText.F($"Requires {spell.Cost} spell points.");
        if (id == 50 && StoryTarget()?.Gesture != Gesture.Levitate) return "Stand beside a climbable passage.";
        var target = Journal.Vitals.Current(_fieldTarget);
        if (id is 15 or 16 or 17 && !target.Conditions.HasFlag(RemainsForSpell(id)))
            return id == 15 ? "Choose a dead companion whose body is intact." : id == 16 ? "Choose a companion’s ashes." : "Choose a companion reduced to dust.";
        if (spell.Target == "SingleFriend" && id is not (15 or 16 or 17) && target.Hp == 0) return "Choose a living party member.";
        if (id == 20 && !Journal.Party.Members.Any(member => Journal.Vitals.Current(member).Conditions.HasFlag(CombatCondition.DeadCorpse)))
            return "Resurrection needs at least one fallen companion with an intact body.";
        if (id == 37 && !Journal.Party.Members.Any(member =>
            Journal.Vitals.Current(member).Hp > 0 &&
            Journal.Inventory.Purse(member).Food < ushort.MaxValue &&
            Journal.Vitals.CarriedWeightOf(member) + Items.FoodWeight <= Journal.Vitals.WeightLimitOf(member)))
            return "The party cannot carry more food.";
        return "";
    }

    void CastItemSpell(CombatSpell spell, int slotIndex, bool worn)
    {
        if (Page != "field-magic" || !Journal.Vitals.Development(_fieldCaster).Spells.Contains(spell.Id) || FieldSpellRestriction(spell) != "")
            return;
        var ownerInv = Journal.Vitals.InventoryFor(_fieldPackOwner);
        var arr = worn ? ownerInv.Worn : ownerInv.Bag;
        if ((uint)slotIndex >= arr.Length || !IsSlotEligibleForSpell(spell.Id, arr[slotIndex], worn)) return;

        var slot = arr[slotIndex];
        var def = Items.Get(slot.Id);

        // Pre-validate room & weight for Duplicate Item (57) BEFORE spending SP
        int emptyBag = -1;
        if (spell.Id == 57)
        {
            if (ownerInv.CarriedWeight + (long)def.Weight > ownerInv.WeightLimit)
            {
                _spellMessage = GameText.T("That would be too heavy to carry.");
                DrawFieldMagic();
                return;
            }
            if (def.Stackable)
                emptyBag = Array.FindIndex(ownerInv.Bag, s => !s.Empty && s.Matches(slot) && s.Amount < 99);
            if (emptyBag < 0)
                emptyBag = Array.FindIndex(ownerInv.Bag, s => s.Empty);
            if (emptyBag < 0)
            {
                _spellMessage = GameText.T("Your pack is full.");
                DrawFieldMagic();
                return;
            }
        }

        var vitals = Journal.Vitals;
        vitals.Reward(_fieldCaster, "SpellPoints", "Decrease", 0, spell.Cost, false);
        int castChance = PartyVitals.SpellCastChance(vitals.Skill(_fieldCaster, 9), CurrentDifficulty);
        if (!BattleGodMode && castChance < 100 && Random.Shared.Next(100) >= castChance)
        {
            _spellMessage = GameText.T("The spell failed.");
            RefreshParty();
            DrawFieldMagic();
            return;
        }

        string casterName = Journal.Party.Describe(_fieldCaster).Title;
        switch (spell.Id)
        {
            case 31: // Charge item
                arr[slotIndex] = slot with { Charges = def.MaxCharges, Recharges = Math.Min(255, slot.Recharges + 1) };
                ownerInv.SaveMemberItems();
                _spellMessage = GameText.F($"{casterName} recharged {def.Title} ({def.MaxCharges}/{def.MaxCharges}).");
                break;
            case 38: // Remove curses
                arr[slotIndex] = slot with { Flags = slot.Flags & ~4 };
                ownerInv.SaveMemberItems();
                _spellMessage = GameText.F($"{casterName} lifted the curse from {def.Title}.");
                break;
            case 56: // Repair item
                arr[slotIndex] = slot with { Flags = slot.Flags & ~2 };
                ownerInv.SaveMemberItems();
                _spellMessage = GameText.F($"{casterName} repaired {def.Title}.");
                break;
            case 57: // Duplicate item
                if (ownerInv.Bag[emptyBag].Empty)
                    ownerInv.Bag[emptyBag] = slot with { Amount = 1 };
                else
                    ownerInv.Bag[emptyBag] = ownerInv.Bag[emptyBag] with { Amount = ownerInv.Bag[emptyBag].Amount + 1 };
                ownerInv.SaveMemberItems();
                _spellMessage = GameText.F($"{casterName} duplicated {def.Title}.");
                break;
            case 62: // Identification
                arr[slotIndex] = slot with { Flags = slot.Flags | 1 };
                ownerInv.SaveMemberItems();
                _spellMessage = GameText.F($"Identified {def.Title} ({def.Kind}, {def.Weight} g, {def.Price} gold).");
                break;
        }
        _fieldItemSlot = -1;
        _fieldItemWorn = false;
        _fieldItemArmed = false;
        RefreshParty();
        DrawFieldMagic();
    }

    void CastFieldMagic(CombatSpell spell)
    {
        if (Page != "field-magic" || !Journal.Vitals.Development(_fieldCaster).Spells.Contains(spell.Id) || FieldSpellRestriction(spell) != "") return;
        int id = spell.Id;
        var climb = id == 50 ? StoryTarget() : null;
        var vitals = Journal.Vitals;
        vitals.Reward(_fieldCaster, "SpellPoints", "Decrease", 0, spell.Cost, false);
        int castChance = PartyVitals.SpellCastChance(vitals.Skill(_fieldCaster, 9), CurrentDifficulty);
        if (!BattleGodMode && castChance < 100 && Random.Shared.Next(100) >= castChance)
        {
            _spellMessage = id switch
            {
                15 => ChangeRemains(_fieldTarget, CombatCondition.DeadAshes, "The spell failed. The body burned to ashes."),
                16 => ChangeRemains(_fieldTarget, CombatCondition.DeadDust, "The spell failed. The ashes fell to dust."),
                _ => "The spell failed."
            };
            RefreshParty();
            DrawFieldMagic();
            return;
        }
        if (climb != null) { ClosePage(); RunStory(climb); return; }
        if (id is 66 or 67) { OpenSpellReading(id); return; }
        if (id is >= 15 and <= 17 || id == 20)
        {
            if (id == 20)
            {
                foreach (int member in Journal.Party.Members.Where(member => vitals.Current(member).Conditions.HasFlag(CombatCondition.DeadCorpse)))
                    vitals.SetRemains(member, CombatCondition.None, true);
                _spellMessage = "The fallen companions return to life at full health.";
            }
            else
            {
                _spellMessage = id switch
                {
                    15 => ChangeRemains(_fieldTarget, CombatCondition.None, "The companion returns to life with 1 HP."),
                    16 => ChangeRemains(_fieldTarget, CombatCondition.DeadCorpse, "The ashes form an intact body."),
                    _ => ChangeRemains(_fieldTarget, CombatCondition.DeadAshes, "The dust changes to ashes.")
                };
            }
            RefreshParty();
            DrawFieldMagic();
            return;
        }
        if (id is >= 32 and <= 35)
        {
            Journal.ActivateLightSpell(id);
        }
        else if (id == 37)
        {
            foreach (int member in Journal.Party.Members)
            {
                if (vitals.Current(member).Hp <= 0) continue;
                var purse = Journal.Inventory.Purse(member);
                if (purse.Food >= ushort.MaxValue) continue;
                if (vitals.CarriedWeightOf(member) + Items.FoodWeight > vitals.WeightLimitOf(member)) continue;
                Journal.Inventory.SetPurse(member, purse with { Food = purse.Food + 1 });
            }
        }
        else if (id is >= 44 and <= 49)
        {
            int tier = (id - 44) % 3 + 1;
            Journal.ActivateBuff(id <= 46 ? 1 : 2, tier * 10, tier switch { 1 => 30, 2 => 90, _ => 180 });
        }
        else if (id is 51 or 52) Journal.ActivateBuff(3, id == 51 ? 15 : 25, id == 51 ? 30 : 180);
        else if (id == 53)
        {
            Journal.ActivateBuff(0, 3, 180); Journal.ActivateBuff(1, 30, 180);
            Journal.ActivateBuff(2, 30, 180); Journal.ActivateBuff(3, 25, 180);
        }
        else if (id is 63 or 64 or 65)
        {
            int tier = id - 62;
            Journal.ActivateBuff(4, tier * 20, tier switch { 1 => 30, 2 => 90, _ => 180 });
        }
        else
        {
            var targets = spell.Target == "AllFriends" ? Journal.Party.Members.Where(member => vitals.Current(member).Hp > 0) : new[] { _fieldTarget };
            foreach (int member in targets)
            {
                if (id is 1 or 8 or 11 or 18 or 19)
                {
                    int percentage = id switch { 1 => 10, 11 => 50, 18 => 75, _ => 25 };
                    vitals.Reward(member, "HitPoints", "Increase", 0, vitals.MaxHp(member) * percentage / 100, false);
                }
                else
                {
                    var condition = id switch
                    {
                        2 or 3 => "Panic", 4 or 5 => "Blind", 6 or 7 => "Diseased", 9 or 10 => "Poisoned", 21 or 22 => "Lamed",
                        23 or 24 => "Aging", 25 => "Petrified", 26 => "Sleep", 27 => "Irritated", 28 => "Drugged", 29 => "Crazy", 30 => "Exhausted", _ => ""
                    };
                    vitals.Heal(member, condition);
                }
            }
        }
        _spellMessage = GameText.F($"{Journal.Party.Describe(_fieldCaster).Title} cast {Items.Title(spell.Name)}.");
        RefreshParty();
        DrawFieldMagic();
    }

    static CombatCondition RemainsForSpell(int spell) => spell switch
    {
        15 => CombatCondition.DeadCorpse, 16 => CombatCondition.DeadAshes, _ => CombatCondition.DeadDust
    };

    string ChangeRemains(int member, CombatCondition remains, string message)
    {
        Journal.Vitals.SetRemains(member, remains);
        return message;
    }
}

internal sealed partial class PartyVitals
{
    internal void SetRemains(int id, CombatCondition remains, bool fullHealth = false)
    {
        var state = Current(id);
        Put(id, state with
        {
            Conditions = (state.Conditions & ~Dead) | remains,
            Hp = remains == CombatCondition.None ? (fullHealth ? MaxHp(id) : 1) : 0
        });
    }
}
