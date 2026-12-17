using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;

internal sealed record HeroAppearance(string Name,string Gender,int PortraitIndex);

internal static class HeroCreation
{
    // Matches Ambermoon.net CharacterCreator (4 original + 5 remake per gender; identical across Original and Advanced 1.33).
    internal static readonly int[] MalePortraits = [2, 25, 7, 23, 3, 16, 9, 17, 21];
    internal static readonly int[] FemalePortraits = [31, 38, 44, 51, 39, 40, 41, 47, 52];
    internal const string DefaultHeroName = "Thalion";
    internal const int MaxHeroNameLength = 15;
    // Mirrors NativePartySave.cs AccentLetters so every validated character round-trips cleanly in Party_char.amb.
    const string AllowedAccents = "üéâäàçêèÄÉöûÖÜ¢ßáÀ'";

    internal static int[] PortraitsForGender(string gender) =>
        string.Equals(gender, "Female", StringComparison.OrdinalIgnoreCase) ? FemalePortraits : MalePortraits;

    internal static int DefaultPortraitForGender(string gender) =>
        string.Equals(gender, "Female", StringComparison.OrdinalIgnoreCase) ? FemalePortraits[0] : MalePortraits[0];

    internal static bool IsAllowedHeroChar(char ch) =>
        (ch >= 0x20 && ch <= 0x7E && ch is not ('~' or '^' or '$' or '<' or '>')) ||
        AllowedAccents.IndexOf(ch) >= 0;

    internal static bool ValidateHeroName(string? raw, out string normalized, out string errorKey)
    {
        normalized = (raw ?? "").Trim();
        if (normalized.Length == 0)
        {
            errorKey = "Enter a hero name.";
            return false;
        }
        foreach (char ch in normalized)
        {
            if (!IsAllowedHeroChar(ch))
            {
                errorKey = "Use letters, numbers, or standard punctuation.";
                return false;
            }
        }
        if (normalized.Length > MaxHeroNameLength)
        {
            errorKey = "Name may be at most 15 characters.";
            return false;
        }
        errorKey = "";
        return true;
    }
}

internal sealed record Companion(int Id,string Name,int PortraitIndex,string Race,string Gender,string Vocation,
    int Level,int Age,int Hp,int MaxHp,int Sp,int MaxSp,int HomeBit,int Languages,int ExtendedLanguages)
{
    static readonly Dictionary<int,string?> RedrawnPortraitCache=new();
    static string? _redrawnSkullPath;
    static bool _checkedRedrawnSkull;
    internal string Title => Items.Title(Name);
    internal string Portrait => PortraitPath(PortraitIndex);
    internal static string DeadPortraitPath(bool redrawn)
    {
        if (redrawn)
        {
            if (!_checkedRedrawnSkull)
            {
                const string candidate="res://art/party/redrawn/portrait_skull.png";
                _redrawnSkullPath=ResourceLoader.Exists(candidate) ? candidate : null;
                _checkedRedrawnSkull=true;
            }
            if (_redrawnSkullPath!=null) return _redrawnSkullPath;
        }
        return CampaignEdition.Path("res://art/combat/Skull.png");
    }
    internal static string PortraitPath(int index) => PortraitPath(index,false);
    internal static string PortraitPath(int index,bool redrawn)
    {
        if (redrawn)
        {
            if (index==2) return "res://art/house/redrawn_hero.png";
            if (index==84) return "res://art/party/redrawn_valdyn.png";
            if (!RedrawnPortraitCache.TryGetValue(index,out var hdPath))
            {
                string candidate=$"res://art/party/redrawn/portrait_{index:000}.png";
                hdPath=ResourceLoader.Exists(candidate) ? candidate : null;
                RedrawnPortraitCache[index]=hdPath;
            }
            if (hdPath!=null) return hdPath;
        }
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
