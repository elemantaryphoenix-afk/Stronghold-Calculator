using System.Windows;
using StrongholdTracker.Services;
using StrongholdTracker.ViewModels;

namespace StrongholdTracker.Views;

public partial class MainWindow : Window, IUiServices
{
    public MainWindow()
    {
        InitializeComponent();
        DataContext = new MainViewModel(new WorldStorage(WorldStorage.DefaultDirectory), this);
    }

    public void CopyToClipboard(string text) => Clipboard.SetText(text);

    public bool Confirm(string message, string title) =>
        MessageBox.Show(this, message, title, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

    public void ShowError(string message)
    {
        // May be called from the view model constructor, before the window is shown.
        if (IsLoaded)
            MessageBox.Show(this, message, "Stronghold Ring Tracker", MessageBoxButton.OK, MessageBoxImage.Warning);
        else
            MessageBox.Show(message, "Stronghold Ring Tracker", MessageBoxButton.OK, MessageBoxImage.Warning);
    }
}
