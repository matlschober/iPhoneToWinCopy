using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using QRCoder;
using static PocketBridge.UiText;

namespace PocketBridge;

public partial class MainWindow : Window
{
    private readonly InboxStore _store;
    private readonly ReceiverServer _server;
    private readonly ReceiptSpeaker _speaker;
    private readonly int _port;
    private readonly Dictionary<string, int> _imageRotations = [];
    private BitmapSource? _bitmap;
    private bool _ready, _closing, _closed;
    private string _status = "Starting";
    private string BaseUrl => $"http://{AddressBox.SelectedItem ?? "127.0.0.1"}:{_port}";
    private string PairingUrl => BaseUrl + "/#" + _server.Key;
    private InboxItem? Selected => InboxList.SelectedItem as InboxItem;
    public MainWindow() : this(new InboxStore()) { }
    public MainWindow(InboxStore store, int port = ReceiverServer.Port)
    {
        App.ApplyUiLanguage(store.Settings.UiLanguage);
        App.ApplyAppearance(store.Settings.Appearance);
        InitializeComponent();
        _store = store; _port = port;
        _speaker = new ReceiptSpeaker(Notify);
        _server = new ReceiverServer(_store, port);
        _server.TransferReceived += receipt =>
        {
            if (_store.Settings.SpeechEnabled && !Dispatcher.HasShutdownStarted)
                Dispatcher.InvokeAsync(() =>
                {
                    if (!_closing && _store.Settings.SpeechEnabled) _speaker.Announce(receipt, _store.Settings.SpeechLanguage);
                });
        };
        _store.Received += item => Dispatcher.InvokeAsync(() =>
        {
            Refresh(string.IsNullOrEmpty(SearchBox.Text) ? item.Id : null);
            Notify(T(item.Kind == "text" ? "ReceivedText" : "ReceivedPhoto", item.Name));
        });
        var addresses = ReceiverServer.Addresses();
        AddressBox.ItemsSource = addresses.Length > 0 ? addresses : ["127.0.0.1"];
        AddressBox.SelectedIndex = 0;
        _ready = true;
        UpdateQr(); Refresh();
        Loaded += async (_, _) =>
        {
            try
            {
                ConfirmCleanup(false);
                await _server.StartAsync();
                SetReceiverStatus("Ready"); PauseButton.IsEnabled = true;
                if (addresses.Length == 0) Notify(T("NoNetwork"));
                if (_store.Settings.LoadWarning is { } warning) Notify(warning);
            }
            catch (Exception ex)
            {
                SetReceiverStatus("StartupFailed");
                StatusDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "TextFillColorSecondaryBrush");
                Notify(T("ReceiverFailed", ex.Message));
            }
        };
    }
    private void Refresh(string? selectId = null)
    {
        selectId ??= Selected?.Id;
        var allItems = _store.Items;
        var items = allItems.Where(x => x.Name.Contains(SearchBox.Text, StringComparison.CurrentCultureIgnoreCase)).ToArray();
        InboxList.ItemsSource = items;
        CountLabel.Text = SearchBox.Text.Length == 0 ? allItems.Length.ToString() : $"{items.Length}/{allItems.Length}";
        ClearSearchButton.Visibility = SearchBox.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        ListEmpty.Visibility = items.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        ListEmpty.Text = allItems.Length == 0 ? T("InboxEmptyWindows") : T("NoResultsWindows");
        StorageUsageLabel.Text = StorageCapacity.Usage(_store.UsedBytes, _store.Settings.Current.MaxInboxBytes);
        InboxList.SelectedItem = items.FirstOrDefault(x => x.Id == selectId) ?? items.FirstOrDefault();
    }
    private void Search_Changed(object sender, TextChangedEventArgs e) { if (_ready) Refresh(); }
    private void ClearSearch_Click(object sender, RoutedEventArgs e)
    {
        SearchBox.Clear();
        SearchBox.Focus();
    }
    private void HandleKeys(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control)
        {
            SearchBox.Focus();
            SearchBox.SelectAll();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && SearchBox.IsFocused && SearchBox.Text.Length != 0)
        {
            SearchBox.Clear();
            e.Handled = true;
        }
    }
    private void Address_Changed(object sender, SelectionChangedEventArgs e) { if (_ready) UpdateQr(); }
    private void UpdateQr()
    {
        using var data = QRCodeGenerator.GenerateQrCode(PairingUrl, QRCodeGenerator.ECCLevel.M);
        using var qr = new PngByteQRCode(data);
        using var stream = new MemoryStream(qr.GetGraphic(8));
        var image = new BitmapImage(); image.BeginInit(); image.CacheOption = BitmapCacheOption.OnLoad; image.StreamSource = stream; image.EndInit(); image.Freeze();
        QrImage.Source = image;
    }
    private void Inbox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_ready) return;
        var item = Selected;
        DetailView.Visibility = item == null ? Visibility.Collapsed : Visibility.Visible;
        EmptyView.Visibility = item == null ? Visibility.Visible : Visibility.Collapsed;
        PhotoPreview.Source = null; TextPreview.Text = ""; _bitmap = null;
        PhotoTools.Visibility = Visibility.Collapsed;
        if (item == null) return;
        ItemTitle.Text = item.Name; ItemMeta.Text = item.Summary + "  ·  " + item.TimeLabel;
        TextPreview.Visibility = item.Kind == "text" ? Visibility.Visible : Visibility.Collapsed;
        PhotoPreview.Visibility = item.Kind == "image" ? Visibility.Visible : Visibility.Collapsed;
        PreviewError.Visibility = Visibility.Collapsed; CopyButton.IsEnabled = true;
        try
        {
            if (item.Kind == "text") TextPreview.Text = _store.ReadText(item);
            else
            {
                using var stream = File.OpenRead(_store.DataPath(item));
                var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
                var frame = decoder.Frames[0];
                if ((long)frame.PixelWidth * frame.PixelHeight > 80_000_000) throw new NotSupportedException(T("ImageTooLarge"));
                stream.Position = 0;
                var image = new BitmapImage(); image.BeginInit(); image.CacheOption = BitmapCacheOption.OnLoad;
                image.DecodePixelWidth = Math.Min(frame.PixelWidth, 2048); image.StreamSource = stream; image.EndInit(); image.Freeze();
                _bitmap = ImageSupport.Orient(image, ImageSupport.Orientation(frame));
                PhotoTools.Visibility = Visibility.Visible;
            }
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or FileFormatException or ArgumentException or InvalidOperationException)
        {
            PreviewError.Text = T("PreviewUnavailableWindows");
            PreviewError.Visibility = Visibility.Visible; CopyButton.IsEnabled = false;
        }
        UpdatePhotoRotation(item);
        if (SystemParameters.ClientAreaAnimation)
            DetailView.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180)));
    }
    private void UpdatePhotoRotation(InboxItem item)
    {
        var rotation = _bitmap == null ? 0 : _imageRotations.GetValueOrDefault(item.Id);
        PhotoPreview.Source = _bitmap == null ? null : ImageSupport.Rotate(_bitmap, rotation);
        SaveButton.Content = rotation == 0 ? T("SaveAs") : T("SavePngAs");
        SaveOriginalButton.Visibility = rotation == 0 ? Visibility.Collapsed : Visibility.Visible;
    }
    private void RotatePhotoLeft_Click(object sender, RoutedEventArgs e) => RotatePhoto(-90);
    private void RotatePhotoRight_Click(object sender, RoutedEventArgs e) => RotatePhoto(90);
    private void RotatePhoto(int degrees)
    {
        if (_bitmap == null || Selected is not { } item) return;
        var rotation = (_imageRotations.GetValueOrDefault(item.Id) + degrees + 360) % 360;
        if (rotation == 0) _imageRotations.Remove(item.Id);
        else _imageRotations[item.Id] = rotation;
        UpdatePhotoRotation(item);
    }
    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } item) return;
        TryAction(() =>
        {
            if (item.Kind == "text") Clipboard.SetText(_store.ReadText(item));
            else
            {
                // Clipboard receives the full-resolution image, not the reduced preview.
                using var stream = File.OpenRead(_store.DataPath(item));
                var oriented = ImageSupport.ReadOrientedPhoto(stream);
                var data = new DataObject();
                data.SetImage(oriented);
                using var png = new MemoryStream();
                ImageSupport.WritePng(oriented, png);
                data.SetData("PNG", new MemoryStream(png.ToArray()));
                Clipboard.SetDataObject(data, true);
            }
            Notify(T("Copied"));
        });
    }
    private void Save_Click(object sender, RoutedEventArgs e) => SaveItem();
    private void SaveOriginal_Click(object sender, RoutedEventArgs e) => SaveItem(original: true);
    private void SaveItem(bool original = false)
    {
        if (Selected is not { } item) return;
        var rotation = original || _bitmap == null ? 0 : _imageRotations.GetValueOrDefault(item.Id);
        var dialog = new SaveFileDialog
        {
            Title = rotation == 0 ? T("Save") : T("SaveRotatedImage"),
            FileName = rotation != 0 ? Path.GetFileNameWithoutExtension(item.Name) + T("RotatedSuffix")
                : item.Kind == "text" ? "Text-" + item.Received.ToLocalTime().ToString("yyyyMMdd-HHmmss") + ".txt" : item.Name,
            Filter = rotation != 0 ? T("PngImage") + " (*.png)|*.png"
                : item.Kind == "text" ? T("TextFile") + " (*.txt)|*.txt|" + T("AllFiles") + " (*.*)|*.*"
                    : T("OriginalFile") + " (*" + Path.GetExtension(item.Name) + ")|*" + Path.GetExtension(item.Name),
            AddExtension = true, OverwritePrompt = true
        };
        if (dialog.ShowDialog(this) != true) return;
        TryAction(() =>
        {
            var path = _store.DataPath(item);
            if (rotation == 0) File.Copy(path, dialog.FileName, true);
            else ImageSupport.SaveRotatedPng(path, dialog.FileName, rotation);
            Notify(T("Saved", dialog.FileName));
        });
    }
    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } item) return;
        var dialog = new CleanupDialog(this, item);
        dialog.ShowDialog();
        if (dialog.Choice != CleanupChoice.Delete) return;
        TryAction(() => { _store.Delete(item); _imageRotations.Remove(item.Id); Refresh(); Notify(T("Deleted")); });
    }
    private void CopyLink_Click(object sender, RoutedEventArgs e) => TryAction(() => { Clipboard.SetText(PairingUrl); Notify(T("PairingLinkCopied")); });
    private void Pause_Click(object sender, RoutedEventArgs e)
    {
        _server.Paused = !_server.Paused;
        SetReceiverStatus(_server.Paused ? "Paused" : "Ready");
        StatusDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, _server.Paused ? "TextFillColorSecondaryBrush" : "AccentTextFillColorPrimaryBrush");
    }
    private void SetReceiverStatus(string status)
    {
        _status = status;
        StatusLabel.Text = T(status);
        PauseButton.Content = T(_server.Paused ? "Resume" : "Pause");
    }

    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SettingsWindow(this, _store, _speaker, async (limits, directory, speechEnabled, speechLanguage, appearance, uiLanguage) =>
        {
            var wasPaused = _server.Paused;
            await _server.PauseAndDrainAsync();
            try
            {
                var languageChanged = _store.Settings.SpeechLanguage != speechLanguage;
                var notice = await _store.ApplySettingsAsync(limits, directory, speechEnabled, speechLanguage, appearance, uiLanguage);
                if (!speechEnabled || languageChanged) _speaker.Stop();
                return notice;
            }
            finally { _server.Paused = wasPaused; }
        });
        if (dialog.ShowDialog() == true)
        {
            App.ApplyUiLanguage(_store.Settings.UiLanguage);
            App.ApplyAppearance(_store.Settings.Appearance);
            SetReceiverStatus(_status);
            Refresh();
            Notify(dialog.SaveNotice ?? T("SettingsSaved"));
        }
    }
    private bool ConfirmCleanup(bool exiting)
    {
        var items = _store.Items;
        if (items.Length == 0) return true;
        var dialog = new CleanupDialog(this, items, exiting, _store.Settings.Current.MaxInboxBytes);
        dialog.ShowDialog();
        if (dialog.Choice == CleanupChoice.Cancel) return false;
        if (dialog.Choice == CleanupChoice.Keep) return true;
        try { _store.Clear(); _imageRotations.Clear(); Refresh(); Notify(T("InboxCleared")); return true; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Refresh();
            MessageBox.Show(this, T("CouldNotDelete", ex.Message), T("InboxClearTitle"), MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
    }
    private void Rotate_Click(object sender, RoutedEventArgs e)
    {
        TryAction(() => { _server.RotateKey(); UpdateQr(); Notify(T("NewKeyWindows")); });
    }
    private void Guide_Click(object sender, RoutedEventArgs e)
    {
        var window = new Window { Title = T("WindowsShortcutTitle"), Owner = this, Width = 630, Height = 720, WindowStartupLocation = WindowStartupLocation.CenterOwner, FontFamily = FontFamily };
        window.SetResourceReference(BackgroundProperty, "SolidBackgroundFillColorSecondaryBrush");
        var panel = new StackPanel { Margin = new Thickness(30) };
        panel.Children.Add(new TextBlock { Text = T("ShareShortcut"), FontSize = 25, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 18) });
        panel.Children.Add(new TextBlock { Text = T("WindowsShortcutBody"), TextWrapping = TextWrapping.Wrap, FontSize = 14, LineHeight = 22 });
        panel.Children.Add(new TextBlock { Text = T("EndpointLabel"), Margin = new Thickness(0, 24, 0, 7), FontSize = 11 });
        panel.Children.Add(new TextBox { Text = BaseUrl + "/api/receive", IsReadOnly = true, Padding = new Thickness(9) });
        panel.Children.Add(new TextBlock { Text = "HEADER: X-Pocket-Key", Margin = new Thickness(0, 17, 0, 7), FontSize = 11 });
        panel.Children.Add(new TextBox { Text = _server.Key, IsReadOnly = true, Padding = new Thickness(9) });
        var help = new TextBlock { Text = T("ShortcutHelp"), TextWrapping = TextWrapping.Wrap, FontSize = 12, Margin = new Thickness(0, 22, 0, 0), LineHeight = 19 };
        help.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
        panel.Children.Add(help);
        window.Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }; window.Show();
    }
    private void Notify(string message)
    {
        Feedback.Text = message;
        if (SystemParameters.ClientAreaAnimation) Feedback.BeginAnimation(OpacityProperty, new DoubleAnimation(0.3, 1, TimeSpan.FromMilliseconds(220)));
    }
    private void TryAction(Action action)
    {
        try { action(); }
        catch (Exception ex) when (ex is IOException or System.Runtime.InteropServices.ExternalException or UnauthorizedAccessException or NotSupportedException or FileFormatException)
        { Notify(T("ActionFailed", ex.Message)); }
    }
    private async void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (_closed) return;
        e.Cancel = true;
        if (_closing) return;
        _closing = true;
        var wasPaused = _server.Paused;
        try
        {
            IsEnabled = false;
            SetReceiverStatus("Pausing");
            await _server.PauseAndDrainAsync();
            IsEnabled = true;
            if (!ConfirmCleanup(true))
            {
                _server.Paused = wasPaused; _closing = false;
                SetReceiverStatus(wasPaused ? "Paused" : "Ready");
                return;
            }
            IsEnabled = false;
            await _server.DisposeAsync();
            _speaker.Dispose();
            _closed = true; Close();
        }
        catch (Exception ex)
        {
            IsEnabled = true; _closing = false; _server.Paused = wasPaused;
            SetReceiverStatus(wasPaused ? "Paused" : "Ready");
            Notify(T("CloseFailed", ex.Message));
        }
    }
}
