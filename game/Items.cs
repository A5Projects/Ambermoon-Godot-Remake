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
    internal static int FoodWeight=>CampaignEdition.Advanced ? 25 : 250;
    internal static int GoldWeight=>CampaignEdition.Advanced ? 1 : 5;
    internal static int CarryGramsPerStrength=>CampaignEdition.Advanced ? 2000 : 1000;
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
    internal static string Title(string label)
    {
        string result=GameText.Culture.TextInfo.ToTitleCase(label.ToLowerInvariant());
        result=System.Text.RegularExpressions.Regex.Replace(result,@"\b(Ii|Iii|Iv|Vi|Vii|Viii)\b",m=>m.Value.ToUpperInvariant());
        return GameText.German ? System.Text.RegularExpressions.Regex.Replace(result,
            @"(?<=\s)(?:Der|Die|Das|Den|Dem|Des|Von|Vom|Zum|Zur|Am|Im|In|Und|Zu|Auf|Mit)(?=\s)",
            match=>match.Value.ToLowerInvariant()) : result;
    }
}
