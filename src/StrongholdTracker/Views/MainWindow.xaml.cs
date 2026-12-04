using System.Windows;
using Microsoft.Win32;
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

    public string? GetClipboardText() => Clipboard.ContainsText() ? Clipboard.GetText() : null;

    public string? AskSaveFile(string suggestedFileName)
    {
        var dialog = new SaveFileDialog
        {
            Title = "Welt exportieren",
            FileName = suggestedFileName,
            Filter = "Welt-Datei (*.json)|*.json",
            DefaultExt = ".json",
        };
        return dialog.ShowDialog(this) == true ? dialog.FileName : null;
    }

    public string? AskOpenFile()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Welt importieren",
            Filter = "Welt-Datei (*.json)|*.json|Alle Dateien (*.*)|*.*",
        };
        return dialog.ShowDialog(this) == true ? dialog.FileName : null;
    }

    public ImportConflictChoice AskImportConflict(string worldName) =>
        MessageBox.Show(this,
            $"Die Welt „{worldName}“ gibt es schon.\n\n" +
            "Ja: vorhandene Welt ersetzen\nNein: als Kopie importieren\nAbbrechen: nichts importieren",
            "Welt importieren", MessageBoxButton.YesNoCancel, MessageBoxImage.Question) switch
        {
            MessageBoxResult.Yes => ImportConflictChoice.Replace,
            MessageBoxResult.No => ImportConflictChoice.Copy,
            _ => ImportConflictChoice.Cancel,
        };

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
