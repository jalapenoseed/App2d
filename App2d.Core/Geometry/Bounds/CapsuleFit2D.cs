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
/// <param name="DirectionsTested">Direction evaluations, including width rejections and full solves at a winning angle.</param>
public readonly record struct CapsuleFit2D(
    Vector2f Start, Vector2f End, float Radius, double LowerAreaEstimate, int DirectionsTested)
{
    private const double DefaultTolerance = 0.001;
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
    /// <param name="relativeTolerance">Global selection tolerance in (0, 1). The default is 0.1%.</param>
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

    private static CapsuleFit2D Fit(Vector2f[] points, double relativeTolerance, int maxDirections, double? refinementTolerance)
    {
        Ensure.ThrowIfTooShort<Vector2f>(points, 1);
        Ensure.InRange(relativeTolerance, 0d, 1d, bounds: RangeBounds.Open);
        var localTolerance = Ensure.InRange(refinementTolerance ?? relativeTolerance, 0d, 1d,
            nameof(refinementTolerance), bounds: RangeBounds.Open);
        Ensure.Positive(maxDirections);
        foreach (var point in points)
        {
            Ensure.Finite(point, nameof(points));
        }

        var hull = PolygonGeometry2D.ConvexHullOfFinitePoints(points);
        if (hull.Length <= 2)
        {
            return Enclose(points, hull[0], hull[^1], 0, 0);
        }

        var search = new Search(hull);
        return search.Run(points, SearchTolerance(relativeTolerance),
            SearchTolerance(Math.Min(relativeTolerance, localTolerance)), maxDirections);
    }

    // A float radius rounded up by one step can affect the quadratic area term
    // twice as much. Allow for it without spending more than 1% of the target gap.
    private static double SearchTolerance(double tolerance) =>
        tolerance - Math.Min(0.01 * tolerance, 2 * Realf.MachineEpsilon);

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

        private readonly record struct Sector(double From, double To)
        {
            public double Angle => (From + To) / 2;
            public double HalfWidth => (To - From) / 2;
            public bool Contains(double angle) => From <= angle && angle <= To;
        }
        private readonly record struct Direction(Vector2d Axis, double HalfSpan, double HeightTolerance);
        private readonly record struct Sample(double Q, double Lower, double Upper);
        private readonly record struct Tangent(double Area, double Slope);

        private readonly Vector2d _origin;
        private readonly double _scale;
        private readonly Vector2d _referenceAxis;
        private readonly double _separation;
        private readonly double _diskArea;
        private readonly Vector2d[] _hull;
        private readonly Vector2d[] _projected;
        private PriorityQueue<Sector, double> _pending = new();
        private int _directions;
        private long _radii;
        private long _heights;
        private double _bestAngle;
        private double _midHeight;
        private double _bestArea;
        private double _bestRadius;
        private bool _nearDisk;
        private Vector2d _start;
        private Vector2d _end;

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
            var pair = size.X >= size.Y ? east.ToVector2d() - west.ToVector2d() : north.ToVector2d() - south.ToVector2d();
            var distance = pair.Length();
            _referenceAxis = pair / distance;
            _separation = distance / _scale;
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
        }

        public CapsuleFit2D Run(ReadOnlySpan<Vector2f> points, double selectionTolerance, double localTolerance, int maxDirections)
        {
            // For separation d, d |sin(angle)| <= 2r and area >= pi d r / 2.
            _directions = 1;
            var halfSpan = Project(_referenceAxis);
            var lower = FitDirection(_referenceAxis, halfSpan);
            var limit = Math.Asin(Math.Min(1, 4 * _bestArea / (Math.PI * _separation * _separation) + 1e-13));
            AddSector(new(-limit, limit), halfSpan, lower);

            Subdivide(selectionTolerance, maxDirections, selecting: true);
            var outside = KeepWinningSector();
            var canRefine = _bestArea <= (1 + selectionTolerance) * outside;
            var initial = RoundedSpine();
            if (canRefine) RefineBestDirection(maxDirections);

            var selection = new CapsuleFitWork2D(_directions, _radii, _heights);
            var selectedAngle = _bestAngle;
            var selected = RoundedSpine();
            if (canRefine) Subdivide(localTolerance, maxDirections, selecting: false);
            var refined = RoundedSpine();
            if (_bestAngle != selectedAngle) RefineBestDirection(maxDirections);

            var inside = _pending.TryPeek(out _, out var least) ? Math.Min(_bestArea, least) : _bestArea;
            var areaScale = _scale * _scale;
            var fit = StoreFit(points, Math.Min(inside, outside) * areaScale, [refined, selected, initial]);
            return fit with
            {
                InsideLowerAreaEstimate = inside * areaScale,
                OutsideLowerAreaEstimate = outside * areaScale,
                SelectionWork = selection,
                RefinementWork = new(_directions - selection.DirectionsTested,
                    _radii - selection.RadiusEvaluations, _heights - selection.HeightEvaluations)
            };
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
                Visit(new(next.From, next.Angle), bound, tolerance);
                Visit(new(next.Angle, next.To), bound, tolerance);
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

        private Segment<Vector2f, float> RoundedSpine() => new(Restore(_start), Restore(_end));

        private CapsuleFit2D StoreFit(ReadOnlySpan<Vector2f> points, double lowerArea,
            ReadOnlySpan<Segment<Vector2f, float>> earlier)
        {
            // A better continuous solution can round to a larger capsule. Compare
            // the distinct spines from before and after the full solves.
            var last = RoundedSpine();
            var fit = Enclose(points, last.Start, last.End, lowerArea, _directions);
            foreach (var spine in earlier)
            {
                if (spine == last) continue;
                last = spine;
                var candidate = Enclose(points, spine.Start, spine.End, lowerArea, _directions);
                if (candidate.Area < fit.Area) fit = candidate;
            }
            // Float rounding can erase a short spine's entire radius saving.
            if (fit.Area > _diskArea * _scale * _scale)
            {
                var center = _origin.ToVector2f();
                var disk = Enclose(points, center, center, fit.LowerAreaEstimate, _directions);
                if (disk.Area <= fit.Area && float.IsFinite(disk.Radius)) return disk;
            }
            if (float.IsFinite(fit.Radius)) return fit;

            // At the limits of float range the optimal radius itself can overflow.
            // An axis-aligned spine spanning the box still has a representable radius.
            var bounds = Rect2f.FromPoints(points);
            return Enclose(points, bounds.CenterLeft, bounds.CenterRight, fit.LowerAreaEstimate, _directions);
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
            if (MinimumCost(halfSpan, sector.HalfWidth) >= _bestArea) return;
            var previousArea = _bestArea;
            var lower = FitDirection(axis, halfSpan, tolerance, RotationLoss(halfSpan, sector.HalfWidth));
            if (_bestArea < previousArea) _bestAngle = sector.Angle;
            AddSector(sector, halfSpan, lower, parentLower);
        }

        private double MinimumCost(double halfSpan, double halfWidth)
        {
            var radius = Math.Max(0, halfSpan - halfWidth / 2);
            return Cost(Math.Max(0, _separation - 2 * radius), radius);
        }

        private double RotationLoss(double halfSpan, double halfWidth)
        {
            // A competitive spine rotated to the sector center can be made feasible by
            // inflating its radius by at most half its length times the angle change.
            var minRadius = Math.Max(0, halfSpan - halfWidth / 2);
            var maxLength = minRadius == 0 ? 1 :
                Math.Clamp((_bestArea - Math.PI * minRadius * minRadius) / (2 * minRadius), 0, 1);
            var extra = maxLength * halfWidth / 2;
            return Cost(Math.Sqrt(maxLength * maxLength + Math.PI * _bestArea), extra);
        }

        private void AddSector(Sector sector, double halfSpan, double centerLower, double parentLower = 0)
        {
            // A better incumbent at the center may have tightened the rotation bound.
            var loss = RotationLoss(halfSpan, sector.HalfWidth);
            var lower = Math.Max(MinimumCost(halfSpan, sector.HalfWidth), centerLower - loss);
            // A child's bound can never need to be weaker than the parent's.
            lower = Math.Max(parentLower, lower - BoundPadding);
            if (lower < _bestArea)
            {
                _pending.Enqueue(sector, lower);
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
                min = Math.Min(min, y);
                max = Math.Max(max, y);
            }
            _midHeight = (min + max) / 2;
            return (max - min) / 2;
        }

        // Area minimized over height is convex in q = halfSpan / radius.
        // A zero phase tolerance requests a full solve at the reference or winning angle.
        private double FitDirection(Vector2d axis, double halfSpan, double phaseTolerance = 0, double rotationLoss = 0)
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

            if (phaseTolerance > 0 && _bestRadius > 0)
            {
                var probeTolerance = _nearDisk ? Math.Max(radiusTolerance, Math.Min(0.01, 0.1 * relativeLoss)) : radiusTolerance;
                (lower, upper) = ProbeRadius(direction, probeTolerance);
                if (Resolved(probeTolerance)) return lower;
            }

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
                var bound = Math.Min(discarded, BracketLower(low, x, y, high));
                lower = Math.Max(lower, bound - BoundPadding);
                if (step == 40 || Resolved(radiusTolerance)) return lower;

                if (x.Upper <= y.Upper)
                {
                    discarded = Math.Min(discarded, Extrapolate(y, x, high.Q));
                    high = y;
                    y = x;
                    x = FitRadius(direction, high.Q - ratio * (high.Q - low.Q));
                    upper = Math.Min(upper, x.Upper);
                }
                else
                {
                    discarded = Math.Min(discarded, Extrapolate(x, y, low.Q));
                    low = x;
                    x = y;
                    y = FitRadius(direction, low.Q + ratio * (high.Q - low.Q));
                    upper = Math.Min(upper, y.Upper);
                }
            }
        }

        private (double Lower, double Upper) ProbeRadius(in Direction direction, double tolerance)
        {
            // Smooth minima have quadratic error in q. Near a disk the objective can
            // have a corner, so try a smaller step proportional to the tolerance.
            var step = Math.Max(1e-11, _nearDisk ? 0.35 * tolerance : 0.18 * Math.Sqrt(tolerance));
            var center = Math.Clamp(direction.HalfSpan / _bestRadius, MinQ + step, MaxQ - step);
            var a = FitRadius(direction, Math.Max(MinQ, center - step));
            var b = FitRadius(direction, center);
            var c = FitRadius(direction, Math.Min(MaxQ, center + step));
            var upper = Math.Min(b.Upper, Math.Min(a.Upper, c.Upper));

            // Convexity excludes each tail only if the outer sample is provably
            // worse than the center or already sits on the domain boundary.
            if ((a.Q > MinQ && a.Lower < b.Upper * (1 + BoundPadding))
                || (c.Q < MaxQ && c.Lower < b.Upper * (1 + BoundPadding)))
            {
                return (0, upper);
            }

            var left = Math.Max(Extrapolate(b, c, a.Q), ScaledLower(a, b));
            var right = Math.Max(Extrapolate(b, a, c.Q), ScaledLower(b, c));
            return (Math.Max(0, Math.Min(left, right) - BoundPadding), upper);
        }

        // A secant extended from b through a bounds the interval from a to z below.
        // Use the worst slope allowed by the samples' area intervals, in either direction.
        private static double Extrapolate(Sample a, Sample b, double z) =>
            a.Lower - Math.Max(0, b.Upper - a.Lower) * ((a.Q - z) / (b.Q - a.Q));

        private static double ScaledLower(Sample low, Sample high)
        {
            var ratio = low.Q / high.Q;
            return low.Lower * ratio * ratio;
        }

        private static double BracketLower(Sample low, Sample x, Sample y, Sample high)
        {
            var left = Extrapolate(x, y, low.Q);
            var right = Extrapolate(y, x, high.Q);
            var middle = Math.Max(Extrapolate(x, low, y.Q), Extrapolate(y, high, x.Q));
            return Math.Max(ScaledLower(low, high), Math.Min(middle, Math.Min(left, right)));
        }

        private Sample FitRadius(in Direction direction, double q)
        {
            _radii++;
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
            return new(q, Math.Min(lower, upper), upper);
        }

        private static double HalfChord(double radius, double offset)
        {
            var distance = Math.Abs(offset);
            return Math.Sqrt(Math.Max(0, (radius - distance) * (radius + distance)));
        }
    }
}
