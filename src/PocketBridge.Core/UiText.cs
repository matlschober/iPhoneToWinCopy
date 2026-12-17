using System.Globalization;

namespace PocketBridge;

public sealed partial class UiText
{
    public const string Automatic = "auto";
    public static UiText German { get; } = new("de");
    public static UiText English { get; } = new("en");
    private static UiText _desktop = German;
    public static UiText Desktop => Volatile.Read(ref _desktop);

    public string Language { get; }
    public CultureInfo Culture { get; }

    private UiText(string language)
    {
        Language = language;
        Culture = CultureInfo.GetCultureInfo(language == "de" ? "de-DE" : "en-US");
    }

    public static string Normalize(string? preference) => preference is "de" or "en" ? preference : Automatic;
    public static UiText ForLanguageTag(string tag) => ReceiptSpeech.LanguageCode(tag) == "de" ? German : English;
    public static UiText ForPreference(string preference) => ForLanguageTag(ReceiptSpeech.ResolveLanguageTag(preference));
    public static void SetDesktopLanguage(string preference) => Volatile.Write(ref _desktop, ForPreference(preference));
    public static string LanguageName(string tag) => T(ReceiptSpeech.LanguageCode(tag) == "de" ? "German" : "English");

    public string this[string key] => Language == "de" ? Strings[key].German : Strings[key].English;
    public string Format(string key, params object?[] args) => string.Format(Culture, this[key], args);
    public static string T(string key) => Desktop[key];
    public static string T(string key, params object?[] args) => Desktop.Format(key, args);

    public IEnumerable<KeyValuePair<string, string>> Resources()
    {
        foreach (var key in Strings.Keys) yield return new($"Ui.{key}", this[key]);
    }
}
