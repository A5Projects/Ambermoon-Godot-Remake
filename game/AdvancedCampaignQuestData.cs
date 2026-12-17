// Generated from the published English quest factory by tools/story/import_journal.py.
using System.Linq;
internal static class AdvancedCampaignQuestData
{
    internal static readonly CampaignStage[] Stages =
    [
        new("YourHouse", "Your House", "YourHouse_ShowTheTestamentToTheodorus", "Show the testament to Theodorus", "Theodorus", 1, false, false, false, false, [], [], [],
            [
                new(true, true, j => j.Item(206)),
                new(true, false, j => j.Flag(8170) ? 1 : 0),
                new(false, false, j => j.Flag(224) ? 1 : 0),
            ]),
        new("YourHouse", "Your House", "YourHouse_HaveTheHouseRefurbished", "Have the house refurbished", "Theodorus", 1, false, false, true, false, [], [], [],
            [
                new(false, false, j => j.Flag(225) ? 1 : 0),
            ]),
        new("YourHouse", "Your House", "YourHouse_AskGustavAboutTheodorus", "Ask Gustav about Theodorus", "Gustav", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(8169) ? 1 : 0),
                new(false, false, j => j.Flag(226) ? 1 : 0),
            ]),
        new("YourHouse", "Your House", "YourHouse_HaveAWindgateBuilt", "Have a windgate built", "Theodorus", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(225) && j.Flag(226) ? 1 : 0),
                new(false, false, j => j.Flag(227) ? 1 : 0),
            ]),
        new("YourHouse", "Your House", "YourHouse_HaveAStorageCaveDug", "Have a storage cave dug", "Theodorus", 1, false, false, true, false, [], [], [],
            [
                new(false, false, j => j.Flag(228) ? 1 : 0),
            ]),
        new("YourHouse", "Your House", "YourHouse_ExploreTheStorageCave", "Explore the storage cave", "Theodorus", 1, false, false, true, false, [], [], [],
            [
                new(false, false, j => j.EventBit(460, 19) ? 1 : 0),
            ]),
        new("YourHouse", "Your House", "YourHouse_DefeatTheGiantSpider", "Defeat the giant spider", "Theodorus", 1, true, false, true, false, [], [], [],
            [
                new(false, false, j => (j.EventBit(460,19) && j.Hidden(460,1)) || j.Item(407) != 0 ? 1 : 0),
            ]),
        new("Pets", "Pets", "Pets_FeedTheHungryTomcat", "Feed the hungry tomcat", "Kasimir", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(53) ? 1 : 0),
                new(false, false, j => !j.Hidden(273,4) ? 1 : 0),
                new(false, false, j => j.InParty(16) ? 1 : 0),
            ]),
        new("Pets", "Pets", "Pets_AdoptACat", "Adopt a cat from Ferdinand", "Ferdinand", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(8168) ? 1 : 0),
                new(false, false, j => j.Flag(230) ? 1 : 0),
            ]),
        new("Pets", "Pets", "Pets_BefriendTheCat", "Make friends with the cat", "Ferdinand", 1, false, false, true, false, [], [], [],
            [
                new(false, false, j => j.Flag(232) ? 1 : 0),
            ]),
        new("Pets", "Pets", "Pets_AdoptADog", "Adopt a dog from Ferdinand", "Ferdinand", 1, false, false, true, false, [], [], [],
            [
                new(false, false, j => j.Flag(231) ? 1 : 0),
            ]),
        new("Pets", "Pets", "Pets_BefriendTheDog", "Make friends with the dog", "Ferdinand", 1, false, false, true, false, [], [], [],
            [
                new(false, false, j => j.Flag(233) ? 1 : 0),
            ]),
        new("Pets", "Pets", "Pets_ReturnToFerdinand", "Return to Ferdinand", "Ferdinand", 1, true, false, true, false, [], [], [],
            [
                new(false, false, j => j.Flag(234) ? 1 : 0),
            ]),
        new("SeaCreatures", "The Sea Creatures", "SeaCreatures_AskCaptainTorle", "Ask captain Torle about the creatures", "Michael", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(8167) ? 1 : 0),
                new(false, false, j => j.Flag(238) ? 1 : 0),
            ]),
        new("SeaCreatures", "The Sea Creatures", "SeaCreatures_FindTheSeaCreatures", "Find the creatures in Torle's logbook", "Torle's Journal", 5, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(238) ? 1 : 0),
                new(false, true, j => (j.Flag(239) ? 1 : 0) + (j.Flag(240) ? 1 : 0) + (j.Flag(242) ? 1 : 0) + (j.Flag(243) ? 1 : 0) + (j.Flag(244) ? 1 : 0)),
            ]),
        new("SeaCreatures", "The Sea Creatures", "SeaCreatures_VisitTheMermaid", "Visit the mermaid", "Torle's Journal", 1, false, false, true, false, [], [], [],
            [
                new(false, false, j => j.EventBit(163, 1) ? 1 : 0),
            ]),
        new("SeaCreatures", "The Sea Creatures", "SeaCreatures_EnterTheEyeOfTheVortex", "Sail into the eye of the vortex", "Torle's Journal", 1, true, false, true, false, [], [], [],
            [
                new(false, false, j => j.Flag(241) ? 1 : 0),
            ]),
        new("ManyeyesCastle", "Manyeyes' Castle", "ManyeyesCastle_OpenTristansOffice", "Open Tristan's office", "Tristan", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(245) ? 1 : 0),
                new(false, false, j => j.Door(39) ? 1 : 0),
            ]),
        new("ManyeyesCastle", "Manyeyes' Castle", "ManyeyesCastle_DefeatTheGuardianOfTheUpperFloor", "Defeat the guardian of the upper floor", "Tristan", 1, false, false, true, false, [], [], [],
            [
                new(false, false, j => j.Flag(247) ? 1 : 0),
            ]),
        new("ManyeyesCastle", "Manyeyes' Castle", "ManyeyesCastle_BanishManyeyesCurse", "Banish Manyeyes' curse", "Tristan", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(247) || j.Flag(248) ? 1 : 0),
                new(false, false, j => j.Flag(249) ? 1 : 0),
            ]),
        new("ManyeyesCastle", "Manyeyes' Castle", "ManyeyesCastle_OpenTheCastle", "Open the door to the castle", "Tristan", 1, true, false, false, false, ["ManyeyesCastle_DefeatTheGuardianOfTheUpperFloor", "ManyeyesCastle_BanishManyeyesCurse"], [], [],
            [
                new(true, false, j => j.Door(39) ? 1 : 0),
                new(false, false, j => j.Flag(246) ? 1 : 0),
            ]),
        new("Gatekeepers", "The Gatekeepers of Cavetown", "Gatekeepers_BringJeffABlindBrandy", "Bring Jeff a blind brandy", "Jeff", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(8174) ? 1 : 0),
                new(true, true, j => j.Item(409)),
                new(false, false, j => j.Flag(250) ? 1 : 0),
            ]),
        new("Gatekeepers", "The Gatekeepers of Cavetown", "Gatekeepers_FindLukesTreasureMap", "Find Luke's treasure map", "Luke", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(8173) ? 1 : 0),
                new(true, true, j => j.Item(410)),
                new(false, false, j => j.Item(410) != 0 || j.Flag(251) ? 1 : 0),
            ]),
        new("Gatekeepers", "The Gatekeepers of Cavetown", "Gatekeepers_GiveTheTreasureMapToLuke", "Give the treasure map to Luke", "Luke", 1, false, false, false, false, [], [], [],
            [
                new(true, true, j => j.Item(410)),
                new(false, false, j => j.Flag(251) ? 1 : 0),
            ]),
        new("Gatekeepers", "The Gatekeepers of Cavetown", "Gatekeepers_OpenThePassageForShips", "Open the passage for ships", "Jeff", 1, true, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(250) && j.Flag(251) ? 1 : 0),
                new(false, false, j => j.EventBit(376, 11) ? 1 : 0),
            ]),
        new("MagicWord", "The Magic Word", "MagicWord_TellMilzorTheMagicWord", "Tell Milzor the magic word", "Necros", 1, true, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(8166) ? 1 : 0),
                new(false, false, j => j.Flag(307) ? 1 : 0),
            ]),
        new("GoldenArmour", "The Golden Armour", "GoldenArmour_CollectGoldenScales", "Collect golden scales", "Morgat", 7, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(285) ? 1 : 0),
                new(true, true, j => j.Item(430)),
                new(false, true, j => j.Item(430)),
                new(false, false, j => j.Flag(8175) ? 1 : 0),
            ]),
        new("GoldenArmour", "The Golden Armour", "GoldenArmour_BringTheScalesToMorgat", "Bring the scales and a chain mail to Morgat", "Morgat", 1, true, false, true, false, [], [], [],
            [
                new(false, false, j => j.Flag(8175) ? 1 : 0),
            ]),
        new("MysticCreatures", "The Mystic Creatures", "MysticCreatures_FindTheWineCellarOfCrystal", "Find the wine cellar of Crystal", "Towns Of Lyramion", 1, false, false, false, false, [], [], [],
            [
                new(true, true, j => j.Item(466)),
                new(false, false, j => j.Flag(260) ? 1 : 0),
            ]),
        new("MysticCreatures", "The Mystic Creatures", "MysticCreatures_FindTheBookOfMysticCreatures", "Find the book of mystic creatures", "Towns Of Lyramion", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(260) ? 1 : 0),
                new(false, false, j => j.Flag(268) ? 1 : 0),
            ]),
        new("MysticCreatures", "The Mystic Creatures", "MysticCreatures_CollectTheEssences", "Collect mystic creatures' essences", "Mystic Creatures", 6, true, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(268) ? 1 : 0),
                new(false, true, j => (j.Flag(262) || j.Item(438) > 0 ? 1 : 0) + (j.Flag(263) || j.Item(439) > 0 ? 1 : 0) + (j.Flag(264) || j.Item(440) > 0 ? 1 : 0) + (j.Flag(265) || j.Item(441) > 0 ? 1 : 0) + (j.Flag(266) || j.Item(442) > 0 ? 1 : 0) + (j.Flag(267) || j.Item(443) > 0 ? 1 : 0)),
            ]),
        new("SandrasBrooch", "Sandra's Brooch", "SandrasBrooch_ReturnTheBroochToSandra", "Return the brooch to Sandra", "Sandra", 1, false, false, false, false, [], [], [],
            [
                new(true, true, j => j.Item(434)),
                new(false, false, j => j.Flag(54) ? 1 : 0),
            ]),
        new("SandrasBrooch", "Sandra's Brooch", "SandrasBrooch_TransferTheEssencesIntoKasimir", "Transfer the essences into Kasimir", "Sandra", 6, true, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(54) ? 1 : 0),
                new(false, true, j => (j.Flag(262) ? 1 : 0) + (j.Flag(263) ? 1 : 0) + (j.Flag(264) ? 1 : 0) + (j.Flag(265) ? 1 : 0) + (j.Flag(266) ? 1 : 0) + (j.Flag(267) ? 1 : 0)),
            ]),
        new("Eyrie", "The Eyrie", "Eyrie_GetTheEagleKeyFromPelanis", "Get the eagle key from Pelanis", "Pelanis", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(268) && j.Flag(180) ? 1 : 0),
                new(false, false, j => j.Flag(304) ? 1 : 0),
            ]),
        new("Eyrie", "The Eyrie", "Eyrie_OpenTheEyrie", "Open the eyrie", "Pelanis", 1, false, false, true, false, [], [], [],
            [
                new(false, false, j => j.Door(48) ? 1 : 0),
            ]),
        new("Eyrie", "The Eyrie", "Eyrie_TakeLugthirsEssence", "Take Lugthir's essence", "Pelanis", 1, true, false, true, false, [], [], [],
            [
                new(false, false, j => j.EventBit(468, 2) ? 1 : 0),
            ]),
        new("BlackMountains", "The Black Mountains", "BlackMountains_FindInformationAboutPyrdacor", "Find information about Pyrdacor", "Mystic Creatures", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(268) ? 1 : 0),
                new(false, false, j => j.Flag(301) || j.Flag(302) ? 1 : 0),
            ]),
        new("BlackMountains", "The Black Mountains", "BlackMountains_GetTheKeyCrystal", "Get the key crystal", "Baron Karsten", 1, false, false, true, false, [], [], [],
            [
                new(false, false, j => j.Flag(302) ? 1 : 0),
            ]),
        new("BlackMountains", "The Black Mountains", "BlackMountains_HaveLebabChargeTheCrystal", "Have Lebab charge the crystal", "Baron Karsten", 1, false, false, true, false, [], [], [],
            [
                new(false, false, j => j.Item(426) != 0 || j.EventBit(118, 3) ? 1 : 0),
            ]),
        new("BlackMountains", "The Black Mountains", "BlackMountains_OpenTheBlackMountains", "Open the black mountains", "Baron Karsten", 1, false, false, true, false, [], [], [],
            [
                new(false, false, j => j.EventBit(118, 3) ? 1 : 0),
            ]),
        new("BlackMountains", "The Black Mountains", "BlackMountains_DefeatPyrdacor", "Defeat Pyrdacor", "Baron Karsten", 1, true, false, false, false, [], [], [],
            [
                new(true, false, j => j.EventBit(118, 3) ? 1 : 0),
                new(false, false, j => j.Flag(270) ? 1 : 0),
            ]),
        new("DesertTemple", "The Desert Temple", "DesertTemple_FindMarlaInTheDesert", "Find Marla in the desert", "Mystic Creatures", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(268) ? 1 : 0),
                new(false, false, j => j.Visited(469, 10, 9) ? 1 : 0),
            ]),
        new("DesertTemple", "The Desert Temple", "DesertTemple_SolveTheFacePuzzle", "Solve the puzzle of the face", "Mystic Creatures", 1, false, false, true, false, [], [], [],
            [
                new(false, false, j => j.Flag(286) ? 1 : 0),
            ]),
        new("DesertTemple", "The Desert Temple", "DesertTemple_AnswerTheRiddlemouths", "Answer the three riddlemouths", "Mystic Creatures", 1, false, false, true, false, [], [], [],
            [
                new(false, false, j => j.EventBit(474, 2) && j.EventBit(474, 3) && j.EventBit(474, 4) ? 1 : 0),
            ]),
        new("DesertTemple", "The Desert Temple", "DesertTemple_DefeatMarla", "Defeat Marla", "Mystic Creatures", 1, true, false, true, false, [], [], [],
            [
                new(false, false, j => j.EventBit(474, 32) ? 1 : 0),
            ]),
        new("PaladinGuild", "The Paladin Guild of Crystal", "PaladinGuild_BreakThroughTheCrackedWall", "Break through the cracked wall", "Towns Of Lyramion", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(260) ? 1 : 0),
                new(false, false, j => j.EventBit(470, 31) ? 1 : 0),
            ]),
        new("PaladinGuild", "The Paladin Guild of Crystal", "PaladinGuild_ExploreTheGuild", "Explore the guild", "Towns Of Lyramion", 1, false, false, true, false, [], [], [],
            [
                new(false, false, j => j.Flag(259) ? 1 : 0),
            ]),
        new("PaladinGuild", "The Paladin Guild of Crystal", "PaladinGuild_SummonThePaladinMaster", "Summon the paladin master", "Towns Of Lyramion", 1, false, false, true, false, [], [], [],
            [
                new(false, false, j => j.EventBit(472, 4) ? 1 : 0),
            ]),
        new("PaladinGuild", "The Paladin Guild of Crystal", "PaladinGuild_DefeatThePaladinMaster", "Defeat the paladin master", "Towns Of Lyramion", 1, false, false, true, false, [], [], [],
            [
                new(false, false, j => j.EventBit(472,4) && j.Hidden(472,20) ? 1 : 0),
            ]),
        new("PaladinGuild", "The Paladin Guild of Crystal", "PaladinGuild_OpenTheExitOfTheGuild", "Open the exit of the guild", "Towns Of Lyramion", 1, false, false, true, false, [], [], [],
            [
                new(false, false, j => j.Flag(261) ? 1 : 0),
            ]),
        new("PaladinGuild", "The Paladin Guild of Crystal", "PaladinGuild_TakeGunbarsEssence", "Take Gunbar's essence", "Mystic Creatures", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(268) ? 1 : 0),
                new(false, false, j => j.Flag(400) ? 1 : 0),
            ]),
        new("PaladinGuild", "The Paladin Guild of Crystal", "PaladinGuild_FindFargonsEssence", "Find Fargon's essence", "Mystic Creatures", 1, true, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(268) ? 1 : 0),
                new(false, false, j => j.Item(442) != 0 || j.Chest(181) || j.Flag(266) ? 1 : 0),
            ]),
        new("IsdirsTrials", "Isdir, the Water Elemental", "IsdirsTrials_SearchForIsdirInTheVortex", "Search for Isdir in the vortex", "Jeff", 1, false, false, false, false, ["SeaCreatures_VisitTheMermaid"], [], [],
            [
                new(true, false, j => j.Flag(268) ? 1 : 0),
                new(false, false, j => j.Flag(305) ? 1 : 0),
            ]),
        new("IsdirsTrials", "Isdir, the Water Elemental", "IsdirsTrials_MeetIsdirAtNight", "Meet Isdir at the northern beach at night", "Jeff", 1, false, false, true, false, [], [], [],
            [
                new(false, false, j => j.EventBit(370, 14) ? 1 : 0),
            ]),
        new("IsdirsTrials", "Isdir, the Water Elemental", "IsdirsTrials_BringGoldenWater", "Bring golden water to the crystal", "Isdir'S Cave (7, 4)", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(291) ? 1 : 0),
                new(false, false, j => j.Flag(287) ? 1 : 0),
            ]),
        new("IsdirsTrials", "Isdir, the Water Elemental", "IsdirsTrials_BringARestlessSoul", "Bring a restless soul to the crystal", "Isdir'S Cave (7, 4)", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(292) ? 1 : 0),
                new(false, false, j => j.Flag(288) ? 1 : 0),
            ]),
        new("IsdirsTrials", "Isdir, the Water Elemental", "IsdirsTrials_BringAPoisonousSnake", "Bring a poisonous snake to the crystal", "Isdir'S Cave (7, 4)", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(293) ? 1 : 0),
                new(false, false, j => j.Flag(289) ? 1 : 0),
            ]),
        new("IsdirsTrials", "Isdir, the Water Elemental", "IsdirsTrials_BringTheBlueCrystal", "Bring the blue crystal to the ice crystal", "Isdir'S Cave (7, 4)", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(294) ? 1 : 0),
                new(false, false, j => j.Flag(290) ? 1 : 0),
            ]),
        new("IsdirsTrials", "Isdir, the Water Elemental", "IsdirsTrials_ReceiveIsdirsEssence", "Receive Isdir's essence", "Isdir'S Cave (7, 4)", 1, true, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(287) && j.Flag(288) && j.Flag(289) && j.Flag(290) ? 1 : 0),
                new(false, false, j => j.Flag(298) ? 1 : 0),
            ]),
        new("WaspsNest", "The Wasps' Nest", "WaspsNest_TalkToKetnarInDorGrestin", "Talk to Ketnar in Dor Grestin", "Ketnar", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(320) ? 1 : 0),
                new(false, false, j => j.Flag(321) ? 1 : 0),
            ]),
        new("WaspsNest", "The Wasps' Nest", "WaspsNest_AskFeldrarAboutWasps", "Ask Feldrar about wasps", "Ketnar", 1, false, false, true, false, [], [], [],
            [
                new(false, false, j => j.Flag(350) ? 1 : 0),
            ]),
        new("WaspsNest", "The Wasps' Nest", "WaspsNest_DefeatTheWaspQueen", "Defeat the wasp queen", "Ketnar", 1, false, false, true, false, [], [], [],
            [
                new(false, false, j => j.Hidden(379,1) ? 1 : 0),
            ]),
        new("WaspsNest", "The Wasps' Nest", "WaspsNest_ReportToKetnar", "Report to Ketnar", "Ketnar", 1, true, false, true, false, [], [], [],
            [
                new(false, false, j => j.Flag(395) ? 1 : 0),
            ]),
        new("DorinasRing", "Dorina's Wedding Ring", "DorinasRing_FindDorinasWeddingRing", "Find Dorina's wedding ring", "Dorina", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(397) ? 1 : 0),
                new(false, false, j => j.Item(522) != 0 || j.Flag(398) ? 1 : 0),
            ]),
        new("DorinasRing", "Dorina's Wedding Ring", "DorinasRing_ReturnTheRingToDorina", "Return the ring to Dorina", "Dorina", 1, true, false, false, false, [], [], [],
            [
                new(true, true, j => j.Item(522)),
                new(false, false, j => j.Flag(398) ? 1 : 0),
            ]),
        new("SapphireThistles", "Sapphire Thistles", "SapphireThistles_PickSapphireThistles", "Pick sapphire thistles", "Brogat", 5, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(352) ? 1 : 0),
                new(false, true, j => j.Item(490)),
                new(false, false, j => j.Flag(8172) ? 1 : 0),
            ]),
        new("SapphireThistles", "Sapphire Thistles", "SapphireThistles_BringTheThistlesToBrogat", "Bring five sapphire thistles to Brogat", "Brogat", 1, true, false, true, false, [], [], [],
            [
                new(false, false, j => j.Flag(8172) ? 1 : 0),
            ]),
        new("AncientVault", "The Ancient Vault", "AncientVault_PlaceTheAncientBook", "Place the ancient book on the pedestal", "Ancient Vault (11, 14)", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Hidden(379,1) ? 1 : 0),
                new(true, true, j => j.Item(362)),
                new(false, false, j => j.Flag(328) ? 1 : 0),
            ]),
        new("AncientVault", "The Ancient Vault", "AncientVault_PassTheTrials", "Pass the trials of the vault", "Ancient Vault (11, 14)", 3, false, false, true, false, [], [], [],
            [
                new(false, true, j => (j.Flag(344) ? 1 : 0) + (j.Flag(345) ? 1 : 0) + (j.Flag(346) ? 1 : 0)),
            ]),
        new("AncientVault", "The Ancient Vault", "AncientVault_ReceiveTheGuardiansReward", "Receive the reward of the guardian", "Ancient Vault (11, 14)", 1, true, false, true, false, [], [], [],
            [
                new(false, false, j => j.Flag(347) ? 1 : 0),
            ]),
        new("UnknownWorld", "The Unknown World", "UnknownWorld_ActivateTheTeleporter", "Activate the teleporter with the sphere", "Ancient Vault (17, 4)", 1, false, false, false, false, [], [], [],
            [
                new(true, true, j => j.Item(488)),
                new(false, false, j => j.Flag(355) || j.Flag(356) ? 1 : 0),
            ]),
        new("UnknownWorld", "The Unknown World", "UnknownWorld_MeetSheera", "Meet Sheera", "Ancient Vault (17, 4)", 1, false, false, true, false, [], [], [],
            [
                new(false, false, j => j.Flag(356) ? 1 : 0),
            ]),
        new("UnknownWorld", "The Unknown World", "UnknownWorld_CollectTriis", "Collect ten triis", "Sheera", 10, false, false, true, false, [], [], [],
            [
                new(false, true, j => j.Item(493) + j.Item(494)),
                new(false, false, j => j.Hidden(382,1) ? 1 : 0),
            ]),
        new("UnknownWorld", "The Unknown World", "UnknownWorld_ChargeTheTriis", "Charge the triis", "Sheera", 1, false, false, true, false, [], [], [],
            [
                new(false, false, j => (j.Item(494)) >= 10 ? 1 : 0),
                new(false, false, j => j.Hidden(382,1) ? 1 : 0),
            ]),
        new("UnknownWorld", "The Unknown World", "UnknownWorld_ReturnToLyramion", "Return to Lyramion", "Sheera", 1, true, false, true, false, [], [], [],
            [
                new(false, false, j => j.Hidden(382,1) ? 1 : 0),
            ]),
        new("GralTemple", "The Gral Temple", "GralTemple_AskMelvinAboutHisFamily", "Ask Melvin about his family", "Melvin", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(8165) ? 1 : 0),
                new(false, false, j => j.Flag(310) || j.EventBit(183, 1) ? 1 : 0),
            ]),
        new("GralTemple", "The Gral Temple", "GralTemple_SayGralAtNight", "Say GRAL in front of the mountains at night", "Melvin", 1, false, false, true, false, [], [], [],
            [
                new(false, false, j => j.EventBit(183, 1) ? 1 : 0),
            ]),
        new("GralTemple", "The Gral Temple", "GralTemple_OpenTheInnerDoor", "Open the inner door of the temple", "Lyramion (36, 20)", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.EventBit(183, 1) ? 1 : 0),
                new(false, false, j => j.Door(52) ? 1 : 0),
                new(false, false, j => j.EventBit(475, 25) ? 1 : 0),
            ]),
        new("GralTemple", "The Gral Temple", "GralTemple_PlaceTheHeavyStoneOnTheAltar", "Place the heavy stone on the altar", "Lyramion (36, 20)", 1, false, false, true, false, [], [], [],
            [
                new(false, false, j => j.EventBit(475, 29) ? 1 : 0),
            ]),
        new("GralTemple", "The Gral Temple", "GralTemple_DefeatDiokhar", "Defeat Diokhar", "Lyramion (36, 20)", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.EventBit(475, 29) || j.Flag(315) ? 1 : 0),
                new(false, false, j => j.EventBit(475, 36) ? 1 : 0),
            ]),
        new("GralTemple", "The Gral Temple", "GralTemple_FindMelvinsRemains", "Find the remains of Melvin's ancestor", "Melvin", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.EventBit(183, 1) ? 1 : 0),
                new(false, false, j => j.Item(483) != 0 || j.Flag(322) ? 1 : 0),
            ]),
        new("GralTemple", "The Gral Temple", "GralTemple_BringTheNecklaceToMelvin", "Bring the emerald necklace to Melvin", "Melvin", 1, true, false, false, false, [], [], [],
            [
                new(true, true, j => j.Item(483)),
                new(false, false, j => j.Flag(322) ? 1 : 0),
            ]),
        new("MysticTower", "The Mystic Tower", "MysticTower_VisitThePond", "Visit the pond west of Illien", "Targor's Notes", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Item(507) != 0 ? 1 : 0),
                new(false, false, j => j.EventBit(85, 1) ? 1 : 0),
            ]),
        new("MysticTower", "The Mystic Tower", "MysticTower_VisitTheLonelyTree", "Visit the lonely tree", "Targor's Notes", 1, false, false, true, false, [], [], [],
            [
                new(false, false, j => j.EventBit(102, 1) ? 1 : 0),
            ]),
        new("MysticTower", "The Mystic Tower", "MysticTower_VisitTheMountains", "Visit the mountain pass", "Targor's Notes", 1, false, false, true, false, [], [], [],
            [
                new(false, false, j => j.EventBit(134, 1) ? 1 : 0),
            ]),
        new("MysticTower", "The Mystic Tower", "MysticTower_EnterTheMysticTower", "Enter the mystic tower", "Targor's Notes", 1, false, false, true, false, [], [], [],
            [
                new(false, false, j => j.EventBit(478, 2) ? 1 : 0),
            ]),
        new("MysticTower", "The Mystic Tower", "MysticTower_PassTheTestOfHighMysticism", "Pass the test of high mysticism", "Targor's Notes", 1, true, false, true, false, [], [], [],
            [
                new(false, false, j => j.Flag(371) ? 1 : 0),
                new(false, false, j => j.EventBit(478, 18) ? 1 : 0),
            ]),
        new("MasterThief", "The Highest Thieves' Test", "MasterThief_HelpAmanAgainstTheKnights", "Help Aman against the knights", "Aman", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(376) ? 1 : 0),
                new(false, false, j => j.Flag(375) ? 1 : 0),
            ]),
        new("MasterThief", "The Highest Thieves' Test", "MasterThief_MeetAmanInTheThievesGuild", "Meet Aman in the thieves' guild", "Aman", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(375) ? 1 : 0),
                new(false, false, j => j.Flag(377) ? 1 : 0),
            ]),
        new("MasterThief", "The Highest Thieves' Test", "MasterThief_SolveTheBarrelRiddle", "Solve the riddle of the barrels", "Aman", 1, false, false, true, false, [], [], [],
            [
                new(false, false, j => j.Flag(391) ? 1 : 0),
            ]),
        new("MasterThief", "The Highest Thieves' Test", "MasterThief_ShowTheCloakToAman", "Show the stealth cloak to Aman", "Aman", 1, false, false, true, false, [], [], [],
            [
                new(false, false, j => j.Flag(380) ? 1 : 0),
            ]),
        new("MasterThief", "The Highest Thieves' Test", "MasterThief_PassTheTestOfStealth", "Pass the test of stealth", "Aman", 1, false, false, true, false, [], [], [],
            [
                new(false, false, j => !j.Hidden(265,20) ? 1 : 0),
            ]),
        new("MasterThief", "The Highest Thieves' Test", "MasterThief_TalkToAman", "Talk to Aman", "Aman", 1, true, false, true, false, [], [], [],
            [
                new(false, false, j => j.Flag(378) ? 1 : 0),
            ]),
        new("DrelbsSearch", "Drelb's Search", "DrelbsSearch_DefeatTheMonstersInTheMine", "Defeat the monsters in the gnome mine", "Drelb", 1, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(362) ? 1 : 0),
                new(false, false, j => j.Flag(369) || Enumerable.Range(2, 4).All(slot => j.Hidden(409,slot)) ? 1 : 0),
            ]),
        new("DrelbsSearch", "Drelb's Search", "DrelbsSearch_AskDrelbAboutHisSearch", "Ask Drelb about his search", "Drelb", 1, false, false, true, false, [], [], [],
            [
                new(false, false, j => j.Flag(369) ? 1 : 0),
            ]),
        new("DrelbsSearch", "Drelb's Search", "DrelbsSearch_FindTheHidingPlaces", "Find Drelb's hiding places", "Drelb", 6, false, false, false, false, [], [], [],
            [
                new(true, false, j => j.Flag(369) ? 1 : 0),
                new(false, true, j => (j.Flag(364) ? 1 : 0) + (j.Flag(365) ? 1 : 0) + (j.Flag(366) ? 1 : 0) + (j.Flag(367) ? 1 : 0) + (j.Flag(368) ? 1 : 0) + (j.Flag(363) ? 1 : 0) + j.Item(496)),
            ]),
        new("DrelbsSearch", "Drelb's Search", "DrelbsSearch_GiveTheCertificateToDrelb", "Give the certificate to Drelb", "Drelb", 1, true, false, false, false, [], [], [],
            [
                new(true, true, j => j.Item(496)),
                new(false, false, j => j.Flag(363) ? 1 : 0),
            ]),
    ];
    internal static readonly (int Word,string Partner,int Id,int Flag)[] KeywordSources =
        [(17,"NPC",40,8168), (115,"NPC",37,8170), (115,"NPC",45,8170), (121,"NPC",19,8167), (127,"NPC",45,8169), (144,"NPC",26,8166), (146,"NPC",47,8165)];
    internal static readonly (int Map,int X,int Y)[] Places =
        [(469,10,9)];
}
