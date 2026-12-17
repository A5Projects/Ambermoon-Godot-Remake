using Godot;

public partial class Expedition
{
    bool _exchangeFromOptions;
    bool _returnToGameOver;
    string? _browsedSaveFolder;

    internal void OpenNativeLoadBrowser() => OpenSaveExchange(false, local: true, loadOnly: true);

    void OpenSaveExchange(bool fromOptions, bool local = false, bool loadOnly = false, bool fromGameOver = false)
    {
        _exchangeFromOptions = fromOptions;
        _returnToGameOver = fromGameOver;
        bool combatMode = CombatActive || _returnToDefeat || _returnToGameOver;
        bool canSave = !loadOnly && !CombatActive && !_returnToDefeat && !_returnToGameOver;
        string initialFolder = local ? PortableSaves.Folder : _browsedSaveFolder ?? PortableSaves.Folder;

        string? suggestedName = canSave ? NativeSaveSlots.DefaultNameForMap(MapId) : null;

        if (combatMode) _inPartyMenu = false;
        var (stage, w, h, _) = BeginStoneOverlay(
            "save-exchange",
            loadOnly ? "Load journey" : "Saved journeys",
            Items.Title(WorldAtlas.Find(MapId)?.Name ?? ""),
            onRailPick: combatMode ? null : id => SelectMember(id),
            activeRailId: CombatActive ? (_fighter?.Id ?? SelectedMemberId) : SelectedMemberId,
            onResize: () => OpenSaveExchange(fromOptions, local, loadOnly, fromGameOver));
        NativeSaveBrowser.Open(stage, initialFolder, loadOnly, LeaveSaveExchange, Load,
            canSave ? Save : null, () => _quickSlot, bounds: new Rect2I(10, 10, w - 20, h - 20),
            rename: canSave ? Rename : null, defaultSaveName: suggestedName,
            setSubEscape: fn => _subEscape = fn, modalHost: _veil ?? (Control)this);

        bool Load(NativeSlot slot, string folder)
        {
            if (!LoadNativeJourney(slot.Directory)) return false;
            _browsedSaveFolder = folder;
            RememberLocalSlot(slot);
            Notify(NativeSaveSlots.LoadedToast(slot, slot.Name));
            return true;
        }

        NativeSlot Save(NativeSlot? target, string folder, string? customName)
        {
            var state = Checkpoint.Capture(this);
            var saved = target == null
                ? NativeSaveSlots.Export(state, folder, customName)
                : NativeSaveSlots.Replace(state, target, customName);
            if (PortableSaves.IsLocal(folder)) RememberLocalSlot(saved);
            _browsedSaveFolder = folder;
            return saved;
        }

        NativeSlot Rename(NativeSlot target, string newName)
        {
            var updated = NativeSaveSlots.Rename(target, newName);
            if (_quickSlot != null && string.Equals(_quickSlot.Directory, updated.Directory, System.StringComparison.OrdinalIgnoreCase))
                _quickSlot = updated;
            return updated;
        }
    }

    void LeaveSaveExchange()
    {
        if (_exchangeFromOptions)
        {
            bool defeat = _returnToDefeat;
            OpenOptions();
            _returnToDefeat = defeat;
        }
        else if (_returnToGameOver)
        {
            _returnToGameOver = false;
            ShowGameOver(_gameOverCause);
        }
        else ReturnFromMenuPage();
    }
}
