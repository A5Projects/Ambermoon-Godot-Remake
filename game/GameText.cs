using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using Godot;

internal enum GameLanguage { English, German }

internal static class GameText
{
    const string Preference = "user://language.cfg";
    static readonly Lazy<Dictionary<string,string>> GermanStrings = new(() =>
        JsonSerializer.Deserialize<Dictionary<string,string>>(FileAccess.GetFileAsString("res://locale/de.json"))!);

    internal static GameLanguage Language { get; private set; }
    internal static bool German => Language == GameLanguage.German;
    internal static CultureInfo Culture => German ? CultureInfo.GetCultureInfo("de-DE") : CultureInfo.InvariantCulture;

    internal static GameLanguage? Parse(string? code) => code switch { "de" => GameLanguage.German, "en" => GameLanguage.English, _ => null };
    internal static GameLanguage Preferred()
    {
        using var config = new ConfigFile();
        return config.Load(Preference) == Error.Ok ? Parse(config.GetValue("language","code","en").AsString()) ?? GameLanguage.English
            : GameLanguage.English;
    }

    internal static void Select(GameLanguage language,bool remember = false)
    {
        Language = language;
        string code = German ? "de" : "en";
        TranslationServer.SetLocale(code);
        if (!remember) return;
        using var config = new ConfigFile();
        config.SetValue("language","code",code);
        if (config.Save(Preference) != Error.Ok) GD.PushWarning("Could not save the language preference.");
    }

    internal static string T(string text)
    {
        if (!German || text.Length == 0) return text;
        if (GermanStrings.Value.TryGetValue(text,out var translated)) return translated;
        // A handful of labels append a keyboard shortcut to the same caption.
        int shortcut=text.IndexOf("   ",StringComparison.Ordinal);
        return shortcut>0 && GermanStrings.Value.TryGetValue(text[..shortcut],out translated)
            ? translated+text[shortcut..] : text;
    }

    internal static string F(FormattableString text) => string.Format(Culture,T(text.Format),text.GetArguments());
    internal static string Conditions(CombatCondition conditions) =>
        string.Join(", ",conditions.ToString().Split(", ").Select(T));
}
