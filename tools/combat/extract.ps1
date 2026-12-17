param([switch]$Advanced,[string]$Raw,[switch]$SampleOpenings)
$ErrorActionPreference='Stop'
$port=Split-Path (Split-Path $PSScriptRoot)
$workspace=Split-Path $port
$art=if($Advanced){ Join-Path $port 'game/art/advanced' } else { Join-Path $port 'game/art' }

if (!$Raw) {
    $campaign=if($Advanced){'advanced-english'} else {'original-1.22-english'}
    $Raw=Join-Path $workspace ('.tools/ambermoon-port-data/d5c0c68417e9cdb3f7f960febdf4b29cf386668269e563aaaa40188c28eba62a/'+$campaign)
}
$release=Join-Path $workspace '.tools/releases/immersive-v1.2.0/Ambermoon-ImmersiveEdition-1.2.0-Windows-x64'
foreach ($lib in 'Ambermoon.Common','Ambermoon.Data.Common','SonicArranger','Ambermoon.Data.Legacy') {
    [void][Reflection.Assembly]::LoadFrom((Join-Path $release "$lib.dll"))
}
$data=[Ambermoon.Data.Legacy.GameData]::new([Ambermoon.Data.Legacy.GameData+LoadPreference]::ForceExtracted,$null,$false)
$data.Load($Raw)
$manager=[Ambermoon.Data.Legacy.SavegameManager]::new($Raw)
$save=$manager.LoadInitial($data,[Ambermoon.Data.Legacy.Serialization.SavegameSerializer]::new())

if($SampleOpenings) {
    foreach($name in 'Ambermoon.Core','Ambermoon.Game') {
        [void][Reflection.Assembly]::LoadFrom((Join-Path $release "$name.dll"))
    }
    # InitializeMonster only reads the game's random generator. No window, renderer or sound driver is needed.
    $game=[Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([Ambermoon.Game.Game])
    $random=[Ambermoon.GameCore].GetField('random',[Reflection.BindingFlags]'Instance,NonPublic')
    $initialize=[Ambermoon.GameCore].GetMethod('InitializeMonster',[Reflection.BindingFlags]'Static,NonPublic')
    foreach($offset in 0,4) {
        foreach($id in 9,10,12,30,72) {
            $rng=[Ambermoon.Random]::new()
            for($i=0;$i -lt $offset;$i++){[void]$rng.Next()}
            $random.SetValue($game,$rng)
            $m=$data.CharacterManager.CloneMonster($data.CharacterManager.GetMonster($id))
            [void]$initialize.Invoke($null,@($game,$m))
            [pscustomobject][ordered]@{
                RandomOffset=$offset; Monster=$m.Name
                Hp=$m.HitPoints.CurrentValue; MaxHp=$m.HitPoints.TotalMaxValue; Sp=$m.SpellPoints.CurrentValue; MaxSp=$m.SpellPoints.TotalMaxValue
                Attributes=($m.Attributes.TotalCurrentValue -join ','); Skills=($m.Skills.TotalCurrentValue -join ',')
            }
        }
    }
    return
}

function Fighter($ch, [bool]$monster) {
    $right=$ch.Equipment.Slots[[Ambermoon.Data.EquipmentSlot]::RightHand]
    $left=$ch.Equipment.Slots[[Ambermoon.Data.EquipmentSlot]::LeftHand]
    $weapon=if($right -and !$right.Empty){$data.ItemManager.GetItem($right.ItemIndex)}
    $ammo=0
    if ($weapon -and [int]$weapon.UsedAmmunitionType -ne 0) {
        foreach($slot in (@($ch.Inventory.Slots)+@($left))) {
            if ($slot -and !$slot.Empty -and $slot.ItemIndex -gt 0 -and
                $data.ItemManager.GetItem($slot.ItemIndex).AmmunitionType -eq $weapon.UsedAmmunitionType) { $ammo+=[int]$slot.Amount }
        }
    }
    function AttributeValue($key) { [int]$ch.Attributes[[Ambermoon.Data.Attribute]$key].TotalCurrentValue }
    function SkillValue($key) { [int]$ch.Skills[[Ambermoon.Data.Skill]$key].TotalCurrentValue }
    $stock=@(foreach($slot in (@($ch.Inventory.Slots)+@($ch.Equipment.Slots.Values))) {
        if ($slot -and !$slot.Empty -and $slot.ItemIndex -gt 0) {
            ,@([int]$slot.ItemIndex,[int]$slot.Amount,[int]$slot.Flags,[int]$slot.NumRemainingCharges)
        }
    })
    [ordered]@{
        id=[int]$ch.Index; name=$ch.Name; level=[int]$ch.Level
        graphic=if($monster){[int]$ch.CombatGraphicIndex}else{[int]$ch.Class}
        hp=[int]$ch.HitPoints.CurrentValue
        maxHp=if($monster){[Math]::Max(0,[int]$ch.HitPoints.CurrentValue+[int]$ch.HitPoints.BonusValue)}else{[int]$ch.HitPoints.TotalMaxValue}
        sp=[int]$ch.SpellPoints.CurrentValue
        maxSp=if($monster){[Math]::Max(0,[int]$ch.SpellPoints.CurrentValue+[int]$ch.SpellPoints.BonusValue)}else{[int]$ch.SpellPoints.TotalMaxValue}
        attack=[int]$ch.BaseAttackDamage+[int]$ch.BonusAttackDamage; defense=[int]$ch.BaseDefense+[int]$ch.BonusDefense
        attackSkill=SkillValue 'Attack'; parry=SkillValue 'Parry'; critical=SkillValue 'CriticalHit'; cast=SkillValue 'UseMagic'
        strength=AttributeValue 'Strength'; stamina=AttributeValue 'Stamina'; speed=AttributeValue 'Speed'; antiMagic=AttributeValue 'AntiMagic'
        apr=[Math]::Max(1,[int]$ch.AttacksPerRound); flags=[int]$ch.BattleFlags
        morale=if($monster){[int]$ch.Morale}else{0}
        openingBonuses=if($monster) {
            $bonuses=@(
                foreach($a in 0..7){[int]$ch.Attributes[[Ambermoon.Data.Attribute]$a].BonusValue}
                foreach($s in 0..9){[int]$ch.Skills[[Ambermoon.Data.Skill]$s].BonusValue}
            )
            if($bonuses.Where({$_ -ne 0}).Count -gt 0){,$bonuses}
        }
        magicAttack=[int]$ch.MagicAttack; magicDefense=[int]$ch.MagicDefense
        spells=@(foreach($spell in $ch.LearnedSpells){[int]$spell})
        weapon=[int]$right.ItemIndex; ammo=$ammo; element=[int]$ch.Element
        conditions=[int]$ch.Conditions
        immune=@(foreach($spell in $spells){
            $silent=$false
            if (([int]$ch.SpellTypeImmunity -band $spell.type) -ne 0 -or
                $ch.IsImmuneToSpell([Ambermoon.Data.Spell]$spell.id,[ref]$silent,$Advanced.IsPresent)) {[int]$spell.id}
        })
        growth=if (!$monster) { [ordered]@{
            experience=[int]$ch.ExperiencePoints; factor=[int][Ambermoon.Data.ClassExtensions]::GetExpFactor($ch.Class,$(if($Advanced){[Ambermoon.Data.Enumerations.Features]::AdjustedEPFactors}))
            hp=[int]$ch.HitPointsPerLevel; sp=[int]$ch.SpellPointsPerLevel
            learning=[int]$ch.SpellLearningPointsPerLevel; training=[int]$ch.TrainingPointsPerLevel
            aprLevels=[int]$ch.AttacksPerRoundIncreaseLevels; intelligence=AttributeValue 'Intelligence'
            magic=[Ambermoon.Data.ClassExtensions]::IsMagic($ch.Class); mastery=[int]$ch.SpellMastery
            slp=[int]$ch.SpellLearningPoints; tp=[int]$ch.TrainingPoints; readMagic=SkillValue 'ReadMagic'
            attributes=@(foreach($a in 0..9) { [int]$ch.Attributes[[Ambermoon.Data.Attribute]$a].TotalCurrentValue })
            maxAttributes=@(foreach($a in 0..9) { [int]$ch.Attributes[[Ambermoon.Data.Attribute]$a].MaxValue })
            skills=@(foreach($a in 0..9) { [int]$ch.Skills[[Ambermoon.Data.Skill]$a].TotalCurrentValue })
            maxSkills=@(foreach($a in 0..9) { [int]$ch.Skills[[Ambermoon.Data.Skill]$a].MaxValue })
            languages=[int]$ch.SpokenLanguages
            race=[int]$ch.Race
            bag=@(foreach($s in $ch.Inventory.Slots){ ,@([int]$s.ItemIndex,[int]$s.Amount,[int]$s.Flags,[int]$s.NumRemainingCharges) })
            worn=@(foreach($name in 'Neck','Head','Chest','RightHand','Body','LeftHand','RightFinger','Feet','LeftFinger'){
                $s=$ch.Equipment.Slots[[Ambermoon.Data.EquipmentSlot]$name]
                ,@([int]$s.ItemIndex,[int]$s.Amount,[int]$s.Flags,[int]$s.NumRemainingCharges)
            })
        }}
        loot=if($monster){ ,$stock }else{ ,@() }
        experience=if($monster){[int]$ch.DefeatExperience}else{0}
        gold=[int]$ch.Gold; food=[int]$ch.Food
    }
}
$groups=[ordered]@{}
foreach($p in $data.CharacterManager.MonsterGroups.GetEnumerator() | Sort-Object Key){
    $groups[[string]$p.Key]=@(for($y=0;$y -lt 3;$y++){for($x=0;$x -lt 6;$x++){ [int]$p.Value.Monsters[$x,$y].Index }})
}
$spellIds=if($Advanced){ (1..120)+(181..201) } else { (1..59)+(61..77)+(91..120)+(181..201) }
$spells=@(foreach($id in $spellIds){
    $spell=[Ambermoon.Data.Spell]$id
    $info=[Ambermoon.Data.SpellInfos]::Entries[$spell]
    [ordered]@{id=$id;name=$data.DataNameProvider.GetSpellName($spell);cost=if($Advanced){[int][Ambermoon.Data.SpellInfos]::GetSPCost([Ambermoon.Data.SpellInfos]::Entries,[Ambermoon.Data.Enumerations.Features]::AmbermoonAdvanced,$spell,$null)}else{[int]$info.SP};target=[string]$info.Target
        battle=([int]$info.ApplicationArea -band 4) -ne 0; type=[int]$info.SpellType; learn=if($Advanced){[int][Ambermoon.Data.SpellInfos]::GetSLPCost([Ambermoon.Data.SpellInfos]::Entries,[Ambermoon.Data.Enumerations.Features]::AmbermoonAdvanced,$spell)}else{[int]$info.SLP}
        areas=[int]$info.ApplicationArea; worlds=[int]$info.Worlds}
})
$gear=@(foreach($item in $data.ItemManager.Items){
    if ($item.MagicAttackLevel -ne 0 -or $item.MagicArmorLevel -ne 0 -or $null -ne $item.Attribute -or $null -ne $item.Skill -or $item.SkillPenalty1Value -ne 0 -or $item.SkillPenalty2Value -ne 0) {
        [ordered]@{id=[int]$item.Index;attack=[int]$item.MagicAttackLevel;defense=[int]$item.MagicArmorLevel
            attr=if ($null -eq $item.Attribute) {-1} else {[int]$item.Attribute}; attrValue=[int]$item.AttributeValue
            skill=if ($null -eq $item.Skill) {-1} else {[int]$item.Skill}; skillValue=[int]$item.SkillValue
            penalty1=[int]$item.SkillPenalty1; value1=[int]$item.SkillPenalty1Value
            penalty2=[int]$item.SkillPenalty2; value2=[int]$item.SkillPenalty2Value}
    }
})
$weapons=@(foreach($item in $data.ItemManager.Items){
    if ($item.Type.ToString() -in 'Ammunition','LongRangeWeapon') {
        [ordered]@{id=[int]$item.Index;uses=[int]$item.UsedAmmunitionType;provides=[int]$item.AmmunitionType}
    }
})
$out=[ordered]@{
    party=@(foreach($ch in $save.PartyMembers.Values | Sort-Object Index){Fighter $ch $false})
    monsters=@(foreach($ch in $data.CharacterManager.Monsters | Sort-Object Index){Fighter $ch $true})
    positions=@(foreach($p in $save.BattlePositions){[int]$p}); groups=$groups; spells=$spells; weapons=$weapons; gear=$gear
}
$dest=Join-Path $art 'combat'
New-Item $dest -ItemType Directory -Force | Out-Null
[IO.File]::WriteAllText((Join-Path $dest 'roster.json'),(ConvertTo-Json -Compress -Depth 10 $out))
