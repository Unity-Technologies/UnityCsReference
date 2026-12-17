// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;
using Unity.Scripting.LifecycleManagement;
using static Unity.U2D.Physics.Scripting2D;

namespace Unity.U2D.Physics
{
    /// <summary>
    /// Various physics queries.
    /// </summary>
    [MovedFrom(autoUpdateAPI: ScriptUpdateConstants.AutoUpdateAPI, sourceNamespace: ScriptUpdateConstants.SourceNamespace, sourceAssembly: ScriptUpdateConstants.SourceAssembly)]
    public readonly partial struct PhysicsQuery
    {
        /// <summary>
        /// Check the intersection between two shapes (<see cref="PhysicsShape"/>).
        /// </summary>
        /// <param name="shapeA">The first shape to use.</param>
        /// <param name="transformA">The transform used to specify where the first geometry is positioned.</param>
        /// <param name="shapeB">The second shape to use.</param>
        /// <param name="transformB">The transform used to specify where the second geometry is positioned.</param>
        /// <returns>The contact manifold fully detailing the intersection. Its normal points from the first geometry to the second, and its points are listed in the same order.</returns>
        public static PhysicsShape.ContactManifold ShapeAndShape(PhysicsShape shapeA, PhysicsTransform transformA, PhysicsShape shapeB, PhysicsTransform transformB) => PhysicsQuery_ShapeAndShape(shapeA, transformA, shapeB, transformB);

        /// <summary>
        /// Check the intersection between Circle and Circle geometries.
        /// </summary>
        /// <param name="geometryA">The first geometry to use.</param>
        /// <param name="transformA">The transform used to specify where the first geometry is positioned.</param>
        /// <param name="geometryB">The second geometry to use.</param>
        /// <param name="transformB">The transform used to specify where the second geometry is positioned.</param>
        /// <returns>The contact manifold fully detailing the intersection. Its normal points from the first geometry to the second, and its points are listed in the same order.</returns>
        public static PhysicsShape.ContactManifold CircleAndCircle(CircleGeometry geometryA, PhysicsTransform transformA, CircleGeometry geometryB, PhysicsTransform transformB) => PhysicsQuery_CircleAndCircle(geometryA, transformA, geometryB, transformB);

        /// <summary>
        /// Check the intersection between Capsule and Circle geometries.
        /// </summary>
        /// <param name="geometryA">The first geometry to use.</param>
        /// <param name="transformA">The transform used to specify where the first geometry is positioned.</param>
        /// <param name="geometryB">The second geometry to use.</param>
        /// <param name="transformB">The transform used to specify where the second geometry is positioned.</param>
        /// <returns>The contact manifold fully detailing the intersection. Its normal points from the first geometry to the second, and its points are listed in the same order.</returns>
        public static PhysicsShape.ContactManifold CapsuleAndCircle(CapsuleGeometry geometryA, PhysicsTransform transformA, CircleGeometry geometryB, PhysicsTransform transformB) => PhysicsQuery_CapsuleAndCircle(geometryA, transformA, geometryB, transformB);

        /// <summary>
        /// Check the intersection between Segment and Circle geometries.
        /// </summary>
        /// <param name="geometryA">The first geometry to use.</param>
        /// <param name="transformA">The transform used to specify where the first geometry is positioned.</param>
        /// <param name="geometryB">The second geometry to use.</param>
        /// <param name="transformB">The transform used to specify where the second geometry is positioned.</param>
        /// <returns>The contact manifold fully detailing the intersection. Its normal points from the first geometry to the second, and its points are listed in the same order.</returns>
        public static PhysicsShape.ContactManifold SegmentAndCircle(SegmentGeometry geometryA, PhysicsTransform transformA, CircleGeometry geometryB, PhysicsTransform transformB) => PhysicsQuery_SegmentAndCircle(geometryA, transformA, geometryB, transformB);

        /// <summary>
        /// Check the intersection between Polygon and Circle geometries.
        /// </summary>
        /// <param name="geometryA">The first geometry to use.</param>
        /// <param name="transformA">The transform used to specify where the first geometry is positioned.</param>
        /// <param name="geometryB">The second geometry to use.</param>
        /// <param name="transformB">The transform used to specify where the second geometry is positioned.</param>
        /// <returns>The contact manifold fully detailing the intersection. Its normal points from the first geometry to the second, and its points are listed in the same order.</returns>
        public static PhysicsShape.ContactManifold PolygonAndCircle(PolygonGeometry geometryA, PhysicsTransform transformA, CircleGeometry geometryB, PhysicsTransform transformB) => PhysicsQuery_PolygonAndCircle(geometryA, transformA, geometryB, transformB);

        /// <summary>
        /// Check the intersection between Capsule and Capsule geometries.
        /// </summary>
        /// <param name="geometryA">The first geometry to use.</param>
        /// <param name="transformA">The transform used to specify where the first geometry is positioned.</param>
        /// <param name="geometryB">The second geometry to use.</param>
        /// <param name="transformB">The transform used to specify where the second geometry is positioned.</param>
        /// <returns>The contact manifold fully detailing the intersection. Its normal points from the first geometry to the second, and its points are listed in the same order.</returns>
        public static PhysicsShape.ContactManifold CapsuleAndCapsule(CapsuleGeometry geometryA, PhysicsTransform transformA, CapsuleGeometry geometryB, PhysicsTransform transformB) => PhysicsQuery_CapsuleAndCapsule(geometryA, transformA, geometryB, transformB);

        /// <summary>
        /// Check the intersection between Segment and Capsule geometries.
        /// </summary>
        /// <param name="geometryA">The first geometry to use.</param>
        /// <param name="transformA">The transform used to specify where the first geometry is positioned.</param>
        /// <param name="geometryB">The second geometry to use.</param>
        /// <param name="transformB">The transform used to specify where the second geometry is positioned.</param>
        /// <returns>The contact manifold fully detailing the intersection. Its normal points from the first geometry to the second, and its points are listed in the same order.</returns>
        public static PhysicsShape.ContactManifold SegmentAndCapsule(SegmentGeometry geometryA, PhysicsTransform transformA, CapsuleGeometry geometryB, PhysicsTransform transformB) => PhysicsQuery_SegmentAndCapsule(geometryA, transformA, geometryB, transformB);

        /// <summary>
        /// Check the intersection between Polygon and Capsule geometries.
        /// </summary>
        /// <param name="geometryA">The first geometry to use.</param>
        /// <param name="transformA">The transform used to specify where the first geometry is positioned.</param>
        /// <param name="geometryB">The second geometry to use.</param>
        /// <param name="transformB">The transform used to specify where the second geometry is positioned.</param>
        /// <returns>The contact manifold fully detailing the intersection. Its normal points from the first geometry to the second, and its points are listed in the same order.</returns>
        public static PhysicsShape.ContactManifold PolygonAndCapsule(PolygonGeometry geometryA, PhysicsTransform transformA, CapsuleGeometry geometryB, PhysicsTransform transformB) => PhysicsQuery_PolygonAndCapsule(geometryA, transformA, geometryB, transformB);

        /// <summary>
        /// Check the intersection between Polygon and Polygon geometries.
        /// </summary>
        /// <param name="geometryA">The first geometry to use.</param>
        /// <param name="transformA">The transform used to specify where the first geometry is positioned.</param>
        /// <param name="geometryB">The second geometry to use.</param>
        /// <param name="transformB">The transform used to specify where the second geometry is positioned.</param>
        /// <returns>The contact manifold fully detailing the intersection. Its normal points from the first geometry to the second, and its points are listed in the same order.</returns>
        public static PhysicsShape.ContactManifold PolygonAndPolygon(PolygonGeometry geometryA, PhysicsTransform transformA, PolygonGeometry geometryB, PhysicsTransform transformB) => PhysicsQuery_PolygonAndPolygon(geometryA, transformA, geometryB, transformB);

        /// <summary>
        /// Check the intersection between Segment and Polygon geometries.
        /// </summary>
        /// <param name="geometryA">The first geometry to use.</param>
        /// <param name="transformA">The transform used to specify where the first geometry is positioned.</param>
        /// <param name="geometryB">The second geometry to use.</param>
        /// <param name="transformB">The transform used to specify where the second geometry is positioned.</param>
        /// <returns>The contact manifold fully detailing the intersection. Its normal points from the first geometry to the second, and its points are listed in the same order.</returns>
        public static PhysicsShape.ContactManifold SegmentAndPolygon(SegmentGeometry geometryA, PhysicsTransform transformA, PolygonGeometry geometryB, PhysicsTransform transformB) => PhysicsQuery_SegmentAndPolygon(geometryA, transformA, geometryB, transformB);

        /// <summary>
        /// Check the intersection between Circle and Capsule geometries.
        /// </summary>
        /// <param name="geometryA">The first geometry to use.</param>
        /// <param name="transformA">The transform used to specify where the first geometry is positioned.</param>
        /// <param name="geometryB">The second geometry to use.</param>
        /// <param name="transformB">The transform used to specify where the second geometry is positioned.</param>
        /// <returns>The contact manifold fully detailing the intersection. Its normal points from the first geometry to the second, and its points are listed in the same order.</returns>
        public static PhysicsShape.ContactManifold CircleAndCapsule(CircleGeometry geometryA, PhysicsTransform transformA, CapsuleGeometry geometryB, PhysicsTransform transformB) => PhysicsQuery_CircleAndCapsule(geometryA, transformA, geometryB, transformB);

        /// <summary>
        /// Check the intersection between Circle and Segment geometries.
        /// </summary>
        /// <param name="geometryA">The first geometry to use.</param>
        /// <param name="transformA">The transform used to specify where the first geometry is positioned.</param>
        /// <param name="geometryB">The second geometry to use.</param>
        /// <param name="transformB">The transform used to specify where the second geometry is positioned.</param>
        /// <returns>The contact manifold fully detailing the intersection. Its normal points from the first geometry to the second, and its points are listed in the same order.</returns>
        public static PhysicsShape.ContactManifold CircleAndSegment(CircleGeometry geometryA, PhysicsTransform transformA, SegmentGeometry geometryB, PhysicsTransform transformB) => PhysicsQuery_CircleAndSegment(geometryA, transformA, geometryB, transformB);

        /// <summary>
        /// Check the intersection between Circle and Polygon geometries.
        /// </summary>
        /// <param name="geometryA">The first geometry to use.</param>
        /// <param name="transformA">The transform used to specify where the first geometry is positioned.</param>
        /// <param name="geometryB">The second geometry to use.</param>
        /// <param name="transformB">The transform used to specify where the second geometry is positioned.</param>
        /// <returns>The contact manifold fully detailing the intersection. Its normal points from the first geometry to the second, and its points are listed in the same order.</returns>
        public static PhysicsShape.ContactManifold CircleAndPolygon(CircleGeometry geometryA, PhysicsTransform transformA, PolygonGeometry geometryB, PhysicsTransform transformB) => PhysicsQuery_CircleAndPolygon(geometryA, transformA, geometryB, transformB);

        /// <summary>
        /// Check the intersection between Capsule and Segment geometries.
        /// </summary>
        /// <param name="geometryA">The first geometry to use.</param>
        /// <param name="transformA">The transform used to specify where the first geometry is positioned.</param>
        /// <param name="geometryB">The second geometry to use.</param>
        /// <param name="transformB">The transform used to specify where the second geometry is positioned.</param>
        /// <returns>The contact manifold fully detailing the intersection. Its normal points from the first geometry to the second, and its points are listed in the same order.</returns>
        public static PhysicsShape.ContactManifold CapsuleAndSegment(CapsuleGeometry geometryA, PhysicsTransform transformA, SegmentGeometry geometryB, PhysicsTransform transformB) => PhysicsQuery_CapsuleAndSegment(geometryA, transformA, geometryB, transformB);

        /// <summary>
        /// Check the intersection between Capsule and Polygon geometries.
        /// </summary>
        /// <param name="geometryA">The first geometry to use.</param>
        /// <param name="transformA">The transform used to specify where the first geometry is positioned.</param>
        /// <param name="geometryB">The second geometry to use.</param>
        /// <param name="transformB">The transform used to specify where the second geometry is positioned.</param>
        /// <returns>The contact manifold fully detailing the intersection. Its normal points from the first geometry to the second, and its points are listed in the same order.</returns>
        public static PhysicsShape.ContactManifold CapsuleAndPolygon(CapsuleGeometry geometryA, PhysicsTransform transformA, PolygonGeometry geometryB, PhysicsTransform transformB) => PhysicsQuery_CapsuleAndPolygon(geometryA, transformA, geometryB, transformB);

        /// <summary>
        /// Check the intersection between Polygon and Segment geometries.
        /// </summary>
        /// <param name="geometryA">The first geometry to use.</param>
        /// <param name="transformA">The transform used to specify where the first geometry is positioned.</param>
        /// <param name="geometryB">The second geometry to use.</param>
        /// <param name="transformB">The transform used to specify where the second geometry is positioned.</param>
        /// <returns>The contact manifold fully detailing the intersection. Its normal points from the first geometry to the second, and its points are listed in the same order.</returns>
        public static PhysicsShape.ContactManifold PolygonAndSegment(PolygonGeometry geometryA, PhysicsTransform transformA, SegmentGeometry geometryB, PhysicsTransform transformB) => PhysicsQuery_PolygonAndSegment(geometryA, transformA, geometryB, transformB);

        /// <summary>
        /// Check the intersection between ChainSegment and Circle geometries.
        /// </summary>
        /// <param name="geometryA">The first geometry to use.</param>
        /// <param name="transformA">The transform used to specify where the first geometry is positioned.</param>
        /// <param name="geometryB">The second geometry to use.</param>
        /// <param name="transformB">The transform used to specify where the second geometry is positioned.</param>
        /// <returns>The contact manifold fully detailing the intersection. Its normal points from the first geometry to the second, and its points are listed in the same order.</returns>
        public static PhysicsShape.ContactManifold ChainSegmentAndCircle(ChainSegmentGeometry geometryA, PhysicsTransform transformA, CircleGeometry geometryB, PhysicsTransform transformB) => PhysicsQuery_ChainSegmentAndCircle(geometryA, transformA, geometryB, transformB);

        /// <summary>
        /// Check the intersection between ChainSegment and Capsule geometries.
        /// </summary>
        /// <param name="geometryA">The first geometry to use.</param>
        /// <param name="transformA">The transform used to specify where the first geometry is positioned.</param>
        /// <param name="geometryB">The second geometry to use.</param>
        /// <param name="transformB">The transform used to specify where the second geometry is positioned.</param>
        /// <returns>The contact manifold fully detailing the intersection. Its normal points from the first geometry to the second, and its points are listed in the same order.</returns>
        public static PhysicsShape.ContactManifold ChainSegmentAndCapsule(ChainSegmentGeometry geometryA, PhysicsTransform transformA, CapsuleGeometry geometryB, PhysicsTransform transformB) => PhysicsQuery_ChainSegmentAndCapsule(geometryA, transformA, geometryB, transformB);

        /// <summary>
        /// Check the intersection between ChainSegment and Polygon geometries.
        /// </summary>
        /// <param name="geometryA">The first geometry to use.</param>
        /// <param name="transformA">The transform used to specify where the first geometry is positioned.</param>
        /// <param name="geometryB">The second geometry to use.</param>
        /// <param name="transformB">The transform used to specify where the second geometry is positioned.</param>
        /// <returns>The contact manifold fully detailing the intersection. Its normal points from the first geometry to the second, and its points are listed in the same order.</returns>
        public static PhysicsShape.ContactManifold ChainSegmentAndPolygon(ChainSegmentGeometry geometryA, PhysicsTransform transformA, PolygonGeometry geometryB, PhysicsTransform transformB) => PhysicsQuery_ChainSegmentAndPolygon(geometryA, transformA, geometryB, transformB);

        /// <summary>
        /// Calculate the distance and closest points between two segments.
        /// </summary>
        /// <param name="geometryA">The first geometry to use.</param>
        /// <param name="transformA">The transform used to specify where the first geometry is positioned.</param>
        /// <param name="geometryB">The second geometry to use.</param>
        /// <param name="transformB">The transform used to specify where the second geometry is positioned.</param>
        /// <returns>The segment distance results.</returns>
        public static SegmentDistanceResult SegmentDistance(SegmentGeometry geometryA, PhysicsTransform transformA, SegmentGeometry geometryB, PhysicsTransform transformB) => PhysicsQuery_SegmentDistance(geometryA, transformA, geometryB, transformB);

        /// <summary>
        /// Cast two shape proxies against each other.
        /// Initially touching shapes are treated as a miss. You should check for overlap first if initial overlap is required.
        /// </summary>
        /// <param name="castShapePairInput">The input describing the shape proxies and how they should move.</param>
        /// <returns>The cast result.</returns>
        public static PhysicsQuery.CastResult CastShapes(CastShapePairInput castShapePairInput) => PhysicsQuery_CastShapes(castShapePairInput);

        /// <summary>
        /// Calculate the distance and closest points between two shape proxies.
        /// </summary>
        /// <param name="distanceInput">The input describing the shape proxies and how they should move.</param>
        /// <returns>The distance result.</returns>
        public static DistanceResult ShapeDistance(DistanceInput distanceInput) => PhysicsQuery_ShapeDistance(distanceInput);

        /// <summary>
        /// Calculate the upper bound on time before two shape proxies penetrate i.e. the time-of-impact.
        /// Time is represented as a fraction in the range [0, maxInterval].
        /// This uses a swept separating axis and may miss some intermediate, non-tunneling collisions.
        /// </summary>
        /// <param name="toiInput">The input describing the shapes and how they should move.</param>
        /// <returns>The time of impact result.</returns>
        public static TimeOfImpactResult ShapeTimeOfImpact(TimeOfImpactInput toiInput) => PhysicsQuery_ShapeTimeOfImpact(toiInput);

        /// <summary>
        /// The world mover arguments used by the world mover.
        /// </summary>
        [Serializable]
        [StructLayout(LayoutKind.Sequential)]
        public record struct WorldMoverInput
        {
            /// <summary>
            /// Create a default world mover input.
            /// </summary>
            public WorldMoverInput()
            {
                this = s_WorldMoverInput;
            }

            /// <summary>
            /// The mover geometry to use when checking for overlaps and casting.
            /// </summary>
            public CapsuleGeometry geometry { readonly get => m_Geometry; set => m_Geometry = value; }

            /// <summary>
            /// The transform used to transform the geometry i.e. the mover starting pose.
            /// </summary>
            public PhysicsTransform transform { readonly get => m_Transform; set => m_Transform = value; }

            /// <summary>
            /// The position desired for the mover to achieve.
            /// This is typically calculated using the current velocity, any gravity required and time-integrated by the simulation time-step (delta-time).
            /// </summary>
            public Vector2 targetPosition { readonly get => m_TargetPosition; set => m_TargetPosition = value; }

            /// <summary>
            /// The velocity used to calculate the <see cref="PhysicsQuery.WorldMoverInput.targetPosition"/>.
            /// This is not used for movement but it will be returned, modified by any surfaces hit.
            /// This velocity can then be used in subsequent inputs for movement.
            /// </summary>
            public Vector2 velocity { readonly get => m_Velocity; set => m_Velocity = value; }

            /// <summary>
            /// The filter to use for checking overlaps.
            /// </summary>
            public QueryFilter overlapFilter { readonly get => m_OverlapFilter; set => m_OverlapFilter = value; }

            /// <summary>
            /// The filter to use for checking casts.
            /// The advantage of a separate filter to <see cref="PhysicsQuery.WorldMoverInput.overlapFilter"/> is that you can check for overlaps in a different way to what you can hit when moving.
            /// For instance, you may or may not want to check for other movers in they existing in the world when moving but you want to always check them for overlap initially.
            /// </summary>
            public QueryFilter castFilter { readonly get => m_CastFilter; set => m_CastFilter = value; }

            /// <summary>
            /// Solving a movement is iterative and will continue until the maximum allowed iterations has been achieve, controlled by this value.
            /// The maximum allowed iterations will not always be used and solving will cease if the iteration movement falls below the square of the <see cref="PhysicsQuery.WorldMoverInput.moveTolerance"/>.
            /// </summary>
            public int maxIterations { readonly get => m_MaxIterations; set => m_MaxIterations = Mathf.Max(0, value); }

            /// <summary>
            /// Solving a movement will cease if the movement falls below the square of this value.
            /// By default, this value is extremely small.
            /// Too high a value will result in solving ceasing too quickly, too small will result in all allowed <see cref="PhysicsQuery.WorldMoverInput.maxIterations"/> being used.
            /// </summary>
            public float moveTolerance { readonly get => m_MoveTolerance; set => m_MoveTolerance = Mathf.Max(0.01f, value); }

            /// <summary>
            /// Whether to return all the individual <see cref="PhysicsShape.MoverCollision"/> results for all iterations or not.
            /// All the collisions will be returned in the <see cref="PhysicsQuery.WorldMoverResult"/> results.
            /// </summary>
            public bool collisionResults { readonly get => m_CollisionResults; set => m_CollisionResults = value; }

            /// <summary>
            /// Create a default world mover input.
            /// </summary>
            public static WorldMoverInput defaultInput { get => s_WorldMoverInput; }
            // Immutable default-input template; a value-type struct with no managed references, safe to persist across a code reload.
            [NoAutoStaticsCleanup]
            static WorldMoverInput s_WorldMoverInput = new()
            {
                geometry = CapsuleGeometry.defaultGeometry,
                overlapFilter = QueryFilter.defaultFilter,
                castFilter = QueryFilter.defaultFilter,
                transform = PhysicsTransform.identity,
                velocity = Vector2.zero,
                targetPosition = Vector2.zero,
                maxIterations = 5,
                moveTolerance = 0.1f,
                collisionResults = false
            };

            /// <undoc/>
            public override readonly string ToString() => base.ToString();

            #region Internal

            [SerializeField] CapsuleGeometry m_Geometry;
            [SerializeField] PhysicsTransform m_Transform;
            [SerializeField] Vector2 m_TargetPosition;
            [SerializeField] Vector2 m_Velocity;
            [SerializeField] QueryFilter m_OverlapFilter;
            [SerializeField] QueryFilter m_CastFilter;
            [SerializeField] int m_MaxIterations;
            [SerializeField] float m_MoveTolerance;
            [SerializeField] bool m_CollisionResults;

            #endregion
        }

        /// <summary>
        /// The world mover result used by the world mover.
        /// </summary>
        public readonly record struct WorldMoverResult : IDisposable
        {
            // Create the collision results array once so every copy of the result shares it and its safety handle.
            internal WorldMoverResult(InternalWorldMoverResult internalResult)
            {
                m_Transform = internalResult.transform;
                m_Velocity = internalResult.velocity;
                m_CollisionResults = internalResult.collisionResults.ToNativeArray<PhysicsShape.MoverCollision>();
            }

            /// <summary>
            /// The final transform the mover finished at.
            /// The transform rotation is always the same as the <see cref="PhysicsQuery.WorldMoverInput.transform"/> provided.
            /// </summary>
            public readonly PhysicsTransform transform => m_Transform;

            /// <summary>
            /// The final velocity the mover finished at.
            /// </summary>
            public readonly Vector2 velocity => m_Velocity;

            /// <summary>
            /// All the individual <see cref="PhysicsShape.MoverCollision"/> results for all iterations.
            /// Multiple non-unique contacts for the same <see cref="PhysicsShape"/> may be returned due to iterations, overlapping and casting.
            /// This is only populated if <see cref="PhysicsQuery.WorldMoverInput.collisionResults"/> is true.
            /// </summary>
            public readonly NativeArray<PhysicsShape.MoverCollision> collisionResults => m_CollisionResults;

            /// <summary>
            /// Dispose of any allocated memory for the collision results.
            /// </summary>
            public void Dispose() => DisposeResultArray(in m_CollisionResults);

            /// <undoc/>
            public override string ToString() => base.ToString();

            #region Internal

            readonly PhysicsTransform m_Transform;
            readonly Vector2 m_Velocity;
            readonly NativeArray<PhysicsShape.MoverCollision> m_CollisionResults;

            #endregion
        }

        // The world mover result as returned by the native engine, used to create a WorldMoverResult.
        [StructLayout(LayoutKind.Sequential)]
        internal readonly struct InternalWorldMoverResult
        {
            public readonly PhysicsTransform transform;
            public readonly Vector2 velocity;
            public readonly PhysicsBuffer collisionResults;
        }

        /// <summary>
        /// A query filter is used to filter query results known as "hits".
        /// For example, you may want a ray-cast representing a projectile to hit players and the static environment but not debris.
        /// </summary>            
        [Serializable]
        [StructLayout(LayoutKind.Sequential)]
        public record struct QueryFilter
        {
            /// <summary>
            /// Create a default filter set as <see cref="QueryFilter.defaultFilter"/>.
            /// </summary>
            public QueryFilter() { this = defaultFilter; }

            /// <summary>
            /// Create a query filter.
            /// </summary>
            /// <param name="categories">A <see cref="PhysicsMask"/> defining the categories this query is using.</param>
            /// <param name="hitCategories">A <see cref="PhysicsMask"/> defining the categories this query will produce hits with.</param>
            /// <param name="ignoreFilter">A filter used to ignore items when filtering.</param>
            public QueryFilter(PhysicsMask categories, PhysicsMask hitCategories, PhysicsWorld.IgnoreFilter ignoreFilter = PhysicsWorld.IgnoreFilter.None)
            {
                m_Categories = categories;
                m_HitCategories = hitCategories;
                m_IgnoreFilter = ignoreFilter;
            }

            /// <summary>
            /// The categories this query is using. Usually you would only set one bit but multiple are allowed.
            /// </summary>
            public PhysicsMask categories { readonly get => m_Categories; set => m_Categories = value; }

            /// <summary>
            /// The categories this query will produce hits with.
            /// </summary>
            public PhysicsMask hitCategories { readonly get => m_HitCategories; set => m_HitCategories = value; }

            /// <summary>
            /// The filter used to ignore items when filtering.
            /// </summary>
            public PhysicsWorld.IgnoreFilter ignoreFilter { readonly get => m_IgnoreFilter; set => m_IgnoreFilter = value;  }

            /// <summary>
            /// The default categories used.
            /// </summary>
            public static readonly PhysicsMask DefaultCategories = PhysicsMask.One;

            /// <summary>
            /// The default hit categories used.
            /// </summary>
            public static readonly PhysicsMask DefaultHitCategories = PhysicsMask.All;

            /// <summary>
            /// The default ignore filter used.
            /// </summary>
            public static readonly PhysicsWorld.IgnoreFilter DefaultIgnoreFilter = PhysicsWorld.IgnoreFilter.None;

            /// <summary>
            /// Get a query filter that is all categories, hits everything and doesn't ignore any objects.
            /// </summary>
            public static readonly QueryFilter Everything = new(PhysicsMask.All, PhysicsMask.All, PhysicsWorld.IgnoreFilter.None);

            /// <summary>
            /// Get the default query filter that hits everything.
            /// See <see cref="PhysicsQuery.QueryFilter.Everything"/>.
            /// </summary>
            public static readonly QueryFilter defaultFilter = Everything;

            /// <undoc/>
            public override readonly string ToString() => base.ToString();

            #region Internal

            [SerializeField] internal PhysicsMask m_Categories;
            [SerializeField] internal PhysicsMask m_HitCategories;
            [SerializeField] internal PhysicsWorld.IgnoreFilter m_IgnoreFilter;

            #endregion
        }

        /// <summary>
        /// The results from performing any Overlap query.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        public readonly record struct WorldOverlapResult
        {
            /// <summary>
            /// The shape that was detected by the overlap.
            /// </summary>
            public readonly PhysicsShape shape => m_Shape;

            /// <summary>
            /// Check if the result is valid.
            /// </summary>
            public readonly bool isValid => m_Shape.isValid;

            /// <undoc/>
            public override string ToString() => $"shape=({m_Shape})";

            #region Internal

            readonly PhysicsShape m_Shape;

            #endregion
        };

        /// <summary>
        /// The results from performing any Cast query against the <see cref="PhysicsWorld"/>.
        /// </summary>
        /// <remarks>
        /// Use <see cref="PhysicsWorld.CastGeometry(CircleGeometry, Vector2, PhysicsQuery.QueryFilter, PhysicsQuery.WorldCastMode, Allocator)"/> or <see cref="PhysicsWorld.CastRay(PhysicsQuery.CastRayInput, PhysicsQuery.QueryFilter, PhysicsQuery.WorldCastMode, Allocator)"/> to check whether a shape or ray will intersect other shapes as it moves through the world, for example to predict a collision before it happens.
        /// </remarks>
        /// <example>
        /// <code lang="cs">
        /// <![CDATA[
        /// // Check whether a small falling circle will collide with objects underneath it.
        /// using UnityEngine;
        /// using Unity.U2D.Physics;
        /// using Unity.Collections;
        ///
        /// public class CastGeometryExample : MonoBehaviour
        /// {
        ///     private PhysicsWorld world;
        ///
        ///     void Start()
        ///     {
        ///         world = PhysicsWorld.defaultWorld;
        ///
        ///         // Create a small falling circle.
        ///         CircleGeometry object1Geometry = CircleGeometry.Create(0.5f, new Vector2(0.5f, 8f));
        ///         PhysicsBody object1 = world.CreateBody(new PhysicsBodyDefinition
        ///         {
        ///             position = object1Geometry.center,
        ///             type = PhysicsBody.BodyType.Dynamic
        ///         });
        ///         object1.CreateShape(object1Geometry);
        ///
        ///         // Set the translation and filter for the cast.
        ///         Vector2 translation = new Vector2(0, -10f);
        ///         PhysicsQuery.QueryFilter filter = new PhysicsQuery.QueryFilter();
        ///
        ///         // Cast the circle geometry through the world.
        ///         // Use "using" to automatically dispose of the NativeArray once it goes out of scope.
        ///         using NativeArray<PhysicsQuery.WorldCastResult> results = world.CastGeometry(object1Geometry, translation, filter, PhysicsQuery.WorldCastMode.Closest, Allocator.Temp);
        ///
        ///         if (results.Length > 0)
        ///         {
        ///             Debug.Log("Collision will occur!");
        ///         }
        ///     }
        /// }
        /// ]]>
        /// </code>
        /// </example>
        /// <seealso cref="PhysicsWorld.CastGeometry(CircleGeometry, Vector2, PhysicsQuery.QueryFilter, PhysicsQuery.WorldCastMode, Allocator)"/>
        /// <seealso cref="PhysicsWorld.TestOverlapAABB(PhysicsAABB, PhysicsQuery.QueryFilter)"/>
        /// <seealso cref="PhysicsAABB"/>
        [StructLayout(LayoutKind.Sequential)]
        public readonly record struct WorldCastResult
        {
            /// <summary>
            /// The shape that was detected by the cast.
            /// </summary>
            public readonly PhysicsShape shape => m_Shape;

            /// <summary>
            /// The point of contact.
            /// </summary>
            public readonly Vector2 point => m_Point;

            /// <summary>
            /// The surface normal at the point of contact.
            /// In all non-overlapped cases, this will be a unit-normal.
            /// If there was an initial overlap, the normal will be zero (degenerate) along with the <see cref="WorldCastResult.fraction"/> being zero and <see cref="WorldCastResult.point"/> being an arbitrary point in the overlapped region.
            /// See <see cref="WorldCastResult.point"/>.
            /// </summary>
            public readonly Vector2 normal => m_Normal;

            /// <summary>
            /// The fraction of the query cast distance the shape would move to the point of detection, in the range [0, 1].
            /// </summary>
            public readonly float fraction => m_Fraction;

            /// <summary>
            /// Check if the result is valid.
            /// </summary>
            public readonly bool isValid => m_Shape.isValid;

            /// <summary>
            /// Ascending distance sort comparer.
            /// </summary>
            public readonly struct SortAscendingOrder : IComparer<WorldCastResult>
            {
                /// <undoc/>
                readonly int IComparer<WorldCastResult>.Compare(WorldCastResult x, WorldCastResult y) => x.fraction.CompareTo(y.fraction);
            }

            /// <undoc/>
            public override string ToString() => $"shape=({m_Shape}), point={m_Point}, normal={m_Normal}, fraction={m_Fraction}";

            #region Internal

            readonly PhysicsShape m_Shape;
            readonly Vector2 m_Point;
            readonly Vector2 m_Normal;
            readonly float m_Fraction;

            #endregion
        };

        /// <summary>
        /// Controls what results are returned from a cast query against the <see cref="PhysicsWorld"/>.
        /// </summary>
        /// <example>
        /// <code lang="cs">
        /// <![CDATA[
        /// // Cast a circle and return every hit, sorted by ascending distance.
        /// using UnityEngine;
        /// using Unity.Collections;
        /// using Unity.U2D.Physics;
        ///
        /// public class WorldCastModeExample : MonoBehaviour
        /// {
        ///     void Start()
        ///     {
        ///         PhysicsWorld world = PhysicsWorld.defaultWorld;
        ///         CircleGeometry geometry = new CircleGeometry { radius = 0.5f };
        ///         Vector2 translation = new Vector2(0f, -10f);
        ///         PhysicsQuery.QueryFilter filter = new PhysicsQuery.QueryFilter();
        ///
        ///         using NativeArray<PhysicsQuery.WorldCastResult> results = world.CastGeometry(geometry, translation, filter, PhysicsQuery.WorldCastMode.AllSorted, Allocator.Temp);
        ///     }
        /// }
        /// ]]>
        /// </code>
        /// </example>
        public enum WorldCastMode
        {
            /// <summary>
            /// Return only the closest hit. 
            /// </summary>
            Closest = 0,

            /// <summary>
            /// Return all the hits.
            /// </summary>
            All = 1,

            /// <summary>
            /// Return all the hits but also sort by ascending distance (closest first).
            /// </summary>
            AllSorted = 2
        };

        /// <summary>
        /// Cast-Ray arguments used by CastRay queries.
        /// </summary>
        [Serializable]
        [StructLayout(LayoutKind.Sequential)]
        public record struct CastRayInput
        {
            /// <summary>
            /// Create a default Cast Ray input.
            /// </summary>
            public CastRayInput()
            {
                m_Origin = default;
                m_Translation = default;
                m_MaxFraction = 1.0f;
            }

            /// <summary>
            /// Create a Cast-Ray with a default fraction of 1.
            /// </summary>
            /// <param name="origin">The origin (start) of the ray.</param>
            /// <param name="translation">The translation relative to the <see cref="CastRayInput.origin"/> of the ray.</param>
            public CastRayInput(Vector2 origin, Vector2 translation)
            {
                m_Origin = origin;
                m_Translation = translation;
                m_MaxFraction = 1.0f;
            }

            /// <summary>
            /// Calculate a Cast-Ray given two positions.
            /// </summary>
            /// <param name="from">The position the ray starts.</param>
            /// <param name="to">The position the ray ends.</param>
            /// <returns></returns>
            public static CastRayInput FromTo(Vector2 from, Vector2 to) => new CastRayInput(from, to - from);

            /// <summary>
            /// The origin (start) of the ray.
            /// </summary>
	        public Vector2 origin { readonly get => m_Origin; set => m_Origin = value; }

            /// <summary>
	        /// The translation relative to the <see cref="CastRayInput.origin"/> of the ray.
            /// </summary>
	        public Vector2 translation { readonly get => m_Translation; set => m_Translation = value; }

            /// <summary>
	        /// The maximum fraction of the translation to consider in the range (0 to 1), typically 1.
            /// </summary>
            public float maxFraction { readonly get => m_MaxFraction; set => m_MaxFraction = Mathf.Clamp01(value); }

            /// <undoc/>
            public override readonly string ToString() => $"origin={m_Origin}, translation={m_Translation}";

            #region Internal

	        [SerializeField] Vector2 m_Origin;
	        [SerializeField] Vector2 m_Translation;
            [SerializeField] [Range(0.0f, 1.0f)] float m_MaxFraction;

            #endregion
        }

        /// <summary>
        /// Cast two shape proxies against each other.
        /// To use existing shape geometries, use the helper constructors that allow creation via a specific shape geometry type.
        /// </summary>
        [Serializable]
        [StructLayout(LayoutKind.Sequential)]
        public record struct CastShapePairInput
        {
            /// <summary>
            /// A proxy to the shape A.
            /// </summary>
            public PhysicsShape.ShapeProxy shapeProxyA { readonly get => m_ShapeProxyA; set => m_ShapeProxyA = value; }

            /// <summary>
            /// A proxy to the shape B.
            /// </summary>
            public PhysicsShape.ShapeProxy shapeProxyB { readonly get => m_ShapeProxyB; set => m_ShapeProxyB = value; }

            /// <summary>
	        /// The world transform for shape A
            /// </summary>
            public PhysicsTransform transformA { readonly get => m_TransformA; set => m_TransformA = value; }

            /// <summary>
	        /// The world transform for shape B
            /// </summary>
            public PhysicsTransform transformB { readonly get => m_TransformB; set => m_TransformB = value; }

            /// <summary>
            /// Translation of the shape proxy B.
            /// </summary>
            public Vector2 translationB { readonly get => m_TranslationB; set => m_TranslationB = value; }

            /// <summary>
	        /// The maximum fraction of the translation to consider in the range (0 to 1), typically 1.
            /// </summary>
            public float maxFraction { readonly get => m_MaxFraction; set => m_MaxFraction = Mathf.Clamp01(value); }

            /// <summary>
	        /// Allow cast shape proxies to encroach when initially touching. This only works if the radius is greater than zero.
            /// </summary>
	        public bool canEncroach { readonly get => m_CanEncroach; set => m_CanEncroach = value; }

            /// <undoc/>
            public override readonly string ToString() => base.ToString();

            #region Internal

            [SerializeField] PhysicsShape.ShapeProxy m_ShapeProxyA;
            [SerializeField] PhysicsShape.ShapeProxy m_ShapeProxyB;
            [SerializeField] PhysicsTransform m_TransformA;
            [SerializeField] PhysicsTransform m_TransformB;
            [SerializeField] Vector2 m_TranslationB;
            [SerializeField] [Range(0.0f, 1.0f)] float m_MaxFraction;
	        [SerializeField] bool m_CanEncroach;

            #endregion
        }

        /// <summary>
        /// Cast shape arguments used by CastShape queries.
        /// To use existing shape geometries, use the helper constructors that allow creation via a specific shape geometry type.
        /// </summary>
        [Serializable]
        [StructLayout(LayoutKind.Sequential)]
        public record struct CastShapeInput
        {
            /// <summary>
            /// Create a default cast shape input.
            /// </summary>
            public CastShapeInput()
            {
                m_ShapeProxy = default;
                m_Translation = default;
                m_MaxFraction = 1.0f;
                m_CanEncroach = false;
            }

            /// <summary>
            /// Create a CastShapeInput the specified <see cref="CircleGeometry"/>.
            /// You should transform the geometry into the space you require.
            /// </summary>
            /// <param name="circleGeometry">The geometry to use.</param>
            /// <param name="translation">The cast translation to use.</param>
            public CastShapeInput(CircleGeometry circleGeometry, Vector2 translation)
            {
                m_ShapeProxy = new PhysicsShape.ShapeProxy(circleGeometry);
                m_Translation = translation;
                m_MaxFraction = 1.0f;
                m_CanEncroach = false;
            }

            /// <summary>
            /// Create a CastShapeInput the specified <see cref="CapsuleGeometry"/>.
            /// You should transform the geometry into the space you require.
            /// </summary>
            /// <param name="capsuleGeometry">The geometry to use.</param>
            /// <param name="translation">The cast translation to use.</param>
            public CastShapeInput(CapsuleGeometry capsuleGeometry, Vector2 translation)
            {
                m_ShapeProxy = new PhysicsShape.ShapeProxy(capsuleGeometry);
                m_Translation = translation;
                m_MaxFraction = 1.0f;
                m_CanEncroach = false;
            }

            /// <summary>
            /// Create a CastShapeInput the specified <see cref="SegmentGeometry"/>.
            /// You should transform the geometry into the space you require.
            /// </summary>
            /// <param name="segmentGeometry">The geometry to use.</param>
            /// <param name="translation">The cast translation to use.</param>
            public CastShapeInput(SegmentGeometry segmentGeometry, Vector2 translation)
            {
                m_ShapeProxy = new PhysicsShape.ShapeProxy(segmentGeometry);
                m_Translation = translation;
                m_MaxFraction = 1.0f;
                m_CanEncroach = false;
            }

            /// <summary>
            /// Create a CastShapeInput the specified <see cref="PolygonGeometry"/>.
            /// You should transform the geometry into the space you require.
            /// </summary>
            /// <param name="polygonGeometry">The geometry to use.</param>
            /// <param name="translation">The cast translation to use.</param>
            public CastShapeInput(PolygonGeometry polygonGeometry, Vector2 translation)
            {
                m_ShapeProxy = new PhysicsShape.ShapeProxy(polygonGeometry);
                m_Translation = translation;
                m_MaxFraction = 1.0f;
                m_CanEncroach = false;
            }

            /// <summary>
            /// Create a CastShapeInput the specified <see cref="ChainSegmentGeometry"/>.
            /// You should transform the geometry into the space you require.
            /// </summary>
            /// <param name="chainSegmentGeometry">The geometry to use.</param>
            /// <param name="translation">The cast translation to use.</param>
            public CastShapeInput(ChainSegmentGeometry chainSegmentGeometry, Vector2 translation)
            {
                m_ShapeProxy = new PhysicsShape.ShapeProxy(chainSegmentGeometry);
                m_Translation = translation;
                m_MaxFraction = 1.0f;
                m_CanEncroach = false;
            }

            /// <summary>
            /// Create a CastShapeInput the specified world shape. The geometry will automatically be translated into world-space.
            /// </summary>
            /// <param name="shape">The shape to use.</param>
            /// <exception cref="System.ArgumentException">Thrown if the shape is not valid.</exception>
            /// <param name="translation">The cast translation to use.</param>
            public static CastShapeInput FromShape(PhysicsShape shape, Vector2 translation)
            {
                if (!shape.isValid)
                    throw new ArgumentException("PhysicsShape is not valid.");

                // Fetch the body transform.
                var transform = shape.body.transform;

                // Extract the appropriate geometry from the shape.
                return shape.shapeType switch
                {
                    PhysicsShape.ShapeType.Circle => new CastShapeInput(shape.circleGeometry.Transform(transform), translation),
                    PhysicsShape.ShapeType.Capsule => new CastShapeInput(shape.capsuleGeometry.Transform(transform), translation),
                    PhysicsShape.ShapeType.Segment => new CastShapeInput(shape.segmentGeometry.Transform(transform), translation),
                    PhysicsShape.ShapeType.Polygon => new CastShapeInput(shape.polygonGeometry.Transform(transform), translation),
                    PhysicsShape.ShapeType.ChainSegment => new CastShapeInput(shape.chainSegmentGeometry.Transform(transform), translation),
                    _ => throw new NotImplementedException()
                };
            }

            /// <summary>
            /// A proxy to the shape.
            /// </summary>
            public PhysicsShape.ShapeProxy shapeProxy { readonly get => m_ShapeProxy; set => m_ShapeProxy = value; }

            /// <summary>
            /// Translation of the cast shape.
            /// </summary>
            public Vector2 translation { readonly get => m_Translation; set => m_Translation = value; }

            /// <summary>
	        /// The maximum fraction of the translation to consider in the range (0 to 1), typically 1.
            /// </summary>
            public float maxFraction { readonly get => m_MaxFraction; set => m_MaxFraction = Mathf.Clamp01(value); }

            /// <summary>
	        /// Allow cast shape to encroach when initially touching. This only works if the radius is greater than zero.
            /// </summary>
	        public bool canEncroach { readonly get => m_CanEncroach; set => m_CanEncroach = value; }

            /// <undoc/>
            public override readonly string ToString() => base.ToString();

            #region Internal

            [SerializeField] PhysicsShape.ShapeProxy m_ShapeProxy;
            [SerializeField] Vector2 m_Translation;
            [SerializeField] [Range(0.0f, 1.0f)] float m_MaxFraction;
	        [SerializeField] bool m_CanEncroach;

            #endregion
        }

        /// <summary>
        /// Cast result when performing cast-ray or cast-shape queries against geometry.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        public readonly partial record struct CastResult
        {
            /// <summary>
            /// The surface normal at the point of contact.
            /// In all non-overlapped cases, this will be a unit-normal.
            /// If there was an initial overlap, the normal will be zero (degenerate) along with the <see cref="PhysicsQuery.CastResult.fraction"/> being zero.
            /// </summary>
            public readonly Vector2 normal => m_Normal;

            /// <summary>
            /// The point of contact.
            /// </summary>
            public readonly Vector2 point => m_Point;

            /// <summary>
            /// The fraction of the input translation at collision in the range (0 to 1).
            /// </summary>
            public readonly float fraction => m_Fraction;

            /// <summary>
            /// The number of iterations used in the calculation.
            /// </summary>
            public readonly int iterations => m_Iterations;

            /// <summary>
            /// Check if the result is valid.
            /// </summary>
            public readonly bool isValid => m_IsValid;

            /// <summary>
            /// Implicitly convert the cast output to a bool using the value in the <see cref="PhysicsQuery.CastResult.isValid"/> flag.
            /// </summary>
            /// <param name="output">The CastResult to convert.</param>
            public static implicit operator bool(CastResult output) { return output.isValid; }

            /// <summary>
            /// Ascending distance sort comparer.
            /// </summary>
            public readonly struct SortAscendingOrder : IComparer<CastResult>
            {
                /// <undoc/>
                readonly int IComparer<CastResult>.Compare(CastResult x, CastResult y) => x.m_Fraction.CompareTo(y.m_Fraction);
            }

            /// <undoc/>
            public override string ToString() => $"point={m_Point}, normal={m_Normal}, fraction={m_Fraction}, isValid={m_IsValid}";

            #region Internal

            readonly Vector2 m_Normal;
            readonly Vector2 m_Point;
            readonly float m_Fraction;
            readonly int m_Iterations;
            readonly bool m_IsValid;

            #endregion
        }

        /// <summary>
        /// An input used for shape distance queries.
        /// </summary>
        [Serializable]
        [StructLayout(LayoutKind.Sequential)]
        public record struct DistanceInput
        {
            /// <summary>
            /// The proxy for shape A.
            /// </summary>
            public PhysicsShape.ShapeProxy shapeProxyA { readonly get => m_ShapeProxyA; set => m_ShapeProxyA = value; }

            /// <summary>
            /// The proxy for shape B.
            /// </summary>
            public PhysicsShape.ShapeProxy shapeProxyB { readonly get => m_ShapeProxyB; set => m_ShapeProxyB = value; }

            /// <summary>
	        /// The world transform for shape A
            /// </summary>
            public PhysicsTransform transformA { readonly get => m_TransformA; set => m_TransformA = value; }

            /// <summary>
	        /// The world transform for shape B
            /// </summary>
            public PhysicsTransform transformB { readonly get => m_TransformB; set => m_TransformB = value; }

            /// <summary>
            /// Should the proxy radius be considered?
            /// </summary>                	
	        public bool useRadii { readonly get => m_UseRadii; set => m_UseRadii = value; }

            /// <undoc/>
            public override readonly string ToString() => base.ToString();

            #region Internal

            [SerializeField] PhysicsShape.ShapeProxy m_ShapeProxyA;
            [SerializeField] PhysicsShape.ShapeProxy m_ShapeProxyB;
            [SerializeField] PhysicsTransform m_TransformA;
            [SerializeField] PhysicsTransform m_TransformB;
	        [SerializeField] bool m_UseRadii;

            #endregion
        }

        /// <summary>
        /// Distance result from shape distance queries.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        public readonly record struct DistanceResult
        {
            /// <summary>
            /// Closest point on shape A.
            /// </summary>
            public readonly Vector2 pointA => m_PointA;

            /// <summary>
            /// Closest point on shape B.
            /// </summary>
            public readonly Vector2 pointB => m_PointB;

            /// <summary>
            /// A Normal vector that points from A to B.
            /// This is invalid if the distance is zero.
            /// </summary>
            public readonly Vector2 normal => m_Normal;

            /// <summary>
            /// The distance between the points, zero if overlapped.
            /// </summary>
            public readonly float distance => m_Distance;

            /// <summary>
            /// The number of iterations used in the calculation.
            /// </summary>
            public readonly int iterations => m_Iterations;

            /// <summary>
            /// Ascending distance sort comparer.
            /// </summary>
            public readonly struct SortAscendingOrder : IComparer<DistanceResult>
            {
                /// <undoc/>
                readonly int IComparer<DistanceResult>.Compare(DistanceResult x, DistanceResult y) => x.m_Distance.CompareTo(y.m_Distance);
            }

            /// <undoc/>
            public override string ToString() => $"pointA={m_PointA}, pointB={m_PointB}, distance={m_Distance}";

            #region Internal

            readonly Vector2 m_PointA;
            readonly Vector2 m_PointB;
            readonly Vector2 m_Normal;
            readonly float m_Distance;
            readonly int m_Iterations;
            readonly int m_SimplexCount;

            #endregion
        }

        /// <summary>
        /// Segment distance result from segment distance queries.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        public readonly record struct SegmentDistanceResult
        {
            /// <summary>
            /// The closest point on the first segment
            /// </summary>
            public readonly Vector2 closest1 => m_Closest1;

            /// <summary>
            /// The closest point on the second segment
            /// </summary>
            public readonly Vector2 closest2 => m_Closest2;

            /// <summary>
            /// The barycentric coordinate on the first segment
            /// </summary>
            public readonly float fraction1 => m_Fraction1;

            /// <summary>
            /// The barycentric coordinate on the second segment
            /// </summary>
            public readonly float fraction2 => m_Fraction2;

            /// <summary>
            /// The squared distance between the closest points.
            /// Use this in place of <see cref="distance"/> when comparing against another squared distance, as it avoids a square root.
            /// </summary>
            public readonly float sqrDistance => m_SqrDistance;

            /// <summary>
            /// The distance between the closest points.
            /// This is calculated from <see cref="sqrDistance"/> on each access, so prefer that when a squared distance will do.
            /// </summary>
            public readonly float distance => Mathf.Sqrt(m_SqrDistance);

            /// <summary>
            /// Ascending distance sort comparer.
            /// </summary>
            public readonly struct SortAscendingOrder : IComparer<SegmentDistanceResult>
            {
                /// <undoc/>
                readonly int IComparer<SegmentDistanceResult>.Compare(SegmentDistanceResult x, SegmentDistanceResult y) => x.m_SqrDistance.CompareTo(y.m_SqrDistance);
            }

            /// <undoc/>
            public override string ToString() => $"closest1={m_Closest1}, closest2={m_Closest2}, distance={Mathf.Sqrt(m_SqrDistance)}";

            #region Internal

            readonly Vector2 m_Closest1;
            readonly Vector2 m_Closest2;
            readonly float m_Fraction1;
            readonly float m_Fraction2;
            readonly float m_SqrDistance;

            #endregion
        }

        /// <summary>
        /// Describes the motion of a shape for a time-of-impact calculation.
        /// The shape is defined with respect to the body origin.
        /// </summary>
        [Serializable]
        [StructLayout(LayoutKind.Sequential)]
        public record struct ShapeSweep
        {
            /// <summary>
            /// The local center of mass.
            /// </summary>
            public Vector2 localCOM { readonly get => m_LocalCOM; set => m_LocalCOM = value; }

            /// <summary>
            /// The world center of mass start position.
            /// </summary>
            public Vector2 positionStart { readonly get => m_PositionStart; set => m_PositionStart = value; }

            /// <summary>
            /// The world center of mass end position.
            /// </summary>
            public Vector2 positionEnd { readonly get => m_PositionEnd; set => m_PositionEnd = value; }

            /// <summary>
            /// The world rotation start.
            /// </summary>
            public PhysicsRotate rotationStart { readonly get => m_RotationStart; set => m_RotationStart = value; }

            /// <summary>
            /// The world rotation end.
            /// </summary>
            public PhysicsRotate rotationEnd { readonly get => m_RotationEnd; set => m_RotationEnd = value; }

            /// <undoc/>
            public override readonly string ToString() => base.ToString();

            #region Internal

            [SerializeField] Vector2 m_LocalCOM;
            [SerializeField] Vector2 m_PositionStart;
            [SerializeField] Vector2 m_PositionEnd;
            [SerializeField] PhysicsRotate m_RotationStart;
            [SerializeField] PhysicsRotate m_RotationEnd;

            #endregion
        }

        /// <summary>
        /// The input for time-of-impact query.
        /// </summary>
        [Serializable]
        [StructLayout(LayoutKind.Sequential)]
        public record struct TimeOfImpactInput
        {
            /// <summary>
            /// The proxy for shape A.
            /// </summary>
            public PhysicsShape.ShapeProxy shapeProxyA { readonly get => m_ShapeProxyA; set => m_ShapeProxyA = value; }

            /// <summary>
            /// The proxy for shape B.
            /// </summary>
            public PhysicsShape.ShapeProxy shapeProxyB { readonly get => m_ShapeProxyB; set => m_ShapeProxyB = value; }

            /// <summary>
            /// The movement of shape A.
            /// </summary>
            public ShapeSweep shapeSweepA { readonly get => m_ShapeSweepA; set => m_ShapeSweepA = value; }

            /// <summary>
            /// The movement of shape B.
            /// </summary>
            public ShapeSweep shapeSweepB { readonly get => m_ShapeSweepB; set => m_ShapeSweepB = value; }

            /// <summary>
            /// The sweep interval in the range [0, maxFraction].
            /// </summary>
            public float maxFraction { readonly get => m_MaxFraction; set => m_MaxFraction = value; }

            /// <undoc/>
            public override readonly string ToString() => base.ToString();

            #region Internal

            [SerializeField] PhysicsShape.ShapeProxy m_ShapeProxyA;
            [SerializeField] PhysicsShape.ShapeProxy m_ShapeProxyB;
            [SerializeField] ShapeSweep m_ShapeSweepA;
            [SerializeField] ShapeSweep m_ShapeSweepB;
            [SerializeField] float m_MaxFraction;

            #endregion
        }

        /// <summary>
        /// Time-of-impact result from time-of-impact query.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        public readonly record struct TimeOfImpactResult
        {
            /// <summary>
            /// Describes the time-of-impact state.
            /// </summary>
            public enum State
            {
                /// <summary>
                /// The query encountered an error and returned an unknown result.
                /// This should not happen unless a serious issue was encountered.
                /// </summary>
	            Unknown,

                /// <summary>
                /// The query failed to find a good result.
                /// The query ran out of iterations finding an impact.
                /// </summary>
	            Failed,

                /// <summary>
                /// The shapes were initially overlapped.
                /// </summary>
	            Overlapped,

                /// <summary>
                /// An impact was detected.
                /// </summary>
	            Hit,

                /// <summary>
                /// No impact was detected during the interval.
                /// </summary>
	            Separated
            }

            /// <summary>
            /// The point of contact.
            /// </summary>
            public readonly Vector2 point => m_Point;

            /// <summary>
            /// The surface normal at the point of contact.
            /// </summary>
            public readonly Vector2 normal => m_Normal;

            /// <summary>
            /// The impact state.
            /// </summary>
            public readonly State impactState => m_ImpactState;

            /// <summary>
            /// The sweep time of the collision interval in the range [0, maxFraction].
            /// </summary>
            public readonly float fraction => m_Fraction;

            /// <summary>
            /// Ascending distance sort comparer.
            /// </summary>
            public readonly struct SortAscendingOrder : IComparer<TimeOfImpactResult>
            {
                /// <undoc/>
                readonly int IComparer<TimeOfImpactResult>.Compare(TimeOfImpactResult x, TimeOfImpactResult y) => x.fraction.CompareTo(y.fraction);
            }

            /// <undoc/>
            public override string ToString() => base.ToString();

            #region Internal

            readonly State m_ImpactState;
            readonly Vector2 m_Point;
            readonly Vector2 m_Normal;
            readonly float m_Fraction;

            #endregion
        }
    }
}
