// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Runtime.InteropServices;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;
using static Unity.U2D.Physics.Scripting2D;

namespace Unity.U2D.Physics
{
    /// <summary>
    /// The geometry of a closed capsule which can be viewed as two semi-circles connected by a rectangle.
    /// See <see cref="PhysicsBody.CreateShape(CapsuleGeometry, PhysicsShapeDefinition)"/>.
    /// </summary>
    [Serializable]
    [StructLayout(LayoutKind.Sequential)]
    [MovedFrom(autoUpdateAPI: ScriptUpdateConstants.AutoUpdateAPI, sourceNamespace: ScriptUpdateConstants.SourceNamespace, sourceAssembly: ScriptUpdateConstants.SourceAssembly)]
    public record struct CapsuleGeometry
    {
        /// <summary>
        /// Create a default Capsule.
        /// See <see cref="CapsuleGeometry.defaultGeometry"/>.
        /// </summary>
        public CapsuleGeometry()
        {
            m_Center1 = Vector2.up * 0.5f;
            m_Center2 = Vector2.down * 0.5f;
            m_Radius = 0.5f;
        }

        /// <summary>
        /// Get the default Capsule.
        /// </summary>
        public static readonly CapsuleGeometry defaultGeometry = new()
        {
            center1 = Vector2.up * 0.5f,
            center2 = Vector2.down * 0.5f,
            radius = 0.5f
        };

        /// <summary>
        /// Create a Capsule.
        /// </summary>
        /// <param name="center1">The first local center of the capsule end.</param>
        /// <param name="center2">The second local center of the capsule end.</param>
        /// <param name="radius">The radius of the capsule.</param>
        /// <returns>The created geometry.</returns>
        public static CapsuleGeometry Create(Vector2 center1, Vector2 center2, float radius) => new() { center1 = center1, center2 = center2, radius = radius };

        /// <summary>
        /// Create a shape proxy from the geometry.
        /// </summary>
        /// <exception cref="System.ArgumentException">Thrown if the geometry is not valid.</exception>
        public readonly PhysicsShape.ShapeProxy CreateShapeProxy()
        {
            if (isValid)
                return new PhysicsShape.ShapeProxy(this);

            throw new ArgumentException("Geometry is not valid.");
        }

        /// <summary>
        /// Create a shape proxy from the geometry, transformed by the specified transform.
        /// </summary>
        /// <param name="transform">The transform used to position the geometry.</param>
        /// <exception cref="System.ArgumentException">Thrown if the geometry is not valid.</exception>
        public readonly PhysicsShape.ShapeProxy CreateShapeProxy(PhysicsTransform transform)
        {
            if (isValid)
                return new PhysicsShape.ShapeProxy(Transform(transform));

            throw new ArgumentException("Geometry is not valid.");
        }

        /// <summary>
        /// Create a shape proxy from the geometry, transformed by the specified transform.
        /// The maximum absolute value component from the scale will be used to scale the radius when <paramref name="scaleRadius"/> is true.
        /// </summary>
        /// <param name="transform">The transform used to position the geometry.</param>
        /// <param name="scaleRadius">Whether to scale the radius of the shape.</param>
        /// <exception cref="System.ArgumentException">Thrown if the geometry is not valid.</exception>
        public readonly PhysicsShape.ShapeProxy CreateShapeProxy(Matrix4x4 transform, bool scaleRadius)
        {
            if (isValid)
                return new PhysicsShape.ShapeProxy(Transform(transform, scaleRadius));

            throw new ArgumentException("Geometry is not valid.");
        }

        /// <summary>
        /// Creates multiple <see cref="PolygonGeometry"/> from the geometry.
        /// A limit is imposed on small vertex distances so it is recommended that the geometry is scaled appropriately rather than on the returned geometry so geometry is not discarded due to it being invalid.
        /// </summary>
        /// <param name="transform">The transform used to specify where the geometry is positioned.</param>
        /// <param name="curveStride">The curve stride used when creating curves, in radians. Valid range is [<see cref="PhysicsComposer.MinCurveStride"/>, 1.0].</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The created polygon geometry. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public readonly NativeArray<PolygonGeometry> ToPolygons(PhysicsTransform transform, float curveStride = PhysicsComposer.DefaultCurveStride, Allocator allocator = Allocator.Temp) => PhysicsComposer.ToPolygons(this, transform, curveStride, allocator);

        /// <summary>
        /// Whether the geometry describes a capsule that can be used.
        /// </summary>
        /// <remarks>
        /// Both centers must be finite and further apart than <see cref="PhysicsWorld.minEdgeLength"/>, and the radius must be finite and zero or greater.
        /// See <see cref="CapsuleGeometry.areEdgesValid"/> for the center separation on its own.
        /// </remarks>
        public readonly bool isValid => CapsuleGeometry_IsValid(this);

        /// <summary>
        /// Whether <see cref="CapsuleGeometry.center1"/> and <see cref="CapsuleGeometry.center2"/> are far enough apart to form a valid edge.
        /// </summary>
        /// <remarks>
        /// See <see cref="PhysicsWorld.minEdgeLength"/>.
        /// </remarks>
        public readonly bool areEdgesValid => (center2 - center1).sqrMagnitude > PhysicsWorld.minEdgeLength * PhysicsWorld.minEdgeLength;

        /// <summary>
        /// Local center of the first semi-circle.
        /// </summary>
        public Vector2 center1 { readonly get => m_Center1; set => m_Center1 = value; }

        /// <summary>
        /// Local center of the second semi-circle.
        /// </summary>
        public Vector2 center2 { readonly get => m_Center2; set => m_Center2 = value; }

        /// <summary>
        /// The radius of the semi-circles.
        /// </summary>        
        public float radius { readonly get => m_Radius; set => m_Radius = Mathf.Max(0f, value); }

        /// <summary>
        /// Calculate the mass configuration of the geometry.
        /// </summary>
        /// <param name="density">The density to use.</param>
        /// <returns>The calculated mass configuration.</returns>
        public readonly PhysicsBody.MassConfiguration CalculateMassConfiguration(float density = 1.0f) => CapsuleGeometry_CalculateMassConfiguration(this, density);

        /// <summary>
        /// Calculate the AABB of the geometry.
        /// </summary>
        /// <param name="transform">The transform used to specify where the geometry is positioned.</param>
        /// <returns>The bounds of the geometry.</returns>
        public readonly PhysicsAABB CalculateAABB(PhysicsTransform transform) => CapsuleGeometry_CalculateAABB(this, transform);

        /// <summary>
        /// Calculate if a point overlaps the geometry.
        /// </summary>
        /// <param name="point">The point to check.</param>
        /// <returns>If the point overlaps the geometry.</returns>
        public readonly bool OverlapPoint(Vector2 point) => CapsuleGeometry_OverlapPoint(this, point);

        /// <summary>
        /// Calculate the closest point on this geometry to the specified point.
        /// </summary>
        /// <param name="point">The point to check.</param>
        /// <returns>The closest point on the geometry to the specified point.</returns>
        public readonly Vector2 ClosestPoint(Vector2 point) => CapsuleGeometry_ClosestPoint(this, point);

        /// <summary>
        /// Calculate if a world ray intersects the geometry.
        /// See <see cref="PhysicsQuery.CastResult"/>.
        /// </summary>
        /// <param name="castRayInput">The configuration of the ray to cast.</param>
        /// <returns>The results of the intersection test.</returns>
        public readonly PhysicsQuery.CastResult CastRay(PhysicsQuery.CastRayInput castRayInput) => CapsuleGeometry_CastRay(this, castRayInput);

        /// <summary>
        /// Calculate if a cast shape intersects the geometry.
        /// Initially touching shapes are treated as a miss. You should check for overlap first if initial overlap is required.
        /// See <see cref="PhysicsQuery.CastShapeInput"/> and <see cref="PhysicsQuery.CastResult"/>.
        /// </summary>
        /// <param name="input">The cast shape input used to check for intersection.</param>
        /// <returns>The results of the intersection test.</returns>
        public readonly PhysicsQuery.CastResult CastShape(PhysicsQuery.CastShapeInput input) => CapsuleGeometry_CastShape(this, input);

        /// <summary>
        /// Check the intersection between this geometry and another.
        /// </summary>
        /// <param name="transform">The transform used to specify where this geometry is positioned.</param>
        /// <param name="otherGeometry">The other geometry used to check intersection against.</param>
        /// <param name="otherTransform">The transform used to specify where the other geometry is positioned.</param>
        /// <returns>The contact manifold fully detailing the intersection. Its normal points from this geometry to the other, and its points are listed in the same order.</returns>
        public readonly PhysicsShape.ContactManifold Intersect(PhysicsTransform transform, CircleGeometry otherGeometry, PhysicsTransform otherTransform) => PhysicsQuery.CapsuleAndCircle(this, transform, otherGeometry, otherTransform);

        /// <summary>
        /// Check the intersection between this geometry and another.
        /// </summary>
        /// <param name="transform">The transform used to specify where this geometry is positioned.</param>
        /// <param name="otherGeometry">The other geometry used to check intersection against.</param>
        /// <param name="otherTransform">The transform used to specify where the other geometry is positioned.</param>
        /// <returns>The contact manifold fully detailing the intersection. Its normal points from this geometry to the other, and its points are listed in the same order.</returns>
        public readonly PhysicsShape.ContactManifold Intersect(PhysicsTransform transform, CapsuleGeometry otherGeometry, PhysicsTransform otherTransform) => PhysicsQuery.CapsuleAndCapsule(this, transform, otherGeometry, otherTransform);

        /// <summary>
        /// Check the intersection between this geometry and another.
        /// </summary>
        /// <param name="transform">The transform used to specify where this geometry is positioned.</param>
        /// <param name="otherGeometry">The other geometry used to check intersection against.</param>
        /// <param name="otherTransform">The transform used to specify where the other geometry is positioned.</param>
        /// <returns>The contact manifold fully detailing the intersection. Its normal points from this geometry to the other, and its points are listed in the same order.</returns>
        public readonly PhysicsShape.ContactManifold Intersect(PhysicsTransform transform, PolygonGeometry otherGeometry, PhysicsTransform otherTransform) => PhysicsQuery.CapsuleAndPolygon(this, transform, otherGeometry, otherTransform);

        /// <summary>
        /// Check the intersection between this geometry and another.
        /// </summary>
        /// <param name="transform">The transform used to specify where this geometry is positioned.</param>
        /// <param name="otherGeometry">The other geometry used to check intersection against.</param>
        /// <param name="otherTransform">The transform used to specify where the other geometry is positioned.</param>
        /// <returns>The contact manifold fully detailing the intersection. Its normal points from this geometry to the other, and its points are listed in the same order.</returns>
        public readonly PhysicsShape.ContactManifold Intersect(PhysicsTransform transform, SegmentGeometry otherGeometry, PhysicsTransform otherTransform) => PhysicsQuery.CapsuleAndSegment(this, transform, otherGeometry, otherTransform);

        /// <summary>
        /// Transform the geometry.
        /// </summary>
        /// <param name="transform">The geometry to transform with.</param>
        /// <returns>The transformed geometry.</returns>
        public readonly CapsuleGeometry Transform(PhysicsTransform transform)
        {
            return new CapsuleGeometry
            {
                center1 = transform.TransformPoint(center1),
                center2 = transform.TransformPoint(center2),
                radius = radius
            };
        }

        /// <summary>
        /// Inverse-Transform the geometry.
        /// </summary>
        /// <param name="transform">The geometry to transform with.</param>
        /// <returns>The inverse-transformed geometry.</returns>
        public readonly CapsuleGeometry InverseTransform(PhysicsTransform transform)
        {
            return new CapsuleGeometry
            {
                center1 = transform.InverseTransformPoint(center1),
                center2 = transform.InverseTransformPoint(center2),
                radius = radius
            };
        }

        /// <summary>
        /// Transform the geometry.
        /// The maximum absolute value component from the scale will be used to scale the <see cref="CapsuleGeometry.radius"/>.
        /// </summary>
        /// <param name="transform">The transform to be used on the geometry.</param>
        /// <param name="scaleRadius">Whether to scale the radius of the shape.</param>
        /// <returns>The transformed geometry.</returns>
        public readonly CapsuleGeometry Transform(Matrix4x4 transform, bool scaleRadius)
        {
            return new CapsuleGeometry
            {
                center1 = transform.MultiplyPoint3x4(center1),
                center2 = transform.MultiplyPoint3x4(center2),
                radius = scaleRadius ? PhysicsMath.MaxAbsComponent((Vector2)transform.lossyScale) * radius : radius
            };
        }

        /// <summary>
        /// Inverse-Transform the geometry.
        /// The maximum (minimum in the inverse) absolute value component from the scale will be used to scale the <see cref="CapsuleGeometry.radius"/>.
        /// </summary>
        /// <param name="transform">The transform to be used on the geometry.</param>
        /// <param name="scaleRadius">Whether to scale the radius of the shape.</param>
        /// <returns>The inverse-transformed geometry.</returns>
        public readonly CapsuleGeometry InverseTransform(Matrix4x4 transform, bool scaleRadius)
        {
            transform = transform.inverse;

            return new CapsuleGeometry
            {
                center1 = transform.MultiplyPoint3x4(center1),
                center2 = transform.MultiplyPoint3x4(center2),
                radius = scaleRadius ? PhysicsMath.MinAbsComponent((Vector2)transform.lossyScale) * radius : radius
            };
        }

        /// <summary>
        /// Transform a batch of geometry in place.
        /// </summary>
        /// <param name="geometry">The geometry to transform in place.</param>
        /// <param name="transform">The transform to apply.</param>
        public static void Transform(Span<CapsuleGeometry> geometry, PhysicsTransform transform)
        {
            for (var i = 0; i < geometry.Length; ++i)
                geometry[i] = geometry[i].Transform(transform);
        }

        /// <summary>
        /// Inverse-Transform a batch of geometry in place.
        /// </summary>
        /// <param name="geometry">The geometry to inverse-transform in place.</param>
        /// <param name="transform">The transform to apply.</param>
        public static void InverseTransform(Span<CapsuleGeometry> geometry, PhysicsTransform transform)
        {
            for (var i = 0; i < geometry.Length; ++i)
                geometry[i] = geometry[i].InverseTransform(transform);
        }

        /// <summary>
        /// Transform a batch of geometry in place.
        /// The maximum absolute value component from the scale will be used to scale the <see cref="CapsuleGeometry.radius"/>.
        /// </summary>
        /// <param name="geometry">The geometry to transform in place.</param>
        /// <param name="transform">The transform to apply.</param>
        /// <param name="scaleRadius">Whether to scale the radius of the shape.</param>
        public static void Transform(Span<CapsuleGeometry> geometry, Matrix4x4 transform, bool scaleRadius)
        {
            for (var i = 0; i < geometry.Length; ++i)
                geometry[i] = geometry[i].Transform(transform, scaleRadius);
        }

        /// <summary>
        /// Inverse-Transform a batch of geometry in place.
        /// The minimum absolute value component from the inverted scale will be used to scale the <see cref="CapsuleGeometry.radius"/>.
        /// </summary>
        /// <param name="geometry">The geometry to inverse-transform in place.</param>
        /// <param name="transform">The transform to apply.</param>
        /// <param name="scaleRadius">Whether to scale the radius of the shape.</param>
        public static void InverseTransform(Span<CapsuleGeometry> geometry, Matrix4x4 transform, bool scaleRadius)
        {
            for (var i = 0; i < geometry.Length; ++i)
                geometry[i] = geometry[i].InverseTransform(transform, scaleRadius);
        }

        /// <summary>
        /// Repair the capsule so that it can be used.
        /// </summary>
        /// <remarks>
        /// The radius is clamped to zero or greater.
        /// When the two centers are further apart than <see cref="PhysicsWorld.minEdgeLength"/> they are left as they are, otherwise both are replaced with the shortest axis that can still be used.
        /// That replacement keeps the direction between the two centers, or points up when they are identical, because a capsule with no length would behave as a circle instead.
        /// It does not preserve the original position: a capsule repaired this way is centered on the origin.
        /// A non-finite center or radius is not always repaired and can be returned unchanged, so check <see cref="CapsuleGeometry.isValid"/> when those values might not be finite.
        /// </remarks>
        /// <returns>The repaired capsule. See <see cref="CapsuleGeometry.isValid"/>.</returns>
        public readonly CapsuleGeometry Validate() => CapsuleGeometry_Validate(this);

        /// <undoc/>
        public static implicit operator PhysicsShape.ShapeProxy(CapsuleGeometry geometry) => geometry.CreateShapeProxy();

        /// <undoc/>
        public override readonly string ToString() => $"center1={m_Center1}, center2={m_Center2}, radius={m_Radius}";

        #region Internal

        [SerializeField] Vector2 m_Center1;
        [SerializeField] Vector2 m_Center2;
        [SerializeField] [Min(0.0f)] float m_Radius;

        #endregion
    }
}
