namespace StrongholdTracker.Models;

/// <summary>A world or server. Stored as one JSON file.</summary>
public sealed class World
{
    public const int CurrentVersion = 1;

    /// <summary>File format version, used for migrating old files.</summary>
    public int Version { get; set; } = CurrentVersion;

    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "Neue Welt";
    public List<Stronghold> Strongholds { get; set; } = [];

    public int? PlayerX { get; set; }
    public int? PlayerZ { get; set; }

    /// <summary>Angular tolerance of the search zones, in degrees (±).</summary>
    public double ToleranceDegrees { get; set; } = 10;
}
