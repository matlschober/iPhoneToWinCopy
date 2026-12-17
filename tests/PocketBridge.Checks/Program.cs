using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
#if WINDOWS_UI_CHECKS
using System.Windows.Media;
using System.Windows.Media.Imaging;
#endif
using PocketBridge;

var root = Path.Combine(Path.GetTempPath(), "PocketBridge-Checks-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
try
{
    var store = new InboxStore(root);
    const int testPort = 47832;
    await using var server = new ReceiverServer(store, testPort);
    var receipts = new List<TransferReceipt>();
    server.TransferReceived += receipt => receipts.Add(receipt);
    await server.StartAsync();
    using var client = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{testPort}") };
    var checks = 0;
    void Check(bool value, string label) { if (!value) throw new Exception("FAIL: " + label); Console.WriteLine("PASS: " + label); checks++; }
    var landing = await client.GetAsync("/");
    Check(landing.IsSuccessStatusCode && (await landing.Content.ReadAsStringAsync()).Contains("PocketBridge"), "Embedded phone UI");
    Check(landing.Headers.Contains("Content-Security-Policy"), "Security headers");
    Check((await client.GetAsync("/api/status")).StatusCode == HttpStatusCode.Unauthorized, "Reject anonymous status");
    using (var empty = new FormUrlEncodedContent(new Dictionary<string, string> { ["text"] = "no" }))
        Check((await client.PostAsync("/api/receive", empty)).StatusCode == HttpStatusCode.Unauthorized, "Reject anonymous upload");
    client.DefaultRequestHeaders.Add("X-Pocket-Key", server.Key);
    Check((await client.GetAsync("/api/status")).IsSuccessStatusCode, "Paired status");
    using (var content = new FormUrlEncodedContent(new Dictionary<string, string> { ["text"] = "Gru\u0308ße vom iPhone 👋\r\nhttps://example.com/?a=1&b=2" }))
        Check((await client.PostAsync("/api/receive", content)).IsSuccessStatusCode, "Unicode text and URL upload");
    var text = store.Items.Single();
    Check(store.ReadText(text).Contains("👋") && store.ReadText(text).Contains("\n"), "Text bytes preserved");
    Check(receipts.Count == 1 && ReceiptSpeech.Text(receipts[0], "de") == "Neuen Text empfangen, 47 Zeichen", "German text announcement counts Unicode characters and line breaks once");
    Check(ReceiptSpeech.Text(receipts[0], "en") == "New text received, 47 characters", "English text announcement uses the same character count");
    var png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+j2ioAAAAASUVORK5CYII=");
    using (var form = new MultipartFormDataContent())
    {
        form.Add(new ByteArrayContent(png), "files", "../../photo.png");
        form.Add(new ByteArrayContent(png), "files", "second.png");
        var response = await client.PostAsync("/api/receive", form);
        Check(response.IsSuccessStatusCode && (await response.Content.ReadAsStringAsync()).Contains("\"received\":2"), "Multiple photos");
        Check(receipts.Last() == new TransferReceipt(2, png.Length * 2), "One announcement summary per completed multi-photo transfer");
    }
    var image = store.Items.First(x => x.Kind == "image");
    Check(File.ReadAllBytes(store.DataPath(image)).SequenceEqual(png) && !image.Name.Contains('/'), "Original preserved and filename sanitized");
    Check(new InboxStore(root).Items.Length == 3, "Inbox persists after restart");
    using (var form = new MultipartFormDataContent())
    {
        form.Add(new ByteArrayContent(png), "files", "valid.png");
        form.Add(new StringContent("<script>alert(1)</script>"), "files", "fake.jpg");
        Check((await client.PostAsync("/api/receive", form)).StatusCode == HttpStatusCode.UnsupportedMediaType && store.Items.Length == 3, "Reject disguised file before committing batch");
    }
    using (var content = new FormUrlEncodedContent(new Dictionary<string, string> { ["text"] = new string('a', 100001) }))
        Check((await client.PostAsync("/api/receive", content)).IsSuccessStatusCode, "Text beyond the old character limit is accepted");
    using (var content = new FormUrlEncodedContent(new Dictionary<string, string> { ["text"] = " " }))
        Check((await client.PostAsync("/api/receive", content)).StatusCode == HttpStatusCode.BadRequest, "Reject empty transfer");
    server.Paused = true;
    using (var content = new FormUrlEncodedContent(new Dictionary<string, string> { ["text"] = "paused" }))
        Check((await client.PostAsync("/api/receive", content)).StatusCode == HttpStatusCode.ServiceUnavailable && store.Items.Length == 4, "Paused receiver rejects upload");
    using (var request = new HttpRequestMessage(HttpMethod.Post, "/api/receive"))
    {
        request.Headers.AcceptLanguage.ParseAdd("en-GB");
        request.Content = new FormUrlEncodedContent(new Dictionary<string, string> { ["text"] = "paused" });
        using var rejected = await client.SendAsync(request);
        Check(rejected.StatusCode == HttpStatusCode.ServiceUnavailable &&
              (await rejected.Content.ReadAsStringAsync()).Contains("Receiving on the PC is paused."), "Receiver errors follow the phone UI language");
    }
    server.Paused = false;
    using (var request = new HttpRequestMessage(HttpMethod.Get, "/api/status"))
    {
        request.Headers.Host = "attacker.example";
        Check((await client.SendAsync(request)).StatusCode == HttpStatusCode.BadRequest, "Reject foreign Host header");
    }
    server.RotateKey();
    Check((await client.GetAsync("/api/status")).StatusCode == HttpStatusCode.Unauthorized, "Old pairing revoked");
    store.Delete(image);
    Check(!File.Exists(store.DataPath(image)) && new InboxStore(root).Items.Length == 3, "Delete persists");
#if WINDOWS_UI_CHECKS
    var pixels = new byte[] { 255, 0, 0, 0, 0, 255 };
    var source = BitmapSource.Create(2, 1, 96, 96, PixelFormats.Rgb24, null, pixels, 6);
    source.Freeze();
    var rotated = ImageSupport.Orient(source, 6);
    var output = new byte[6]; rotated.CopyPixels(output, 3, 0);
    Check(rotated.PixelWidth == 1 && rotated.PixelHeight == 2 && output.SequenceEqual(pixels), "iPhone EXIF rotation retains pixel order");
    var mirrored = ImageSupport.Orient(source, 2);
    mirrored.CopyPixels(output, 6, 0);
    Check(output.SequenceEqual(new byte[] { 0, 0, 255, 255, 0, 0 }), "EXIF mirror orientation");
    var left = ImageSupport.Rotate(source, 270);
    left.CopyPixels(output, 3, 0);
    Check(left.PixelWidth == 1 && left.PixelHeight == 2 && output.SequenceEqual(new byte[] { 0, 0, 255, 255, 0, 0 }), "Turning left rotates the pixels 90 degrees counterclockwise");

    var sourcePath = Path.Combine(root, "rotation-source.jpg");
    var exportPath = Path.Combine(root, "rotation-export.png");
    var jpeg = new JpegBitmapEncoder();
    var exif = new BitmapMetadata("jpg");
    exif.SetQuery("/app1/ifd/{ushort=274}", (ushort)6);
    const int width = 2100;
    const int height = 10;
    var fullSize = BitmapSource.Create(width, height, 96, 96, PixelFormats.Rgb24, null, new byte[width * height * 3], width * 3);
    jpeg.Frames.Add(BitmapFrame.Create(fullSize, null, exif, null));
    using (var jpegFile = File.Create(sourcePath)) jpeg.Save(jpegFile);
    var sourceBytes = File.ReadAllBytes(sourcePath);
    ImageSupport.SaveRotatedPng(sourcePath, exportPath, 180);
    using (var pngFile = File.OpenRead(exportPath))
    {
        var export = new PngBitmapDecoder(pngFile, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames[0];
        Check(export.PixelWidth == height && export.PixelHeight == width && ImageSupport.Orientation(export) == 1,
            "PNG export applies manual and EXIF rotation at full resolution without a second EXIF rotation");
    }
    Check(File.ReadAllBytes(sourcePath).SequenceEqual(sourceBytes), "PNG export preserves the received original bytes");
#endif
    client.DefaultRequestHeaders.Remove("X-Pocket-Key");
    client.DefaultRequestHeaders.Add("X-Pocket-Key", server.Key);
    var defaults = new AppLimits();
    Check(store.Settings.Current == defaults && defaults.MaxInboxMb == 512, "Default reception quota remains 512 MB");
    Check(store.Settings.SpeechLanguage == ReceiptSpeech.AutomaticLanguage, "The speech language defaults to the system language");
    var custom = defaults with { MaxInboxMb = 1 };
    store.Settings.Save(custom, speechEnabled: false, speechLanguage: "en");
    var saved = new AppSettings(root);
    Check(saved.Current == custom && !saved.SpeechEnabled && saved.SpeechLanguage == "en", "Quota and speech preferences persist");
    store.Clear();
    var status = JsonDocument.Parse(await client.GetStringAsync("/api/status"));
    Check(status.RootElement.GetProperty("remainingBytes").GetInt64() == 1048576, "Phone discovers remaining reception capacity");
    using (var form = new MultipartFormDataContent())
    {
        var photo = new byte[600000]; png.CopyTo(photo, 0);
        form.Add(new ByteArrayContent(photo), "files", "one.png");
        form.Add(new ByteArrayContent(photo), "files", "two.png");
        var beforeReceipts = receipts.Count;
        var response = await client.PostAsync("/api/receive", form);
        Check(response.StatusCode == HttpStatusCode.InsufficientStorage && store.Items.Length == 0 && receipts.Count == beforeReceipts, "Reject oversized combined batch before persisting or announcing");
    }
    using (var content = new FormUrlEncodedContent(new Dictionary<string, string> { ["text"] = new string('\u20AC', 349526) }))
        Check((await client.PostAsync("/api/receive", content)).StatusCode == HttpStatusCode.InsufficientStorage, "UTF-8 text quota counts bytes, not characters");
    using (var content = new FormUrlEncodedContent(new Dictionary<string, string> { ["text"] = new string('\u20AC', 349525) }))
        Check((await client.PostAsync("/api/receive", content)).IsSuccessStatusCode && store.RemainingBytes() == 1, "URL-encoded Unicode can fill reception quota without an artificial transport limit");
    store.Clear();
    using (var content = new FormUrlEncodedContent(new Dictionary<string, string> { ["text"] = new string('a', 1048576) }))
        Check((await client.PostAsync("/api/receive", content)).IsSuccessStatusCode && store.RemainingBytes() == 0, "Exact remaining capacity is accepted, excluding protocol overhead");
    using (var content = new FormUrlEncodedContent(new Dictionary<string, string> { ["text"] = "x" }))
        Check((await client.PostAsync("/api/receive", content)).StatusCode == HttpStatusCode.InsufficientStorage && store.Items.Length == 1, "Full reception quota rejects additional data");
    store.Clear();
    using (var form = new MultipartFormDataContent())
    {
        for (var i = 0; i < 201; i++) form.Add(new ByteArrayContent(png), "files", $"photo-{i}.png");
        Check((await client.PostAsync("/api/receive", form)).IsSuccessStatusCode && store.Items.Length == 201, "No independent photo-count or inbox-entry limit");
    }
    store.Clear();
    store.Settings.Save(defaults);
    Check(new AppSettings(root).SpeechLanguage == "en", "Changing the quota preserves the speech language");
    using (var form = new MultipartFormDataContent())
    {
        var large = new byte[65 * 1048576]; png.CopyTo(large, 0);
        form.Add(new ByteArrayContent(large), "files", "large.png");
        Check((await client.PostAsync("/api/receive", form)).IsSuccessStatusCode && store.Items.Single().Size == large.Length, "A photo above the old file and request limits fits within reception quota");
    }
    try { store.Settings.Save(custom with { MaxInboxMb = 0 }); Check(false, "Invalid quota rejected"); }
    catch (ArgumentException) { Check(new AppSettings(root).Current == defaults, "Invalid quota does not replace persisted settings"); }
    store.Clear();
    Check(new InboxStore(root).Items.Length == 0 && Directory.GetFiles(store.InboxDirectory).Length == 0, "Cleanup deletes persisted records and data");
    Check(File.Exists(Path.Combine(root, "pairing.key")) && !new AppSettings(root).SpeechEnabled, "Cleanup preserves pairing and speech preference");
    using (var form = new MultipartFormDataContent())
    {
        form.Add(new ByteArrayContent(png), "files", "one.png");
        form.Add(new ByteArrayContent(png), "files", "two.png");
        Check((await client.PostAsync("/api/receive", form)).IsSuccessStatusCode, "Seed relocation fixture");
    }
    await server.PauseAndDrainAsync();
    Check(server.Paused, "Shutdown drains uploads and pauses receiver");
    var disk = StorageCapacity.Read(root);
    Check(disk.AvailableBytes > 0 && disk.TotalBytes >= disk.AvailableBytes, "Actual free disk space is available for cache volume");
    StorageCapacity.Validate(1048576, 524288, false, 524288);
    Check(StorageCapacity.RequiredBytes(1048576, 524288, false) == 524288, "Space check accounts for already stored data");
    try { StorageCapacity.Validate(2097152, 0, false, 1048576); Check(false, "Insufficient free space rejected"); }
    catch (ArgumentException) { Check(true, "Insufficient free space rejected"); }
    var originalDirectory = store.InboxDirectory;
    var snapshot = store.Items;
    var originalBytes = File.ReadAllBytes(store.DataPath(snapshot[0]));
    var movedDirectory = Path.Combine(root, "relocated-cache");
    await store.ApplySettingsAsync(store.Settings.Current with { MaxInboxMb = 1 }, movedDirectory,
        speechLanguage: "de", appearance: "dark", uiLanguage: "en");
    Check(store.InboxDirectory == movedDirectory && new InboxStore(root).Items.Length == snapshot.Length, "Cache location persists and records survive relocation");
    Check(new AppSettings(root).SpeechLanguage == "de", "Speech language can be saved alongside a cache relocation");
    Check(new AppSettings(root).Appearance == "dark", "Appearance is saved alongside a cache relocation");
    Check(new AppSettings(root).UiLanguage == "en", "UI language is saved independently of speech during cache relocation");
    Check(File.ReadAllBytes(store.DataPath(snapshot[0])).SequenceEqual(originalBytes) && Directory.GetFiles(originalDirectory).Length == 0, "Relocation preserves bytes and clears previous inbox files");
    var occupiedDirectory = Path.Combine(root, "occupied-cache");
    Directory.CreateDirectory(occupiedDirectory);
    File.WriteAllText(Path.Combine(occupiedDirectory, "keep.txt"), "keep");
    try { await store.ApplySettingsAsync(store.Settings.Current, occupiedDirectory); Check(false, "Occupied destination rejected"); }
    catch (ArgumentException) { Check(File.ReadAllText(Path.Combine(occupiedDirectory, "keep.txt")) == "keep" && store.InboxDirectory == movedDirectory, "Occupied destination is not overwritten"); }
    var failedDirectory = Path.Combine(root, "failed-cache");
    using (var locked = new FileStream(store.DataPath(snapshot.Last()), FileMode.Open, FileAccess.Read, FileShare.None))
    {
        try { await store.ApplySettingsAsync(store.Settings.Current, failedDirectory, speechLanguage: "en", appearance: "light", uiLanguage: "de"); Check(false, "Copy failure rolls back"); }
        catch (IOException)
        {
            var settings = new AppSettings(root);
            Check(Directory.GetFiles(failedDirectory).Length == 0 && settings.InboxDirectory == movedDirectory && File.Exists(store.DataPath(snapshot[0])), "Interrupted relocation rolls back copied files and keeps old location");
            Check(settings.SpeechLanguage == "de", "Interrupted relocation preserves the saved speech language");
            Check(settings.Appearance == "dark", "Interrupted relocation preserves the saved appearance");
            Check(settings.UiLanguage == "en", "Interrupted relocation preserves the saved UI language");
        }
    }
    if (OperatingSystem.IsLinux())
    {
        var privateDirectory = Path.Combine(root, "private-folder");
        AppPaths.CreateDataDirectory(privateDirectory);
        var mode = File.GetUnixFileMode(privateDirectory);
        Check((mode & (UnixFileMode.GroupRead | UnixFileMode.GroupWrite | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherWrite | UnixFileMode.OtherExecute)) == 0, "New Linux app folders are user-private");
        var link = Path.Combine(root, "linked-folder");
        Directory.CreateSymbolicLink(link, privateDirectory);
        Check(StorageCapacity.Read(link).TotalBytes == StorageCapacity.Read(privateDirectory).TotalBytes, "Storage capacity resolves Linux symlink targets");
        var differentCase = Path.Combine(root, "RELOCATED-CACHE");
        await store.ApplySettingsAsync(store.Settings.Current, differentCase);
        Check(store.InboxDirectory == differentCase && store.Items.Length == snapshot.Length, "Linux cache paths remain case-sensitive");
        var previousXdg = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
        try
        {
            Environment.SetEnvironmentVariable("XDG_DATA_HOME", Path.Combine(root, "xdg"));
            Check(AppPaths.DefaultRoot == Path.Combine(root, "xdg", "pocketbridge"), "Linux default data path honors XDG_DATA_HOME");
        }
        finally { Environment.SetEnvironmentVariable("XDG_DATA_HOME", previousXdg); }
    }
    var legacyRoot = Path.Combine(root, "legacy-settings");
    Directory.CreateDirectory(legacyRoot);
    File.WriteAllText(Path.Combine(legacyRoot, "settings.json"), JsonSerializer.Serialize(new AppLimits()));
    Check(new AppSettings(legacyRoot).Current == new AppLimits() && new AppSettings(legacyRoot).InboxDirectory == Path.Combine(legacyRoot, "inbox"), "Existing flat settings files remain compatible");
    File.WriteAllText(Path.Combine(legacyRoot, "settings.json"), JsonSerializer.Serialize(new { Limits = custom, InboxDirectory = movedDirectory, SpeechEnabled = false }));
    var legacySettings = new AppSettings(legacyRoot);
    Check(legacySettings.Current == custom && legacySettings.InboxDirectory == movedDirectory && !legacySettings.SpeechEnabled
          && legacySettings.SpeechLanguage == ReceiptSpeech.AutomaticLanguage, "Older settings preserve preferences and inherit the system speech language");
    Check(legacySettings.Appearance == AppSettings.SystemAppearance, "Older settings default to the system appearance");
    Check(legacySettings.UiLanguage == UiText.Automatic && UiText.ForPreference(legacySettings.UiLanguage).Language ==
        ReceiptSpeech.LanguageCode(ReceiptSpeech.SystemLanguage()), "Older settings default to the system UI language");
#if WINDOWS_UI_CHECKS
    Check(CleanupDialog.StorageUsage(128 * 1048576L, 512 * 1048576L) == "128,0 MB von 512 MB belegt", "Cleanup usage shows occupied and configured MB");
    Check(CleanupDialog.StorageUsage(1024 * 1048576L, 2048 * 1048576L) == "1,0 GB von 2 GB belegt", "Cleanup usage switches to GB");
    Check(CleanupDialog.StorageUsage(1, 512 * 1048576L).StartsWith("< 0,1 MB von 512 MB"), "Tiny persisted entries remain visible in usage display");
#endif
    var voices = new[] { new SpeechVoice("German", ["de-DE"]), new SpeechVoice("English", ["en-US"]) };
    Check(ReceiptSpeech.SelectVoice("de-AT", voices)?.Language == "de", "German Windows selects a German voice across regions");
    Check(ReceiptSpeech.SelectVoice("en-GB", voices)?.Language == "en" && ReceiptSpeech.SelectVoice("fr-FR", voices)?.Language == "en", "English Windows and unsupported languages select English");
    Check(ReceiptSpeech.SelectVoice("de-DE", [voices[1]])?.Language == "en", "Missing German voice falls back to English text and voice");
    Check(ReceiptSpeech.ResolveLanguageTag(ReceiptSpeech.AutomaticLanguage) == ReceiptSpeech.SystemLanguage()
          && ReceiptSpeech.ResolveLanguageTag("de") == "de" && ReceiptSpeech.ResolveLanguageTag("en") == "en", "Manual speech languages override the system language");
    Check(ReceiptSpeech.SelectVoice("de", [voices[1]], allowEnglishFallback: false) == null, "Manually selected German requires a German voice");
    Check(ReceiptSpeech.SelectVoice("fr-FR", [voices[0]]) == null, "Unsupported voice languages are not used to read mismatched text");
    Check(ReceiptSpeech.Text(new TransferReceipt(3, (long)(20.7 * 1048576)), "de") == "3 Dateien mit insgesamt 20,7 Megabyte empfangen.", "German announcement includes localized size");
    Check(ReceiptSpeech.Text(new TransferReceipt(1, 2L * 1073741824), "en") == "1 file with a total of 2.0 gigabytes received.", "English announcement handles singular and GB");
    Check(ReceiptSpeech.Text(new TransferReceipt(1, 100, true), "de").StartsWith("Teilweise empfangen:"), "Partial transfer cannot sound like complete success");
    (long Characters, string German, string English)[] textCounts =
    [
        (999, "999", "999"),
        (1000, "1000", "1000"),
        (1234, "etwas mehr als 1200", "just over 1200"),
        (1250, "knapp 1300", "just under 1300"),
        (135_172, "knapp 140000", "just under 140000"),
        (995_000, "knapp 1 Million", "just under 1 million"),
        (1_428_600, "etwas mehr als 1 Komma 4 Millionen", "just over 1 point 4 million"),
        (12_740_000, "knapp 13 Millionen", "just under 13 million"),
        (2_384_000_000, "knapp 2 Komma 4 Milliarden", "just under 2 point 4 billion"),
        (7_642_000_000, "etwas mehr als 7 Komma 6 Milliarden", "just over 7 point 6 billion"),
        (long.MaxValue, "etwas mehr als 9 Komma 2 Trillionen", "just over 9 point 2 quintillion")
    ];
    foreach (var (characters, german, english) in textCounts)
    {
        var receipt = new TransferReceipt(1, characters) { TextCharacterCount = characters };
        Check(ReceiptSpeech.Text(receipt, "de") == $"Neuen Text empfangen, {german} Zeichen", $"German text announcement for {characters} characters");
        Check(ReceiptSpeech.Text(receipt, "en") == $"New text received, {english} characters", $"English text announcement for {characters} characters");
    }
    Check(!string.IsNullOrWhiteSpace(ReceiptSpeech.WindowsLanguage()), "Windows display language detection works");
#if WINDOWS_UI_CHECKS
    UiChecks.Run();
#endif
    Console.WriteLine($"{checks} integration checks passed.");
}
finally
{
    // root is a unique directory created by this process under the system temp directory.
    if (Path.GetFullPath(root).StartsWith(Path.GetFullPath(Path.GetTempPath()), StringComparison.OrdinalIgnoreCase)) Directory.Delete(root, true);
}
