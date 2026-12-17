using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace PocketBridge.Desktop;

internal static class Dialogs
{
    public static async Task<string> Choose(Window owner, string title, string message, params string[] choices)
    {
        var dialog = new Window { Title = title, Width = 530, SizeToContent = SizeToContent.Height, CanResize = false, WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 9, Margin = new Thickness(0, 22, 0, 0) };
        var defaultChoice = choices.Contains("Keep") ? "Keep" : choices.Contains("Cancel") ? "Cancel" : choices[0];
        var cancelChoice = choices.Contains("Cancel") ? "Cancel" : defaultChoice;
        foreach (var choice in choices)
        {
            var button = new Button { Content = UiText.T(choice), IsDefault = choice == defaultChoice, IsCancel = choice == cancelChoice };
            if (choice is "DeleteEntries" or "DeleteItem") button.Classes.Add("danger");
            else if (button.IsDefault && choice != "Cancel") button.Classes.Add("accent");
            button.Click += (_, _) => dialog.Close(choice);
            buttons.Children.Add(button);
        }
        dialog.Content = new StackPanel { Margin = new Thickness(26), Spacing = 12, Children =
        {
            new TextBlock { Text = title, FontSize = 22, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap },
            new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap, FontSize = 14, LineHeight = 21 },
            buttons
        }};
        dialog.Opened += (_, _) => buttons.Children.OfType<Button>().Single(button => button.IsDefault).Focus();
        return await dialog.ShowDialog<string?>(owner) ?? "Cancel";
    }
    public static async Task<bool> Cleanup(Window owner, InboxStore store, bool exiting)
    {
        var items = store.Items;
        if (items.Length == 0) return true;
        var usage = StorageCapacity.Usage(store.UsedBytes, store.Settings.Current.MaxInboxBytes);
        var choices = exiting ? new[] { "Cancel", "DeleteEntries", "Keep" } : ["DeleteEntries", "Keep"];
        var result = await Choose(owner, UiText.T(exiting ? "ClearBeforeExit" : "DeleteOldItems"),
            usage + "\n\n" + UiText.T("CleanupChoicesMint", items.Length), choices);
        if (result == "DeleteEntries") store.Clear();
        return !exiting || result != "Cancel";
    }
}
