using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using QRCoder;
using SkiaSharp;
using static PocketBridge.UiText;

namespace PocketBridge.Desktop;

public partial class MainWindow : Window
{
    private readonly InboxStore _store;
    private readonly ReceiverServer _server;
    private readonly LinuxSpeaker _speaker;
    private readonly FileStream _instanceLock;
    private readonly int _port;
    private readonly Dictionary<string, int> _imageRotations = [];
    private Bitmap? _preview, _qr, _clipboardImage;
    private bool _ready, _closing, _closed;
    private string _status = "Starting";
    private string BaseUrl => $"http://{AddressBox.SelectedItem ?? "127.0.0.1"}:{_port}";
    private string PairingUrl => BaseUrl + "/#" + _server.Key;
    private InboxItem? Selected => InboxList.SelectedItem as InboxItem;
    public MainWindow() : this(null, ReceiverServer.Port) { }
    public MainWindow(string? dataDirectory, int port = ReceiverServer.Port)
    {
        var root = Path.GetFullPath(dataDirectory ?? AppPaths.DefaultRoot);
        AppPaths.CreateDataDirectory(root);
        _instanceLock = new FileStream(Path.Combine(root, "desktop.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        _store = new InboxStore(root); _port = port;
        App.ApplyUiLanguage(_store.Settings.UiLanguage);
        App.ApplyAppearance(_store.Settings.Appearance);
        InitializeComponent();
        _server = new ReceiverServer(_store, port);
        _speaker = new LinuxSpeaker(message => Dispatcher.UIThread.Post(() => Notify(message)));
        _store.Received += item => Dispatcher.UIThread.Post(() =>
        {
            Refresh(string.IsNullOrEmpty(SearchBox.Text) ? item.Id : null);
            Notify(T("Received", item.Name));
        });
        _server.TransferReceived += receipt => Dispatcher.UIThread.Post(() =>
        {
            if (!_closing && _store.Settings.SpeechEnabled) _speaker.Announce(receipt, _store.Settings.SpeechLanguage);
        });
        var addresses = ReceiverServer.Addresses();
        AddressBox.ItemsSource = addresses.Length > 0 ? addresses : ["127.0.0.1"];
        AddressBox.SelectedIndex = 0;
        AddHandler(KeyDownEvent, HandleKeys, RoutingStrategies.Tunnel);
        _ready = true; UpdateQr(); Refresh();
        Opened += async (_, _) =>
        {
            try
            {
                await Dialogs.Cleanup(this, _store, false); Refresh();
                await _server.StartAsync();
                SetReceiverStatus("Ready");
                StatusDot.Classes.Set("ready", true);
                PauseButton.IsEnabled = true;
                if (_store.Settings.LoadWarning is { } warning) Notify(warning);
            }
            catch (Exception ex) { SetReceiverStatus("StartupFailed"); Notify(T("ReceiverFailed", ex.Message)); }
        };
        Closing += ClosingAsync;
    }
    private void Refresh(string? id = null)
    {
        id ??= Selected?.Id;
        var all = _store.Items;
        var query = SearchBox.Text ?? "";
        var visible = all.Where(item => item.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase)).ToArray();
        InboxList.ItemsSource = visible;
        CountLabel.Text = query.Length == 0 ? all.Length.ToString() : $"{visible.Length}/{all.Length}";
        ClearSearchButton.IsVisible = query.Length != 0;
        InboxEmpty.IsVisible = visible.Length == 0;
        InboxEmptyTitle.Text = all.Length == 0 ? T("InboxEmpty") : T("NoResults");
        InboxEmptyHint.Text = all.Length == 0 ? T("InboxEmptyHint") : T("NoResultsHint");
        StorageUsageLabel.Text = StorageCapacity.Usage(_store.UsedBytes, _store.Settings.Current.MaxInboxBytes);
        InboxList.SelectedItem = visible.FirstOrDefault(item => item.Id == id) ?? visible.FirstOrDefault();
        if (visible.Length == 0) ShowItem();
    }
    private void Search_Changed(object? sender, TextChangedEventArgs e) { if (_ready) Refresh(); }
    private void ClearSearch_Click(object? sender, RoutedEventArgs e)
    {
        SearchBox.Clear();
        SearchBox.Focus();
    }
    private void HandleKeys(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.F && e.KeyModifiers == KeyModifiers.Control)
        {
            SearchBox.Focus();
            SearchBox.SelectAll();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && SearchBox.IsFocused && !string.IsNullOrEmpty(SearchBox.Text))
        {
            SearchBox.Clear();
            e.Handled = true;
        }
    }
    private void Address_Changed(object? sender, SelectionChangedEventArgs e) { if (_ready) UpdateQr(); }
    private void Inbox_Changed(object? sender, SelectionChangedEventArgs e) { if (_ready) ShowItem(); }
    private void UpdateQr()
    {
        using var data = QRCodeGenerator.GenerateQrCode(PairingUrl, QRCodeGenerator.ECCLevel.M);
        using var qr = new PngByteQRCode(data);
        using var stream = new MemoryStream(qr.GetGraphic(8));
        QrImage.Source = null; _qr?.Dispose(); _qr = new Bitmap(stream); QrImage.Source = _qr;
    }
    private void ShowItem()
    {
        PhotoPreview.Source = null; _preview?.Dispose(); _preview = null; TextPreview.Text = "";
        TextPreview.IsVisible = false; PreviewMessage.IsVisible = true;
        PhotoTools.IsVisible = false;
        var item = Selected;
        CopyButton.IsEnabled = SaveButton.IsEnabled = DeleteButton.IsEnabled = item != null;
        ItemMeta.IsVisible = item != null;
        if (item == null)
        {
            UpdatePhotoRotation(null);
            ItemTitle.Text = T("Preview");
            PreviewMessage.Text = T("SelectInboxItem");
            return;
        }
        ItemTitle.Text = item.Name; ItemMeta.Text = item.Summary + " · " + item.TimeLabel;
        try
        {
            if (item.Kind == "text") { TextPreview.Text = _store.ReadText(item); TextPreview.IsVisible = true; }
            else
            {
                var width = CheckImageSize(_store.DataPath(item));
                using var stream = File.OpenRead(_store.DataPath(item));
                _preview = Bitmap.DecodeToWidth(stream, Math.Min(width, 2048)); PhotoPreview.Source = _preview;
                PhotoTools.IsVisible = true;
            }
            PreviewMessage.IsVisible = false;
        }
        catch (Exception ex) when (ex is IOException or ArgumentException or NotSupportedException or InvalidOperationException or UnauthorizedAccessException)
        {
            PreviewMessage.Text = T("PreviewUnavailable");
            CopyButton.IsEnabled = false;
        }
        UpdatePhotoRotation(item);
    }
    private void UpdatePhotoRotation(InboxItem? item)
    {
        var rotation = _preview == null || item == null ? 0 : _imageRotations.GetValueOrDefault(item.Id);
        PhotoLayout.LayoutTransform = new RotateTransform(rotation);
        SaveButton.Content = rotation == 0 ? T("SaveAs") : T("SavePngAs");
        SaveOriginalButton.IsVisible = rotation != 0;
    }
    private void RotatePhotoLeft_Click(object? sender, RoutedEventArgs e) => RotatePhoto(-90);
    private void RotatePhotoRight_Click(object? sender, RoutedEventArgs e) => RotatePhoto(90);
    private void RotatePhoto(int degrees)
    {
        if (_preview == null || Selected is not { } item) return;
        var rotation = (_imageRotations.GetValueOrDefault(item.Id) + degrees + 360) % 360;
        if (rotation == 0) _imageRotations.Remove(item.Id);
        else _imageRotations[item.Id] = rotation;
        UpdatePhotoRotation(item);
    }
    private static int CheckImageSize(string path)
    {
        using var codec = SKCodec.Create(path);
        if (codec == null) throw new NotSupportedException(T("DecoderUnavailable"));
        if ((long)codec.Info.Width * codec.Info.Height > 80_000_000) throw new NotSupportedException(T("ImageTooLarge"));
        return codec.Info.Width;
    }
    private async void Copy_Click(object? sender, RoutedEventArgs e)
    {
        if (Selected is not { } item || Clipboard == null) return;
        await TryAsync(async () =>
        {
            if (item.Kind == "text") await Clipboard.SetTextAsync(_store.ReadText(item));
            else
            {
                CheckImageSize(_store.DataPath(item));
                using var stream = File.OpenRead(_store.DataPath(item));
                var image = new Bitmap(stream);
                try { await Clipboard.SetBitmapAsync(image); }
                catch { image.Dispose(); throw; }
                _clipboardImage?.Dispose(); _clipboardImage = image;
            }
            Notify(T("Copied"));
        });
    }
    private async void Save_Click(object? sender, RoutedEventArgs e) => await SaveItemAsync();
    private async void SaveOriginal_Click(object? sender, RoutedEventArgs e) => await SaveItemAsync(original: true);
    private async Task SaveItemAsync(bool original = false)
    {
        if (Selected is not { } item) return;
        var rotation = original || _preview == null ? 0 : _imageRotations.GetValueOrDefault(item.Id);
        await TryAsync(async () =>
        {
            var name = item.Kind == "text" ? "Text-" + item.Received.ToLocalTime().ToString("yyyyMMdd-HHmmss") + ".txt" : item.Name;
            var options = new FilePickerSaveOptions { Title = T("Save"), SuggestedFileName = name, ShowOverwritePrompt = true };
            if (rotation != 0)
            {
                options.Title = T("SaveRotatedImage");
                options.SuggestedFileName = Path.GetFileNameWithoutExtension(name) + T("RotatedSuffix");
                options.DefaultExtension = "png";
                options.FileTypeChoices = [FilePickerFileTypes.ImagePng];
            }
            using var target = await StorageProvider.SaveFilePickerAsync(options);
            if (target == null) return;
            var path = _store.DataPath(item);
            if (target.TryGetLocalPath() is { } targetPath && string.Equals(Path.GetFullPath(targetPath), Path.GetFullPath(path), AppPaths.Comparison))
                throw new IOException(T("ChooseDifferentFile"));

            await using var input = File.OpenRead(path);
            using var png = rotation == 0 ? null : EncodeRotatedPng(input, rotation);
            await using (var output = await target.OpenWriteAsync())
            {
                if (output.CanSeek) output.SetLength(0);
                if (png == null) await input.CopyToAsync(output);
                else png.SaveTo(output);
            }
            Notify(T("Saved", target.Name));
        });
    }
    private static SKData EncodeRotatedPng(Stream input, int rotation)
    {
        using var source = SKBitmap.Decode(input) ?? throw new NotSupportedException(T("DecoderUnavailable"));
        var swapDimensions = rotation is 90 or 270;
        using var result = new SKBitmap(source.Info.WithSize(swapDimensions ? source.Height : source.Width, swapDimensions ? source.Width : source.Height));
        using var canvas = new SKCanvas(result);
        canvas.Clear(SKColors.Transparent);
        canvas.Translate(result.Width / 2f, result.Height / 2f);
        canvas.RotateDegrees(rotation);
        canvas.DrawBitmap(source, -source.Width / 2f, -source.Height / 2f);
        return result.Encode(SKEncodedImageFormat.Png, 100) ?? throw new IOException(T("PngEncodingFailed"));
    }
    private async void Delete_Click(object? sender, RoutedEventArgs e)
    {
        if (Selected is not { } item) return;
        var choice = await Dialogs.Choose(this, T("DeleteItemQuestion"), T("DeleteItemBody", item.Name), "DeleteItem", "Cancel");
        if (choice != "DeleteItem") return;
        await TryAsync(() => { _store.Delete(item); _imageRotations.Remove(item.Id); Refresh(); Notify(T("Deleted")); return Task.CompletedTask; });
    }
    private async void CopyLink_Click(object? sender, RoutedEventArgs e) => await TryAsync(async () => { if (Clipboard != null) await Clipboard.SetTextAsync(PairingUrl); Notify(T("PairingLinkCopied")); });
    private async void Rotate_Click(object? sender, RoutedEventArgs e) => await TryAsync(() => { _server.RotateKey(); UpdateQr(); Notify(T("NewKey")); return Task.CompletedTask; });
    private void Pause_Click(object? sender, RoutedEventArgs e)
    {
        _server.Paused = !_server.Paused;
        SetReceiverStatus(_server.Paused ? "Paused" : "Ready");
        StatusDot.Classes.Set("ready", !_server.Paused);
    }
    private void SetReceiverStatus(string status)
    {
        _status = status;
        StatusLabel.Text = T(status);
        PauseButton.Content = T(_server.Paused ? "Resume" : "Pause");
    }

    private async void Settings_Click(object? sender, RoutedEventArgs e)
    {
        var window = new SettingsWindow(_store, _speaker, async (limits, directory, speechEnabled, speechLanguage, appearance, uiLanguage) =>
        {
            var paused = _server.Paused; await _server.PauseAndDrainAsync();
            try
            {
                var languageChanged = _store.Settings.SpeechLanguage != speechLanguage;
                var notice = await _store.ApplySettingsAsync(limits, directory, speechEnabled, speechLanguage, appearance, uiLanguage);
                if (!speechEnabled || languageChanged) _speaker.Stop();
                return notice;
            }
            finally { _server.Paused = paused; }
        });
        if (await window.ShowDialog<bool>(this))
        {
            App.ApplyUiLanguage(_store.Settings.UiLanguage);
            App.ApplyAppearance(_store.Settings.Appearance);
            SetReceiverStatus(_status);
            Refresh(); Notify(window.Notice ?? T("SettingsSaved"));
        }
    }
    private async void Guide_Click(object? sender, RoutedEventArgs e)
    {
        if (Clipboard != null) await Clipboard.SetTextAsync($"URL: {BaseUrl}/api/receive\nHeader X-Pocket-Key: {_server.Key}");
        await Dialogs.Choose(this, T("ShortcutTitle"), T("ShortcutMint"), "Close");
    }
    private void Notify(string text) => Feedback.Text = text;
    private async Task TryAsync(Func<Task> action)
    {
        try { await action(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException or InvalidOperationException) { Notify(T("ActionFailed", ex.Message)); }
    }
    private async void ClosingAsync(object? sender, WindowClosingEventArgs e)
    {
        if (_closed) return; e.Cancel = true; if (_closing) return; _closing = true;
        var paused = _server.Paused;
        try
        {
            IsEnabled = false; await _server.PauseAndDrainAsync(); IsEnabled = true;
            if (!await Dialogs.Cleanup(this, _store, true)) { _closing = false; _server.Paused = paused; return; }
            await _server.DisposeAsync(); _speaker.Dispose();
            _preview?.Dispose(); _qr?.Dispose(); _clipboardImage?.Dispose(); _instanceLock.Dispose();
            _closed = true; Dispatcher.UIThread.Post(Close);
        }
        catch (Exception ex) { IsEnabled = true; _closing = false; _server.Paused = paused; Notify(T("CloseFailed", ex.Message)); }
    }
}
