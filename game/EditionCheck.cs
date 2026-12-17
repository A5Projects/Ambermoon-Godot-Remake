using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Godot;

public partial class EditionCheck(Expedition game) : Node
{
    static void Check(bool success,string detail)
    {
        if (!success) throw new InvalidDataException(detail);
        GD.Print(detail);
    }

    static T Find<T>(Node owner,string name) where T:Node =>
        owner.FindChild(name,true,false) as T ?? throw new InvalidOperationException("Missing control "+name);

    static void Browse(Expedition game,string slot)
    {
        if (game.Page!="save-exchange") game.OpenNativeLoadBrowser();
        var folder=Find<LineEdit>(game,"ExchangeFolder");
        folder.Text=slot;
        folder.EmitSignal(LineEdit.SignalName.TextSubmitted,slot);
        var button=Find<Button>(game,"ImportSlot");
        Check(!button.Disabled,"Load browser found "+slot);
        button.EmitSignal(BaseButton.SignalName.Pressed);
    }

    public override async void _Ready()
    {
        try
        {
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            Check(game.Page=="" && game.MapId==258 && CampaignEdition.Advanced &&
                WorldAtlas.Maps.Count==479 && PartyRoster.Exists(16),"Play starts directly in Advanced at Grandfather’s House.");
            string root=PortableSaves.Folder;
            game.QuickSaveNative();
            string advanced=PortableSaves.Latest()!.Directory;
            Check(Path.GetFileName(root)=="advanced_english" && NativeSave.IsAdvancedSlot(advanced),"Advanced saves go to their own native folder.");

            string original=Path.Combine(Directory.GetParent(root)!.FullName,"english","Save.01");
            Directory.CreateDirectory(original);
            using (var buffer=new MemoryStream(Godot.FileAccess.GetFileAsBytes("res://art/save/original-save.bin")))
            using (var zip=new ZipArchive(buffer))
                foreach(string file in NativeSave.Names)
                    zip.GetEntry(file)!.ExtractToFile(Path.Combine(original,file));

            string broken=Path.Combine(root,"rejected","Save.01");
            Directory.CreateDirectory(broken);
            foreach(string file in NativeSave.Names)
                File.Copy(Path.Combine(original,file),Path.Combine(broken,file));
            File.WriteAllBytes(Path.Combine(broken,NativeSave.Names[0]),[0]);
            Browse(game,broken);
            Check(CampaignEdition.Advanced && PartyRoster.Exists(16) &&
                game.Page=="save-exchange","An invalid Classic slot leaves the active Advanced journey and load browser intact.");
            var before=NativeSave.Names.Select(name=>File.ReadAllBytes(Path.Combine(original,name))).ToArray();
            Browse(game,original);
            Check(game.Page=="" && CampaignEdition.Advanced && PartyRoster.Exists(16) && Items.Exists(529) &&
                PortableSaves.Folder==root,"Loading a Classic slot continues with the Advanced roster, items and save directory.");
            game.QuickSaveNative();
            string upgraded=game.QuickLoadSlot()!.Directory;
            Check(NativeSave.IsAdvancedSlot(upgraded) && NativeSave.Names.Select((name,i)=>
                File.ReadAllBytes(Path.Combine(original,name)).SequenceEqual(before[i])).All(b=>b),
                "The converted slot saves as Advanced and the five Classic source files retain their original bytes.");
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            string slot=OS.GetCmdlineUserArgs().FirstOrDefault(arg=>arg.StartsWith("--native-slot="))?[14..] ?? advanced;
            Browse(game,slot);
            Check(CampaignEdition.Advanced && game.Page=="","The selected native slot resumes in Advanced.");
            var input=NativeSave.IsAdvancedSlot(slot) ? NativeSave.Import(slot) : CampaignEdition.ReadOriginal(()=>NativeSave.Import(slot));
            var actual=Checkpoint.Capture(game);
            // Opening the quest journal initializes the published keyword-source tracking flags.
            Check(actual.Map==input.Map && actual.HeroAppearance==input.HeroAppearance &&
                actual.Inventory!.Gold==input.Inventory!.Gold && input.Variables!.All(game.Journal.Variable) &&
                Math.Abs(actual.PartyClock-input.PartyClock)<8 &&
                actual.Transport!.ActiveItems.Order().SequenceEqual(input.Transport!.ActiveItems.Order()),
                $"Native hero {actual.HeroAppearance?.Name}, map {actual.Map}, gold {actual.Inventory!.Gold} and campaign flags survived.");
            game.QuickSaveNative();
            string output=OS.GetCmdlineUserArgs().First(arg=>arg.StartsWith("--out="))[6..];
            File.WriteAllText(Path.Combine(output,"reference-export.txt"),game.QuickLoadSlot()!.Directory);
            GD.Print("PASS advanced-import");
            GetTree().Quit();
        }
        catch(Exception e)
        {
            GD.PushError(e.ToString());
            GetTree().Quit(1);
        }
    }
}
