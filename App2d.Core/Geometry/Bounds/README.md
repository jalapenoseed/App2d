# Minimum-area enclosing capsules

[CapsuleFit2D](CapsuleFit2D.cs) fits a single [Capsule2](../Shapes/Capsule2.cs) to a nonempty collection of finite 2D points. Use it when building collision geometry. Fit once in mesh-local coordinates and reuse the result as the object moves.

~~~csharp
using App2d.Core.Geometry.Bounds;
using App2d.Core.Geometry.Shapes;

var fit = CapsuleFit2D.MinimumArea(mesh.Vertices);
Capsule2 collider = fit.ToCapsule(minimumRadius: 0.01f);
~~~

The input can be a `ReadOnlySpan<Vector2f>`, an `IEnumerable<Vector2f>`, or a counter-clockwise [ConvexPolygon2D](../Shapes/ConvexPolygon2D.cs) when the hull is already known. For unordered points, order, duplicate vertices, triangle winding and interior points do not affect the geometric problem. A capsule is convex, so containing a triangle's three vertices covers the entire triangle. A single capsule also fills in concavities and gaps between disconnected components.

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

The default target is a relative area gap of $10^{-7}$ over **all** orientations. Both phases share `maxDirections`. The reference direction costs one evaluation, a split costs two, and repeating a full solve at a winning angle costs one. The convex hull supplies a positive lower bound for noncollinear input even with `maxDirections: 1`. A large gap means the available bounds leave room for improvement.

To spend less work on competing directions, choose a looser global target and a tighter `refinementTolerance`.

~~~csharp
var fit = CapsuleFit2D.MinimumArea(points, relativeTolerance: 1e-3, refinementTolerance: 1e-7);
bool meetsLocalTarget = fit.InsideGap <= 1e-7;
bool meetsGlobalTarget = fit.RelativeGap <= 1e-3;
~~~

The example allows other sectors to remain competitive at the finer scale. Omitting `refinementTolerance` uses the global target in both phases. A looser local setting cannot weaken the global target.

`Area` measures the stored spine and radius in double precision before any optional widening. `LowerAreaEstimate` estimates a lower bound on the continuous optimum. `SearchGap` measures the global gap before float conversion. **Check `RelativeGap` for the capsule you actually get.** The derivation below assumes exact arithmetic. The code uses ordinary doubles, numerical padding and finite iteration limits, so the reported gaps are estimates.

The solver reserves 75% of each tolerance for rounding, capped at twice the gap between 1 and the next float. At the default it aims for $2.5\times10^{-8}$ during search. For a normal float radius a single outward step on a disk can still raise its area by nearly $2.4\times10^{-7}$ in relative terms. Subnormal radii have constant absolute spacing, so the relative change can be much larger. Endpoint rounding matters especially for thin shapes far from the origin.

**Containment is checked independently of the search tolerance.** Initial candidates include the box-centered disk and a spine joining the original reference pair. Keeping the original endpoints avoids losing precision on very thin hulls. Whenever a radius solve improves the continuous fit, the fitter compares its rounded spine with the best stored enclosure on the hull. At the winning angle it also recomputes the endpoint intervals at the nearest float radius and its two neighbors. A slightly longer spine can save a radius step, or a larger radius can buy a shorter spine.

If storage increased area by more than half a float epsilon, each of those three trials checks both adjacent floats for each endpoint coordinate, up to 16 combinations. This is a local improvement heuristic. A different float spine may be better even if none of the neighbors improve the fit.

Finally `Enclose` computes the maximum squared distance $s$ over **all** original points using the same double operation as `Capsule2.ContainsPoint`. It tests the float radius $R$ using $(\mathrm{double})R\cdot R\ge s$. If the test fails, one `BitIncrement` suffices. The double square root followed by the float conversion is less than one float step below the true root, including when rounding to zero or a subnormal. The product of two finite floats is exact in double. This establishes containment under the collision predicate. At the upper end of the float range, a box-spanning spine supplies a fallback if the radius would overflow.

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

The fitter also clips this interval to $[\min_i y_i,\max_i y_i]$. Moving an exterior height to the nearest endpoint of that range decreases every transverse distance. At a feasible height the disk cuts the line in an interval with half-length $s_i$.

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

If the active gap is positive, keep the side of the height bracket toward that midpoint. On the discarded side this pair alone prevents a better result. At ties any active pair works. The bracket therefore retains a minimizer. The pair's minimum gap on the bracket gives a lower bound on the full problem, while the actual segment found at the trial height gives an upper bound. A zero-length solution already minimizes length for this radius.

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

The implementation rescales $q$ to $Q=a/r$, where $a$ is the transverse half-span at this angle. Let $D$ be the point set's diameter. A spine through the midpoint of the strip has length at most $D$ and radius $a$. For any feasible capsule, $D\le L+2r$ and $2\ge\pi/2$, so

$$
F=2Lr+\pi r^2\ge\frac{\pi}{2}r(L+2r)\ge\frac{\pi}{2}Dr.
$$

At the optimum $F^*\le 2Da+\pi a^2$. Dividing by $\pi D/2$ and using $a\le D/2$ gives $a\le r^*\le(1+4/\pi)a$. The fixed bracket $0.4\le Q\le1$ covers this range.

Strong convexity also strengthens the lower estimate on every subinterval and discarded interval. In rescaled $Q=a/r$, the minimized area has strong-convexity modulus $\hat m=c a^2/Q_{\max}^4$ on $(0,Q_{\max}]$, where $c=6\pi-\frac{64\sqrt6}{9}\approx1.430962$. For samples $x,y$ and $\tau=(z-y)/(y-x)\ge0$ in either direction,

$$
f(z)\ge \ell(y)-\tau\big(u(x)-\ell(y)-\tfrac12\hat m(y-x)^2\big)+\tfrac12\hat m(y-x)^2\tau^2.
$$

Minimizing that parabola over $\tau\in[0,\tau_{\max}]$ bounds the entire segment between $y$ and $y+\tau_{\max}(y-x)$. For a retained bracket $[l,h]$ a scaling lower bound is $\ell(l)(l/h)^2$: keeping a feasible spine and growing its radius to the radius at $l$ increases the area by at most $(h/l)^2$.

#### Try three radii first

Nearby angles often need similar radii. Center three samples $a<b<c$ in scaled reciprocal radius around the current best radius, shifting them to stay in $[0.4,1]$. Extend the curved secants outward from $a$ to bound $[0.4,a]$ and from $c$ to bound $[c,1]$; even when an outer sample falls slightly below $u(b)$, strong convexity caps the drop across the tail at $O((b-a)^2)$. A sample on the domain boundary leaves no tail on that side.

Extend the curved secant through $b,c$ to bound $[a,b]$ and the one through $a,b$ to bound $[b,c]$, combining each estimate with the scaling bound above. The smallest of the four subinterval bounds covers the whole domain. The trial spacing scales with the square root of the inner tolerance for a smooth minimum. Near a disk the objective can have a corner, so the spacing scales linearly with tolerance. This choice only affects how often the shortcut succeeds.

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

The last step maximizes $2w-w^3$ on $[0,1]$. When $d=0$ and the path changes $b$, the squared terms are positive. Thus each active pair has positive definite Hessian in the interior, even at a tie. The disk branch $\pi/q^2$ has second derivative $6\pi d^2/q^4$ and is flat in $b$. By continuity, each active branch remains convex locally and inactive branches stay below the maximum in a sufficiently small neighborhood. Their maximum is locally convex. On a line segment local convexity implies convexity. On $0<q\le\bar q$, subtracting $\frac{m-\varepsilon}{2}q^2$ for $\varepsilon\in(0,m)$ with $m=(6\pi-\frac{64\sqrt6}{9})/\bar q^4$, letting $\varepsilon\downarrow0$, and minimizing over $b$ likewise proves $m$-strong convexity of the minimized radius objective.

**Zero half-chords.** On any feasible segment in $(q,b)$, $z_k$ is affine in the segment parameter. If it reaches $+1$ or $-1$ at an interior point, it is constant there and throughout the segment. Then $-2w_k/q^2$ vanishes identically. Drop its squared term and its zero contribution to the bracket before differentiating the remaining terms. This keeps the same lower estimate, even if both chords vanish. If a chord vanishes only at an endpoint, extend the segment inequality there by continuity. This argument also applies to the affine $z_k$ used in step 4.

**Uniqueness for a fixed direction.** Two distinct minimizers would make the entire joining segment minimizing. If $q$ varies, every active branch is strictly convex along that segment locally. With $q$ fixed and $L>0$, an active pair is strictly convex in $b$. Both rule out a constant minimum. With $L=0$, two distinct heights would give two distinct centers of enclosing disks of the same optimal radius. At their midpoint every squared point distance decreases from the average of the two squared distances by one quarter of the squared center separation. A smaller disk would fit, contradicting optimality.

### 4. Search the orientations

#### Start with the area of the hull

Every capsule is convex, so its area is at least the area $A_h$ of the convex hull. This applies to every direction. For the counterclockwise hull the shoelace sum $\sum_i p_i\times p_{i+1}$ equals $2A_h$. In the original coordinates each product of two float components is exact in double. Rounding each subtraction and each running sum downward by one double step gives a lower estimate even under cancellation. As a fallback, every float is an integer multiple of $2^{-149}$, so a noncollinear float triangle has twice-area at least $2^{-298}$.

The root sector inherits the hull bound divided by the squared box diagonal, padded down by a further relative $10^{-12}$. A phase needs no splits if the first fit already meets its target against this bound. For an ideal regular $n$-gon of circumradius $R$,

$$
\frac{A_h}{\pi R^2}=\frac{\sin(2\pi/n)}{2\pi/n}
=1-\frac{2\pi^2}{3n^2}+O(n^{-4}).
$$

At 720 sides the disk is within about $1.27\times10^{-5}$ of the hull. The ideal ratio reaches a $10^{-7}$ gap at about 8,112 sides. The actual stopping test uses the input vertices and the phase tolerance after reserving room for rounding. A tighter local phase can still split the root.

#### Bound the width and rotation cost

Rotation can have several minima. The fitter scales the bounding box diagonal to one and picks a pair of points separated by distance $d$ across its longer coordinate range. If $\theta$ is the angle from that pair, measured modulo $\pi$, its transverse projection requires $d |\sin\theta|\le2r$. Together with $F\ge\pi dr/2$ this restricts any improvement over the current area $U$ to

$$
|\sin\theta|\le\frac{4U}{\pi d^2}.
$$

The fitter splits the angular interval with the lowest remaining bound first. Let $\delta$ be a sector's half-angle in radians and $a_c$ the transverse half-span at its center. The projection of any point difference changes by at most $\delta$, so the radius throughout the sector satisfies $r\ge r_0=\max(0,a_c-\delta/2)$. Since $L\ge\max(0,d-2r)$, the area is at least $m(r)=F(\max(0,d-2r),r)$. This function is continuous and increasing for every $d>0$. On $0\le r\le d/2$,

$$
m'(r)=2d+2(\pi-4)r\ge(\pi-2)d>0.
$$

For $r\ge d/2$, $m(r)=\pi r^2$ is increasing too. Hence $F\ge m(r_0)$.

By step 1 a shortest feasible spine has length at most the longitudinal span, hence at most one. If it costs at most $U$ and $r_0>0$, its length is also at most $(U-\pi r_0^2)/(2r_0)$. Call the tighter limit $M$. Rotating the spine to the sector center moves any point on it at most $L\sin(\delta/2)\le M\delta/2$. Inflating the radius by $e=M\delta/2$ restores containment. Since $(L+\pi r)^2=L^2+\pi F$, the area increase is at most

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

If the peak exceeds a feasible disk's area, no minimizing radius can be smaller than $r_{\rm peak}$. The disk radius is at least $N$, and the optimal area at fixed direction is convex in $1/r$ by step 3. Going past the peak toward smaller radii can only increase the area. If the peak radius is infeasible because of the transverse span, smaller radii are already excluded. A feasible disk comes from either the box center or a capsule's spine midpoint with radius $r+L/2$. This improves the length limit even when the simple width estimate is loose.

#### Bound dips between sampled orientations

Let $f(\theta)$ be the optimal area at a fixed direction. For $r_0>0$ in normalized coordinates, $f(\theta)+C\theta^2/2$ is convex on the sector for $C=14+1/r_0$. Use a center lower estimate $B$ and endpoint upper estimates $U_-,U_+$ carried down from earlier solves. A feasible disk supplies any missing upper estimate. Extrapolating the left endpoint through the center $\theta_c$ gives, for $0\le s\le\delta$,

$$
f(\theta_c+s)\ge B+\frac{s}{\delta}(B-U_-)-\frac C2 s(s+\delta).
$$

Use the opposite endpoint for the left half. Both expressions are concave in $s$, so checking the center and endpoints suffices. The resulting lower estimate is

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

**Continuity of the minimizing parameters.** Rotating an optimal spine by $h$ and increasing its radius by $L|h|/2$ gives a feasible fit at the new angle. Applying this comparison in both directions proves continuity of $f$ since $L\le1$ and the box disk gives $r\le1/2$. Throughout the sector $r\ge r_0>0$, so $q$ and $b$ are bounded. Every sequence of nearby minimizers has a convergent subsequence. Its limit remains feasible by the closed strip constraints, and achieves the limiting value by continuity of the objective. Uniqueness from step 3 forces every such limit to be the same minimizer. In particular $r$ and $L$ vary continuously.

**Slope at a contact.** If convexity failed, subtract the quadratic $C\theta^2/2$ from a chord witnessing failure. The resulting function $\psi$ has $\psi''=-C$, and $f-\psi$ attains a maximum at an interior angle $\theta_*$. Write $L_h,r_h$ for the optimum at $\theta_*+h$. Rotate that nearby spine back to $\theta_*$ and inflate by $L_h|h|/2$. Combining feasibility with maximality gives

$$
-L_h(L_h+\pi r_h)|h|-\frac{\pi L_h^2h^2}{4}
\le f(\theta_*+h)-f(\theta_*)
\le \psi(\theta_*+h)-\psi(\theta_*).
$$

Taking the two signs of $h$ separately gives $|\psi'(\theta_*)|\le L(L+\pi r)$ by continuity. This only differentiates $\psi$.

At the minimizing $(v,b)$, subtracting $\psi(\theta)$ adds $C\omega^2+2\psi'\lambda\omega$ to the second derivative of $H$. Completing the square in $\lambda$ gives local convexity, strict along paths changing angle, provided

$$
C>2H+\frac{(4P-\psi'/r)^2}{K}.
$$

Use $|P|\le2r$ and weighted Cauchy–Schwarz with weights $1.4$ and $4L/r$ to bound the right side by

$$
2H+\frac{64r^2}{1.4}+\frac{L(L+\pi r)^2}{4r}<14+\frac1{r_0}.
$$

Indeed $|4P-\psi'/r|\le8r+(L/r)(L+\pi r)$, and for $L=0$ the second term vanishes. The box disk gives $H\le\pi/4$ and $r\le1/2$, while $L\le1$ and $(L+\pi r)^2=L^2+\pi H$. Thus the first two terms total less than 14 and the last is at most $1/r_0$.

The strict inequality persists locally for every branch active at the minimizer. The nonsingular coefficients $H,P,K$ remain continuous at zero chords. On each feasible segment use the zero-chord argument of step 3. Inactive branches stay below the maximum locally. Join two nearby minimizers on opposite sides of $\theta_*$ by a straight segment in $(v,b)$. It stays in this neighborhood and its direction passes through $\theta_*$ with $\omega\ne0$. The maximum of the active branches minus $\psi$ is strictly convex along the segment. At the crossing it gives a feasible value strictly below $f(\theta_*)-\psi(\theta_*)$, since neither endpoint exceeds that maximum. This contradiction proves the curvature bound.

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

**Queue invariant.** For each sector $S$, write $m_S$ for its true minimum and $U$ for the current continuous incumbent. Some bounds only constrain candidates costing at most $U$. For a computed bound $B_S$ the required statement is therefore $m_S\ge\min(B_S,U)$. It holds trivially if $m_S>U$. Otherwise a minimizing capsule meets all the competitive restrictions used to derive $B_S$.

- A split partitions the parent, and each child inherits its bound. Lowering $U$ preserves the invariant.
- When `Visit` skips a center solve because the phase target is met, it still calls `AddSector`. Every bound below $U$ stays in the queue. Only a bound at least $U$ allows the fitter to omit the sector. Its minimum is then at least that incumbent and hence every later incumbent.
- At handoff `KeepWinningSector` takes the minimum of the incumbent and all pending outside bounds. It preserves that value as $B_\text{out}$ during refinement. The least pending inside bound capped by the final incumbent gives $B_\text{in}$. An empty group uses its incumbent cap. Stopping for the direction budget leaves these bounds intact.

Consequently $B=\min(B_\text{in},B_\text{out})\le F^*$, the global minimum. The phase tolerance controls when to stop. **No tolerance term needs to be added to the gap.**

The reference direction gets a full radius solve. If budget remains after the outside bound meets its target, the fitter also runs a full solve at the selected angle and again if local refinement changes that angle. It skips repeats of the reference direction. Each full solve can improve the feasible area while leaving the bounds on unsampled angles intact. The fitter compares the rounded spines before and after these solves.

| Check | Required bound |
| --- | --- |
| Switch to local refinement | $B_\text{out}\ge U/(1+\varepsilon_\text{selection})$ |
| Finish local refinement | $B_\text{in}\ge U/(1+\varepsilon_\text{refinement})$ |
| Meet a global target $\varepsilon$ | $\min(B_\text{in},B_\text{out})\ge U/(1+\varepsilon)$ |

The returned `InsideLowerAreaEstimate` and `OutsideLowerAreaEstimate` are in squared input units. The fitter takes the maximum of each converted estimate and the original hull bound, avoiding a round trip through normalized units for that bound. If centering erases the width of an extremely thin hull and the continuous area falls below the hull bound, the fitter uses the original hull bound for both regions and reports the checked stored gap for `SearchGap` too.

For the stored area $A$, clamp each gap independently.

$$
g(B)=\max(0,A/B-1),\qquad
g_\text{global}=\max(g(B_\text{in}),g(B_\text{out})).
$$

A zero-area fit has zero gap. A manually constructed positive-area fit with no positive lower bound has infinite gap. `InsideGap` and `OutsideGap` report the two terms. `RelativeGap` reports their maximum.

For geometric enclosures let $F^*_{\rm float}$ be the smallest area attainable with float endpoints and radius. The continuous lower bound applies to this smaller feasible set too. For $B>0$,

$$
B\le F^*\le F^*_{\rm float}\le A,\qquad
\frac{A}{F^*_{\rm float}}-1\le\frac{A}{F^*}-1\le\frac{A}{B}-1.
$$

This bounds the relative excess of the stored area. It cannot establish that a particular float capsule is optimal or that a gap above target is unavoidable. If `SearchGap` already exceeds the target, unresolved search uncertainty can contribute as well.

## Cost and checks

For $N$ input points and $h$ hull vertices, [the convex hull](../Primitives/Operations/PolygonGeometry2D.cs) costs $O(N\log N)$ in the worst case; passing a counter-clockwise `ConvexPolygon2D` skips hull construction and checks the perimeter in $O(h)$. Each interval scan costs $O(h)$. The work depends on the number of sampled directions and the convergence of the inner searches. For $K$ directions, at most $R$ radius trials per direction and $T$ height trials per radius, the total is $O(N\log N+KRTh+K\log K)$, including the priority queue. A successful probe takes three radius trials. A failed probe can add three trials to the full 44, giving $R\le47$ and $T\le48$. Final containment takes $O(N)$.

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

[CapsuleFit2DTests](../../../App2d.Tests/Geometry/CapsuleFit2DTests.cs) check small budgets, subnormal radii, thin and translated geometry, disks, near-disks and competing sectors. An independent nested search over radius and height samples directions inside each observed sector, including discarded sectors. Any feasible area below the reported bound would disprove it. Passing a finite scan provides regression coverage and leaves the mathematical justification to the derivation above.

For related work on finding the shortest spine at a prescribed radius, see [van Beusekom et al., Capturing the Shape of a Point Set With a Line Segment](https://cgt-journal.org/index.php/cgt/article/view/74).
