using StrongholdTracker.Models;

namespace StrongholdTracker.Services;

/// <summary>Search zone of an estimated stronghold: a ring segment across the full ring band.</summary>
/// <param name="StartAngle">Lower angle of the segment in radians (atan2(z, x) convention).</param>
/// <param name="EndAngle">Upper angle of the segment in radians. Always StartAngle + 2 * tolerance.</param>
public sealed record SearchZone(double StartAngle, double EndAngle, double MinRadius, double MaxRadius);

/// <summary>Estimated position of a stronghold that has not been found yet.</summary>
public sealed record EstimatedStronghold(
    Ring Ring,
    int SlotIndex,
    double Angle,
    double CenterX,
    double CenterZ,
    SearchZone Zone)
{
    /// <summary>Center X rounded to whole blocks, for reading off.</summary>
    public int RoundedX => (int)Math.Round(CenterX, MidpointRounding.AwayFromZero);

    /// <summary>Center Z rounded to whole blocks, for reading off.</summary>
    public int RoundedZ => (int)Math.Round(CenterZ, MidpointRounding.AwayFromZero);
}

/// <summary>Found and estimated strongholds of one ring.</summary>
public sealed record RingEstimate(
    Ring Ring,
    IReadOnlyList<Stronghold> Found,
    IReadOnlyList<EstimatedStronghold> Estimated,
    double? StartAngle);

/// <summary>Pure estimation logic for stronghold positions. No UI dependencies.</summary>
public static class RingMath
{
    public const double DefaultToleranceDegrees = 10;

    public static double Distance(double x, double z) => Math.Sqrt(x * x + z * z);

    /// <summary>Rule 1: the ring band containing the distance from the origin, or null if none does.</summary>
    public static Ring? DetermineRing(double x, double z)
    {
        double distance = Distance(x, z);
        return Ring.All.FirstOrDefault(r => r.Contains(distance));
    }

    /// <summary>Ring of a stored stronghold: the manual choice if set, otherwise determined by distance.</summary>
    public static Ring? EffectiveRing(Stronghold stronghold) =>
        stronghold.ManualRing is int number
            ? Ring.ByNumber(number)
            : DetermineRing(stronghold.X, stronghold.Z);

    /// <summary>Rule 2: angle of a position, atan2(z, x), in radians (-π, π].</summary>
    public static double AngleOf(double x, double z) => Math.Atan2(z, x);

    /// <summary>Normalizes an angle to (-π, π].</summary>
    public static double NormalizeAngle(double angle)
    {
        double a = Math.IEEERemainder(angle, 2 * Math.PI);
        return a <= -Math.PI ? a + 2 * Math.PI : a;
    }

    /// <summary>
    /// Rule 3 + 4: start angle of the ring's slot pattern.
    /// The offsets of the found angles within one slot are averaged circularly:
    /// each angle is multiplied by the slot count, which maps the slot period onto a full circle,
    /// the circular mean is taken there and divided back.
    /// With one stronghold this returns an angle equivalent to its own angle (mod slot angle).
    /// Returns null without found angles.
    /// </summary>
    public static double? EstimateStartAngle(Ring ring, IEnumerable<double> foundAngles)
    {
        var angles = foundAngles.ToList();
        if (angles.Count == 0)
            return null;

        double sumSin = 0, sumCos = 0;
        foreach (double a in angles)
        {
            sumSin += Math.Sin(a * ring.Count);
            sumCos += Math.Cos(a * ring.Count);
        }

        // Offsets cancel each other out completely: no meaningful mean, fall back to the first one.
        if (Math.Abs(sumSin) < 1e-12 && Math.Abs(sumCos) < 1e-12)
            return NormalizeAngle(angles[0]);

        double meanScaled = Math.Atan2(sumSin, sumCos);
        double start = meanScaled / ring.Count;

        // Pick the equivalent start angle closest to the first found stronghold, so that
        // with a single stronghold the start angle equals its own angle.
        double k = Math.Round(NormalizeAngle(angles[0] - start) / ring.SlotAngle);
        return NormalizeAngle(start + k * ring.SlotAngle);
    }

    /// <summary>Slot index (0 … Count-1) of an angle relative to the start angle.</summary>
    public static int SlotIndexOf(Ring ring, double startAngle, double angle)
    {
        double diff = angle - startAngle;
        diff -= 2 * Math.PI * Math.Floor(diff / (2 * Math.PI)); // [0, 2π)
        int k = (int)Math.Round(diff / ring.SlotAngle);
        return k % ring.Count;
    }

    /// <summary>
    /// Rules 3-6: estimated positions of all missing strongholds of a ring.
    /// Returns an empty list if nothing was found in the ring.
    /// </summary>
    public static IReadOnlyList<EstimatedStronghold> EstimateMissing(
        Ring ring,
        IEnumerable<(double X, double Z)> found,
        double toleranceDegrees = DefaultToleranceDegrees)
    {
        var angles = found.Select(p => AngleOf(p.X, p.Z)).ToList();
        double? start = EstimateStartAngle(ring, angles);
        if (start is not double startAngle)
            return [];

        var occupied = angles.Select(a => SlotIndexOf(ring, startAngle, a)).ToHashSet();
        double tolerance = toleranceDegrees * Math.PI / 180;

        var result = new List<EstimatedStronghold>();
        for (int k = 0; k < ring.Count; k++)
        {
            if (occupied.Contains(k))
                continue;

            double angle = NormalizeAngle(startAngle + k * ring.SlotAngle);
            result.Add(new EstimatedStronghold(
                ring,
                k,
                angle,
                ring.MeanRadius * Math.Cos(angle),
                ring.MeanRadius * Math.Sin(angle),
                new SearchZone(angle - tolerance, angle + tolerance, ring.MinRadius, ring.MaxRadius)));
        }

        return result;
    }

    /// <summary>Groups the strongholds of a world by ring and estimates the missing ones for all 8 rings.</summary>
    public static IReadOnlyList<RingEstimate> EstimateAll(
        IEnumerable<Stronghold> strongholds,
        double toleranceDegrees = DefaultToleranceDegrees)
    {
        var byRing = strongholds
            .Select(s => (Stronghold: s, Ring: EffectiveRing(s)))
            .Where(t => t.Ring is not null)
            .ToLookup(t => t.Ring!.Number, t => t.Stronghold);

        return Ring.All.Select(ring =>
        {
            var found = byRing[ring.Number].ToList();
            var positions = found.Select(s => ((double)s.X, (double)s.Z)).ToList();
            return new RingEstimate(
                ring,
                found,
                EstimateMissing(ring, positions, toleranceDegrees),
                EstimateStartAngle(ring, positions.Select(p => AngleOf(p.Item1, p.Item2))));
        }).ToList();
    }

    // ---- Navigation from the player position ----

    /// <summary>Horizontal distance between two positions in blocks.</summary>
    public static double DistanceBetween(double fromX, double fromZ, double toX, double toZ) =>
        Distance(toX - fromX, toZ - fromZ);

    /// <summary>Compass bearing in degrees [0, 360): 0 = north (-Z), 90 = east (+X), 180 = south (+Z), 270 = west (-X).</summary>
    public static double Bearing(double fromX, double fromZ, double toX, double toZ)
    {
        double deg = Math.Atan2(toX - fromX, -(toZ - fromZ)) * 180 / Math.PI;
        return deg < 0 ? deg + 360 : deg;
    }

    /// <summary>
    /// Minecraft yaw (F3 "Facing") in degrees (-180, 180] to look at the target:
    /// 0 = south, 90 = west, ±180 = north, -90 = east.
    /// </summary>
    public static double MinecraftYaw(double fromX, double fromZ, double toX, double toZ)
    {
        double yaw = Bearing(fromX, fromZ, toX, toZ) - 180;
        return yaw <= -180 ? yaw + 360 : yaw;
    }

    private static readonly string[] CompassNames = ["N", "NO", "O", "SO", "S", "SW", "W", "NW"];

    /// <summary>German 8-point compass direction (N, NO, O, SO, S, SW, W, NW) for a bearing.</summary>
    public static string CompassDirection(double bearing)
    {
        int index = (int)Math.Round(bearing / 45) % 8;
        if (index < 0) index += 8;
        return CompassNames[index];
    }
}
