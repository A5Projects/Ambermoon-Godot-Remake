using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using Godot;

internal sealed record ItemDefinition(int Id, string Name, string Type, string EquipmentSlot, int GraphicIndex,
    int Hands, int Fingers, int Damage, int Defense, int Hp, int Sp, int Price, int Weight,
    int Flags, int DefaultSlotFlags, int Classes, int Genders, int InitialCharges, string? ReadText,string? SpellSchool,int SpellIndex,int MaxCharges=0)
{
    internal string Title => Items.Title(Name);
    internal bool DestroyedOnUse => (Flags & 16) != 0;
    internal bool Stackable => (Flags & 4) != 0;
    internal bool Saleable => (Flags & 2) != 0 && Price >= 9;
    internal string Kind => GameText.T(Type switch {
        "CloseRangeWeapon" => "Melee weapon", "LongRangeWeapon" => "Ranged weapon",
        "NormalItem" => "Supplies", "MagicalItem" => "Magic item", "TextScroll" => "Document",
        "SpellScroll" => "Spell scroll", "SpecialItem" => "Special item",
        "Headgear" => "Headgear", "Footgear" => "Footgear", "Gem" => "Gem",
        "Tool" => "Tool", "Transportation" => "Transportation", "Condition" => "Condition",
        _ => Type
    });
}

internal sealed record InventoryHero(string Name, string Class, string Gender, string Race, int Level,
    int Age, int Hp, int MaxHp, int Sp, int MaxSp, int Gold, int Food, int Exp, int Slp, int Tp,
    int BaseDamage, int BaseDefense, Dictionary<string,int> Attributes, int[][] Inventory,
    Dictionary<string,int[]> Equipment);
internal sealed record InventoryStore(string Name, bool Library, int Image, int[][] Slots);
internal sealed record InventoryChest(int Gold, int Food, int[][] Slots);
internal sealed record FoodDealer(string Name,int Cost);
internal sealed record InventoryCatalog(ItemDefinition[] Items, InventoryHero Hero,
    Dictionary<int,InventoryStore> Shops, Dictionary<int,InventoryChest> Chests,Dictionary<int,FoodDealer> FoodDealers);

internal static class Items
{
    internal static Func<CombatDifficulty>? DifficultyProvider { get; set; }
    internal static int FoodWeight=>CampaignEdition.Advanced ? 25 : 250;
    internal static int GoldWeight=>CampaignEdition.Advanced ? 1 : 5;
    internal static int CarryGramsPerStrengthFor(CombatDifficulty difficulty)=>difficulty switch
    {
        CombatDifficulty.Story => 2000,
        CombatDifficulty.Hard => 500,
        _ => 1000
    };
    internal static int CarryGramsPerStrength=>CarryGramsPerStrengthFor(DifficultyProvider?.Invoke() ?? CombatDifficulty.Original);
    internal const string Art = "res://art/inventory/";
    static readonly EditionResource<InventoryCatalog> CachedCatalog=new(()=>JsonSerializer.Deserialize<InventoryCatalog>(
        FileAccess.GetFileAsString(CampaignEdition.TextPath(Art + "catalog.json")), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
        ?? throw new InvalidOperationException("Missing campaign inventory records"));
    internal static InventoryCatalog Catalog=>CachedCatalog.Value;
    static readonly EditionResource<Dictionary<int,ItemDefinition>> CachedById=new(()=>Catalog.Items.ToDictionary(i => i.Id));
    private static Dictionary<int,ItemDefinition> ById=>CachedById.Value;
    internal static IReadOnlyList<ItemDefinition> All => Catalog.Items;
    internal static bool Exists(int id) => ById.ContainsKey(id);
    internal static ItemDefinition Get(int id) => ById[id];

    /// <summary>
    /// Canonical Ambermoon classic item break chance (per 1,000 eligible checks) extracted from
    /// Original 1.22 and Advanced 1.33 Objects.amb (Item.CanBreak &amp; Item.BreakChance).
    /// </summary>
    internal static int ClassicBreakChance(int itemId)
    {
        if (!Exists(itemId)) return 0;
        var def = Get(itemId);
        // Matches Ambermoon.Data.Item.CanBreak: excludes Indestructible (32), DestroyAfterUsage (16), Stackable (4).
        if ((def.Flags & (32 | 16 | 4)) != 0) return 0;
        if (def.Type is not ("CloseRangeWeapon" or "LongRangeWeapon" or "Armor" or "Shield" or "Tool" or "NormalItem" or "TextScroll"))
            return 0;
        return itemId switch
        {
            142 => 50, // Pick-Axe
            143 => 50, // Shovel
            165 => 35, // Clothes
            166 => 15, // Robe
            167 => 10, // Leather
            168 => 8,  // Padded Leather
            169 => 5,  // Iron-Clad Leather
            170 => 3,  // Chain-Mail Shirt
            177 => 15, // Buckler
            178 => 10, // Round Shield
            179 => 5,  // Small Shield
            180 => 2,  // Large Shield
            181 => 35, // Knife
            182 => 25, // Dagger
            183 => 8,  // Shortsword
            184 => 5,  // Longsword
            188 => 40, // Quarterstaff
            189 => 50, // Club
            190 => 25, // Flail
            191 => 10, // Mace
            192 => 15, // Morning Star
            193 => 8,  // Warhammer
            194 => 15, // Axe
            195 => 5,  // Battle-Axe
            196 => 10, // Trident
            197 => 12, // Whip
            198 => 10, // Sling
            199 => 8,  // Shortbow
            200 => 5,  // Longbow
            201 => 2,  // Crossbow
            237 => 5,  // Necromancer Dagger
            262 => 8,  // Old Robe
            276 => CampaignEdition.Advanced ? 5 : 8, // Firebrand
            277 => 8,  // Target Bow
            285 => 5,  // Throwing Sickle
            286 => 2,  // Mage's Robe
            350 => 1,  // Elfbow
            351 => 3,  // Magic Throwing-Axe
            476 => 50, // Dowsing Rod (Advanced)
            498 => 2,  // Dwarven Shield (Advanced)
            _ => 0
        };
    }

    internal static int ScaledBreakChance(int itemId, CombatDifficulty difficulty)
    {
        int classic = ClassicBreakChance(itemId);
        if (classic <= 0) return 0;
        return difficulty switch
        {
            CombatDifficulty.Story => 0,
            CombatDifficulty.Hard => classic / 2,
            _ => classic / 4
        };
    }
    internal static string Title(string label)
    {
        string result=GameText.Culture.TextInfo.ToTitleCase(label.ToLowerInvariant());
        result=System.Text.RegularExpressions.Regex.Replace(result,@"\b(Ii|Iii|Iv|Vi|Vii|Viii)\b",m=>m.Value.ToUpperInvariant());
        return GameText.German ? System.Text.RegularExpressions.Regex.Replace(result,
            @"(?<=\s)(?:Der|Die|Das|Den|Dem|Des|Von|Vom|Zum|Zur|Am|Im|In|Und|Zu|Auf|Mit)(?=\s)",
            match=>match.Value.ToLowerInvariant()) : result;
    }
}
