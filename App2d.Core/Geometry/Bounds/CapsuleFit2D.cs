using App2d.Core.Geometry.Primitives;
using App2d.Core.Geometry.Primitives.Operations;
using App2d.Core.Geometry.Shapes;
using App2d.Core.Validation;

namespace App2d.Core.Geometry.Bounds;

/// <summary>Search work in one phase. A height evaluation scans all hull vertices at one trial height.</summary>
public readonly record struct CapsuleFitWork2D(int DirectionsTested, long RadiusEvaluations, long HeightEvaluations);

/// <summary>A minimum-area enclosing capsule fit, including the zero-radius point and segment cases.</summary>
/// <param name="Start">First spine endpoint in the input coordinate system.</param>
/// <param name="End">Second spine endpoint. Equal endpoints describe a disk.</param>
/// <param name="Radius">Radius rounded outward after storing both endpoints as floats.</param>
/// <param name="LowerAreaEstimate">Numerical lower bound for the continuous minimum, in squared input units.</param>
/// <param name="DirectionsTested">Direction evaluations, including sector rejections and full solves at a winning angle.</param>
public readonly record struct CapsuleFit2D(
    Vector2f Start, Vector2f End, float Radius, double LowerAreaEstimate, int DirectionsTested)
{
    private const double DefaultTolerance = 1e-7;
    private const int DefaultDirectionLimit = 25_001;

    /// <summary>Work across all orientations up to the handoff or the work limit.</summary>
    public CapsuleFitWork2D SelectionWork { get; private init; }

    /// <summary>Additional work in the chosen sector after competing bounds met the selection target.</summary>
    public CapsuleFitWork2D RefinementWork { get; private init; }

    /// <summary>Number of trial radii evaluated across both phases.</summary>
    public long RadiusEvaluations => SelectionWork.RadiusEvaluations + RefinementWork.RadiusEvaluations;

    /// <summary>Number of trial line heights evaluated across both phases.</summary>
    public long HeightEvaluations => SelectionWork.HeightEvaluations + RefinementWork.HeightEvaluations;

    /// <summary>Area of the stored fit, evaluated in double precision.</summary>
    public double Area => Cost(Vector2d.Distance(Start.ToVector2d(), End.ToVector2d()), Radius);

    /// <summary>Numerical lower bound in the angular sector containing the best sampled direction at handoff.</summary>
    public double InsideLowerAreaEstimate { get; private init; } = LowerAreaEstimate;

    /// <summary>Numerical lower bound across the competing directions, retained throughout refinement.</summary>
    public double OutsideLowerAreaEstimate { get; private init; } = LowerAreaEstimate;

    /// <summary>Estimated fractional area gap within the chosen sector, including float rounding.</summary>
    public double InsideGap => Gap(Area, InsideLowerAreaEstimate);

    /// <summary>Estimated fractional area gap against the other sectors, including float rounding.</summary>
    public double OutsideGap => Gap(Area, OutsideLowerAreaEstimate);

    /// <summary>Global search gap before rounding. Falls back to the stored gap if normalization loses the hull width.</summary>
    public double SearchGap { get; private init; }

    /// <summary>Global gap. Both sector gaps must meet a tolerance for the stored fit to meet it globally.</summary>
    public double RelativeGap => Gap(Area, LowerAreaEstimate);

    private static double Gap(double area, double lower) =>
        area <= lower ? 0 : lower > 0 ? area / lower - 1 : double.PositiveInfinity;

    /// <summary>Creates a collision shape with the fitted spine and at least the specified radius.</summary>
    /// <param name="minimumRadius">Nonnegative radius floor in local units. A zero-radius fit needs a positive floor.</param>
    /// <param name="throwIfBelowMinimum">Reject thinner geometry instead of widening it.</param>
    /// <exception cref="ArgumentOutOfRangeException">The resulting radius is zero or the fit fails the strict minimum.</exception>
    public Capsule2 ToCapsule(float minimumRadius = 0f, bool throwIfBelowMinimum = false)
    {
        Ensure.NonNegative(minimumRadius);
        if (throwIfBelowMinimum)
        {
            Ensure.GreaterThanOrEqual(Radius, minimumRadius);
        }
        return Capsule2.Create(Start, End, Math.Max(Radius, minimumRadius));
    }

    /// <summary>
    /// Fits a freely oriented enclosing capsule to unordered vertices. Intended for preprocessing.
    /// The search uses the convex hull and checks the rounded result against every input point.
    /// </summary>
    /// <param name="points">One or more finite points. Duplicates are allowed.</param>
    /// <param name="relativeTolerance">Global relative area target in (0, 1). The default is 1e-7.</param>
    /// <param name="maxDirections">Shared budget. A split costs two directions and a full reevaluation costs one.</param>
    /// <param name="refinementTolerance">Optional tighter area target in the chosen sector only.</param>
    /// <returns>The best fit found. Inspect <see cref="RelativeGap"/> when the tolerance matters.</returns>
    public static CapsuleFit2D MinimumArea(ReadOnlySpan<Vector2f> points,
        double relativeTolerance = DefaultTolerance, int maxDirections = DefaultDirectionLimit, double? refinementTolerance = null) =>
        Fit(points.ToArray(), relativeTolerance, maxDirections, refinementTolerance);

    /// <summary>Fits an enclosing capsule to a point sequence, enumerated once.</summary>
    public static CapsuleFit2D MinimumArea(IEnumerable<Vector2f> points,
        double relativeTolerance = DefaultTolerance, int maxDirections = DefaultDirectionLimit, double? refinementTolerance = null) =>
        Fit(Ensure.RequireNotNull(points).ToArray(), relativeTolerance, maxDirections, refinementTolerance);

    /// <summary>
    /// Fits an enclosing capsule to a counter-clockwise convex polygon, skipping convex-hull construction.
    /// </summary>
    /// <param name="polygon">A convex polygon with finite vertices ordered counter-clockwise.</param>
    /// <param name="relativeTolerance">Global relative area target in (0, 1). The default is 1e-7.</param>
    /// <param name="maxDirections">Shared budget. A split costs two directions and a full reevaluation costs one.</param>
    /// <param name="refinementTolerance">Optional tighter area target in the chosen sector only.</param>
    /// <returns>The best fit found. Inspect <see cref="RelativeGap"/> when the tolerance matters.</returns>
    public static CapsuleFit2D MinimumArea(ConvexPolygon2D polygon,
        double relativeTolerance = DefaultTolerance, int maxDirections = DefaultDirectionLimit, double? refinementTolerance = null)
    {
        Ensure.RequireNotNull(polygon);
        var vertices = polygon.Vertices;
        Ensure.ThrowIfTooShort(vertices, 3, nameof(polygon));
        var localTolerance = ValidateTolerances(relativeTolerance, maxDirections, refinementTolerance);
        EnsureCounterClockwiseConvex(vertices, nameof(polygon));
        var hull = vertices.ToArray();
        return RunSearch(hull, hull, relativeTolerance, localTolerance, maxDirections, null);
    }

    internal static CapsuleFit2D Fit(Vector2f[] points, double relativeTolerance, int maxDirections,
        double? refinementTolerance, Action<Vector2d, double, double>? observeSector = null)
    {
        Ensure.ThrowIfTooShort<Vector2f>(points, 1);
        var localTolerance = ValidateTolerances(relativeTolerance, maxDirections, refinementTolerance);
        foreach (var point in points)
        {
            Ensure.Finite(point, nameof(points));
        }

        var hull = PolygonGeometry2D.ConvexHullOfFinitePoints(points);
        if (hull.Length <= 2)
        {
            return Enclose(points, hull[0], hull[^1], 0, 0);
        }

        return RunSearch(hull, points, relativeTolerance, localTolerance, maxDirections, observeSector);
    }

    private static double ValidateTolerances(double relativeTolerance, int maxDirections, double? refinementTolerance)
    {
        Ensure.InRange(relativeTolerance, 0d, 1d, bounds: RangeBounds.Open);
        var localTolerance = Ensure.InRange(refinementTolerance ?? relativeTolerance, 0d, 1d,
            nameof(refinementTolerance), bounds: RangeBounds.Open);
        Ensure.Positive(maxDirections);
        return localTolerance;
    }

    private static void EnsureCounterClockwiseConvex(ReadOnlySpan<Vector2f> vertices, string paramName)
    {
        foreach (var vertex in vertices)
        {
            Ensure.Finite(vertex, paramName);
        }

        var count = vertices.Length;
        var previousEdge = vertices[0].ToVector2d() - vertices[^1].ToVector2d();
        var previousUpper = IsUpperHalf(previousEdge);
        var wraps = 0;
        for (var i = 0; i < count; i++)
        {
            var next = vertices[i + 1 == count ? 0 : i + 1].ToVector2d();
            var edge = next - vertices[i].ToVector2d();
            var cross = previousEdge.Cross(edge);
            if (edge == Vector2d.Zero || cross < 0 || (cross == 0 && previousEdge.Dot(edge) <= 0))
            {
                Ensure.ThrowInvalid("Polygon vertices must form a counter-clockwise convex perimeter.", paramName);
            }

            var upper = IsUpperHalf(edge);
            if (!previousUpper && upper)
            {
                wraps++;
            }
            previousEdge = edge;
            previousUpper = upper;
        }

        if (wraps != 1)
        {
            Ensure.ThrowInvalid("Polygon vertices must form a counter-clockwise convex perimeter.", paramName);
        }

        static bool IsUpperHalf(Vector2d edge) => edge.Y > 0 || (edge.Y == 0 && edge.X > 0);
    }

    private static CapsuleFit2D RunSearch(Vector2f[] hull, ReadOnlySpan<Vector2f> points, double relativeTolerance,
        double localTolerance, int maxDirections, Action<Vector2d, double, double>? observeSector)
    {
        var search = new Search(hull) { ObserveSector = observeSector };
        return search.Run(points, SearchTolerance(relativeTolerance),
            SearchTolerance(Math.Min(relativeTolerance, localTolerance)), maxDirections);
    }

    // A float radius rounded up by one step can affect the quadratic area term
    // twice as much. Leave room for rounding even at float-scale targets.
    private static double SearchTolerance(double tolerance) =>
        tolerance - Math.Min(0.75 * tolerance, 2 * Realf.MachineEpsilon);

    private static double Cost(double length, double radius) => radius * (2 * length + Math.PI * radius);

    private static CapsuleFit2D Enclose(ReadOnlySpan<Vector2f> points, Vector2f start, Vector2f end,
        double lowerArea, int directions)
    {
        // Use the same segment and predicate as Capsule2.ContainsPoint, including at the cap joins.
        var a = start.ToVector2d();
        var b = end.ToVector2d();
        var squared = 0d;
        foreach (var point in points)
        {
            squared = Math.Max(squared, LinearGeometry2D.DistanceSquaredToSegment(point.ToVector2d(), a, b));
        }

        var radius = (float)Math.Sqrt(squared);
        if ((double)radius * radius < squared)
        {
            radius = MathF.BitIncrement(radius);
        }
        var area = Cost(a.Distance(b), radius);
        return new(start, end, radius, Math.Min(lowerArea, area), directions);
    }

    // Work in coordinates where the bounding box diagonal is one. Every useful spine has length <= 1.
    private sealed class Search
    {
        private const double BoundPadding = 1e-13;
        private const double MinQ = 0.4;
        private const double MaxQ = 1;
        // 6 * pi - 64 * sqrt(6) / 9, rounded down slightly for strictness.
        private const double RadialCurvature = 1.430962195;

        private readonly record struct Sector(double From, double To,
            double FromUpper, double ToUpper, double CenterUpper = double.PositiveInfinity)
        {
            public double Angle => (From + To) / 2;
            public double HalfWidth => (To - From) / 2;
            public bool Contains(double angle) => From <= angle && angle <= To;
        }
        private readonly record struct Direction(Vector2d Axis, double HalfSpan, double HeightTolerance);
        private readonly record struct SectorBounds(double Lower, double MinRadius, double MaxLength);
        private readonly record struct Sample(double Q, double Lower, double Upper);
        private readonly record struct Tangent(double Area, double Slope);

        private readonly Vector2d _origin;
        private readonly double _scale;
        private readonly Vector2d _referenceAxis;
        private readonly double _separation;
        private readonly double _diskArea;
        private readonly Vector2f[] _vertices;
        private readonly Vector2d[] _hull;
        private readonly Vector2d[] _projected;
        private PriorityQueue<Sector, double> _pending = new();
        private int _directions;
        private long _radii;
        private long _heights;
        private double _bestAngle;
        private double _midHeight;
        private int _bottom;
        private int _top;
        private double _bestArea;
        private double _bestRadius;
        private bool _nearDisk;
        private Vector2d _start;
        private Vector2d _end;
        private CapsuleFit2D _stored;

        // Optional diagnostic for checking even the sectors that never enter the queue.
        // Arguments are the center axis, half-angle in radians and lower area in input units.
        public Action<Vector2d, double, double>? ObserveSector { get; init; }

        public Search(Vector2f[] hull)
        {
            // Use a widely separated pair to restrict angles, especially for thin hulls.
            var west = hull[0];
            var east = west;
            var north = west;
            var south = west;
            foreach (var p in hull)
            {
                if (p.X < west.X) west = p;
                if (p.X > east.X) east = p;
                if (p.Y > north.Y) north = p;
                if (p.Y < south.Y) south = p;
            }
            var min = new Vector2d(west.X, south.Y);
            var max = new Vector2d(east.X, north.Y);
            var size = max - min;
            _origin = min.Midpoint(max);
            _scale = size.Length();
            var (first, last) = size.X >= size.Y ? (west, east) : (south, north);
            var pair = last.ToVector2d() - first.ToVector2d();
            var distance = pair.Length();
            _referenceAxis = pair / distance;
            _separation = distance / _scale;
            _vertices = hull;
            _hull = new Vector2d[hull.Length];
            _projected = new Vector2d[hull.Length];
            // The box-centered disk is an inexpensive initial candidate for nearly round meshes.
            var squaredRadius = 0d;
            for (var i = 0; i < hull.Length; i++)
            {
                _hull[i] = (hull[i].ToVector2d() - _origin) / _scale;
                squaredRadius = Math.Max(squaredRadius, _hull[i].LengthSquared());
            }
            _diskArea = Math.PI * squaredRadius;
            _bestArea = _diskArea;
            _bestRadius = Math.Sqrt(squaredRadius);
            _nearDisk = true;
            var center = _origin.ToVector2f();
            _stored = Enclose(_vertices, center, center, 0, 0);
            // For very thin hulls, restoring even one endpoint from normalized
            // coordinates can introduce an error larger than the entire width.
            ConsiderRounded(first, last);
        }

        public CapsuleFit2D Run(ReadOnlySpan<Vector2f> points, double selectionTolerance, double localTolerance, int maxDirections)
        {
            // For separation d, d |sin(angle)| <= 2r and area >= pi d r / 2.
            _directions = 1;
            var halfSpan = Project(_referenceAxis);
            var center = FitDirection(_referenceAxis, halfSpan);
            var limit = Math.Asin(Math.Min(1, 4 * _bestArea / (Math.PI * _separation * _separation) + 1e-13));
            var areaScale = _scale * _scale;
            // The root inherits this bound even when the rotation estimate is zero.
            // Subdivide can stop immediately if the hull already meets the target.
            var hullArea = HullAreaLower(_vertices);
            var hullLower = (hullArea / areaScale) * (1 - 1e-12);
            AddSector(new(-limit, limit, _diskArea, _diskArea), Bounds(_referenceAxis, halfSpan, limit), center, hullLower);

            Subdivide(selectionTolerance, maxDirections, selecting: true);
            var outside = KeepWinningSector();
            var canRefine = _bestArea <= (1 + selectionTolerance) * outside;
            if (canRefine) RefineBestDirection(maxDirections);

            var selection = new CapsuleFitWork2D(_directions, _radii, _heights);
            var selectedAngle = _bestAngle;
            if (canRefine) Subdivide(localTolerance, maxDirections, selecting: false);
            if (_bestAngle != selectedAngle) RefineBestDirection(maxDirections);

            var inside = _pending.TryPeek(out _, out var least) ? Math.Min(_bestArea, least) : _bestArea;
            // Centering can round a very thin hull to a line. If the continuous
            // candidate contradicts the hull, use only the original-coordinate
            // bound and the enclosure checked against every input point.
            var searchArea = _bestArea * areaScale;
            var lostWidth = searchArea < hullArea;
            var insideArea = lostWidth ? hullArea : Math.Max(hullArea, inside * areaScale);
            var outsideArea = lostWidth ? hullArea : Math.Max(hullArea, outside * areaScale);
            var lowerArea = Math.Min(insideArea, outsideArea);
            RoundSpine();
            var fit = Enclose(points, _stored.Start, _stored.End, lowerArea, _directions);
            return fit with
            {
                SearchGap = lostWidth ? fit.RelativeGap : Gap(searchArea, lowerArea),
                InsideLowerAreaEstimate = insideArea,
                OutsideLowerAreaEstimate = outsideArea,
                SelectionWork = selection,
                RefinementWork = new(_directions - selection.DirectionsTested,
                    _radii - selection.RadiusEvaluations, _heights - selection.HeightEvaluations)
            };
        }

        // Every capsule contains the convex hull. In the original coordinates
        // each float-by-float product is exact in double. Round the differences
        // and sums downward so cancellation cannot inflate this lower bound.
        private static double HullAreaLower(ReadOnlySpan<Vector2f> hull)
        {
            var previous = hull[^1].ToVector2d();
            var twiceArea = 0d;
            foreach (var vertex in hull)
            {
                var current = vertex.ToVector2d();
                var cross = Math.BitDecrement(previous.Cross(current));
                twiceArea = Math.BitDecrement(twiceArea + cross);
                previous = current;
            }

            // A noncollinear float triangle has twice-area at least one lattice cell.
            return Math.Max(twiceArea, (double)float.Epsilon * float.Epsilon) / 2;
        }

        private void RefineBestDirection(int maxDirections)
        {
            // The reference direction already had a full solve. Revisiting a sampled
            // angle improves the feasible area but cannot replace a sector bound.
            if (_bestAngle == 0 || _directions >= maxDirections) return;
            var axis = _referenceAxis.Rotate(_bestAngle);
            FitDirection(axis, Project(axis));
            _directions++;
        }

        private void Subdivide(double tolerance, int maxDirections, bool selecting)
        {
            while (_directions <= maxDirections - 2 && _pending.TryPeek(out var next, out var bound)
                && _bestArea > (1 + tolerance) * bound && next.HalfWidth > 1e-14)
            {
                _pending.Dequeue();
                // The heap is ordered by lower bound, not by the area at the sector center.
                // Hand off early if the winner's sector is the only remaining competitor.
                if (selecting && _directions > 1 && next.Contains(_bestAngle)
                    && (!_pending.TryPeek(out _, out var other) || _bestArea <= (1 + tolerance) * other))
                {
                    _pending.Enqueue(next, bound);
                    break;
                }
                Visit(new(next.From, next.Angle, next.FromUpper, next.CenterUpper), bound, tolerance);
                Visit(new(next.Angle, next.To, next.CenterUpper, next.ToUpper), bound, tolerance);
                _directions += 2;
            }
        }

        private double KeepWinningSector()
        {
            // A previous midpoint can now lie exactly on a split. Keep both incident
            // intervals in that case, so refinement can approach it from either side.
            var local = new PriorityQueue<Sector, double>();
            var outside = _bestArea; // Also covers sectors already ruled out at an earlier, higher area.
            foreach (var (sector, bound) in _pending.UnorderedItems)
            {
                if (sector.Contains(_bestAngle)) local.Enqueue(sector, bound);
                else outside = Math.Min(outside, bound);
            }
            _pending = local;
            return outside;
        }

        private void ConsiderRounded(Vector2f start, Vector2f end)
        {
            // Improving the continuous solution can make the stored one worse.
            // Compare on the hull here, then check every input once at the end.
            var candidate = Enclose(_vertices, start, end, 0, 0);
            if (candidate.Area < _stored.Area) _stored = candidate;
        }

        private void RoundSpine()
        {
            if (!float.IsFinite(_stored.Radius))
            {
                // At the limits of float range the optimal radius itself can overflow.
                var bounds = Rect2f.FromPoints(_vertices);
                _stored = Enclose(_vertices, bounds.CenterLeft, bounds.CenterRight, 0, 0);
                return;
            }

            // Outward rounding can buy a shorter spine. Conversely a slightly
            // longer spine may let us use the next smaller representable radius.
            var axis = _referenceAxis.Rotate(_bestAngle);
            var halfSpan = Project(axis);
            var height = axis.Cross((_start + _end) / 2);
            var radius = MathF.BitIncrement((float)(_bestRadius * _scale));
            if (!float.IsFinite(radius)) radius = float.MaxValue;
            // Try both rounding directions per coordinate only when conversion
            // has already cost at least half a float epsilon in relative area.
            var tryNeighbors = _stored.Area > _bestArea * _scale * _scale * (1 + Realf.MachineEpsilon / 2d);
            for (var i = 0; i < 3; i++, radius = MathF.BitDecrement(radius))
            {
                var r = radius / _scale;
                if (r < halfSpan) break;
                var h = Math.Clamp(height, _midHeight - (r - halfSpan), _midHeight + (r - halfSpan));
                var left = double.PositiveInfinity;
                var right = double.NegativeInfinity;
                foreach (var p in _projected)
                {
                    var reach = HalfChord(r, h - p.Y);
                    left = Math.Min(left, p.X + reach);
                    right = Math.Max(right, p.X - reach);
                }
                if (right < left) left = right = (left + right) / 2;
                var start = axis * left + axis.PerpCcw * h;
                var end = axis * right + axis.PerpCcw * h;
                if (tryNeighbors) TryRoundings(start, end);
                else ConsiderRounded(Restore(start), Restore(end));
            }
        }

        private void TryRoundings(Vector2d start, Vector2d end)
        {
            Span<Vector2f> first = stackalloc Vector2f[4];
            Span<Vector2f> last = stackalloc Vector2f[4];
            var startCount = Neighbors(start, first);
            var endCount = Neighbors(end, last);
            foreach (var a in first[..startCount])
            {
                foreach (var b in last[..endCount]) ConsiderRounded(a, b);
            }

            int Neighbors(Vector2d point, Span<Vector2f> results)
            {
                var nearest = Restore(point);
                var exact = _origin + point * _scale;
                var x = Other(nearest.X, exact.X);
                var y = Other(nearest.Y, exact.Y);
                results[0] = nearest;
                var count = 1;
                if (x != nearest.X) results[count++] = new(x, nearest.Y);
                if (y != nearest.Y) results[count++] = new(nearest.X, y);
                if (x != nearest.X && y != nearest.Y) results[count++] = new(x, y);
                return count;
            }

            static float Other(float rounded, double exact) =>
                rounded < exact && rounded < float.MaxValue ? MathF.BitIncrement(rounded) :
                rounded > exact && rounded > -float.MaxValue ? MathF.BitDecrement(rounded) : rounded;
        }

        private Vector2f Restore(Vector2d point)
        {
            var limit = new Vector2d(float.MaxValue);
            return (_origin + point * _scale).Clamp(-limit, limit).ToVector2f();
        }

        private void Visit(Sector sector, double parentLower, double tolerance)
        {
            var axis = _referenceAxis.Rotate(sector.Angle);
            var halfSpan = Project(axis);
            var bounds = Bounds(axis, halfSpan, sector.HalfWidth);
            if (bounds.Lower - BoundPadding >= _bestArea / (1 + tolerance))
            {
                // Keep the bound for reporting and possible tighter local refinement.
                AddSector(sector, bounds, (0, _diskArea), parentLower);
                return;
            }
            var previousArea = _bestArea;
            var center = FitDirection(axis, halfSpan, tolerance, RotationLoss(bounds, sector.HalfWidth));
            if (_bestArea < previousArea) _bestAngle = sector.Angle;
            AddSector(sector, bounds, center, parentLower);
        }

        private SectorBounds Bounds(Vector2d axis, double halfSpan, double halfWidth)
        {
            var minRadius = Math.Max(0, halfSpan - halfWidth / 2);
            var lower = Cost(Math.Max(0, _separation - 2 * minRadius), minRadius);
            var upper = _bestArea + BoundPadding;
            var maxLength = LengthLimit(minRadius, upper);
            if (minRadius == 0 || lower >= upper) return new(lower, minRadius, maxLength);
            var diskArea = Math.Min(_diskArea, Cost(0, _bestRadius + _start.Distance(_end) / 2)) + BoundPadding;

            // The two transverse extremes usually give the strongest pair near a disk.
            // On an odd polygon a neighbor can complete a supporting triangle instead.
            var a = _projected[_bottom];
            var b = _projected[_top];
            var delta = b - a;
            var distance = delta.Length();
            Constrain(distance / 2, Math.Abs(delta.X) / (2 * distance));

            var midpoint = (_start + _end) / 2;
            var origin = new Vector2d(axis.Dot(midpoint), axis.Cross(midpoint));
            var p = a - origin;
            var q = b - origin;
            var count = _projected.Length;
            Triangle(_bottom == 0 ? count - 1 : _bottom - 1);
            Triangle(_bottom == count - 1 ? 0 : _bottom + 1);
            Triangle(_top == 0 ? count - 1 : _top - 1);
            Triangle(_top == count - 1 ? 0 : _top + 1);
            return new(lower, minRadius, maxLength);

            void Triangle(int index)
            {
                if (index == _bottom || index == _top) return;
                var v = _projected[index] - origin;
                // Weighted support normals summing to zero eliminate the unknown
                // spine center. With three such normals, half the sum of absolute
                // projections equals the largest absolute projection.
                var x = p * q.Cross(v);
                var y = q * v.Cross(p);
                var z = -(x + y);
                var sum = x.Length() + y.Length() + z.Length();
                if (sum == 0) return;
                var need = Math.Abs(x.Dot(p - v) + y.Dot(q - v)) / sum;
                var projection = Math.Max(Math.Abs(x.X), Math.Max(Math.Abs(y.X), Math.Abs(z.X))) / sum;
                Constrain(need, projection);
            }

            void Constrain(double need, double projection)
            {
                if (need <= minRadius || maxLength == 0) return;
                // r + alpha * L >= need throughout the sector. Area is concave on
                // this line and increasing after the minimum radius is reached.
                var alpha = Math.Min(0.5, projection + halfWidth / 2);
                // If the peak of that parabola costs more than a feasible disk,
                // convexity in reciprocal radius excludes every smaller radius.
                var denominator = 2 - Math.PI * alpha;
                if (alpha < 1 / Math.PI && need * need > alpha * denominator * diskArea)
                {
                    maxLength = Math.Min(maxLength, LengthLimit(need / denominator, upper));
                }
                var end = Math.Min(maxLength, (need - minRadius) / alpha);
                var disk = Cost(0, need);
                var last = Cost(end, need - alpha * end);
                lower = Math.Max(lower, Math.Min(disk, last));
                if (last > upper && end == maxLength && disk < upper)
                {
                    // The chord is a lower bound too. Even a near-disk optimum
                    // can only afford a short spine before that chord exceeds U.
                    maxLength *= (upper - disk) / (last - disk);
                }
            }
        }

        private static double LengthLimit(double radius, double area) => radius == 0 ? 1 :
            Math.Clamp((area - Math.PI * radius * radius) / (2 * radius), 0, 1);

        private double RotationLoss(SectorBounds bounds, double halfWidth)
        {
            // A competitive spine rotated to the sector center can be made feasible by
            // inflating its radius by at most half its length times the angle change.
            var maxLength = Math.Min(bounds.MaxLength, LengthLimit(bounds.MinRadius, _bestArea + BoundPadding));
            var extra = maxLength * halfWidth / 2;
            return Cost(Math.Sqrt(maxLength * maxLength + Math.PI * _bestArea), extra);
        }

        private void AddSector(Sector sector, SectorBounds bounds, (double Lower, double Upper) center, double parentLower)
        {
            // A better incumbent at the center may have tightened the rotation bound.
            var loss = RotationLoss(bounds, sector.HalfWidth);
            var lower = Math.Max(bounds.Lower, center.Lower - loss);
            if (bounds.MinRadius > 0)
            {
                // The optimal direction area plus C * angle² / 2 is convex (see README).
                // Extrapolate each endpoint through the center to bound the opposite half.
                var curvature = 14 + 1 / bounds.MinRadius;
                var worstEnd = Math.Max(sector.FromUpper, sector.ToUpper);
                var drop = worstEnd - center.Lower + curvature * sector.HalfWidth * sector.HalfWidth;
                lower = Math.Max(lower, center.Lower - Math.Max(0, drop));
            }
            // A child's bound can never need to be weaker than the parent's.
            lower = Math.Max(parentLower, lower - BoundPadding);
            ObserveSector?.Invoke(_referenceAxis.Rotate(sector.Angle), sector.HalfWidth,
                Math.Min(lower, _bestArea) * _scale * _scale);
            if (lower < _bestArea)
            {
                _pending.Enqueue(sector with { CenterUpper = Math.Min(center.Upper, _diskArea) }, lower);
            }
        }

        private double Project(Vector2d axis)
        {
            var min = double.PositiveInfinity;
            var max = double.NegativeInfinity;
            for (var i = 0; i < _hull.Length; i++)
            {
                var p = _hull[i];
                var y = axis.Cross(p);
                _projected[i] = new(p.Dot(axis), y);
                if (y < min) (min, _bottom) = (y, i);
                if (y > max) (max, _top) = (y, i);
            }
            _midHeight = (min + max) / 2;
            return (max - min) / 2;
        }

        // Area minimized over height is convex in q = halfSpan / radius.
        // A zero phase tolerance requests a full solve at the reference or winning angle.
        private (double Lower, double Upper) FitDirection(Vector2d axis, double halfSpan,
            double phaseTolerance = 0, double rotationLoss = 0)
        {
            // Spend less effort when the angular uncertainty dominates. These tolerances
            // only control the work here. The queue always uses the computed lower bound.
            var relativeLoss = rotationLoss > 0 ? rotationLoss / _bestArea : 0;
            var radiusTolerance = Math.Max(0.025 * phaseTolerance, Math.Min(0.01, 0.01 * relativeLoss));
            var direction = new Direction(axis, halfSpan, Math.Max(1e-11, 0.02 * radiusTolerance));
            var lower = 0d;
            var upper = double.PositiveInfinity;

            bool Resolved(double tolerance) => phaseTolerance > 0 &&
                (lower - rotationLoss - BoundPadding >= _bestArea / (1 + phaseTolerance)
                    || upper <= lower * (1 + tolerance));

            var curvature = RadialCurvature * halfSpan * halfSpan;
            if (phaseTolerance > 0 && _bestRadius > 0)
            {
                var probeTolerance = _nearDisk ? Math.Max(radiusTolerance, Math.Min(0.01, 0.1 * relativeLoss)) : radiusTolerance;
                (lower, upper) = ProbeRadius(direction, probeTolerance, curvature);
                if (Resolved(probeTolerance)) return (lower, upper);
            }

            // 1 / phi = phi - 1. Each contraction reuses one interior sample.
            const double ratio = 0.61803398874989485;
            var low = FitRadius(direction, MinQ);
            var high = FitRadius(direction, MaxQ);
            var x = FitRadius(direction, high.Q - ratio * (high.Q - low.Q));
            var y = FitRadius(direction, low.Q + ratio * (high.Q - low.Q));
            upper = Math.Min(upper, Math.Min(Math.Min(low.Upper, high.Upper), Math.Min(x.Upper, y.Upper)));
            var discarded = double.PositiveInfinity;
            for (var step = 0; ; step++)
            {
                // Even if two inexact samples give the wrong ordering, the discarded
                // intervals still count toward the lower bound for this direction.
                var bound = Math.Min(discarded, BracketLower(low, x, y, high, curvature));
                lower = Math.Max(lower, bound - BoundPadding);
                if (step == 40 || Resolved(radiusTolerance)) return (lower, upper);

                if (x.Upper <= y.Upper)
                {
                    discarded = Math.Min(discarded, Extrapolate(y, x, high.Q, curvature));
                    high = y;
                    y = x;
                    x = FitRadius(direction, high.Q - ratio * (high.Q - low.Q));
                    upper = Math.Min(upper, x.Upper);
                }
                else
                {
                    discarded = Math.Min(discarded, Extrapolate(x, y, low.Q, curvature));
                    low = x;
                    x = y;
                    y = FitRadius(direction, low.Q + ratio * (high.Q - low.Q));
                    upper = Math.Min(upper, y.Upper);
                }
            }
        }

        private (double Lower, double Upper) ProbeRadius(in Direction direction, double tolerance, double curvature)
        {
            // Smooth minima have quadratic error in q. Near a disk the objective can
            // have a corner, so try a smaller step proportional to the tolerance.
            var step = Math.Max(1e-11, _nearDisk ? 0.35 * tolerance : 0.18 * Math.Sqrt(tolerance));
            var center = Math.Clamp(direction.HalfSpan / _bestRadius, MinQ + step, MaxQ - step);
            var a = FitRadius(direction, Math.Max(MinQ, center - step));
            var b = FitRadius(direction, center);
            var c = FitRadius(direction, Math.Min(MaxQ, center + step));
            var upper = Math.Min(b.Upper, Math.Min(a.Upper, c.Upper));

            // Pad outer-tail inputs against rounding amplification across (a.Q - MinQ) / step.
            const double tailPad = 1e-14;
            var aPadded = a with { Lower = a.Lower * (1 - tailPad), Upper = a.Upper * (1 + tailPad) };
            var bPadded = b with { Lower = b.Lower * (1 - tailPad), Upper = b.Upper * (1 + tailPad) };
            var cPadded = c with { Lower = c.Lower * (1 - tailPad), Upper = c.Upper * (1 + tailPad) };
            var leftTail = a.Q > MinQ
                ? Math.Max(Extrapolate(aPadded, bPadded, MinQ, curvature), Extrapolate(aPadded, cPadded, MinQ, curvature))
                : double.PositiveInfinity;
            var rightTail = c.Q < MaxQ
                ? Math.Max(ScaledLower(cPadded, new(MaxQ, 0, 0)),
                    Math.Max(Extrapolate(cPadded, bPadded, MaxQ, curvature), Extrapolate(cPadded, aPadded, MaxQ, curvature)))
                : double.PositiveInfinity;

            var left = Math.Max(Extrapolate(b, c, a.Q, curvature), ScaledLower(a, b));
            var right = Math.Max(Extrapolate(b, a, c.Q, curvature), ScaledLower(b, c));
            var bound = Math.Min(Math.Min(left, right), Math.Min(leftTail, rightTail));
            return (Math.Max(0, bound - BoundPadding), upper);
        }

        // A secant extended from b through a, plus strong-convexity curvature m = c * a² / q_max⁴,
        // bounds the entire interval between a and z from below. Minimize that parabola over [0, tauMax].
        private static double Extrapolate(Sample a, Sample b, double z, double curvature)
        {
            var delta = b.Q - a.Q;
            if (delta == 0) return a.Lower;
            var tauMax = (a.Q - z) / delta;
            var maxQ = Math.Max(a.Q, Math.Max(b.Q, z));
            var q2 = maxQ * maxQ;
            var k = (curvature / (q2 * q2)) * (delta * delta);
            var slope = Math.Max(0, b.Upper - a.Lower - 0.5 * k);
            var drop = k * tauMax <= slope
                ? tauMax * (slope - 0.5 * k * tauMax)
                : 0.5 * (slope * slope) / k;
            return a.Lower - drop;
        }

        private static double ScaledLower(Sample low, Sample high)
        {
            var ratio = low.Q / high.Q;
            return low.Lower * ratio * ratio;
        }

        private static double BracketLower(Sample low, Sample x, Sample y, Sample high, double curvature)
        {
            var left = Extrapolate(x, y, low.Q, curvature);
            var right = Extrapolate(y, x, high.Q, curvature);
            var middle = Math.Max(Extrapolate(x, low, y.Q, curvature), Extrapolate(y, high, x.Q, curvature));
            return Math.Max(ScaledLower(low, high), Math.Min(middle, Math.Min(left, right)));
        }

        private Sample FitRadius(in Direction direction, double q)
        {
            _radii++;
            var previousArea = _bestArea;
            var halfSpan = direction.HalfSpan;
            var radius = halfSpan / q;
            var extent = Math.Min(halfSpan, radius - halfSpan);
            var low = _midHeight - extent;
            var high = _midHeight + extent;
            var lower = 0d;
            var upper = double.PositiveInfinity;
            Tangent descending = default, ascending = default;
            var trial = (low + high) / 2;
            for (var step = 0; step < 48; step++)
            {
                _heights++;
                var height = trial;
                var left = double.PositiveInfinity;
                var right = double.NegativeInfinity;
                double leftReach = 0, rightReach = 0;
                Vector2d leftPoint = default, rightPoint = default;
                foreach (var p in _projected)
                {
                    var reach = HalfChord(radius, height - p.Y);
                    if (p.X + reach < left)
                    {
                        left = p.X + reach;
                        leftPoint = p;
                        leftReach = reach;
                    }
                    if (p.X - reach > right)
                    {
                        right = p.X - reach;
                        rightPoint = p;
                        rightReach = reach;
                    }
                }

                var length = Math.Max(0, right - left);
                var area = Cost(length, radius);
                upper = Math.Min(upper, area);
                if (area < _bestArea)
                {
                    _bestArea = area;
                    _bestRadius = radius;
                    _nearDisk = length <= 1e-5 * radius;
                    var axis = direction.Axis;
                    var center = axis * ((left + right) / 2) + axis.PerpCcw * height;
                    _start = center - axis * (length / 2);
                    _end = center + axis * (length / 2);
                }

                // This pair's gap is convex and symmetric about its midpoint height.
                // Its minimum on the bracket bounds the full set's minimum from below.
                var target = Math.Clamp((leftPoint.Y + rightPoint.Y) / 2, low, high);
                var gap = rightPoint.X - leftPoint.X - HalfChord(radius, target - leftPoint.Y)
                    - HalfChord(radius, target - rightPoint.Y);
                lower = Math.Max(lower, Cost(Math.Max(0, gap), radius));
                if (length == 0 || height == target || upper <= lower * (1 + direction.HeightTolerance)) break;

                // The active pair supplies a supporting line. A zero half-chord at
                // a cap join gives no finite slope, so fall back to bisection.
                var slope = leftReach > 0 && rightReach > 0
                    ? 2 * radius * ((height - leftPoint.Y) / leftReach + (height - rightPoint.Y) / rightReach)
                    : 0;
                if (height < target)
                {
                    low = height;
                    descending = new(area, slope);
                }
                else
                {
                    high = height;
                    ascending = new(area, slope);
                }

                trial = (low + high) / 2;
                if (!(descending.Slope < 0 && ascending.Slope > 0)) continue;
                var hit = low + (descending.Area - ascending.Area + ascending.Slope * (high - low))
                    / (ascending.Slope - descending.Slope);
                if (!(hit > low && hit < high)) continue;

                // Either side of the crossing is bounded by its own supporting line.
                trial = hit;
                var support = Math.Min(descending.Area + descending.Slope * (hit - low),
                    ascending.Area + ascending.Slope * (hit - high));
                lower = Math.Max(lower, support - 1e-14 * upper);
                if (upper <= lower * (1 + direction.HeightTolerance)) break;
            }
            if (_bestArea < previousArea) ConsiderRounded(Restore(_start), Restore(_end));
            return new(q, Math.Min(lower, upper), upper);
        }

        private static double HalfChord(double radius, double offset)
        {
            var distance = Math.Abs(offset);
            return Math.Sqrt(Math.Max(0, (radius - distance) * (radius + distance)));
        }
    }
}
