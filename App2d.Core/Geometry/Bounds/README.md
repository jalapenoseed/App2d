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
var fit = CapsuleFit2D.MinimumArea(points, relativeTolerance: 1e-7, maxDirections: 25_001);
bool meetsTarget = fit.RelativeGap <= 1e-7;
~~~

The default target is a relative area gap of $10^{-7}$ over **all** orientations. Both phases share `maxDirections`. The reference direction costs one evaluation, a split costs two, and repeating a full solve at a winning angle costs one. If the budget runs out, the solver still returns a containing fit and reports the remaining gaps.

To spend less work on competing directions, choose a looser global target and a tighter `refinementTolerance`.

~~~csharp
var fit = CapsuleFit2D.MinimumArea(points, relativeTolerance: 1e-3, refinementTolerance: 1e-7);
bool meetsLocalTarget = fit.InsideGap <= 1e-7;
bool meetsGlobalTarget = fit.RelativeGap <= 1e-3;
~~~

The example allows other sectors to remain competitive at the finer scale. Omitting `refinementTolerance` uses the global target in both phases. A looser local setting cannot weaken the global target.

`Area` measures the stored spine and radius in double precision before any optional widening. `LowerAreaEstimate` estimates a lower bound on the continuous optimum. `SearchGap` measures the global gap before float conversion. **Check `RelativeGap` for the capsule you actually get.** Both are numerical estimates with ordinary doubles and finite iteration limits.

The solver reserves 75% of each tolerance for rounding, capped at twice the gap between 1 and the next float. At the default it aims for $2.5\times10^{-8}$ during search. A single outward radius step on a disk can still raise its area by nearly $2.4\times10^{-7}$. Endpoint rounding can matter even more for thin shapes far from the origin. A small area gap does not imply a unique orientation or correctly rounded endpoint coordinates.

**Containment is checked independently of the search tolerance.** Whenever a radius solve improves the continuous fit, the fitter compares its rounded spine with the best stored enclosure on the hull. At the winning angle it also recomputes the endpoint intervals at the nearest float radius and its two neighbors. A slightly longer spine can save a radius step, or a larger radius can buy a shorter spine.

If storage increased area by more than half a float epsilon, each of those three trials checks both adjacent floats for each endpoint coordinate, up to 16 combinations. Finally the fitter recomputes the maximum squared distance of every original point using the same operation as `Capsule2.ContainsPoint` and rounds the radius outward if necessary.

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

Subtracting this from the center direction's lower estimate gives the rotation bound. Each child also inherits its parent's lower bound. The largest of these and the two bounds below determines the sector's priority.

#### Use supporting points near a disk

The rotation penalty is proportional to $\delta$ even when the optimum has zero spine length, because $M$ can be much larger than the winning spine. To bound a whole sector directly, let $c$ be the spine midpoint and $u$ its unit direction. For any vector $g$ and enclosed point $p$, projection onto $g$ gives

$$
g\cdot(p-c)\le r\|g\|+\tfrac12 L |g\cdot u|.
$$

Choose normals $g_i$ summing to zero and normalize them so $\sum_i\|g_i\|=1$. Adding the inequalities eliminates $c$. Reversing every normal if needed and allowing $u$ to rotate by $\delta$ gives

$$
r+\alpha L\ge N,\qquad
N=\left|\sum_i g_i\cdot p_i\right|,\qquad
\alpha=\min\left(\tfrac12,\tfrac12\sum_i|g_i\cdot u_c|+\tfrac12\delta\right).
$$

The projection scan already identifies the bottom and top vertices. Opposite normals along their difference give $N$ equal to half their distance. On odd polygons there may be no diameter pair. Try each adjacent hull vertex as a third point. For offsets $p,q,v$ from the incumbent midpoint, take $p(q\times v)$, $q(v\times p)$ and the negative of their sum, then normalize. For three projections summing to zero, half their absolute sum equals the largest absolute projection. Any choice of origin or subset gives a valid bound. These choices cost at most five constraints per sector.

On the line $r=N-\alpha L$, the area is concave in $L$. Once $r$ reaches $r_0$, area increases with length. For $N>r_0$ it therefore suffices to check $L=0$ and $L=\min(M,(N-r_0)/\alpha)$. If the second cost exceeds $U$ at $M$, the chord between the costs also bounds area below. Its intersection with $U$ tightens $M$ for the rotation penalty.

One more restriction helps on rings with missing arcs. For $0<\alpha<1/\pi$, the same line gives

$$
F\ge \pi r^2+2r(N-r)/\alpha,\qquad
r_{\rm peak}=\frac{N}{2-\pi\alpha},\qquad
F_{\rm peak}=\frac{N^2}{\alpha(2-\pi\alpha)}.
$$

If the peak exceeds a feasible disk's area, no minimizing radius can be smaller than $r_{\rm peak}$. The disk radius is at least $N$, and the optimal area at fixed direction is convex in $1/r$ by step 3. Going past the peak toward smaller radii can only increase the area. If the peak radius is infeasible because of the transverse span, smaller radii are already excluded. This improves the length limit even when the simple width estimate is loose.

#### Bound dips between sampled orientations

Let $f(\theta)$ be the optimal area at a fixed direction. For $r_0>0$ in normalized coordinates, $f(\theta)+C\theta^2/2$ is convex on the sector for $C=14+1/r_0$. Use a center lower estimate $B$ and endpoint upper estimates $U_-,U_+$ carried down from earlier solves. A feasible disk supplies any missing upper estimate. Extrapolate the left endpoint through the center to bound the right half, and conversely. After subtracting the quadratic the extrapolations are concave, so checking the center and endpoints suffices. The resulting lower estimate is

$$
\min\{B,\ 2B-\max(U_-,U_+)-C\delta^2\}.
$$

This costs no additional direction solves. Near a smooth stationary direction the error from the angular spacing is quadratic. The estimate also applies when the touching vertices change.

**Derivation of the curvature bound.** Write $v=q u$, $q=1/r$, $z_i=v\times p_i-b$, so the feasible domain $|z_i|\le1$ is convex in $(v,b)$. On a straight path in these variables set $\lambda=q'/q$ and $\omega=\theta'$. Then $\theta''=-2\lambda\omega$. For an active pair let $P=u\times(p_i-p_j)$. Differentiating the branch $H$ from step 3 with $qD_{ij}=v\cdot(p_i-p_j)$ gives

$$
H''=2r^2\sum_{k=i,j}\frac{(z_k'-2\lambda z_k w_k^2)^2}{w_k^3}
    +r^2 K\lambda^2-8rP\lambda\omega-2H\omega^2.
$$

Here $K$ is the bracket in step 3. Keeping $qD_{ij}=w_i+w_j+L/r$ in that estimate gives $K>1.4+4L/r$. The disk branch obeys the same lower estimate with $L=P=0$ and no squared terms.

If convexity failed, some quadratic $\psi$ with $\psi''=-C$ would give $f-\psi$ a strict excess over its endpoint values at an interior maximum. At that point $|\psi'|\le L(L+\pi r)$ by rotating the optimal spine through an infinitesimal angle in either direction. The same bound applies from nearby minimizers by continuity. Indeed the fixed-angle minimizer in $(q,b)$ is unique by step 3's strict curvature in $q$ and strict convexity of the positive length in $b$. For a disk, two distinct centers would allow a smaller disk at their midpoint. Local compactness and uniqueness then give continuity.

At the minimizing $(v,b)$, completing the square in $\lambda$ makes $H-\psi(\theta)$ locally convex, strictly so along paths changing angle, provided

$$
C>2H+\frac{(4P-\psi'/r)^2}{K}.
$$

Use $|P|\le2r$ and weighted Cauchy–Schwarz with weights $1.4$ and $4L/r$ to bound the right side by

$$
2H+\frac{64r^2}{1.4}+\frac{L(L+\pi r)^2}{4r}<14+\frac1{r_0}.
$$

The box disk gives $H\le\pi/4$ and $r\le1/2$, while $L\le1$ and $(L+\pi r)^2=L^2+\pi H$. The strict inequality persists locally for every active branch, with continuity to zero half-chords as in step 3. The maximum of these branches inherits convexity. Join nearby minimizers on opposite sides by a straight segment in $(v,b)$. At the interior angle of the supposed maximum this gives a strictly smaller feasible value of $H-\psi$, a contradiction.

#### Stop inner work early

If the width or supporting points already clear the phase target, skip the center solve and retain the bound for possible refinement. Otherwise let $D$ be the rotation penalty above, $L_c,H_c$ the current area bounds at the center angle and $\varepsilon$ the active phase tolerance. The radius search can stop as soon as either condition holds.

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

`SelectionWork` and `RefinementWork` report separate counts. The same properties directly on the fit give their totals. The counters exclude float conversion and containment checks.

| Counter | One evaluation |
| --- | --- |
| `DirectionsTested` | An angle evaluation, including a sector rejection or a full reevaluation |
| `RadiusEvaluations` | A trial radius at a direction that survived the sector checks |
| `HeightEvaluations` | A full hull scan at one trial spine height, excluding final containment checks |

Run the [benchmark](../../../tools/CapsuleFitProbe/Program.cs) from the repository root. It compares ten shapes at five tolerance settings with the default budget of 25,001 directions. Each CSV row gives counts for one fit, gaps before and after float conversion and the median time of three runs after warmup.

~~~sh
dotnet run -c Release --project tools/CapsuleFitProbe/CapsuleFitProbe.csproj
~~~

[CapsuleFit2DTests](../../../App2d.Tests/Geometry/CapsuleFit2DTests.cs) cover the rectangle tradeoff, free rotation, a disk optimum, thin geometry, float rounding, competing sectors and budget exhaustion. For related work on finding the shortest spine at a prescribed radius, see [van Beusekom et al., Capturing the Shape of a Point Set With a Line Segment](https://cgt-journal.org/index.php/cgt/article/view/74).
