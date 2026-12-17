using System.IO;
using System.Text.Json;

namespace PocketBridge;

public sealed record AppLimits
{
    public int MaxInboxMb { get; init; } = 512;
    public long MaxInboxBytes => MaxInboxMb * 1024L * 1024;

    public void Validate()
    {
        if (MaxInboxMb is < 1 or > 1_048_576) throw new ArgumentException(UiText.T("QuotaRange", 1, 1_048_576));
    }
}

public sealed class AppSettings
{
    public const string SystemAppearance = "system";

    private sealed record Preferences(AppLimits Limits, string InboxDirectory, bool SpeechEnabled = true,
        string SpeechLanguage = ReceiptSpeech.AutomaticLanguage, string Appearance = SystemAppearance, string UiLanguage = UiText.Automatic);
    private readonly string _path;
    private readonly bool _loadFailed;
    private Preferences _preferences;
    public AppLimits Current => Volatile.Read(ref _preferences).Limits;
    public string InboxDirectory => Volatile.Read(ref _preferences).InboxDirectory;
    public bool SpeechEnabled => Volatile.Read(ref _preferences).SpeechEnabled;
    public string SpeechLanguage => Volatile.Read(ref _preferences).SpeechLanguage;
    public string Appearance => Volatile.Read(ref _preferences).Appearance;
    public string UiLanguage => Volatile.Read(ref _preferences).UiLanguage;
    public string? LoadWarning => _loadFailed ? UiText.T("SettingsLoadWarning") : null;
    public AppSettings(string root)
    {
        _path = Path.Combine(root, "settings.json");
        _preferences = new(new AppLimits(), Path.Combine(root, "inbox"));
        if (!File.Exists(_path)) return;
        try
        {
            var json = File.ReadAllText(_path);
            using var document = JsonDocument.Parse(json);
            var preferences = document.RootElement.TryGetProperty("Limits", out _)
                ? JsonSerializer.Deserialize<Preferences>(json) ?? throw new JsonException()
                : new Preferences(JsonSerializer.Deserialize<AppLimits>(json) ?? throw new JsonException(), InboxDirectory);
            if (preferences.Limits == null) throw new JsonException();
            preferences.Limits.Validate();
            if (!Path.IsPathFullyQualified(preferences.InboxDirectory)) throw new ArgumentException("Der Speicherort muss ein absoluter Pfad sein.");
            _preferences = preferences with
            {
                InboxDirectory = Path.TrimEndingDirectorySeparator(Path.GetFullPath(preferences.InboxDirectory)),
                SpeechLanguage = NormalizeSpeechLanguage(preferences.SpeechLanguage),
                Appearance = NormalizeAppearance(preferences.Appearance),
                UiLanguage = UiText.Normalize(preferences.UiLanguage)
            };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or ArgumentException)
        {
            _loadFailed = true;
        }
    }
    private static string NormalizeSpeechLanguage(string? language) => language is "de" or "en" ? language : ReceiptSpeech.AutomaticLanguage;
    private static string NormalizeAppearance(string? appearance) => appearance is "light" or "dark" ? appearance : SystemAppearance;

    public void Save(AppLimits limits, string? inboxDirectory = null, bool? speechEnabled = null, string? speechLanguage = null,
        string? appearance = null, string? uiLanguage = null)
    {
        limits.Validate();
        var current = Volatile.Read(ref _preferences);
        var preferences = new Preferences(limits, Path.TrimEndingDirectorySeparator(Path.GetFullPath(inboxDirectory ?? current.InboxDirectory)),
            speechEnabled ?? current.SpeechEnabled, NormalizeSpeechLanguage(speechLanguage ?? current.SpeechLanguage),
            NormalizeAppearance(appearance ?? current.Appearance), UiText.Normalize(uiLanguage ?? current.UiLanguage));
        AppPaths.CreateDataDirectory(Path.GetDirectoryName(_path)!);
        var temporary = _path + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(preferences, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(temporary, _path, true);
        Volatile.Write(ref _preferences, preferences);
    }
}
