using System;
using System.Linq;
using Godot;
using static Interface;

public partial class Expedition
{
    void OpenWorldRiddle(WorldMap map, WorldEvent e, Action solved)
    {
        var (stage, w, h, _) = BeginStoneOverlay(
            "world-riddle",
            "The stone head",
            Items.Title(map.Name),
            activeRailId: SelectedMemberId,
            onResize: () => OpenWorldRiddle(map, e, solved));

        int pw = Math.Min(w - 28, 820), ph = Math.Min(h - 28, 490);
        var panel = StoneUi.Panel(stage, (w - pw) / 2, (h - ph) / 2, pw, ph, inset: false, brass: true);
        StoneUi.Heading(panel, "The stone head", 22, 16, pw - 44, 26, 14, StoneUi.Amber);
        StoneUi.Rule(panel, 22, 48, pw - 44);

        var qWell = StoneUi.Well(panel, 22, 58, pw - 224, 164);
        StoneUi.Body(qWell, Journal.FormatText(map.GetText(e.RiddleTextIndex)), 14, 12, pw - 252, 140, 14, StoneUi.Ivory, translate: false);

        var headWell = StoneUi.Well(panel, pw - 190, 58, 168, 164);
        Picture(headWell, "res://art/party/stone_head.png", 6, 6, 156, 152);

        var words = Put(panel, new OptionButton(), 22, 240, 340, 36);
        StoneUi.StyleOptionButton(words, 13);
        words.AddItem(GameText.T("Choose a known word…"), -1);
        foreach (int id in Journal.KnownWords.OrderBy(i => _dialogue.Word(i), StringComparer.Create(GameText.Culture, true))) words.AddItem(_dialogue.Word(id), id);
        words.Selected = 0;

        var entry = Put(panel, new LineEdit { PlaceholderText = GameText.T("Say a word…"), MaxLength = 60, KeepEditingOnTextSubmit = true },
            22, 292, pw - 204, 40);
        StoneUi.StyleLineEdit(entry, 14);

        var response = StoneUi.Body(panel, "", 24, 344, pw - 48, 48, 13, StoneUi.Warn, translate: false);

        bool Correct(int id) => id == e.AnswerDictIndex1 || id == e.AnswerDictIndex2 && id != 0xffff;
        void Answer(int? id)
        {
            if (id.HasValue) Journal.Learn(id.Value);
            if (id is int answer && Correct(answer))
            {
                _afterStoryWindowClosed = solved;
                ShowPage("map-story", "The stone head", Journal.FormatText(map.GetText(e.SolutionTextIndex)), null, "Continue", ClosePage);
            }
            else { response.Text = GameText.T("The stone head rejects that answer."); entry.SelectAll(); entry.GrabFocus(); }
        }
        void AnswerWord(string word)
        {
            if (string.IsNullOrWhiteSpace(word)) return;
            foreach (int id in new[] { e.AnswerDictIndex1, e.AnswerDictIndex2 })
                if (Correct(id) && _dialogue.Word(id).Equals(word.Trim(), StringComparison.OrdinalIgnoreCase))
                { Answer(id); return; }
            Answer(_dialogue.WordId(word));
        }

        words.ItemSelected += index => { if (index > 0) Answer(words.GetItemId((int)index)); };
        entry.TextSubmitted += AnswerWord;
        StoneUi.BarButton(panel, "Answer", pw - 170, 292, 148, 40, () => AnswerWord(entry.Text), accent: true);
        StoneUi.BarButton(panel, "Return   Esc", pw - 186, ph - 54, 164, 38, ClosePage);
        _primary = () => AnswerWord(entry.Text);
        entry.GrabFocus();
    }

    void AskMapQuestion(WorldMap map, WorldEvent e, Action<bool> answer)
    {
        bool numeric = e.ConditionType == "EnterNumber";
        var (stage, w, h, _) = BeginStoneOverlay(
            "map-question",
            numeric ? "Which number?" : "Say a word",
            Items.Title(map.Name),
            activeRailId: SelectedMemberId,
            onResize: () => AskMapQuestion(map, e, answer));

        int pw = Math.Min(w - 40, 620), ph = 290;
        var panel = StoneUi.Panel(stage, (w - pw) / 2, (h - ph) / 2, pw, ph, inset: false, brass: true);
        StoneUi.Heading(panel, numeric ? "Which number?" : "Say a word", 22, 18, pw - 44, 26, 14, StoneUi.Amber);
        StoneUi.Rule(panel, 22, 50, pw - 44);

        var entry = Put(panel, new LineEdit { MaxLength = numeric ? 4 : 60 }, 24, 76, pw - 48, 40);
        StoneUi.StyleLineEdit(entry, 14);

        void Submit(string input)
        {
            bool correct;
            if (numeric)
            {
                if (!int.TryParse(input, out int n) || n is < 0 or > 9999) return;
                correct = (n == e.ObjectIndex) == (e.Value != 0);
            }
            else correct = _dialogue.Word(e.ObjectIndex).Equals(input.Trim(), StringComparison.OrdinalIgnoreCase);
            ClosePage();
            answer(correct);
        }

        if (!numeric)
        {
            var words = Put(panel, new OptionButton(), 24, 132, pw - 48, 36);
            StoneUi.StyleOptionButton(words, 13);
            words.AddItem(GameText.T("Choose a known word…"));
            foreach (int id in Journal.KnownWords.OrderBy(_dialogue.Word, StringComparer.Create(GameText.Culture, true))) words.AddItem(_dialogue.Word(id));
            words.ItemSelected += index => { if (index > 0) Submit(words.GetItemText((int)index)); };
        }

        StoneUi.BarButton(panel, "Return", 24, ph - 58, 176, 38, ClosePage);
        _primary = () => Submit(entry.Text);
        StoneUi.BarButton(panel, "Answer", pw - 208, ph - 58, 184, 38, _primary, accent: true);
        entry.TextSubmitted += Submit;
        entry.GrabFocus();
    }
}
