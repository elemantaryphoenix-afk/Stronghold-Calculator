namespace StrongholdTracker.Models;

public enum StrongholdStatus
{
    Found,
    PortalActivated,
    Looted,
}

/// <summary>A stronghold the user has found and entered.</summary>
public sealed class Stronghold
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public int X { get; set; }
    public int Z { get; set; }
    public string? Name { get; set; }
    public string? Note { get; set; }
    public StrongholdStatus Status { get; set; } = StrongholdStatus.Found;

    /// <summary>
    /// Ring chosen manually by the user. Only set when the distance lies outside all ring bands.
    /// </summary>
    public int? ManualRing { get; set; }
}
