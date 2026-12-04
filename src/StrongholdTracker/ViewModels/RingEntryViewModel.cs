using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StrongholdTracker.Models;
using StrongholdTracker.Services;

namespace StrongholdTracker.ViewModels;

/// <summary>A found or estimated stronghold in the sidebar list.</summary>
public sealed partial class RingEntryViewModel : ObservableObject
{
    private readonly MainViewModel _owner;

    private RingEntryViewModel(MainViewModel owner, int ringNumber, int x, int z, Stronghold? stronghold, string title)
    {
        _owner = owner;
        RingNumber = ringNumber;
        X = x;
        Z = z;
        Stronghold = stronghold;
        Title = title;
    }

    public static RingEntryViewModel ForFound(MainViewModel owner, int ringNumber, Stronghold s) =>
        new(owner, ringNumber, s.X, s.Z, s, string.IsNullOrWhiteSpace(s.Name) ? "Stronghold" : s.Name!);

    public static RingEntryViewModel ForEstimate(MainViewModel owner, EstimatedStronghold e) =>
        new(owner, e.Ring.Number, e.RoundedX, e.RoundedZ, null, $"Geschätzt (Slot {e.SlotIndex + 1})");

    public int RingNumber { get; }
    public int X { get; }
    public int Z { get; }
    public string Title { get; }

    /// <summary>The stored stronghold, or null for an estimate.</summary>
    public Stronghold? Stronghold { get; }

    public bool IsFound => Stronghold is not null;
    public bool IsEstimated => Stronghold is null;

    public string Note => Stronghold?.Note ?? string.Empty;
    public bool HasNote => !string.IsNullOrWhiteSpace(Note);

    public string CoordinatesText => $"{X} {Z}";

    public string RingHint => Stronghold?.ManualRing is not null ? "Ring manuell gewählt" : string.Empty;

    public IReadOnlyList<StatusOption> StatusOptions => StatusOption.All;

    public StrongholdStatus Status
    {
        get => Stronghold?.Status ?? StrongholdStatus.Found;
        set
        {
            if (Stronghold is null || Stronghold.Status == value) return;
            Stronghold.Status = value;
            OnPropertyChanged();
            _owner.OnStrongholdStatusChanged();
        }
    }

    public string DistanceText
    {
        get
        {
            if (_owner.PlayerPosition is not (int px, int pz)) return "–";
            return $"{RingMath.DistanceBetween(px, pz, X, Z):N0} Blöcke";
        }
    }

    public string DirectionText
    {
        get
        {
            if (_owner.PlayerPosition is not (int px, int pz)) return "Spielerposition eingeben";
            if (px == X && pz == Z) return "hier";
            double bearing = RingMath.Bearing(px, pz, X, Z);
            double yaw = RingMath.MinecraftYaw(px, pz, X, Z);
            return $"{RingMath.CompassDirection(bearing)}  ·  Blickrichtung {yaw:0.0}°";
        }
    }

    public void RefreshNavigation()
    {
        OnPropertyChanged(nameof(DistanceText));
        OnPropertyChanged(nameof(DirectionText));
    }

    [RelayCommand]
    private void CopyCoordinates() => _owner.CopyToClipboard(CoordinatesText);

    [RelayCommand]
    private void Delete()
    {
        if (Stronghold is not null)
            _owner.DeleteStronghold(Stronghold);
    }
}
