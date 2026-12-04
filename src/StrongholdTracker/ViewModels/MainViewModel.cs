using System.IO;
using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StrongholdTracker.Models;
using StrongholdTracker.Services;

namespace StrongholdTracker.ViewModels;

/// <summary>What to do when an imported world already exists.</summary>
public enum ImportConflictChoice
{
    Replace,
    Copy,
    Cancel,
}

/// <summary>UI services the view model needs from the window.</summary>
public interface IUiServices
{
    void CopyToClipboard(string text);
    string? GetClipboardText();
    bool Confirm(string message, string title);
    void ShowError(string message);

    /// <summary>Asks for a file to save to. Returns null if cancelled.</summary>
    string? AskSaveFile(string suggestedFileName);

    /// <summary>Asks for a JSON file to open. Returns null if cancelled.</summary>
    string? AskOpenFile();

    ImportConflictChoice AskImportConflict(string worldName);
}

public sealed partial class MainViewModel : ObservableObject
{
    private readonly WorldStorage _storage;
    private readonly IUiServices _ui;
    private bool _loadingWorld;

    public MainViewModel(WorldStorage storage, IUiServices ui)
    {
        _storage = storage;
        _ui = ui;

        var errors = new List<string>();
        foreach (var world in storage.LoadAll(errors))
            Worlds.Add(new WorldItemViewModel(world));

        if (errors.Count > 0)
            _ui.ShowError("Einige Welt-Dateien konnten nicht gelesen werden und wurden übersprungen:\n\n"
                          + string.Join("\n", errors));

        if (Worlds.Count == 0)
        {
            var world = new World { Name = "Meine Welt" };
            Save(world);
            Worlds.Add(new WorldItemViewModel(world));
        }

        SelectedWorld = Worlds[0];
    }

    // ---- Worlds ----

    public ObservableCollection<WorldItemViewModel> Worlds { get; } = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(DeleteWorldCommand))]
    private WorldItemViewModel? _selectedWorld;

    partial void OnSelectedWorldChanged(WorldItemViewModel? value)
    {
        _loadingWorld = true;
        try
        {
            var world = value?.Model;
            PlayerXText = world?.PlayerX?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
            PlayerZText = world?.PlayerZ?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
            ToleranceDegrees = world?.ToleranceDegrees ?? RingMath.DefaultToleranceDegrees;
        }
        finally
        {
            _loadingWorld = false;
        }

        OnPropertyChanged(nameof(WorldName));
        _expandedRings.Clear();
        Rebuild();
    }

    private World? CurrentWorld => SelectedWorld?.Model;

    public string WorldName
    {
        get => SelectedWorld?.Name ?? string.Empty;
        set
        {
            if (SelectedWorld is null || SelectedWorld.Name == value) return;
            SelectedWorld.Name = value;
            OnPropertyChanged();
            Save(SelectedWorld.Model);
        }
    }

    [RelayCommand]
    private void NewWorld()
    {
        int n = 1;
        string name;
        do
        {
            name = n == 1 ? "Neue Welt" : $"Neue Welt {n}";
            n++;
        } while (Worlds.Any(w => w.Name == name));

        var world = new World { Name = name };
        Save(world);
        var item = new WorldItemViewModel(world);
        Worlds.Add(item);
        SelectedWorld = item;
        StatusMessage = $"Welt „{name}“ angelegt. Der Name lässt sich oben ändern.";
    }

    private bool CanDeleteWorld() => SelectedWorld is not null && Worlds.Count > 1;

    [RelayCommand(CanExecute = nameof(CanDeleteWorld))]
    private void DeleteWorld()
    {
        if (SelectedWorld is not { } item) return;
        if (!_ui.Confirm($"Welt „{item.Name}“ mit {item.Model.Strongholds.Count} Stronghold(s) endgültig löschen?",
                         "Welt löschen"))
            return;

        try
        {
            _storage.Delete(item.Model);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _ui.ShowError($"Die Welt konnte nicht gelöscht werden:\n{ex.Message}");
            return;
        }

        int index = Worlds.IndexOf(item);
        Worlds.Remove(item);
        SelectedWorld = Worlds[Math.Min(index, Worlds.Count - 1)];
        DeleteWorldCommand.NotifyCanExecuteChanged();
        StatusMessage = $"Welt „{item.Name}“ gelöscht.";
    }

    // ---- Import / export ----

    [RelayCommand]
    private void ExportWorld()
    {
        if (CurrentWorld is not { } world) return;
        string? path = _ui.AskSaveFile(SafeFileName(world.Name) + ".json");
        if (path is null) return;

        try
        {
            File.WriteAllText(path, WorldStorage.Serialize(world));
            StatusMessage = $"Welt „{world.Name}“ exportiert nach {path}.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _ui.ShowError($"Export fehlgeschlagen:\n{ex.Message}");
        }
    }

    [RelayCommand]
    private void ImportFromFile()
    {
        string? path = _ui.AskOpenFile();
        if (path is null) return;

        string json;
        try
        {
            json = File.ReadAllText(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _ui.ShowError($"Die Datei konnte nicht gelesen werden:\n{ex.Message}");
            return;
        }
        Import(json);
    }

    [RelayCommand]
    private void ImportFromClipboard()
    {
        string? json = null;
        try
        {
            json = _ui.GetClipboardText();
        }
        catch (Exception ex)
        {
            _ui.ShowError($"Die Zwischenablage konnte nicht gelesen werden:\n{ex.Message}");
            return;
        }

        if (string.IsNullOrWhiteSpace(json))
        {
            _ui.ShowError("Die Zwischenablage enthält keinen Text. Exportiere die Welt zuerst (z. B. in der Web-App) und kopiere sie.");
            return;
        }
        Import(json);
    }

    private void Import(string json)
    {
        World imported;
        try
        {
            imported = WorldStorage.Deserialize(json);
        }
        catch (Exception ex) when (ex is System.Text.Json.JsonException or InvalidOperationException)
        {
            _ui.ShowError($"Das ist keine gültige Welt-Datei:\n{ex.Message}");
            return;
        }

        var existing = Worlds.FirstOrDefault(w => w.Model.Id == imported.Id);
        if (existing is not null)
        {
            switch (_ui.AskImportConflict(existing.Name))
            {
                case ImportConflictChoice.Replace:
                    Worlds.Remove(existing);
                    break;
                case ImportConflictChoice.Copy:
                    imported = WorldStorage.CreateCopy(imported);
                    break;
                default:
                    return;
            }
        }

        Save(imported);
        var item = new WorldItemViewModel(imported);
        Worlds.Add(item);
        SelectedWorld = item;
        DeleteWorldCommand.NotifyCanExecuteChanged();
        StatusMessage = $"Welt „{imported.Name}“ mit {imported.Strongholds.Count} Stronghold(s) importiert.";
    }

    private static string SafeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        string safe = new(name.Select(c => invalid.Contains(c) ? '_' : c).ToArray());
        return string.IsNullOrWhiteSpace(safe) ? "Welt" : safe.Trim();
    }

    // ---- Player position & tolerance ----

    [ObservableProperty]
    private string _playerXText = string.Empty;

    [ObservableProperty]
    private string _playerZText = string.Empty;

    partial void OnPlayerXTextChanged(string value) => OnPlayerPositionEdited();
    partial void OnPlayerZTextChanged(string value) => OnPlayerPositionEdited();

    /// <summary>Player position, if both coordinates are valid.</summary>
    public (int X, int Z)? PlayerPosition =>
        TryParseCoordinate(PlayerXText, out int x) && TryParseCoordinate(PlayerZText, out int z) ? (x, z) : null;

    private void OnPlayerPositionEdited()
    {
        if (_loadingWorld || CurrentWorld is not { } world) return;

        world.PlayerX = TryParseCoordinate(PlayerXText, out int x) ? x : null;
        world.PlayerZ = TryParseCoordinate(PlayerZText, out int z) ? z : null;
        Save(world);
        Rebuild();
    }

    [ObservableProperty]
    private double _toleranceDegrees = RingMath.DefaultToleranceDegrees;

    partial void OnToleranceDegreesChanged(double value)
    {
        OnPropertyChanged(nameof(ToleranceText));
        if (_loadingWorld || CurrentWorld is not { } world) return;
        world.ToleranceDegrees = value;
        Save(world);
        Rebuild();
    }

    public string ToleranceText => $"±{ToleranceDegrees:0}°";

    // ---- New stronghold form ----

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(InputInfo), nameof(InputIsOutsideRings))]
    private string _inputX = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(InputInfo), nameof(InputIsOutsideRings))]
    private string _inputZ = string.Empty;

    [ObservableProperty]
    private string _inputName = string.Empty;

    [ObservableProperty]
    private string _inputNote = string.Empty;

    [ObservableProperty]
    private StrongholdStatus _inputStatus = StrongholdStatus.Found;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(InputInfo), nameof(InputIsOutsideRings))]
    private RingOption _inputRing = RingOption.All[0];

    public IReadOnlyList<StatusOption> StatusOptions => StatusOption.All;
    public IReadOnlyList<RingOption> RingOptions => RingOption.All;

    /// <summary>True if the entered position lies outside all ring bands and no ring was chosen manually.</summary>
    public bool InputIsOutsideRings =>
        InputRing.Number is null
        && TryParseCoordinate(InputX, out int x) && TryParseCoordinate(InputZ, out int z)
        && RingMath.DetermineRing(x, z) is null;

    public string InputInfo
    {
        get
        {
            if (!TryParseCoordinate(InputX, out int x) || !TryParseCoordinate(InputZ, out int z))
                return "X und Z als ganze Zahlen eingeben (Y wird nicht benötigt).";

            double distance = RingMath.Distance(x, z);
            var ring = RingMath.DetermineRing(x, z);
            string text = $"Abstand zum Ursprung: {distance:N0} Blöcke";

            if (InputRing.Number is int manual)
                return $"{text}  →  Ring {manual} (manuell gewählt)";
            if (ring is not null)
                return $"{text}  →  Ring {ring.Number}";
            return $"{text}. Das liegt außerhalb aller Ringbänder – bitte den Ring manuell wählen.";
        }
    }

    [RelayCommand]
    private void AddStronghold()
    {
        if (CurrentWorld is not { } world) return;

        if (!TryParseCoordinate(InputX, out int x) || !TryParseCoordinate(InputZ, out int z))
        {
            StatusMessage = "Bitte gültige ganze Zahlen für X und Z eingeben.";
            return;
        }

        if (InputIsOutsideRings)
        {
            StatusMessage = "Position liegt außerhalb aller Ringbänder. Bitte den Ring manuell wählen.";
            return;
        }

        var stronghold = new Stronghold
        {
            X = x,
            Z = z,
            Name = string.IsNullOrWhiteSpace(InputName) ? null : InputName.Trim(),
            Note = string.IsNullOrWhiteSpace(InputNote) ? null : InputNote.Trim(),
            Status = InputStatus,
            ManualRing = InputRing.Number,
        };
        world.Strongholds.Add(stronghold);
        Save(world);
        if (RingMath.EffectiveRing(stronghold) is { } addedRing)
            _expandedRings[addedRing.Number] = true;

        InputX = InputZ = InputName = InputNote = string.Empty;
        InputStatus = StrongholdStatus.Found;
        InputRing = RingOption.All[0];

        Rebuild();
        StatusMessage = $"Stronghold bei {x} {z} eingetragen (Ring {RingMath.EffectiveRing(stronghold)?.Number}).";
    }

    // ---- Sidebar & map ----

    [ObservableProperty]
    private IReadOnlyList<RingGroupViewModel> _ringGroups = [];

    [ObservableProperty]
    private MapData _mapData = MapData.Empty;

    [ObservableProperty]
    private string _statusMessage = "Bereit.";

    /// <summary>Expanded state per ring number; rings without an entry here use the default (expanded if something was found).</summary>
    private readonly Dictionary<int, bool> _expandedRings = [];

    private void Rebuild()
    {
        var world = CurrentWorld;
        var estimates = RingMath.EstimateAll(world?.Strongholds ?? [], ToleranceDegrees);
        var player = PlayerPosition;

        RingGroups = estimates.Select(r =>
        {
            var found = r.Found.Select(s => RingEntryViewModel.ForFound(this, r.Ring.Number, s));
            var estimated = r.Estimated.Select(e => RingEntryViewModel.ForEstimate(this, e));
            if (player is (int px, int pz))
                estimated = estimated.OrderBy(e => RingMath.DistanceBetween(px, pz, e.X, e.Z));
            bool expanded = _expandedRings.TryGetValue(r.Ring.Number, out bool e) ? e : r.Found.Count > 0;
            return new RingGroupViewModel(r.Ring, r.Found.Count, found.Concat(estimated).ToList(),
                                          expanded, (ring, value) => _expandedRings[ring] = value);
        }).ToList();

        MapData = new MapData(estimates, player?.X, player?.Z);
    }

    internal void OnStrongholdStatusChanged()
    {
        if (CurrentWorld is not { } world) return;
        Save(world);
        // The list entry already shows the new status; only the map needs redrawing.
        MapData = new MapData(MapData.Rings, MapData.PlayerX, MapData.PlayerZ);
    }

    internal void DeleteStronghold(Stronghold stronghold)
    {
        if (CurrentWorld is not { } world) return;
        string label = string.IsNullOrWhiteSpace(stronghold.Name) ? $"bei {stronghold.X} {stronghold.Z}" : $"„{stronghold.Name}“";
        if (!_ui.Confirm($"Stronghold {label} löschen?", "Stronghold löschen"))
            return;

        world.Strongholds.Remove(stronghold);
        Save(world);
        Rebuild();
        StatusMessage = $"Stronghold {label} gelöscht.";
    }

    internal void CopyToClipboard(string text)
    {
        try
        {
            _ui.CopyToClipboard(text);
            StatusMessage = $"„{text}“ in die Zwischenablage kopiert.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Kopieren fehlgeschlagen: {ex.Message}";
        }
    }

    // ---- Helpers ----

    private void Save(World world)
    {
        try
        {
            _storage.Save(world);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            StatusMessage = $"Speichern fehlgeschlagen: {ex.Message}";
        }
    }

    private static bool TryParseCoordinate(string? text, out int value) =>
        int.TryParse(text?.Trim().Replace('−', '-'), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value);
}
