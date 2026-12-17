using System.Windows;

namespace PocketBridge;

public enum CleanupChoice { Keep, Delete, Cancel }

public partial class CleanupDialog : Window
{
    public CleanupChoice Choice { get; private set; }
    public CleanupDialog(Window owner, InboxItem[] items, bool exiting, long capacityBytes)
    {
        InitializeComponent(); Owner = owner;
        Choice = exiting ? CleanupChoice.Cancel : CleanupChoice.Keep;
        Title = UiText.T(exiting ? "ClosePocketBridge" : "PersistedInbox");
        Heading.Text = UiText.T(exiting ? "ClearBeforeExit" : "DeleteOldItems");
        UsageLabel.Text = StorageUsage(items.Sum(item => item.Size), capacityBytes);
        Description.Text = UiText.T("CleanupChoices", items.Length);
        CancelButton.Visibility = exiting ? Visibility.Visible : Visibility.Collapsed;
    }
    public CleanupDialog(Window owner, InboxItem item)
    {
        InitializeComponent();
        Owner = owner;
        Choice = CleanupChoice.Cancel;
        Title = Heading.Text = UiText.T("DeleteItemQuestion");
        Description.Text = UiText.T("DeleteItemBody", item.Name);
        Description.Margin = new Thickness(0, 0, 0, 20);
        UsageLabel.Visibility = CleanupWarning.Visibility = KeepButton.Visibility = Visibility.Collapsed;
        KeepButton.IsDefault = false;
        CancelButton.IsDefault = true;
        DeleteButton.Content = UiText.T("DeleteItem");
    }
    public static string StorageUsage(long usedBytes, long capacityBytes) => StorageCapacity.Usage(usedBytes, capacityBytes);
    private void Delete_Click(object sender, RoutedEventArgs e) { Choice = CleanupChoice.Delete; DialogResult = true; }
    private void Keep_Click(object sender, RoutedEventArgs e) { Choice = CleanupChoice.Keep; DialogResult = true; }
    private void Cancel_Click(object sender, RoutedEventArgs e) { Choice = CleanupChoice.Cancel; DialogResult = false; }
}
