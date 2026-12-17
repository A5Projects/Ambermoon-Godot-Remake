using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

public partial class WorldExplorer
{
    internal void UpdateMonsters(EncounterPatrols patrols)
    {
        if (_map==null) return;
        if (_room!=null) _room.Patrols=patrols;
        if (_street!=null)
            foreach(var actor in _map.ActiveActors)
                if (actor.Type=="Monster") _street.MoveMonster(actor.Slot,patrols.Position(actor));
    }
    internal void RefreshLootMarkers()
    {
        var piles=Journey.Spoils.OnMap(MapId);
        _street?.SetLootMarkers(piles);
        _room?.SetLootMarkers(piles);
    }
}

internal partial class WorldLabyrinth
{
    readonly Dictionary<int,Vector2> _monsterPositions=new();
    Node3D? _lootMarkers;
    internal void MoveMonster(int slot,Vector2 position)
    {
        if(_monsterPositions.TryGetValue(slot,out var old) && old==position) return;
        _monsterPositions[slot]=position;
        foreach (var (actor,sprite,origin) in _actorImages)
            if (actor.Slot==slot)
                sprite.Position=origin+new Vector3(position.X-.5f,0,position.Y-.5f);
    }
    internal void SetLootMarkers(IEnumerable<EncounterLootSave> piles)=>EncounterMarkers.Show(this,ref _lootMarkers,piles);
}

internal static class EncounterMarkers
{
    internal static Texture2D Icon(EncounterLootSave pile)
    {
        var first=pile.Stock.Slots.FirstOrDefault(i=>!i.Empty);
        return first.Empty ? GD.Load<Texture2D>(Items.Art+"pic80_010.png") : InventorySurface.Icon(Items.Get(first.Id).GraphicIndex);
    }
    internal static void Show(Node3D world,ref Node3D? container,IEnumerable<EncounterLootSave> piles)
    {
        if(container!=null) {container.Free();container=null;}
        foreach(var pile in piles)
        {
            if(container==null) {container=new Node3D();world.AddChild(container);}
            var tex=Icon(pile);
            container.AddChild(new Sprite3D{Shaded=true,Texture=tex,PixelSize=.28f/tex.GetWidth(),Position=new(pile.X+.5f,.14f,pile.Y+.5f),
                Billboard=BaseMaterial3D.BillboardModeEnum.FixedY,TextureFilter=BaseMaterial3D.TextureFilterEnum.Nearest,
                AlphaCut=SpriteBase3D.AlphaCutMode.Discard,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off});
        }
    }
}

public partial class Expedition
{
    readonly EncounterPatrols _patrols=new();
    EncounterScenery? _localEnemies;
    Node3D? _localLoot;
    int _encounterMap;
    Action? _retryEncounter,_leaveLoot,_declineEncounter;
    internal bool MonsterWatching=>_patrols.SeesPlayer;
    internal void ShowCombatDefeat()=>ShowPage("combat-defeat","The party has fallen",
        "Regroup and try the battle again, or load a saved journey.",null,"Retry",()=>_retryEncounter?.Invoke(),"Load journey",LoadJourney);
    internal void ResetEncounterOnLoad()
    {
        if(_beforeEndingSong!=0) { _sound.PlaySong(_beforeEndingSong);_beforeEndingSong=0; }
        _retryEncounter=null; _leaveLoot=null; _declineEncounter=null;
        _patrols.Reset();
        VisitEncounters();
        _patrols.AllowRetreat();
    }
    void VisitEncounters()
    {
        var map=Journal.Events.Apply(WorldAtlas.Map(MapId));
        _patrols.Visit(map);
        if (_encounterMap!=MapId)
        {
            _localEnemies?.Free(); _localEnemies=null;
            _localLoot?.Free(); _localLoot=null;
            _encounterMap=MapId;
        }
        if(!InWorld && _patrols.Lab is {} lab && _localEnemies==null)
        {
            _localEnemies=new EncounterScenery(lab,map);
            LocalEncounterWorld.AddChild(_localEnemies);
        }
        _localEnemies?.ShowActors(map,_patrols,SceneryArtwork,Journal.Party.Elapsed);
        RefreshEncounterLoot();
    }
    Node3D LocalEncounterWorld=>InTown ? Town!:Cellar;
    void AdvanceEncounters(double delta)
    {
        var map=Journal.Events.Apply(WorldAtlas.Map(MapId));
        _patrols.Visit(map);
        if(!map.Characters.Any(a=>a.Type=="Monster")) return;
        var actor=_patrols.Step(Journal,CurrentFeet,(float)Math.Min(delta,.25));
        if(InWorld) _world!.UpdateMonsters(_patrols);
        else _localEnemies?.ShowActors(map,_patrols,SceneryArtwork,Journal.Party.Elapsed);
        if(actor!=null && !Journal.Travel.IgnoresEvents && !(InWorld && _world!.Flying)) MeetMonster(actor);
    }
    void RefreshEncounterLoot()
    {
        if(InWorld) _world!.RefreshLootMarkers();
        else if(InTown || Below) EncounterMarkers.Show(LocalEncounterWorld,ref _localLoot,Journal.Spoils.OnMap(MapId));
    }
    void MeetMonster(WorldActor actor)
    {
        int map=MapId;
        var cell=(Vector2I)CurrentFeet.Floor();
        var scenery=BattleScenery.For(map,cell,Journal.Party.TimeSlot,actor,Journal.Events);
        void Start(bool surprised)
        {
            _declineEncounter=null;
            StartEncounter(map,cell,actor.Slot,actor.ActorId,actor,surprised,null);
        }
        _declineEncounter=()=>{
            int leader=Journal.Party.Members.FirstOrDefault(id=>Journal.Vitals.Current(id).Hp>0,1);
            int threshold=Journal.Vitals.Attribute(leader,2)+Journal.Vitals.Attribute(leader,6);
            if(Random.Shared.Next(150)>=threshold) { Start(true); return; }
            _declineEncounter=null; _patrols.AllowRetreat(); ClosePage(); CombatViewArt.Release(); Notify("The party escaped.");
        };
        ShowEncounterPrompt(actor.ActorId,scenery,()=>Start(false),_declineEncounter);
    }

    internal void ShowEncounterPrompt(int groupId,BattleScenery scenery,Action onFight,Action onEscape)
    {
        var (stage,w,h,_)=BeginStoneOverlay(
            "encounter",
            "Encounter",
            Items.Title(WorldAtlas.Find(MapId)?.Name ?? ""),
            activeRailId:SelectedMemberId,
            onResize:()=>ShowEncounterPrompt(groupId,scenery,onFight,onEscape));
        _primary=onFight;

        const int pad=14;
        int pw=Math.Min(w-pad*2,840);
        int ph=Math.Min(h-pad*2,492);
        int px=(w-pw)/2, py=(h-ph)/2;
        var panel=StoneUi.Panel(stage,px,py,pw,ph,inset:false,brass:true);

        StoneUi.Heading(panel,"Encounter",20,14,pw-40,26,14,StoneUi.Amber);
        StoneUi.Rule(panel,20,44,pw-40);

        // Framed live battlefield preview with the approaching monster group!
        int maxViewH=Math.Min(232,ph-230);
        float availW=pw-48;
        float viewScale=MathF.Min(availW/960f,maxViewH/285f);
        int viewW=Mathf.RoundToInt(960f*viewScale);
        int viewH=Mathf.RoundToInt(285f*viewScale);
        var artWell=StoneUi.Well(panel,(pw-viewW-8)/2,54,viewW+8,viewH+8);
        var clip=Interface.Put(artWell,new Control{ClipContents=true,MouseFilter=MouseFilterEnum.Ignore},4,4,viewW,viewH);
        var view=new Control
        {
            Name="EncounterPreviewView",
            Size=new Vector2(960,285),
            Scale=new Vector2(viewScale,viewScale),
            MouseFilter=MouseFilterEnum.Ignore
        };
        clip.AddChild(view);
        CombatViewArt.Background(view,scenery,RestoredArtwork);

        var rosterParts=new List<string>();
        if (CombatBattle.Data.Groups.TryGetValue(groupId,out var formation))
        {
            var counts=new Dictionary<string,int>();
            var previewUnits=new List<(Combatant Unit,int Cell)>();
            for(int i=0;i<formation.Length;i++)
            {
                if (formation[i]==0) continue;
                var profile=CombatBattle.Data.Monsters.FirstOrDefault(m=>m.Id==formation[i]);
                if (profile==null) continue;
                var u=new Combatant(profile,i,true,Journal);
                previewUnits.Add((u,i));
                counts[u.Name]=counts.GetValueOrDefault(u.Name)+1;
            }
            foreach(var (u,cellIdx) in previewUnits.OrderBy(p=>p.Cell))
                CombatViewArt.Monster(view,u,cellIdx,RestoredArtwork,scenery.Palette,CombatViewArt.HasAnimation(u,6)?6:0);
            foreach(var (name,count) in counts)
                rosterParts.Add(count>1 ? $"{count}x {name}" : name);
        }

        // Threat summary & prompt well
        int wellY=54+viewH+18;
        int wellH=ph-wellY-74;
        var textWell=StoneUi.Well(panel,20,wellY,pw-40,wellH);
        if (rosterParts.Count>0)
        {
            var foesLbl=StoneUi.Heading(textWell,string.Join("   ·   ",rosterParts),14,12,pw-68,24,14,StoneUi.Amber,HorizontalAlignment.Center,translate:false);
            foesLbl.Name="EncounterFoes";
        }
        StoneUi.Body(textWell,"Hostile creatures block your path. Do you want to fight?",
            14,rosterParts.Count>0 ? 44 : 24,pw-68,wellH-(rosterParts.Count>0 ? 52 : 32),14,StoneUi.Ivory,
            align:HorizontalAlignment.Center,valign:VerticalAlignment.Center);

        int btnY=ph-56;
        StoneUi.BarButton(panel,"Try to escape   Esc",20,btnY,236,40,onEscape,
            name:"EncounterEscape",iconUiName:"combat_flee");
        StoneUi.BarButton(panel,"Fight   ↵",pw-256,btnY,236,40,onFight,
            name:"EncounterFight",accent:true,iconUiName:"combat_attack");
    }
    internal void StartStoryBattle(int map,Vector2I cell,int eventIndex,int group,Action<bool> resume)=>
        StartEncounter(map,cell,~eventIndex,group,null,false,resume);
    void StartEncounter(int map,Vector2I cell,int source,int group,WorldActor? actor,bool surprised,Action<bool>? resume)
    {
        var startingPack=Journal.Inventory.Capture();
        var startingVitals=Journal.Vitals.Capture();
        void Start()
        {
            _retryEncounter=null;
            int? seed=OS.GetCmdlineUserArgs().Any(a=>a.StartsWith("--check=")) ? 31:null;
            var battle=new CombatBattle(Journal,group,CurrentDifficulty,seed){GodMode=BattleGodMode};
            if(surprised) battle.ResolveRound();
            OpenCombat(battle,result=>
            {
                if(result==CombatOutcome.Defeat)
                {
                    Journal.Inventory.Restore(startingPack);
                    Journal.Vitals.Restore(startingVitals);
                    RefreshParty();
                    _retryEncounter=Start;
                    ShowCombatDefeat();
                    return;
                }
                _patrols.AllowRetreat();
                if(result!=CombatOutcome.Victory) {resume?.Invoke(false);return;}
                var position=(Vector2I)CurrentFeet.Floor();
                var pile=Journal.Spoils.Drop(map,source,position,battle.Loot,battle.Gold,battle.Food);
                if(actor!=null) Journal.Events.SetCharacterBit((map-1)*32+actor.Slot-1,true);
                RefreshEncounterLoot();
                _leaveLoot=resume==null ? null:()=>resume(true);
                OpenBattleLoot(pile);
            },BattleScenery.For(map,cell,Journal.Party.TimeSlot,actor,Journal.Events));
        }
        Start();
    }
    EncounterLootSave? NearbySpoils(StorySource? story)
    {
        var cell=(Vector2I)CurrentFeet.Floor();
        var ahead=cell+WorldAtlas.Neighbor(CurrentFacing);
        if(Journal.Spoils.At(MapId,ahead) is {} facingPile) return facingPile;
        var underfoot=Journal.Spoils.At(MapId,cell);
        return underfoot!=null && story?.Cell!=ahead ? underfoot:null;
    }
    void OpenBattleLoot(EncounterLootSave pile)
    {
        BeginOverlay("battle-loot");
        ShowLoot(0,true,pile.Stock,stock=>
        {
            Journal.Spoils.Update(pile,stock);
            RefreshEncounterLoot();
        });
    }
}

