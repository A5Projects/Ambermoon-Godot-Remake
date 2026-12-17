using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;

internal sealed record HeroAppearance(string Name,string Gender,int PortraitIndex);
internal sealed record Companion(int Id,string Name,int PortraitIndex,string Race,string Gender,string Vocation,
    int Level,int Age,int Hp,int MaxHp,int Sp,int MaxSp,int HomeBit,int Languages,int ExtendedLanguages)
{
    internal string Title => Items.Title(Name);
    internal string Portrait => PortraitPath(PortraitIndex);
    internal static string PortraitPath(int index)
    {
        if(index==2) return "res://art/house/hero.png";
        string file=$"portrait_{index:000}.png";
        string path=CampaignEdition.Path("res://art/party/"+file);
        if(ResourceLoader.Exists(path)) return path;
        path=CampaignEdition.Path("res://art/interface/portraits/"+file);
        return ResourceLoader.Exists(path)?path:"res://art/house/hero.png";
    }
}

internal sealed partial class PartyRoster
{
    internal const int Capacity=6;
    private static readonly JsonSerializerOptions Json=new(){PropertyNameCaseInsensitive=true};
    static readonly EditionResource<Dictionary<int,Companion>> CachedPeople=new(()=>JsonSerializer.Deserialize<Companion[]>(
        FileAccess.GetFileAsString(CampaignEdition.TextPath("res://art/party/companions.json")),Json)!.ToDictionary(p=>p.Id));
    private static Dictionary<int,Companion> People=>CachedPeople.Value;
    private sealed record Clock(int Hour,int Minute);
    static readonly EditionResource<Clock> CachedInitialTime=new(()=>JsonSerializer.Deserialize<Clock>(
        FileAccess.GetFileAsString(CampaignEdition.Path("res://art/party/clock.json")),Json)!);
    private static Clock InitialTime=>CachedInitialTime.Value;
    readonly List<int> _members=[1];
    internal IReadOnlyList<int> Members=>_members;
    internal HeroAppearance? Appearance {get;set;}
    internal int TextLeader {get;set;}=1;
    internal Companion Describe(int id)
    {
        var member=Get(id);
        return id==1 && Appearance is {} hero ? member with { Name=hero.Name,Gender=hero.Gender,PortraitIndex=hero.PortraitIndex } : member;
    }
    internal bool Full=>_members.Count==Capacity;
    internal int LearnedLanguages {get; private set;}
    internal double Elapsed {get; set;}
    internal double LastSleep {get; set;}
    internal int TimeSlot=>(InitialTime.Hour*12+InitialTime.Minute/5+(int)(Elapsed/8%288))%288;
    internal static Companion Get(int id)=>People[id];
    internal static bool Exists(int id)=>People.ContainsKey(id);
    internal bool Contains(int id)=>_members.Contains(id);
    internal bool Join(int id)
    {
        if (Full || Contains(id) || !People.ContainsKey(id)) return false;
        _members.Add(id);
        return true;
    }
    internal bool Leave(int id)
    {
        if(id==1 || !_members.Remove(id)) return false;
        _formation.Remove(id);
        return true;
    }
    internal bool SpeaksTo(int id)=>((Get(1).Languages|LearnedLanguages)&Get(id).Languages)!=0 ||
        (Get(1).ExtendedLanguages&Get(id).ExtendedLanguages)!=0;
    internal void LearnLanguage(int bit)
    {
        if (bit is >=0 and <8) LearnedLanguages|=1<<bit;
    }
    internal static bool Valid(int[]? ids)=>ids==null || ids.Length is >=1 and <=Capacity && ids.Contains(1) &&
        ids.All(People.ContainsKey) && ids.Distinct().Count()==ids.Length;
    internal void Restore(int[]? ids,int learnedLanguages=0,double elapsed=0)
    {
        _members.Clear();
        _members.AddRange(ids ?? [1]);
        LearnedLanguages=learnedLanguages;
        Elapsed=elapsed;
    }
}
