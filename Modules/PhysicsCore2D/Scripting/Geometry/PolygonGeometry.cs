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
    /// The geometry of a closed convex polygon.
    ///
    /// The geometry has a fixed maximum number of vertices as defined by the constant <see cref="PhysicsConstants.MaxPolygonVertices"/>.
    /// Polygon regions that require a larger quantity of vertices or are concave are defined by multiple polygon geometry using the <see cref="PhysicsComposer"/> or the <see cref="PolygonGeometry.CreatePolygons(ReadOnlySpan{Vector2}, PhysicsTransform, Vector2, Allocator)"/> utility.
    /// 
    /// See <see cref="PhysicsBody.CreateShape(PolygonGeometry, PhysicsShapeDefinition)"/>.
    /// </summary>
    [Serializable]
    [StructLayout(LayoutKind.Sequential)]
    [MovedFrom(autoUpdateAPI: ScriptUpdateConstants.AutoUpdateAPI, sourceNamespace: ScriptUpdateConstants.SourceNamespace, sourceAssembly: ScriptUpdateConstants.SourceAssembly)]
    public record struct PolygonGeometry
    {
        /// <summary>
        /// Create a default Polygon.
        /// See <see cref="PolygonGeometry.defaultGeometry"/>.
        /// </summary>
        public PolygonGeometry()
        {
            vertices = new PhysicsShape.ShapeArray
            {
                vertex0 = new Vector2(-0.5f, -0.5f),
                vertex1 = new Vector2(0.5f, -0.5f),
                vertex2 = new Vector2(0.5f, 0.5f),
                vertex3 = new Vector2(-0.5f, 0.5f)
            };

            normals = new PhysicsShape.ShapeArray
            {
                vertex0 = Vector2.down,
                vertex1 = Vector2.right,
                vertex2 = Vector2.up,
                vertex3 = Vector2.left
            };

            m_Count = 4;
            m_Centroid = Vector2.zero;
            m_Radius = 0f;
        }

        /// <summary>
        /// Get the default Polygon.
        /// </summary>
        public static readonly PolygonGeometry defaultGeometry = CreateBox(Vector2.one);

        /// <summary>
        /// Create a Polygon as a four-sided box.
        /// </summary>
        /// <param name="size">The full size of the box.</param>
        /// <param name="radius">The radius to use.</param>
        /// <param name="inscribe">When true, the specified size will be inclusive of the specified radius. If true, a warning will be produced if the radius is greater-than or equal-to twice the specified size.</param>
        /// <returns>The created geometry.</returns>
        public static PolygonGeometry CreateBox(Vector2 size, float radius = 0.0f, bool inscribe = false) => PolygonGeometry_CreateBox(size, radius, PhysicsTransform.identity, inscribe);

        /// <summary>
        /// Create multiple <see cref="PolygonGeometry"/> from a set of vertices.
        /// The vertices are assumed to produce a closed loop but can describe a concave shape if required.
        /// There must be at least 3 vertices.
        /// A limit is imposed on small vertex distances so be aware that this overload uses a vertex scale of <see cref="Vector2.one"/> so consider using the overload which allows you to increase this if required.
        /// </summary>
        /// <param name="vertices">The vertices to create the polygons from.</param>
        /// <param name="transform">The transform used to specify where the geometry is positioned.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The created polygon geometry. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public static NativeArray<PolygonGeometry> CreatePolygons(ReadOnlySpan<Vector2> vertices, PhysicsTransform transform, Allocator allocator = Unity.Collections.Allocator.Temp) => CreatePolygons(vertices, transform, vertexScale: Vector2.one, radius: 0.0f, useDelaunay: true, allocator);

        /// <summary>
        /// Create multiple <see cref="PolygonGeometry"/> from a set of vertices.
        /// The vertices are assumed to produce a closed loop but can describe a concave shape if required.
        /// There must be at least 3 vertices.
        /// A limit is imposed on small vertex distances so it is recommended that scaling is applied here rather than on the returned geometry so geometry is not discarded due to it being invalid.
        /// </summary>
        /// <param name="vertices">The vertices to create the polygons from.</param>
        /// <param name="transform">The transform used to specify where the geometry is positioned.</param>
        /// <param name="vertexScale">The scaling to be applied to the vertices.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The created polygon geometry. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public static NativeArray<PolygonGeometry> CreatePolygons(ReadOnlySpan<Vector2> vertices, PhysicsTransform transform, Vector2 vertexScale, Allocator allocator = Unity.Collections.Allocator.Temp) => CreatePolygons(vertices, transform, vertexScale, radius: 0.0f, useDelaunay: true, allocator);

        /// <summary>
        /// Create multiple <see cref="PolygonGeometry"/> from a set of vertices.
        /// The vertices are assumed to produce a closed loop but can describe a concave shape if required.
        /// There must be at least 3 vertices.
        /// A limit is imposed on small vertex distances so it is recommended that scaling is applied here rather than on the returned geometry so geometry is not discarded due to it being invalid.
        /// </summary>
        /// <param name="vertices">The vertices to create the polygons from.</param>
        /// <param name="transform">The transform used to specify where the geometry is positioned.</param>
        /// <param name="vertexScale">The scaling to be applied to the vertices.</param>
        /// <param name="radius">The radius to apply to all generated polygons. Note that this will likely mean that the same polygon region defined by the vertices will not match.</param>
        /// <param name="useDelaunay">Whether Delaunay tessellation will be used.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The created polygon geometry. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public static NativeArray<PolygonGeometry> CreatePolygons(ReadOnlySpan<Vector2> vertices, PhysicsTransform transform, Vector2 vertexScale, float radius, bool useDelaunay = true, Allocator allocator = Unity.Collections.Allocator.Temp) => PolygonGeometry_CreatePolygons(vertices, transform, vertexScale, radius, useDelaunay, allocator).ToNativeArray<PolygonGeometry>();

        /// <summary>
        /// Create a Polygon as a four-sided box.
        /// </summary>
        /// <param name="size">The full size of the box.</param>
        /// <param name="radius">The radius to use.</param>
        /// <param name="transform">The transform used to specify where the geometry is positioned.</param>
        /// <param name="inscribe">When true, the specified size will be inclusive of the specified radius. If true, a warning will be produced if the radius is greater-than or equal-to twice the specified size.</param>
        /// <returns>The created geometry.</returns>
        public static PolygonGeometry CreateBox(Vector2 size, float radius, PhysicsTransform transform, bool inscribe = false) => PolygonGeometry_CreateBox(size, radius, transform, inscribe);

        /// <summary>
        /// Create a Polygon from the specified vertices.
        /// The number of vertices must be in the range 3 to <see cref="PhysicsConstants.MaxPolygonVertices"/>.
        /// </summary>
        /// <param name="vertices">The vertices to use.</param>
        /// <param name="radius">The radius to use.</param>
        /// <returns>The created geometry.</returns>
        public static PolygonGeometry Create(ReadOnlySpan<Vector2> vertices, float radius = 0.0f) => PolygonGeometry_Create_WithPhysicsTransform(vertices, radius, PhysicsTransform.identity);

        /// <summary>
        /// Create a Polygon from the specified vertices.
        /// The number of vertices must be in the range 3 to <see cref="PhysicsConstants.MaxPolygonVertices"/>.
        /// </summary>
        /// <param name="vertices">The vertices to use.</param>
        /// <param name="radius">The radius to use.</param>
        /// <param name="transform">The transform used to specify where the geometry is positioned.</param>
        /// <returns>The created geometry.</returns>
        public static PolygonGeometry Create(ReadOnlySpan<Vector2> vertices, float radius, PhysicsTransform transform) => PolygonGeometry_Create_WithPhysicsTransform(vertices, radius, transform);

        /// <summary>
        /// Create a Polygon from the specified vertices.
        /// The number of vertices must be in the range 3 to <see cref="PhysicsConstants.MaxPolygonVertices"/>.
        /// </summary>
        /// <param name="vertices">The vertices to use.</param>
        /// <param name="radius">The radius to use.</param>
        /// <param name="transform">The transform used to specify where the geometry is positioned.</param>
        /// <returns>The created geometry.</returns>
        public static PolygonGeometry Create(ReadOnlySpan<Vector2> vertices, float radius, Matrix4x4 transform) => PolygonGeometry_Create_WithMatrix(vertices, radius, transform);

        /// <summary>
        /// Create a Polygon from the specified convex hull.
        /// </summary>
        /// <param name="convexHull">The convex hull to create the polygon from.</param>
        /// <param name="radius">The radius to use.</param>
        /// <returns>The created geometry.</returns>
        public static PolygonGeometry Create(ref ConvexHull convexHull, float radius) => new PolygonGeometry
        {
            vertices = convexHull.vertices,
            count = convexHull.count,
            radius = radius

        }.Validate();

        /// <summary>
        /// Creates a regular polygon, one with every side the same length and every angle the same, from a number of sides and the distance from its center to each vertex.
        /// Before the transform is applied, the polygon is centered on the origin with one edge lying flat along the bottom, so a triangle points up and a four-sided polygon is an axis-aligned square.
        /// Use it for an equilateral triangle, a hexagon or any other evenly shaped polygon, rather than calculating each vertex yourself and creating the polygon from them.
        /// </summary>
        /// <remarks>
        /// The size and the transform position are in the same local space and length units as the vertices of any other polygon.
        /// The size is the same in every direction, so for a rectangle with a different width and height, use <see cref="PolygonGeometry.CreateBox(Vector2, float, PhysicsTransform, bool)"/> instead.
        ///
        /// A polygon keeps a vertex only when it lies further than <see cref="PhysicsWorld.minPolygonCollinearDistance"/> from the line between its two neighbors.
        /// The more sides the polygon has, the closer each vertex lies to that line, so the smallest size allowed grows with the number of sides.
        /// A size at or below that smallest size throws, rather than returning a polygon with fewer vertices than requested.
        /// </remarks>
        /// <param name="sides">The number of sides, which is also the number of vertices, from 3 to <see cref="PhysicsConstants.MaxPolygonVertices"/>.</param>
        /// <param name="size">The distance from the center of the polygon to each vertex. Must be finite and large enough to keep every vertex.</param>
        /// <param name="radius">The radius that rounds the corners of the polygon. Zero gives sharp corners. Must be finite and zero or greater.</param>
        /// <param name="transform">The position and rotation applied to the polygon, which moves its center away from the origin and turns it.</param>
        /// <returns>The created polygon, with the requested number of vertices.</returns>
        /// <exception cref="System.ArgumentOutOfRangeException">Thrown when the number of sides is outside the range 3 to <see cref="PhysicsConstants.MaxPolygonVertices"/>, when the size is not finite or is too small to keep every vertex, or when the radius is not finite or is less than zero.</exception>
        /// <exception cref="System.ArgumentException">Thrown when the transform is not valid. See <see cref="PhysicsTransform.isValid"/>.</exception>
        public static PolygonGeometry CreateRegularPolygon(int sides, float size, float radius, PhysicsTransform transform)
        {
            if (sides < 3 || sides > PhysicsConstants.MaxPolygonVertices)
                throw new ArgumentOutOfRangeException(nameof(sides), sides, $"The number of sides must be from 3 to {PhysicsConstants.MaxPolygonVertices}.");

            if (!float.IsFinite(size))
                throw new ArgumentOutOfRangeException(nameof(size), size, "The size must be finite.");

            if (!float.IsFinite(radius) || radius < 0.0f)
                throw new ArgumentOutOfRangeException(nameof(radius), radius, "The radius must be finite and zero or greater.");

            if (!transform.isValid)
                throw new ArgumentException("The transform is not valid.", nameof(transform));

            // The first vertex starts half a step past straight down, so the edge between the last and first vertices lies flat along the bottom.
            var pi = PhysicsMath.PI;
            var startAngle = -0.5f * pi + pi / sides;
            var stepAngle = PhysicsMath.TAU / sides;

            // A vertex lies size * (1 - cos(stepAngle)) from the line between its neighbors, and creating the polygon drops any vertex no further away than the collinear distance.
            // Rejecting that size here throws a clear error, rather than returning a polygon with fewer vertices than requested.
            var minimumSize = PhysicsWorld.minPolygonCollinearDistance / (1.0f - PhysicsMath.CosSin(stepAngle).x);
            if (size <= minimumSize)
                throw new ArgumentOutOfRangeException(nameof(size), size, $"The size must be greater than {minimumSize} to keep all {sides} vertices.");

            Span<Vector2> polygonVertices = stackalloc Vector2[sides];

            for (var i = 0; i < sides; ++i)
                polygonVertices[i] = PhysicsMath.CosSin(startAngle + stepAngle * i) * size;

            return Create(polygonVertices, radius, transform);
        }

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
        /// Whether the geometry describes a polygon that can be used.
        /// </summary>
        /// <remarks>
        /// The vertex count must be from 3 to <see cref="PhysicsConstants.MaxPolygonVertices"/>, the radius must be finite and zero or greater, and the centroid, every vertex and every normal must be finite.
        /// The vertices must also form a convex hull that keeps every one of them, so a vertex that would be welded away or dropped makes the geometry invalid.
        /// See <see cref="PolygonGeometry.areEdgesValid"/> for the rules that decide which vertices survive.
        /// </remarks>
        public readonly bool isValid => PolygonGeometry_IsValid(this);

        /// <summary>
        /// Whether every edge of this polygon is far enough apart and no three consecutive vertices are collinear, matching the rules applied when building a polygon from vertices.
        /// </summary>
        /// <remarks>
        /// See <see cref="PhysicsWorld.minPolygonEdgeLength"/> and <see cref="PhysicsWorld.minPolygonCollinearDistance"/>.
        /// </remarks>
        public readonly bool areEdgesValid
        {
            get
            {
                // Mirrors the welding and collinear-removal rules Box2D's b2ComputeHull/b2ValidateHull apply when building a polygon from vertices.

                // Fewer than three vertices cannot describe a polygon at all, which is what a failed create returns, so report that rather than taking a span of it.
                if (m_Count < 3)
                    return false;

                var vertexSpan = AsReadOnlySpan();
                var minEdgeLengthSqr = PhysicsWorld.minPolygonEdgeLength * PhysicsWorld.minPolygonEdgeLength;

                // Reject any edge shorter than the weld threshold the hull builder would merge into one vertex.
                for (var i = 0; i < vertexSpan.Length; i++)
                {
                    var next = (i + 1) % vertexSpan.Length;
                    if ((vertexSpan[next] - vertexSpan[i]).sqrMagnitude <= minEdgeLengthSqr)
                        return false;
                }

                var minCollinearDistance = PhysicsWorld.minPolygonCollinearDistance;

                // Reject any vertex too close to the line through its neighbors, the same collinear points the hull builder would strip out.
                for (var i = 0; i < vertexSpan.Length; i++)
                {
                    var next = (i + 1) % vertexSpan.Length;
                    var afterNext = (i + 2) % vertexSpan.Length;

                    var p1 = vertexSpan[i];
                    var p2 = vertexSpan[next];
                    var p3 = vertexSpan[afterNext];

                    // The perpendicular distance of p2 from the line p1-p3, via the 2D cross product of the offset to p2 and the unit edge direction.
                    // The magnitude is taken because the vertices can wind either way, which only flips the sign, and the winding itself is not what this reports on.
                    var edge = (p3 - p1).normalized;
                    var perpendicularDistance = Mathf.Abs((p2.x - p1.x) * edge.y - (p2.y - p1.y) * edge.x);
                    if (perpendicularDistance <= minCollinearDistance)
                        return false;
                }

                return true;
            }
        }

        /// <summary>
        /// Insert a vertex into the geometry returning a new geometry with updated normals and centroid.
        /// </summary>
        /// <param name="geometry">The geometry to adjust.</param>
        /// <param name="index">The vertex index to insert at.</param>
        /// <param name="vertex">The vertex to insert.</param>
        /// <returns>The new geometry with the inserted vertex.</returns>
        /// <exception cref="System.ArgumentOutOfRangeException">Thrown if the vertex count is already at maximum or the index is out of range. <see cref="PhysicsConstants.MaxPolygonVertices"/>.</exception>
        public static PolygonGeometry InsertVertex(PolygonGeometry geometry, int index, Vector2 vertex)
        {
            // Validate.
            if (geometry.count == PhysicsConstants.MaxPolygonVertices || index < 0 || index >= geometry.count)
                throw new ArgumentOutOfRangeException(nameof(index), "Invalid index.");

            // Adjust the vertices.
            geometry.count++;
            ref var vertices = ref geometry.vertices;
            for (var i = geometry.count - 1; i > index; --i)
            {
                vertices[i] = vertices[i - 1];
            }
            vertices[index] = vertex;

            // Create the new validated geometry.
            return geometry.Validate();
        }

        /// <summary>
        /// Delete a vertex from the geometry returning a new geometry with updated normals and centroid.
        /// </summary>
        /// <param name="geometry">The geometry to adjust.</param>
        /// <param name="index">The vertex index to delete.</param>
        /// <returns>The new geometry with the deleted vertex.</returns>
        /// <exception cref="System.ArgumentOutOfRangeException"></exception>
        public static PolygonGeometry DeleteVertex(PolygonGeometry geometry, int index)
        {
            // Validate.
            if (geometry.count == 3 || index < 0 || index >= geometry.count)
                throw new ArgumentOutOfRangeException(nameof(index), "Invalid index.");

            // Adjust the vertices.
            --geometry.count;
            ref var vertices = ref geometry.vertices;
            for (var i = index; i < geometry.count; ++i)
            {
                vertices[i] = vertices[i + 1];
            }

            // Create the new validated geometry.
            return geometry.Validate();
        }

        /// <summary>
        /// The geometry vertices stored in a <see cref="PhysicsShape.ShapeArray"/>.
        /// </summary>
        /// <remarks>
        /// This is exposed directly as a field rather than a property as it is extremely unlikely to ever change and causes issues when changing values as a property.
        /// </remarks>
        public PhysicsShape.ShapeArray vertices;

        /// <summary>
        /// The geometry normal stored in a <see cref="PhysicsShape.ShapeArray"/>.
        /// </summary>
        /// <remarks>
        /// This is exposed directly as a field rather than a property as it is extremely unlikely to ever change and causes usability issues as a property.
        /// </remarks>
        public PhysicsShape.ShapeArray normals;

        /// <summary>
        /// The centroid of the polygon.
        /// </summary>
        public Vector2 centroid { readonly get => m_Centroid; set => m_Centroid = value; }

        /// <summary>
        /// The external radius for rounded polygons.
        /// </summary>
        public float radius { readonly get => m_Radius; set => m_Radius = Mathf.Max(0f, value); }

        /// <summary>
        /// The number of polygon vertices.
        /// </summary>
        public int count { readonly get => m_Count; set => m_Count = Mathf.Clamp(value, 3, PhysicsConstants.MaxPolygonVertices); }

        /// <summary>
        /// Get the polygon vertices as a span.
        /// </summary>
        /// <returns>The span representing the vertices in the geometry.</returns>
        public Span<Vector2> AsSpan() => vertices.AsSpan(m_Count);

        /// <summary>
        /// Get the polygon vertices as a read-only span.
        /// </summary>
        /// <returns>The read-only span representing the vertices in the geometry.</returns>
        public readonly ReadOnlySpan<Vector2> AsReadOnlySpan() => vertices.AsReadOnlySpan(m_Count);

        /// <summary>
        /// Rebuild the polygon from its vertices.
        /// </summary>
        /// <remarks>
        /// The normals and the centroid are calculated from the vertices, replacing whatever they were set to, and the radius is kept as it is.
        /// They must still be finite to begin with, along with the radius and every vertex, because a non-finite value stops the rebuild rather than being replaced.
        /// The vertices are replaced by the convex hull of themselves, so a vertex that is concave, duplicated or too close to its neighbor is welded away or dropped.
        /// The result can therefore have fewer vertices than the geometry it was rebuilt from.
        /// </remarks>
        /// <returns>The rebuilt polygon, or an empty geometry when it cannot be rebuilt. See <see cref="PolygonGeometry.isValid"/>.</returns>
        public readonly PolygonGeometry Validate() => PolygonGeometry_Validate(this);

        /// <summary>
        /// Calculate the mass configuration of the geometry.
        /// </summary>
        /// <param name="density">The density to use.</param>
        /// <returns>The calculated mass configuration.</returns>
        public readonly PhysicsBody.MassConfiguration CalculateMassConfiguration(float density = 1.0f) => PolygonGeometry_CalculateMassConfiguration(this, density);

        /// <summary>
        /// Calculate the AABB of the geometry.
        /// </summary>
        /// <param name="transform">The transform used to specify where the geometry is positioned.</param>
        /// <returns>The bounds of the geometry.</returns>
        public readonly PhysicsAABB CalculateAABB(PhysicsTransform transform) => PolygonGeometry_CalculateAABB(this, transform);

        /// <summary>
        /// Calculate if a point overlaps the geometry.
        /// </summary>
        /// <param name="point">The point to check.</param>
        /// <returns>If the point overlaps the geometry.</returns>
        public readonly bool OverlapPoint(Vector2 point) => PolygonGeometry_OverlapPoint(this, point);

        /// <summary>
        /// Calculate the closest point on this geometry to the specified point.
        /// </summary>
        /// <param name="point">The point to check.</param>
        /// <returns>The closest point on the geometry to the specified point.</returns>
        public readonly Vector2 ClosestPoint(Vector2 point) => PolygonGeometry_ClosestPoint(this, point);

        /// <summary>
        /// Calculate if a world ray intersects the geometry.
        /// See <see cref="PhysicsQuery.CastResult"/>.
        /// </summary>
        /// <param name="castRayInput">The configuration of the ray to cast.</param>
        /// <returns>The results of the intersection test.</returns>
        public readonly PhysicsQuery.CastResult CastRay(PhysicsQuery.CastRayInput castRayInput) => PolygonGeometry_CastRay(this, castRayInput);

        /// <summary>
        /// Calculate if a cast shape intersects the geometry.
        /// Initially touching shapes are treated as a miss. You should check for overlap first if initial overlap is required.
        /// See <see cref="PhysicsQuery.CastShapeInput"/> and <see cref="PhysicsQuery.CastResult"/>.
        /// </summary>
        /// <param name="input">The cast shape input used to check for intersection.</param>
        /// <returns>The results of the intersection test.</returns>
        public readonly PhysicsQuery.CastResult CastShape(PhysicsQuery.CastShapeInput input) => PolygonGeometry_CastShape(this, input);

        /// <summary>
        /// Check the intersection between this geometry and another.
        /// </summary>
        /// <param name="transform">The transform used to specify where this geometry is positioned.</param>
        /// <param name="otherGeometry">The other geometry used to check intersection against.</param>
        /// <param name="otherTransform">The transform used to specify where the other geometry is positioned.</param>
        /// <returns>The contact manifold fully detailing the intersection. Its normal points from this geometry to the other, and its points are listed in the same order.</returns>
        public readonly PhysicsShape.ContactManifold Intersect(PhysicsTransform transform, CircleGeometry otherGeometry, PhysicsTransform otherTransform) => PhysicsQuery.PolygonAndCircle(this, transform, otherGeometry, otherTransform);

        /// <summary>
        /// Check the intersection between this geometry and another.
        /// </summary>
        /// <param name="transform">The transform used to specify where this geometry is positioned.</param>
        /// <param name="otherGeometry">The other geometry used to check intersection against.</param>
        /// <param name="otherTransform">The transform used to specify where the other geometry is positioned.</param>
        /// <returns>The contact manifold fully detailing the intersection. Its normal points from this geometry to the other, and its points are listed in the same order.</returns>
        public readonly PhysicsShape.ContactManifold Intersect(PhysicsTransform transform, CapsuleGeometry otherGeometry, PhysicsTransform otherTransform) => PhysicsQuery.PolygonAndCapsule(this, transform, otherGeometry, otherTransform);

        /// <summary>
        /// Check the intersection between this geometry and another.
        /// </summary>
        /// <param name="transform">The transform used to specify where this geometry is positioned.</param>
        /// <param name="otherGeometry">The other geometry used to check intersection against.</param>
        /// <param name="otherTransform">The transform used to specify where the other geometry is positioned.</param>
        /// <returns>The contact manifold fully detailing the intersection. Its normal points from this geometry to the other, and its points are listed in the same order.</returns>
        public readonly PhysicsShape.ContactManifold Intersect(PhysicsTransform transform, PolygonGeometry otherGeometry, PhysicsTransform otherTransform) => PhysicsQuery.PolygonAndPolygon(this, transform, otherGeometry, otherTransform);

        /// <summary>
        /// Check the intersection between this geometry and another.
        /// </summary>
        /// <param name="transform">The transform used to specify where this geometry is positioned.</param>
        /// <param name="otherGeometry">The other geometry used to check intersection against.</param>
        /// <param name="otherTransform">The transform used to specify where the other geometry is positioned.</param>
        /// <returns>The contact manifold fully detailing the intersection. Its normal points from this geometry to the other, and its points are listed in the same order.</returns>
        public readonly PhysicsShape.ContactManifold Intersect(PhysicsTransform transform, SegmentGeometry otherGeometry, PhysicsTransform otherTransform) => PhysicsQuery.PolygonAndSegment(this, transform, otherGeometry, otherTransform);

        /// <summary>
        /// Transform the specified geometry.
        /// </summary>
        /// <param name="transform">The transform used to specify where the geometry is positioned.</param>
        /// <returns>The transformed geometry.</returns>
        public readonly PolygonGeometry Transform(PhysicsTransform transform) => PolygonGeometry_Transform_WithPhysicsTransform(this, transform);

        /// <summary>
        /// Inverse-Transform the geometry.
        /// </summary>
        /// <param name="transform">The geometry to transform with.</param>
        /// <returns>The inverse-transformed geometry.</returns>
        public readonly PolygonGeometry InverseTransform(PhysicsTransform transform) => PolygonGeometry_InverseTransform_WithPhysicsTransform(this, transform);

        /// <summary>
        /// Transform the specified geometry.
        /// The maximum absolute value component from the scale will be used to scale the <see cref="PolygonGeometry.radius"/>.
        /// </summary>
        /// <param name="transform">The transform used to specify where the geometry is positioned.</param>
        /// <param name="scaleRadius">Whether to scale the radius of the shape.</param>
        /// <returns>The transformed geometry.</returns>
        public readonly PolygonGeometry Transform(Matrix4x4 transform, bool scaleRadius) => PolygonGeometry_Transform_WithMatrix(this, transform, scaleRadius);

        /// <summary>
        /// Inverse-Transform the geometry.
        /// The maximum (minimum in the inverse) absolute value component from the scale will be used to scale the <see cref="PolygonGeometry.radius"/>.
        /// </summary>
        /// <param name="transform">The transform to be used on the geometry.</param>
        /// <param name="scaleRadius">Whether to scale the radius of the shape.</param>
        /// <returns>The inverse-transformed geometry.</returns>
        public readonly PolygonGeometry InverseTransform(Matrix4x4 transform, bool scaleRadius) => PolygonGeometry_InverseTransform_WithMatrix(this, transform, scaleRadius);

        /// <summary>
        /// Transform a batch of geometry in place.
        /// A transform that degenerates the geometry hull writes an invalid (zero-vertex) polygon in its place.
        /// </summary>
        /// <param name="geometry">The geometry to transform in place.</param>
        /// <param name="transform">The transform to apply.</param>
        public static void Transform(Span<PolygonGeometry> geometry, PhysicsTransform transform) => PolygonGeometry_TransformSpan_WithPhysicsTransform(geometry, transform);

        /// <summary>
        /// Inverse-Transform a batch of geometry in place.
        /// A transform that degenerates the geometry hull writes an invalid (zero-vertex) polygon in its place.
        /// </summary>
        /// <param name="geometry">The geometry to inverse-transform in place.</param>
        /// <param name="transform">The transform to apply.</param>
        public static void InverseTransform(Span<PolygonGeometry> geometry, PhysicsTransform transform) => PolygonGeometry_InverseTransformSpan_WithPhysicsTransform(geometry, transform);

        /// <summary>
        /// Transform a batch of geometry in place.
        /// The maximum absolute value component from the scale will be used to scale each <see cref="PolygonGeometry.radius"/>.
        /// A transform that degenerates the geometry hull writes an invalid (zero-vertex) polygon in its place.
        /// </summary>
        /// <param name="geometry">The geometry to transform in place.</param>
        /// <param name="transform">The transform to apply.</param>
        /// <param name="scaleRadius">Whether to scale the radius of the shape.</param>
        public static void Transform(Span<PolygonGeometry> geometry, Matrix4x4 transform, bool scaleRadius) => PolygonGeometry_TransformSpan_WithMatrix(geometry, transform, scaleRadius);

        /// <summary>
        /// Inverse-Transform a batch of geometry in place.
        /// The minimum absolute value component from the inverted scale will be used to scale each <see cref="PolygonGeometry.radius"/>.
        /// A transform that degenerates the geometry hull writes an invalid (zero-vertex) polygon in its place.
        /// </summary>
        /// <param name="geometry">The geometry to inverse-transform in place.</param>
        /// <param name="transform">The transform to apply.</param>
        /// <param name="scaleRadius">Whether to scale the radius of the shape.</param>
        public static void InverseTransform(Span<PolygonGeometry> geometry, Matrix4x4 transform, bool scaleRadius) => PolygonGeometry_InverseTransformSpan_WithMatrix(geometry, transform, scaleRadius);

        /// <summary>
        /// A simple convex hull.
        /// The hull is not validated by physics so cannot be used directly for shapes.
        /// </summary>
        [Serializable]
        [StructLayout(LayoutKind.Sequential)]
        public record struct ConvexHull
        {
            /// <summary>
            /// The geometry vertices stored in a <see cref="PhysicsShape.ShapeArray"/>.
            /// </summary>
            /// <remarks>
            /// This is exposed directly as a field rather than a property as it is extremely unlikely to ever change and causes issues when changing values as a property.
            /// </remarks>
            public PhysicsShape.ShapeArray vertices;

            /// <summary>
            /// The number of polygon vertices.
            /// </summary>
            public int count { readonly get => m_Count; set => m_Count = Mathf.Clamp(value, 3, PhysicsConstants.MaxPolygonVertices); }

            /// <summary>
            /// Get the convex-hull vertices as a span.
            /// </summary>
            /// <returns>The span representing the vertices in the geometry.</returns>
            public Span<Vector2> AsSpan() => vertices.AsSpan(m_Count);

            /// <summary>
            /// Get the convex-hull vertices as a read-only span.
            /// </summary>
            /// <returns>The read-only span representing the vertices in the geometry.</returns>
            public readonly ReadOnlySpan<Vector2> AsReadOnlySpan() => vertices.AsReadOnlySpan(m_Count);

            /// <undoc/>
            public override readonly string ToString() => $"count={m_Count}, vertices={vertices.ToString(m_Count)}";

            #region Internal

            [SerializeField][Range(3, PhysicsConstants.MaxPolygonVertices)] internal int m_Count;

            #endregion
        }

        /// <undoc/>
        public static implicit operator PhysicsShape.ShapeProxy(PolygonGeometry geometry) => geometry.CreateShapeProxy();

        /// <undoc/>
        public override readonly string ToString() => $"count={m_Count}, vertices={vertices.ToString(m_Count)}, centroid={m_Centroid}, radius={m_Radius}";

        #region Internal

        [SerializeField] internal Vector2 m_Centroid;
        [SerializeField] [Min(0.0f)] internal float m_Radius;
        [SerializeField] [Range(3, PhysicsConstants.MaxPolygonVertices)] internal int m_Count;

        #endregion
    }
}
