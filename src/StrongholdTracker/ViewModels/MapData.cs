using StrongholdTracker.Services;

namespace StrongholdTracker.ViewModels;

/// <summary>
/// Snapshot of everything the map draws. A class (reference equality) on purpose:
/// every new instance must trigger a redraw, even if the content compares equal.
/// </summary>
public sealed class MapData
{
    public MapData(IReadOnlyList<RingEstimate> rings, int? playerX, int? playerZ)
    {
        Rings = rings;
        PlayerX = playerX;
        PlayerZ = playerZ;
    }

    public IReadOnlyList<RingEstimate> Rings { get; }
    public int? PlayerX { get; }
    public int? PlayerZ { get; }

    public static MapData Empty { get; } = new(RingMath.EstimateAll([]), null, null);
}
