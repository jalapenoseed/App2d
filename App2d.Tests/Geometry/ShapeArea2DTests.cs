using App2d.Core.Geometry;
using App2d.Core.Mathematics.Transforms;
using App2d.Core.Geometry.Bounds;
using App2d.Core.Geometry.Clipping;
using App2d.Core.Geometry.Measurements;
using App2d.Core.Geometry.Serialization;
using App2d.Core.Geometry.Shapes;
using System.Numerics;
using System.Text.Json.Nodes;

namespace App2d.Tests.Geometry;

public sealed class ShapeArea2DTests
{
    [Theory]
    [InlineData(1f, 1f, 0f)]
    [InlineData(1f, 1f, 1f)]
    [InlineData(1f, 1f, 2f)]
    [InlineData(1f, 1f, 3f)]
    [InlineData(2f, 1f, .5f)]
    [InlineData(2f, 1f, 1f)]
    [InlineData(2f, 1f, 2f)]
    [InlineData(2f, 1f, 3f)]
    public void CirclePairsMatchTheLensFormula(float firstRadius, float secondRadius, float distance)
    {
        ConvexShape2D[] parts = [Circle2D.Create(firstRadius), Circle2D.Create(secondRadius, new(distance, 0))];
        var expected = Math.PI * (firstRadius * firstRadius + secondRadius * secondRadius) - CircleLens(firstRadius, secondRadius, distance);
        Assert.Equal((float)expected, ShapeArea2D.Union(parts), 5);
        Assert.Equal(ShapeArea2D.Union(parts), ShapeArea2D.Union([parts[1], parts[0]]));
    }

    [Fact]
    public void ThreeOverlappingCirclesCountTheTripleIntersectionOnce()
    {
        ConvexShape2D[] parts = [Circle2D.Create(1), Circle2D.Create(1, new(1, 0)), Circle2D.Create(1, new(.5f, MathF.Sqrt(3) / 2))];
        Assert.Equal((float)(1.5 * Math.PI + Math.Sqrt(3)), ShapeArea2D.Union(parts), 5);
        Assert.Equal(ShapeArea2D.Union(parts), ShapeArea2D.Union([parts[2], parts[0], parts[1]]), 5);
    }

    [Fact]
    public void ThreeCirclesCanLeaveAHole()
    {
        const float side = 1.9f;
        ConvexShape2D[] parts = [Circle2D.Create(1), Circle2D.Create(1, new(side, 0)), Circle2D.Create(1, new(side / 2, side * MathF.Sqrt(3) / 2))];
        Assert.Equal((float)(3 * Math.PI - 3 * CircleLens(1, 1, side)), ShapeArea2D.Union(parts), 5);
    }

    [Fact]
    public void DuplicateAndContainedCirclesDoNotContributeExtraArea()
    {
        ConvexShape2D[] parts = [Circle2D.Create(3), Circle2D.Create(3), Circle2D.Create(1), Circle2D.Create(1, new(1, 0))];
        Assert.Equal(9 * MathF.PI, ShapeArea2D.Union(parts), 5);
    }

    [Fact]
    public void CircleAndPolygonUnionsIntegrateTheExposedCircularArcs()
    {
        var circle = Circle2D.Create(1);
        Assert.Equal(4 + MathF.PI / 2, ShapeArea2D.Union([circle, Rectangle2D.Create(new(0, -1), new(2, 1))]), 5);
        Assert.Equal(2 + 3 * MathF.PI / 4, ShapeArea2D.Union([circle, Triangle2D.Create(new(0, 0), new(2, 0), new(0, 2))]), 5);
        Assert.Equal(8 + MathF.PI / 2, ShapeArea2D.Union([circle, Triangle2D.Create(new(-2, -2), new(2, 2), new(-2, 2))]), 5);
        Assert.Equal(MathF.PI, ShapeArea2D.Union([circle, Rectangle2D.Create(new(-.5f, -.5f), new(.5f, .5f))]), 5);
        Assert.Equal(16, ShapeArea2D.Union([circle, Rectangle2D.Create(new(-2, -2), new(2, 2))]), 5);
        Assert.Equal(4 + MathF.PI, ShapeArea2D.Union([circle, Rectangle2D.Create(new(1, -1), new(3, 1))]), 5);
    }

    [Fact]
    public void RectanglesAndCoincidentPolygonEdgesCountOnceInEitherWinding()
    {
        var rectangle = Rectangle2D.Create(new(0, 0), new(2, 2));
        var reversed = ConvexPolygon2D.Create([new(0, 0), new(0, 2), new(2, 2), new(2, 0)]);
        var partial = ConvexPolygon2D.Create([new(1, 0), new(3, 0), new(3, 2), new(1, 2)]);
        Assert.Equal(6, ShapeArea2D.Union([rectangle, reversed, partial]));
        Assert.Equal(6, ShapeArea2D.Union([partial, reversed, rectangle]));
        Assert.Equal(6, Area2D.RectangleUnion(new(0, 0), new(2, 2), new(1, 0), new(3, 2)));
        Assert.Equal(4, Area2D.RectangleUnion(new(0, 0), new(2, 2), new(0, 0), new(2, 2)));
        Assert.Equal(8, ShapeArea2D.Union([rectangle, Rectangle2D.Create(new(2, 0), new(4, 2))]));
    }

    [Fact]
    public void OverlappingRectangleFrameLeavesItsHoleEmpty()
    {
        ConvexShape2D[] parts =
        [
            Rectangle2D.Create(new(0, 0), new(3, 1)), Rectangle2D.Create(new(0, 2), new(3, 3)),
            Rectangle2D.Create(new(0, 0), new(1, 3)), Rectangle2D.Create(new(2, 0), new(3, 3))
        ];
        Assert.Equal(8, ShapeArea2D.Union(parts));
    }

    [Fact]
    public void RandomPolygonPairsAgreeWithConvexClipping()
    {
        var random = new Random(23147);
        for (var sample = 0; sample < 100; sample++)
        {
            var a = RandomPolygon(random);
            var b = RandomPolygon(random);
            var clipped = PolygonClipping2D.ClipConvex(a.Vertices.ToArray(), b.Vertices.ToArray());
            var expected = a.Area + b.Area - Area2D.Polygon([.. clipped]);
            Assert.InRange(MathF.Abs(ShapeArea2D.Union([a, b]) - expected), 0, 2e-5f);
        }
    }

    [Fact]
    public void RandomMixedUnionsAgreeWithIndependentCrossSectionIntegration()
    {
        var random = new Random(62048);
        for (var sample = 0; sample < 16; sample++)
        {
            ConvexShape2D[] parts = new ConvexShape2D[6];
            for (var i = 0; i < parts.Length; i++)
            {
                var center = new Vector2f((float)random.NextDouble() * 4 - 2, (float)random.NextDouble() * 4 - 2);
                parts[i] = i % 2 == 0 ? Circle2D.Create(.3f + (float)random.NextDouble(), center)
                    : Rectangle2D.FromSize(.5f + (float)random.NextDouble(), .5f + (float)random.NextDouble(), center);
            }
            var expected = CrossSectionArea(parts);
            Assert.InRange(Math.Abs(ShapeArea2D.Union(parts) - expected), 0d, .002d);
        }
    }

    [Fact]
    public void ACommonLargeTranslationDoesNotChangeArea()
    {
        var offset = new Vector2f(1 << 20, -(1 << 20));
        var original = ShapeArea2D.Union([Circle2D.Create(1), Rectangle2D.Create(new(0, -1), new(2, 1)), Circle2D.Create(1, new(1, 0))]);
        var moved = ShapeArea2D.Union([Circle2D.Create(1, offset), Rectangle2D.Create(offset + new Vector2f(0, -1), offset + new Vector2f(2, 1)), Circle2D.Create(1, offset + Vector2f.UnitX)]);
        Assert.Equal(original, moved);
        Assert.Equal(2 * MathF.PI, ShapeArea2D.Union([Circle2D.Create(1), Circle2D.Create(1, new(1e30f, 0))]), 5);
    }

    [Theory]
    [InlineData(1f, 1f, 0f)]
    [InlineData(1f, 1f, 1f)]
    [InlineData(1f, 1f, 2f)]
    [InlineData(1f, 1f, 3f)]
    [InlineData(2f, 1f, .5f)]
    [InlineData(2f, 1f, 1f)]
    [InlineData(2f, 1f, 2f)]
    public void EllipsePairsAgreeWithAnAffineTransformationOfTheCircleLens(float firstRadius, float secondRadius, float distance)
    {
        var scale = new Vector2f(3, .5f);
        ConvexShape2D[] parts = [Ellipse2D.Create(firstRadius * scale), Ellipse2D.Create(secondRadius * scale, new(distance * scale.X, 0))];
        var expected = scale.X * scale.Y * (Math.PI * (firstRadius * firstRadius + secondRadius * secondRadius) - CircleLens(firstRadius, secondRadius, distance));
        Assert.Equal((float)expected, ShapeArea2D.Union(parts, 3), 5);
        Assert.Equal(ShapeArea2D.Union(parts), ShapeArea2D.Union([parts[1], parts[0]]), 5);
        Assert.Equal(ShapeArea2D.Union(parts, 3), ShapeArea2D.Union(parts, 128));
    }

    [Theory]
    [InlineData(2f, 1f)]
    [InlineData(50f, .01f)]
    [InlineData(1.00001f, 1f)]
    public void CrossingEllipsesWithFourIntersectionsKeepEveryExposedArc(float a, float b)
    {
        var first = Ellipse2D.Create(new(a, b));
        var second = Ellipse2D.Create(new(b, a));
        var expected = (float)(4d * a * b * Math.Atan2(a, b));
        Assert.Equal(expected, ShapeArea2D.Union([first, second]), 5);
        Assert.Equal(expected, ShapeArea2D.Union([second, first]), 5);
    }

    [Fact]
    public void EllipseAndPolygonUnionsUseExactSegmentIntersections()
    {
        var ellipse = Ellipse2D.Create(new(2, 1));
        Assert.Equal(8 + MathF.PI, ShapeArea2D.Union([ellipse, Rectangle2D.Create(new(0, -1), new(4, 1))]), 5);
        Assert.Equal(4 + 1.5f * MathF.PI, ShapeArea2D.Union([ellipse, Triangle2D.Create(new(0, 0), new(4, 0), new(0, 2))]), 5);
        Assert.Equal(2 * MathF.PI, ShapeArea2D.Union([ellipse, Rectangle2D.Create(new(-.5f, -.5f), new(.5f, .5f))]), 5);
        Assert.Equal(32, ShapeArea2D.Union([ellipse, Rectangle2D.Create(new(-4, -2), new(4, 2))]));
        Assert.Equal(8 + 2 * MathF.PI, ShapeArea2D.Union([ellipse, Rectangle2D.Create(new(2, -1), new(6, 1))]), 5);
        // These polygon edges' infinite lines reach the ellipse; their finite segments do not.
        var separate = Rectangle2D.Create(new(1.8f, .8f), new(3, 2));
        Assert.Equal(ellipse.Area + separate.Area, ShapeArea2D.Union([ellipse, separate]), 5);
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(1.9f)]
    public void EllipseTriplesPreserveTripleCoverageAndHoles(float side)
    {
        var radii = new Vector2f(2, .5f);
        ConvexShape2D[] parts =
        [
            Ellipse2D.Create(radii), Ellipse2D.Create(radii, new(2 * side, 0)),
            Ellipse2D.Create(radii, new(side, side * MathF.Sqrt(3) / 4))
        ];
        var expected = side == 1 ? 1.5 * Math.PI + Math.Sqrt(3) : 3 * Math.PI - 3 * CircleLens(1, 1, side);
        Assert.Equal((float)expected, ShapeArea2D.Union(parts), 5);
        Assert.Equal(ShapeArea2D.Union(parts), ShapeArea2D.Union([parts[2], parts[0], parts[1]]), 5);
    }

    [Fact]
    public void EllipseContainmentTangencyAndCoincidentBoundariesCountOnce()
    {
        var ellipse = Ellipse2D.Create(new(2, 1));
        Assert.Equal(ellipse.Area, ShapeArea2D.Union([ellipse, Ellipse2D.Create(new(2, 1)), Ellipse2D.Create(new(1, .5f)), Circle2D.Create(.25f)]), 5);
        Assert.Equal(ellipse.Area, ShapeArea2D.Union([ellipse, Ellipse2D.Create(new(1, .5f), new(1, 0))]), 5);
        Assert.Equal(ellipse.Area, ShapeArea2D.Union([ellipse, Circle2D.Create(1)]), 5);
        Assert.Equal(MathF.PI, ShapeArea2D.Union([Circle2D.Create(1), Ellipse2D.Create(Vector2f.One)]), 5);
        Assert.Equal(ellipse.Area, ShapeArea2D.Union([ellipse, Ellipse2D.Create(new(2, 1), new(1e-25f, 0))]), 5);
        Assert.Equal(ellipse.Area, ShapeArea2D.Union([ellipse, Ellipse2D.Create(new(2, 1), new(0, 1e-25f))]), 5);
        Assert.Equal(ellipse.Area, ShapeArea2D.Union([ellipse, Ellipse2D.Create(new(2, 1), new(1e-25f, 1e-25f))]), 5);
        Assert.Equal(2 * ellipse.Area, ShapeArea2D.Union([ellipse, Ellipse2D.Create(new(2, 1), new(0, 2))]), 5);
        var translated = Ellipse2D.Create(new(2, 1), new(1e20f, -1e20f));
        Assert.Equal(ellipse.Area, ShapeArea2D.Union([translated, translated]), 5);
    }

    [Fact]
    public void EllipseUnionIsInvariantUnderTranslationAndUniformScaling()
    {
        var offset = new Vector2f(1 << 20, -(1 << 20));
        var expected = ShapeArea2D.Union([Ellipse2D.Create(new(2, 1)), Circle2D.Create(1, new(1, 0)), Rectangle2D.Create(new(0, -1), new(2, 1))]);
        Assert.Equal(expected, ShapeArea2D.Union([Ellipse2D.Create(new(2, 1), offset), Circle2D.Create(1, offset + Vector2f.UnitX), Rectangle2D.Create(offset + new Vector2f(0, -1), offset + new Vector2f(2, 1))]));
        foreach (var scale in new[] { 1e-8f, 1e8f })
        {
            var actual = ShapeArea2D.Union([Ellipse2D.Create(scale * new Vector2f(2, 1)), Circle2D.Create(scale, new(scale, 0)), Rectangle2D.Create(scale * new Vector2f(0, -1), scale * new Vector2f(2, 1))]);
            Assert.InRange(MathF.Abs(actual / scale / scale - expected), 0, 2e-6f);
        }
    }

    [Fact]
    public void MixedEllipseUnionsAgreeWithIndependentCrossSectionIntegration()
    {
        var random = new Random(77613);
        // Includes four circle/ellipse intersections, very thin ellipses, and multiple overlaps.
        Check([Ellipse2D.Create(new(2, .5f)), Circle2D.Create(1)]);
        Check([Ellipse2D.Create(new(10, .02f)), Circle2D.Create(.25f, new(3, 0))]);
        for (var sample = 0; sample < 32; sample++)
        {
            ConvexShape2D[] parts = new ConvexShape2D[6];
            for (var i = 0; i < parts.Length; i++)
            {
                var center = new Vector2f((float)random.NextDouble() * 4 - 2, (float)random.NextDouble() * 4 - 2);
                parts[i] = (i % 3) switch
                {
                    0 => Ellipse2D.Create(new(.1f + (float)random.NextDouble() * 2, .1f + (float)random.NextDouble() * 2), center),
                    1 => Circle2D.Create(.3f + (float)random.NextDouble(), center),
                    _ => Rectangle2D.FromSize(.5f + (float)random.NextDouble(), .5f + (float)random.NextDouble(), center)
                };
            }
            Check(parts);
        }

        static void Check(ConvexShape2D[] parts)
        {
            var expected = CrossSectionArea(parts);
            var actual = ShapeArea2D.Union(parts, 3);
            Assert.InRange(Math.Abs(actual - expected), 0d, .0002d);
            Assert.Equal(actual, ShapeArea2D.Union(parts.Reverse().ToArray(), 128), 5);
        }
    }

    [Theory]
    [InlineData(2f, 0f, 1f)]
    [InlineData(0f, 2f, 1f)]
    [InlineData(3f, 4f, .25f)]
    [InlineData(-3f, 4f, 1f)]
    [InlineData(3f, -4f, .3f)]
    [InlineData(2f, 3f, .001f)]
    [InlineData(.01f, 0f, 2f)]
    [InlineData(0f, 0f, 1f)]
    [InlineData(1e-18f, 0f, 1f)]
    public void CapsuleBoundariesStayAnalyticInEverySpineDirection(float x, float y, float radius)
    {
        var capsule = Capsule2.Create(Vector2f.Zero, new(x, y), radius);
        var reversed = Capsule2.Create(capsule.End, capsule.Start, radius);
        var expected = 2d * radius * Math.Sqrt((double)x * x + (double)y * y) + Math.PI * radius * radius;
        var actual = ShapeArea2D.Union([capsule, reversed], 3);
        Assert.InRange(Math.Abs(actual - expected), 0, expected * 2e-6);
        Assert.Equal(actual, ShapeArea2D.Union([capsule, capsule], 128));
        Assert.Equal(actual, ShapeArea2D.Union([reversed, capsule], 8));
    }

    [Fact]
    public void CollinearCapsulesMergeTheirStraightEdgesAndEndCaps()
    {
        var first = Capsule2.Create(new(-2, 0), Vector2f.Zero, 1);
        var second = Capsule2.Create(new(-1, 0), new(2, 0), 1);
        var adjacent = Capsule2.Create(Vector2f.Zero, new(2, 0), 1);
        var contained = Capsule2.Create(new(-1, 0), new(1, 0), .5f);
        Assert.Equal(8 + MathF.PI, ShapeArea2D.Union([first, second, contained]), 5);
        Assert.Equal(8 + MathF.PI, ShapeArea2D.Union([first, adjacent]), 5);
        var left = Capsule2.Create(new(-4, 0), new(-2, 0), 3);
        var right = Capsule2.Create(new(2, 0), new(4, 0), 3);
        Assert.Equal((float)(24 + 18 * Math.PI - CircleLens(3, 3, 4)), ShapeArea2D.Union([left, right]), 5);
    }

    [Fact]
    public void CrossingAndTouchingCapsulesCountCoveredRegionsOnce()
    {
        var horizontal = Capsule2.Create(new(-2, 0), new(2, 0), 1);
        var vertical = Capsule2.Create(new(0, -2), new(0, 2), 1);
        Assert.Equal(12 + 2 * MathF.PI, ShapeArea2D.Union([horizontal, vertical, Circle2D.Create(.5f)]), 5);
        Assert.Equal(ShapeArea2D.Union([horizontal, vertical]), ShapeArea2D.Union([vertical, horizontal]));
        var touching = Capsule2.Create(new(-2, 2), new(2, 2), 1);
        Assert.Equal(16 + 2 * MathF.PI, ShapeArea2D.Union([horizontal, touching]), 5);
    }

    [Fact]
    public void CapsuleUnionsWithCirclesEllipsesAndPolygonsKeepExposedArcsAndEdges()
    {
        var capsule = Capsule2.Create(new(-1, 0), new(1, 0), 1);
        Assert.Equal(capsule.Area, ShapeArea2D.Union([capsule, Circle2D.Create(1, new(1, 0))]), 5);
        Assert.Equal(capsule.Area, ShapeArea2D.Union([capsule, Ellipse2D.Create(new(1, .5f))]), 5);
        Assert.Equal(6 * MathF.PI, ShapeArea2D.Union([capsule, Ellipse2D.Create(new(3, 2))]), 5);
        Assert.Equal(24, ShapeArea2D.Union([capsule, Rectangle2D.Create(new(-3, -2), new(3, 2))]));
        Assert.Equal(capsule.Area, ShapeArea2D.Union([capsule, Rectangle2D.Create(new(-1, -1), new(1, 1))]), 5);
        Assert.Equal(8 + MathF.PI / 2, ShapeArea2D.Union([capsule, Rectangle2D.Create(new(0, -1), new(3, 1))]), 5);
        Assert.Equal(10 + MathF.PI / 2, ShapeArea2D.Union([capsule, Triangle2D.Create(new(0, -2), new(4, 0), new(0, 2))]), 5);
        var pointCapsule = Capsule2.Create(Vector2f.Zero, Vector2f.Zero, 1);
        Assert.Equal((float)(2 * Math.PI - CircleLens(1, 1, 1)), ShapeArea2D.Union([pointCapsule, Circle2D.Create(1, Vector2f.UnitX)]), 5);
    }

    [Fact]
    public void SmallCapsuleRadiiSurviveLargeTranslationsAndUniformScaling()
    {
        var offset = new Vector2f(1 << 20, -(1 << 20));
        var capsule = Capsule2.Create(Vector2f.Zero, new(3, 4), .001f);
        var moved = Capsule2.Create(offset, offset + new Vector2f(3, 4), capsule.Radius);
        var expected = ShapeArea2D.Union([capsule, capsule]);
        Assert.Equal(expected, ShapeArea2D.Union([moved, moved]));
        Assert.InRange(Math.Abs(expected - (10d * capsule.Radius + Math.PI * capsule.Radius * capsule.Radius)), 0, 2e-8);
        foreach (var scale in new[] { 1e-8f, 1e8f })
        {
            var scaled = Capsule2.Create(Vector2f.Zero, scale * new Vector2f(3, 4), scale * capsule.Radius);
            var actual = ShapeArea2D.Union([scaled, scaled]) / scale / scale;
            Assert.InRange(MathF.Abs(actual - expected), 0, expected * 2e-6f);
        }
        var farCircle = Capsule2.Create(new(1e20f, -1e20f), new(1e20f, -1e20f), 1);
        Assert.Equal(MathF.PI, ShapeArea2D.Union([farCircle, farCircle]), 5);
    }

    [Fact]
    public void DisjointRotatedCapsulesRetainTheirOwnAreasInDifferentCoordinateFrames()
    {
        var first = Capsule2.Create(new(-1.7308766f, -1.4338739f), new(-2.312859f, -1.8960081f), .5353085f);
        var second = Capsule2.Create(new(1.833708f, .050317526f), new(2.3724792f, .65145564f), .44707787f);
        var offset = new Vector2f(1 << 20, -(1 << 20));
        var moved = Capsule2.Create(second.Start + offset, second.End + offset, second.Radius);
        foreach (var other in new[] { second, moved })
        {
            var expected = first.Area + other.Area;
            Assert.InRange(MathF.Abs(ShapeArea2D.Union([first, other]) - expected), 0, 2e-6f);
            Assert.InRange(MathF.Abs(ShapeArea2D.Union([other, first]) - expected), 0, 2e-6f);
        }
    }

    [Fact]
    public void MixedCapsuleUnionsAgreeWithIndependentDistanceCrossSections()
    {
        var random = new Random(71653);
        for (var sample = 0; sample < 20; sample++)
        {
            ConvexShape2D[] parts = new ConvexShape2D[6];
            for (var i = 0; i < parts.Length; i++)
            {
                var center = new Vector2f((float)random.NextDouble() * 4 - 2, (float)random.NextDouble() * 4 - 2);
                parts[i] = i switch
                {
                    0 or 1 => Capsule2.Create(center, center + new Vector2f((float)random.NextDouble() * 4 - 2, (float)random.NextDouble() * 4 - 2), .15f + (float)random.NextDouble() * .75f),
                    2 => Circle2D.Create(.3f + (float)random.NextDouble(), center),
                    3 => Ellipse2D.Create(new(.2f + (float)random.NextDouble() * 2, .2f + (float)random.NextDouble() * 2), center),
                    _ => Rectangle2D.FromSize(.5f + (float)random.NextDouble(), .5f + (float)random.NextDouble(), center)
                };
            }
            var expected = CrossSectionArea(parts);
            var actual = ShapeArea2D.Union(parts, 3);
            Assert.True(Math.Abs(actual - expected) <= .0003d, $"Sample {sample}: expected {expected}, actual {actual}.");
            Assert.Equal(actual, ShapeArea2D.Union(parts.Reverse().ToArray(), 128), 5);
        }
    }

    [Fact]
    public void CapsuleCompositeCachesAreaAndKeepsItsPartsInJson()
    {
        ConvexShape2D[] parts = [Capsule2.Create(new(-2, 0), new(2, 0), 1), Capsule2.Create(new(0, -2), new(0, 2), 1)];
        var composite = CompositeShape2D.Create(parts, includeOverlap: false, areaOutlineSegments: 3);
        Assert.Equal(12 + 2 * MathF.PI, composite.Area, 5);
        Assert.Equal(16 + 2 * MathF.PI, CompositeShape2D.Create(parts).Area, 5);
        var restored = Assert.IsType<CompositeShape2D>(GeometryJson2D.ShapeFromJson(composite.ToJson<Shape2D>()).Validated());
        Assert.Equal(2, restored.Parts.Length);
        foreach (var part in restored.Parts)
        {
            Assert.IsType<Capsule2>(part);
        }

        Assert.Equal(3, restored.AreaOutlineSegments);
        Assert.False(restored.IncludeOverlap);
        Assert.Equal(composite.Area, restored.Area);
    }

    [Fact]
    public void PolygonizedRoundedRectanglesConvergeAsTheSampleCountIncreases()
    {
        var shape = RoundedRectangle2D.Create(new(-2, -1), new(2, 1), .5f);
        var coarse = ShapeArea2D.Union([shape, shape], 8);
        var fine = ShapeArea2D.Union([shape, shape], 128);
        Assert.True(coarse < fine);
        Assert.InRange(fine, shape.Area * .999f, shape.Area);
        Assert.Equal(shape.Area, ShapeArea2D.Union([shape]));
    }

    [Fact]
    public void CompositeCachesTheChosenAreaAndPreservesItsModeInJson()
    {
        ConvexShape2D[] parts = [Circle2D.Create(1), Rectangle2D.Create(new(0, -1), new(2, 1))];
        Assert.Equal(MathF.PI + 4, CompositeShape2D.Create(parts).Area);
        var composite = CompositeShape2D.Create(parts, includeOverlap: false, areaOutlineSegments: 96);
        Assert.Equal(MathF.PI / 2 + 4, composite.Area, 5);
        var json = composite.ToJson<Shape2D>();
        var restored = Assert.IsType<CompositeShape2D>(GeometryJson2D.ShapeFromJson(json).Validated());
        Assert.False(restored.IncludeOverlap);
        Assert.Equal(96, restored.AreaOutlineSegments);
        Assert.Equal(composite.Area, restored.Area);
        var legacy = JsonNode.Parse(json)!.AsObject();
        legacy.Remove("includeOverlap");
        legacy.Remove("areaOutlineSegments");
        var legacyShape = Assert.IsType<CompositeShape2D>(GeometryJson2D.ShapeFromJson(legacy.ToJsonString()).Validated());
        Assert.True(legacyShape.IncludeOverlap);
        Assert.Equal(MathF.PI + 4, legacyShape.Area);
    }

    [Fact]
    public void CompositeBuilderValidatesSegmentCountAndNonNullParts()
    {
        var composite = CompositeShape2D.Create([Circle2D.Create(1), Circle2D.Create(.1f)], includeOverlap: false);
        Assert.Equal(MathF.PI, composite.Area, 5);
        Assert.Throws<ArgumentOutOfRangeException>(() => CompositeShape2D.Create([Circle2D.Create(1)], areaOutlineSegments: 2));
        Assert.Throws<ArgumentException>(() => CompositeShape2D.Create([null!]));
    }

    internal static double CircleLens(double a, double b, double distance)
    {
        if (distance >= a + b)
        {
            return 0d;
        }

        if (distance <= Math.Abs(a - b))
        {
            return Math.PI * Math.Min(a, b) * Math.Min(a, b);
        }

        var triangle = Math.Sqrt((-distance + a + b) * (distance + a - b) * (distance - a + b) * (distance + a + b));
        return a * a * Math.Acos((distance * distance + a * a - b * b) / (2 * distance * a))
            + b * b * Math.Acos((distance * distance + b * b - a * a) / (2 * distance * b)) - triangle / 2;
    }

    [Fact]
    public void RotatedEllipseAndPolygonUnionsAreExact()
    {
        var ellipse = Ellipse2D.Create(new(2, 1), new(.5f, -.25f), .6f);
        var rectangle = Rectangle2D.FromSize(2.5f, 1.2f, new(1, .5f), -.4f);
        var polygon = ConvexPolygon2D.Create([new(-1, -2), new(2.5f, -1), new(1, 1.5f), new(-2, .5f)]);
        ConvexShape2D[] parts = [ellipse, rectangle, polygon];
        Assert.Equal(ShapeArea2D.Union(parts, 3), ShapeArea2D.Union(parts, 128));
        Assert.InRange(Math.Abs(ShapeArea2D.Union(parts, 3) - CrossSectionArea(parts)), 0d, .0002d);
        // A rectangle corner exactly on the ellipse vertex, where the covered quarter arc ends; then the same turned by a quarter.
        Assert.Equal(1.5f * MathF.PI + 4, ShapeArea2D.Union([Ellipse2D.Create(new(2, 1)), Rectangle2D.Create(new(0, 0), new(2, 2))]), 5);
        var upright = Ellipse2D.Create(new(2, 1), default, Vector2f.UnitY);
        var straddling = Rectangle2D.Create(new(-1, 1), new(1, 1), Vector2f.UnitY);
        Assert.Equal(1.5f * MathF.PI + 4, ShapeArea2D.Union([upright, straddling]), 5);
    }

    [Fact]
    public void RotatedEllipsePairsAgreeWithTheRotatedCircleLens()
    {
        var scale = new Vector2f(3, .5f);
        const float angle = .7f;
        foreach (var (first, second, distance) in new[] { (1f, 1f, 1f), (2f, 1f, .5f), (2f, 1f, 2f) })
        {
            var expected = scale.X * scale.Y * (Math.PI * (first * first + second * second) - CircleLens(first, second, distance));
            var a = Ellipse2D.Create(first * scale, default, angle);
            var b = Ellipse2D.Create(second * scale, Vector2f.Transform(new(distance * scale.X, 0), Matrix3x2.CreateRotation(angle)), angle);
            Assert.Equal((float)expected, ShapeArea2D.Union([a, b], 3), 5);
            Assert.Equal(ShapeArea2D.Union([a, b]), ShapeArea2D.Union([b, a]), 5);
        }
    }

    [Theory]
    [InlineData(2f, 1f)]
    [InlineData(50f, .01f)]
    public void RotatedEllipsesWithFourCrossingsKeepEveryExposedArc(float a, float b)
    {
        var expected = (float)(4d * a * b * Math.Atan2(a, b));
        Assert.Equal(expected, ShapeArea2D.Union([Ellipse2D.Create(new(a, b)), Ellipse2D.Create(new(a, b), default, Vector2f.UnitY)]), 5);
        Assert.Equal(expected, ShapeArea2D.Union([Ellipse2D.Create(new(a, b), default, MathF.PI / 4), Ellipse2D.Create(new(a, b), default, 3 * MathF.PI / 4)]), 5);
    }

    [Fact]
    public void RotatedEllipsesCoincideThroughCanonicalForm()
    {
        var axis = Vector2f.FromAngle(.3f);
        var ellipse = Ellipse2D.Create(new(2, 1), new(1, 1), axis);
        Assert.Equal(ellipse.Area, ShapeArea2D.Union([ellipse, Ellipse2D.Create(new(2, 1), new(1, 1), -axis)]), 5);
        Assert.Equal(ellipse.Area, ShapeArea2D.Union([ellipse, Ellipse2D.Create(new(1, 2), new(1, 1), axis.PerpCcw)]), 5);
        Assert.Equal(ellipse.Area, ShapeArea2D.Union([Ellipse2D.Create(new(2, 1), new(1, 1), Vector2f.UnitY), Ellipse2D.Create(new(2, 1), new(1, 1), -Vector2f.UnitY)]), 5);
        Assert.Equal(MathF.PI, ShapeArea2D.Union([Circle2D.Create(1), Ellipse2D.Create(Vector2f.One, default, axis)]), 5);
        var roundTrip = (Ellipse2D)GeometryJson2D.ShapeFromJson(ellipse.ToJson<Shape2D>());
        Assert.InRange(MathF.Abs(ShapeArea2D.Union([ellipse, roundTrip]) - ellipse.Area), 0f, 1e-5f);
    }

    [Fact]
    public void RotatedMixedUnionsAgreeWithTheOracleAndAreRotationInvariant()
    {
        var random = new Random(31907);
        Check([Ellipse2D.Create(new(10, .02f), default, .35f), Circle2D.Create(.25f, 3 * Vector2f.FromAngle(.35f))]);
        for (var sample = 0; sample < 32; sample++)
        {
            var angle = (float)random.NextDouble() * MathF.Tau;
            var parts = new ConvexShape2D[6];
            for (var i = 0; i < parts.Length; i++)
            {
                var center = new Vector2f((float)random.NextDouble() * 4 - 2, (float)random.NextDouble() * 4 - 2);
                var turn = (float)random.NextDouble() * MathF.Tau;
                parts[i] = (i % 3) switch
                {
                    0 => Ellipse2D.Create(new(.1f + (float)random.NextDouble() * 2, .1f + (float)random.NextDouble() * 2), center, turn),
                    1 => Circle2D.Create(.3f + (float)random.NextDouble(), center),
                    _ => Rectangle2D.FromSize(.5f + (float)random.NextDouble(), .5f + (float)random.NextDouble(), center, turn)
                };
            }
            Check(parts);
            var rotation = Matrix3x2.CreateRotation(angle);
            var rotated = parts.Select(part => part switch
            {
                Ellipse2D e => (ConvexShape2D)Ellipse2D.Create(e.Radii, Vector2f.Transform(e.Center, rotation), e.AngleRadians + angle),
                Circle2D c => Circle2D.Create(c.Radius, Vector2f.Transform(c.Center, rotation)),
                Rectangle2D r => Rectangle2D.FromSize(r.Size, Vector2f.Transform(r.Center, rotation), r.AngleRadians + angle),
                _ => throw new InvalidOperationException()
            }).ToArray();
            Assert.Equal(ShapeArea2D.Union(parts), ShapeArea2D.Union(rotated), 4);
        }

        static void Check(ConvexShape2D[] parts)
        {
            var expected = CrossSectionArea(parts);
            Assert.InRange(Math.Abs(ShapeArea2D.Union(parts, 3) - expected), 0d, .0002d);
            Assert.Equal(ShapeArea2D.Union(parts, 3), ShapeArea2D.Union(parts.Reverse().ToArray(), 128), 5);
        }
    }

    [Fact]
    public void ASlightlyLongAxisStillIntegratesTheEllipseArea()
    {
#pragma warning disable APP2D001 // Raw construction is the point: a validated axis may be 0.001 off unit length.
        var ellipse = new Ellipse2D { Radii = new(2, 1), Axis = new(1.0005f, 0) };
#pragma warning restore APP2D001
        Assert.Equal(Area2D.Ellipse(new(2, 1)) + MathF.PI, ShapeArea2D.Union([ellipse, Circle2D.Create(1, new(10, 0))]), 5);
        // The unit circle touches the minor vertices from inside; a 1.0005 projection would push its arcs outside.
        Assert.Equal(Area2D.Ellipse(new(2, 1)), ShapeArea2D.Union([ellipse, Circle2D.Create(1)]), 5);
    }

    private static ConvexPolygon2D RandomPolygon(Random random)
    {
        var angle = (float)random.NextDouble() * MathF.Tau;
        var transform = Matrix3x2.CreateRotation(angle) * Matrix3x2.CreateTranslation((float)random.NextDouble() * 4 - 2, (float)random.NextDouble() * 4 - 2);
        Vector2f[] points = [new(-1, -.7f), new(1, -.7f), new(1, .7f), new(-1, .7f)];
        for (var i = 0; i < points.Length; i++)
        {
            points[i] = Vector2f.Transform(points[i], transform);
        }

        if (random.Next(2) == 0)
        {
            Array.Reverse(points);
        }

        return ConvexPolygon2D.Create(points);
    }

    internal static double CrossSectionArea(ConvexShape2D[] parts)
    {
        var bounds = parts.Select(ShapeBounds2D.Calculate).ToArray();
        var minimum = bounds.Min(b => b.Min.X);
        var maximum = bounds.Max(b => b.Max.X);
        const int steps = 32768;
        var width = ((double)maximum - minimum) / steps;
        var intervals = new List<(double Low, double High)>();
        var area = 0d;
        for (var i = 0; i < steps; i++)
        {
            var x = minimum + (i + .5) * width;
            intervals.Clear();
            foreach (var part in parts)
            {
                if (part is Circle2D circle)
                {
                    var squared = (double)circle.Radius * circle.Radius - (x - circle.Center.X) * (x - circle.Center.X);
                    if (squared <= 0d)
                    {
                        continue;
                    }

                    var half = Math.Sqrt(squared);
                    intervals.Add((circle.Center.Y - half, circle.Center.Y + half));
                }
                else if (part is Ellipse2D ellipse)
                {
                    // In the ellipse's own frame the vertical line at x is e + g s with s = y - C.Y; solve |e + g s|^2 = 1.
                    var frame = ellipse.Frame;
                    var dx = x - ellipse.Center.X;
                    var ex = frame.Axis.X * dx / ellipse.Radii.X;
                    var ey = frame.Perp.X * dx / ellipse.Radii.Y;
                    var gx = frame.Axis.Y / ellipse.Radii.X;
                    var gy = frame.Perp.Y / ellipse.Radii.Y;
                    var a = gx * gx + gy * gy;
                    var b = ex * gx + ey * gy;
                    var c = ex * ex + ey * ey - 1d;
                    var discriminant = b * b - a * c;
                    if (discriminant <= 0d)
                    {
                        continue;
                    }

                    var root = Math.Sqrt(discriminant);
                    intervals.Add((ellipse.Center.Y + (-b - root) / a, ellipse.Center.Y + (-b + root) / a));
                }
                else if (part is Rectangle2D or ConvexPolygon2D)
                {
                    Vector2f[] corners;
                    if (part is Rectangle2D rectangle)
                    {
                        corners = new Vector2f[4];
                        rectangle.WriteCorners(corners);
                    }
                    else
                    {
                        corners = ((ConvexPolygon2D)part).Vertices.ToArray();
                    }

                    var low = double.PositiveInfinity;
                    var high = double.NegativeInfinity;
                    var crossings = 0;
                    for (var j = 0; j < corners.Length; j++)
                    {
                        var from = corners[j];
                        var to = corners[(j + 1) % corners.Length];
                        if (x <= Math.Min(from.X, to.X) || x >= Math.Max(from.X, to.X))
                        {
                            continue;
                        }

                        var y = from.Y + ((double)to.Y - from.Y) * (x - from.X) / ((double)to.X - from.X);
                        low = Math.Min(low, y);
                        high = Math.Max(high, y);
                        crossings++;
                    }
                    if (crossings >= 2)
                    {
                        intervals.Add((low, high));
                    }
                }
                else if (part is Capsule2 capsule)
                {
                    if (x <= Math.Min(capsule.Start.X, capsule.End.X) - (double)capsule.Radius || x >= Math.Max(capsule.Start.X, capsule.End.X) + (double)capsule.Radius)
                    {
                        continue;
                    }

                    var dx = (double)capsule.End.X - capsule.Start.X;
                    var dy = (double)capsule.End.Y - capsule.Start.Y;
                    var parameter = dx == 0d ? .5d : Math.Clamp((x - capsule.Start.X) / dx, 0d, 1d);
                    var inside = capsule.Start.Y + parameter * dy;
                    var lowOutside = Math.Min(capsule.Start.Y, capsule.End.Y) - (double)capsule.Radius;
                    var lowInside = inside;
                    var highInside = inside;
                    var highOutside = Math.Max(capsule.Start.Y, capsule.End.Y) + (double)capsule.Radius;
                    // Locate the two vertical crossings using distance to the spine, independently
                    // of the production rectangle-and-disks boundary decomposition.
                    for (var step = 0; step < 32; step++)
                    {
                        var lowMiddle = (lowOutside + lowInside) * .5d;
                        if (CapsuleContains(capsule, x, lowMiddle))
                        {
                            lowInside = lowMiddle;
                        }
                        else
                        {
                            lowOutside = lowMiddle;
                        }

                        var highMiddle = (highInside + highOutside) * .5d;
                        if (CapsuleContains(capsule, x, highMiddle))
                        {
                            highInside = highMiddle;
                        }
                        else
                        {
                            highOutside = highMiddle;
                        }
                    }
                    intervals.Add((lowInside, highInside));
                }
            }
            intervals.Sort(static (a, b) => a.Low.CompareTo(b.Low));
            var end = double.NegativeInfinity;
            foreach (var (low, high) in intervals)
            {
                area += Math.Max(0d, high - Math.Max(low, end)) * width;
                end = Math.Max(end, high);
            }
        }
        return area;
    }

    private static bool CapsuleContains(Capsule2 capsule, double x, double y)
    {
        var dx = (double)capsule.End.X - capsule.Start.X;
        var dy = (double)capsule.End.Y - capsule.Start.Y;
        var lengthSquared = dx * dx + dy * dy;
        var parameter = lengthSquared == 0 ? 0 : Math.Clamp(((x - capsule.Start.X) * dx + (y - capsule.Start.Y) * dy) / lengthSquared, 0, 1);
        var ox = x - capsule.Start.X - parameter * dx;
        var oy = y - capsule.Start.Y - parameter * dy;
        return ox * ox + oy * oy <= (double)capsule.Radius * capsule.Radius;
    }
}
