using App2d.Core.Geometry.Bounds;
using App2d.Core.Geometry.Meshes;
using App2d.Core.Geometry.Primitives.Operations;
using App2d.Core.Geometry.Shapes;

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
        Assert.Equal(fit, CapsuleFit2D.MinimumArea(ConvexPolygon2D.Create(Rectangle)));
    }

    [Fact]
    public void CounterClockwiseConvexPolygonSkipsHullAndMatchesPointFit()
    {
        foreach (var raw in new[] { Rectangle, Ring(7), [new(-2.4f, .35f), new(-1.8f, -.65f), new(.55f, -1.1f), new(2.25f, -.4f), new(2.1f, .5f), new(1.1f, .92f), new(-.95f, 1.2f), new(-2, 1.1f), default] })
        {
            var hull = PolygonGeometry2D.ConvexHull(raw);
            var polygon = ConvexPolygon2D.Create(hull);
            var fit = CapsuleFit2D.MinimumArea(polygon);
            AssertEncloses(fit, raw);
            Assert.Equal(CapsuleFit2D.MinimumArea(raw), fit);
        }

        // Cyclic vertex shifts and collinear boundary midpoints remain valid CCW convex perimeters.
        var shiftedWithMidpoint = ConvexPolygon2D.Create([new(0, -1), new(2, -1), new(2, 1), new(-2, 1), new(-2, -1)]);
        var shiftedFit = CapsuleFit2D.MinimumArea(shiftedWithMidpoint);
        AssertEncloses(shiftedFit, Rectangle);
        Assert.InRange(shiftedFit.RelativeGap, 0, 3e-7);
        Assert.Equal(CapsuleFit2D.MinimumArea(Rectangle).Area, shiftedFit.Area, 5);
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
    public void DenseRingCanFinishOnTheHullAloneUnlessRefinementNeedsMore()
    {
        var points = Ring(720);
        var coarse = CapsuleFit2D.MinimumArea(points, relativeTolerance: 2e-5);
        AssertEncloses(coarse, points);
        Assert.Equal(1, coarse.DirectionsTested);
        Assert.InRange(coarse.RelativeGap, 1.2e-5, 1.4e-5);

        var refined = CapsuleFit2D.MinimumArea(points, relativeTolerance: 2e-5, refinementTolerance: 1e-7);
        AssertEncloses(refined, points);
        Assert.Equal(coarse.SelectionWork, refined.SelectionWork);
        Assert.True(refined.RefinementWork.DirectionsTested > 0);
        Assert.InRange(refined.SearchGap, 0, 1e-7);
        Assert.True(refined.LowerAreaEstimate > coarse.LowerAreaEstimate);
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
    public void EvenOneDirectionBoundsBothRegionsByTheHullArea()
    {
        Vector2f[] triangle = [new(0, 0), new(1, 2.5f), new(4, 0)];
        Vector2f[] thin = [new(1_000_000, -2_000_000), new(1_000_064, -2_000_000),
            new(1_000_064, -1_999_999.875f), new(1_000_000, -1_999_999.875f)];
        foreach (var (points, area) in new[] { (triangle, 5d), (Rectangle, 8d), (thin, 8d) })
        {
            var tight = CapsuleFit2D.MinimumArea(points);
            for (var budget = 1; budget <= 5; budget++)
            {
                var fit = CapsuleFit2D.MinimumArea(points, maxDirections: budget);
                AssertEncloses(fit, points);
                Assert.InRange(fit.DirectionsTested, 1, budget);
                Assert.True(fit.InsideLowerAreaEstimate >= area * (1 - 1e-7));
                Assert.True(fit.OutsideLowerAreaEstimate >= area * (1 - 1e-7));
                Assert.True(fit.LowerAreaEstimate <= tight.Area);
                Assert.True(double.IsFinite(fit.SearchGap));
                Assert.True(double.IsFinite(fit.RelativeGap));
                Assert.True(fit.RelativeGap >= fit.Area / tight.Area - 1);
            }
        }
    }

    [Theory]
    [InlineData(float.Epsilon)]
    [InlineData(1e-40f)]
    public void SubnormalRadiiRoundOutwardEvenAtTheSmallestBudget(float unit)
    {
        Vector2f[] points = [default, new(unit, 0), new(0, unit)];
        foreach (var budget in new[] { 1, 5, 25_001 })
        {
            var fit = CapsuleFit2D.MinimumArea(points, maxDirections: budget);
            AssertEncloses(fit, points);
            Assert.True(float.IsSubnormal(fit.Radius));
            Assert.True(double.IsFinite(fit.SearchGap));
            Assert.True(double.IsFinite(fit.RelativeGap));
            var smaller = fit.ToCapsule() with { Radius = MathF.BitDecrement(fit.Radius) };
            Assert.Contains(points, p => !smaller.ContainsPoint(p));
        }
    }

    [Fact]
    public void ExtremelyThinTriangleKeepsAPositiveBoundAfterNormalization()
    {
        Vector2f[] points = [default, new(float.Epsilon, 0), new(1, 1)];
        var fit = CapsuleFit2D.MinimumArea(points, maxDirections: 1);
        AssertEncloses(fit, points);
        Assert.Equal(float.Epsilon, fit.Radius);
        Assert.InRange(fit.LowerAreaEstimate, .49 * float.Epsilon, .5 * float.Epsilon);
        Assert.True(double.IsFinite(fit.RelativeGap));
        Assert.Equal(fit.RelativeGap, fit.SearchGap);
    }

    [Fact]
    public void SectorBoundsStayBelowFeasibleAreasAcrossTheWholeInterval()
    {
        var random = new Random(2781);
        var cases = new List<Vector2f[]> { Ring(8), Ring(14)[3..], Ring(3), Rectangle };
        for (var i = 0; i < 4; i++)
        {
            var angle = random.NextSingle() * MathF.PI;
            cases.Add(Enumerable.Range(0, 7).Select(_ => new Vector2f(
                (i + 1) * (random.NextSingle() - .5f), random.NextSingle() - .5f).Rotate(angle)).ToArray());
        }

        foreach (var points in cases)
        {
            var sectors = new List<(Vector2d Center, double HalfWidth, double Lower)>();
            var fit = CapsuleFit2D.Fit(points, 1e-7, 129, null,
                (axis, halfWidth, lower) => sectors.Add((axis, halfWidth, lower)));
            AssertEncloses(fit, points);
            Assert.NotEmpty(sectors);
            foreach (var (center, halfWidth, lower) in sectors)
            {
                // Include the endpoints, midpoint and interior of narrow sectors too.
                var steps = Math.Max(4, (int)Math.Ceiling(halfWidth * 128 / Math.PI));
                for (var i = -steps; i <= steps; i++)
                {
                    var axis = center.Rotate(halfWidth * i / steps);
                    var feasible = SampleDirection(points, axis);
                    Assert.True(lower <= feasible * (1 + 1e-12),
                        $"Sector {center} +/- {halfWidth:R} has bound {lower:R} above {feasible:R} at {axis}");
                }
            }
        }
    }

    // Independent nested ternary searches in physical radius and height. Each
    // sample gives a feasible upper bound without using the fitter's pruning.
    private static double SampleDirection(Vector2f[] points, Vector2d axis)
    {
        var projected = points.Select(p => new Vector2d(axis.Dot(p.ToVector2d()), axis.Cross(p.ToVector2d()))).ToArray();
        var min = projected.Min(p => p.Y);
        var max = projected.Max(p => p.Y);
        var diskRadius = projected.Max(p => p.Length());
        return Minimize((max - min) / 2, diskRadius, radius =>
            Minimize(max - radius, min + radius, height =>
            {
                var left = double.PositiveInfinity;
                var right = double.NegativeInfinity;
                foreach (var point in projected)
                {
                    var dy = point.Y - height;
                    var half = Math.Sqrt(Math.Max(0, radius * radius - dy * dy));
                    left = Math.Min(left, point.X + half);
                    right = Math.Max(right, point.X - half);
                }
                return Math.PI * radius * radius + 2 * radius * Math.Max(0, right - left);
            }));

        static double Minimize(double low, double high, Func<double, double> cost)
        {
            var best = Math.Min(cost(low), cost(high));
            for (var step = 0; step < 28 && low < high; step++)
            {
                var third = (high - low) / 3;
                var a = cost(low + third);
                var b = cost(high - third);
                best = Math.Min(best, Math.Min(a, b));
                if (a <= b) high -= third;
                else low += third;
            }
            return best;
        }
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

        var validPolygon = ConvexPolygon2D.Create(Rectangle);
        Assert.Throws<ArgumentNullException>(() => CapsuleFit2D.MinimumArea((ConvexPolygon2D)null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => CapsuleFit2D.MinimumArea(validPolygon, maxDirections: 0));
        foreach (var invalid in new[] { 0d, 1d, -1d, double.NaN, double.PositiveInfinity })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => CapsuleFit2D.MinimumArea(validPolygon, invalid));
            Assert.Throws<ArgumentOutOfRangeException>(() => CapsuleFit2D.MinimumArea(validPolygon, refinementTolerance: invalid));
        }

        // Clockwise winding and multi-revolution star polygons must be rejected so HullAreaLower stays sound.
        var clockwise = ConvexPolygon2D.Create(Rectangle.AsEnumerable().Reverse());
        Assert.Throws<ArgumentException>(() => CapsuleFit2D.MinimumArea(clockwise));
        var pentagram = ConvexPolygon2D.Create(Enumerable.Range(0, 5).Select(i =>
            new Vector2f(MathF.Cos(i * 2 * MathF.Tau / 5), MathF.Sin(i * 2 * MathF.Tau / 5))));
        Assert.Throws<ArgumentException>(() => CapsuleFit2D.MinimumArea(pentagram));

#pragma warning disable APP2D001 // Exercise unvalidated/deserialized ConvexPolygon2D values directly.
        ConvexPolygon2D[] uncheckedInvalid =
        [
            new(),
            new([Vector2f.Zero, Vector2f.UnitX]),
            new([Vector2f.Zero, Vector2f.UnitX, new(0, float.NaN)]),
            new([new(0, 0), new(2, 0), new(.5f, .5f), new(0, 2)]),
            new([new(0, 0), new(1, 0), new(2, 0)]),
            new([new(0, 0), new(2, 0), new(2, 0), new(0, 2)])
        ];
#pragma warning restore APP2D001
        foreach (var bad in uncheckedInvalid)
        {
            Assert.ThrowsAny<ArgumentException>(() => CapsuleFit2D.MinimumArea(bad));
        }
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
