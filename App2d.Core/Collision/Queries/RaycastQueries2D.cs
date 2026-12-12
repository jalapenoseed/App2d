using App2d.Core.Geometry.Primitives;
using App2d.Core.Validation;

namespace App2d.Core.Collision.Queries;

public static class RaycastQueries2D
{
    public static bool Raycast(
        this IEnumerable<Collider2D> colliders,
        Ray2D ray,
        float maxDistance,
        out RaycastHit2D<Collider2D> hit,
        RayQueryFilter2D<Collider2D>? filter = null) =>
        Raycast(colliders, ray, maxDistance, out hit, filter, SelectCollider);

    internal static bool Raycast<T, TState>(IEnumerable<T> items, Ray2D ray, float maxDistance,
        out RaycastHit2D<T> hit, TState state, Func<T, TState, Collider2D?> select) where T : class
    {
        Ensure.NotNull(items);
        ray.Validate();
        Ensure.NonNegative(maxDistance, allowInfinity: true);

        var found = false;
        var nearestDistance = maxDistance;
        hit = default;
        foreach (var item in items)
        {
            if (select(item, state) is not { } collider ||
                !collider.TryRaycast(ray, nearestDistance, out var geometry))
            {
                continue;
            }

            found = true;
            nearestDistance = geometry.Distance;
            hit = new(item, geometry);
        }

        return found;
    }

    public static int RaycastAll(
        this IEnumerable<Collider2D> colliders,
        Ray2D ray,
        float maxDistance,
        Span<RaycastHit2D<Collider2D>> hits,
        RayQueryFilter2D<Collider2D>? filter = null) =>
        RaycastAll(colliders, ray, maxDistance, hits, filter, SelectCollider);

    internal static int RaycastAll<T, TState>(IEnumerable<T> items, Ray2D ray, float maxDistance,
        Span<RaycastHit2D<T>> hits, TState state, Func<T, TState, Collider2D?> select) where T : class
    {
        Ensure.NotNull(items);
        ray.Validate();
        Ensure.NonNegative(maxDistance, allowInfinity: true);
        if (hits.IsEmpty)
        {
            return 0;
        }

        var hitCount = 0;
        foreach (var item in items)
        {
            if (select(item, state) is not { } collider ||
                !collider.TryRaycast(ray, maxDistance, out var geometry))
            {
                continue;
            }

            InsertSorted(hits, ref hitCount, new(item, geometry));
        }

        return hitCount;
    }

    private static Collider2D? SelectCollider(Collider2D collider, RayQueryFilter2D<Collider2D>? filter) =>
        filter is null || filter(collider) ? Ensure.RequireNotNull(collider) : null;

    internal static void InsertSorted<T>(
        Span<RaycastHit2D<T>> hits,
        ref int hitCount,
        RaycastHit2D<T> candidate)
        where T : class
    {
        if (hitCount == hits.Length && candidate.Distance >= hits[^1].Distance)
        {
            return;
        }

        if (hitCount < hits.Length)
        {
            hitCount++;
        }

        var insertionIndex = hitCount - 1;
        while (insertionIndex > 0 && candidate.Distance < hits[insertionIndex - 1].Distance)
        {
            hits[insertionIndex] = hits[insertionIndex - 1];
            insertionIndex--;
        }
        hits[insertionIndex] = candidate;
    }
}
