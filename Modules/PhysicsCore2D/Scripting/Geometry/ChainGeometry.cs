// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;
using static Unity.U2D.Physics.Scripting2D;

namespace Unity.U2D.Physics
{
    /// <summary>
    /// The geometry of a chain of ChainSegment.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    [MovedFrom(autoUpdateAPI: ScriptUpdateConstants.AutoUpdateAPI, sourceNamespace: ScriptUpdateConstants.SourceNamespace, sourceAssembly: ScriptUpdateConstants.SourceAssembly)]
    public partial record struct ChainGeometry
    {
        /// <summary>
        /// Create the geometry of a Chain using the specified vertices.
        /// </summary>
        /// <remarks>
        /// The geometry refers to the vertices rather than copying them, so the NativeArray must stay allocated for as long as the geometry is used.
        /// With collection safety checks enabled, using the geometry after the NativeArray has been disposed throws an exception.
        /// When the NativeArray was allocated with <see cref="Allocator.Temp"/>, disposing it does not make the geometry throw straight away, so the geometry must not be used after the array is disposed.
        /// </remarks>
        /// <param name="vertices">The vertices that will create the ChainSegment shapes.</param>
        /// <exception cref="System.ArgumentOutOfRangeException">Thrown if the number of vertices is less than 3.</exception>
        public unsafe ChainGeometry(NativeArray<Vector2> vertices)
        {
            // Validate.
            if (vertices.Length < 3)
                throw new ArgumentOutOfRangeException(nameof(vertices), "Chain Geometry must contain a minimum of 3 vertices.");

            m_Vertices = new IntPtr(NativeArrayUnsafeUtility.GetUnsafeReadOnlyPtr(vertices));
            m_VertexCount = vertices.Length;

            // Keep the safety handle of the vertices so it is checked whenever the vertices are read.
            m_Safety = NativeArrayUnsafeUtility.GetAtomicSafetyHandle(vertices);
        }

        /// <summary>
        /// Whether the geometry describes a chain that can be used.
        /// </summary>
        /// <remarks>
        /// There must be at least three vertices, every vertex must be finite, and each consecutive pair must be further apart than <see cref="PhysicsWorld.minEdgeLength"/>.
        /// The closing edge of a loop is not checked here because the geometry does not carry the loop intent; that edge is checked when the segments are created.
        /// </remarks>
        public readonly bool isValid => ChainGeometry_IsValid(vertices);

        /// <summary>
        /// Get the geometry vertices.
        /// </summary>
        /// <remarks>
        /// A default geometry has no vertices.
        /// With collection safety checks enabled, reading the vertices after the NativeArray they were created from has been disposed throws an exception.
        /// When that NativeArray was allocated with <see cref="Allocator.Temp"/>, disposing it does not make this throw straight away, so the vertices must not be read after the array is disposed.
        /// </remarks>
        public readonly unsafe ReadOnlySpan<Vector2> vertices
        {
            get
            {
                if (m_Vertices == IntPtr.Zero)
                    return ReadOnlySpan<Vector2>.Empty;

                CheckReadAccess();
                return new ReadOnlySpan<Vector2>(m_Vertices.ToPointer(), m_VertexCount);
            }
        }

        /// <summary>
        /// Calculate the AABB of the geometry.
        /// </summary>
        /// <param name="transform">The transform used to specify where the geometry is positioned.</param>
        /// <returns>The bounds of the geometry.</returns>
        public readonly PhysicsAABB CalculateAABB(PhysicsTransform transform) => ChainGeometry_CalculateAABB(vertices, transform);

        /// <summary>
        /// Calculate the closest point on this geometry to the specified point.
        /// </summary>
        /// <param name="point">The point to check.</param>
        /// <returns>The closest point on the geometry to the specified point.</returns>
        public readonly Vector2 ClosestPoint(Vector2 point) => ChainGeometry_ClosestPoint(vertices, point);

        /// <summary>
        /// Calculate if a world ray intersects the geometry.
        /// See <see cref="PhysicsQuery.CastResult"/>.
        /// </summary>
        /// <param name="castRayInput">The configuration of the ray to cast.</param>
        /// <param name="oneSided">Whether to treat the segment as having one-sided collision. The "left" side collision is ignored.</param>
        /// <returns>The results of the intersection test.</returns>
        public readonly PhysicsQuery.CastResult CastRay(PhysicsQuery.CastRayInput castRayInput, bool oneSided = true) => ChainGeometry_CastRay(vertices, castRayInput, oneSided);

        /// <summary>
        /// Calculate if a cast shape intersects the geometry.
        /// Initially touching shapes are treated as a miss. You should check for overlap first if initial overlap is required.
        /// See <see cref="PhysicsQuery.CastShapeInput"/> and <see cref="PhysicsQuery.CastResult"/>.
        /// </summary>
        /// <param name="input">The cast shape input used to check for intersection.</param>
        /// <returns>The results of the intersection test.</returns>
        public readonly PhysicsQuery.CastResult CastShape(PhysicsQuery.CastShapeInput input) => ChainGeometry_CastShape(vertices, input);

        /// <undoc/>
        public override readonly string ToString() => $"vertexCount={m_VertexCount}";

        // Throws if the vertices can no longer be read, such as when the NativeArray they were created from has been disposed.
        [Conditional("ENABLE_UNITY_COLLECTIONS_CHECKS")]
        private readonly void CheckReadAccess()
        {
            AtomicSafetyHandle.CheckReadAndThrow(m_Safety);
        }

        #region Internal

        // The vertices are held as a pointer and count rather than as a NativeArray.
        // A struct holding a NativeArray is itself treated as a native container, so a NativeArray of this geometry could not be used in a job.
        private IntPtr m_Vertices;
        private int m_VertexCount;

        // The safety handle of the NativeArray the vertices were created from, so reading them after it is disposed throws.
        private AtomicSafetyHandle m_Safety;

        #endregion
    }
}
