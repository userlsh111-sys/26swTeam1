using System;
using System.Collections.Generic;
using UnityEngine;

public enum GameLanguage { Korean = 0, English = 1 }

// Central Korean / English text lookup for all UI.
//
//  * Translations live in ONE data file: Assets/DanceGame/Resources/Localization/UIStrings.txt
//    (tab-separated:  key <TAB> Korean <TAB> English). Story dialogue keeps its two languages
//    inside the story scripts ("한국어 | English"), and StoryDirector picks the right one.
//  * Localization.Get("menu.start") returns the text for the current language.
//  * Localization.Language = GameLanguage.English switches immediately, saves the choice
//    (PlayerPrefs) and raises Changed so every LocalizedText / UI script refreshes.
//  * Default language: Korean.
public static class Localization
{
    public const string PrefKey = "settings.language";
    const string TablePath = "Localization/UIStrings";

    static Dictionary<string, string[]> table;
    static GameLanguage language;
    static bool loaded;
    static readonly HashSet<string> reportedMissing = new HashSet<string>();

    public static event Action Changed;

    public static GameLanguage Language
    {
        get { EnsureLoaded(); return language; }
        set
        {
            EnsureLoaded();
            if (language == value) return;
            language = value;
            PlayerPrefs.SetInt(PrefKey, (int)value);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
    }

    public static bool IsKorean => Language == GameLanguage.Korean;

    // Text for the current language. Missing key -> fallback (or the key itself) and a single warning.
    public static string Get(string key, string fallback = null)
    {
        EnsureLoaded();
        if (string.IsNullOrEmpty(key)) return fallback ?? "";
        if (table.TryGetValue(key, out string[] values))
        {
            string v = values[(int)language];
            if (!string.IsNullOrEmpty(v)) return v;
            v = values[(int)GameLanguage.English];
            if (!string.IsNullOrEmpty(v)) return v;
        }
        if (reportedMissing.Add(key))
            Debug.LogWarning("Localization: no text for key '" + key + "' (" + language + ").");
        return fallback ?? key;
    }

    public static bool Has(string key) { EnsureLoaded(); return key != null && table.ContainsKey(key); }

    // Picks between the two halves of a story line ("한국어 | English").
    public static string Pick(string korean, string english)
    {
        if (IsKorean) return string.IsNullOrEmpty(korean) ? english ?? "" : korean;
        return string.IsNullOrEmpty(english) ? korean ?? "" : english;
    }

    static void EnsureLoaded()
    {
        if (loaded) return;
        loaded = true;
        table = new Dictionary<string, string[]>();
        TextAsset asset = Resources.Load<TextAsset>(TablePath);
        if (asset == null) Debug.LogError("Localization: Resources/" + TablePath + ".txt not found.");
        else Parse(asset.text);
        language = (GameLanguage)Mathf.Clamp(PlayerPrefs.GetInt(PrefKey, (int)GameLanguage.Korean), 0, 1);
    }

    static void Parse(string text)
    {
        string[] lines = text.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].TrimEnd('\r');
            if (line.Length == 0 || line.StartsWith("#")) continue;
            string[] cols = line.Split('\t');
            if (cols.Length < 3) { Debug.LogWarning("Localization: line " + (i + 1) + " needs key<TAB>Korean<TAB>English."); continue; }
            table[cols[0].Trim()] = new[] { Unescape(cols[1]), Unescape(cols[2]) };
        }
    }

    static string Unescape(string s) => s.Replace("\\n", "\n").Replace("\\t", "\t");

    // Enter Play Mode Options keep static state between plays: start each play fresh.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        loaded = false;
        table = null;
        Changed = null;
        reportedMissing.Clear();
    }
}
