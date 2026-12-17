using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;

internal sealed record NativeSlot(int Number,string Name,string Directory);

internal static class NativeSaveSlots
{
    static readonly string[] Files=NativeSave.Names;
    static readonly string[] Languages=["english","german","french","czech","polish"];
    internal const int ManualSlotMax = 28;
    internal const int QuicksaveSlot = 29;
    internal const int AutosaveSlot = 30;
    internal const int MaxNameLength = 38;
    const string CompanionFile="Godot-journey.json";
    sealed record ExtraState(Dictionary<string,string> Hashes,Checkpoint Journey);

    internal static bool IsQuicksave(int slot) => slot == QuicksaveSlot;
    internal static bool IsAutosave(int slot) => slot == AutosaveSlot;
    internal static bool IsSpecialSlot(int slot) => slot is QuicksaveSlot or AutosaveSlot;

    internal static string FormatListLabel(NativeSlot slot)
    {
        string detail = slot.Name.Length == 0 ? GameText.T("Ambermoon journey") : slot.Name;
        if (IsQuicksave(slot.Number)) return GameText.F($"Quicksave    {detail}");
        if (IsAutosave(slot.Number)) return GameText.F($"Autosave    {detail}");
        return GameText.F($"Slot {slot.Number:00}    {detail}");
    }

    internal static string LoadedToast(NativeSlot slot, string? extra = null)
    {
        if (IsQuicksave(slot.Number))
            return string.IsNullOrEmpty(extra) ? GameText.T("Loaded quicksave") : GameText.T("Loaded quicksave   ·   ") + extra;
        if (IsAutosave(slot.Number))
            return string.IsNullOrEmpty(extra) ? GameText.T("Loaded autosave") : GameText.T("Loaded autosave   ·   ") + extra;
        return string.IsNullOrEmpty(extra)
            ? GameText.F($"Loaded slot {slot.Number:00}")
            : GameText.F($"Loaded slot {slot.Number:00}   ·   ") + extra;
    }

    internal static string SanitizeName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "";
        var sb = new StringBuilder(Math.Min(name.Length, MaxNameLength));
        foreach (char ch in name.Trim())
        {
            if (ch is '\r' or '\n' or '\t') sb.Append(' ');
            else if (!char.IsControl(ch)) sb.Append(ch);
            if (sb.Length >= MaxNameLength) break;
        }
        return sb.ToString().Trim();
    }

    internal static string DefaultNameForMap(int mapId)
    {
        string place = "";
        try { place = Items.Title(WorldAtlas.Find(mapId)?.Name ?? ""); }
        catch { }
        if (string.IsNullOrWhiteSpace(place)) place = GameText.F($"Map {mapId}");
        string stamp = DateTime.Now.ToString("MM-dd HH-mm");
        int maxPlace = Math.Max(8, MaxNameLength - stamp.Length - 3);
        if (place.Length > maxPlace) place = place[..maxPlace].TrimEnd();
        return SanitizeName($"{place} - {stamp}");
    }

    internal static string DefaultName(Checkpoint state) => DefaultNameForMap(state.Map);

    internal static string Folder(string chosen)
    {
        string full=Path.TrimEndingDirectorySeparator(Path.GetFullPath(chosen));
        if (File.Exists(Path.Combine(full,Files[0])) && Path.GetFileName(full).StartsWith("Save.",StringComparison.OrdinalIgnoreCase))
            full=Path.GetDirectoryName(full)!;
        if (Directory.Exists(Path.Combine(full,"Saves"))) full=Path.Combine(full,"Saves");
        else if (Directory.Exists(Path.Combine(full,"SavesRemake"))) full=Path.Combine(full,"SavesRemake");
        if (Path.GetFileName(full).Equals("Saves",StringComparison.OrdinalIgnoreCase) ||
            Path.GetFileName(full).Equals("SavesRemake",StringComparison.OrdinalIgnoreCase))
        {
            if (File.Exists(Path.Combine(full,"Saves")) ||
                Directory.Exists(full) && Directory.EnumerateDirectories(full,"Save.??").Any()) return full;
            string preferred=Path.Combine(full,CampaignEdition.SaveFolder);
            var choices=new[]{CampaignEdition.Advanced,!CampaignEdition.Advanced}
                .SelectMany(advanced=>Languages.Select(language=>Path.Combine(full,advanced ? "advanced_"+language : language)))
                .Prepend(preferred).Distinct(StringComparer.OrdinalIgnoreCase).Where(Directory.Exists).ToArray();
            full=choices.FirstOrDefault(folder=>Directory.EnumerateDirectories(folder,"Save.??").Any()) ??
                choices.FirstOrDefault() ?? preferred;
        }
        return full;
    }

    static byte[]? ReadIndex(string file)=>File.Exists(file) ? File.ReadAllBytes(file) : null;
    static byte[] LegacyIndex(byte[]? source)
    {
        byte[] bytes=source?.ToArray()??[];
        if (bytes.Length!=0 && bytes.Length<2+9*39) throw new InvalidDataException("The legacy save index is incomplete.");
        if (bytes.Length<392) Array.Resize(ref bytes,392);
        return bytes;
    }
    static byte[] SafeLegacyIndex(byte[]? source)
    {
        try { return LegacyIndex(source); }
        catch (InvalidDataException e)
        {
            Godot.GD.PushWarning("Ignoring corrupt legacy save index: " + e.Message);
            return new byte[392];
        }
    }
    static JsonObject Names(byte[]? source)
    {
        return source!=null ? JsonNode.Parse(Encoding.UTF8.GetString(source).TrimStart('\uFEFF')) as JsonObject ??
            throw new InvalidDataException("The save-name index could not be read.") : new JsonObject();
    }
    static JsonObject SafeNames(byte[]? source)
    {
        try { return Names(source); }
        catch (Exception e) when (e is JsonException or InvalidDataException)
        {
            Godot.GD.PushWarning("Ignoring corrupt Saves.cfg index: " + e.Message);
            return new JsonObject();
        }
    }
    static string? JsonString(JsonNode? node) => node is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;
    static int? JsonInt(JsonNode? node) => node is JsonValue v && v.TryGetValue<int>(out var n) ? n : null;
    static string? ListedName(JsonObject cfg,string key,int index) =>
        cfg[key] is JsonArray array && index<array.Count ? JsonString(array[index]) : null;
    static bool LegacyIsCurrent(string folder,JsonObject cfg) =>
        !DateTimeOffset.TryParse(JsonString(cfg["LastSavesSync"]),out var synced) ||
        File.GetLastWriteTimeUtc(Path.Combine(folder,"Saves"))>synced.UtcDateTime;
    static string SlotName(int slot,byte[] legacy,JsonObject cfg,bool legacyIsCurrent)
    {
        if (slot>30) return slot==99 ? "Recovery" : "";
        string? title=ListedName(cfg,slot<=10 ? "BaseNames" : "Names",slot<=10 ? slot-1 : slot-11);
        if (slot>10) return title??"";
        string old=NativeSave.NativeText(legacy.AsSpan(2+(slot-1)*39,39)).Trim();
        return legacyIsCurrent && old.Length!=0 ? old : title??old;
    }
    internal static NativeSlot[] List(string root)
    {
        if (!Directory.Exists(root)) return [];
        if (Directory.EnumerateDirectories(root,".godot-previous-??").Any() && CanWriteEdition(root))
        {
            using var gate=Lock(root);
            Recover(root);
        }
        var cfg=SafeNames(ReadIndex(Path.Combine(root,"Saves.cfg")));
        var legacy=SafeLegacyIndex(ReadIndex(Path.Combine(root,"Saves")));
        bool current=LegacyIsCurrent(root,cfg);
        int[] order = [QuicksaveSlot, AutosaveSlot, ..Enumerable.Range(1, ManualSlotMax), 99];
        return order.Select(i=>new NativeSlot(i,SlotName(i,legacy,cfg,current),
            Path.Combine(root,$"Save.{i:00}"))).Where(s=>Files.All(f=>File.Exists(Path.Combine(s.Directory,f)))).ToArray();
    }

    internal static NativeSlot? FindSlot(string root, int number) =>
        List(root).FirstOrDefault(s => s.Number == number);
    static Dictionary<string,string> Fingerprint(string dir) => Files.ToDictionary(name=>name,name=>{
        using var stream=File.OpenRead(Path.Combine(dir,name));
        return Convert.ToHexString(SHA256.HashData(stream));
    });

    internal static Checkpoint Import(string dir)
    {
        var state=NativeSave.Import(dir);
        string extra=Path.Combine(dir,CompanionFile);
        if (!File.Exists(extra)) return state;
        // The base game ignores this file. Once it has saved new progress its five files take precedence.
        try
        {
            using var stream=File.OpenRead(extra);
            var stored=JsonSerializer.Deserialize<ExtraState>(stream);
            if (stored?.Journey is {Format:1} journey && stored.Hashes!=null && state.NativeFiles!=null &&
                state.NativeFiles.All(p=>stored.Hashes.TryGetValue(p.Key,out var value) && value==Convert.ToHexString(SHA256.HashData(p.Value))))
                return journey with {NativeFiles=state.NativeFiles};
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { }
        return state;
    }

    static FileStream Lock(string root)
    {
        string lockPath=Path.Combine(root,".godot-export.lock");
        for (int attempt=0; ; attempt++)
        {
            try
            {
                return new(lockPath,FileMode.OpenOrCreate,
                    FileAccess.ReadWrite,FileShare.None,1,FileOptions.DeleteOnClose);
            }
            catch (Exception e) when ((e is IOException or UnauthorizedAccessException) && attempt<5)
            {
                Thread.Sleep(20*(attempt+1));
            }
        }
    }

    // Both directory renames are on one volume. A crash between them leaves a
    // complete previous slot which the next browser or writer restores.
    static void Recover(string root)
    {
        foreach (var previous in Directory.EnumerateDirectories(root,".godot-previous-??"))
        {
            string number=Path.GetFileName(previous)[^2..];
            if (!int.TryParse(number,out int slot) || slot is <1 or >30) continue;
            if (!Files.All(name=>File.Exists(Path.Combine(previous,name)))) continue;
            string destination=Path.Combine(root,"Save."+number);
            if (!Directory.Exists(destination)) Directory.Move(previous,destination);
            else if (Files.All(name=>File.Exists(Path.Combine(destination,name))))
            {
                try { Directory.Delete(previous,true); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            }
        }
    }

    internal static bool CanWriteEdition(string folder)
    {
        if (string.IsNullOrWhiteSpace(folder)) return false;
        var name=Path.GetFileName(Path.TrimEndingDirectorySeparator(folder)).ToLowerInvariant();
        if (Languages.Contains(name)) return !CampaignEdition.Advanced;
        if (Languages.Any(language=>name=="advanced_"+language)) return CampaignEdition.Advanced;
        if (!Directory.Exists(folder)) return true;
        // A hand-copied Classic save directory may no longer have its original language name.
        foreach (var slot in Directory.EnumerateDirectories(folder,"Save.??"))
        {
            if (!File.Exists(Path.Combine(slot,Files[1]))) continue;
            try { if (NativeSave.IsAdvancedSlot(slot)!=CampaignEdition.Advanced) return false; }
            catch(Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException) { return false; }
        }
        return true;
    }

    static void WriteCompanion(string dir,Checkpoint state)
    {
        using var output=File.Create(Path.Combine(dir,CompanionFile));
        JsonSerializer.Serialize(output,new ExtraState(Fingerprint(dir),state with {NativeFiles=null}));
        output.Flush(true);
    }

    static void CopyOtherFiles(string source,string destination,bool topLevel=true)
    {
        foreach(var path in Directory.EnumerateFileSystemEntries(source))
        {
            var name=Path.GetFileName(path);
            if (topLevel && (name.Equals(CompanionFile,StringComparison.OrdinalIgnoreCase) ||
                Files.Contains(name,StringComparer.OrdinalIgnoreCase))) continue;
            var attrs=File.GetAttributes(path);
            if ((attrs & FileAttributes.ReparsePoint)!=0)
                throw new IOException("This slot contains a linked file. Save to a new slot.");
            var copy=Path.Combine(destination,name);
            if ((attrs & FileAttributes.Directory)==0) File.Copy(path,copy);
            else { Directory.CreateDirectory(copy); CopyOtherFiles(path,copy,false); }
        }
    }

    internal static NativeSlot Replace(Checkpoint state,NativeSlot slot,string? newName=null)
    {
        if (IsAutosave(slot.Number))
            throw new IOException("Autosave is managed automatically and cannot be overwritten manually.");
        string target=Path.GetFullPath(slot.Directory), root=Path.GetDirectoryName(target)!;
        if (slot.Number is <1 or >QuicksaveSlot || Path.GetFileName(target)!=$"Save.{slot.Number:00}" || !CanWriteEdition(root))
            throw new IOException("Choose a numbered slot in this campaign to replace.");
        using var gate=Lock(root);
        Recover(root);
        if (!Files.All(name=>File.Exists(Path.Combine(target,name)))) throw new IOException("The selected slot is incomplete.");
        if ((File.GetAttributes(target) & FileAttributes.ReparsePoint)!=0) throw new IOException("Save to a new slot instead of replacing a linked slot.");
        if (NativeSave.IsAdvancedSlot(target)!=CampaignEdition.Advanced)
            throw new IOException("Choose a slot from the current campaign to replace.");
        var original=Fingerprint(target);
        string previous=Path.Combine(root,$".godot-previous-{slot.Number:00}"), staging=Path.Combine(root,".godot-write-"+Guid.NewGuid().ToString("N"));
        try
        {
            NativeSave.Export(state,staging,dir=>{ WriteCompanion(dir,state); CopyOtherFiles(target,dir); });
            if (!Fingerprint(target).All(k=>original[k.Key]==k.Value)) throw new IOException("The selected slot changed while saving.");
            if (Directory.Exists(previous))
            {
                if (!Files.All(name=>File.Exists(Path.Combine(previous,name))))
                    throw new IOException("The backup path is already occupied. Choose a new slot.");
                Directory.Delete(previous,true);
            }
            Directory.Move(target,previous);
            try { Directory.Move(staging,target); }
            catch { Directory.Move(previous,target); throw; }
            // The new complete slot is already public. A reader holding a handle to
            // the backup must not turn a successful save into a reported failure.
            try { Directory.Delete(previous,true); }
            catch(Exception e) when (e is IOException or UnauthorizedAccessException)
            { Godot.GD.PushWarning("Saved journey; previous slot backup retained at "+previous); }
        }
        finally { if (Directory.Exists(staging)) Directory.Delete(staging,true); }
        string cleanName=SanitizeName(newName);
        if (cleanName.Length==0 && IsQuicksave(slot.Number)) cleanName=DefaultName(state);
        if (cleanName.Length>0 && cleanName!=slot.Name)
        {
            var renamed=slot with { Name=cleanName };
            UpdateIndexes(root,renamed,ReadIndex(Path.Combine(root,"Saves")),ReadIndex(Path.Combine(root,"Saves.cfg")),
                register:true,select:PortableSaves.IsLocal(root));
            return renamed;
        }
        return slot;
    }

    internal static NativeSlot SaveQuick(Checkpoint state,string root) => SaveDedicated(state,root,QuicksaveSlot);

    internal static NativeSlot SaveAuto(Checkpoint state,string root) => SaveDedicated(state,root,AutosaveSlot);

    static NativeSlot SaveDedicated(Checkpoint state,string root,int slotNumber)
    {
        if (!CanWriteEdition(root)) throw new InvalidDataException("Choose a save folder for the current campaign.");
        Directory.CreateDirectory(root);
        using var gate=Lock(root);
        Recover(root);
        string target=Path.Combine(root,$"Save.{slotNumber:00}");
        string previous=Path.Combine(root,$".godot-previous-{slotNumber:00}");
        string staging=Path.Combine(root,".godot-write-"+Guid.NewGuid().ToString("N"));
        bool existing=Directory.Exists(target);
        if (existing)
        {
            if ((File.GetAttributes(target) & FileAttributes.ReparsePoint)!=0)
                throw new IOException("Save to a new slot instead of replacing a linked slot.");
            if (Files.All(name=>File.Exists(Path.Combine(target,name))) && NativeSave.IsAdvancedSlot(target)!=CampaignEdition.Advanced)
                throw new IOException("Choose a slot from the current campaign to replace.");
        }
        try
        {
            NativeSave.Export(state,staging,dir=>
            {
                WriteCompanion(dir,state);
                if (existing) CopyOtherFiles(target,dir);
            });
            if (existing)
            {
                if (Directory.Exists(previous)) Directory.Delete(previous,true);
                Directory.Move(target,previous);
                try { Directory.Move(staging,target); }
                catch { Directory.Move(previous,target); throw; }
                try { Directory.Delete(previous,true); }
                catch(Exception e) when (e is IOException or UnauthorizedAccessException)
                { Godot.GD.PushWarning("Saved journey; previous slot backup retained at "+previous); }
            }
            else
            {
                Directory.Move(staging,target);
            }
        }
        finally { if (Directory.Exists(staging)) Directory.Delete(staging,true); }
        var entry=new NativeSlot(slotNumber,DefaultName(state),target);
        UpdateIndexes(root,entry,ReadIndex(Path.Combine(root,"Saves")),ReadIndex(Path.Combine(root,"Saves.cfg")),
            register:true,select:PortableSaves.IsLocal(root));
        return entry;
    }

    internal static NativeSlot Rename(NativeSlot slot,string newName)
    {
        if (IsAutosave(slot.Number))
            throw new IOException("Autosave is managed automatically and cannot be renamed.");
        if (IsQuicksave(slot.Number))
            throw new IOException("Quicksave cannot be renamed.");
        string target=Path.GetFullPath(slot.Directory), root=Path.GetDirectoryName(target)!;
        if (slot.Number is <1 or >ManualSlotMax || Path.GetFileName(target)!=$"Save.{slot.Number:00}" || !CanWriteEdition(root))
            throw new IOException("Choose a numbered slot in this campaign to rename.");
        string clean=SanitizeName(newName);
        if (clean.Length==0) throw new InvalidDataException("Enter a save name.");
        using var gate=Lock(root);
        Recover(root);
        if (!Files.All(name=>File.Exists(Path.Combine(target,name)))) throw new IOException("The selected slot is incomplete.");
        if (NativeSave.IsAdvancedSlot(target)!=CampaignEdition.Advanced)
            throw new IOException("Choose a slot from the current campaign to rename.");
        var updated=slot with { Name=clean };
        UpdateIndexes(root,updated,ReadIndex(Path.Combine(root,"Saves")),ReadIndex(Path.Combine(root,"Saves.cfg")),
            register:true,select:false);
        return updated;
    }

    internal static NativeSlot Export(Checkpoint state,string root,string? customName=null)
    {
        if (!CanWriteEdition(root)) throw new InvalidDataException("Choose a save folder for the current campaign.");
        Directory.CreateDirectory(root);
        using var gate=Lock(root);
        Recover(root);
        var modernBytes=ReadIndex(Path.Combine(root,"Saves.cfg"));
        var legacyBytes=ReadIndex(Path.Combine(root,"Saves"));
        var cfg=SafeNames(modernBytes); var legacy=SafeLegacyIndex(legacyBytes);
        int slot=Enumerable.Range(1,ManualSlotMax).FirstOrDefault(i=>string.IsNullOrWhiteSpace(SlotName(i,legacy,cfg,LegacyIsCurrent(root,cfg))) &&
            !Path.Exists(Path.Combine(root,$"Save.{i:00}")));
        if (slot==0) throw new IOException("All 28 manual save slots are already used.");
        string title=SanitizeName(customName);
        if (title.Length==0) title=DefaultName(state);
        var entry=new NativeSlot(slot,title,Path.Combine(root,$"Save.{slot:00}"));
        NativeSave.Export(state,entry.Directory,dir=>WriteCompanion(dir,state));
        try { UpdateIndexes(root,entry,legacyBytes,modernBytes,register:true,select:PortableSaves.IsLocal(root)); }
        catch(Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new IOException($"Slot {slot:00} was saved in {entry.Directory}, but its index could not be updated. {e.Message}",e);
        }
        return entry;
    }

    internal static NativeSlot? Preferred(string root,NativeSlot[] slots)
    {
        if (slots.Length==0) return null;
        var cfg=SafeNames(ReadIndex(Path.Combine(root,"Saves.cfg")));
        int current=JsonInt(cfg["ContinueSavegameSlot"])??0;
        var legacy=SafeLegacyIndex(ReadIndex(Path.Combine(root,"Saves")));
        return slots.FirstOrDefault(s=>s.Number==current) ?? slots.FirstOrDefault(s=>s.Number==(legacy[0]*256+legacy[1])) ??
            slots.OrderByDescending(s=>File.GetLastWriteTimeUtc(Path.Combine(s.Directory,Files[0]))).First();
    }

    internal static void SelectLocal(NativeSlot entry)
    {
        string root=Path.GetDirectoryName(entry.Directory)!;
        if (entry.Number>30 || !PortableSaves.IsLocal(root)) return;
        using var gate=Lock(root);
        UpdateIndexes(root,entry,ReadIndex(Path.Combine(root,"Saves")),ReadIndex(Path.Combine(root,"Saves.cfg")),register:false,select:true);
    }

    static void UpdateIndexes(string root,NativeSlot entry,byte[]? legacyBytes,byte[]? modernBytes,bool register,bool select)
    {
        int slot=entry.Number;
        var legacy=SafeLegacyIndex(legacyBytes); var cfg=SafeNames(modernBytes);
        bool legacyIsCurrent=LegacyIsCurrent(root,cfg);
        var bases=new JsonArray();
        for (int i=1;i<=10;i++) bases.Add(SlotName(i,legacy,cfg,legacyIsCurrent));
        if (cfg["Names"] is not JsonArray names) { names=[];cfg["Names"]=names; }
        while(names.Count<20) names.Add((JsonNode?)null);
        if (slot<=10)
        {
            if (select || legacy[0]==0 && legacy[1]==0) { legacy[0]=0; legacy[1]=(byte)slot; }
            if (register || string.IsNullOrWhiteSpace(JsonString(bases[slot-1])))
            {
                string name=entry.Name.Length==0 ? GameText.F($"Journey {slot:00}") : entry.Name;
                bases[slot-1]=name;
                int offset=2+(slot-1)*39;
                Array.Clear(legacy,offset,39);
                for(int i=0;i<Math.Min(name.Length,38);i++) legacy[offset+i]=NativeSave.NativeLetter(name[i]);
            }
            string path=Path.Combine(root,"Saves");
            CommitIndex(path,legacyBytes,legacy);
            cfg["LastSavesSync"]=File.GetLastWriteTimeUtc(path).ToString("O");
        }
        else if(register) names[slot-11]=entry.Name;
        cfg["BaseNames"]=bases;
        string language=Path.GetFileName(root).ToLowerInvariant();
        cfg["GameVersionName"]??=Languages.Contains(language) || Languages.Any(l=>"advanced_"+l==language) ?
            language : CampaignEdition.SaveFolder;
        if (select || (JsonInt(cfg["ContinueSavegameSlot"])??0)==0)
            cfg["ContinueSavegameSlot"]=select || legacy[1]==0 ? slot : legacy[1];
        CommitIndex(Path.Combine(root,"Saves.cfg"),modernBytes,
            JsonSerializer.SerializeToUtf8Bytes(cfg,new JsonSerializerOptions(JsonSerializerOptions.Default){WriteIndented=true}));
    }

    static void CommitIndex(string index,byte[]? original,byte[] updated)
    {
        if (original!=null && original.SequenceEqual(updated)) return;
        string pending=index+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            using (var stream=File.Create(pending)) { stream.Write(updated); stream.Flush(true); }
            if (original==null ? File.Exists(index) : !File.Exists(index) || !File.ReadAllBytes(index).SequenceEqual(original))
                throw new IOException("The other game changed its save index while saving.");
            File.Move(pending,index,original!=null);
        }
        finally { File.Delete(pending); }
    }
}
