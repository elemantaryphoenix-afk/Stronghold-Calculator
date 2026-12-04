using StrongholdTracker.Models;

namespace StrongholdTracker.ViewModels;

/// <summary>Stronghold status with its German display text.</summary>
public sealed record StatusOption(StrongholdStatus Value, string Label)
{
    public static IReadOnlyList<StatusOption> All { get; } =
    [
        new(StrongholdStatus.Found, "Gefunden"),
        new(StrongholdStatus.PortalActivated, "Portal aktiviert"),
        new(StrongholdStatus.Looted, "Geplündert"),
    ];

    public static string LabelOf(StrongholdStatus status) =>
        All.First(o => o.Value == status).Label;
}

/// <summary>Entry of the ring selection: null = automatic.</summary>
public sealed record RingOption(int? Number, string Label)
{
    public static IReadOnlyList<RingOption> All { get; } =
        new[] { new RingOption(null, "Automatisch") }
            .Concat(Models.Ring.All.Select(r => new RingOption(r.Number, $"Ring {r.Number}")))
            .ToList();
}
