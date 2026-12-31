using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;

// The native records hold shared progress. The companion retains exact Godot positions.
internal sealed record TownVisit(float X, float Y, float Heading, float Pitch, double Elapsed, bool ReturnToCellar);
internal sealed record WorldVisit(int Id,float X,float Y,float Heading,float Pitch,bool Flying=false);

internal sealed record Checkpoint(int Format, int Map, int HouseX, int HouseY, int Facing,
    float CellarX, float CellarY, float Heading, bool Hello, bool Wine, bool StoneOpened, bool BedsideSeen,
    TownVisit? Town = null, InventorySave? Inventory = null, int[]? Words = null, int[]? Variables = null, WorldVisit? World = null,
    JourneyEventSave? Events=null,int[]? Party=null,int LearnedLanguages=0,double PartyClock=0,StoryLockSave? Locks=null,
    Dictionary<int,CombatVitals>? Vitals=null,EncounterLootSave[]? Spoils=null,VisitedPoint[]? TravelPoints=null,double LastSleep=0,int GameOptions=0,double[]? Buffs=null,
    CampaignJournalSave? JournalProgress=null,TransportSave? Transport=null,int[]? BuffLevels=null,Dictionary<int,int>? Formation=null,
    int SelectedMember=1, Dictionary<string,byte[]>? NativeFiles=null,HeroAppearance? HeroAppearance=null, Dictionary<int,byte[]>? AutomapMarks=null,
    float CellarPitch=0)
{
    internal static bool RegPractice => OS.GetCmdlineUserArgs().Contains("--reg");

    internal static Checkpoint Capture(Expedition game)
    {
        var house = game.House;
        var cellar = game.Cellar;
        var quest = game.Journal;
        var point = game.Below ? cellar.Feet : new Vector2(3.5f,2.5f);
        var town = game.InTown ? game.Town : null;
        var visit = town == null ? null : new TownVisit(town.Feet.X,town.Feet.Y,town.Heading,town.Pitch,town.People.Elapsed,game.Below);
        var world = game.InWorld || game.InTown && game.TownFromWorld ? game.World : null;
        if (world is { CanSaveHere:false } || town!=null && !town.CanStand(town.Feet) ||
            game.Below && !cellar.CanRestorePose(point,cellar.Heading,cellar.RiddleSolved))
            throw new InvalidOperationException("Return to open ground to save.");
        var worldVisit = world == null ? null : new WorldVisit(world.MapId,world.CheckpointFeet.X,world.CheckpointFeet.Y,world.Heading,world.Pitch,world.Flying);
        var journalProgress=quest.Campaign.Capture();
        return new Checkpoint(1,game.MapId,house.PlayerCell.X,house.PlayerCell.Y,house.Facing,
            point.X,point.Y,game.Below ? cellar.Heading : Mathf.Pi/2,quest.KnowsHello,quest.KnowsWine,quest.StoneOpened,quest.BedsideSeen,visit,
            quest.Inventory.Capture(),quest.KnownWords.Order().ToArray(),quest.KnownVariables.Order().ToArray(),worldVisit,
            quest.Events.Capture(),quest.Party.Members.ToArray(),quest.Party.LearnedLanguages,quest.Party.Elapsed,quest.Locks.Capture(),
            quest.Vitals.Capture(),quest.Spoils.Capture(),quest.TravelPoints.Capture(),LastSleep:quest.Party.LastSleep,GameOptions:quest.GameOptions,Buffs:quest.BuffExpiry,
            JournalProgress:journalProgress,Transport:quest.Travel.Capture(),BuffLevels:quest.BuffLevels,Formation:quest.Party.BattlePositions(),
            SelectedMember:game.SelectedMemberId,NativeFiles:game.NativeFiles,HeroAppearance:quest.Party.Appearance,AutomapMarks:quest.Automap.Capture(),
            CellarPitch:game.Below ? cellar.Pitch : 0);
    }

    internal static void Save(Expedition game) => game.QuickSaveNative();

    internal static Checkpoint? Read(bool fromGong=false)
    {
        var slot=fromGong ? null : PortableSaves.Latest();
        if (RegPractice && slot==null)
            return JsonSerializer.Deserialize<Checkpoint>(Godot.FileAccess.GetFileAsString("res://art/combat/before-reg.json"));
        return slot==null ? null : NativeSaveSlots.Import(slot.Directory);
    }

    // Native 3D saves encode a tile, not the precise position beside a prop.
    // Keep exact poses intact. If no sample fits, normal validation rejects the load.
    internal static Vector2 ResolveFeet(Vector2 feet, Func<Vector2,bool> canStand)
    {
        var tile=feet.Floor();
        if (!feet.IsFinite() || feet!=tile+Vector2.One*.5f || canStand(feet)) return feet;
        var best=feet;
        int nearest=int.MaxValue;
        for (int y=-31;y<=31;y++)
        for (int x=-31;x<=31;x++)
        {
            int distance=x*x+y*y;
            if (distance==0 || distance>=nearest) continue;
            var sample=feet+new Vector2(x,y)/64f;
            if (sample.Floor()!=tile || !canStand(sample)) continue;
            best=sample;
            nearest=distance;
        }
        return best;
    }

    internal bool Apply(Expedition game)
    {
        var cell = new Vector2I(HouseX,HouseY);
        // Earlier builds allowed saving at the foot of Grandfather's occupied bed.
        // Load those journeys at the bedside where a new game starts.
        if (Events==null && cell == game.House.OccupiedBedFoot) cell += Vector2I.Left;
        bool onWorld = Map is not (258 or 259 or 263);
        if (Format != 1 || !float.IsFinite(CellarPitch) || onWorld && (World?.Id != Map || WorldAtlas.Find(Map)==null) ||
            Facing is < 0 or > 3) return false;
        if (HeroAppearance!=null && (string.IsNullOrWhiteSpace(HeroAppearance.Name) || HeroAppearance.Name.Length>32 ||
            HeroAppearance.PortraitIndex is <0 or >255)) return false;
        if ((Map == 263) != (Town != null)) return false;
        if (World != null && !onWorld && Map != 263) return false;
        if (Inventory != null && !InventoryState.Valid(Inventory)) return false;
        if(!AutomapProgress.Valid(AutomapMarks)) return false;
        if (!PartyRoster.ValidFormation(Formation,Party)) return false;
        if (Words != null && (Words.Any(x => x is < 0 or > 65535) || Words.Contains(0) != Hello || Words.Contains(1) != Wine)) return false;
        if (Variables != null && Variables.Any(x => x is < 0 or > 65535)) return false;
        if (BuffLevels!=null && (BuffLevels.Length!=6 || BuffLevels.Any(level=>level is <0 or >255))) return false;
        if (GameOptions is <0 or >65535 || Buffs!=null && (Buffs.Length!=6 || Buffs.Any(t=>!double.IsFinite(t) || t<0))) return false;
        if (!CampaignJournal.Valid(JournalProgress) || !PartyVitals.Valid(Vitals) || !EncounterSpoils.Valid(Spoils) || !global::TravelPoints.Valid(TravelPoints) || !CampaignTransport.Valid(Transport)) return false;
        if (!JourneyEvents.Valid(Events) || !StoryLocks.Valid(Locks) || !PartyRoster.Valid(Party) || LearnedLanguages is <0 or >255 ||
            !double.IsFinite(PartyClock) || PartyClock<0 || !double.IsFinite(LastSleep) || LastSleep>PartyClock ||
            LastSleep<(NativeFiles==null?0:-65535d*96)) return false;
        if (Town != null && (!double.IsFinite(Town.Elapsed) || Town.Elapsed < 0 ||
            !float.IsFinite(Town.Heading) || !float.IsFinite(Town.Pitch))) return false;
        // Validate the landing with the saved doors, tiles and character visibility in effect.
        // A rejected checkpoint must leave the current journey and its collision intact.
        var quest=game.Journal;
        var previousEvents=quest.Events.Capture();
        var previousLocks=quest.Locks.Capture();
        var previousParty=quest.Party.Members.ToArray();
        var previousLanguages=quest.Party.LearnedLanguages;
        var previousClock=quest.Party.Elapsed;
        var previousTransport=quest.Travel.Capture();
        quest.Travel.Restore(Transport);
        quest.Party.Restore(Party,LearnedLanguages,PartyClock);
        quest.Locks.Restore(Locks);
        quest.Events.Restore(Events);
        if (Events==null)
        {
            if (BedsideSeen) quest.Events.SetEventBit((258-1)*64+2,true);
            if (StoneOpened)
            {
                quest.Events.SetFront(259,new(9,16),0);
                quest.Events.SetEventBit((259-1)*64+10,true);
            }
        }
        var townFeet=Town==null ? Vector2.Zero : ResolveFeet(new(Town.X,Town.Y),game.LoadTown().CanStand);
        var cellarFeet=new Vector2(CellarX,CellarY);
        if (Map==259)
            cellarFeet=ResolveFeet(cellarFeet,p=>game.Cellar.CanRestorePose(p,Heading,StoneOpened));
        if (!game.House.IsWalkable(cell) || Town!=null && !game.LoadTown().CanStand(townFeet) ||
            !game.Cellar.CanRestorePose(cellarFeet,Heading,StoneOpened) ||
            World!=null && !game.RestoreWorld(World.Id,World,onWorld))
        {
            quest.Party.Restore(previousParty,previousLanguages,previousClock);
            quest.Locks.Restore(previousLocks);
            quest.Events.Restore(previousEvents);
            quest.Travel.Restore(previousTransport);
            game.RefreshParty();
            return false;
        }
        game.Cellar.RestorePoseWithPitch(cellarFeet,Heading,StoneOpened,CellarPitch);
        game.TownFromWorld = Map == 263 && World != null;
        if (Town != null)
        {
            game.Town!.RestorePose(townFeet,Town.Heading,Town.Pitch);
            game.Town.People.Elapsed = Town.Elapsed;
        }
        game.House.RestorePose(cell,Facing);
        game.Journal.Restore(Hello,Wine,StoneOpened,BedsideSeen);
        if (Words != null) game.Journal.RestoreWords(Words);
        if (Variables != null) game.Journal.RestoreVariables(Variables);
        game.Journal.Inventory.Restore(Inventory);
        quest.Vitals.Restore(Vitals);
        quest.Party.LastSleep=LastSleep;
        quest.Party.RestoreFormation(Formation);
        quest.GameOptions=GameOptions;
        quest.ClearActiveBuffs();
        Buffs?.CopyTo(quest.BuffExpiry,0);
        BuffLevels?.CopyTo(quest.BuffLevels,0);
        quest.Spoils.Restore(Spoils);
        quest.TravelPoints.Restore(TravelPoints);
        quest.Automap.Restore(AutomapMarks);
        quest.Campaign.Restore(JournalProgress);
        game.ResetSwimmingMovement();
        quest.Party.Appearance=HeroAppearance;
        game.SelectMember(SelectedMember);
        game.NativeFiles=NativeFiles;
        return true;
    }
}
