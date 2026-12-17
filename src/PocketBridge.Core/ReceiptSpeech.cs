using System.Globalization;
using System.Runtime.InteropServices;

namespace PocketBridge;

public sealed record TransferReceipt(int Count, long TotalBytes, bool IsPartial = false)
{
    public long? TextCharacterCount { get; init; }
}
public sealed record SpeechVoice(string Name, string[] Languages);
public sealed record SpeechSelection(int Index, string Language, string Name);

public static class ReceiptSpeech
{
    public const string AutomaticLanguage = "auto";

    private static readonly (decimal Scale, string GermanSingular, string GermanPlural, string English)[] CharacterCountUnits =
    [
        (1_000_000_000_000_000_000m, "Trillion", "Trillionen", "quintillion"),
        (1_000_000_000_000_000m, "Billiarde", "Billiarden", "quadrillion"),
        (1_000_000_000_000m, "Billion", "Billionen", "trillion"),
        (1_000_000_000m, "Milliarde", "Milliarden", "billion"),
        (1_000_000m, "Million", "Millionen", "million")
    ];

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetUserPreferredUILanguages(uint flags, out uint count, [Out] char[]? languages, ref uint size);

    public static string WindowsLanguage()
    {
        if (!OperatingSystem.IsWindows()) return SystemLanguage();
        uint size = 0;
        if (GetUserPreferredUILanguages(8, out _, null, ref size) && size is > 1 and < 65536)
        {
            var buffer = new char[size];
            if (GetUserPreferredUILanguages(8, out _, buffer, ref size))
                return new string(buffer).Split('\0', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? CultureInfo.CurrentUICulture.Name;
        }
        return string.IsNullOrWhiteSpace(CultureInfo.CurrentUICulture.Name) ? "en-US" : CultureInfo.CurrentUICulture.Name;
    }
    public static string SystemLanguage()
    {
        if (OperatingSystem.IsWindows()) return WindowsLanguage();
        foreach (var variable in new[] { "LANGUAGE", "LC_ALL", "LC_MESSAGES", "LANG" })
        {
            var value = Environment.GetEnvironmentVariable(variable)?.Split(':')[0].Split('.')[0].Split('@')[0].Replace('_', '-');
            if (string.IsNullOrEmpty(value) || value is "C" or "POSIX") continue;
            try { return CultureInfo.GetCultureInfo(value).Name; } catch (CultureNotFoundException) { }
        }
        return string.IsNullOrWhiteSpace(CultureInfo.CurrentUICulture.Name) ? "en-US" : CultureInfo.CurrentUICulture.Name;
    }
    public static string ResolveLanguageTag(string preference) => preference is "de" or "en" ? preference : SystemLanguage();

    public static string LanguageCode(string languageTag) => languageTag.Split('-')[0].Equals("de", StringComparison.OrdinalIgnoreCase) ? "de" : "en";

    public static string LanguageName(string languageTag) => LanguageCode(languageTag) == "de" ? "Deutsch" : "Englisch";

    public static SpeechSelection? SelectVoice(string languageTag, IReadOnlyList<SpeechVoice> voices, bool allowEnglishFallback = true)
    {
        var language = LanguageCode(languageTag);
        var preferredLanguages = language == "de" && allowEnglishFallback ? new[] { "de", "en" } : new[] { language };
        foreach (var wanted in preferredLanguages)
        {
            var exact = Enumerable.Range(0, voices.Count).FirstOrDefault(i => voices[i].Languages.Contains(languageTag, StringComparer.OrdinalIgnoreCase) && languageTag.StartsWith(wanted + "-", StringComparison.OrdinalIgnoreCase), -1);
            var index = exact >= 0 ? exact : Enumerable.Range(0, voices.Count).FirstOrDefault(i => voices[i].Languages.Any(tag => tag.Split('-')[0].Equals(wanted, StringComparison.OrdinalIgnoreCase)), -1);
            if (index >= 0) return new SpeechSelection(index, wanted, voices[index].Name);
        }
        return null;
    }
    public static string Text(TransferReceipt receipt, string language)
    {
        var german = language == "de";
        var culture = CultureInfo.GetCultureInfo(german ? "de-DE" : "en-US");
        if (!receipt.IsPartial && receipt.TextCharacterCount is long characters)
        {
            var count = DescribeCharacterCount(characters, german, culture);
            return german
                ? $"Neuen Text empfangen, {count} Zeichen"
                : $"New text received, {count} {(characters == 1 ? "character" : "characters")}";
        }
        var gigabytes = receipt.TotalBytes >= 1024L * 1024 * 1024;
        var size = receipt.TotalBytes / (gigabytes ? 1024d * 1024 * 1024 : 1024d * 1024);
        var number = size > 0 && size < 0.1 ? (german ? "weniger als 0,1" : "less than 0.1") : size.ToString("0.0", culture);
        var unit = gigabytes ? (german ? "Gigabyte" : "gigabytes") : (german ? "Megabyte" : "megabytes");
        if (german)
            return $"{(receipt.IsPartial ? "Teilweise empfangen: " : "")}{receipt.Count} {(receipt.Count == 1 ? "Datei" : "Dateien")} mit insgesamt {number} {unit} empfangen.";
        return $"{(receipt.IsPartial ? "Partially received: " : "")}{receipt.Count} {(receipt.Count == 1 ? "file" : "files")} with a total of {number} {unit} received.";
    }

    private static string DescribeCharacterCount(long characters, bool german, CultureInfo culture)
    {
        if (characters < 1000) return characters.ToString(culture);

        // Four digits round to hundreds, with a tenfold larger step for each additional digit.
        var step = 100m;
        for (var magnitude = characters / 1000; magnitude >= 10; magnitude /= 10)
            step *= 10;

        var rounded = Math.Round(characters / step, MidpointRounding.AwayFromZero) * step;
        var count = FormatRoundedCharacterCount(rounded, german, culture);
        if (rounded < characters) return german ? $"etwas mehr als {count}" : $"just over {count}";
        if (rounded > characters) return german ? $"knapp {count}" : $"just under {count}";
        return count;
    }

    private static string FormatRoundedCharacterCount(decimal rounded, bool german, CultureInfo culture)
    {
        foreach (var (scale, germanSingular, germanPlural, english) in CharacterCountUnits)
        {
            if (rounded < scale) continue;

            var scaled = rounded / scale;
            var unit = german ? (scaled == 1 ? germanSingular : germanPlural) : english;
            var number = scaled.ToString("0.#", culture)
                .Replace(culture.NumberFormat.NumberDecimalSeparator, german ? " Komma " : " point ");
            return $"{number} {unit}";
        }

        return rounded.ToString(culture);
    }
}

