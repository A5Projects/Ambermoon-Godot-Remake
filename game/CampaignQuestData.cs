// Generated from the published English base-game quest factory by tools/story/import_journal.py.
internal static class CampaignQuestData
{
    internal static readonly CampaignStage[] Stages =
    [
        new("LyramionsFaith", "Lyramion's Faith", "LyramionsFaith_TalkToShandraInNewlake", "Talk to Shandra in Newlake", "Grandfather", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(8164) ? 1 : 0),
                new(false, false, j => j.Flag(193) ? 1 : 0),
            ]),
        new("LyramionsFaith", "Lyramion's Faith", "LyramionsFaith_EnterTheTempleOfBrotherhood", "Enter the temple of brotherhood", "Shandra", 1, false, false, true, false, ["LyramionsFaith_BrewDemonSleep"], [], ["Hide:LyramionsFaith_EnterSecretRoomInLibrary", "Hide:LyramionsFaith_FindRecipe", "Hide:LyramionsFaith_BrewDemonSleep"],
            [
                new(false, false, j => j.EventBit(431, 6) ? 1 : 0),
            ]),
        new("LyramionsFaith", "Lyramion's Faith", "LyramionsFaith_ExploreTheTempleOfBrotherhood", "Explore the temple of brotherhood", "Shandra", 1, false, false, true, false, [], [], [],
            [
                new(false, true, j => j.Item(370)),
                new(false, false, j => j.Chest(111) ? 1 : 0),
                new(false, false, j => j.Door(30) ? 1 : 0),
            ]),
        new("LyramionsFaith", "Lyramion's Faith", "LyramionsFaith_ExploreTheHangar", "Explore the hangar in the temple", "Hangar Key", 1, false, false, true, false, [], [], [],
            [
                new(false, true, j => j.Item(381)),
                new(false, false, j => j.Flag(8154) ? 1 : 0),
            ]),
        new("LyramionsFaith", "Lyramion's Faith", "LyramionsFaith_FindTheNavStone", "Find the navstone", "Kire's Note", 1, false, false, true, false, [], [], [],
            [
                new(false, false, j => j.Chest(116) ? 1 : 0),
            ]),
        new("LyramionsFaith", "Lyramion's Faith", "LyramionsFaith_FlyToTheForestMoon", "Fly to the forest moon", "Kire's Note", 1, false, false, true, false, [], [], [],
            [
                new(false, false, j => j.EventBit(343, 16) ? 1 : 0),
                new(false, false, j => j.Flag(51) ? 1 : 0),
            ]),
        new("LyramionsFaith", "Lyramion's Faith", "LyramionsFaith_MeetTheDwarfLeader", "Meet the dwarf leader Kire", "Kire", 1, false, false, true, false, [], [], [],
            [
                new(false, false, j => j.Flag(51) ? 1 : 0),
            ]),
        new("LyramionsFaith", "Lyramion's Faith", "LyramionsFaith_FindAWayToLeaveForestMoon", "Find a way to leave the forest moon", "Kire", 1, false, false, true, false, [], [], ["Activate:LyramionsFaith_FlyToMorag"],
            [
                new(false, true, j => j.Item(377) + j.Item(379)),
                new(false, false, j => j.Flag(8177) ? 1 : 0),
            ]),
        new("LyramionsFaith", "Lyramion's Faith", "LyramionsFaith_BringShandrasStoneToGrandfather", "Deliver Shandra's Amber to grandfather", "Grandfather", 1, false, false, false, false, [], [], [],
            [
                new(true, true, j => j.Item(209)),
                new(false, false, j => j.Flag(8189) || j.Flag(193) || (j.Flag(11) && j.Item(209) != 0) ? 1 : 0),
            ]),
        new("LyramionsFaith", "Lyramion's Faith", "LyramionsFaith_UseShandrasStone", "Use Shandra's Amber", "Grandfather", 1, false, false, true, false, [], [], [],
            [
                new(false, false, j => j.EventBit(428, 7) ? 1 : 0),
            ]),
        new("LyramionsFaith", "Lyramion's Faith", "LyramionsFaith_EnterSecretRoomInLibrary", "Enter the secret room in the library", "Shandra", 1, false, false, true, false, [], [], [],
            [
                new(false, false, j => j.Door(29) ? 1 : 0),
            ]),
        new("LyramionsFaith", "Lyramion's Faith", "LyramionsFaith_FindRecipe", "Find the recipe", "Shandra", 1, false, false, true, false, [], [], [],
            [
                new(false, true, j => j.Item(345)),
                new(false, false, j => j.Flag(8178) ? 1 : 0),
            ]),
        new("LyramionsFaith", "Lyramion's Faith", "LyramionsFaith_BrewDemonSleep", "Brew the \\", "Recipe", 1, false, false, true, false, [], [], [],
            [
                new(false, true, j => j.Item(343)),
                new(false, false, j => j.Flag(8178) ? 1 : 0),
            ]),
        new("LyramionsFaith", "Lyramion's Faith", "LyramionsFaith_FlyToMorag", "Fly to Morag", "Kire", 1, false, false, false, false, [], [], [],
            [
                new(false, false, j => j.EventBit(439, 2) ? 1 : 0),
                new(false, false, j => j.Flag(222) ? 1 : 0),
            ]),
        new("LyramionsFaith", "Lyramion's Faith", "LyramionsFaith_TalkToSriel", "Talk to the Moranian in the prison", "Hangar On Morag (8, 13)", 1, false, false, true, false, [], [], [],
            [
                new(false, false, j => j.Flag(222) ? 1 : 0),
            ]),
        new("LyramionsFaith", "Lyramion's Faith", "LyramionsFaith_SearchSrielsPalace", "Search S'riel's palace", "S'Riel", 1, false, false, true, false, [], [], [],
            [
                new(false, false, j => j.Chest(117) ? 1 : 0),
                new(false, true, j => j.Item(387) + j.Item(388)),
            ]),
        new("LyramionsFaith", "Lyramion's Faith", "LyramionsFaith_CollectTheCrystalStrings", "Collect the crystal strings", "S'Riel", 7, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(222) ? 1 : 0),
                new(false, true, j => j.Item(354)),
                new(false, false, j => j.Item(159) != 0 || j.EventBit(431, 3) ? 1 : 0),
            ]),
        new("LyramionsFaith", "Lyramion's Faith", "LyramionsFaith_HaveTheHarpStrung", "Have Matthias string the harp", "Matthias", 1, false, false, true, false, [], [], [],
            [
                new(false, false, j => j.Item(159) != 0 || j.EventBit(431, 3) ? 1 : 0),
            ]),
        new("LyramionsFaith", "Lyramion's Faith", "LyramionsFaith_ShatterTheCrystalWall", "Shatter the crystal wall in the temple", "S'Riel", 1, false, false, true, false, [], [], [],
            [
                new(false, false, j => j.EventBit(431, 3) ? 1 : 0),
            ]),
        new("LyramionsFaith", "Lyramion's Faith", "LyramionsFaith_DestroyTheMoranianMachine", "Destroy the Moranian machine", "S'Riel", 1, true, false, true, false, [], [], [],
            [
                new(false, false, j => j.EventBit(453, 4) ? 1 : 0),
            ]),
        new("Grandfather", "Grandfather's Quest", "Grandfather_TalkToGrandfather", "Talk to your grandfather", "Grandfather", 1, false, true, false, false, [], [], [],
            [
                new(false, false, j => j.Flag(8164) ? 1 : 0),
            ]),
        new("Grandfather", "Grandfather's Quest", "Grandfather_GoToWineCellar", "Go to the wine cellar", "Grandfather", 1, false, false, true, false, [], [], [],
            [
                new(false, false, j => j.Tile(259, 10, 17, 0) ? 1 : 0),
            ]),
        new("Grandfather", "Grandfather's Quest", "Grandfather_FindHisEquipment", "Find grandfather's equipment", "Grandfather", 1, false, false, true, false, [], [], [],
            [
                new(false, false, j => j.Chest(23) ? 1 : 0),
            ]),
        new("Grandfather", "Grandfather's Quest", "Grandfather_ReturnToGrandfather", "Return to grandfather", "Grandfather", 1, false, false, true, true, [], [], [],
            [
            ]),
        new("Grandfather", "Grandfather's Quest", "Grandfather_VisitGrave", "Visit grandfather's grave", "Father Anthony", 1, true, false, false, false, [], [], [],
            [
                new(true, false, j => !j.Hidden(266,1) ? 1 : 0),
                new(false, false, j => j.EventBit(263, 9) ? 1 : 0),
            ]),
        new("Grandfather", "Grandfather's Quest", "Grandfather_TellGrandfatherAboutCaveIn", "Inform grandfather about the cave-in", "Grandfather", 1, false, false, false, false, [], ["Requires:Grandfather_FindHisEquipment"], [],
            [
                new(true, false, j => j.EventBit(260, 13) ? 1 : 0),
                new(false, false, j => j.Flag(8163) ? 1 : 0),
            ]),
        new("Grandfather", "Grandfather's Quest", "Grandfather_FindTolimar", "Find Tolimar, the farrier, in Spannenberg", "Grandfather", 1, false, false, true, false, [], ["Requires:Grandfather_FindHisEquipment", "Complete:Grandfather_TellGrandfatherAboutCaveIn"], [],
            [
                new(false, false, j => j.Flag(8191) || j.Flag(8186) ? 1 : 0),
            ]),
        new("Grandfather", "Grandfather's Quest", "Grandfather_RemoveCaveIn", "Remove the cave-in", "Grandfather", 1, false, false, true, false, ["GoldenHorseshoes_ReturnHorseshoes"], ["Requires:Grandfather_FindHisEquipment"], ["Complete:Grandfather_FindTolimar", "Complete:Grandfather_TellGrandfatherAboutCaveIn"],
            [
                new(false, false, j => j.Flag(11) ? 1 : 0),
            ]),
        new("SwampFever", "Swamp Fever", "SwampFever_TalkToFatherAnthony", "Talk to Father Anthony", "Wat The Fisher", 1, false, false, false, true, [], [], [],
            [
                new(true, false, j => j.Flag(8162) ? 1 : 0),
                new(false, false, j => j.Flag(26) || j.Antidote ? 1 : 0),
            ]),
        new("SwampFever", "Swamp Fever", "SwampFever_ObtainSwampLilly", "Obtain a swamp lilly", "Father Anthony", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(26) ? 1 : 0),
                new(false, false, j => (j.Flag(26) && j.Item(255) != 0) || j.Antidote ? 1 : 0),
            ]),
        new("SwampFever", "Swamp Fever", "SwampFever_ObtainEmptyBottle", "Obtain an empty bottle", "Father Anthony", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(26) ? 1 : 0),
                new(false, false, j => (j.Flag(26) && (j.Item(218) != 0 || j.Item(254) != 0)) || j.Antidote ? 1 : 0),
            ]),
        new("SwampFever", "Swamp Fever", "SwampFever_ObtainWaterOfLife", "Obtain water of life", "Father Anthony", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(26) ? 1 : 0),
                new(false, false, j => (j.Flag(26) && j.Item(254) != 0) || j.Antidote ? 1 : 0),
            ]),
        new("SwampFever", "Swamp Fever", "SwampFever_ReturnToAnthony", "Return to Father Anthony", "Father Anthony", 1, false, false, false, true, [], ["Complete:SwampFever_ObtainEmptyBottle", "Complete:SwampFever_ObtainSwampLilly", "Complete:SwampFever_ObtainWaterOfLife"], [],
            [
                new(true, false, j => j.Item(254) != 0 && j.Item(255) != 0 ? 1 : 0),
                new(false, false, j => j.Antidote ? 1 : 0),
            ]),
        new("SwampFever", "Swamp Fever", "SwampFever_HealSally", "Heal Sally, the fisherman's daughter", "Wat The Fisher", 1, false, false, false, false, [], [], [],
            [
                new(true, true, j => j.Item(253)),
                new(false, false, j => j.Flag(34) ? 1 : 0),
            ]),
        new("SwampFever", "Swamp Fever", "SwampFever_TalkToSally", "Talk to Sally, the fisherman's daughter", "Sally", 1, true, false, true, false, [], [], [],
            [
                new(false, false, j => j.Flag(36) ? 1 : 0),
            ]),
        new("SwampFever", "Swamp Fever", "SwampFever_TalkToWat", "Talk to Wat the fisherman", "Wat The Fisher", 1, true, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(34) ? 1 : 0),
                new(false, false, j => j.Flag(35) ? 1 : 0),
            ]),
        new("GoldenHorseshoes", "Golden Horseshoes", "GoldenHorseshoes_FindHorseshoes", "Find the golden horseshoes", "Tolimar", 4, false, false, false, false, [], ["CompleteActive:Grandfather_TellGrandfatherAboutCaveIn", "CompleteActive:Grandfather_FindTolimar"], [],
            [
                new(true, false, j => j.Flag(8191) ? 1 : 0),
                new(false, true, j => j.Item(270)),
                new(false, false, j => j.Flag(8186) ? 1 : 0),
            ]),
        new("GoldenHorseshoes", "Golden Horseshoes", "GoldenHorseshoes_ReturnHorseshoes", "Return the golden horseshoes to Tolimar", "Tolimar", 1, true, false, true, false, [], ["CompleteActive:Grandfather_TellGrandfatherAboutCaveIn", "CompleteActive:Grandfather_FindTolimar"], [],
            [
                new(false, false, j => j.Flag(8186) ? 1 : 0),
            ]),
        new("AlkemsRing", "Alkem's Ring", "AlkemsRing_EnterTheCrypt", "Enter the old crypt", "Alkem", 1, false, false, false, false, [], [], [],
            [
                new(true, true, j => j.Item(289)),
                new(false, false, j => j.Door(15) ? 1 : 0),
            ]),
        new("AlkemsRing", "Alkem's Ring", "AlkemsRing_FindTheRing", "Find the ring inside the crypt", "Alkem", 1, false, false, true, false, [], [], [],
            [
                new(false, true, j => j.Item(288)),
                new(false, false, j => j.Flag(81) ? 1 : 0),
            ]),
        new("AlkemsRing", "Alkem's Ring", "AlkemsRing_ReturnTheRing", "Return the ring to Alkem", "Alkem", 1, true, false, true, false, [], [], [],
            [
                new(false, false, j => j.Flag(81) ? 1 : 0),
            ]),
        new("Sylphs", "Sylphs", "Sylphs_TalkToLadyHeidi", "Talk to Lady Heidi about fairies", "House Of The Baron (23, 10)", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(8190) ? 1 : 0),
                new(false, false, j => j.Flag(8179) || j.Door(10) || j.Flag(78) || j.Flag(79) ? 1 : 0),
            ]),
        new("Sylphs", "Sylphs", "Sylphs_FindTheHiddenItemInTheTree", "Find the item in the tree", "Lady Heidi", 1, false, false, true, false, [], [], [],
            [
                new(false, true, j => j.Item(283)),
                new(false, false, j => j.Door(10) ? 1 : 0),
            ]),
        new("Sylphs", "Sylphs", "Sylphs_FindTheSylphs", "Find the fairies", "Lady Heidi", 1, false, false, true, false, [], [], [],
            [
                new(false, false, j => j.Flag(78) ? 1 : 0),
            ]),
        new("Sylphs", "Sylphs", "Sylphs_RescueSelena", "Rescue Selena", "Sariel", 1, true, false, true, false, [], [], [],
            [
                new(false, false, j => j.Flag(79) ? 1 : 0),
            ]),
        new("OrcPlague", "Orcish Onslaught", "OrcPlague_DefeatTheOrcLeader", "Defeat the orc leader", "Baron George", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(8161) ? 1 : 0),
                new(false, true, j => j.Item(268)),
                new(false, false, j => j.Flag(8188) ? 1 : 0),
            ]),
        new("OrcPlague", "Orcish Onslaught", "OrcPlague_ReturnToGeorg", "Bring the proof to Baron George", "Baron George", 1, true, false, true, false, [], [], [],
            [
                new(false, false, j => j.Flag(8188) ? 1 : 0),
            ]),
        new("ThiefPlague", "The Thieves' Menace", "ThiefPlague_DealWithNagier", "Find the bandit leader Silverhand", "Baron George", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(8161) ? 1 : 0),
                new(false, true, j => j.Item(266) + j.Item(267)),
                new(false, false, j => j.Flag(8187) ? 1 : 0),
                new(false, false, j => j.Flag(60) ? 1 : 0),
            ]),
        new("ThiefPlague", "The Thieves' Menace", "ThiefPlague_ReturnToGeorg", "Bring the proof to Baron George", "Baron George", 1, true, false, true, false, [], [], [],
            [
                new(false, false, j => j.Flag(8187) ? 1 : 0),
            ]),
        new("WineTrophies", "Wine Trophies", "WineTrophies_FindThem", "Find the stolen wine goblets", "Canth", 2, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(8160) ? 1 : 0),
                new(false, true, j => (j.Flag(37) ? 1 : 0) + (j.Flag(38) ? 1 : 0) + j.Item(272)),
            ]),
        new("WineTrophies", "Wine Trophies", "WineTrophies_ReturnThem", "Return them to Canth and Norlael", "Canth", 2, true, false, false, false, [], [], [],
            [
                new(true, true, j => (j.Flag(37) ? 1 : 0) + (j.Flag(38) ? 1 : 0) + j.Item(272)),
                new(false, true, j => (j.Flag(37) ? 1 : 0) + (j.Flag(38) ? 1 : 0)),
            ]),
        new("ChainOfOffice", "Chain of Office", "ChainOfOffice_FindIt", "Find the stolen chain of office", "Lady Heidi", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(8185) ? 1 : 0),
                new(false, true, j => j.Item(269)),
                new(false, false, j => j.Flag(31) ? 1 : 0),
            ]),
        new("ChainOfOffice", "Chain of Office", "ChainOfOffice_ReturnIt", "Return it to Baron George", "Baron George", 1, true, false, true, false, [], [], [],
            [
                new(false, false, j => j.Flag(31) ? 1 : 0),
            ]),
        new("Monstereye", "Monster's Eye", "Monstereye_BuyIt", "Buy the monster eye from Sandire", "Sandire", 1, true, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(8184) ? 1 : 0),
                new(true, false, j => j.Flag(221) ? 1 : 0),
                new(false, false, j => j.Flag(221) ? 1 : 0),
            ]),
        new("Graveyard", "The Graveyard", "Graveyard_FindTheGardener", "Find the gardener of the graveyard", "Aman", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(8183) ? 1 : 0),
                new(false, false, j => j.EventBit(263, 24) ? 1 : 0),
            ]),
        new("Graveyard", "The Graveyard", "Graveyard_GetBroochFromGravedigger", "Get the gardener's brooch", "Aman", 1, false, false, true, false, [], [], [],
            [
                new(false, true, j => j.Item(238)),
                new(false, false, j => j.Flag(12) ? 1 : 0),
            ]),
        new("Graveyard", "The Graveyard", "Graveyard_ReturnBroochToAman", "Bring the brooch to Aman", "Aman", 1, true, false, true, false, [], [], [],
            [
                new(false, false, j => j.Flag(12) ? 1 : 0),
            ]),
        new("ThiefGuild", "The Thieves' Guild", "ThiefGuild_Enter", "Enter the thieves' guild", "Aman", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(12) ? 1 : 0),
                new(false, false, j => j.EventBit(265, 4) ? 1 : 0),
            ]),
        new("ThiefGuild", "The Thieves' Guild", "ThiefGuild_PassTheTest", "Pass the test of thieves", "The Rogue'S Wine Cellar (15, 12)", 1, true, false, true, false, [], [], [],
            [
                new(false, false, j => j.Chest(36) ? 1 : 0),
            ]),
        new("Madman", "The Madman", "Madman_VisitTheMadman", "Visit the madman in the cellar", "Clementine", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(8182) ? 1 : 0),
                new(false, false, j => j.EventBit(267, 4) ? 1 : 0),
            ]),
        new("Madman", "The Madman", "Madman_FindTheSecondPartOfTheAmulet", "Find the second part of the amulet", "Clementine", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => !j.MadmanKilled && (j.Item(263) + j.Item(264) != 0 || j.Item(265) != 0 || j.Flag(29)) ? 1 : 0),
                new(false, false, j => j.Flag(29) || (!j.MadmanKilled && ((j.Item(263) != 0 && j.Item(264) != 0) || j.Item(265) != 0)) ? 1 : 0),
            ]),
        new("Madman", "The Madman", "Madman_UniteTheAmulet", "Have the amulet united", "Theresa", 1, false, false, true, false, [], [], [],
            [
                new(false, false, j => j.Flag(29) || (!j.MadmanKilled && j.Item(265) != 0) ? 1 : 0),
            ]),
        new("Madman", "The Madman", "Madman_GiveTheAmuletToTheMadman", "Give the amulet to the madman", "Madman", 1, true, false, true, false, [], [], [],
            [
                new(false, false, j => j.Flag(29) ? 1 : 0),
            ]),
        new("Madman", "The Madman", "Madman_KillTheMadman", "Kill the madman", "Clementine", 1, true, false, false, false, [], [], ["HideAmuletSteps"],
            [
                new(false, false, j => j.MadmanKilled ? 1 : 0),
            ]),
        new("SandrasDaughter", "Sandra's Daughter", "SandrasDaughter_GoToBurnvilleAndFindSabine", "Look for Sabine in Burnville", "Sandra", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(28) ? 1 : 0),
                new(false, false, j => j.EventBit(286, 7) ? 1 : 0),
                new(false, false, j => j.EventBit(293, 2) ? 1 : 0),
            ]),
        new("SandrasDaughter", "Sandra's Daughter", "SandrasDaughter_RescueSabine", "Rescue Sabine from Luminor", "Sabine's Diary", 1, false, false, true, false, [], [], [],
            [
                new(false, false, j => j.Flag(27) ? 1 : 0),
            ]),
        new("SandrasDaughter", "Sandra's Daughter", "SandrasDaughter_ReturnToSandra", "Return to Sandra", "Sandra", 1, true, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(27) ? 1 : 0),
                new(false, false, j => j.Flag(8181) ? 1 : 0),
            ]),
        new("TowerOfBlackMagic", "The Tower of Black Magic", "TowerOfBlackMagic_OpenTheTower", "Open the tower with the sphere", "Nelvin", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(8159) ? 1 : 0),
                new(true, false, j => j.Flag(80) ? 1 : 0),
                new(false, false, j => j.EventBit(292, 3) ? 1 : 0),
            ]),
        new("TowerOfBlackMagic", "The Tower of Black Magic", "TowerOfBlackMagic_WeakenLuminor", "Weaken Luminor with icewater", "Luminor'S Tower - 2 (7, 7)", 4, false, false, false, false, [], [], [],
            [
                new(true, true, j => (j.Flag(99) ? 1 : 0) + (j.Flag(100) ? 1 : 0) + (j.Flag(101) ? 1 : 0) + (j.Flag(102) ? 1 : 0)),
                new(false, true, j => (j.Flag(99) ? 1 : 0) + (j.Flag(100) ? 1 : 0) + (j.Flag(101) ? 1 : 0) + (j.Flag(102) ? 1 : 0)),
            ]),
        new("TowerOfBlackMagic", "The Tower of Black Magic", "TowerOfBlackMagic_DefeatLuminor", "Defeat Luminor", "Sabine", 1, true, false, false, false, [], [], ["CompleteActive:TowerOfBlackMagic_WeakenLuminor"],
            [
                new(true, false, j => j.EventBit(293, 2) ? 1 : 0),
                new(false, true, j => j.Item(315)),
                new(false, false, j => j.Flag(27) ? 1 : 0),
            ]),
        new("TowerOfBlackMagic", "The Tower of Black Magic", "TowerOfBlackMagic_FreeThePeopleOfBurnville", "Free the people of Burnville", "Sabine", 1, true, false, false, false, [], [], [],
            [
                new(true, false, j => j.EventBit(293, 2) ? 1 : 0),
                new(false, false, j => j.Flag(32) ? 1 : 0),
            ]),
        new("TowerOfBlackMagic", "The Tower of Black Magic", "TowerOfBlackMagic_TalkToCaptainTorle", "Talk to captain Torle", "Luminor'S Torture Chamber (8, 17)", 1, true, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(32) ? 1 : 0),
                new(false, false, j => j.Flag(33) ? 1 : 0),
            ]),
        new("ValdynsReturn", "Valdyn's Return", "ValdynsReturn_FindAWayHome", "Find a way to bring Valdyn home", "Valdyn", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.EventBit(296, 9) ? 1 : 0),
                new(false, false, j => j.Flag(218) && j.EventBit(296, 9) ? 1 : 0),
            ]),
        new("ValdynsReturn", "Valdyn's Return", "ValdynsReturn_UseTheYellowSphere", "Use the yellow sphere at the teleporter", "S'Krel", 1, true, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(218) && j.EventBit(296, 9) ? 1 : 0),
                new(false, false, j => j.EventBit(369, 11) ? 1 : 0),
                new(false, false, j => j.Flag(8180) ? 1 : 0),
            ]),
        new("AmbermoonPicture", "Ambermoon Picture", "AmbermoonPicture_DeliverThePicture", "Deliver the picture to Baron Karsten", "Dieter", 1, true, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(97) ? 1 : 0),
                new(false, false, j => j.Tile(427, 11, 14, 117) ? 1 : 0),
            ]),
        new("KiresLetter", "Kire's Letter", "KiresLetter_FindDorina", "Find Dorina southwest of Dor Grestin", "Kire", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(52) ? 1 : 0),
                new(false, false, j => (j.Entered(346) || j.Flag(61) || j.Flag(45)) ? 1 : 0),
            ]),
        new("KiresLetter", "Kire's Letter", "KiresLetter_ShowTheLetterToKetnar", "Show Kire's letter to Ketnar", "Leira", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(70) || j.Flag(71) ? 1 : 0),
                new(false, false, j => j.Flag(66) ? 1 : 0),
                new(false, false, j => (j.Entered(346) || j.Flag(61) || j.Flag(45)) ? 1 : 0),
            ]),
        new("KiresLetter", "Kire's Letter", "KiresLetter_GiveTheLetterToDorina", "Bring Kire's letter to Dorina", "Kire", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => (j.Entered(346) || j.Flag(61) || j.Flag(45)) ? 1 : 0),
                new(false, false, j => j.Flag(45) ? 1 : 0),
            ]),
        new("KiresLetter", "Kire's Letter", "KiresLetter_ReturnToKire", "Return to Kire", "Dorina", 1, true, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(45) ? 1 : 0),
                new(false, false, j => j.Flag(55) ? 1 : 0),
            ]),
        new("SecretsOfTheForestMoon", "Secrets of the Forest Moon", "SecretsOfTheForestMoon_AskKetnarAboutRuins", "Ask Ketnar about ruins", "Kire", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(55) ? 1 : 0),
                new(false, false, j => j.Flag(8153) ? 1 : 0),
            ]),
        new("SecretsOfTheForestMoon", "Secrets of the Forest Moon", "SecretsOfTheForestMoon_FindTheRuins", "Find the ruins", "Ketnar", 1, false, false, true, false, [], [], [],
            [
                new(false, false, j => j.Flag(219) ? 1 : 0),
            ]),
        new("SecretsOfTheForestMoon", "Secrets of the Forest Moon", "SecretsOfTheForestMoon_ExploreTheRuins", "Explore the ruins", "Ketnar", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(219) ? 1 : 0),
                new(false, true, j => j.Item(241)),
                new(false, false, j => j.Flag(8152) ? 1 : 0),
            ]),
        new("SecretsOfTheForestMoon", "Secrets of the Forest Moon", "SecretsOfTheForestMoon_FindTheMetalDoor", "Find the metal door in the mines", "Kire", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(55) ? 1 : 0),
                new(false, false, j => (j.Visited(354,16,18) || j.Visited(354,15,18)) ? 1 : 0),
            ]),
        new("SecretsOfTheForestMoon", "Secrets of the Forest Moon", "SecretsOfTheForestMoon_OpenTheMetalDoor", "Open the metal door", "Kire", 1, false, false, false, false, ["SecretsOfTheForestMoon_ExploreTheRuins"], [], [],
            [
                new(true, false, j => (j.Visited(354,16,18) || j.Visited(354,15,18)) ? 1 : 0),
                new(false, false, j => j.Tile(354, 21, 17, 119) ? 1 : 0),
            ]),
        new("SecretsOfTheForestMoon", "Secrets of the Forest Moon", "SecretsOfTheForestMoon_ExploreTheAntiqueArea", "Explore the antique area", "Kire", 1, false, false, false, false, [], [], ["Set:8151"],
            [
                new(true, false, j => j.Tile(354, 21, 17, 119) ? 1 : 0),
                new(false, true, j => j.Item(364) + j.Item(368) + j.Item(369)),
                new(false, false, j => j.Flag(8151) ? 1 : 0),
            ]),
        new("SecretsOfTheForestMoon", "Secrets of the Forest Moon", "SecretsOfTheForestMoon_CreateANavstone", "Create a navstone", "Kire", 1, true, false, true, false, [], [], [],
            [
                new(false, false, j => j.Flag(8150) ? 1 : 0),
            ]),
        new("FerrinsDaughter", "Ferrin's Daughter", "FerrinsDaughter_AskFerrinAboutHisMourning", "Ask Ferrin about his mourning", "Ferrin", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(86) ? 1 : 0),
                new(false, false, j => j.Flag(87) ? 1 : 0),
            ]),
        new("FerrinsDaughter", "Ferrin's Daughter", "FerrinsDaughter_SearchTheStorageCellar", "Search Ferrin's storage cellar", "Ferrin", 1, false, false, true, false, [], [], [],
            [
                new(false, false, j => j.Door(13) ? 1 : 0),
                new(false, false, j => j.Flag(94) ? 1 : 0),
            ]),
        new("FerrinsDaughter", "Ferrin's Daughter", "FerrinsDaughter_FindFerrinsDaughter", "Find Ferrin's daughter", "Ferrin", 1, false, false, true, false, [], [], [],
            [
                new(false, false, j => j.Flag(94) ? 1 : 0),
            ]),
        new("FerrinsDaughter", "Ferrin's Daughter", "FerrinsDaughter_ReturnToFerrin", "Return to Ferrin", "Ferrin", 1, true, false, true, false, [], [], [],
            [
                new(false, false, j => j.Flag(95) ? 1 : 0),
            ]),
        new("TheBeast", "The Beast", "TheBeast_AskNorelAboutKay", "Ask Norel about his apprentice Kay", "Norel", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(8158) ? 1 : 0),
                new(false, false, j => j.Flag(169) || j.Flag(168) ? 1 : 0),
            ]),
        new("TheBeast", "The Beast", "TheBeast_KillTheBeast", "Kill the beast in the cave in the north", "Norel", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(169) ? 1 : 0),
                new(true, false, j => j.EventBit(415, 4) ? 1 : 0),
                new(false, false, j => j.EventBit(415, 5) || j.Item(348) != 0 || j.Flag(168) ? 1 : 0),
            ]),
        new("TheBeast", "The Beast", "TheBeast_BringTheAmuletToNorel", "Bring Kay's amulet to Norel", "Norel", 1, true, false, false, false, [], [], [],
            [
                new(true, false, j => j.EventBit(415, 5) || j.Item(348) != 0 ? 1 : 0),
                new(false, false, j => j.Flag(168) ? 1 : 0),
            ]),
        new("WitchMaster", "The Witch Master", "WitchMaster_HearBralumsProblem", "Ask Bralum about the gnomes' problem", "Bralum", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(8157) ? 1 : 0),
                new(false, false, j => j.Word(81) || j.Flag(129) ? 1 : 0),
            ]),
        new("WitchMaster", "The Witch Master", "WitchMaster_FindNerasLair", "Find Nera's lair below the witch's house", "Bralum", 1, false, false, true, false, [], [], [],
            [
                new(false, false, j => j.EventBit(412, 2) || j.Item(342) != 0 || j.Flag(129) ? 1 : 0),
            ]),
        new("WitchMaster", "The Witch Master", "WitchMaster_DefeatNera", "Defeat Nera, the witch master", "Bralum", 1, false, false, true, false, [], [], [],
            [
                new(false, false, j => j.Item(342) != 0 || j.Flag(129) ? 1 : 0),
            ]),
        new("WitchMaster", "The Witch Master", "WitchMaster_ShowTheRingToBralum", "Show Nera's ring to Bralum", "Bralum", 1, true, false, false, false, [], [], [],
            [
                new(true, true, j => j.Item(342)),
                new(false, false, j => j.Flag(129) ? 1 : 0),
            ]),
        new("SansrisCurse", "Sansri's Curse", "SansrisCurse_AskPelanisAboutHisConcerns", "Ask Pelanis about his concerns", "Pelanis", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(8156) ? 1 : 0),
                new(false, false, j => j.Flag(8176) || j.EventBit(423, 5) || j.Flag(180) ? 1 : 0),
            ]),
        new("SansrisCurse", "Sansri's Curse", "SansrisCurse_DefeatSansri", "Defeat Sansri in her temple", "Pelanis", 1, false, false, true, false, [], [], [],
            [
                new(false, false, j => j.EventBit(423, 5) || j.Flag(180) ? 1 : 0),
            ]),
        new("SansrisCurse", "Sansri's Curse", "SansrisCurse_GiveSansrisBloodToPelanis", "Give Sansri's blood to Pelanis", "Pelanis", 1, true, false, false, false, [], [], [],
            [
                new(true, false, j => j.EventBit(423, 5) || j.Item(352) != 0 ? 1 : 0),
                new(false, false, j => j.Flag(180) ? 1 : 0),
            ]),
        new("Windgates", "The Windgates", "Windgates_EnterTheWindShrine", "Enter the wind shrine", "Windgate Book", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Item(339) != 0 || j.Item(340) != 0 ? 1 : 0),
                new(false, false, j => j.Door(23) ? 1 : 0),
            ]),
        new("Windgates", "The Windgates", "Windgates_CreateTheConstructionStaff", "Create the construction staff", "Windgate Book", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Door(23) ? 1 : 0),
                new(false, false, j => j.Item(321) != 0 || j.WindgateRepaired ? 1 : 0),
            ]),
        new("Windgates", "The Windgates", "Windgates_CreateTheWindChain", "Create the windchain", "Windgate Book", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Door(23) ? 1 : 0),
                new(false, true, j => j.Item(134)),
                new(false, false, j => j.Special(134) ? 1 : 0),
            ]),
        new("Windgates", "The Windgates", "Windgates_RepairTheWindgates", "Repair the destroyed windgates", "Windgate Book", 11, true, false, false, false, [], [], [],
            [
                new(true, false, j => j.Item(321) != 0 || j.WindgateRepaired ? 1 : 0),
                new(false, true, j => (j.Flag(115) ? 1 : 0) + (j.Flag(116) ? 1 : 0) + (j.Flag(117) ? 1 : 0) + (j.Flag(118) ? 1 : 0) + (j.Flag(120) ? 1 : 0) + (j.Flag(121) ? 1 : 0) + (j.Flag(122) ? 1 : 0) + (j.Flag(123) ? 1 : 0) + (j.Flag(124) ? 1 : 0) + (j.Flag(125) ? 1 : 0) + (j.Flag(126) ? 1 : 0)),
            ]),
        new("TripToGadlon", "A Trip to Gadlon", "TripToGadlon_ActivateTheTeleporter", "Activate the teleporter with the sphere", "Antique Area 4 (13, 4)", 1, false, false, false, false, [], [], [],
            [
                new(true, true, j => j.Item(365)),
                new(false, false, j => j.Flag(210) || j.Flag(170) ? 1 : 0),
            ]),
        new("TripToGadlon", "A Trip to Gadlon", "TripToGadlon_FindRinakles", "Find Rinakles, the head of the school", "Aderin", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(210) || j.Flag(170) ? 1 : 0),
                new(false, false, j => j.Flag(176) ? 1 : 0),
            ]),
        new("TripToGadlon", "A Trip to Gadlon", "TripToGadlon_AskRinaklesForTheWayHome", "Ask Rinakles for the way home", "Rinakles", 1, true, false, true, false, [], [], [],
            [
                new(false, false, j => j.Flag(177) ? 1 : 0),
            ]),
        new("DonnersMine", "Donner's Old Mine", "DonnersMine_AskBoreAboutDonner", "Ask Bore about Donner", "Bore", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(8155) ? 1 : 0),
                new(false, false, j => j.Flag(114) ? 1 : 0),
            ]),
        new("DonnersMine", "Donner's Old Mine", "DonnersMine_OpenTheEntrance", "Open the entrance on the island", "Bore", 1, false, false, true, false, [], [], [],
            [
                new(false, false, j => j.EventBit(230, 3) ? 1 : 0),
            ]),
        new("DonnersMine", "Donner's Old Mine", "DonnersMine_FindDonnersTreasures", "Find Donner's treasures", "Bore", 2, true, false, true, false, [], [], [],
            [
                new(false, true, j => (j.Chest(89) ? 1 : 0) + (j.Chest(90) ? 1 : 0)),
            ]),
        new("BrotherhoodOfTarbos", "The Brotherhood of Tarbos", "BrotherhoodOfTarbos_BringTheAmberstarToTheTemple", "Take the Amberstar to the temple", "Amberstar", 1, false, false, false, false, [], [], [],
            [
                new(true, true, j => j.Item(375)),
                new(true, false, j => j.Door(31) ? 1 : 0),
                new(false, false, j => j.Door(31) ? 1 : 0),
            ]),
        new("BrotherhoodOfTarbos", "The Brotherhood of Tarbos", "BrotherhoodOfTarbos_DefeatThornahuun", "Defeat Thornahuun", "Tarbos Coffin Hall (5, 6)", 1, true, false, false, false, [], [], [],
            [
                new(true, false, j => j.EventBit(433, 3) ? 1 : 0),
                new(false, false, j => j.EventBit(433,3) && j.Hidden(433,1) ? 1 : 0),
            ]),
    ];
    internal static readonly (int Word,string Partner,int Id,int Flag)[] KeywordSources =
        [(1,"NPC",1,8164), (3,"NPC",1,8163), (12,"NPC",12,8162), (23,"NPC",8,8161), (28,"NPC",14,8160), (53,"PartyMember",10,8159), (69,"NPC",28,8156), (78,"NPC",24,8155), (80,"NPC",25,8157), (82,"NPC",27,8158)];
    internal static readonly (int Map,int X,int Y)[] Places =
        [(346,14,4), (354,15,18), (354,16,18)];
}
