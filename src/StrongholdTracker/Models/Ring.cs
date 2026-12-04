namespace StrongholdTracker.Models;

/// <summary>
/// One of the 8 concentric stronghold rings of a Minecraft Java Edition world.
/// </summary>
/// <param name="Number">1-based ring number.</param>
/// <param name="Count">Number of strongholds in the ring.</param>
/// <param name="MinRadius">Inner edge of the ring band in blocks.</param>
/// <param name="MaxRadius">Outer edge of the ring band in blocks.</param>
public sealed record Ring(int Number, int Count, double MinRadius, double MaxRadius)
{
    /// <summary>Mean radius: 2048 + 3072 * i (i = 0-based ring index).</summary>
    public double MeanRadius => 2048 + 3072 * (Number - 1);

    /// <summary>Ideal angular distance between neighbouring strongholds, in radians.</summary>
    public double SlotAngle => 2 * Math.PI / Count;

    public bool Contains(double distance) => distance >= MinRadius && distance <= MaxRadius;

    /// <summary>Fixed Java Edition ring data. Do not change without a source.</summary>
    public static IReadOnlyList<Ring> All { get; } =
    [
        new Ring(1, 3, 1280, 2816),
        new Ring(2, 6, 4352, 5888),
        new Ring(3, 10, 7424, 8960),
        new Ring(4, 15, 10496, 12032),
        new Ring(5, 21, 13568, 15104),
        new Ring(6, 28, 16640, 18176),
        new Ring(7, 36, 19712, 21248),
        new Ring(8, 9, 22784, 24320),
    ];

    public static Ring ByNumber(int number) =>
        All.FirstOrDefault(r => r.Number == number)
        ?? throw new ArgumentOutOfRangeException(nameof(number), number, "Ring number must be 1-8.");
}
