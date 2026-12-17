// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;

namespace UnityEngine.UIElements.UIR
{
    // Curved UI.
    //
    // Shared, allocation-free curvature geometry: the conform-chain construction plus the forward bend of a
    // point. It is the single source of truth for how a flat element-local point maps onto the curved surface,
    // reused by BOTH the render mesh modifier (UIRCurvatureMeshModifier, which bends generated vertices) and
    // input picking (VisualElement.IntersectLocalRay, which must hit exactly where the mesh is drawn). Keeping
    // ONE copy of the bend math guarantees picking and rendering never diverge.
    //
    // The geometry composes the chain of curved ancestors (innermost -> outermost); see CountChain / BuildChain
    // / Bend. It carries no renderer draw types, so it is safe to call from the core input path.
    static class UIRCurvatureGeometry
    {
        // Tessellation density: ~1 segment per this many degrees of bend, capped so a steep bend can't explode
        // the segment count. An axis that doesn't bend keeps a single segment.
        const float k_DegreesPerSegment = 5f;
        const int k_MaxSegments = 32;

        // Per-axis segment cap for the pick raycast. Too coarse and the last chord of a strongly-bent surface
        // overshoots the true curved EDGE by ~one segment, so a ray just past the visible rim can hit the
        // extrapolated triangle. 12 segments per axis keeps that under a pixel for the steepest supported bends.
        const int k_MaxPickSegments = 12;

        // The mesh modifier writes Vertex.z = sag * (1/ppu); PickZScale mirrors that exactly so the pick surface
        // (and the picking bounds built from it) coincides with the rendered mesh.
        public static float PickZScale(VisualElement ve)
        {
            return ve.elementPanel is BaseRuntimePanel rp && rp.pixelsPerUnit > UIRUtility.k_Epsilon
                ? 1f / rp.pixelsPerUnit
                : 1f;
        }

        // Render/pick reconciliation for the renderer's m22 forcing. The renderer draws the curved mesh through
        // the element's transformID matrix - the transform relative to its group-transform ancestor, else to the
        // render-tree root (UIRRenderEvents.GetTransformIDTransformInfo) - with m22 FORCED to 1, so the mesh Z
        // (the sag) is consumed as depth unscaled. The pick, however, reaches element-local space through the
        // NORMAL worldTransformInverse. Pre-mapping the bent point by C = T^-1 * T{m22=1} makes the pick surface
        // land exactly where the renderer draws it: worldTransform * (C*v) traverses the same T{m22=1} the GPU
        // applies. T is replicated from the render data so group-transform cases stay exact.
        static Matrix4x4 PickCorrection(VisualElement ve)
        {
            Matrix4x4 T;
            var rd = ve.renderData;
            if (rd == null || rd.renderTree == null)
            {
                Matrix4x4 wf = ve.worldTransform; wf.m22 = 1f;   // not in a render tree yet -> best-effort
                return ve.worldTransformInverse * wf;
            }
            if (rd.groupTransformAncestor != null)
                UIRUtility.ComputeMatrixRelativeToAncestor(rd, rd.groupTransformAncestor, out T);
            else
                UIRUtility.ComputeMatrixRelativeToRenderTree(rd, out T);
            Matrix4x4 Tf = T; Tf.m22 = 1f;
            return T.inverse * Tf;
        }

        // One curved ancestor in the conform chain: the affine map from the PREVIOUS space (the element, or the
        // next-inner curved root) into this root's flat box, plus the root's extent and per-axis bend angles.
        public readonly struct RootBend
        {
            public readonly Matrix4x4 toSpace;
            public readonly float w;
            public readonly float h;
            public readonly float thetaX;
            public readonly float thetaY;

            public RootBend(Matrix4x4 toSpace, float w, float h, float thetaX, float thetaY)
            {
                this.toSpace = toSpace;
                this.w = w;
                this.h = h;
                this.thetaX = thetaX;
                this.thetaY = thetaY;
            }
        }

        // Number of curved ancestors (including self) that form `ve`'s conform chain. Walks up skipping elements
        // whose curvature is `none`/unset (IsNone); each EXPLICIT declaration is a root. Stops at an explicit 0deg
        // flat barrier (IsNone() is false but both angles are 0) — it renders flat and opts its subtree out of any
        // outer curve — and at the top. Zero when nothing curves (or the nearest declaration is that flat barrier).
        public static int CountChain(VisualElement ve)
        {
            int count = 0;
            VisualElement e = ve;
            while (true)
            {
                while (e != null && e.computedStyle.unityCurvature.IsNone())
                    e = e.hierarchy.parent;
                if (e == null)
                    break;
                Curvature c = e.computedStyle.unityCurvature;
                if (c.x.ToRadians() == 0f && c.y.ToRadians() == 0f)
                    break; // explicit-0deg flat barrier: this root and anything above it do not bend the subtree
                count++;
                e = e.hierarchy.parent;
            }
            return count;
        }

        // Builds the conform chain for `ve` into `chain` (innermost first) and returns, via out params, the map
        // from the outermost root's space back to element-local plus the per-axis segment counts for `ve`'s own
        // arc extent. `chain.Length` must equal CountChain(ve). This mirrors the setup UIRCurvatureMeshModifier.
        // Modify performs before bending.
        public static void BuildConformChain(VisualElement ve, Span<RootBend> chain,
            out Matrix4x4 toElement, out int segX, out int segY)
        {
            toElement = BuildChain(ve, chain, out _, out _, out float elemArcX, out float elemArcY);
            segX = SegmentsFor(elemArcX);
            segY = SegmentsFor(elemArcY);
        }

        // Fills `chain` (innermost first) with the map into each curved root's flat box + its extent/angles, sums
        // the absolute angle per axis (for tessellation density), and returns the map from the OUTERMOST root's
        // space back to `ve`-local. `chain.Length` must equal CountChain(ve). Each `toSpace` is built from
        // worldTransform (affine, pre-curvature), so it folds in every transform between the two spaces.
        static Matrix4x4 BuildChain(VisualElement ve, Span<RootBend> chain,
            out float sumThetaX, out float sumThetaY, out float elemArcX, out float elemArcY)
        {
            sumThetaX = 0f;
            sumThetaY = 0f;
            // Per-element tessellation density: the arc angle THIS element's own box subtends on the surface —
            // its extent mapped into each root's flat box, over that root's extent, times the root angle, summed
            // over the chain. A small control spans only a sliver of the arc, so it needs far fewer segments;
            // driving every element by the chain's FULL angle (sumTheta) over-tessellates the whole subtree.
            elemArcX = 0f;
            elemArcY = 0f;
            float elemW = ve.layout.width, elemH = ve.layout.height;
            Matrix4x4 elemToRoot = Matrix4x4.identity; // element-local -> current root's flat space (composed)
            Matrix4x4 prevWorld = ve.worldTransform; // space we map FROM
            VisualElement e = ve;
            for (int i = 0; i < chain.Length; i++)
            {
                while (e.computedStyle.unityCurvature.IsNone())
                    e = e.hierarchy.parent;
                Curvature c = e.computedStyle.unityCurvature;
                // -unity-curvature names the axis the surface rotates AROUND (like transform rotation): x bends
                // the vertical extent (around X), y the horizontal (around Y). thetaX/thetaY here are the
                // horizontal/vertical EXTENT bend angles (paired with w/h in BendInSpace), so they take the
                // opposite component: horizontal bend <- curvature.y, vertical bend <- curvature.x.
                float tX = c.y.ToRadians();
                float tY = c.x.ToRadians();
                Matrix4x4 toSpace = e.worldTransformInverse * prevWorld;
                chain[i] = new RootBend(toSpace, e.layout.width, e.layout.height, tX, tY);
                sumThetaX += Mathf.Abs(tX);
                sumThetaY += Mathf.Abs(tY);

                elemToRoot = toSpace * elemToRoot; // element-local -> this root's flat box
                if (e.layout.width > UIRUtility.k_Epsilon)
                {
                    float xScale = new Vector3(elemToRoot.m00, elemToRoot.m10, elemToRoot.m20).magnitude;
                    elemArcX += Mathf.Abs(tX) * (xScale * elemW) / e.layout.width;
                }
                if (e.layout.height > UIRUtility.k_Epsilon)
                {
                    float yScale = new Vector3(elemToRoot.m01, elemToRoot.m11, elemToRoot.m21).magnitude;
                    elemArcY += Mathf.Abs(tY) * (yScale * elemH) / e.layout.height;
                }

                prevWorld = e.worldTransform;
                e = e.hierarchy.parent;
            }
            return ve.worldTransformInverse * prevWorld; // outermost root space -> element-local
        }

        // 1 segment per k_DegreesPerSegment of bend (clamped). A non-bending axis stays at 1 segment.
        public static int SegmentsFor(float thetaRad)
        {
            if (thetaRad == 0f)
                return 1;
            int seg = Mathf.CeilToInt(Mathf.Abs(thetaRad) * Mathf.Rad2Deg / k_DegreesPerSegment);
            return Mathf.Clamp(seg, 1, k_MaxSegments);
        }

        // Composes the curved-ancestor CHAIN onto a flat element-local vertex. Each root i maps the running point
        // into its own flat space (`toSpace`, which folds in every transform between the previous space and this
        // root), bends it there, and accumulates the sag so nested surfaces STACK: the leaf conforms to the
        // innermost curve, that curved result conforms to the next, and so on out to the outermost root. `toElement`
        // returns the final point to element-local; the caller re-applies this element's worldTransform, landing it
        // on the composed surface.
        public static Vector3 Bend(Vector3 pos, ReadOnlySpan<RootBend> chain, in Matrix4x4 toElement, float zScale)
        {
            Vector3 p = pos;
            float depth = 0f;
            for (int i = 0; i < chain.Length; i++)
            {
                p = chain[i].toSpace.MultiplyPoint3x4(p); // into this root's flat space
                p = BendInSpace(p, in chain[i], zScale, out float sag);
                depth -= sag;
            }

            // The local Z is the accumulated sag only (pre-scaled by zScale). p.z also holds any Z offset the toSpace
            // maps add, such as the translate.z of ve or of an element between ve and a root; the GPU transform
            // already applies those, unscaled by zScale, so writing them here would apply them twice.
            Vector3 outLocal = toElement.MultiplyPoint3x4(p);
            outLocal.z = depth;
            return outLocal;
        }

        // Bends a point already in a root's flat box ([0,w] x [0,h]) onto that root's bi-axial arc. The horizontal
        // extent wraps by thetaX (around the vertical axis), the vertical by thetaY; the center stays at the near
        // plane and edges recede in Z; the sign selects concave vs. convex. The sag is SUBTRACTED from the incoming
        // Z, so a chain of roots stacks its recessions. The two axes combine via CombineSag (quadrature for a
        // dome/bowl so corners round like a cap; sum for a saddle; a single axis reduces to that cylinder).
        static Vector3 BendInSpace(Vector3 p, in RootBend r, float zScale, out float sag)
        {
            float x = p.x, y = p.y, z = p.z;
            float sagX = 0f, sagY = 0f; // signed Z recession per axis (sign follows the bend direction)

            if (r.thetaX != 0f && r.w > UIRUtility.k_Epsilon)
            {
                float u = x / r.w;
                float radius = r.w / r.thetaX;
                float a = (u - 0.5f) * r.thetaX;
                SinCos(a, out float s, out float co);
                x = r.w * 0.5f + radius * s;
                sagX = radius * (1f - co);
            }

            if (r.thetaY != 0f && r.h > UIRUtility.k_Epsilon)
            {
                float vv = y / r.h;
                float radius = r.h / r.thetaY;
                float a = (vv - 0.5f) * r.thetaY;
                SinCos(a, out float s, out float co);
                y = r.h * 0.5f + radius * s;
                sagY = radius * (1f - co);
            }

            sag = CombineSag(sagX, sagY) * zScale;
            z -= sag;

            return new Vector3(x, y, z);
        }

        // Combines the two axes' signed Z recessions. Same sign (dome/bowl, or a single axis where one sag is
        // zero): quadrature, so corners round off like a cap instead of summing into a pinch. Opposite signs
        // (saddle): the natural sum, which is the correct hyperbolic shape.
        static float CombineSag(float sagX, float sagY)
        {
            return sagX * sagY >= 0f
                ? Mathf.Sign(sagX + sagY) * Mathf.Sqrt(sagX * sagX + sagY * sagY)
                : sagX + sagY;
        }

        // Small-angle sin/cos for the bend: a Taylor polynomial accurate to < 1e-3 over |a| <= pi/2 (the per-root
        // bend range is a = +-theta/2), with an exact fallback beyond. Cheaper than libm Sin/Cos, and per-element
        // tessellation density keeps most angles tiny, where it is effectively exact.
        static void SinCos(float a, out float s, out float c)
        {
            if (a < -1.5707964f || a > 1.5707964f) { s = Mathf.Sin(a); c = Mathf.Cos(a); return; }
            float a2 = a * a;
            s = a * (1f + a2 * (-1f / 6f + a2 * (1f / 120f + a2 * (-1f / 5040f))));
            c = 1f + a2 * (-0.5f + a2 * (1f / 24f + a2 * (-1f / 720f)));
        }

        // Picking: intersect a ray, expressed in `ve`'s local space, with the bent surface of `ve`'s flat rect.
        // Returns the FLAT element-local point (z = 0) whose bent image the ray passes through — so downstream
        // rect.Contains / ContainsPoint / event coordinates keep working unchanged — plus the actual surface
        // point on the ray (for depth sorting). The surface is walked cell by cell with no managed allocation;
        // each cell's two triangles are ray-tested (double-sided: the element is drawn from behind too) and the
        // nearest hit wins. `zScale` should be PickZScale(ve) for real picks; the tests pass an explicit value to
        // verify round-trip self-consistency.
        public static bool TryIntersect(VisualElement ve, Ray localRay, float zScale,
            out Vector3 flatLocalPoint, out Vector3 surfaceLocalPoint)
        {
            flatLocalPoint = default;
            surfaceLocalPoint = default;

            int count = CountChain(ve);
            if (count == 0)
                return false;

            Rect rect = ve.rect;
            float w = rect.width, h = rect.height;
            if (w <= UIRUtility.k_Epsilon || h <= UIRUtility.k_Epsilon)
                return false;

            Span<RootBend> chain = stackalloc RootBend[count];
            BuildConformChain(ve, chain, out Matrix4x4 toElement, out int segX, out int segY);
            Matrix4x4 corr = PickCorrection(ve);

            PickSegmentCounts(segX, segY, out int nx, out int ny);

            float bestT = float.PositiveInfinity;
            bool hit = false;

            Span<Vector3> row0 = stackalloc Vector3[nx + 1];
            Span<Vector3> row1 = stackalloc Vector3[nx + 1];
            BendRow(row0, 0f, w, nx, chain, toElement, zScale, corr);

            for (int j = 0; j < ny; j++)
            {
                float v0 = GridLine(h, j, ny), v1 = GridLine(h, j + 1, ny);
                BendRow(row1, v1, w, nx, chain, toElement, zScale, corr);

                for (int i = 0; i < nx; i++)
                {
                    float u0 = GridLine(w, i, nx), u1 = GridLine(w, i + 1, nx);

                    var f00 = new Vector3(u0, v0, 0f);
                    var f10 = new Vector3(u1, v0, 0f);
                    var f11 = new Vector3(u1, v1, 0f);
                    var f01 = new Vector3(u0, v1, 0f);

                    Vector3 b00 = row0[i];
                    Vector3 b10 = row0[i + 1];
                    Vector3 b11 = row1[i + 1];
                    Vector3 b01 = row1[i];

                    if (RayTriangle(localRay, b00, b10, b11, out float t, out float wa, out float wb, out float wc)
                        && t < bestT)
                    {
                        bestT = t;
                        flatLocalPoint = Interpolate(f00, f10, f11, wa, wb, wc);
                        hit = true;
                    }
                    if (RayTriangle(localRay, b00, b11, b01, out t, out wa, out wb, out wc)
                        && t < bestT)
                    {
                        bestT = t;
                        flatLocalPoint = Interpolate(f00, f11, f01, wa, wb, wc);
                        hit = true;
                    }
                }

                var swap = row0;
                row0 = row1;
                row1 = swap;
            }

            if (!hit)
                return false;

            surfaceLocalPoint = localRay.origin + localRay.direction * bestT;
            return true;
        }

        static void BendRow(Span<Vector3> row, float v, float w, int nx, ReadOnlySpan<RootBend> chain, Matrix4x4 toElement,
            float zScale, Matrix4x4 corr)
        {
            for (int i = 0; i <= nx; i++)
                row[i] = corr.MultiplyPoint3x4(Bend(new Vector3(GridLine(w, i, nx), v, 0f), chain, toElement, zScale));
        }

        // The last line is the max edge itself: size * n / n is not always size in float, and an exact edge needs it.
        static float GridLine(float size, int i, int n) => i == n ? size : size * i / n;

        static void PickSegmentCounts(int segX, int segY, out int nx, out int ny)
        {
            nx = Mathf.Clamp(segX, 1, k_MaxPickSegments);
            ny = Mathf.Clamp(segY, 1, k_MaxPickSegments);
        }

        // Anchored at the heaviest vertex, so the small weights carry a point's offset from the nearest edge exactly.
        static Vector3 Interpolate(Vector3 p0, Vector3 p1, Vector3 p2, float w0, float w1, float w2)
        {
            if (w0 >= w1 && w0 >= w2)
                return p0 + w1 * (p1 - p0) + w2 * (p2 - p0);
            if (w1 >= w2)
                return p1 + w0 * (p0 - p1) + w2 * (p2 - p1);
            return p2 + w0 * (p0 - p2) + w1 * (p1 - p2);
        }

        // Möller–Trumbore ray/triangle intersection, double-sided (no back-face cull). On a hit, returns the ray
        // parameter `t` (> 0) and the barycentric weights (w0, w1, w2) of a, b and c. Each weight is computed on its
        // own, so their sum is only close to 1: rebuild a point with Interpolate.
        static bool RayTriangle(Ray ray, Vector3 a, Vector3 b, Vector3 c,
            out float t, out float w0, out float w1, out float w2)
        {
            t = 0f; w0 = 0f; w1 = 0f; w2 = 0f;
            const float eps = 1e-8f;

            Vector3 e1 = b - a, e2 = c - a;
            Vector3 pv = Vector3.Cross(ray.direction, e2);
            float det = Vector3.Dot(e1, pv);
            if (det > -eps && det < eps)
                return false; // ray parallel to triangle

            float inv = 1f / det;
            Vector3 tv = ray.origin - a;
            float u = Vector3.Dot(tv, pv) * inv;
            if (u < 0f || u > 1.001f)
                return false;

            Vector3 qv = Vector3.Cross(tv, e1);
            float v = Vector3.Dot(ray.direction, qv) * inv;

            // Cheap reject of rays clearly past the edge bc; the margin leaves the near-edge decision to w.
            if (v < 0f || u + v > 1.001f)
                return false;

            t = Vector3.Dot(e2, qv) * inv;
            if (t <= 0f)
                return false;

            // w is measured from the edge bc, so it stays exact near that edge.
            float w = Vector3.Dot(ray.direction, Vector3.Cross(ray.origin - b, c - b)) * inv;
            if (w < 0f)
                return false;

            w0 = w;
            w1 = u;
            w2 = v;
            return true;
        }

        // Conservative local-space AABB of `ve`'s bent surface over its flat rect, for the picking bounds
        // (localBoundsPicking3D). Sampled on a small grid and encapsulated; the caller unions this into the
        // element's flat bounds so the ray early-out (bb.IntersectRay) can't drop rays that hit the receded
        // surface. `zScale` should match TryIntersect's (PickZScale) so bounds and pick share one space.
        public static Bounds SagLocalBounds(VisualElement ve, float zScale)
        {
            int count = CountChain(ve);
            Rect rect = ve.rect;
            float w = rect.width, h = rect.height;
            if (count == 0 || w <= UIRUtility.k_Epsilon || h <= UIRUtility.k_Epsilon)
                return new Bounds(rect.center, rect.size);

            Span<RootBend> chain = stackalloc RootBend[count];
            BuildConformChain(ve, chain, out Matrix4x4 toElement, out int segX, out int segY);
            Matrix4x4 corr = PickCorrection(ve);

            // A coarse sample suffices: the arc is monotone per axis, so its Z extremes live at the rect edges
            // and its X/Y stay within the rect. Reuse the pick cap so a steep bend can't blow this up.
            PickSegmentCounts(segX, segY, out int nx, out int ny);

            Vector3 min = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
            Vector3 max = new Vector3(float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity);
            for (int j = 0; j <= ny; j++)
            {
                float y = GridLine(h, j, ny);
                for (int i = 0; i <= nx; i++)
                {
                    Vector3 p = corr.MultiplyPoint3x4(Bend(new Vector3(GridLine(w, i, nx), y, 0f), chain, toElement, zScale));
                    min = Vector3.Min(min, p);
                    max = Vector3.Max(max, p);
                }
            }

            var bounds = new Bounds();
            bounds.SetMinMax(min, max);
            return bounds;
        }

        internal static class Testing
        {
            public static float CombineSag(float sagX, float sagY) => UIRCurvatureGeometry.CombineSag(sagX, sagY);

            public static bool TryIntersect(VisualElement ve, Ray localRay, float zScale,
                out Vector3 flatLocalPoint, out Vector3 surfaceLocalPoint)
                => UIRCurvatureGeometry.TryIntersect(ve, localRay, zScale, out flatLocalPoint, out surfaceLocalPoint);

            public static bool RayTriangle(Ray ray, Vector3 a, Vector3 b, Vector3 c,
                out float t, out float w0, out float w1, out float w2)
                => UIRCurvatureGeometry.RayTriangle(ray, a, b, c, out t, out w0, out w1, out w2);

            public static Vector3 Interpolate(Vector3 p0, Vector3 p1, Vector3 p2, float w0, float w1, float w2)
                => UIRCurvatureGeometry.Interpolate(p0, p1, p2, w0, w1, w2);

            public static float GridLine(float size, int i, int n) => UIRCurvatureGeometry.GridLine(size, i, n);

            public static void PickSegments(VisualElement ve, out int nx, out int ny)
            {
                Span<RootBend> chain = stackalloc RootBend[CountChain(ve)];
                BuildConformChain(ve, chain, out _, out int segX, out int segY);
                PickSegmentCounts(segX, segY, out nx, out ny);
            }

            // Forward bend of a flat element-local point onto the curved surface, for round-trip tests: a ray
            // built through BendPoint(p) must make TryIntersect recover p (with the same zScale).
            public static Vector3 BendPoint(VisualElement ve, Vector3 flatLocalPoint, float zScale)
            {
                int count = CountChain(ve);
                if (count == 0)
                    return flatLocalPoint;
                Span<RootBend> chain = stackalloc RootBend[count];
                BuildConformChain(ve, chain, out Matrix4x4 toElement, out _, out _);
                return PickCorrection(ve).MultiplyPoint3x4(Bend(flatLocalPoint, chain, toElement, zScale));
            }
        }
    }
}
