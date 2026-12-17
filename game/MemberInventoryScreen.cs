using System;
using System.Linq;
using Godot;

internal sealed partial class InventoryScreen
{
    void DrawCharacterSheet(Control root, int x, int y, int w, int h, Companion member)
    {
        var panel = StoneUi.Panel(root, x, y, w, h, inset: false, brass: true);
        var v = _journey!.Vitals;
        int id = member.Id;
        var d = v.Development(id);
        var status = v.Current(id);
        var profile = v.BattleProfile(CombatBattle.Profiles[id]);

        // Header banner: Portrait + Amber Title + Race/Gender/Age/Level + Status pill
        var pWell = StoneUi.Well(panel, 18, 16, 82, 88);
        Interface.Picture(pWell, _journey.MemberPortrait(id, _redrawn), 4, 4, 74, 80);
        StoneUi.Heading(panel, member.Title, 114, 18, w - 340, 28, 21, StoneUi.Amber, translate: false);

        string role = GameText.T(member.Vocation), race = GameText.T(member.Race), gender = GameText.T(member.Gender);
        StoneUi.Body(panel, GameText.F($"Level {d.Level} {role}   ·   {race}   ·   {gender}   ·   Age {member.Age}"),
            114, 52, w - 134, 24, 14, StoneUi.Ivory, wrap: false, translate: false);

        string conditions = status.Conditions == CombatCondition.None ? GameText.T("Healthy") : GameText.Conditions(status.Conditions);
        Color condCol = status.Conditions == CombatCondition.None ? StoneUi.Good : StoneUi.Warn;
        StoneUi.Body(panel, conditions, 114, 80, w - 134, 24, 13, condCol, wrap: false, translate: false);

        StoneUi.Rule(panel, 18, 114, w - 36);

        // 3 Balanced Dusk Stone Columns: Vitals | Attributes | Skills
        int colGap = 12;
        int colW = (w - 36 - colGap * 2) / 3;
        int colY = 126;
        int colH = h - colY - 16;

        Column("Vitals", 18, colY, colW, colH, new[]
        {
            ("Health", $"{status.Hp} / {v.MaxHp(id)}"),
            ("Spell points", $"{status.Sp} / {v.MaxSp(id)}"),
            ("Experience", d.Experience.ToString()),
            ("Training points", d.Tp.ToString()),
            ("Spell learning", d.Slp.ToString()),
            ("Attack", profile.Attack.ToString()),
            ("Defense", profile.Defense.ToString()),
            ("Attacks per round", d.Apr.ToString()),
            ("Carry load", $"{_state.CarriedWeight / 1000.0:0.0} / {_state.WeightLimit / 1000} kg")
        });

        string[] attrNames = ["Strength", "Intelligence", "Dexterity", "Speed", "Stamina", "Charisma", "Luck", "Anti-magic"];
        Column("Attributes", 18 + colW + colGap, colY, colW, colH,
            attrNames.Select((name, i) => (name, v.Attribute(id, i).ToString())).ToArray());

        Column("Skills", 18 + (colW + colGap) * 2, colY, w - 36 - (colW + colGap) * 2, colH,
            CampaignServices.Skills.Select((name, i) => (name, v.Skill(id, i).ToString())).ToArray());

        void Column(string title, int cx, int cy, int cw, int ch, (string Name, string Value)[] rows)
        {
            var well = StoneUi.Well(panel, cx, cy, cw, ch);
            StoneUi.Heading(well, title, 12, 10, cw - 24, 22, 14, StoneUi.Amber);
            StoneUi.Rule(well, 12, 36, cw - 24);
            int rowH = Math.Clamp((ch - 48) / Math.Max(1, rows.Length), 24, 30);
            for (int i = 0; i < rows.Length; i++)
            {
                int ry = 44 + i * rowH;
                if (i % 2 == 1)
                    Interface.Put(well, new ColorRect { Color = new Color(1, 1, 1, 0.028f), MouseFilter = Control.MouseFilterEnum.Ignore }, 8, ry - 1, cw - 16, rowH - 2);
                StoneUi.Body(well, rows[i].Name, 12, ry + 2, cw - 96, rowH - 4, 13, StoneUi.Sage, wrap: false);
                StoneUi.Body(well, rows[i].Value, cw - 92, ry + 2, 80, rowH - 4, 13, StoneUi.Ivory, wrap: false, translate: false, align: HorizontalAlignment.Right);
            }
        }
    }
}
