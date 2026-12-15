using App2d.Core.Geometry.Bounds;
using App2d.Core.Geometry.Meshes;

namespace App2d.Tests.Geometry;

public sealed class CapsuleFit2DTests
{
    private static readonly Vector2f[] Rectangle = [new(-2, -1), new(2, -1), new(2, 1), new(-2, 1)];

    [Fact]
    public void RectangleTradesSpineLengthForRadius()
    {
        var fit = CapsuleFit2D.MinimumArea(Rectangle, relativeTolerance: 1e-5);
        AssertEncloses(fit, Rectangle);

        // For a horizontal 4 by 2 rectangle, r² = 1 + (2 - L/2)².
        var length = Vector2d.Distance(fit.Start.ToVector2d(), fit.End.ToVector2d());
        Assert.Equal(3.33041, length, 4);
        Assert.Equal(1.054556, fit.Radius, 5);
        Assert.Equal(10.517932, fit.Area, 4);
        Assert.True(fit.Area < 8 + Math.PI);
        Assert.InRange(fit.RelativeGap, 0, 1e-5);
        Assert.InRange(10.51793214, fit.LowerAreaEstimate, fit.Area + 1e-7);
    }

    [Fact]
    public void MeshSpanAndUnorderedSequenceHaveTheSameFitAsTheHull()
    {
        var mesh = TriangleMesh2D.Create([.. Rectangle, new(0, 0), new(0, -1), new(2, 1)],
            [0, 5, 4, 5, 1, 4, 1, 2, 4, 6, 3, 4, 3, 0, 4]);
        var fit = CapsuleFit2D.MinimumArea(mesh.Vertices);
        AssertEncloses(fit, mesh.Vertices);
        Assert.Equal(CapsuleFit2D.MinimumArea(Rectangle), fit);
        Assert.Equal(CapsuleFit2D.MinimumArea(mesh.Vertices.ToArray().Reverse()), fit);
    }

    [Fact]
    public void FreeRotationBeatsTheCircumdiskOfAnEquilateralTriangle()
    {
        Vector2f[] triangle = [new(1, 0), new(-.5f, .8660254f), new(-.5f, -.8660254f)];
        var fit = CapsuleFit2D.MinimumArea(triangle);
        AssertEncloses(fit, triangle);
        Assert.NotEqual(fit.Start, fit.End);
        Assert.InRange(fit.Area, 3.13644, 3.13648);
        // A horizontal spine centered vertically can cover all three with this radius.
        const double r = .967;
        var y = (double)triangle[1].Y;
        var length = 1.5 - r - Math.Sqrt(r * r - y * y);
        Assert.True(fit.LowerAreaEstimate <= r * (2 * length + Math.PI * r));
        Assert.InRange(fit.RelativeGap, 0, 1e-7);
        Assert.True(fit.DirectionsTested < 5_000);
        // This asymmetric height problem used to take roughly 30 scans per radius.
        Assert.True(fit.HeightEvaluations < 16 * fit.RadiusEvaluations);
    }

    [Fact]
    public void AllSixHexagonVerticesAreNeededForTheDiskOptimum()
    {
        Vector2f[] hexagon =
        [
            new(1, 0), new(.5f, .8660254f), new(-.5f, .8660254f),
            new(-1, 0), new(-.5f, -.8660254f), new(.5f, -.8660254f)
        ];
        var full = CapsuleFit2D.MinimumArea(hexagon);
        AssertEncloses(full, hexagon);
        Assert.Equal(full.Start, full.End);
        Assert.Equal(Math.PI, full.Area, 6);
        Assert.InRange(full.RelativeGap, 0, 1e-7);
        Assert.True(full.DirectionsTested <= 64);
        Assert.True(full.RadiusEvaluations <= 44 + 5L * (full.DirectionsTested - 1));

        var five = CapsuleFit2D.MinimumArea(hexagon.AsSpan(1), relativeTolerance: .0001);
        AssertEncloses(five, hexagon.AsSpan(1));
        Assert.True(five.Area < 3.14);
        Assert.False(five.ToCapsule().ContainsPoint(hexagon[0]));
    }

    [Theory]
    [InlineData(5)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(12)]
    [InlineData(64)]
    [InlineData(720)]
    public void RotatedRegularPolygonsReachFloatPrecisionInFewDirections(int sides)
    {
        var points = Ring(sides);
        var fit = CapsuleFit2D.MinimumArea(points);
        AssertEncloses(fit, points);
        Assert.True(fit.DirectionsTested <= 128);
        // The inputs themselves are rounded. Use the actual origin-centered disk
        // as a feasible upper bound, and allow an outward float step on the radius.
        var diskArea = Math.PI * points.Max(p => p.ToVector2d().LengthSquared());
        Assert.True(fit.LowerAreaEstimate <= diskArea);
        Assert.InRange(fit.SearchGap, 0, 1e-7);
        Assert.InRange(fit.RelativeGap, 0, 3e-7);
        Assert.InRange(fit.Area, Math.PI - 1e-6, Math.PI + 1e-6);
    }

    [Fact]
    public void AGapInTheRingCanStillLeaveADiskOptimum()
    {
        var points = Ring(14)[3..];
        var fit = CapsuleFit2D.MinimumArea(points);
        AssertEncloses(fit, points);
        Assert.True(fit.DirectionsTested < 256);
        Assert.InRange(fit.SearchGap, 0, 1e-7);
        Assert.InRange(fit.RelativeGap, 0, 3e-7);
        Assert.InRange(fit.Area, Math.PI - 1e-6, Math.PI + 1e-6);
    }

    [Fact]
    public void NearlyCircularEllipseKeepsItsShortWinningSpine()
    {
        var points = Ring(64, 1.001);
        var fit = CapsuleFit2D.MinimumArea(points);
        AssertEncloses(fit, points);
        Assert.Equal(fit, CapsuleFit2D.MinimumArea(points.AsEnumerable(), relativeTolerance: 1e-7));
        Assert.InRange(fit.Start.ToVector2d().Distance(fit.End.ToVector2d()), .002, .0022);
        Assert.True(fit.Area < Math.PI * 1.001 * 1.001);
        Assert.InRange(fit.SearchGap, 0, 1e-7);
        Assert.InRange(fit.RelativeGap, 0, 3e-7);
        Assert.True(fit.DirectionsTested < 1_000);
    }

    private static Vector2f[] Ring(int sides, double stretch = 1)
    {
        const double angle = .107;
        var (sin, cos) = Math.SinCos(angle);
        return Enumerable.Range(0, sides).Select(i =>
        {
            var (y, x) = Math.SinCos(i * Math.Tau / sides);
            return new Vector2f((float)(stretch * x * cos - y * sin), (float)(stretch * x * sin + y * cos));
        }).ToArray();
    }

    [Fact]
    public void BudgetLimitsTheWorkWithoutRelaxingContainment()
    {
        Vector2f[] triangle = [new(0, 0), new(1, 2.5f), new(4, 0)];
        var coarse = CapsuleFit2D.MinimumArea(triangle, maxDirections: 1);
        var refined = CapsuleFit2D.MinimumArea(triangle, relativeTolerance: .0001);
        AssertEncloses(coarse, triangle);
        AssertEncloses(refined, triangle);
        Assert.Equal(1, coarse.DirectionsTested);
        Assert.Equal(44, coarse.RadiusEvaluations);
        Assert.Equal(default, coarse.RefinementWork);
        Assert.True(coarse.SearchGap > .001);
        Assert.True(coarse.RelativeGap > .001);
        Assert.True(refined.DirectionsTested > 1);
        Assert.InRange(refined.RelativeGap, 0, .0001);
        Assert.InRange(refined.Area, 11.5684, 11.5686);
        Assert.InRange(refined.Area, coarse.LowerAreaEstimate, coarse.Area);
    }

    [Fact]
    public void AFailedRadiusProbeFallsBackToTheFullBracket()
    {
        // The first split turns away from the long axis. The incumbent radius
        // is too small for the new transverse span to cover the rectangle.
        var fit = CapsuleFit2D.MinimumArea(Rectangle, relativeTolerance: 1e-5, maxDirections: 3);
        AssertEncloses(fit, Rectangle);
        Assert.Equal(3, fit.DirectionsTested);
        Assert.True(fit.RadiusEvaluations > 44 + 2 * 3);
        Assert.InRange(fit.LowerAreaEstimate, 0, 10.51793214);
        Assert.True(fit.RelativeGap > 1e-5);
    }

    [Fact]
    public void EarlyExitBoundsRemainCompatibleWithTighterSearches()
    {
        var random = new Random(1843);
        for (var i = 0; i < 16; i++)
        {
            var angle = random.NextSingle() * MathF.PI;
            var points = Enumerable.Range(0, 24).Select(_ => new Vector2f(
                (1 + i % 5) * (random.NextSingle() - .5f), random.NextSingle() - .5f).Rotate(angle)).ToArray();
            var coarse = CapsuleFit2D.MinimumArea(points, relativeTolerance: .001);
            var tight = CapsuleFit2D.MinimumArea(points, relativeTolerance: 1e-5);

            AssertEncloses(coarse, points);
            AssertEncloses(tight, points);
            Assert.True(coarse.LowerAreaEstimate <= tight.Area);
            Assert.True(tight.LowerAreaEstimate <= coarse.Area);
            Assert.InRange(coarse.RelativeGap, 0, .001001);
            Assert.InRange(tight.RelativeGap, 0, 1.1e-5);
        }
    }

    [Fact]
    public void RefinementPreservesTheOutsideBoundAndReportsBothPhases()
    {
        Vector2f[] points = [new(-2.4f, .35f), new(-1.8f, -.65f), new(.55f, -1.1f), new(2.25f, -.4f),
            new(2.1f, .5f), new(1.1f, .92f), new(-.95f, 1.2f), new(-2, 1.1f), default];
        var coarse = CapsuleFit2D.MinimumArea(points, relativeTolerance: .001);
        var local = CapsuleFit2D.MinimumArea(points, relativeTolerance: .001, refinementTolerance: 1e-5);
        AssertEncloses(local, points);
        Assert.Equal(coarse.SelectionWork, local.SelectionWork);
        Assert.Equal(coarse.OutsideLowerAreaEstimate, local.OutsideLowerAreaEstimate);
        Assert.True(local.RefinementWork.DirectionsTested > 0);
        Assert.True(local.InsideLowerAreaEstimate >= coarse.InsideLowerAreaEstimate);
        Assert.True(local.Area <= coarse.Area);
        Assert.InRange(local.InsideGap, 0, 1e-5);
        Assert.True(local.OutsideGap > 1e-5);
        Assert.Equal(local.OutsideGap, local.RelativeGap);
        Assert.True(local.RelativeGap <= .001);
    }

    [Fact]
    public void CompetingSectorsPreventAnEarlyHandoffWhenTheBudgetRunsOut()
    {
        Vector2f[] triangle = [new(1, 0), new(-.5f, .8660254f), new(-.5f, -.8660254f)];
        var fit = CapsuleFit2D.MinimumArea(triangle, relativeTolerance: 1e-5, maxDirections: 100, refinementTolerance: 1e-7);
        AssertEncloses(fit, triangle);
        Assert.Equal(99, fit.SelectionWork.DirectionsTested);
        Assert.Equal(default, fit.RefinementWork);
        Assert.True(fit.OutsideGap > 1e-5);
        Assert.True(fit.RelativeGap > 1e-5);
    }

    [Fact]
    public void LocalRefinementUsesTheRemainingBudgetAndKeepsTheSmallerRoundedCapsule()
    {
        Vector2f[] triangle = [new(1, 0), new(-.5f, .8660254f), new(-.5f, -.8660254f)];
        var first = CapsuleFit2D.MinimumArea(triangle, relativeTolerance: .001);
        var limit = first.DirectionsTested + 10;
        var splits = CapsuleFit2D.MinimumArea(triangle, relativeTolerance: .001, maxDirections: limit, refinementTolerance: 1e-7);
        var fit = CapsuleFit2D.MinimumArea(triangle, relativeTolerance: .001, maxDirections: limit + 1, refinementTolerance: 1e-7);
        AssertEncloses(splits, triangle);
        AssertEncloses(fit, triangle);
        Assert.Equal(limit, splits.DirectionsTested);
        Assert.Equal(10, splits.RefinementWork.DirectionsTested);
        Assert.Equal(limit + 1, fit.DirectionsTested);
        Assert.Equal(11, fit.RefinementWork.DirectionsTested);
        Assert.Equal(44, fit.RadiusEvaluations - splits.RadiusEvaluations);
        Assert.True(splits.Area <= first.Area);
        Assert.True(fit.Area <= splits.Area);
        Assert.True(fit.InsideGap > 1e-7);
    }

    [Fact]
    public void GapsAreNonnegativeAndHandleMissingPositiveLowerBounds()
    {
        var above = new CapsuleFit2D(default, default, 1, 4, 1);
        Assert.Equal(0, above.InsideGap);
        Assert.Equal(0, above.OutsideGap);
        Assert.Equal(0, above.RelativeGap);
        var unknown = new CapsuleFit2D(default, default, 1, 0, 1);
        Assert.Equal(double.PositiveInfinity, unknown.RelativeGap);
        Assert.Equal(0, default(CapsuleFit2D).RelativeGap);
    }

    [Fact]
    public void PointAndLineHaveZeroAreaUntilGivenACollisionRadius()
    {
        Vector2f point = new(4, 7);
        var disk = CapsuleFit2D.MinimumArea([point, point]);
        Assert.Equal(point, disk.Start);
        Assert.Equal(disk.Start, disk.End);
        Assert.Equal(0, disk.Radius);
        Assert.Equal(.1f, disk.ToCapsule(.1f).Radius);

        Vector2f[] line = [new(0, 2), new(6, 20), new(-3, -7), new(0, 2)];
        var fit = CapsuleFit2D.MinimumArea(line);
        Assert.Equal(line[2], fit.Start);
        Assert.Equal(line[1], fit.End);
        Assert.Equal(0, fit.Area);
        Assert.Equal(0, fit.DirectionsTested);
        Assert.Equal(0, fit.RadiusEvaluations);
        Assert.Equal(0, fit.HeightEvaluations);
        Assert.Equal(0, fit.RelativeGap);
        Assert.Throws<ArgumentOutOfRangeException>(() => fit.ToCapsule());
        Assert.Throws<ArgumentOutOfRangeException>(() => fit.ToCapsule(.1f, throwIfBelowMinimum: true));
        var capsule = fit.ToCapsule(minimumRadius: .1f);
        Assert.Equal(.1f, capsule.Radius);
        Assert.All(line, p => Assert.True(capsule.ContainsPoint(p)));
    }

    [Fact]
    public void MinimumRadiusCanRejectOrWidenANonzeroThinFit()
    {
        var fit = CapsuleFit2D.MinimumArea([new(-5, .001f), new(5, .001f), new(5, -.001f), new(-5, -.001f)]);
        Assert.InRange(fit.Radius, .001f, .00101f);
        Assert.Throws<ArgumentOutOfRangeException>(() => fit.ToCapsule(.1f, throwIfBelowMinimum: true));
        var widened = fit.ToCapsule(.1f);
        Assert.Equal(fit.Start, widened.Start);
        Assert.Equal(fit.End, widened.End);
        Assert.Equal(.1f, widened.Radius);
        Assert.Equal(fit.Radius, fit.ToCapsule(fit.Radius, throwIfBelowMinimum: true).Radius);
        Assert.Equal(fit.Radius, fit.ToCapsule(.0001f).Radius);
    }

    [Theory]
    [InlineData(1e-30f)]
    [InlineData(1f)]
    [InlineData(1e30f)]
    public void RotatedRectanglesRemainTightAtDifferentScales(float scale)
    {
        var points = Rectangle.Select(p => (p.Rotate(.713f) + new Vector2f(4, -2)) * scale).ToArray();
        var fit = CapsuleFit2D.MinimumArea(points);
        AssertEncloses(fit, points);
        Assert.InRange(fit.Area / ((double)scale * scale), 10.5178, 10.529);
        Assert.InRange(fit.RelativeGap, 0, .00101);
    }

    [Fact]
    public void RoundingLongSpineEndpointsIndependentlyCanSaveARadiusStep()
    {
        // Rounding every coordinate to nearest on this thin hull inflates
        // the radius enough to leave a gap above 7e-7.
        Vector2f[] points =
        [
            new(-.5015484f, -.49466985f), new(-.24468273f, -4.489911f), new(-.09786357f, -5.944752f),
            new(.7203518f, -9.571467f), new(.89913183f, -7.154401f), new(.80855554f, .761927f),
            new(.11147243f, 9.342093f)
        ];
        var fit = CapsuleFit2D.MinimumArea(points);
        AssertEncloses(fit, points);
        Assert.InRange(fit.RelativeGap, 0, 2e-7);
        var smaller = fit.ToCapsule() with { Radius = MathF.BitDecrement(fit.Radius) };
        Assert.Contains(points, p => !smaller.ContainsPoint(p));
    }

    [Fact]
    public void RoundingEndpointsFarFromTheOriginStillCoversAllOriginalPoints()
    {
        var random = new Random(173);
        for (var i = 0; i < 20; i++)
        {
            var points = Enumerable.Range(0, 35).Select(_ => new Vector2f(
                1_000_000 + 10 * random.NextSingle(), -2_000_000 + 2 * random.NextSingle())).ToArray();
            var fit = CapsuleFit2D.MinimumArea(points);
            AssertEncloses(fit, points);
            var smaller = fit.ToCapsule() with { Radius = MathF.BitDecrement(fit.Radius) };
            Assert.Contains(points, p => !smaller.ContainsPoint(p));
        }
    }

    [Fact]
    public void FiniteFloatExtremesHaveARepresentableEnclosure()
    {
        var m = float.MaxValue;
        Vector2f[] points = [new(-m, -m), new(m, -m), new(m, m), new(-m, m)];
        var fit = CapsuleFit2D.MinimumArea(points);
        AssertEncloses(fit, points);
        Assert.Equal(m, fit.Radius);
    }

    [Fact]
    public void RejectsInvalidInputsAndLimits()
    {
        Assert.Throws<ArgumentNullException>(() => CapsuleFit2D.MinimumArea((IEnumerable<Vector2f>)null!));
        Assert.ThrowsAny<ArgumentException>(() => CapsuleFit2D.MinimumArea([]));
        Assert.ThrowsAny<ArgumentException>(() => CapsuleFit2D.MinimumArea([new(0, float.NaN)]));
        Assert.ThrowsAny<ArgumentException>(() => CapsuleFit2D.MinimumArea([new(float.NegativeInfinity, 0)]));
        Assert.Throws<ArgumentOutOfRangeException>(() => CapsuleFit2D.MinimumArea(Rectangle, maxDirections: 0));
        foreach (var invalid in new[] { 0d, 1d, -1d, double.NaN, double.PositiveInfinity })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => CapsuleFit2D.MinimumArea(Rectangle, invalid));
            Assert.Throws<ArgumentOutOfRangeException>(() => CapsuleFit2D.MinimumArea(Rectangle, refinementTolerance: invalid));
        }
        var fit = CapsuleFit2D.MinimumArea(Rectangle);
        Assert.Throws<ArgumentOutOfRangeException>(() => fit.ToCapsule(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => fit.ToCapsule(float.NaN));
    }

    private static void AssertEncloses(CapsuleFit2D fit, ReadOnlySpan<Vector2f> points)
    {
        var capsule = fit.ToCapsule();
        capsule.Validate();
        Assert.True(double.IsFinite(fit.Area));
        Assert.InRange(fit.LowerAreaEstimate, 0d, fit.Area);
        Assert.Equal(Math.Max(fit.InsideGap, fit.OutsideGap), fit.RelativeGap);
        Assert.Equal(fit.SelectionWork.DirectionsTested + fit.RefinementWork.DirectionsTested, fit.DirectionsTested);
        foreach (var work in new[] { fit.SelectionWork, fit.RefinementWork })
        {
            Assert.InRange(work.RadiusEvaluations, 0, 47L * work.DirectionsTested);
            Assert.InRange(work.HeightEvaluations, work.RadiusEvaluations, 48 * work.RadiusEvaluations);
        }
        foreach (var point in points)
        {
            Assert.True(capsule.ContainsPoint(point), $"Missed {point} with {fit}");
        }
    }
}
