using StrongholdTracker.Models;

namespace StrongholdTracker.ViewModels;

/// <summary>One ring in the sidebar list.</summary>
public sealed class RingGroupViewModel
{
    private readonly Action<int, bool> _onExpandedChanged;
    private bool _isExpanded;

    public RingGroupViewModel(Ring ring, int foundCount, IReadOnlyList<RingEntryViewModel> entries,
                              bool isExpanded, Action<int, bool> onExpandedChanged)
    {
        Ring = ring;
        Entries = entries;
        FoundCount = foundCount;
        _isExpanded = isExpanded;
        _onExpandedChanged = onExpandedChanged;
    }

    public Ring Ring { get; }
    public int FoundCount { get; }
    public IReadOnlyList<RingEntryViewModel> Entries { get; }

    public string Header => $"Ring {Ring.Number}  ·  {FoundCount}/{Ring.Count} gefunden";

    public string BandText => $"{Ring.MinRadius:N0} – {Ring.MaxRadius:N0} Blöcke";

    public bool HasEntries => Entries.Count > 0;

    /// <summary>Expanded state; remembered by the owner so it survives list rebuilds.</summary>
    public bool IsExpanded
    {
        get => _isExpanded;
        set
        {
            if (_isExpanded == value) return;
            _isExpanded = value;
            _onExpandedChanged(Ring.Number, value);
        }
    }
}
