using System.Globalization;
using System.Runtime.InteropServices;

namespace PocketBridge;

// Owned by the WPF STA thread. SAPI queues and plays speech asynchronously.
public sealed class ReceiptSpeaker(Action<string> reportError) : IDisposable
{
    private object? _voice;
    private object? _tokens;
    private IReadOnlyList<SpeechVoice> _voices = [];
    private SpeechSelection? _selection;
    private bool _unavailable;

    public string Describe(string language)
    {
        var selection = SelectVoice(language);
        if (selection == null) return UnavailableMessage(language);
        var prefix = language == ReceiptSpeech.AutomaticLanguage ? "Automatisch: " : "";
        return $"{prefix}{ReceiptSpeech.LanguageName(selection.Language)} · {selection.Name}";
    }

    private SpeechSelection? SelectVoice(string language) => EnsureVoices()
        ? ReceiptSpeech.SelectVoice(ReceiptSpeech.ResolveLanguageTag(language), _voices,
            allowEnglishFallback: language == ReceiptSpeech.AutomaticLanguage)
        : null;

    private static string UnavailableMessage(string language) => language == ReceiptSpeech.AutomaticLanguage
        ? "Keine passende Windows-Stimme verfügbar. Deutsch oder Englisch in Windows installieren."
        : $"Keine Windows-Stimme für {ReceiptSpeech.LanguageName(language)} verfügbar. Passende Stimme in Windows installieren.";

    private static void Release(object? resource)
    {
        if (resource != null && Marshal.IsComObject(resource)) Marshal.FinalReleaseComObject(resource);
    }
    private bool EnsureVoices()
    {
        if (_voice != null) return true;
        if (_unavailable) return false;
        object? tokensObject = null;
        object? voiceObject = null;
        try
        {
            var type = Type.GetTypeFromProgID("SAPI.SpVoice") ?? throw new NotSupportedException("Windows-Sprachausgabe fehlt.");
            voiceObject = Activator.CreateInstance(type)!;
            dynamic voice = voiceObject;
            tokensObject = voice.GetVoices();
            dynamic tokens = tokensObject;
            var voices = new List<SpeechVoice>();
            for (var i = 0; i < (int)tokens.Count; i++)
            {
                object tokenObject = tokens.Item(i);
                try
                {
                    dynamic token = tokenObject;
                    var tags = new List<string>();
                    foreach (var id in ((string)token.GetAttribute("Language")).Split(';'))
                    {
                        if (!int.TryParse(id, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var lcid)) continue;
                        try { tags.Add(CultureInfo.GetCultureInfo(lcid).Name); } catch (CultureNotFoundException) { }
                    }
                    voices.Add(new SpeechVoice((string)token.GetDescription(), tags.ToArray()));
                }
                finally { Release(tokenObject); }
            }
            _voices = voices;
            _tokens = tokensObject; tokensObject = null;
            _voice = voiceObject; voiceObject = null;
            return true;
        }
        catch (Exception ex) when (ex is COMException or NotSupportedException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
        {
            _unavailable = true;
            reportError("Sprachausgabe nicht verfügbar: " + ex.Message);
            return false;
        }
        finally { Release(tokensObject); Release(voiceObject); }
    }
    public void Announce(TransferReceipt receipt, string language, bool preview = false)
    {
        if (receipt.Count <= 0) return;
        var selection = SelectVoice(language);
        if (selection == null) { reportError(UnavailableMessage(language)); return; }
        try
        {
            dynamic voice = _voice!;
            if (selection != _selection)
            {
                dynamic tokens = _tokens!;
                object chosen = tokens.Item(selection.Index);
                try { voice.Voice = chosen; } finally { Release(chosen); }
                _selection = selection;
            }
            // Async + literal text; a preview replaces pending announcements.
            voice.Speak(ReceiptSpeech.Text(receipt, selection.Language), 1 | 16 | (preview ? 2 : 0));
        }
        catch (Exception ex) when (ex is COMException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException) { reportError("Sprachausgabe fehlgeschlagen: " + ex.Message); }
    }
    public void Stop()
    {
        if (_voice == null) return;
        try { ((dynamic)_voice).Speak("", 1 | 2 | 16); }
        catch (Exception ex) when (ex is COMException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException) { }
    }
    public void Dispose()
    {
        Stop();
        Release(_voice); _voice = null;
        Release(_tokens); _tokens = null;
        _selection = null;
    }
}
