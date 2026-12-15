using App2d.Core.Geometry.Bounds;
using App2d.Core.Geometry.Primitives.Operations;
using System.Diagnostics;
using System.Globalization;

// Run in Release. Counts cover one fit. Times include hull construction and final containment.
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
const int budget = 25_001;
var cases = new Dictionary<string, Vector2f[]>
{
    ["equilateral"] = [new(1, 0), new(-.5f, .8660254f), new(-.5f, -.8660254f)],
    ["scalene"] = [new(0, 0), new(1, 2.5f), new(4, 0)],
    ["rectangle"] = [new(-2, -1), new(2, -1), new(2, 1), new(-2, 1)],
    ["hexagon"] = [new(1, 0), new(.5f, .8660254f), new(-.5f, .8660254f),
        new(-1, 0), new(-.5f, -.8660254f), new(.5f, -.8660254f)],
    ["pentagon"] = Ring(5),
    ["heptagon"] = Ring(7),
    ["dense-ring"] = Ring(720),
    ["almost-round"] = Ring(64, 1.001),
    ["mesh"] = [new(-2.4f, .35f), new(-1.8f, -.65f), new(.55f, -1.1f), new(2.25f, -.4f),
        new(2.1f, .5f), new(1.1f, .92f), new(-.95f, 1.2f), new(-2, 1.1f), new(0, 0)],
    ["ellipse"] = Enumerable.Range(0, 128).Select(i =>
        new Vector2f((float)(4 * Math.Cos(i * Math.Tau / 128)), (float)Math.Sin(i * Math.Tau / 128)).Rotate(.41f)).ToArray()
};

foreach (var points in cases.Values) CapsuleFit2D.MinimumArea(points);
Console.WriteLine("Shape,Hull,SelectionTolerance,RefinementTolerance,MaxDirections,DirectionsTested,RadiusEvaluations,HeightEvaluations," +
    "SelectionDirections,SelectionRadii,SelectionHeights,RefinementDirections,RefinementRadii,RefinementHeights," +
    "Area,SearchGap,InsideGap,OutsideGap,RelativeGap,MedianMilliseconds");
foreach (var (name, points) in cases)
{
    var hull = PolygonGeometry2D.ConvexHull(points).Length;
    foreach (var (selection, refinement) in new[] { (.001, .001), (.001, 1e-5), (.001, 1e-7), (1e-6, 1e-6), (1e-7, 1e-7) })
    {
        var times = new double[3];
        CapsuleFit2D fit = default;
        for (var run = 0; run < times.Length; run++)
        {
            var start = Stopwatch.GetTimestamp();
            fit = CapsuleFit2D.MinimumArea(points, selection, budget, refinement);
            times[run] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            if (!points.All(fit.ToCapsule().ContainsPoint)) throw new InvalidOperationException($"Missed vertex in {name}.");
        }
        Array.Sort(times);
        var global = fit.SelectionWork;
        var local = fit.RefinementWork;
        Console.WriteLine($"{name},{hull},{selection},{refinement},{budget},{fit.DirectionsTested},{fit.RadiusEvaluations},{fit.HeightEvaluations}," +
            $"{global.DirectionsTested},{global.RadiusEvaluations},{global.HeightEvaluations}," +
            $"{local.DirectionsTested},{local.RadiusEvaluations},{local.HeightEvaluations}," +
            $"{fit.Area:R},{fit.SearchGap:R},{fit.InsideGap:R},{fit.OutsideGap:R},{fit.RelativeGap:R},{times[1]:F3}");
    }
}

static Vector2f[] Ring(int sides, double stretch = 1)
{
    var (sin, cos) = Math.SinCos(.107);
    return Enumerable.Range(0, sides).Select(i =>
    {
        var (y, x) = Math.SinCos(i * Math.Tau / sides);
        return new Vector2f((float)(stretch * x * cos - y * sin), (float)(stretch * x * sin + y * cos));
    }).ToArray();
}
