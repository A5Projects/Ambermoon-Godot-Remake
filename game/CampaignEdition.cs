using System;

internal static class CampaignEdition
{
    internal static bool Advanced { get; private set; }
    internal static bool German => Advanced && GameText.German;
    internal static string SaveFolder => Advanced ? German ? "advanced_german" : "advanced_english" : "english";
    internal const string GermanArt = "res://art/advanced/german/";
    internal static event Action? Changed;

    internal static void Select(bool advanced)
    {
        if (Advanced == advanced) return;
        Advanced = advanced;
        Changed?.Invoke();
    }

    internal static string Path(string original)
    {
        const string prefix = "res://art/";
        return Advanced && original.StartsWith(prefix,StringComparison.Ordinal)
            ? prefix + "advanced/" + original[prefix.Length..] : original;
    }

    internal static string TextPath(string original) => German ? GermanArt+original["res://art/".Length..] : Path(original);

    // Native decode runs synchronously on the game thread. The live scene and
    // its textures keep their campaign while we read the Classic record tables.
    internal static T ReadOriginal<T>(Func<T> read)
    {
        bool saved=Advanced;
        Advanced=false;
        try { return read(); }
        finally { Advanced=saved; }
    }
}
