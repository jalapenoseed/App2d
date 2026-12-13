# Minimum-area enclosing capsules

[CapsuleFit2D](CapsuleFit2D.cs) fits a single [Capsule2](../Shapes/Capsule2.cs) to a nonempty collection of finite 2D points. Use it when building collision geometry. Fit once in mesh-local coordinates and reuse the result as the object moves.

~~~csharp
using App2d.Core.Geometry.Bounds;
using App2d.Core.Geometry.Shapes;

var fit = CapsuleFit2D.MinimumArea(mesh.Vertices);
Capsule2 collider = fit.ToCapsule(minimumRadius: 0.01f);
~~~

The input can be a `ReadOnlySpan<Vector2f>` or an `IEnumerable<Vector2f>`. Order, duplicate vertices, triangle winding and interior points do not affect the geometric problem. A capsule is convex, so containing a triangle's three vertices covers the entire triangle. A single capsule also fills in concavities and gaps between disconnected components.

## Collision thickness and accuracy

`Start` and `End` are the spine endpoints. Equal endpoints give a disk. A point or a collinear set has an optimal radius of zero, but `Capsule2` requires a positive radius.

| Conversion | Behavior |
| --- | --- |
| `fit.ToCapsule()` | Uses the fitted radius. Throws if it is zero. |
| `fit.ToCapsule(minimumRadius: 0.01f)` | Widens thinner fits to the given radius, keeping the spine unchanged. |
| `fit.ToCapsule(minimumRadius: 0.01f, throwIfBelowMinimum: true)` | Rejects thinner fits with `ArgumentOutOfRangeException`. A radius equal to the minimum passes. |

Choose the floor in local units. The example value is a radius, so it implies a minimum full width of 0.02. Conversion leaves the fit and its area unchanged. The minimum applies **after** optimization, so widening can give a different area from solving a radius-constrained optimization.

~~~csharp
var fit = CapsuleFit2D.MinimumArea(points, relativeTolerance: 0.001, maxDirections: 25_001);
~~~

These defaults target a 0.1% relative area gap over all orientations. Both phases share `maxDirections`. The reference direction costs one evaluation, a split costs two, and repeating a full solve at a winning angle costs one. If the budget runs out, the solver still returns a containing fit and reports the remaining gaps.

For extra precision near one promising direction, set a tighter `refinementTolerance`.

~~~csharp
var fit = CapsuleFit2D.MinimumArea(points, relativeTolerance: 1e-3, refinementTolerance: 1e-7);
bool meetsLocalTarget = fit.InsideGap <= 1e-7;
bool meetsGlobalTarget = fit.RelativeGap <= 1e-3;
~~~

The example allows other sectors to remain competitive at the finer scale. To target $10^{-7}$ globally, set `relativeTolerance` to `1e-7` and allow enough directions. Omitting `refinementTolerance` uses the global target in both phases. A looser local setting cannot weaken the global target.

`Area` measures the stored spine and radius in double precision before any optional widening. `LowerAreaEstimate` estimates a lower bound on the continuous optimum. A target of $10^{-7}$ concerns relative area. It cannot guarantee correctly rounded float endpoints. The solver reserves up to 1% of each tolerance for radius rounding, capped at twice the gap between 1 and the next float. Endpoint rounding can still increase the gap, especially far from the origin. Check `RelativeGap` on the returned fit. These are numerical estimates with ordinary doubles and finite iteration limits.

**Containment is checked independently of the search tolerance.** After storing the endpoints as floats, the fitter recomputes the maximum squared distance of every original point using the same operation as `Capsule2.ContainsPoint`. If necessary, it rounds the radius up by one float increment. If refinement changes the spine, the fitter compares the rounded candidates from both phases and keeps the smaller enclosure.

## Geometry of the fit

Let $L$ be the spine length, excluding both round ends, and let $r$ be the radius. The area and full length are

$$
F=2Lr+\pi r^2,\qquad \text{full length}=L+2r.
$$

Minimizing only the radius gives a narrow strip with caps. A slightly wider strip can let the corners slide into the caps, shortening the spine enough to reduce area. At a smooth interior optimum with direction fixed, differentiating the area gives

$$
-\frac{dr}{dL}=\frac{r}{L+\pi r}.
$$

For example, the corners $(\pm 2,\pm 1)$ require $r(L)=\sqrt{1+(2-L/2)^2}$ for a horizontal spine with $0\le L\le4$. The thinnest fit has $L=4$, $r=1$ and area $11.14159$. The minimum-area fit has $L\approx3.33041$, $r\approx1.05456$ and area $10.51793$.

### 1. Find both endpoints in one pass

Align the coordinate system with a trial direction. A horizontal spine at height $t$ covers point $(x_i,y_i)$ precisely when the spine intersects the closed disk of radius $r$ about that point. The allowable heights satisfy

$$
\max_i y_i-r\le t\le\min_i y_i+r.
$$

At such a height the disk cuts the line in an interval with half-length $s_i$.

$$
s_i=\sqrt{r^2-(t-y_i)^2},\qquad I_i=[x_i-s_i,x_i+s_i].
$$

The spine must reach every interval. Its left endpoint can be at most $A=\min_i(x_i+s_i)$, and its right endpoint must be at least $B=\max_i(x_i-s_i)$. These two inequalities also suffice, so

$$
\boxed{L(r,t)=\max(0,B-A)}.
$$

When $B>A$, use $A$ and $B$ as endpoints. Otherwise all the intervals overlap and the midpoint of $[B,A]$ gives a disk center. This handles straight sides, caps and their joins without assigning points to regions.

### 2. Bracket the height with supporting lines

For a fixed radius each $-s_i$ is convex in $t$. The length is the maximum of zero and all pair gaps $x_i-x_j-s_i-s_j$, hence convex. The two extrema in step 1 identify an active pair in one pass. Each pair gap is symmetric about $(y_i+y_j)/2$ and minimized there. Clamp that midpoint to the current bracket.

If the active gap is positive, keep the side of the height bracket toward that midpoint. On the discarded side this pair alone prevents a better result. At ties any active pair works. The pair's minimum gap on the bracket gives a lower bound on the full problem, while the actual segment found at the trial height gives an upper bound. A zero-length solution already minimizes length for this radius.

When both active half-chords are positive, the active pair also gives a supporting line for the area. Its slope at height $t$ is

$$
m=2r\left(\frac{t-y_i}{s_i}+\frac{t-y_j}{s_j}\right).
$$

Keep the descending line at the low end of the bracket and the ascending line at the high end. Their intersection minimizes the maximum of these two lines, so it gives both a lower estimate and a useful next trial height. Use bisection until both slopes are available, at a zero half-chord, or if the crossing falls outside the open bracket.

### 3. Search reciprocal radius

Set $q=1/r$, $b=t/r$, $z_i=qy_i-b$ and $w_i=\sqrt{1-z_i^2}$. In these coordinates the area after eliminating the endpoints is

$$
G(q,b)=\frac{\pi+2\max\left(0,\max_{i,j}\{q(x_i-x_j)-w_i-w_j\}\right)}{q^2}.
$$

Its domain $q>0$, $|z_i|\le1$ is convex. The objective is jointly convex too, as shown below. Minimizing over $b$ therefore gives a convex function of $q$. Golden-section search can cross changes in which vertices touch the capsule without locating the transitions.

The implementation rescales $q$ to $Q=a/r$, where $a$ is the transverse half-span at this angle. Let $D$ be the point set's diameter. A spine through the midpoint of the strip has length at most $D$ and radius $a$. Any feasible capsule satisfies $D\le L+2r$, hence

$$
\frac{\pi}{2}Dr \le F \le 2Da+\pi a^2
$$

at an optimum. Using $a\le D/2$ gives $a\le r^*\le(1+4/\pi)a$. The fixed bracket $0.4\le Q\le1$ covers this range.

Convexity also lets the search keep a lower estimate for every discarded interval. For samples $x<y$ with lower and upper area estimates $\ell$ and $u$, the secant inequality on the right gives

$$
f(z)\ge \ell(y)+\frac{z-y}{y-x}\big(\ell(y)-u(x)\big),\qquad z\ge y.
$$

The left side is symmetric. For a retained bracket $[l,h]$ a lower bound is $\ell(l)(l/h)^2$. Keeping a feasible spine and growing its radius to the radius at $l$ increases the area by at most $(h/l)^2$.

#### Try three radii first

Nearby angles often need similar radii. Center three samples $a<b<c$ in scaled reciprocal radius around the current best radius, shifting them to stay in $[0.4,1]$. If $\ell(a)\ge u(b)$, convexity excludes an improvement to the left of $a$. The same test at $c$ handles the right tail. A sample on the domain boundary leaves no tail on that side.

With both tails accounted for, extend the secant through $b,c$ to bound $[a,b]$ and the secant through $a,b$ to bound $[b,c]$. Combine each estimate with the scaling bound above. The smaller of the two lower bounds covers the whole domain. The trial spacing scales with the square root of the inner tolerance for a smooth minimum. Near a disk the objective can have a corner, so the spacing scales linearly with tolerance. This choice only affects how often the shortcut succeeds.

If the probe is inconclusive, use the full golden-section bracket. Its four samples divide the bracket into three subintervals. Bound each with the available secants and take the minimum over all three and all discarded intervals. Keeping the discarded bounds protects against two inexact samples appearing in the wrong order.

#### Why the area is convex in these coordinates

Consider one active pair with $D_{ij}=x_i-x_j$ and branch $H=(\pi+2qD_{ij}-2w_i-2w_j)/q^2$. Along any straight path in $(q,b)$ let $d=q'$ and $e_k=z_k'$. These are constants. In the interior, $w_k'=-z_ke_k/w_k$ and $w_k''=-e_k^2/w_k^3$. Differentiating twice and completing squares gives

$$
\begin{aligned}
q^4 H''={}&2\sum_{k=i,j}\frac{(q e_k-2d z_k w_k^2)^2}{w_k^3}\\
&+d^2\left[6\pi+4qD_{ij}-\sum_{k=i,j}(12w_k+8z_k^2w_k)\right].
\end{aligned}
$$

The disk branch $\pi/q^2$ is always available, so an active pair satisfies $qD_{ij}\ge w_i+w_j$. The bracket is bounded below by

$$
6\pi-8\sum_{k=i,j}(2w_k-w_k^3)
\ \ge\ 6\pi-\frac{64}{3}\sqrt{\frac23}>0.
$$

The last step maximizes $2w-w^3$ on $[0,1]$. When $d=0$ and the path changes $b$, the squared terms are positive. Each active pair thus has positive definite Hessian, including when tied with the disk. By continuity it stays convex in a neighborhood. Inactive branches stay below the maximum in a sufficiently small neighborhood. Taking the maximum of the remaining convex branches, including the disk, proves local convexity. Restriction to straight lines gives global convexity, and continuity extends it to the boundary where a half-chord vanishes.

### 4. Search the orientations

Rotation can have several minima. The fitter scales the bounding box diagonal to one and picks a pair of points separated by distance $d$ across its longer coordinate range. If $\theta$ is the angle from that pair, measured modulo $\pi$, its transverse projection requires $d |\sin\theta|\le2r$. Together with $F\ge\pi dr/2$ this restricts any improvement over the current area $U$ to

$$
|\sin\theta|\le\frac{4U}{\pi d^2}.
$$

The fitter splits the angular interval with the lowest remaining bound first. Let $\delta$ be a sector's half-angle in radians and $a_c$ the transverse half-span at its center. The projection of any point difference changes by at most $\delta$, so the radius throughout the sector satisfies $r\ge r_0=\max(0,a_c-\delta/2)$. This gives a lower bound $F\ge F(\max(0,d-2r_0),r_0)$. The expression is increasing in $r_0$.

Every competitive spine has length at most one. For $r_0>0$ its length is also at most $(U-\pi r_0^2)/(2r_0)$. Call the tighter limit $M$. Rotating the spine to the sector center moves any point on it at most $L\sin(\delta/2)\le M\delta/2$. Inflating the radius by $e=M\delta/2$ restores containment. Since $(L+\pi r)^2=L^2+\pi F$, the area increase is at most

$$
2e\sqrt{M^2+\pi U}+\pi e^2.
$$

Subtracting this from the center direction's lower estimate gives a second sector bound. Each child also inherits its parent's lower bound. The largest of these bounds determines the sector's priority. A sector that cannot improve the incumbent can be discarded.

#### Stop inner work early

Let $D$ be the rotation penalty above, $L_c,H_c$ the current area bounds at the center angle and $\varepsilon$ the active phase tolerance. The radius search can stop as soon as either condition holds.

$$
L_c-D\ge\frac{U}{1+\varepsilon}
\qquad\text{or}\qquad
H_c\le (1+\eta)L_c.
$$

The first test clears the sector for this phase. Its bound remains available for reporting and tighter local work. The second only resolves the center direction to its inner tolerance $\eta$. The sector can still need subdivision. The fitter normally uses 2.5% of the phase tolerance for $\eta$ and allows more when angular uncertainty dominates. The height search targets 2% of the radius tolerance with a numerical floor of $10^{-11}$. The queue uses the actual lower estimates throughout.

### 5. Separate selection from refinement

Let $U$ be the best feasible area so far. During selection the queue always splits the sector with the lowest bound. A good sample alone cannot eliminate competing directions. Once the other sectors meet the selection target, the fitter keeps the interval containing the best sampled angle. If the angle lies on a split, it keeps both adjacent intervals. This region stays fixed during refinement. If selection runs out of work budget, the region is provisional.

Let $B_\text{in}$ and $B_\text{out}$ be the lowest bounds inside and outside this region. The fitter preserves the outside bound when it switches to local work.

The reference direction gets a full radius solve. If budget remains after the outside bound meets its target, the fitter also runs a full solve at the selected angle and again if local refinement changes that angle. It skips repeats of the reference direction. Each full solve can improve the feasible area while leaving the bounds on unsampled angles intact. The fitter compares the rounded spines before and after these solves.

| Check | Required bound |
| --- | --- |
| Switch to local refinement | $B_\text{out}\ge U/(1+\varepsilon_\text{selection})$ |
| Finish local refinement | $B_\text{in}\ge U/(1+\varepsilon_\text{refinement})$ |
| Meet a global target $\varepsilon$ | $\min(B_\text{in},B_\text{out})\ge U/(1+\varepsilon)$ |

The returned `InsideLowerAreaEstimate` and `OutsideLowerAreaEstimate` are in squared input units. For reporting, use the **stored** area $U$ and clamp each gap independently.

$$
g(B)=\max(0,U/B-1),\qquad
g_\text{global}=\max(g(B_\text{in}),g(B_\text{out})).
$$

A zero-area fit has zero gap. A positive area with no positive lower bound has infinite gap. `InsideGap` and `OutsideGap` report the two terms. Even if `InsideGap` is zero, a competitive outside sector keeps `RelativeGap` above the requested tolerance. Meeting a gap target bounds possible area improvement and does not imply a unique orientation.

## Cost and checks

For $N$ input points and $h$ hull vertices, [the convex hull](../Primitives/Operations/PolygonGeometry2D.cs) costs $O(N\log N)$ in the worst case. Each interval scan costs $O(h)$. The work depends on the number of sampled directions and the convergence of the inner searches. For $K$ directions, at most $R$ radius trials per direction and $T$ height trials per radius, the total is $O(N\log N+KRTh+K\log K)$, including the priority queue. A successful probe takes three radius trials. A failed probe can add three trials to the full 44, giving $R\le47$ and $T\le48$. Final containment takes $O(N)$.

`SelectionWork` and `RefinementWork` report separate counts. The same properties directly on the fit give their totals.

| Counter | One evaluation |
| --- | --- |
| `DirectionsTested` | An angle evaluation, including a width rejection or a full reevaluation |
| `RadiusEvaluations` | A trial radius at a direction that survived the width check |
| `HeightEvaluations` | A full hull scan at one trial spine height, excluding final containment checks |

Run the [benchmark](../../../tools/CapsuleFitProbe/Program.cs) from the repository root. It compares six shapes at four tolerance settings with a raised budget of 200,001 directions. Each CSV row gives counts for one fit, gaps after float conversion and the median time of three runs after warmup.

~~~sh
dotnet run -c Release --project tools/CapsuleFitProbe/CapsuleFitProbe.csproj
~~~

[CapsuleFit2DTests](../../../App2d.Tests/Geometry/CapsuleFit2DTests.cs) cover the rectangle tradeoff, free rotation, a disk optimum, thin geometry, float rounding, competing sectors and budget exhaustion. For related work on finding the shortest spine at a prescribed radius, see [van Beusekom et al., Capturing the Shape of a Point Set With a Line Segment](https://cgt-journal.org/index.php/cgt/article/view/74).
