using System.Windows;

namespace Swdm2.App.Views;

public partial class ConfirmUpdateDialog : Window
{
    public ConfirmUpdateDialog(int count)
    {
        InitializeComponent();
        CountText.Text = $"即将把 {count} 个 Mod 更新加入下载队列。";
        Loaded += (_, _) => CancelButton.Focus();
    }
    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
    private void Confirm_Click(object sender, RoutedEventArgs e) => DialogResult = true;
    public static Task<bool> ConfirmAsync(int count)
    {
        var dialog = new ConfirmUpdateDialog(count);
        if (Application.Current?.MainWindow is { IsVisible: true } owner) dialog.Owner = owner;
        return Task.FromResult(dialog.ShowDialog() == true);
    }
}
