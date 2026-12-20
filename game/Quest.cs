using System;
using System.Collections.Generic;
using System.Linq;

// Original 1.22, English. IDs belong to NPC 1, the global dictionary and map 259.
public sealed partial class Quest
{
    private readonly HashSet<int> _words = new() { 0 }; // Initial/Party_data.sav: Hello
    private readonly HashSet<int> _variables = new() { 119 }; // Initial global-variable byte 14, bit 7
    internal InventoryState Inventory { get; } = new();
    internal JourneyEvents Events { get; } = new();
    internal PartyRoster Party { get; } = new();
    internal PartyVitals Vitals { get; }
    public Quest()
    {
        InventoryState.ExtraCarryKg=0;
        Inventory.ActiveParty=Party;
        Vitals=new(Inventory);
        Inventory.Strength=()=>Vitals.Attribute(1,0);
        Campaign=new(this);
        Inventory.ItemsAcquired+=()=>Campaign.Refresh();
        Locks.Unlocked+=()=>Campaign.Refresh();
    }
    internal EncounterSpoils Spoils { get; } = new();
    internal TravelPoints TravelPoints { get; } = new();
    internal AutomapProgress Automap { get; } = new();
    internal StoryLocks Locks { get; } = new();
    internal IReadOnlyCollection<int> KnownWords => _words;
    internal IReadOnlyCollection<int> KnownVariables => _variables;
    internal bool Knows(int word) => _words.Contains(word);
    internal void RestoreWords(IEnumerable<int> words) { _words.Clear(); _words.UnionWith(words); }
    internal void RestoreVariables(IEnumerable<int> variables) { _variables.Clear(); _variables.UnionWith(variables); }
    public bool KnowsHello => _words.Contains(0);
    public bool KnowsWine => _words.Contains(1);
    public bool Introduced => _variables.Contains(1);
    public bool BedsideSeen { get; set; }
    public bool StoneOpened { get; private set; }
    internal bool BroughtAmber => Variable(8189) || Variable(193) || (Variable(11) && HasPartyItem(209));
    internal bool VisitedGrave => Events.EventDisabled(263,9);
    internal bool MetAnthony => Variable(11) && Events.CharacterHidden(258,1,true);
    public string Goal => GameText.T(Variable(193) && Campaign.MainObjective is {} objective ? objective :
        HasPartyItem(209) && !BroughtAmber ? "Bring Shandra’s amber to Grandfather" :
        Variable(11) && !Locks.ChestOpen(23) && !MetAnthony ? "Find Grandfather’s equipment" :
        Variable(11) && !MetAnthony ? "Return to Grandfather’s house" :
        MetAnthony && !VisitedGrave ? "Visit Grandfather’s grave in Spannenberg" :
        Knows(2) && !Knows(3) && !Variable(11) ? "Tell Grandfather about the cave-in" :
        Knows(3) && !Variable(8191) && !Variable(11) ? "Ask Tolimar about tools" :
        Variable(8186) && !Variable(11) ? "Clear the cave-in with Tolimar’s pickaxe" :
        Variable(8191) && PartyItemCount(270)>=4 && !Variable(11) ? "Return the four golden horseshoes to Tolimar" :
        Variable(8191) && !Variable(11) ? "Recover Tolimar’s four golden horseshoes" :
        Events.EventDisabled(428,7) ? "Find the secret room in Newlake’s library" :
        BroughtAmber ? "Seek Shandra in Newlake" :
        StoneOpened ? "Find Grandfather’s equipment" : KnowsWine ? "Go to the wine cellar" : "Talk to Grandfather");

    internal string JournalText()
    {
        var entries = new List<string>();
        if (!Variable(8164)) entries.Add("Grandfather wants to speak to me. I will go to his bedside and greet him.");
        else entries.Add("Grandfather taught me the word Wine. The stone head guards the wine cellar, beyond the stairs in the northwest corner of the house. His old equipment and Shandra’s amber are in the cave.");
        if (StoneOpened) entries.Add("The stone head accepted my answer. Grandfather said there was a switch in the wine cellar.");
        if (Knows(2) && !Variable(11)) entries.Add("A cave-in blocks the way to the old equipment.");
        if (Knows(3)) entries.Add("Grandfather suggested asking Tolimar, the horse dealer in Spannenberg, about tools.");
        if (Variable(8191)) entries.Add(Variable(8186) ? "Tolimar gave me tools in exchange for his four golden horseshoes." : "Tolimar will trade his tools for his four stolen golden horseshoes.");
        if (Variable(8189)) entries.Add("I brought the amber back. Grandfather told me to keep it. Shandra called it “the eternal connection.”");
        else if (HasPartyItem(209)) entries.Add("I found Shandra’s amber in the Old Cave.");
        if (Variable(11))
        {
            entries.Add("I heard a cry when I cleared the cave-in.");
            if (MetAnthony && HasPartyItem(209) && !Variable(8189))
                entries.Add("Grandfather died before I could show him the amber. I still have Shandra’s stone.");
        }
        if (Locks.ChestOpen(23)) entries.Add("I opened Grandfather’s old equipment chest in the lower cave.");
        if (MetAnthony) entries.Add("Father Anthony told me that Grandfather died. He was buried in Spannenberg.");
        if (VisitedGrave) entries.Add("I visited Grandfather’s grave.");
        if (Events.EventDisabled(428,7)) entries.Add("Shandra appeared in the crypt. The book key is the next clue in Newlake.");
        else if (BroughtAmber) entries.Add("Shandra’s amber may help me reach him in Newlake.");
        if (Variable(30)) entries.Add("Egil agreed to join me at the House of the Trainers in Spannenberg.");
        if (Variable(80)) entries.Add("Nelvin agreed to travel with me at the Alchemist’s Tower.");
        entries.Add(GameText.T("Current objective")+"\n"+Goal);
        return string.Join("\n\n",entries.Select(GameText.T));
    }

    public bool Variable(int id) => _variables.Contains(id);
    public void SetVariable(int id) => SetVariable(id,true);
    internal void SetVariable(int id, bool enabled)
    {
        bool changed=enabled?_variables.Add(id):_variables.Remove(id);
        if (changed) Campaign.Refresh();
    }
    public void Learn(int word) { if (_words.Add(word)) Campaign.Refresh(); }

    public void OpenStone() => StoneOpened = true; // map event bit 259:11

    public void Restore(bool hello, bool wine, bool stone, bool bedside)
    {
        InventoryState.ExtraCarryKg = 0;
        _words.Clear();
        _variables.Clear();
        _variables.Add(119);
        if (hello) Learn(0);
        if (wine) { Learn(1); SetVariable(1); SetVariable(8164); }
        StoneOpened = stone;
        BedsideSeen = bedside;
    }

    // The disk strings are uppercase, with ^ for paragraph breaks and ~SELF~ for the player.
    internal int PortraitIndex(int id)=>Vitals.Get(id)?.Development is {Portrait:>=0} d?d.Portrait:Party.Describe(id).PortraitIndex;
    internal bool IsMemberDead(int id)
    {
        var v=Vitals.Current(id);
        return v.Hp<=0 || (v.Conditions&(CombatCondition.DeadCorpse|CombatCondition.DeadAshes|CombatCondition.DeadDust))!=0;
    }
    internal string MemberPortrait(int id,bool redrawn)=>
        IsMemberDead(id) ? Companion.DeadPortraitPath(redrawn) : Companion.PortraitPath(PortraitIndex(id),redrawn);

    internal const int RuneAlphabetItemId = 145;
    internal bool HasRuneAlphabet => HasPartyItem(RuneAlphabetItemId);
    internal string FormatText(string source)=>Typeset(source,Party.Describe(Party.Members[0]),Party.Describe(Party.TextLeader),decodeRunes:HasRuneAlphabet);
    internal static string Typeset(string source,Companion? self=null,Companion? leader=null,bool decodeRunes=true)
    {
        string sex1=leader?.Gender=="Female" ? (GameText.German?"SIE":"SHE") : (GameText.German?"ER":"HE");
        string sex2=leader?.Gender=="Female" ? (GameText.German?"IHR":"HER") : (GameText.German?"SEIN":"HIS");
        string pre=System.Text.RegularExpressions.Regex.Replace(source,@"~INK +\d+~ ?",string.Empty,
            System.Text.RegularExpressions.RegexOptions.IgnoreCase)
            .Replace("~SEX1~",sex1,StringComparison.OrdinalIgnoreCase)
            .Replace("~SEX2~",sex2,StringComparison.OrdinalIgnoreCase)
            .Replace("^","\n\n").Replace('$',' ').Replace(">",GameText.German?"„":"“").Replace("<",GameText.German?"“":"”");

        if (decodeRunes || !pre.Contains("~RUN1~",StringComparison.OrdinalIgnoreCase))
        {
            string plain=System.Text.RegularExpressions.Regex.Replace(pre,@"~(?:RUN1|NORM)~ ?",string.Empty,
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            bool start=true;
            return SubstituteParty(GameText.German ? plain : FormatEnglish(plain,ref start)).Trim();
        }

        var parts=System.Text.RegularExpressions.Regex.Split(pre,@"(~(?:RUN1|NORM)~ ?)",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        var result=new System.Text.StringBuilder(pre.Length);
        bool inRune=false, sentenceStart=true;
        foreach (string part in parts)
        {
            if (part.Length==0) continue;
            if (part.StartsWith("~RUN1~",StringComparison.OrdinalIgnoreCase)) { inRune=true; continue; }
            if (part.StartsWith("~NORM~",StringComparison.OrdinalIgnoreCase)) { inRune=false; continue; }
            if (inRune)
            {
                string encoded=RuneText.Encode(SubstituteParty(part));
                result.Append(encoded);
                foreach (char ch in encoded)
                {
                    if (ch is '.' or '!' or '?' or '\n') sentenceStart=true;
                    else if (ch is >=RuneText.FirstRune and <=RuneText.LastRune || char.IsLetter(ch)) sentenceStart=false;
                }
            }
            else
            {
                result.Append(SubstituteParty(GameText.German ? part : FormatEnglish(part,ref sentenceStart)));
            }
        }
        return result.ToString().Trim();

        static string FormatEnglish(string value,ref bool start)
        {
            var letters=value.ToLowerInvariant().ToCharArray();
            for (int i=0;i<letters.Length;i++)
            {
                if (start && char.IsLetter(letters[i]))
                {
                    letters[i]=char.ToUpperInvariant(letters[i]);
                    start=false;
                }
                if (letters[i] is '.' or '!' or '?' or '\n') start=true;
            }
            string formatted=new string(letters).Replace(" i "," I ").Replace(" i'"," I'");
            foreach (string name in new[] { "Thalion", "Shandra", "Lyramion", "Twinlake", "Newlake", "Karwain", "Bala", "Wine",
                "Spannenberg", "Tolimar", "Nagier", "Father Anthony", "Father Antony", "Egil", "Nelvin", "Trasric", "Selena", "Sariel", "Oknard" })
                formatted=formatted.Replace(name.ToLowerInvariant(),name,StringComparison.Ordinal);
            return formatted;
        }

        string SubstituteParty(string value)=>value.Replace("~self~",self?.Title??"Thalion",StringComparison.OrdinalIgnoreCase)
            .Replace("~lead~",leader?.Title??"Thalion",StringComparison.OrdinalIgnoreCase)
            .Replace("~invn~",(leader??self)?.Title??"Thalion",StringComparison.OrdinalIgnoreCase);
    }
}
