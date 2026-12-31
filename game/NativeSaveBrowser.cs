using System;
using System.IO;
using Godot;
using static Interface;

internal static class NativeSaveBrowser
{
    private static SaveSortMode _sortMode = SaveSortMode.Date;
    internal static SaveSortMode SortMode => _sortMode;
    internal static void ResetSortMode() => _sortMode = SaveSortMode.Date;

    internal static void Open(Control parent, string initialFolder, bool loadOnly, Action back,
        Func<NativeSlot, string, bool> load, Func<NativeSlot?, string, string?, NativeSlot>? save = null,
        Func<NativeSlot?>? quickSlot = null, Rect2I? bounds = null,
        Func<NativeSlot, string, NativeSlot>? rename = null, string? defaultSaveName = null,
        Action<Func<bool>?>? setSubEscape = null, Control? modalHost = null)
    {
        var rect = bounds ?? new Rect2I(60, 69, 840, 464);
        var panel = StoneUi.Panel(parent, rect.Position.X, rect.Position.Y, rect.Size.X, rect.Size.Y, inset: false, brass: true);
        int pw = rect.Size.X, ph = rect.Size.Y;

        StoneUi.Heading(panel, loadOnly ? "Load journey" : "Saved journeys", 22, 14, pw - 236, 26, 14, StoneUi.Amber);
        string edition = GameText.T(CampaignEdition.Advanced ? "Advanced" : "Original");
        StoneUi.Body(panel, GameText.F($"{edition} campaign   ·   Ambermoon.net save slots"), 22, 44, pw - 236, 22, 13, StoneUi.Muted, wrap: false, translate: false);
        static string SortLabel(SaveSortMode mode) => GameText.T(mode == SaveSortMode.Date ? "Sort: Date" : "Sort: Name");
        Button sortBtn = null!;
        StoneUi.Rule(panel, 22, 72, pw - 44);

        var entry = Put(panel, new LineEdit { Name = "ExchangeFolder", Text = initialFolder }, 22, 84, pw - 322, 34);
        StoneUi.StyleLineEdit(entry, 13);

        bool canExport = save != null;
        LineEdit? nameInput = null;
        Button? renameBtn = null;
        bool userEditedName = false;
        if (canExport)
        {
            StoneUi.Body(panel, "Save name", 22, 130, 108, 22, 13, StoneUi.Muted, wrap: false);
            nameInput = Put(panel, new LineEdit
            {
                Name = "SaveNameInput",
                Text = defaultSaveName ?? "",
                PlaceholderText = GameText.T("Enter save name…"),
                MaxLength = NativeSaveSlots.MaxNameLength,
                ClearButtonEnabled = true,
                SelectAllOnFocus = true
            }, 132, 124, pw - 294, 34);
            StoneUi.StyleLineEdit(nameInput, 13);
        }

        int listY = canExport ? 168 : 130;
        int listH = Math.Max(96, ph - listY - 134);
        var list = Put(panel, new ItemList { Name = "ExchangeSlots", AllowReselect = true }, 22, listY, pw - 44, listH);
        StoneUi.StyleItemList(list, 14);

        var status = StoneUi.Body(panel, "", 22, ph - 122, pw - 44, 56, 13, StoneUi.Amber, translate: false);
        status.Name = "ExchangeStatus";

        NativeSlot[] slots = [];
        string directory = "";
        Control? replaceModal = null;
        FileDialog? folderPicker = null;

        int footY = ph - 54;
        const int footGap = 8;
        int availW = pw - 44 - footGap * 3;
        int retW = Math.Clamp(availW * 20 / 100, 102, 148);
        int loadW = Math.Clamp(availW * 24 / 100, 118, 166);
        int saveW = Math.Clamp(availW * 27 / 100, 134, 186);
        int repW = Math.Clamp(availW - retW - loadW - saveW, 136, 194);
        int xLoad = 22;
        int xSave = xLoad + loadW + footGap;
        int xRep = xSave + saveW + footGap;
        var read = StoneUi.BarButton(panel, "Load selected", xLoad, footY, loadW, 38, Load, name: "ImportSlot", accent: true);
        Button write = null!, replace = null!;
        write = StoneUi.BarButton(panel, "Save to new slot", xSave, footY, saveW, 38, () => Save(false), name: "ExportSlot", disabled: !canExport);
        replace = StoneUi.BarButton(panel, "Replace selected…", xRep, footY, repW, 38, ConfirmReplace, name: "ReplaceSlot");
        StoneUi.BarButton(panel, "Return", pw - 22 - retW, footY, retW, 38, back);

        StoneUi.BarButton(panel, "Browse…", pw - 152, 84, 130, 34, ChooseFolder, name: "ChooseSaveFolder");
        StoneUi.BarButton(panel, "Game folder", pw - 290, 84, 130, 34, () => { entry.Text = PortableSaves.Folder; Refresh(); });
        sortBtn = StoneUi.BarButton(panel, SortLabel(_sortMode), pw - 210, 22, 188, 36, ToggleSort,
            name: "SaveSortToggle", tip: "Toggle save list sorting between newest date and name", fontSize: 13, translate: false);
        if (canExport)
            renameBtn = StoneUi.BarButton(panel, "Rename", pw - 152, 124, 130, 34, RenameSelected,
                name: "RenameSlot", disabled: true, tip: "Rename the selected save slot");

        void ToggleSort()
        {
            string? selectedDir = null;
            var sel = list.GetSelectedItems();
            if (sel.Length > 0 && sel[0] >= 0 && sel[0] < slots.Length)
                selectedDir = slots[sel[0]].Directory;
            _sortMode = _sortMode == SaveSortMode.Date ? SaveSortMode.Name : SaveSortMode.Date;
            sortBtn.Text = SortLabel(_sortMode);
            if (slots.Length > 0)
                PopulateSorted(selectedDir);
        }

        void PopulateSorted(string? preserveDir = null, string? requestedFolderName = null)
        {
            list.Clear();
            slots = NativeSaveSlots.SortForDisplay(slots, _sortMode);
            foreach (var s in slots) list.AddItem(NativeSaveSlots.FormatListLabel(s));
            if (slots.Length > 0)
            {
                int sel = -1;
                if (!string.IsNullOrEmpty(preserveDir))
                    sel = Array.FindIndex(slots, s => string.Equals(s.Directory, preserveDir, StringComparison.OrdinalIgnoreCase));
                if (sel < 0 && !string.IsNullOrEmpty(requestedFolderName))
                    sel = Array.FindIndex(slots, s => string.Equals(Path.GetFileName(s.Directory), requestedFolderName, StringComparison.OrdinalIgnoreCase));
                if (sel < 0)
                {
                    var preferred = (PortableSaves.IsLocal(directory) ? quickSlot?.Invoke() : null) ?? NativeSaveSlots.Preferred(directory, slots);
                    if (preferred != null) sel = Array.FindIndex(slots, s => s.Directory == preferred.Directory);
                }
                list.Select(Math.Max(0, sel));
            }
            UpdateButtons();
        }

        entry.TextSubmitted += _ => Refresh();
        entry.TextChanged += _ => { list.Clear(); slots = []; read.Disabled = write.Disabled = replace.Disabled = true; if (renameBtn != null) renameBtn.Disabled = true; status.Text = GameText.T("Press Enter to list this folder."); };
        if (nameInput != null)
        {
            nameInput.TextChanged += _ => { userEditedName = true; UpdateButtons(); };
            nameInput.TextSubmitted += _ => nameInput.ReleaseFocus();
        }
        list.ItemSelected += _ => UpdateButtons();
        list.ItemActivated += _ => Load();
        Refresh();

        void Refresh()
        {
            list.Clear(); slots = []; directory = ""; read.Disabled = write.Disabled = replace.Disabled = true;
            if (renameBtn != null) renameBtn.Disabled = true;
            try
            {
                var path = NativeSaveSlots.Folder(entry.Text.Trim());
                string requested = Path.GetFileName(Path.TrimEndingDirectorySeparator(entry.Text.Trim()));
                slots = NativeSaveSlots.List(path);
                entry.Text = directory = path;
                PopulateSorted(requestedFolderName: requested);
                status.Text = slots.Length == 0 ? GameText.T("No saved journeys in this folder.") : "";
                if (slots.Length > 0) UpdateButtons();
            }
            catch (Exception e) { directory = ""; status.Text = GameText.T(e.Message); }
        }
        void UpdateButtons()
        {
            var selection = list.GetSelectedItems();
            read.Disabled = selection.Length == 0;
            bool canWriteFolder = directory.Length > 0 && NativeSaveSlots.CanWriteEdition(directory);
            write.Disabled = !canExport || !canWriteFolder;
            bool selectedAutosave = !read.Disabled && NativeSaveSlots.IsAutosave(slots[selection[0]].Number);
            bool selectedQuicksave = !read.Disabled && NativeSaveSlots.IsQuicksave(slots[selection[0]].Number);
            replace.Disabled = write.Disabled || read.Disabled || slots[selection[0]].Number > NativeSaveSlots.QuicksaveSlot || selectedAutosave;
            bool classic = false;
            try { classic = !read.Disabled && CampaignEdition.Advanced && !NativeSave.IsAdvancedSlot(slots[selection[0]].Directory); }
            catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                read.Disabled = replace.Disabled = true;
                if (renameBtn != null) renameBtn.Disabled = true;
                status.Text = GameText.T(e.Message);
                return;
            }
            if (classic)
            {
                replace.Disabled = true;
                if (renameBtn != null) renameBtn.Disabled = true;
                status.Text = GameText.T("Classic save. Load it to continue in Advanced.");
            }
            else if (!canWriteFolder)
            {
                if (renameBtn != null) renameBtn.Disabled = true;
                status.Text = GameText.T("Choose the Advanced game folder to save this journey.");
            }
            else if (selectedAutosave && canExport)
            {
                if (renameBtn != null) renameBtn.Disabled = true;
                status.Text = GameText.T("Autosave is managed automatically and cannot be overwritten manually.");
            }
            else
            {
                if (renameBtn != null)
                {
                    string typed = NativeSaveSlots.SanitizeName(nameInput?.Text);
                    renameBtn.Disabled = rename == null || replace.Disabled || selectedQuicksave || typed.Length == 0 || typed == slots[selection[0]].Name;
                }
                if (slots.Length > 0) status.Text = "";
            }
        }
        void Load()
        {
            var selection = list.GetSelectedItems();
            if (selection.Length == 0 || slots.Length == 0) return;
            try
            {
                var native = slots[selection[0]];
                if (!load(native, directory)) status.Text = GameText.T("This saved position or party could not be loaded.");
            }
            catch (Exception e) { status.Text = GameText.T(e.Message); }
        }
        void RenameSelected()
        {
            if (rename == null || nameInput == null || renameBtn == null || renameBtn.Disabled) return;
            var selection = list.GetSelectedItems();
            if (selection.Length == 0 || slots.Length == 0) return;
            var target = slots[selection[0]];
            string nextName = NativeSaveSlots.SanitizeName(nameInput.Text);
            if (nextName.Length == 0) return;
            try
            {
                var updated = rename(target, nextName);
                userEditedName = false;
                Refresh();
                int idx = Array.FindIndex(slots, s => s.Number == updated.Number);
                if (idx >= 0) list.Select(idx);
                UpdateButtons();
                status.Text = GameText.F($"Renamed slot {updated.Number:00} to “{updated.Name}”.");
            }
            catch (Exception e) { status.Text = GameText.T(e.Message); }
        }
        void ConfirmReplace()
        {
            if (replaceModal != null && GodotObject.IsInstanceValid(replaceModal)) return;
            var selection = list.GetSelectedItems();
            if (selection.Length == 0 || replace.Disabled) return;
            var target = slots[selection[0]];
            string typed = userEditedName && !NativeSaveSlots.IsQuicksave(target.Number) ? NativeSaveSlots.SanitizeName(nameInput?.Text) : "";
            string? nextName = typed.Length > 0 ? typed : null;
            string dialogText = NativeSaveSlots.IsQuicksave(target.Number)
                ? GameText.F($"Replace quicksave ({target.Name}) with this journey?")
                : nextName != null && nextName != target.Name
                    ? GameText.F($"Replace slot {target.Number:00} ({target.Name}) as “{nextName}”?")
                    : GameText.F($"Replace slot {target.Number:00} ({target.Name}) with this journey?");

            var host = modalHost ?? parent;
            var modal = new ColorRect
            {
                Name = "ConfirmReplace",
                Color = new Color(0.02f, 0.024f, 0.02f, 0.72f),
                MouseFilter = Control.MouseFilterEnum.Stop,
                ZIndex = 120
            };
            host.AddChild(modal);
            modal.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            replaceModal = modal;

            var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            modal.AddChild(center);
            center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

            const int mw = 496, mh = 204;
            var frame = new Control { CustomMinimumSize = new Vector2(mw, mh), MouseFilter = Control.MouseFilterEnum.Stop };
            center.AddChild(frame);
            var dialog = StoneUi.Panel(frame, 0, 0, mw, mh, inset: false, brass: true);
            StoneUi.Heading(dialog, "Replace saved journey?", 20, 14, mw - 40, 26, 14, StoneUi.Amber);
            StoneUi.Rule(dialog, 20, 44, mw - 40);
            var well = StoneUi.Well(dialog, 20, 54, mw - 40, 80);
            StoneUi.Body(well, dialogText, 14, 10, mw - 68, 60, 14, StoneUi.Ivory,
                align: HorizontalAlignment.Center, valign: VerticalAlignment.Center, translate: false);

            void Dismiss()
            {
                if (replaceModal == modal) replaceModal = null;
                setSubEscape?.Invoke(null);
                if (GodotObject.IsInstanceValid(modal))
                {
                    modal.Hide();
                    modal.QueueFree();
                }
            }

            modal.TreeExited += () =>
            {
                if (replaceModal == modal)
                {
                    replaceModal = null;
                    setSubEscape?.Invoke(null);
                }
            };
            setSubEscape?.Invoke(() => { Dismiss(); return true; });

            StoneUi.BarButton(dialog, "Cancel   Esc", 20, mh - 52, 212, 38, Dismiss, name: "ConfirmReplaceCancel");
            StoneUi.BarButton(dialog, "Replace", mw - 232, mh - 52, 212, 38, () => { Dismiss(); Save(true, target, nextName); },
                name: "ConfirmReplaceOk", accent: true);
        }
        void Save(bool overwrite, NativeSlot? target = null, string? customName = null)
        {
            if (save == null) return;
            if (entry.Text != directory) Refresh();
            if (directory.Length == 0 || write.Disabled) return;
            try
            {
                string? chosenName = overwrite ? customName : NativeSaveSlots.SanitizeName(nameInput?.Text);
                var saved = save(overwrite ? target : null, directory, string.IsNullOrEmpty(chosenName) ? null : chosenName);
                userEditedName = false;
                Refresh();
                int idx = Array.FindIndex(slots, s => s.Number == saved.Number);
                if (idx >= 0) list.Select(idx);
                if (nameInput != null) nameInput.Text = saved.Name;
                UpdateButtons();
                status.Text = NativeSaveSlots.IsQuicksave(saved.Number)
                    ? GameText.F($"Quicksave saved ({saved.Name}).")
                    : GameText.F($"Journey saved in Save.{saved.Number:00} ({saved.Name}).");
            }
            catch (Exception e) { status.Text = GameText.T(e.Message); }
        }
        void ChooseFolder()
        {
            if (folderPicker != null && GodotObject.IsInstanceValid(folderPicker)) return;
            var picker = new FileDialog
            {
                Access = FileDialog.AccessEnum.Filesystem,
                FileMode = FileDialog.FileModeEnum.OpenDir,
                Title = GameText.T("Choose the Ambermoon.net save folder"),
                Exclusive = true,
                Transient = true
            };
            panel.AddChild(picker);
            folderPicker = picker;
            if (Directory.Exists(directory)) picker.CurrentDir = directory;

            void ClosePicker()
            {
                if (folderPicker == picker) folderPicker = null;
                setSubEscape?.Invoke(null);
                if (GodotObject.IsInstanceValid(picker))
                {
                    picker.Hide();
                    picker.QueueFree();
                }
            }

            picker.TreeExited += () =>
            {
                if (folderPicker == picker)
                {
                    folderPicker = null;
                    setSubEscape?.Invoke(null);
                }
            };
            setSubEscape?.Invoke(() => { ClosePicker(); return true; });

            picker.DirSelected += path => { ClosePicker(); entry.Text = path; Refresh(); };
            picker.Canceled += ClosePicker;
            picker.CloseRequested += ClosePicker;
            picker.PopupCenteredClamped(new Vector2I(720, 460), .9f);
        }
    }
}
