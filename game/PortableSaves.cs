using System;
using System.IO;
using System.Linq;
using Godot;

internal static class PortableSaves
{
    static readonly string Session = Guid.NewGuid().ToString("N");
    static string? _resolvedGameDir;

    internal static string WritableBaseDirectory()
    {
        if (OS.HasFeature("editor")) return ProjectSettings.GlobalizePath("res://..");
        if (_resolvedGameDir != null) return _resolvedGameDir;
        string exeDir = Path.GetDirectoryName(OS.GetExecutablePath())!;
        string savesDir = NativeSaveSlots.FindDirectory(exeDir, "Saves") ?? Path.Combine(exeDir, "Saves");
        string probeDir = Directory.Exists(savesDir) ? savesDir : exeDir;
        if (CanWriteDirectory(probeDir)) return _resolvedGameDir = exeDir;
        string fallback = OS.GetUserDataDir();
        GD.PushWarning($"Executable folder '{exeDir}' is not writable; using user data folder '{fallback}'.");
        return _resolvedGameDir = fallback;
    }

    static bool CanWriteDirectory(string dir)
    {
        string probe = Path.Combine(dir, ".ambermoon-probe-" + Guid.NewGuid().ToString("N"));
        try
        {
            using (new FileStream(probe, FileMode.CreateNew, System.IO.FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose)) { }
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    internal static string Folder
    {
        get
        {
            string game;
            var args = OS.GetCmdlineUserArgs();
            if (args.Any(arg => arg.StartsWith("--check=")))
            {
                string output = args.FirstOrDefault(arg => arg.StartsWith("--out="))?[6..] ?? Path.GetTempPath();
                var testSession=args.FirstOrDefault(arg=>arg.StartsWith("--save-check-session="))?[21..];
                game = Path.Combine(output,"save-check-"+(Guid.TryParseExact(testSession,"N",out var id) ? id.ToString("N") : Session));
            }
            else
            {
                game = WritableBaseDirectory();
            }
            string root = NativeSaveSlots.ResolveDirectoryOrCanonical(game, "Saves");
            if (Checkpoint.RegPractice) root = NativeSaveSlots.ResolveDirectoryOrCanonical(root, "practice");
            return Path.GetFullPath(NativeSaveSlots.ResolveDirectoryOrCanonical(root, CampaignEdition.SaveFolder));
        }
    }

    internal static bool IsLocal(string folder) =>
        string.Equals(
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)),
            Path.TrimEndingDirectorySeparator(Folder),
            OperatingSystem.IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase);

    internal static NativeSlot? Latest() => NativeSaveSlots.Preferred(Folder,NativeSaveSlots.List(Folder));

    internal static Checkpoint Read(string directory)
    {
        if (!CampaignEdition.Advanced || NativeSave.IsAdvancedSlot(directory)) return NativeSaveSlots.Import(directory);
        var classic=CampaignEdition.ReadOriginal(()=>NativeSaveSlots.Import(directory));
        return NativeSave.UpgradeClassic(classic);
    }
}

public partial class Expedition
{
    NativeSlot? _quickSlot;

    internal void RememberLocalSlot(NativeSlot slot)
    {
        _quickSlot = null;
        if (!PortableSaves.IsLocal(Path.GetDirectoryName(slot.Directory)!)) return;
        try
        {
            if (NativeSave.IsAdvancedSlot(slot.Directory)!=CampaignEdition.Advanced) return;
            _quickSlot=slot;
            NativeSaveSlots.SelectLocal(slot);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning("Could not remember the current save slot: "+e.Message);
        }
    }

    internal NativeSlot? QuickOrAutoLoadSlot() =>
        NativeSaveSlots.FindSlot(PortableSaves.Folder, NativeSaveSlots.QuicksaveSlot)
        ?? NativeSaveSlots.FindSlot(PortableSaves.Folder, NativeSaveSlots.AutosaveSlot);

    internal NativeSlot? QuickLoadSlot() =>
        QuickOrAutoLoadSlot()
        ?? (_quickSlot != null && Directory.Exists(_quickSlot.Directory) ? _quickSlot : null)
        ?? PortableSaves.Latest();

    internal void QuickSaveNative()
    {
        var state = Checkpoint.Capture(this);
        var saved = NativeSaveSlots.SaveQuick(state, PortableSaves.Folder);
        RememberLocalSlot(saved);
    }

    internal NativeSlot AutoSaveNative()
    {
        var state = Checkpoint.Capture(this);
        var saved = NativeSaveSlots.SaveAuto(state, PortableSaves.Folder);
        if (_quickSlot == null || !Directory.Exists(_quickSlot.Directory)) _quickSlot = saved;
        return saved;
    }
}
