using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using Godot;

// Ambermoon.net's legacy SavegameManager.SaveTo writes one raw big-endian save
// and four uncompressed AMBR containers. Unknown fields and automaps travel
// with the checkpoint so gameplay in either engine can continue the same slot.
internal static partial class NativeSave
{
    internal static readonly string[] Names=["Party_data.sav","Party_char.amb","Chest_data.amb","Merchant_data.amb","Automap.amb"];
    const int MaxFile=8*1024*1024;
    sealed record GotoBit(int Map,int X,int Y,int Bit);
    static readonly Lazy<(Dictionary<string,byte[]> Files,GotoBit[] Gotos)> ClassicTemplate=new(()=>
        LoadTemplate("res://art/save/original-save.bin"));
    static readonly Lazy<(Dictionary<string,byte[]> Files,GotoBit[] Gotos)> AdvancedTemplate=new(()=>
        LoadTemplate("res://art/advanced/save/original-save.bin"));
    static readonly Lazy<(Dictionary<string,byte[]> Files,GotoBit[] Gotos)> GermanTemplate=new(()=>
        LoadTemplate(CampaignEdition.GermanArt+"save/original-save.bin"));
    static Lazy<(Dictionary<string,byte[]> Files,GotoBit[] Gotos)> AdvancedBaseline=>CampaignEdition.German ? GermanTemplate : AdvancedTemplate;
    static Lazy<(Dictionary<string,byte[]> Files,GotoBit[] Gotos)> Initial=>CampaignEdition.Advanced ? AdvancedBaseline : ClassicTemplate;
    static (Dictionary<string,byte[]>,GotoBit[]) LoadTemplate(string path)
    {
        using var buffer=new MemoryStream(Godot.FileAccess.GetFileAsBytes(path));
        using var zip=new ZipArchive(buffer);
        var files=new Dictionary<string,byte[]>();
        foreach(string name in Names)
        {
            using var input=zip.GetEntry(name)!.Open();
            using var output=new MemoryStream();
            input.CopyTo(output); files.Add(name,output.ToArray());
        }
        using var points=zip.GetEntry("goto.json")!.Open();
        return (files,JsonSerializer.Deserialize<GotoBit[]>(points)!);
    }

    static int Word(byte[] b,int at)=>BinaryPrimitives.ReadUInt16BigEndian(b.AsSpan(at));
    static int Signed(byte[] b,int at)=>BinaryPrimitives.ReadInt16BigEndian(b.AsSpan(at));
    static uint Long(byte[] b,int at)=>BinaryPrimitives.ReadUInt32BigEndian(b.AsSpan(at));
    static void Word(byte[] b,int at,int v)=>BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(at),checked((ushort)v));
    static void Signed(byte[] b,int at,int v)=>BinaryPrimitives.WriteInt16BigEndian(b.AsSpan(at),checked((short)v));
    static void Long(byte[] b,int at,uint v)=>BinaryPrimitives.WriteUInt32BigEndian(b.AsSpan(at),v);
    static bool Bit(byte[] b,int at,int i)=>(b[at+i/8]&(1<<(i%8)))!=0;
    static void Bit(byte[] b,int at,int i,bool on)
    {
        int j=at+i/8, mask=1<<(i%8);
        b[j]=(byte)(on ? b[j]|mask : b[j]&~mask);
    }
    static void Require(bool ok,string detail)
    {
        if(!ok) throw new InvalidDataException(detail);
    }

    // Slot IDs are the one-based AMBR directory indices, including its holes.
    static byte[][] Records(byte[] file)
    {
        Require(file.Length>=6 && file.AsSpan(0,4).SequenceEqual("AMBR"u8),"Expected an Ambermoon.net AMBR save container.");
        int count=Word(file,4), pos=6+count*4;
        Require(count is >0 and <=1024 && pos<=file.Length,"Invalid native save directory.");
        var records=new byte[count+1][];
        records[0]=[];
        for(int i=1;i<=count;i++)
        {
            uint size=Long(file,6+(i-1)*4);
            Require(size<=file.Length-pos,"A native save container is incomplete.");
            records[i]=file.AsSpan(pos,(int)size).ToArray();
            pos+=(int)size;
        }
        Require(pos==file.Length,"Unexpected data after native save directory.");
        return records;
    }
    static byte[] Container(byte[][] records)
    {
        int count=records.Length-1, pos=6+4*count;
        var file=new byte[pos+records.Sum(r=>r.Length)];
        "AMBR"u8.CopyTo(file); Word(file,4,count);
        for(int i=1;i<=count;i++)
        {
            Long(file,6+4*(i-1),(uint)records[i].Length);
            records[i].CopyTo(file,pos); pos+=records[i].Length;
        }
        return file;
    }
    internal static bool IsAdvancedSlot(string slotDirectory)
    {
        string partyChar = NativeSaveSlots.FindFile(slotDirectory, Names[1])
            ?? throw new FileNotFoundException($"Could not find {Names[1]} in {slotDirectory}.", Path.Combine(slotDirectory, Names[1]));
        using var file=File.OpenRead(partyChar);
        Span<byte> directory=stackalloc byte[6];
        file.ReadExactly(directory);
        Require(directory[..4].SequenceEqual("AMBR"u8),"Expected an Ambermoon.net party container.");
        return BinaryPrimitives.ReadUInt16BigEndian(directory[4..]) switch {
            15=>false, 16=>true, _=>throw new InvalidDataException("Unrecognized native party roster.")
        };
    }

    internal static Checkpoint InitialCheckpoint()=>Decode(Initial.Value.Files);

    internal static Checkpoint Import(string slotDirectory)
    {
        var files=new Dictionary<string,byte[]>();
        foreach(string name in Names)
        {
            string filePath = NativeSaveSlots.FindFile(slotDirectory, name)
                ?? throw new FileNotFoundException($"Could not find {name} in {slotDirectory}.", Path.Combine(slotDirectory, name));
            using var file=File.OpenRead(filePath);
            Require(file.Length is >0 and <=MaxFile,$"{name} has an invalid size.");
            byte[] data=new byte[(int)file.Length]; file.ReadExactly(data); files[name]=data;
        }
        return Decode(files);
    }

    internal static void Export(Checkpoint state,string slotDirectory,Action<string>? beforePublish=null)
    {
        string path=Path.TrimEndingDirectorySeparator(Path.GetFullPath(slotDirectory));
        if(Directory.Exists(path) || File.Exists(path)) throw new IOException("That slot already exists. Choose a free slot.");
        var origin=state.NativeFiles??Initial.Value.Files;
        var files=Names.ToDictionary(n=>n,n=>origin.TryGetValue(n,out var bytes) && bytes is {Length:>0 and <=MaxFile}
            ? bytes.ToArray() : throw new InvalidDataException("The saved native source is incomplete."));
        WriteState(files,state);
        MergeAutomaps(files,state.AutomapMarks);
        var parent=Directory.CreateDirectory(Path.GetDirectoryName(path)!).FullName;
        string staging=Path.Combine(parent,".ambermoon-slot-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(staging);
        try
        {
            foreach(string name in Names)
            {
                using var output=new FileStream(Path.Combine(staging,name),FileMode.CreateNew,System.IO.FileAccess.Write);
                output.Write(files[name]); output.Flush(true);
            }
            beforePublish?.Invoke(staging);
            Directory.Move(staging,path);
        }
        finally { if(Directory.Exists(staging)) Directory.Delete(staging,true); }
    }
}
