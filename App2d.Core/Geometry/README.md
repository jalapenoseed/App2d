# Core geometry

## Pick a geometry value

| Family | Available types |
| --- | --- |
| [Filled shapes](Shapes/) | `Circle2D`, `Ellipse2D`, `Capsule2`, `AxisAlignedRectangle2D`, `Rectangle2D`, `RoundedRectangle2D`, `Triangle2D`, `ConvexPolygon2D`, `SimplePolygon2D`, `HalfSpace2D`, `CompositeShape2D` |
| [Curves](Curves/) | `LineSegmentCurve2D`, `PolylineCurve2D`, `RoundedPolylineCurve2D`, `Arc2D`, `QuadraticBezier2D`, `CubicBezier2D`, `BSpline2D`, `NormalOffsetCurve2D` |
| [Primitives](Primitives/) | Lines and rays for queries, generic segments and triangles for endpoints and vertices, `Rect2f` and `Rect2<,>` for bounds, plus `Size2D` and frames |
| [Meshes](Meshes/) | `TriangleMesh2D` for indexed triangles and boundary edges, `IndexedMesh3D` and `Triangle3D` for solids |

A filled rectangle is a `Shape2D` (`FiniteShape2D` / `ConvexShape2D`) with area and containment. Its bounding box is a `Rect2f`. A segment you want to evaluate or animate along a path is a `LineSegmentCurve2D`. A segment returned as a mesh edge just carries its endpoints. A `Collider2D` places a shape in a collision world with a `Similarity2D` pose and caches its bounds. [Collider2D](../Collision/Collider2D.cs)

## Pick an operation

| Task | Entry point |
| --- | --- |
| Construct or edit a value | Use `Circle2D.Create(...)` (or `CreateUnbounded(...)` on `Rect2f`, `Rect2<,>`, `Interval<T>`). Raw constructors are unchecked for deserialization; call `.Validated()` to check an edited or deserialized value. [GeometryValidation2D](GeometryValidation2D.cs) · [Construction and conversions](Construction/) |
| Interpolate values | `Ellipse2D`, `SimplePolygon2D`, `LineSegmentCurve2D` and `QuadraticBezier2D` implement `Lerp`. The ellipse and the two curves also expose individual `Channels`. |
| Sample a path | `curve.Evaluate(t)` gives a point. `Curve2D.Tangent`, `Normal` and `ToPolyline` supply a local frame or a sampled path. [Curve2D](Curves/Curve2D.cs) |
| Measure a shape or bounds | `geometry.GetBoundingRect()`, `geometry.GetBoundingCircle()`, `shape.Area`, `shape.Diameter`, and `ShapeMassProperties2D`. [Measurements](Measurements/) · [Bounds](Bounds/) |
| Fit a capsule to points or a triangle mesh | `CapsuleFit2D.MinimumArea(mesh.Vertices).ToCapsule(minimumRadius: 0.01f)`. [Preprocessing, accuracy and the math](Bounds/README.md) |
| Test points or shapes | `shape.ContainsPoint(point)`, `geometry.Distance(point)`, `shape.SignedDistance(point)`, `shape.Distance(other)`, `shape.SignedDistance(other)` and `Intersection2D`. [Containment](Containment/) · [Distance](Distance/) · [Intersection](Intersection/) |
| Transform geometry | With `App2d.Core.Geometry.Transforms` in scope, use `geometry.Scale(amount)`, `geometry.Scale(amount, centerOfScaling)`, `geometry.Rotate(angleRadians, centerOfRotation)`, `geometry.Translate(offset)`, or `geometry.Transform(pose)` on any shape or curve. Lines, rays, bounds and triangle meshes support the same operations. [Transforms](Transforms/) |
| Get triangles or an outline | `shape.Triangles(scratch)` and `shape.OutlineSegments(scratch)` supply local geometry. Iterate composite parts individually and supply finite clip bounds for a half-space. [Tessellation](Meshes/Tessellation/) |
| Draw | In an active frame, call `renderer.Draw(shape, material, localToWorld)` with a `RenderMaterial2D` (or `RenderMaterial2D.FromColors(...)` for debug overlays), or `renderer.Draw(shape, localToWorld, shader)` with an `IShader2D`. For a curve, stroke the points from `Curve2D.ToPolyline` at the desired width. [Shape drawing](../Rendering/Renderer2D.Shapes.cs) |

Scaling fixes the supplied center, or the origin when omitted. A negative amount also turns the geometry 180°. Zero is rejected because it collapses geometry to a point. Scaling and translating an `AxisAlignedRectangle2D` return that concrete type. A similarity that tilts its axes returns a `Rectangle2D` with the actual transformed corners. A `Rect2f` or generic `Rect2` holds bounds, so its transform returns the enclosing axis-aligned box. 2D float segments and vertex triples also support the three operations.

Shapes form a closed hierarchy (`Shape2D` → `FiniteShape2D` → `ConvexShape2D`) so capability switches are verified exhaustively by the compiler, while `GeometryKind` provides the JSON discriminator tag.

### Choose a raycast

| What you have | What to call |
| --- | --- |
| A shape or curve and an optional affine transform | `GeometryRaycast2D.TryIntersect` dispatches to the shape or curve algorithm. Direct curve hits support arcs and polynomial spans. [Geometry raycasts](Intersection/Raycast/GeometryRaycast2D.cs) |
| One similarity-posed shape or collider | `ShapeRaycast2D.TryIntersect` (or `collider.TryRaycast`) checks bounds and casts in local space. [Shape raycast](Intersection/Raycast/ShapeRaycast2D.cs) |
| A collection of colliders | `colliders.Raycast` returns the nearest hit. `colliders.RaycastAll` fills a caller-supplied buffer, nearest first. [Collection queries](../Collision/Queries/RaycastQueries2D.cs) |
| A physics world | `world.Raycast` and `world.RaycastAll` select eligible bodies by layer, sensor status and an optional predicate, then use the same collection queries. [Physics queries](../Physics/Queries/PhysicsRaycastQueries2D.cs) |
