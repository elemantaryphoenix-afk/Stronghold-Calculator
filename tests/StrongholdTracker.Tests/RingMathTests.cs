using StrongholdTracker.Models;
using StrongholdTracker.Services;

namespace StrongholdTracker.Tests;

public class RingMathTests
{
    private const double Eps = 1e-9;

    private static double Deg(double degrees) => degrees * Math.PI / 180;

    /// <summary>Smallest absolute difference between two angles.</summary>
    private static double AngleDiff(double a, double b) => Math.Abs(RingMath.NormalizeAngle(a - b));

    // ---- Ring data ----

    [Fact]
    public void RingData_HasEightRingsWith128Strongholds()
    {
        Assert.Equal(8, Ring.All.Count);
        Assert.Equal(128, Ring.All.Sum(r => r.Count));
    }

    [Theory]
    [InlineData(1, 2048)]
    [InlineData(2, 5120)]
    [InlineData(5, 14336)]
    [InlineData(8, 23552)]
    public void MeanRadius_Is2048Plus3072TimesIndex(int ring, double expected)
    {
        Assert.Equal(expected, Ring.ByNumber(ring).MeanRadius);
    }

    // ---- Rule 1: determine the ring ----

    [Theory]
    [InlineData(1280, 0, 1)]
    [InlineData(2816, 0, 1)]
    [InlineData(0, -2000, 1)]
    [InlineData(3000, 4000, 2)]      // distance 5000
    [InlineData(-8000, 0, 3)]
    [InlineData(11000, 0, 4)]
    [InlineData(0, 14000, 5)]
    [InlineData(17000, 0, 6)]
    [InlineData(-20000, 0, 7)]
    [InlineData(0, 24320, 8)]
    public void DetermineRing_FindsRingByDistance(int x, int z, int expectedRing)
    {
        Assert.Equal(expectedRing, RingMath.DetermineRing(x, z)?.Number);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1279, 0)]
    [InlineData(3000, 0)]
    [InlineData(0, -6000)]
    [InlineData(24321, 0)]
    [InlineData(100000, 0)]
    public void DetermineRing_ReturnsNullOutsideAllBands(int x, int z)
    {
        Assert.Null(RingMath.DetermineRing(x, z));
    }

    [Fact]
    public void EffectiveRing_PrefersManualRing()
    {
        var sh = new Stronghold { X = 3500, Z = 0, ManualRing = 2 };
        Assert.Equal(2, RingMath.EffectiveRing(sh)?.Number);

        var auto = new Stronghold { X = 3500, Z = 0 };
        Assert.Null(RingMath.EffectiveRing(auto));
    }

    // ---- Rule 2: angle ----

    [Theory]
    [InlineData(1, 0, 0)]
    [InlineData(0, 1, 90)]      // +Z = south
    [InlineData(-1, 0, 180)]
    [InlineData(0, -1, -90)]
    [InlineData(1, 1, 45)]
    public void AngleOf_UsesAtan2ZX(double x, double z, double expectedDegrees)
    {
        Assert.Equal(Deg(expectedDegrees), RingMath.AngleOf(x, z), 9);
    }

    // ---- Rule 3: slots from a single found stronghold ----

    [Fact]
    public void SingleFound_StartAngleEqualsItsAngle()
    {
        var ring = Ring.ByNumber(2);
        double angle = Deg(37);
        Assert.Equal(angle, RingMath.EstimateStartAngle(ring, [angle])!.Value, 9);
    }

    [Fact]
    public void SingleFound_EstimatesAllOtherSlotsOnMeanRadius()
    {
        var ring = Ring.ByNumber(1); // 3 strongholds, 120° apart
        var found = (X: 2000.0, Z: 0.0); // angle 0

        var est = RingMath.EstimateMissing(ring, [found]);

        Assert.Equal(2, est.Count);
        Assert.Equal([1, 2], est.Select(e => e.SlotIndex));
        Assert.Equal(Deg(120), est[0].Angle, 9);
        Assert.Equal(Deg(-120), est[1].Angle, 9); // 240° normalized

        foreach (var e in est)
        {
            Assert.Equal(2048, RingMath.Distance(e.CenterX, e.CenterZ), 6);
            Assert.Equal(2048 * Math.Cos(e.Angle), e.CenterX, 6);
            Assert.Equal(2048 * Math.Sin(e.Angle), e.CenterZ, 6);
        }

        Assert.Equal(-1024, est[0].RoundedX);
        Assert.Equal(1774, est[0].RoundedZ);
        Assert.Equal(-1024, est[1].RoundedX);
        Assert.Equal(-1774, est[1].RoundedZ);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    public void SingleFound_EstimatesCountMinusOneSlotsSpacedEvenly(int ringNumber)
    {
        var ring = Ring.ByNumber(ringNumber);
        double foundAngle = Deg(-163);
        var found = (ring.MeanRadius * Math.Cos(foundAngle), ring.MeanRadius * Math.Sin(foundAngle));

        var est = RingMath.EstimateMissing(ring, [found]);

        Assert.Equal(ring.Count - 1, est.Count);
        for (int i = 0; i < est.Count; i++)
        {
            int k = est[i].SlotIndex;
            Assert.True(AngleDiff(foundAngle + k * ring.SlotAngle, est[i].Angle) < 1e-9);
        }
    }

    [Fact]
    public void SingleFound_OffBandRadiusStillUsesMeanRadius()
    {
        var ring = Ring.ByNumber(3);
        var est = RingMath.EstimateMissing(ring, [(0.0, -7500.0)]);
        Assert.All(est, e => Assert.Equal(ring.MeanRadius, RingMath.Distance(e.CenterX, e.CenterZ), 6));
    }

    // ---- Rule 4: circular mean for several found strongholds ----

    [Fact]
    public void MultipleFound_StartAngleIsMeanOfOffsets()
    {
        var ring = Ring.ByNumber(2); // 60° slots
        // Slot 0 at 10°+2°, slot 2 at 130°-2° → ideal start 10°
        double start = RingMath.EstimateStartAngle(ring, [Deg(12), Deg(128)])!.Value;
        Assert.True(AngleDiff(start, Deg(10)) < 1e-9, $"start was {start * 180 / Math.PI}°");
    }

    [Fact]
    public void MultipleFound_CircularMeanHandlesWrapAround()
    {
        // Ring 2, 60° slots. Offsets within the slot: 58° and 2° (i.e. -2° and +2° around 0°).
        // The arithmetic mean of the offsets would be 30° - exactly between two slots and wrong.
        var ring = Ring.ByNumber(2);
        double start = RingMath.EstimateStartAngle(ring, [Deg(58), Deg(122)])!.Value;

        double offset = RingMath.NormalizeAngle(start * ring.Count) / ring.Count;
        Assert.True(Math.Abs(offset) < 1e-9, $"offset was {offset * 180 / Math.PI}°");
    }

    [Fact]
    public void MultipleFound_WrapAroundAtMinusPi()
    {
        var ring = Ring.ByNumber(1); // 120° slots
        // Both at ~180°, one on each side of the ±π seam.
        double start = RingMath.EstimateStartAngle(ring, [Deg(178), Deg(-178)])!.Value;
        Assert.True(AngleDiff(start, Deg(180)) < 1e-9, $"start was {start * 180 / Math.PI}°");
    }

    [Fact]
    public void MultipleFound_MissingSlotsExcludeFoundOnes()
    {
        var ring = Ring.ByNumber(3); // 10 strongholds, 36° slots
        var found = new[] { Deg(5), Deg(5 + 36 * 3 + 3), Deg(5 + 36 * 7 - 4) }
            .Select(a => (ring.MeanRadius * Math.Cos(a), ring.MeanRadius * Math.Sin(a)))
            .ToList();

        var est = RingMath.EstimateMissing(ring, found);

        Assert.Equal(7, est.Count);
        Assert.DoesNotContain(est, e => e.SlotIndex is 0 or 3 or 7);
        Assert.Equal(7, est.Select(e => e.SlotIndex).Distinct().Count());
    }

    [Fact]
    public void AllFound_NoEstimatesLeft()
    {
        var ring = Ring.ByNumber(1);
        var found = new[] { 0.0, 120.0, 240.0 }
            .Select(d => (2000 * Math.Cos(Deg(d)), 2000 * Math.Sin(Deg(d))));
        Assert.Empty(RingMath.EstimateMissing(ring, found));
    }

    // ---- Rule 5: search zones ----

    [Fact]
    public void SearchZone_DefaultToleranceIsTenDegreesOverFullBand()
    {
        var ring = Ring.ByNumber(4);
        var est = RingMath.EstimateMissing(ring, [(11000.0, 0.0)]);

        Assert.All(est, e =>
        {
            Assert.Equal(e.Angle - Deg(10), e.Zone.StartAngle, 9);
            Assert.Equal(e.Angle + Deg(10), e.Zone.EndAngle, 9);
            Assert.Equal(ring.MinRadius, e.Zone.MinRadius);
            Assert.Equal(ring.MaxRadius, e.Zone.MaxRadius);
        });
    }

    [Fact]
    public void SearchZone_ToleranceIsConfigurable()
    {
        var ring = Ring.ByNumber(2);
        var est = RingMath.EstimateMissing(ring, [(5000.0, 0.0)], toleranceDegrees: 4);
        Assert.All(est, e => Assert.Equal(Deg(8), e.Zone.EndAngle - e.Zone.StartAngle, 9));
    }

    [Fact]
    public void Estimate_RoundedCoordinatesAreWholeBlocks()
    {
        var ring = Ring.ByNumber(5);
        var est = RingMath.EstimateMissing(ring, [(10000.0, 10000.0)]);
        Assert.All(est, e =>
        {
            Assert.Equal(Math.Round(e.CenterX, MidpointRounding.AwayFromZero), e.RoundedX);
            Assert.Equal(Math.Round(e.CenterZ, MidpointRounding.AwayFromZero), e.RoundedZ);
        });
    }

    // ---- Rule 6: no found stronghold → no estimates ----

    [Fact]
    public void NoFound_NoEstimates()
    {
        foreach (var ring in Ring.All)
        {
            Assert.Empty(RingMath.EstimateMissing(ring, []));
            Assert.Null(RingMath.EstimateStartAngle(ring, []));
        }
    }

    [Fact]
    public void EstimateAll_OnlyRingsWithFoundStrongholdsGetEstimates()
    {
        var strongholds = new List<Stronghold>
        {
            new() { X = 2000, Z = 0 },          // ring 1
            new() { X = 0, Z = -11000 },        // ring 4
            new() { X = 3500, Z = 0 },          // outside, no manual ring → ignored
            new() { X = 3500, Z = 0, ManualRing = 2 },
        };

        var all = RingMath.EstimateAll(strongholds);

        Assert.Equal(8, all.Count);
        Assert.Equal(2, all[0].Estimated.Count);
        Assert.Equal(5, all[1].Estimated.Count);
        Assert.Empty(all[2].Estimated);
        Assert.Equal(14, all[3].Estimated.Count);
        Assert.All(all.Skip(4), r => Assert.Empty(r.Estimated));
        Assert.Equal(3, all.Sum(r => r.Found.Count));
    }

    // ---- Navigation ----

    [Theory]
    [InlineData(0, -10, "N", 0, 180)]
    [InlineData(10, 0, "O", 90, -90)]
    [InlineData(0, 10, "S", 180, 0)]
    [InlineData(-10, 0, "W", 270, 90)]
    [InlineData(10, -10, "NO", 45, -135)]
    [InlineData(-10, 10, "SW", 225, 45)]
    public void Direction_BearingCompassAndYaw(double toX, double toZ, string compass, double bearing, double yaw)
    {
        double b = RingMath.Bearing(0, 0, toX, toZ);
        Assert.Equal(bearing, b, 9);
        Assert.Equal(compass, RingMath.CompassDirection(b));
        Assert.Equal(yaw, RingMath.MinecraftYaw(0, 0, toX, toZ), 9);
    }

    [Fact]
    public void DistanceBetween_IsHorizontalEuclidean()
    {
        Assert.Equal(500, RingMath.DistanceBetween(100, 100, 400, 500), 9);
    }
}
