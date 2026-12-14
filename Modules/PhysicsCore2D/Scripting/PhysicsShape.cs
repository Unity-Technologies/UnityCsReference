// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

using Unity.Collections;
using UnityEngine;
using UnityEngine.Internal;
using UnityEngine.Scripting.APIUpdating;
using UnityEngine.Serialization;
using static Unity.U2D.Physics.Scripting2D;

namespace Unity.U2D.Physics
{
    /// <summary>
    /// A shape is attached to a body and defines an area to which two distinct types of behaviour are handled:
    ///
    ///- Collision: Contacts between shapes produce a collision response on their respective bodies, assuming their body type is Dynamic.
    ///- Trigger: Contacts between shapes do not produce a collision response, only the fact that they're overlapping is reported.
    ///
    /// An unlimited number of shapes can be attached to a single body, known as a compound body.
    /// A shape is automatically destroyed when the body it is attached to is destroyed. A shape cannot exist unattached from a body.
    /// </summary>
    /// <remarks>
    /// Collisions between shapes are enabled by default. Create a shape with <see cref="PhysicsBody.CreateShape(CircleGeometry, PhysicsShapeDefinition)"/> and configure it with <see cref="PhysicsShapeDefinition"/>.
    /// </remarks>
    /// <example>
    /// <code lang="cs">
    /// <![CDATA[
    /// // Attach a circle shape to a body.
    /// using UnityEngine;
    /// using Unity.U2D.Physics;
    ///
    /// public class CreateShapeExample : MonoBehaviour
    /// {
    ///     void Start()
    ///     {
    ///         PhysicsWorld world = PhysicsWorld.defaultWorld;
    ///         PhysicsBody body = world.CreateBody();
    ///         PhysicsShape shape = body.CreateShape(new CircleGeometry { radius = 1.5f });
    ///     }
    /// }
    /// ]]>
    /// </code>
    /// </example>
    /// <seealso cref="PhysicsBody"/>
    /// <seealso cref="PhysicsShapeDefinition"/>
    [StructLayout(LayoutKind.Sequential)]
    [MovedFrom(autoUpdateAPI: ScriptUpdateConstants.AutoUpdateAPI, sourceNamespace: ScriptUpdateConstants.SourceNamespace, sourceAssembly: ScriptUpdateConstants.SourceAssembly)]
    public readonly partial struct PhysicsShape : IPhysicsHandle<PhysicsShape>, IEquatable<PhysicsShape>
    {
        #region Handle

        /// <undoc/>
        readonly PhysicsHandle m_PhysicsHandle;

        /// <summary>
        /// Create a shape from a physics handle.
        /// 
        /// NOTE: You must ensure that the physics handle represents the correct object type otherwise hard to detect bugs can occur.
        /// </summary>
        /// <param name="physicsHandle">The physics handle to use.</param>
        public PhysicsShape(PhysicsHandle physicsHandle) { m_PhysicsHandle = physicsHandle; }

        /// <summary>
        /// Get the physics handle.
        /// </summary>
        public readonly PhysicsHandle physicsHandle => m_PhysicsHandle;

        /// <undoc/>
        public override readonly string ToString() => $"{m_PhysicsHandle}, isValid={isValid}";

        #endregion

        #region Equality

        /// <undoc/>
        public override bool Equals(object obj) => obj is PhysicsShape other && Equals(other);

        /// <undoc/>
        public bool Equals(PhysicsShape other) => m_PhysicsHandle == other.m_PhysicsHandle;

        /// <undoc/>
        public static bool operator ==(PhysicsShape lhs, PhysicsShape rhs) => lhs.Equals(rhs);

        /// <undoc/>
        public static bool operator !=(PhysicsShape lhs, PhysicsShape rhs) => !(lhs == rhs);

        /// <undoc/>
        public override int GetHashCode() => m_PhysicsHandle.GetHashCode();


        #endregion

        /// <undoc/>
        public static implicit operator ShapeProxy(PhysicsShape physicsShape) => physicsShape.CreateShapeProxy();

        /// <summary>
        /// The type of shape.
        /// Some shapes are "closed" meaning they have an interior which will produce contacts.
        /// Some shapes are "open" meaning they do not have an interior and will only produce contacts when their boundary is intersected.
        /// </summary>
        public enum ShapeType
        {
            /// <summary>
            /// A circle with an offset. This is a closed shape.
            /// See <see cref="CircleGeometry"/>.
            /// </summary>
            Circle,

            /// <summary>
            /// A capsule is an extruded circle. This is a closed shape.
            /// See <see cref="CapsuleGeometry"/>.
            /// </summary>
            Capsule,

            /// <summary>
            /// A line segment. This is an open shape.
            /// See <see cref="SegmentGeometry"/>.
            /// </summary>
            Segment,

            /// <summary>
            /// A convex polygon. This is a closed shape.
            /// See <see cref="PolygonGeometry"/>.
            /// </summary>
            Polygon,

            /// <summary>
            /// A Chain of line segments that are joined together with other line segments. This is an open shape.
            /// This is indirectly created and owned by a chain.
            /// See <see cref="ChainSegmentGeometry"/> and <see cref="ChainGeometry"/>.
            /// </summary>
            ChainSegment
        }

        /// <summary>
        /// Defines the dynamics of a surface on a shape.
        /// </summary>
        [Serializable]
        [StructLayout(LayoutKind.Sequential)]
        public partial record struct SurfaceMaterial
        {
            /// <summary>
            /// The method used to mix friction or bounciness values.
            /// </summary>
            public enum MixingMode
            {
                /// <summary>
                /// The average of both surface values.
                /// </summary>
                Average = 0,

                /// <summary>
                /// The geometric mean of both surface values.
                /// </summary>
                Mean,

                /// <summary>
                /// The product of both surface values.
                /// </summary>
                Multiply,

                /// <summary>
                /// The minium of both surface values.
                /// </summary>
                Minimum,

                /// <summary>
                /// The maximum of both surface values.
                /// </summary>
                Maximum
            }

            /// <summary>
            /// Create a default surface material.
            /// </summary>
            public SurfaceMaterial() { this = defaultMaterial; }

            /// <summary>
            /// Create a default surface material.
            /// </summary>
            /// <param name="useSettings">Controls whether the default come settings from the physics settings or not.</param>
            public SurfaceMaterial(bool useSettings) { this = PhysicsShape_GetDefaultSurfaceMaterial(useSettings); }

            /// <summary>
            /// Get the default surface material.
            /// </summary>
            public static SurfaceMaterial defaultMaterial => PhysicsShape_GetDefaultSurfaceMaterial(true);

            /// <summary>
            /// The Coulomb (dry) friction coefficient, usually in the range [0, 1].
            /// </summary>
            public float friction { readonly get => m_Friction; set => m_Friction = Mathf.Max(0.0f, value); }

            /// <summary>
	        /// The bounciness (coefficient of restitution) usually in the range [0, 1].
            /// </summary>
            public float bounciness { readonly get => m_Bounciness; set => m_Bounciness = Mathf.Max(0.0f, value); }

            /// <summary>
            /// Defines the method used when mixing the friction values of two shapes to form a contact.
            /// </summary>
            public MixingMode frictionMixing { readonly get => m_FrictionMixing; set => m_FrictionMixing = value; }

            /// <summary>
            /// Defines the method used when mixing the bounciness values of two shapes to form a contact.
            /// </summary>
            public MixingMode bouncinessMixing { readonly get => m_BouncinessMixing; set => m_BouncinessMixing = value; }

            /// <summary>
            /// The priority for mixing the <see cref="PhysicsShape.friction"/> properties when two shapes come into contact.
            /// If the priority of one shape is higher than the other shape then the higher priority <see cref="PhysicsShape.SurfaceMaterial.frictionMixing"/> will be used.
            /// If the priority of both shapes are the same then simply the higher enumeration value of <see cref="PhysicsShape.SurfaceMaterial.MixingMode"/> from both shapes will be used.
            /// </summary>
            public UInt16 frictionPriority {  readonly get => m_FrictionPriority; set => m_FrictionPriority = value;}

            /// <summary>
            /// The priority for mixing the <see cref="PhysicsShape.bounciness"/> properties when two shapes come into contact.
            /// If the priority of one shape is higher than the other shape then the higher priority <see cref="PhysicsShape.SurfaceMaterial.bouncinessMixing"/> will be used.
            /// If the priority of both shapes are the same then simply the higher enumeration value of <see cref="PhysicsShape.SurfaceMaterial.MixingMode"/> from both shapes will be used.
            /// </summary>
            public UInt16 bouncinessPriority {  readonly get => m_BouncinessPriority; set => m_BouncinessPriority = value;}

            /// <summary>
	        /// The rolling resistance usually in the range [0, 1].
            /// </summary>
            public float rollingResistance { readonly get => m_RollingResistance; set => m_RollingResistance = Mathf.Max(0.0f, value); }

            /// <summary>
	        /// The tangent (surface) speed.
            /// </summary>
	        public float tangentSpeed { readonly get => m_TangentSpeed; set => m_TangentSpeed = value; }

            /// <summary>
            /// Custom debug draw color. Any color value other than (0,0,0,0) will be used to render the shape.
            /// This value is passed back when using the <see cref="PhysicsWorld"/> drawing.
            /// The alpha value here is always ignored.
            /// </summary>
            public Color32 customColor { readonly get => m_CustomColor; set => m_CustomColor = value; }

            /// <undoc/>
            public override readonly string ToString() => $"friction={m_Friction}, bounciness={m_Bounciness}";

            #region Internal

            [SerializeField] [Min(0.0f)] float m_Friction;
            [SerializeField] [Min(0.0f)] float m_Bounciness;
            [FormerlySerializedAs("m_FrictionCombine")][SerializeField] MixingMode m_FrictionMixing;
            [FormerlySerializedAs("m_BouncinessCombine")][SerializeField] MixingMode m_BouncinessMixing;
            [SerializeField] [Range(0, UInt16.MaxValue)] UInt16 m_FrictionPriority;
            [SerializeField] [Range(0, UInt16.MaxValue)] UInt16 m_BouncinessPriority;
            [SerializeField] [Min(0.0f)] float m_RollingResistance;
	        [SerializeField] float m_TangentSpeed;
            [SerializeField] Color32 m_CustomColor;

            #endregion
        }

        /// <summary>
        /// A contact manifold describes the contact points between colliding shapes.
        /// Speculative collision is used so some contact points may be separated, a property available per-contact.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        public record struct ContactManifold : IEnumerable<ContactManifold.ManifoldPoint>
        {
            /// <summary>
            /// The unit normal vector in world space, pointing from shape A to shape B.
            /// During a pre-contact callback this may be modified, and the solver uses the new value this step.
            /// It must stay unit length.
            /// If the callback leaves the manifold invalid, whether a non-unit normal, a non-finite value, or a point count outside [0, 2], the whole edit is discarded and the manifold is restored for that step.
            /// </summary>
            public Vector2 normal { readonly get => m_Normal; set => m_Normal = value; }

            /// <summary>
	        /// Angular impulse applied for rolling resistance (N * m * s = kg * m^2 / s).
            /// </summary>
	        public readonly float rollingImpulse => m_RollingImpulse;

            /// <summary>
            /// The manifold points, up to two are possible.
            /// This is a read-only view of the points, so use the indexer on the manifold to change one during a pre-contact callback.
            /// </summary>
            public readonly ManifoldPointArray points => m_Points;

            /// <summary>
            /// The number of manifold points available, in the range [0, 2].
            /// During a pre-contact callback this may be lowered, and setting it to zero cancels the contact so it is not solved this step.
            /// </summary>
            public int pointCount { readonly get => m_PointCount; set => m_PointCount = value; }

            /// <summary>
            /// The number of manifold points available that are speculative, in the range [0, 2].
            /// </summary>
            public readonly int speculativePointCount => m_Points.speculativePointCount;

            /// <summary>
            /// Contains all the detail related to the geometry and dynamics of the contact.
            /// You may use the <see cref="ManifoldPoint.totalNormalImpulse"/> to determine if there was an interaction during the time step.
            /// </summary>
            [StructLayout(LayoutKind.Sequential)]
            public record struct ManifoldPoint
            {
                /// <summary>
                /// The contact point on the first shape's surface, in world space.
                /// Sampled when the contact is updated, so it lags behind when contact recycling is used.
                /// </summary>
                /// <remarks>
                /// This is read-only during a pre-contact callback, as the solver does not read it.
                /// </remarks>
                public readonly Vector2 pointA => m_PointA;

                /// <summary>
                /// The contact point on the second shape's surface, in world space.
                /// Sampled when the contact is updated, so it lags behind when contact recycling is used.
                /// </summary>
                /// <remarks>
                /// This is read-only during a pre-contact callback, as the solver does not read it.
                /// </remarks>
                public readonly Vector2 pointB => m_PointB;

                /// <summary>
                /// Location of the contact point in world space.
                /// </summary>
                [Obsolete("point has been deprecated. Use pointA or pointB instead. (UnityUpgradable) -> pointA", false)]
                public readonly Vector2 point => m_PointA;

                /// <summary>
                /// Location of the contact point relative to shapeA's origin in world space.
                /// During a pre-contact callback this may be modified, and the solver uses the new value this step.
                /// </summary>
                public Vector2 anchorA { readonly get => m_AnchorA; set => m_AnchorA = value; }

                /// <summary>
                /// Location of the contact point relative to shapeB's origin in world space.
                /// During a pre-contact callback this may be modified, and the solver uses the new value this step.
                /// </summary>
                public Vector2 anchorB { readonly get => m_AnchorB; set => m_AnchorB = value; }

                /// <summary>
                /// The separation of the contact point, negative if penetrating.
                /// During a pre-contact callback this may be modified, and the solver uses the new value this step.
                /// </summary>
                public float separation { readonly get => m_Separation; set => m_Separation = value; }

                /// <summary>
                /// The impulse along the manifold normal vector.
                /// During a pre-contact callback this may be modified to seed the solver's warm start for this step.
                /// </summary>
                public float normalImpulse { readonly get => m_NormalImpulse; set => m_NormalImpulse = value; }

                /// <summary>
                /// The friction impulse.
                /// During a pre-contact callback this may be modified to seed the solver's warm start for this step.
                /// </summary>
                public float tangentImpulse { readonly get => m_TangentImpulse; set => m_TangentImpulse = value; }

                /// <summary>
                /// The total normal impulse applied across sub-stepping and restitution.
                /// This includes the warm starting impulse, the sub-step delta impulse, and the restitution impulse.
                /// This can be used to identify speculative contact points that had an interaction during the simulation step.
                /// </summary>
                public readonly float totalNormalImpulse => m_TotalNormalImpulse;

                /// <summary>
                /// The speed the two shapes were moving towards or away from each other along the manifold normal at the start of the simulation step, in meters per second.
                /// A negative value means the shapes were approaching.
                /// This is always measured when the contact is bouncy (a bounciness above zero) or either shape has hit events enabled.
                /// Otherwise it is usually zero but can hold a measured value, so only rely on it under those conditions.
                /// </summary>
                public readonly float normalVelocity => m_NormalVelocity;

                /// <summary>
                /// Uniquely identifies a contact point between two shapes.
                /// This should not be confused with <see cref="PhysicsShape.ContactId"/>.
                /// </summary>
                public readonly UInt16 id => m_Id;

                /// <summary>
                /// Did this contact point exist the previous step?
                /// </summary>
                public readonly bool persisted => m_Persisted;

                /// <summary>
                /// Is the contact point speculative i.e. not currently interacting?
                /// </summary>
                public readonly bool speculative => totalNormalImpulse == 0.0f;

                /// <undoc/>
                public override readonly string ToString() => $"point={m_PointA}, separation={m_Separation}";

                #region Internal

                // Field order mirrors the native b2ManifoldPoint memory layout exactly and must change with it.
                Vector2 m_AnchorA;
                Vector2 m_AnchorB;
                float m_Separation;
                float m_NormalImpulse;
                float m_TangentImpulse;
                readonly float m_TotalNormalImpulse;
                readonly float m_NormalVelocity;
                readonly float m_BaseSeparation; // We don't want to expose this as it's not that useful.
                readonly UInt16 m_Id;
                readonly bool m_Persisted;
                readonly Vector2 m_PointA;
                readonly Vector2 m_PointB;

                #endregion
            }

            /// <summary>
            /// Fixed-sized manifold point array.
            /// </summary>
            [StructLayout(LayoutKind.Sequential)]
            public record struct ManifoldPointArray
            {
                /// <summary>
                /// Manifold Point #0.
                /// </summary>
                public readonly ManifoldPoint contactInfo0 => m_ContactInfo0;

                /// <summary>
                /// Manifold Point #1.
                /// </summary>
                public readonly ManifoldPoint contactInfo1 => m_ContactInfo1;

                /// <summary>
                /// Indexer to access the manifold points in the array.
                /// </summary>
                /// <remarks>
                /// The setter is only useful during a pre-contact callback, where writing a point back applies the change to the contact this step.
                /// </remarks>
                /// <param name="index">The index of the manifold point required (must be 0 or 1).</param>
                /// <returns>The specified manifold point.</returns>
                /// <exception cref="System.IndexOutOfRangeException">Thrown if the index is not 0 or 1.</exception>
                public unsafe ManifoldPoint this[int index]
                {
                    [MethodImpl(MethodImplOptions.AggressiveInlining)]
                    readonly get
                    {
                        if (index >= 0 && index < 2)
                        {
                            fixed (ManifoldPoint* pThis = &m_ContactInfo0)
                            {
                                return pThis[index];
                            }
                        }

                        throw new IndexOutOfRangeException($"{index} must be in the range [0, 1]");
                    }

                    [MethodImpl(MethodImplOptions.AggressiveInlining)]
                    set
                    {
                        if (index >= 0 && index < 2)
                        {
                            fixed (ManifoldPoint* pThis = &m_ContactInfo0)
                            {
                                pThis[index] = value;
                                return;
                            }
                        }

                        throw new IndexOutOfRangeException($"{index} must be in the range [0, 1]");
                    }
                }

                /// <summary>
                /// The number of manifold points available that are speculative, in the range [0, 2].
                /// </summary>
                public readonly int speculativePointCount => (m_ContactInfo0.speculative ? 1 : 0) + (m_ContactInfo1.speculative ? 1 : 0);

                /// <undoc/>
                public override readonly string ToString() => base.ToString();

                #region Internal

                ManifoldPoint m_ContactInfo0;
                ManifoldPoint m_ContactInfo1;

                #endregion
            }

            /// <summary>
            /// Indexer to access the manifold points.
            /// </summary>
            /// <remarks>
            /// The getter is bounded by the current point count, while the setter accepts index 0 or 1 so a point can be written during a pre-contact callback.
            /// </remarks>
            /// <param name="index">The index of the manifold point required. The getter requires an index below the point count, the setter requires 0 or 1.</param>
            /// <returns>The specified manifold point.</returns>
            /// <exception cref="System.IndexOutOfRangeException">Thrown if the index is out of range.</exception>
            public ManifoldPoint this[int index]
            {
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                readonly get
                {
                    if (index >= 0 && index < pointCount)
                        return points[index];

                    throw new IndexOutOfRangeException($"{index} is not valid. The current number of valid points is {pointCount}");
                }

                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                set
                {
                    if (index >= 0 && index < 2)
                    {
                        m_Points[index] = value;
                        return;
                    }

                    throw new IndexOutOfRangeException($"{index} must be in the range [0, 1]");
                }
            }

            /// <undoc/>
            public override readonly string ToString() => $"pointCount={m_PointCount}, normal={m_Normal}";

            #region Internal

            Vector2 m_Normal;
	        readonly float m_RollingImpulse;
            ManifoldPointArray m_Points;
            int m_PointCount;

            #endregion

            #region Enumeration

            /// <undoc/>
            public readonly IEnumerator<ManifoldPoint> GetEnumerator() => new ManifoldPointIterator(this);

            /// <undoc/>
            readonly IEnumerator IEnumerable.GetEnumerator() => new ManifoldPointIterator(this);

            /// <undoc/>
            public struct ManifoldPointIterator : IEnumerator<ManifoldPoint>
            {
                private ContactManifold m_ContactManifold;
                private int m_PointIndex;

                /// <undoc/>
                public ManifoldPointIterator(ContactManifold contactManifold)
                {
                    m_ContactManifold = contactManifold;
                    m_PointIndex = -1;
                }

                /// <undoc/>
                readonly ManifoldPoint IEnumerator<ManifoldPoint>.Current => m_ContactManifold[m_PointIndex];

                /// <undoc/>
                readonly object Current => m_ContactManifold[m_PointIndex];

                /// <undoc/>
                readonly object IEnumerator.Current => Current;

                /// <undoc/>
                bool IEnumerator.MoveNext() => ++m_PointIndex < m_ContactManifold.pointCount;

                /// <undoc/>
                void IEnumerator.Reset() => m_PointIndex = -1;

                /// <undoc/>
                readonly void IDisposable.Dispose() { }
            }

            #endregion
        }

        /// <summary>
        /// The contact between two shapes. By convention the manifold normal points from shape A to shape B.
        /// See <see cref="PhysicsBody.GetContacts"/> and <see cref="PhysicsShape.GetContacts"/>.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        public readonly record struct Contact
        {
            /// <summary>
	        /// The unique Id of this contact.
            /// This contact is volatile and may be destroyed automatically when the world is modified or simulated therefore it should always be checked for validity with <see cref="ContactId.isValid"/>.
            /// </summary>
            public readonly ContactId contactId => m_ContactId;

            /// <summary>
            /// One of the shapes involved in the contact.
            /// </summary>
            public readonly PhysicsShape shapeA => m_ShapeA;

            /// <summary>
            /// The other shape involved in the contact.
            /// </summary>
            public readonly PhysicsShape shapeB => m_ShapeB;

            /// <summary>
            /// The contact manifold describing the contact.
            /// </summary>
            public readonly ContactManifold manifold => m_Manifold;

            /// <undoc/>
            public override string ToString() => $"shapeA=({m_ShapeA}), shapeB=({m_ShapeB})";

            #region Internal

            readonly ContactId m_ContactId;
            readonly PhysicsShape m_ShapeA;
            readonly PhysicsShape m_ShapeB;
            readonly ContactManifold m_Manifold;

            #endregion
        }

        /// <summary>
	    /// The unique Id of the contact.
        /// This contact is volatile and may be destroyed automatically when the world is modified or simulated therefore it should always be checked for validity.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        public readonly record struct ContactId
        {
            #region Id

            private readonly Int32 m_IndexId;
            private readonly UInt16 m_WorldId;
            private readonly UInt16 m_Padding;
            private readonly Int32 m_GenerationId;

            /// <undoc/>
            public override readonly string ToString() => $"index={m_IndexId}, world={m_WorldId}, generation={m_GenerationId}, isValid={isValid}";

            #endregion

            /// <summary>
            /// Check if the contact is valid or not.
            /// </summary>
            public readonly bool isValid => PhysicsContactId_IsValid(this);

            /// <summary>
            /// Get the contact.
            /// </summary>
            public readonly Contact contact => PhysicsContactId_GetContact(this);
        }

        /// <summary>
        /// The mode used for the <see cref="PhysicsShape.ContactFilter"/> when determining if two <see cref="PhysicsShape"/> can contact.
        /// See <see cref="PhysicsCoreSettings2D.contactFilterMode"/>.
        /// </summary>
        /// <remarks>
        /// This is the project-wide mode. A world can use its own mode instead, set with <see cref="PhysicsWorldDefinition.contactFilterModeOverride"/> or <see cref="PhysicsWorld.contactFilterModeOverride"/>.
        /// </remarks>
        public enum ContactFilterMode
        {
            /// <summary>
            /// This mode will produce a contact if both <see cref="PhysicsShape"/> agree, effectively an AND operation.
            /// A contact will be produced if the following is true: (contactFilterA.contacts AND-MASK contactFilterB.categories) AND (contactFilterA.categories AND-MASK contactFilterB.contacts).
            /// How the <see cref="PhysicsShape.ContactFilter.groupIndex"/> is used is determined by <see cref="PhysicsShape.ContactFilterGroupMode"/>.
            /// </summary>
            Both,

            /// <summary>
            /// This mode will produce a contact if either <see cref="PhysicsShape"/> agree, effectively an OR operation.
            /// A contact will be produced if the following is true: (contactFilterA.contacts AND-MASK contactFilterB.categories ) OR (contactFilterA.categories AND-MASK contactFilterB.contacts).
            /// How the <see cref="PhysicsShape.ContactFilter.groupIndex"/> is used is determined by <see cref="PhysicsShape.ContactFilterGroupMode"/>.
            /// </summary>
            Either
        }

        /// <summary>
        /// The mode used to determine how <see cref="PhysicsShape.ContactFilter.groupIndex"/> is used.
        /// </summary>
        /// <remarks>
        /// This is the project-wide mode, set with <see cref="PhysicsCoreSettings2D.contactFilterGroupMode"/>.
        /// A world can use its own mode instead, set with <see cref="PhysicsWorldDefinition.contactFilterGroupModeOverride"/> or <see cref="PhysicsWorld.contactFilterGroupModeOverride"/>.
        /// </remarks>
        public enum ContactFilterGroupMode
        {
            /// <summary>
            /// In this mode, the <see cref="PhysicsShape.ContactFilter.groupIndex"/> is used to control if contacts are never created (negative) or always created (positive).
            /// A non-zero group always overrides the <see cref="PhysicsShape.ContactFilter.categories"/> and <see cref="PhysicsShape.ContactFilter.contacts"/> masks.
            /// A group of zero has no effect.
            /// 
            /// The rules for two shapes coming into contact are:
            /// 
            ///- If either shape has a group of zero then the group is ignored and the <see cref="PhysicsShape.ContactFilter.categories"/> and <see cref="PhysicsShape.ContactFilter.contacts"/> masks are used.
            ///- If both shapes have a non-zero but different group then the <see cref="PhysicsShape.ContactFilter.categories"/> and <see cref="PhysicsShape.ContactFilter.contacts"/> masks are used.
            ///- If both shapes have an identical and positive group then they will always produce a contact.
            ///- If both shapes have an identical and negative group then they will never produce a contact.
            /// </summary>
            Group = 0,

            /// <summary>
            /// In this mode, the <see cref="PhysicsShape.ContactFilter.groupIndex"/> isolates shapes into separate groups, and only shapes in the same group can make contact, as decided by the <see cref="PhysicsShape.ContactFilter.categories"/> and <see cref="PhysicsShape.ContactFilter.contacts"/> masks.
            ///
            /// The rules for two shapes coming into contact are:
            ///
            ///- If both shapes have an identical group then the <see cref="PhysicsShape.ContactFilter.categories"/> and <see cref="PhysicsShape.ContactFilter.contacts"/> masks are used.
            ///- If both shapes have a different group then they will never produce a contact irrelevant of the <see cref="PhysicsShape.ContactFilter.categories"/> and <see cref="PhysicsShape.ContactFilter.contacts"/> mask configuration.
            ///- A group of zero is used like any other group but is also the default therefore if unchanged, the <see cref="PhysicsShape.ContactFilter.categories"/> and <see cref="PhysicsShape.ContactFilter.contacts"/> masks are used by default.
            /// </summary>
            Isolate = 1,

            [ExcludeFromDocs]
            [EditorBrowsable(EditorBrowsableState.Never)]
            [Obsolete("PhysicsShape.ContactFilterGroupMode.Filtering is deprecated, please use PhysicsShape.ContactFilterGroupMode.Isolate instead. (UnityUpgradable) -> Isolate", false)]
            Filtering = Isolate
        }

        /// <summary>
        /// Options for whether one world uses the project-wide contact filter mode or its own.
        /// The contact filter mode decides whether two shapes need both of their contact filters to accept each other before they make contact, or only one.
        /// Each world can use its own mode, so worlds with different filtering rules can run side by side.
        /// </summary>
        /// <remarks>
        /// Set this with <see cref="PhysicsWorldDefinition.contactFilterModeOverride"/> when you create a world, or later with <see cref="PhysicsWorld.contactFilterModeOverride"/>.
        /// The project-wide mode is <see cref="PhysicsCoreSettings2D.contactFilterMode"/>, and <see cref="PhysicsWorld.contactFilterMode"/> reports it.
        /// The <see cref="ContactFilterModeOverride.Both"/> and <see cref="ContactFilterModeOverride.Either"/> values behave the same as <see cref="ContactFilterMode.Both"/> and <see cref="ContactFilterMode.Either"/>, but the two enums have different underlying values, so convert between them by name and never by casting.
        /// Changing the mode of a world that already has contacts makes the world check every existing contact against the new mode, which can be expensive in a large world.
        /// Set the mode before the world has contacts, typically in the world definition, rather than changing it during gameplay.
        /// </remarks>
        /// <example>
        /// <code lang="cs">
        /// <![CDATA[
        /// // Create a world where two shapes make contact only when both of their contact filters accept each other,
        /// // whatever contact filter mode the project settings use.
        /// using UnityEngine;
        /// using Unity.U2D.Physics;
        ///
        /// public class ContactFilterModeOverrideExample : MonoBehaviour
        /// {
        ///     void Start()
        ///     {
        ///         PhysicsWorldDefinition worldDefinition = new PhysicsWorldDefinition();
        ///         worldDefinition.contactFilterModeOverride = PhysicsShape.ContactFilterModeOverride.Both;
        ///         PhysicsWorld world = PhysicsWorld.Create(worldDefinition);
        ///     }
        /// }
        /// ]]>
        /// </code>
        /// </example>
        public enum ContactFilterModeOverride
        {
            /// <summary>
            /// Uses the contact filter mode from the project settings.
            /// </summary>
            /// <remarks>
            /// If the project setting changes, the world follows it and checks its existing contacts against the new mode.
            /// See <see cref="PhysicsCoreSettings2D.contactFilterMode"/>.
            /// </remarks>
            Global,

            /// <summary>
            /// Makes contact between two shapes only when both of their contact filters accept each other.
            /// </summary>
            /// <remarks>
            /// See <see cref="ContactFilterMode.Both"/>.
            /// </remarks>
            Both,

            /// <summary>
            /// Makes contact between two shapes when either of their contact filters accepts the other.
            /// </summary>
            /// <remarks>
            /// See <see cref="ContactFilterMode.Either"/>.
            /// </remarks>
            Either
        }

        /// <summary>
        /// Options for whether one world uses the project-wide contact filter group mode or its own.
        /// The contact filter group mode decides how the group index of each shape's contact filter affects whether two shapes make contact.
        /// Each world can use its own mode, so worlds with different grouping rules can run side by side.
        /// </summary>
        /// <remarks>
        /// Set this with <see cref="PhysicsWorldDefinition.contactFilterGroupModeOverride"/> when you create a world, or later with <see cref="PhysicsWorld.contactFilterGroupModeOverride"/>.
        /// The project-wide mode is <see cref="PhysicsCoreSettings2D.contactFilterGroupMode"/>, and <see cref="PhysicsWorld.contactFilterGroupMode"/> reports it.
        /// The <see cref="ContactFilterGroupModeOverride.Group"/> and <see cref="ContactFilterGroupModeOverride.Isolate"/> values behave the same as <see cref="ContactFilterGroupMode.Group"/> and <see cref="ContactFilterGroupMode.Isolate"/>, but the two enums have different underlying values, so convert between them by name and never by casting.
        /// Changing the mode of a world that already has contacts makes the world check every existing contact against the new mode, which can be expensive in a large world.
        /// Set the mode before the world has contacts, typically in the world definition, rather than changing it during gameplay.
        /// The group index has no effect on queries, so this mode does not change query results.
        /// </remarks>
        /// <example>
        /// <code lang="cs">
        /// <![CDATA[
        /// // Create a world where shapes only make contact with shapes that share their group index,
        /// // whatever contact filter group mode the project settings use.
        /// using UnityEngine;
        /// using Unity.U2D.Physics;
        ///
        /// public class ContactFilterGroupModeOverrideExample : MonoBehaviour
        /// {
        ///     void Start()
        ///     {
        ///         PhysicsWorldDefinition worldDefinition = new PhysicsWorldDefinition();
        ///         worldDefinition.contactFilterGroupModeOverride = PhysicsShape.ContactFilterGroupModeOverride.Isolate;
        ///         PhysicsWorld world = PhysicsWorld.Create(worldDefinition);
        ///     }
        /// }
        /// ]]>
        /// </code>
        /// </example>
        public enum ContactFilterGroupModeOverride
        {
            /// <summary>
            /// Uses the contact filter group mode from the project settings.
            /// </summary>
            /// <remarks>
            /// If the project setting changes, the world follows it and checks its existing contacts against the new mode.
            /// See <see cref="PhysicsCoreSettings2D.contactFilterGroupMode"/>.
            /// </remarks>
            Global,

            /// <summary>
            /// Uses a shared non-zero group index to always allow contact (positive) or never allow it (negative), regardless of the contact filter masks.
            /// </summary>
            /// <remarks>
            /// See <see cref="ContactFilterGroupMode.Group"/> for the full rules.
            /// </remarks>
            Group,

            /// <summary>
            /// Allows contact only between shapes with the same group index, and then only if their contact filter masks also allow it.
            /// </summary>
            /// <remarks>
            /// See <see cref="ContactFilterGroupMode.Isolate"/> for the full rules.
            /// </remarks>
            Isolate
        }

        /// <summary>
        /// A contact filter is used to control what contacts are created when intersecting other shapes.
        /// A contact filter contains a filter with the addition of a group index allowing overrides to the filter.
        ///
        /// See <see cref="ContactFilterMode"/>.
        /// </summary>
        /// <remarks>
        /// Build a `PhysicsMask` for the layer the object is on and another `PhysicsMask` for the layers it collides with. Pass both into a `ContactFilter` and assign it to <see cref="PhysicsShapeDefinition.contactFilter"/> before you create the shape.
        /// `PhysicsLayers.GetLayerMask` gets the layer mask whether the project uses GameObject layers or the Physics Core 2D API layers.
        /// Use <see cref="PhysicsMask.All"/> to represent all layers, or <see cref="PhysicsMask.None"/> to represent no layers.
        /// </remarks>
        /// <example>
        /// <code lang="cs">
        /// <![CDATA[
        /// // The following example sets a falling circle to be on the MyNewLayer layer
        /// // and collide only with other MyNewLayer layer objects. Create a Physics Core
        /// // Settings 2D asset, enable Use Physics Layers, and add a layer called MyNewLayer
        /// // before you enter Play mode.
        /// using UnityEngine;
        /// using Unity.U2D.Physics;
        ///
        /// public class ContactFilters : MonoBehaviour
        /// {
        ///     void Start()
        ///     {
        ///         CircleGeometry smallCircleShape = new CircleGeometry { radius = 0.5f };
        ///         CircleGeometry largeCircleShape = new CircleGeometry { radius = 3f };
        ///
        ///         PhysicsWorld world = PhysicsWorld.defaultWorld;
        ///
        ///         // Create a small falling circle.
        ///         PhysicsBody object1 = world.CreateBody(new PhysicsBodyDefinition
        ///         {
        ///             position = new Vector2(0.5f, 8f),
        ///             type = PhysicsBody.BodyType.Dynamic
        ///         });
        ///
        ///         // Create a shape on the MyNewLayer layer, which only collides with the MyNewLayer layer.
        ///         PhysicsMask objectLayer = PhysicsLayers.GetLayerMask("MyNewLayer");
        ///         PhysicsMask collisionLayer = PhysicsLayers.GetLayerMask("MyNewLayer");
        ///         PhysicsShape.ContactFilter contactFilter = new PhysicsShape.ContactFilter
        ///         {
        ///             categories = objectLayer,
        ///             contacts = collisionLayer
        ///         };
        ///         PhysicsShapeDefinition smallCircleDefinition = new PhysicsShapeDefinition
        ///         {
        ///             contactFilter = contactFilter
        ///         };
        ///         object1.CreateShape(smallCircleShape, smallCircleDefinition);
        ///
        ///         // Create a larger static circle below, on the default layer.
        ///         PhysicsBody object2 = world.CreateBody(new PhysicsBodyDefinition
        ///         {
        ///             position = new Vector2(0f, 0f),
        ///             type = PhysicsBody.BodyType.Static
        ///         });
        ///         object2.CreateShape(largeCircleShape);
        ///     }
        /// }
        /// ]]>
        /// </code>
        /// </example>
        /// <seealso cref="PhysicsMask"/>
        /// <seealso cref="PhysicsLayers.GetLayerMask"/>
        /// <seealso cref="PhysicsShapeDefinition.contactFilter"/>
        [Serializable]
        [StructLayout(LayoutKind.Sequential)]
        public record struct ContactFilter
        {
            /// <summary>
            /// Create a contact filter.
            /// See <see cref="PhysicsShape.ContactFilterMode"/>.
            /// </summary>
            /// <param name="categories">A <see cref="PhysicsMask"/> defining the categories this object is in.</param>
            /// <param name="contacts">A <see cref="PhysicsMask"/> defining the categories this object will produce contacts with.</param>
            /// <param name="groupIndex">The group index this filter belongs to. How this is used is determined by <see cref="PhysicsShape.ContactFilterGroupMode"/>.</param>
            public ContactFilter(PhysicsMask categories, PhysicsMask contacts, Int32 groupIndex = 0)
            {
                m_Categories = categories;
                m_Contacts = contacts;
                m_GroupIndex = groupIndex;
            }

            /// <summary>
            /// The categories this object is in.
            /// Usually you would only set one bit but multiple are allowed.
            /// </summary>
            public PhysicsMask categories { readonly get => m_Categories; set => m_Categories = value; }

            /// <summary>
            /// The categories this object will produce contacts with.
            /// </summary>
            public PhysicsMask contacts { readonly get => m_Contacts; set => m_Contacts = value; }

            /// <summary>
            /// The group which the contact filter uses to determine if the categories and contact masks are used.
            /// See <see cref="PhysicsShape.ContactFilterGroupMode"/> for more information.
            /// </summary>
            public Int32 groupIndex { readonly get => m_GroupIndex; set => m_GroupIndex = value; }

            /// <summary>
            /// The default categories used.
            /// </summary>
            public static readonly PhysicsMask DefaultCategories = PhysicsMask.One;

            /// <summary>
            /// The default contacts used.
            /// </summary>
            public static readonly PhysicsMask DefaultContacts = PhysicsMask.All;

            /// <summary>
            /// Get a contact filter that is all categories and contacts everything.
            /// </summary>
            public static readonly ContactFilter Everything = new(PhysicsMask.All, PhysicsMask.All);

            /// <summary>
            /// Get a default contact filter that contacts everything.
            /// </summary>
            public static readonly ContactFilter defaultFilter = new(DefaultCategories, DefaultContacts);

            /// <summary>
            /// Will this contact filter produce a contact with the specified contact filter.
            /// The term "contact" here means that if these filters were used on two <see cref="PhysicsShape"/>, would a contact be produced.
            /// </summary>
            /// <param name="filter">The other contact filter to compare against.</param>
            /// <returns>Whether a contact would be produced by both contact filters or not.</returns>
            /// <remarks>
            /// The result uses the project-wide <see cref="PhysicsWorld.contactFilterMode"/> and <see cref="PhysicsWorld.contactFilterGroupMode"/>.
            /// A world that sets <see cref="PhysicsWorld.contactFilterModeOverride"/> or <see cref="PhysicsWorld.contactFilterGroupModeOverride"/> can make a different decision for the same two filters.
            /// </remarks>
            public readonly bool CanContact(ContactFilter filter) => PhysicsShape_ContactFilter_CanContact(this, filter);

            /// <undoc/>
            public override readonly string ToString() => base.ToString();

            #region Internal

            [SerializeField] internal PhysicsMask m_Categories;
            [SerializeField] internal PhysicsMask m_Contacts;
            [SerializeField] internal Int32 m_GroupIndex;

            #endregion
        }

        /// <summary>
        /// Fixed vertex shape array.
        /// </summary>
        [Serializable]
        [StructLayout(LayoutKind.Sequential)]
        public record struct ShapeArray
        {
            /// <summary>
            /// Construct with the specified vertices.
            /// </summary>
            /// <param name="vertices">The vertices to set.</param>
            /// <exception cref="ArgumentOutOfRangeException">Thrown if the number of vertices provided is out of range.</exception>
            public ShapeArray(ReadOnlySpan<Vector2> vertices)
            {
                if (vertices.Length < 3 || vertices.Length > PhysicsConstants.MaxPolygonVertices)
                    throw new ArgumentOutOfRangeException(nameof(vertices), $"Vertex count is out of range, expected 3 to {PhysicsConstants.MaxPolygonVertices}.");

                // Copy the vertices.
                vertices.CopyTo(AsSpan(vertices.Length));
            }

            /// <summary>
            /// Vertex #0.
            /// </summary>
            public Vector2 vertex0 { readonly get => m_Vertex0; set => m_Vertex0 = value; }

            /// <summary>
            /// Vertex #1.
            /// </summary>
            public Vector2 vertex1 { readonly get => m_Vertex1; set => m_Vertex1 = value; }

            /// <summary>
            /// Vertex #2.
            /// </summary>
            public Vector2 vertex2 { readonly get => m_Vertex2; set => m_Vertex2 = value; }

            /// <summary>
            /// Vertex #3.
            /// </summary>
            public Vector2 vertex3 { readonly get => m_Vertex3; set => m_Vertex3 = value; }

            /// <summary>
            /// Vertex #4.
            /// </summary>
            public Vector2 vertex4 { readonly get => m_Vertex4; set => m_Vertex4 = value; }

            /// <summary>
            /// Vertex #5.
            /// </summary>
            public Vector2 vertex5 { readonly get => m_Vertex5; set => m_Vertex5 = value; }

            /// <summary>
            /// Vertex #6.
            /// </summary>
            public Vector2 vertex6 { readonly get => m_Vertex6; set => m_Vertex6 = value; }

            /// <summary>
            /// Vertex #7.
            /// </summary>
            public Vector2 vertex7 { readonly get => m_Vertex7; set => m_Vertex7 = value; }

            /// <summary>
            /// Accessor for the shape array.
            /// </summary>
            /// <param name="index">The index to access.</param>
            /// <returns>The array index value.</returns>
            /// <exception cref="System.IndexOutOfRangeException">Thrown if the index is not in the range [0, <see cref="PhysicsConstants.MaxPolygonVertices"/> -1].</exception>
            public unsafe ref Vector2 this[int index]
            {
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                get
                {
                    if (index >= 0 && index < PhysicsConstants.MaxPolygonVertices)
                    {
                        fixed (Vector2* pThis = &m_Vertex0)
                        {
                            return ref pThis[index];
                        }
                    }

                    throw new IndexOutOfRangeException($"{index} must be in the range [0, {PhysicsConstants.MaxPolygonVertices - 1}]");
                }
            }

            /// <summary>
            /// Get the shape array as a span.
            /// </summary>
            /// <param name="count">The number of shape array elements to return.</param>
            /// <returns>The span representing the shape array.</returns>
            /// <exception cref="System.IndexOutOfRangeException">Thrown if the count is not in the range [1, <see cref="PhysicsConstants.MaxPolygonVertices"/>].</exception>
            public Span<Vector2> AsSpan(int count = PhysicsConstants.MaxPolygonVertices)
            {
                if (count > 0 && count <= PhysicsConstants.MaxPolygonVertices)
                    return MemoryMarshal.CreateSpan(ref m_Vertex0, count);

                throw new IndexOutOfRangeException($"{count} must be in the range [1, {PhysicsConstants.MaxPolygonVertices}]");
            }

            /// <summary>
            /// Get the shape array as a read-only span, callable from a readonly context without copying.
            /// </summary>
            /// <param name="count">The number of shape array elements to return.</param>
            /// <returns>The read-only span representing the shape array.</returns>
            /// <exception cref="System.IndexOutOfRangeException">Thrown if the count is not in the range [1, <see cref="PhysicsConstants.MaxPolygonVertices"/>].</exception>
            public readonly ReadOnlySpan<Vector2> AsReadOnlySpan(int count = PhysicsConstants.MaxPolygonVertices)
            {
                if (count > 0 && count <= PhysicsConstants.MaxPolygonVertices)
                    return MemoryMarshal.CreateReadOnlySpan(ref Unsafe.AsRef(in m_Vertex0), count);

                throw new IndexOutOfRangeException($"{count} must be in the range [1, {PhysicsConstants.MaxPolygonVertices}]");
            }

            /// <undoc/>
            public override readonly string ToString() => ToString(PhysicsConstants.MaxPolygonVertices);

            // Formats the first vertices up to the specified count, clamped to the array size so it never throws.
            internal readonly string ToString(int count)
            {
                var vertices = MemoryMarshal.CreateReadOnlySpan(ref Unsafe.AsRef(in m_Vertex0), Mathf.Clamp(count, 0, PhysicsConstants.MaxPolygonVertices));
                var builder = new StringBuilder("[");

                for (var i = 0; i < vertices.Length; ++i)
                {
                    if (i > 0)
                        builder.Append(", ");

                    builder.Append(vertices[i]);
                }

                return builder.Append(']').ToString();
            }

            #region Internal

            [SerializeField] internal Vector2 m_Vertex0;
            [SerializeField] Vector2 m_Vertex1;
            [SerializeField] Vector2 m_Vertex2;
            [SerializeField] Vector2 m_Vertex3;
            [SerializeField] Vector2 m_Vertex4;
            [SerializeField] Vector2 m_Vertex5;
            [SerializeField] Vector2 m_Vertex6;
            [SerializeField] Vector2 m_Vertex7;

            #endregion
        }

        /// <summary>
        /// The mover data assigned to a <see cref="PhysicsShape.moverData"/>.
        /// This is used when <see cref="PhysicsShape"/> are encountered when using <see cref="PhysicsWorld.CastMover(PhysicsQuery.WorldMoverInput)"/>.
        /// </summary>
        [Serializable]
        [StructLayout(LayoutKind.Sequential)]
        public record struct MoverData
        {
            /// <summary>
            /// Create a default mover data.
            /// </summary>
            public MoverData()
            {
                m_PushLimit = float.MaxValue;
                m_ClipVelocity = true;
            }

            /// <summary>
            /// Controls the amount this shape can push against a mover.
            /// To effectively set no limit, use <see cref="System.Single.MaxValue"/>.
            /// </summary>
            public float pushLimit { readonly get => m_PushLimit; set => m_PushLimit = Mathf.Max(0.0f, value); }

            /// <summary>
            /// Controls if this shape can clip the mover velocity.
            /// </summary>
            public bool clipVelocity { readonly get => m_ClipVelocity; set => m_ClipVelocity = value; }

            /// <undoc/>
            public override readonly string ToString() => base.ToString();

            #region Internal

            [SerializeField][Min(0f)] float m_PushLimit;
            [SerializeField] bool m_ClipVelocity;

            #endregion
        }

        /// <summary>
        /// Collision results optionally returned from <see cref="PhysicsWorld.CastMover(PhysicsQuery.WorldMoverInput)"/> in <see cref="PhysicsQuery.WorldMoverResult"/>.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        public readonly record struct MoverCollision
        {
            /// <summary>
            /// The shape the mover collided with.
            /// </summary>
            public readonly PhysicsShape shape => m_Shape;

            /// <summary>
            /// The collision point on the shape.
            /// </summary>
            public readonly Vector2 point => m_Point;

            /// <summary>
            /// The collision normal at the collision point on the shape.
            /// </summary>
            public readonly Vector2 normal => m_Normal;

            /// <undoc/>
            public override string ToString() => base.ToString();

            #region Internal

            readonly PhysicsShape m_Shape;
            readonly Vector2 m_Point;
            readonly Vector2 m_Normal;

            #endregion
        }

        /// <summary>
        /// A proxy of a shape in a generic form suited to representing all support shape types.
        /// You can provide between 1 and <see cref="PhysicsConstants.MaxPolygonVertices"/>and a radius.
        /// 
        ///- A <see cref="CircleGeometry"/> is a single point with a non-zero radius (zero radius is allowed however and defines a point).
        ///- A <see cref="CapsuleGeometry"/> is two points with a non-zero radius.
        ///- A <see cref="PolygonGeometry"/> box is the points with and an optional radius.
        ///- A <see cref="SegmentGeometry"/> is two points with a zero radius.
        ///- A <see cref="ChainSegmentGeometry"/> is two points with a zero radius.
        ///
        /// To create a proxy, simply provide the geometry to the constructor.
        /// </summary>
        [Serializable]
        [StructLayout(LayoutKind.Sequential)]
        public record struct ShapeProxy
        {
            /// <summary>
            /// Create a shape proxy representing a single point.
            /// </summary>
            /// <param name="point">The point to represent.</param>
            public ShapeProxy(Vector2 point)
            {
                m_Vertices = new ShapeArray() { vertex0 = point };
                m_Count = 1;
                m_Radius = 0.0f;
                m_ShapeType = ShapeType.Circle;
            }

            /// <summary>
            /// Create a shape proxy using the specified Circle.
            /// </summary>
            /// <param name="circleGeometry">The geometry to use.</param>
            public ShapeProxy(CircleGeometry circleGeometry)
            {
                if (!circleGeometry.isValid)
                    throw new ArgumentException(nameof(circleGeometry), "Circle Geometry is not valid.");

                m_Vertices = new ShapeArray() { vertex0 = circleGeometry.center };
                m_Count = 1;
                m_Radius = circleGeometry.radius;
                m_ShapeType = ShapeType.Circle;
            }

            /// <summary>
            /// Create a shape proxy using the specified Capsule.
            /// </summary>
            /// <param name="capsuleGeometry">The geometry to use.</param>
            public ShapeProxy(CapsuleGeometry capsuleGeometry)
            {
                if (!capsuleGeometry.isValid)
                    throw new ArgumentException(nameof(capsuleGeometry), "Capsule Geometry is not valid.");

                m_Vertices = new ShapeArray() { vertex0 = capsuleGeometry.center1, vertex1 = capsuleGeometry.center2 };
                m_Count = 2;
                m_Radius = capsuleGeometry.radius;
                m_ShapeType = ShapeType.Capsule;
            }

            /// <summary>
            /// Create a shape proxy using the specified Polygon.
            /// </summary>
            /// <param name="polygonGeometry">The geometry to use.</param>
            public ShapeProxy(PolygonGeometry polygonGeometry)
            {
                if (!polygonGeometry.isValid)
                    throw new ArgumentException(nameof(polygonGeometry), "Polygon Geometry is not valid.");

                m_Vertices = polygonGeometry.vertices;
                m_Count = polygonGeometry.count;
                m_Radius = polygonGeometry.radius;
                m_ShapeType = ShapeType.Polygon;
            }

            /// <summary>
            /// Create a shape proxy using the specified Segment.
            /// </summary>
            /// <param name="segmentGeometry">The geometry to use.</param>
            public ShapeProxy(SegmentGeometry segmentGeometry)
            {
                if (!segmentGeometry.isValid)
                    throw new ArgumentException(nameof(segmentGeometry), "Segment Geometry is not valid.");

                m_Vertices = new ShapeArray() { vertex0 = segmentGeometry.point1, vertex1 = segmentGeometry.point2 };
                m_Count = 2;
                m_Radius = 0f;
                m_ShapeType = ShapeType.Segment;
            }

            /// <summary>
            /// Create a shape proxy using the specified ChainSegment.
            /// </summary>
            /// <param name="chainSegmentGeometry">The geometry to use.</param>
            public ShapeProxy(ChainSegmentGeometry chainSegmentGeometry)
            {
                if (!chainSegmentGeometry.isValid)
                    throw new ArgumentException(nameof(chainSegmentGeometry), "Chain Segment Geometry is not valid.");

                m_Vertices = new ShapeArray() { vertex0 = chainSegmentGeometry.segment.point1, vertex1 = chainSegmentGeometry.segment.point2 };
                m_Count = 2;
                m_Radius = 0.0f;
                m_ShapeType = ShapeType.ChainSegment;
            }

            /// <summary>
            /// Get a <see cref="CircleGeometry"/> from the shape proxy.
            /// The <see cref="PhysicsShape.ShapeProxy.count"/> must be 1.
            /// </summary>
            /// <exception cref="InvalidOperationException">Thrown if the <see cref="PhysicsShape.ShapeProxy.count"/> is not 1.</exception>
            public readonly CircleGeometry circleGeometry
            {
                get
                {
                    if (m_Count == 1)
                        return new CircleGeometry { center = m_Vertices[0], radius = m_Radius };

                    throw new InvalidOperationException($"Expected a vertex count of 1.");
                }
            }

            /// <summary>
            /// Get a <see cref="CapsuleGeometry"/> from the shape proxy.
            /// The <see cref="PhysicsShape.ShapeProxy.count"/> must be 2.
            /// </summary>
            /// <exception cref="InvalidOperationException">Thrown if the <see cref="PhysicsShape.ShapeProxy.count"/> is not 2.</exception>
            public readonly CapsuleGeometry capsuleGeometry
            {
                get
                {
                    if (m_Count == 2)
                        return new CapsuleGeometry { center1 = m_Vertices[0], center2 = m_Vertices[1], radius = m_Radius };

                    throw new InvalidOperationException($"Expected a vertex count of 2.");
                }
            }

            /// <summary>
            /// Get a <see cref="PolygonGeometry"/> from the shape proxy.
            /// </summary>
            /// <exception cref="System.InvalidOperationException">Thrown if the <see cref="PhysicsShape.ShapeProxy.count"/> is not in the range [3, <see cref="PhysicsConstants.MaxPolygonVertices"/>].</exception>
            public readonly unsafe PolygonGeometry polygonGeometry
            {
                get
                {
                    if (m_Count >= 3 && m_Count <= PhysicsConstants.MaxPolygonVertices)
                    {
                        fixed (Vector2* pVertices = &m_Vertices.m_Vertex0)
                        {
                            return PolygonGeometry.Create(new ReadOnlySpan<Vector2>(pVertices, m_Count), m_Radius);
                        }
                    }

                    throw new InvalidOperationException($"Expected a vertex count in the range [3 to {PhysicsConstants.MaxPolygonVertices}].");
                }
            }

            /// <summary>
            /// Get a <see cref="SegmentGeometry"/> from the shape proxy.
            /// The <see cref="PhysicsShape.ShapeProxy.count"/> must be 2.
            /// </summary>
            /// <exception cref="InvalidOperationException">Thrown if the <see cref="PhysicsShape.ShapeProxy.count"/> is not 2.</exception>
            public readonly SegmentGeometry segmentGeometry
            {
                get
                {
                    if (m_Count == 2)
                        return new SegmentGeometry { point1 = m_Vertices[0], point2 = m_Vertices[1] };

                    throw new InvalidOperationException($"Expected a vertex count of 2.");
                }
            }

            /// <summary>
            /// The shape vertices.
            /// </summary>
            public ShapeArray vertices { readonly get => m_Vertices; set => m_Vertices = value; }

            /// <summary>
            /// The number of vertices.
            /// </summary>
            public int count { readonly get => m_Count; set => m_Count = Mathf.Max(1, value); }

            /// <summary>
            /// The radius around the vertices.
            /// </summary>
            public float radius { readonly get => m_Radius; set => m_Radius = Mathf.Max(0f, value); }

            /// <summary>
            /// The shape type represented.
            /// </summary>
            public ShapeType shapeType { readonly get => m_ShapeType; set => m_ShapeType = value; }

            /// <summary>
            /// Check if the shape proxy is valid.
            /// </summary>
            public readonly bool isValid => m_ShapeType switch
            {
                ShapeType.Circle => m_Count == 1,
                ShapeType.Capsule => m_Count == 2 && radius > 0.0f,
                ShapeType.Polygon => m_Count >= 3 && count <= PhysicsConstants.MaxPolygonVertices,
                ShapeType.Segment => m_Count == 2,
                ShapeType.ChainSegment => m_Count == 2,
                _ => throw new NotImplementedException()
            };

            /// <summary>
            /// Get the AABB that bounds the shape proxy.
            /// </summary>
            public readonly PhysicsAABB aabb => m_ShapeType switch
            {
                ShapeType.Circle => circleGeometry.CalculateAABB(PhysicsTransform.identity),
                ShapeType.Capsule => capsuleGeometry.CalculateAABB(PhysicsTransform.identity),
                ShapeType.Polygon => polygonGeometry.CalculateAABB(PhysicsTransform.identity),
                ShapeType.Segment => segmentGeometry.CalculateAABB(PhysicsTransform.identity),
                ShapeType.ChainSegment => segmentGeometry.CalculateAABB(PhysicsTransform.identity),
                _ => throw new NotImplementedException()
            };

            /// <summary>
            /// Get the convex-hull vertices as a span.
            /// </summary>
            /// <returns>The span representing the vertices in the convex-hull.</returns>
            public readonly Span<Vector2> AsSpan() => vertices.AsSpan(m_Count);

            /// <undoc/>
            public override readonly string ToString() => $"shapeType={m_ShapeType}, count={m_Count}, vertices={m_Vertices.ToString(m_Count)}, radius={m_Radius}";

            #region Internal

            [SerializeField] ShapeArray m_Vertices;
            [SerializeField] [Min(1)] int m_Count;
            [SerializeField] [Min(0.0f)] float m_Radius;
            [SerializeField] ShapeType m_ShapeType;

            #endregion
        }

        /// <summary>
        /// Create a Circle shape, using its default definition, attached to the specified body.
        /// See <see cref="PhysicsBody.CreateShape(CircleGeometry, PhysicsShapeDefinition)"/>.
        /// </summary>
        /// <param name="body">The body to attach the shape to.</param>
        /// <param name="geometry">The shape geometry to use.</param>
        /// <returns>The created shape.</returns>
        public static PhysicsShape CreateShape(PhysicsBody body, CircleGeometry geometry) => CreateShape(body, geometry, PhysicsShapeDefinition.defaultDefinition);

        /// <summary>
        /// Create a Circle shape attached to the specified body.
        /// See <see cref="PhysicsBody.CreateShape(CircleGeometry, PhysicsShapeDefinition)"/>.
        /// </summary>
        /// <param name="body">The body to attach the shape to.</param>
        /// <param name="geometry">The shape geometry to use.</param>
        /// <param name="definition">The shape definition to use.</param>
        /// <returns>The created shape.</returns>
        public static PhysicsShape CreateShape(PhysicsBody body, CircleGeometry geometry, PhysicsShapeDefinition definition) => PhysicsShape_CreateCircleShape(body, geometry, definition);

        /// <summary>
        /// Create a batch of Circle shapes attached to the specified body.
        /// </summary>
        /// <param name="body">The body to attach the shape to.</param>
        /// <param name="geometry">The shape geometry to use.</param>
        /// <param name="definition">The shape definition to use.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The created shapes. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public static NativeArray<PhysicsShape> CreateShapeBatch(PhysicsBody body, ReadOnlySpan<CircleGeometry> geometry, PhysicsShapeDefinition definition, Allocator allocator = Unity.Collections.Allocator.Temp) => CreateShapeBatch(body, geometry, definition, null, 0, allocator);

        /// <summary>
        /// Create a batch of Circle shapes attached to the specified body, assigning the given owner to every created shape.
        /// </summary>
        /// <param name="body">The body to attach the shape to.</param>
        /// <param name="geometry">The shape geometry to use.</param>
        /// <param name="definition">The shape definition to use.</param>
        /// <param name="owner">The owner object to assign to every created shape. If null, no owner is assigned.</param>
        /// <param name="ownerKey">The owner key to assign. Must be non-zero when owner is not null. See <see cref="PhysicsWorld.CreateOwnerKey(UnityEngine.Object)"/>.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <remarks>See <see cref="PhysicsShape.SetOwner(UnityEngine.Object)"/>.</remarks>
        /// <returns>The created shapes. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public static NativeArray<PhysicsShape> CreateShapeBatch(PhysicsBody body, ReadOnlySpan<CircleGeometry> geometry, PhysicsShapeDefinition definition, UnityEngine.Object owner, int ownerKey, Allocator allocator = Allocator.Temp) => PhysicsShape_CreateShapeBatch(body, PhysicsBuffer.FromSpan<CircleGeometry>(geometry), PhysicsShape.ShapeType.Circle, definition, owner, ownerKey, allocator).ToNativeArray<PhysicsShape>();

        /// <summary>
        /// Create a Polygon shape, using its default definition, attached to the specified body.
        /// See <see cref="PhysicsBody.CreateShape(PolygonGeometry, PhysicsShapeDefinition)"/>.
        /// </summary>
        /// <param name="body">The body to attach the shape to.</param>
        /// <param name="geometry">The shape geometry to use.</param>
        /// <returns>The created shape.</returns>
        public static PhysicsShape CreateShape(PhysicsBody body, PolygonGeometry geometry) => CreateShape(body, geometry, PhysicsShapeDefinition.defaultDefinition);

        /// <summary>
        /// Create a Polygon shape attached to the specified body.
        /// See <see cref="PhysicsBody.CreateShape(PolygonGeometry, PhysicsShapeDefinition)"/>.
        /// </summary>
        /// <param name="body">The body to attach the shape to.</param>
        /// <param name="geometry">The shape geometry to use.</param>
        /// <param name="definition">The shape definition to use.</param>
        /// <returns>The created shape.</returns>
        public static PhysicsShape CreateShape(PhysicsBody body, PolygonGeometry geometry, PhysicsShapeDefinition definition) => PhysicsShape_CreatePolygonShape(body, geometry, definition);

        /// <summary>
        /// Create a batch of Polygon shapes attached to the specified body.
        /// </summary>
        /// <param name="body">The body to attach the shape to.</param>
        /// <param name="geometry">The shape geometry to use.</param>
        /// <param name="definition">The shape definition to use.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The created shapes. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public static NativeArray<PhysicsShape> CreateShapeBatch(PhysicsBody body, ReadOnlySpan<PolygonGeometry> geometry, PhysicsShapeDefinition definition, Allocator allocator = Allocator.Temp) => CreateShapeBatch(body, geometry, definition, null, 0, allocator);

        /// <summary>
        /// Create a batch of Polygon shapes attached to the specified body, assigning the given owner to every created shape.
        /// </summary>
        /// <param name="body">The body to attach the shape to.</param>
        /// <param name="geometry">The shape geometry to use.</param>
        /// <param name="definition">The shape definition to use.</param>
        /// <param name="owner">The owner object to assign to every created shape. If null, no owner is assigned.</param>
        /// <param name="ownerKey">The owner key to assign. Must be non-zero when owner is not null. See <see cref="PhysicsWorld.CreateOwnerKey(UnityEngine.Object)"/>.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <remarks>See <see cref="PhysicsShape.SetOwner(UnityEngine.Object)"/>.</remarks>
        /// <returns>The created shapes. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public static NativeArray<PhysicsShape> CreateShapeBatch(PhysicsBody body, ReadOnlySpan<PolygonGeometry> geometry, PhysicsShapeDefinition definition, UnityEngine.Object owner, int ownerKey, Allocator allocator = Allocator.Temp) => PhysicsShape_CreateShapeBatch(body, PhysicsBuffer.FromSpan<PolygonGeometry>(geometry), PhysicsShape.ShapeType.Polygon, definition, owner, ownerKey, allocator).ToNativeArray<PhysicsShape>();

        /// <summary>
        /// Create a Capsule shape, using its default definition, attached to the specified body.
        /// See <see cref="PhysicsBody.CreateShape(CapsuleGeometry, PhysicsShapeDefinition)"/>.
        /// </summary>
        /// <param name="body">The body to attach the shape to.</param>
        /// <param name="geometry">The shape geometry to use.</param>
        /// <returns>The created shape.</returns>
        public static PhysicsShape CreateShape(PhysicsBody body, CapsuleGeometry geometry) => CreateShape(body, geometry, PhysicsShapeDefinition.defaultDefinition);

        /// <summary>
        /// Create a Capsule shape attached to the specified body.
        /// See <see cref="PhysicsBody.CreateShape(CapsuleGeometry, PhysicsShapeDefinition)"/>.
        /// </summary>
        /// <param name="body">The body to attach the shape to.</param>
        /// <param name="geometry">The shape geometry to use.</param>
        /// <param name="definition">The shape definition to use.</param>
        /// <returns>The created shape.</returns>
        public static PhysicsShape CreateShape(PhysicsBody body, CapsuleGeometry geometry, PhysicsShapeDefinition definition) => PhysicsShape_CreateCapsuleShape(body, geometry, definition);

        /// <summary>
        /// Create a batch of Capsule shapes attached to the specified body.
        /// </summary>
        /// <param name="body">The body to attach the shape to.</param>
        /// <param name="geometry">The shape geometry to use.</param>
        /// <param name="definition">The shape definition to use.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The created shapes. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public static NativeArray<PhysicsShape> CreateShapeBatch(PhysicsBody body, ReadOnlySpan<CapsuleGeometry> geometry, PhysicsShapeDefinition definition, Allocator allocator = Allocator.Temp) => CreateShapeBatch(body, geometry, definition, null, 0, allocator);

        /// <summary>
        /// Create a batch of Capsule shapes attached to the specified body, assigning the given owner to every created shape.
        /// </summary>
        /// <param name="body">The body to attach the shape to.</param>
        /// <param name="geometry">The shape geometry to use.</param>
        /// <param name="definition">The shape definition to use.</param>
        /// <param name="owner">The owner object to assign to every created shape. If null, no owner is assigned.</param>
        /// <param name="ownerKey">The owner key to assign. Must be non-zero when owner is not null. See <see cref="PhysicsWorld.CreateOwnerKey(UnityEngine.Object)"/>.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <remarks>See <see cref="PhysicsShape.SetOwner(UnityEngine.Object)"/>.</remarks>
        /// <returns>The created shapes. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public static NativeArray<PhysicsShape> CreateShapeBatch(PhysicsBody body, ReadOnlySpan<CapsuleGeometry> geometry, PhysicsShapeDefinition definition, UnityEngine.Object owner, int ownerKey, Allocator allocator = Allocator.Temp) => PhysicsShape_CreateShapeBatch(body, PhysicsBuffer.FromSpan<CapsuleGeometry>(geometry), PhysicsShape.ShapeType.Capsule, definition, owner, ownerKey, allocator).ToNativeArray<PhysicsShape>();

        /// <summary>
        /// Create a Segment shape, using its default definition, attached to the specified body.
        /// See <see cref="PhysicsBody.CreateShape(SegmentGeometry, PhysicsShapeDefinition)"/>.
        /// </summary>
        /// <param name="body">The body to attach the shape to.</param>
        /// <param name="geometry">The shape geometry to use.</param>
        /// <returns>The created shape.</returns>
        public static PhysicsShape CreateShape(PhysicsBody body, SegmentGeometry geometry) => CreateShape(body, geometry, PhysicsShapeDefinition.defaultDefinition);

        /// <summary>
        /// Create a Segment shape attached to the specified body.
        /// See <see cref="PhysicsBody.CreateShape(SegmentGeometry, PhysicsShapeDefinition)"/>.
        /// </summary>
        /// <param name="body">The body to attach the shape to.</param>
        /// <param name="geometry">The shape geometry to use.</param>
        /// <param name="definition">The shape definition to use.</param>
        /// <returns>The created shape.</returns>
        public static PhysicsShape CreateShape(PhysicsBody body, SegmentGeometry geometry, PhysicsShapeDefinition definition) => PhysicsShape_CreateSegmentShape(body, geometry, definition);

        /// <summary>
        /// Create a batch of Segment shapes attached to the specified body.
        /// </summary>
        /// <param name="body">The body to attach the shape to.</param>
        /// <param name="geometry">The shape geometry to use.</param>
        /// <param name="definition">The shape definition to use.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The created shapes. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public static NativeArray<PhysicsShape> CreateShapeBatch(PhysicsBody body, ReadOnlySpan<SegmentGeometry> geometry, PhysicsShapeDefinition definition, Allocator allocator = Allocator.Temp) => CreateShapeBatch(body, geometry, definition, null, 0, allocator);

        /// <summary>
        /// Create a batch of Segment shapes attached to the specified body, assigning the given owner to every created shape.
        /// </summary>
        /// <param name="body">The body to attach the shape to.</param>
        /// <param name="geometry">The shape geometry to use.</param>
        /// <param name="definition">The shape definition to use.</param>
        /// <param name="owner">The owner object to assign to every created shape. If null, no owner is assigned.</param>
        /// <param name="ownerKey">The owner key to assign. Must be non-zero when owner is not null. See <see cref="PhysicsWorld.CreateOwnerKey(UnityEngine.Object)"/>.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <remarks>See <see cref="PhysicsShape.SetOwner(UnityEngine.Object)"/>.</remarks>
        /// <returns>The created shapes. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public static NativeArray<PhysicsShape> CreateShapeBatch(PhysicsBody body, ReadOnlySpan<SegmentGeometry> geometry, PhysicsShapeDefinition definition, UnityEngine.Object owner, int ownerKey, Allocator allocator = Allocator.Temp) => PhysicsShape_CreateShapeBatch(body, PhysicsBuffer.FromSpan<SegmentGeometry>(geometry), PhysicsShape.ShapeType.Segment, definition, owner, ownerKey, allocator).ToNativeArray<PhysicsShape>();

        /// <summary>
        /// Create a Chain Segment shape attached to the specified body.
        /// See <see cref="PhysicsBody.CreateShape(ChainSegmentGeometry, PhysicsShapeDefinition)"/>.
        /// </summary>
        /// <param name="body">The body to attach the shape to.</param>
        /// <param name="geometry">The shape geometry to use.</param>
        /// <param name="definition">The shape definition to use.</param>
        /// <returns>The created shape.</returns>
        public static PhysicsShape CreateShape(PhysicsBody body, ChainSegmentGeometry geometry, PhysicsShapeDefinition definition) => PhysicsShape_CreateChainSegmentShape(body, geometry, definition);

        /// <summary>
        /// Create a Chain Segment shape, using its default definition, attached to the specified body.
        /// See <see cref="PhysicsBody.CreateShape(ChainSegmentGeometry, PhysicsShapeDefinition)"/>.
        /// </summary>
        /// <param name="body">The body to attach the shape to.</param>
        /// <param name="geometry">The shape geometry to use.</param>
        /// <returns>The created shape.</returns>
        public static PhysicsShape CreateShape(PhysicsBody body, ChainSegmentGeometry geometry) => CreateShape(body, geometry, PhysicsShapeDefinition.defaultDefinition);

        /// <summary>
        /// Create a batch of Chain Segment shapes attached to the specified body.
        /// </summary>
        /// <param name="body">The body to attach the shape to.</param>
        /// <param name="geometry">The shape geometry to use.</param>
        /// <param name="definition">The shape definition to use.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The created shapes. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public static NativeArray<PhysicsShape> CreateShapeBatch(PhysicsBody body, ReadOnlySpan<ChainSegmentGeometry> geometry, PhysicsShapeDefinition definition, Allocator allocator = Allocator.Temp) => CreateShapeBatch(body, geometry, definition, null, 0, allocator);

        /// <summary>
        /// Create a batch of Chain Segment shapes attached to the specified body, assigning the given owner to every created shape.
        /// </summary>
        /// <param name="body">The body to attach the shape to.</param>
        /// <param name="geometry">The shape geometry to use.</param>
        /// <param name="definition">The shape definition to use.</param>
        /// <param name="owner">The owner object to assign to every created shape. If null, no owner is assigned.</param>
        /// <param name="ownerKey">The owner key to assign. Must be non-zero when owner is not null. See <see cref="PhysicsWorld.CreateOwnerKey(UnityEngine.Object)"/>.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <remarks>See <see cref="PhysicsShape.SetOwner(UnityEngine.Object)"/>.</remarks>
        /// <returns>The created shapes. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public static NativeArray<PhysicsShape> CreateShapeBatch(PhysicsBody body, ReadOnlySpan<ChainSegmentGeometry> geometry, PhysicsShapeDefinition definition, UnityEngine.Object owner, int ownerKey, Allocator allocator = Allocator.Temp) => PhysicsShape_CreateShapeBatch(body, PhysicsBuffer.FromSpan<ChainSegmentGeometry>(geometry), PhysicsShape.ShapeType.ChainSegment, definition, owner, ownerKey, allocator).ToNativeArray<PhysicsShape>();

        /// <summary>
        /// Set a batch of <see cref="PhysicsShape"/> to the corresponding <see cref="CircleGeometry"/>.
        /// The two spans must be the same length; shape[i] is set to geometry[i].
        /// Like the single geometry setters, this updates the shape type and broadphase but does not update body mass.
        /// Call <see cref="PhysicsBody.ApplyMassFromShapes"/> on any affected body if a mass update is required.
        /// Invalid shapes or geometry in the batch are ignored.
        /// For best performance, the shapes should all be part of the same <see cref="PhysicsWorld"/>, sorted by world otherwise.
        /// </summary>
        /// <param name="shapes">The shapes to set.</param>
        /// <param name="geometry">The geometry to set on each corresponding shape.</param>
        /// <returns>The number of shapes that were ignored (not set because the shape was invalid).</returns>
        public static int SetBatchGeometry(ReadOnlySpan<PhysicsShape> shapes, ReadOnlySpan<CircleGeometry> geometry) => PhysicsShape_SetBatchCircleGeometry(shapes, geometry);

        /// <summary>
        /// Set a batch of <see cref="PhysicsShape"/> to the corresponding <see cref="CapsuleGeometry"/>.
        /// The two spans must be the same length; shape[i] is set to geometry[i].
        /// Like the single geometry setters, this updates the shape type and broadphase but does not update body mass.
        /// Call <see cref="PhysicsBody.ApplyMassFromShapes"/> on any affected body if a mass update is required.
        /// Invalid shapes or geometry in the batch are ignored.
        /// For best performance, the shapes should all be part of the same <see cref="PhysicsWorld"/>, sorted by world otherwise.
        /// </summary>
        /// <param name="shapes">The shapes to set.</param>
        /// <param name="geometry">The geometry to set on each corresponding shape.</param>
        /// <returns>The number of shapes that were ignored (not set because the shape was invalid).</returns>
        public static int SetBatchGeometry(ReadOnlySpan<PhysicsShape> shapes, ReadOnlySpan<CapsuleGeometry> geometry) => PhysicsShape_SetBatchCapsuleGeometry(shapes, geometry);

        /// <summary>
        /// Set a batch of <see cref="PhysicsShape"/> to the corresponding <see cref="PolygonGeometry"/>.
        /// The two spans must be the same length; shape[i] is set to geometry[i].
        /// Like the single geometry setters, this updates the shape type and broadphase but does not update body mass.
        /// Call <see cref="PhysicsBody.ApplyMassFromShapes"/> on any affected body if a mass update is required.
        /// Invalid shapes or geometry in the batch are ignored.
        /// For best performance, the shapes should all be part of the same <see cref="PhysicsWorld"/>, sorted by world otherwise.
        /// </summary>
        /// <param name="shapes">The shapes to set.</param>
        /// <param name="geometry">The geometry to set on each corresponding shape.</param>
        /// <returns>The number of shapes that were ignored (not set because the shape was invalid).</returns>
        public static int SetBatchGeometry(ReadOnlySpan<PhysicsShape> shapes, ReadOnlySpan<PolygonGeometry> geometry) => PhysicsShape_SetBatchPolygonGeometry(shapes, geometry);

        /// <summary>
        /// Set a batch of <see cref="PhysicsShape"/> to the corresponding <see cref="SegmentGeometry"/>.
        /// The two spans must be the same length; shape[i] is set to geometry[i].
        /// Like the single geometry setters, this updates the shape type and broadphase but does not update body mass.
        /// Call <see cref="PhysicsBody.ApplyMassFromShapes"/> on any affected body if a mass update is required.
        /// Invalid shapes or geometry in the batch are ignored.
        /// For best performance, the shapes should all be part of the same <see cref="PhysicsWorld"/>, sorted by world otherwise.
        /// </summary>
        /// <param name="shapes">The shapes to set.</param>
        /// <param name="geometry">The geometry to set on each corresponding shape.</param>
        /// <returns>The number of shapes that were ignored (not set because the shape was invalid).</returns>
        public static int SetBatchGeometry(ReadOnlySpan<PhysicsShape> shapes, ReadOnlySpan<SegmentGeometry> geometry) => PhysicsShape_SetBatchSegmentGeometry(shapes, geometry);

        /// <summary>
        /// Set a batch of <see cref="PhysicsShape"/> to the corresponding <see cref="ChainSegmentGeometry"/>.
        /// The two spans must be the same length; shape[i] is set to geometry[i].
        /// If a shape is already a chain segment, its owning chain is preserved.
        /// Like the single geometry setters, this updates the shape type and broadphase but does not update body mass.
        /// Call <see cref="PhysicsBody.ApplyMassFromShapes"/> on any affected body if a mass update is required.
        /// Invalid shapes or geometry in the batch are ignored.
        /// For best performance, the shapes should all be part of the same <see cref="PhysicsWorld"/>, sorted by world otherwise.
        /// </summary>
        /// <param name="shapes">The shapes to set.</param>
        /// <param name="geometry">The geometry to set on each corresponding shape.</param>
        /// <returns>The number of shapes that were ignored (not set because the shape was invalid).</returns>
        public static int SetBatchGeometry(ReadOnlySpan<PhysicsShape> shapes, ReadOnlySpan<ChainSegmentGeometry> geometry) => PhysicsShape_SetBatchChainSegmentGeometry(shapes, geometry);

        /// <summary>
        /// Set a batch of <see cref="PhysicsShape"/> all to the same <see cref="CircleGeometry"/>.
        /// Like the single geometry setters, this updates the shape type and broadphase but does not update body mass.
        /// Call <see cref="PhysicsBody.ApplyMassFromShapes"/> on any affected body if a mass update is required.
        /// Invalid shapes in the batch are ignored.
        /// For best performance, the shapes should all be part of the same <see cref="PhysicsWorld"/>, sorted by world otherwise.
        /// </summary>
        /// <param name="shapes">The shapes to set.</param>
        /// <param name="geometry">The geometry to set on every shape.</param>
        /// <returns>The number of shapes that were ignored (not set because the shape was invalid). If the geometry is invalid, no shapes are set.</returns>
        public static int SetBatchGeometry(ReadOnlySpan<PhysicsShape> shapes, CircleGeometry geometry)
        {
            ReadOnlySpan<CircleGeometry> single = stackalloc CircleGeometry[1] { geometry };
            return SetBatchGeometry(shapes, single);
        }

        /// <summary>
        /// Set a batch of <see cref="PhysicsShape"/> all to the same <see cref="CapsuleGeometry"/>.
        /// Like the single geometry setters, this updates the shape type and broadphase but does not update body mass.
        /// Call <see cref="PhysicsBody.ApplyMassFromShapes"/> on any affected body if a mass update is required.
        /// Invalid shapes in the batch are ignored.
        /// For best performance, the shapes should all be part of the same <see cref="PhysicsWorld"/>, sorted by world otherwise.
        /// </summary>
        /// <param name="shapes">The shapes to set.</param>
        /// <param name="geometry">The geometry to set on every shape.</param>
        /// <returns>The number of shapes that were ignored (not set because the shape was invalid). If the geometry is invalid, no shapes are set.</returns>
        public static int SetBatchGeometry(ReadOnlySpan<PhysicsShape> shapes, CapsuleGeometry geometry)
        {
            ReadOnlySpan<CapsuleGeometry> single = stackalloc CapsuleGeometry[1] { geometry };
            return SetBatchGeometry(shapes, single);
        }

        /// <summary>
        /// Set a batch of <see cref="PhysicsShape"/> all to the same <see cref="PolygonGeometry"/>.
        /// Like the single geometry setters, this updates the shape type and broadphase but does not update body mass.
        /// Call <see cref="PhysicsBody.ApplyMassFromShapes"/> on any affected body if a mass update is required.
        /// Invalid shapes in the batch are ignored.
        /// For best performance, the shapes should all be part of the same <see cref="PhysicsWorld"/>, sorted by world otherwise.
        /// </summary>
        /// <param name="shapes">The shapes to set.</param>
        /// <param name="geometry">The geometry to set on every shape.</param>
        /// <returns>The number of shapes that were ignored (not set because the shape was invalid). If the geometry is invalid, no shapes are set.</returns>
        public static int SetBatchGeometry(ReadOnlySpan<PhysicsShape> shapes, PolygonGeometry geometry)
        {
            ReadOnlySpan<PolygonGeometry> single = stackalloc PolygonGeometry[1] { geometry };
            return SetBatchGeometry(shapes, single);
        }

        /// <summary>
        /// Set a batch of <see cref="PhysicsShape"/> all to the same <see cref="SegmentGeometry"/>.
        /// Like the single geometry setters, this updates the shape type and broadphase but does not update body mass.
        /// Call <see cref="PhysicsBody.ApplyMassFromShapes"/> on any affected body if a mass update is required.
        /// Invalid shapes in the batch are ignored.
        /// For best performance, the shapes should all be part of the same <see cref="PhysicsWorld"/>, sorted by world otherwise.
        /// </summary>
        /// <param name="shapes">The shapes to set.</param>
        /// <param name="geometry">The geometry to set on every shape.</param>
        /// <returns>The number of shapes that were ignored (not set because the shape was invalid). If the geometry is invalid, no shapes are set.</returns>
        public static int SetBatchGeometry(ReadOnlySpan<PhysicsShape> shapes, SegmentGeometry geometry)
        {
            ReadOnlySpan<SegmentGeometry> single = stackalloc SegmentGeometry[1] { geometry };
            return SetBatchGeometry(shapes, single);
        }

        /// <summary>
        /// Set a batch of <see cref="PhysicsShape"/> all to the same <see cref="ChainSegmentGeometry"/>.
        /// If a shape is already a chain segment, its owning chain is preserved.
        /// Like the single geometry setters, this updates the shape type and broadphase but does not update body mass.
        /// Call <see cref="PhysicsBody.ApplyMassFromShapes"/> on any affected body if a mass update is required.
        /// Invalid shapes in the batch are ignored.
        /// For best performance, the shapes should all be part of the same <see cref="PhysicsWorld"/>, sorted by world otherwise.
        /// </summary>
        /// <param name="shapes">The shapes to set.</param>
        /// <param name="geometry">The geometry to set on every shape.</param>
        /// <returns>The number of shapes that were ignored (not set because the shape was invalid). If the geometry is invalid, no shapes are set.</returns>
        public static int SetBatchGeometry(ReadOnlySpan<PhysicsShape> shapes, ChainSegmentGeometry geometry)
        {
            ReadOnlySpan<ChainSegmentGeometry> single = stackalloc ChainSegmentGeometry[1] { geometry };
            return SetBatchGeometry(shapes, single);
        }

        /// <summary>
        /// Destroy the shape, destroying all <see cref="PhysicsShape.Contact"/> the shape is involved in.
        /// If the object is owned with <see cref="PhysicsShape.SetOwner(UnityEngine.Object)"/> then you must provide the owner key it returned. Failing to do so will return a warning and the shape will not be destroyed.
        /// The lifetime of the specified owner object is not linked to this shape i.e. this shape will still be owned by the owner object, even if it is destroyed.
        /// Shapes of type Chain cannot be destroyed here, they must be destroyed by their owning chain.
        /// See <see cref="PhysicsChain"/> and <see cref="PhysicsBody.MassConfiguration"/>.
        /// </summary>
        /// <param name="updateBodyMass">Optional flag indicating if the body mass configuration should be updated. Not doing so is faster, especially when destroying multiple shapes.</param>
        /// <param name="ownerKey">Optional owner key returned when using <see cref="PhysicsShape.SetOwner(UnityEngine.Object)"/>.</param>
        /// <returns>If the shape was destroyed or not.</returns>
        public readonly bool Destroy(bool updateBodyMass = true, int ownerKey = 0) => PhysicsShape_Destroy(this, updateBodyMass, ownerKey);

        /// <summary>
        /// Destroy a batch of shapes, destroying all <see cref="Contact"/> the shapes are involved in.
        /// Any invalid shapes will be ignored including chain segment shapes created via a <see cref="PhysicsChain"/> (the chain must be destroyed)."
        /// Owned shapes will produce a warning and will not be destroyed (See <see cref="PhysicsShape.SetOwner(UnityEngine.Object)"/>).
        /// See <see cref="PhysicsBody.MassConfiguration"/>.
        /// </summary>
        /// <param name="shapes">The shapes to destroy.</param>
        /// <param name="updateBodyMass">Whether to update the body mass configuration. Not doing so is faster, especially when destroying multiple shapes.</param>
        public static void DestroyBatch(ReadOnlySpan<PhysicsShape> shapes, bool updateBodyMass) => DestroyBatch(shapes, updateBodyMass, 0);

        /// <summary>
        /// Destroy a batch of shapes, destroying all contacts the shapes are involved in.
        /// Any invalid shapes are ignored, including chain segment shapes created by a chain, which must be destroyed through their owning chain instead.
        /// A shape owned by a different owner key is skipped and left valid; a shape with no owner, or one matching the given owner key, is destroyed.
        /// One summary warning reports how many shapes were skipped this way, rather than one warning per shape.
        /// </summary>
        /// <remarks>See <see cref="Contact"/>, <see cref="PhysicsChain"/>, <see cref="PhysicsBody.MassConfiguration"/> and <see cref="PhysicsShape.SetOwner(UnityEngine.Object)"/>.</remarks>
        /// <param name="shapes">The shapes to destroy.</param>
        /// <param name="updateBodyMass">Whether to update the body mass configuration. Not doing so is faster, especially when destroying multiple shapes.</param>
        /// <param name="ownerKey">Optional owner key returned when using <see cref="PhysicsShape.SetOwner(UnityEngine.Object)"/>.</param>
        public static void DestroyBatch(ReadOnlySpan<PhysicsShape> shapes, bool updateBodyMass, int ownerKey) => PhysicsShape_DestroyBatch(shapes, updateBodyMass, ownerKey);

        /// <summary>
        /// Apply buoyancy, flow and damping forces to this shape based on how it is submerged in a fluid plane.
        /// Unlike <see cref="PhysicsBody.ApplyBuoyancy(PhysicsBody.BuoyancyInput, float)"/>, only this shape contributes to its owning body's buoyancy - sibling shapes on the same body are left alone.
        /// Forces and torques are continuous (not impulses), so this is expected to be called every simulation step.
        /// The shape's owning body must be <see cref="PhysicsBody.BodyType.Dynamic"/>; otherwise a warning is logged and the call is a no-op.
        /// </summary>
        /// <param name="input">The fluid and force configuration. See <see cref="PhysicsBody.BuoyancyInput"/>.</param>
        /// <param name="deltaTime">The simulation step duration in seconds. Used to clamp damping so it cannot overshoot in a single step.</param>
        public readonly void ApplyBuoyancy(PhysicsBody.BuoyancyInput input, float deltaTime) => ApplyBuoyancy(input, stackalloc PhysicsShape[1] { this }, deltaTime);

        /// <summary>
        /// Apply buoyancy, flow and damping forces to every shape in <paramref name="shapes"/> based on how each is submerged in a fluid plane.
        /// The same <see cref="PhysicsBody.BuoyancyInput"/> is applied to all listed shapes. Each shape's owning body must be <see cref="PhysicsBody.BodyType.Dynamic"/>; shapes on non-dynamic or invalid bodies log a warning and are skipped.
        /// Per-body sleep/wake decisions and damping clamps aggregate only across the listed shapes for each body, so siblings not in <paramref name="shapes"/> contribute nothing - this is the difference from <see cref="PhysicsBody.ApplyBuoyancy(PhysicsBody.BuoyancyInput, ReadOnlySpan{PhysicsBody}, float)"/>, which always processes every shape on each listed body.
        /// Forces and torques are continuous (not impulses), so this is expected to be called every simulation step.
        /// </summary>
        /// <param name="input">The fluid and force configuration. See <see cref="PhysicsBody.BuoyancyInput"/>.</param>
        /// <param name="shapes">The shapes that buoyancy should be applied to.</param>
        /// <param name="deltaTime">The simulation step duration in seconds. Used to clamp damping so it cannot overshoot in a single step.</param>
        public static void ApplyBuoyancy(PhysicsBody.BuoyancyInput input, ReadOnlySpan<PhysicsShape> shapes, float deltaTime)
        {
            if (deltaTime <= 0f)
                return;
            if (input.density <= 0f)
                throw new ArgumentException($"{nameof(PhysicsBody.BuoyancyInput)}.{nameof(PhysicsBody.BuoyancyInput.density)} must be greater than zero; no meaningful buoyancy force can be produced otherwise.", nameof(input));
            if (input.mask == PhysicsMask.None)
                throw new ArgumentException($"{nameof(PhysicsBody.BuoyancyInput)}.{nameof(PhysicsBody.BuoyancyInput.mask)} is empty; no shape can pass the category filter.", nameof(input));

            PhysicsShape_ApplyBuoyancy(input, shapes, deltaTime);
        }

        /// <summary>
        /// Apply wind forces to this shape.
        /// Force is computed by Box2D using the shape's projected area, the wind velocity (<see cref="PhysicsBody.WindInput.force"/>) and the drag/lift coefficients in <paramref name="input"/>; circles ignore lift.
        /// Forces are continuous (not impulses), so this is expected to be called every simulation step.
        /// The shape's owning body must be <see cref="PhysicsBody.BodyType.Dynamic"/>; otherwise a warning is logged and the call is a no-op.
        /// Sleeping bodies are woken automatically by Box2D when the per-shape force is non-trivial.
        /// </summary>
        /// <param name="input">The wind configuration. See <see cref="PhysicsBody.WindInput"/>.</param>
        public readonly void ApplyWind(PhysicsBody.WindInput input) => ApplyWind(input, stackalloc PhysicsShape[1] { this });

        /// <summary>
        /// Apply wind forces to every shape in <paramref name="shapes"/>.
        /// The same <see cref="PhysicsBody.WindInput"/> is applied to all listed shapes. Each shape's owning body must be <see cref="PhysicsBody.BodyType.Dynamic"/>; shapes on non-dynamic or invalid bodies log a warning and are skipped.
        /// Only the listed shapes contribute to wind on their owning bodies; sibling shapes not in <paramref name="shapes"/> are left alone - this is the difference from <see cref="PhysicsBody.ApplyWind(PhysicsBody.WindInput, ReadOnlySpan{PhysicsBody})"/>, which processes every shape on each listed body.
        /// Forces are continuous (not impulses), so this is expected to be called every simulation step.
        /// </summary>
        /// <param name="input">The wind configuration. See <see cref="PhysicsBody.WindInput"/>.</param>
        /// <param name="shapes">The shapes that wind should be applied to.</param>
        public static void ApplyWind(PhysicsBody.WindInput input, ReadOnlySpan<PhysicsShape> shapes)
        {
            if (input.mask == PhysicsMask.None)
                throw new ArgumentException($"{nameof(PhysicsBody.WindInput)}.{nameof(PhysicsBody.WindInput.mask)} is empty; no shape can pass the category filter.", nameof(input));

            PhysicsShape_ApplyWind(input, shapes);
        }

        /// <summary>
        /// Get/Set a shape definition by accessing all of its current properties.
        /// This is provided as convenience only and should not be used when performance is important as all the properties defined in the definition are accessed sequentially.
        /// You should try to only use the specific properties you need rather than using this feature.
        /// </summary>
        public PhysicsShapeDefinition definition { get => PhysicsShape_ReadDefinition(this); set => PhysicsShape_WriteDefinition(this, value, false); }

        /// <summary>
        /// Set the same shape definition on a batch of shapes by writing all of its properties to each shape, as <see cref="definition"/> would.
        /// </summary>
        /// <remarks>
        /// This is faster than setting <see cref="definition"/> on each shape.
        /// Writing every property is slower than setting only the properties you need, so this is best kept out of per-frame code.
        /// See <see cref="definition"/>.
        /// </remarks>
        /// <param name="shapes">The shapes to set the definition on.</param>
        /// <param name="definition">The definition to set on every shape.</param>
        /// <returns>The number of shapes that were ignored (not set because the shape was invalid). A single warning is logged when any are ignored.</returns>
        public static int SetBatchDefinition(ReadOnlySpan<PhysicsShape> shapes, PhysicsShapeDefinition definition) => PhysicsShape_WriteDefinitionSpan(shapes, definition);

        /// <summary>
        /// Check if the shape is valid.
        /// </summary>
        public readonly bool isValid => PhysicsShape_IsValid(this);

        /// <summary>
        /// Get the world the shape is attached to.
        /// </summary>
        public readonly PhysicsWorld world => PhysicsShape_GetWorld(this);

        /// <summary>
        /// The body which the shape is attached to.
        /// </summary>
        public readonly PhysicsBody body => PhysicsShape_GetBody(this);

        /// <summary>
        /// Whether the shape is a trigger.
        /// </summary>
        /// <remarks>
        /// A trigger shape doesn't collide with other shapes. Other shapes pass through it instead, and Unity reports the overlap to an <see cref="PhysicsCallbacks.ITriggerCallback"/> when <see cref="PhysicsShape.triggerEvents"/> is `true`.
        /// Changing the state here is relatively expensive and should be avoided.
        /// See <see cref="PhysicsShapeDefinition.isTrigger"/>.
        /// </remarks>
        public readonly bool isTrigger { get => PhysicsShape_GetIsTrigger(this); set => PhysicsShape_SetIsTrigger(this, value); }

        /// <summary>
        /// The type of shape. See <see cref="PhysicsShape.ShapeType"/>.
        /// </summary>
        public readonly ShapeType shapeType => PhysicsShape_GetShapeType(this);

        /// <summary>
        /// Get the shape transform.
        /// This is simply the body transform. See <see cref="PhysicsBody.transform"/>.
        /// </summary>
        public readonly PhysicsTransform transform => body.transform;

        /// <summary>
        /// Set the shape density.
        /// See <see cref="PhysicsBody.massConfiguration"/>.
        /// </summary>
        /// <param name="density">The density to set.</param>
        /// <param name="updateBodyMass">Whether to update the body mass configuration. Not doing so is faster, especially when setting multiple shapes.</param>
        public readonly void SetDensity(float density, bool updateBodyMass) => PhysicsShape_SetDensity(this, density, updateBodyMass);

        /// <summary>
        /// Get the shape density.
        /// See <see cref="PhysicsBody.massConfiguration"/>.
        /// </summary>
        /// <returns>The density of the shape.</returns>
        public readonly float GetDensity() => PhysicsShape_GetDensity(this);

        /// <summary>
        /// The shape mass configuration. Normally this only used on a body where the total of all shapes is used.
        /// This allows the calculation of this specific shape in isolation.
        /// See <see cref="PhysicsBody.MassConfiguration"/>.
        /// </summary>
        public readonly PhysicsBody.MassConfiguration massConfiguration => PhysicsShape_GetMassConfiguration(this);

        /// <summary>
	    /// The Coulomb (dry) friction coefficient, usually in the range [0, 1].
        /// This is assigned to the current <see cref="PhysicsShape.surfaceMaterial"/>.
        /// </summary>
        public readonly float friction { get => PhysicsShape_GetFriction(this); set => PhysicsShape_SetFriction(this, value); }

        /// <summary>
	    /// The bounciness (coefficient of restitution) usually in the range [0, 1].
        /// Values higher than 1 will result in energy being added which can lead to an unstable simulation.
        /// This is assigned to the current <see cref="PhysicsShape.surfaceMaterial"/>.
        /// </summary>
        public readonly float bounciness { get => PhysicsShape_GetBounciness(this); set => PhysicsShape_SetBounciness(this, value); }

        /// <summary>
        /// Defines the method used when mixing the friction values of two shapes to form a contact.
        /// This is assigned to the current <see cref="PhysicsShape.surfaceMaterial"/>.
        /// </summary>
        public readonly SurfaceMaterial.MixingMode frictionMixing { get => PhysicsShape_GetFrictionMixing(this); set => PhysicsShape_SetFrictionMixing(this, value); }

        /// <summary>
        /// Defines the method used when mixing the friction values of two shapes to form a contact.
        /// This is assigned to the current <see cref="PhysicsShape.surfaceMaterial"/>.
        /// </summary>
        public readonly SurfaceMaterial.MixingMode bouncinessMixing { get => PhysicsShape_GetBouncinessMixing(this); set => PhysicsShape_SetBouncinessMixing(this, value); }

        /// <summary>
        /// The priority for combining the <see cref="PhysicsShape.friction"/> properties when two shapes come into contact.
        /// If the priority of one shape is higher than the other shape then the higher priority <see cref="PhysicsShape.SurfaceMaterial.frictionMixing"/> will be used.
        /// If the priority of both shapes are the same then simply the higher enumeration value of <see cref="UnityEngine.PhysicsMaterialCombine2D"/> from both shapes will be used.
        /// This is assigned to the current <see cref="PhysicsShape.surfaceMaterial"/>.
        /// </summary>
        public readonly UInt16 frictionPriority { get => PhysicsShape_GetFrictionPriority(this); set => PhysicsShape_SetFrictionPriority(this, value); }

        /// <summary>
        /// The priority for combining the <see cref="PhysicsShape.bounciness"/> properties when two shapes come into contact.
        /// If the priority of one shape is higher than the other shape then the higher priority <see cref="PhysicsShape.SurfaceMaterial.bouncinessMixing"/> will be used.
        /// If the priority of both shapes are the same then simply the higher enumeration value of <see cref="UnityEngine.PhysicsMaterialCombine2D"/> from both shapes will be used.
        /// This is assigned to the current <see cref="PhysicsShape.surfaceMaterial"/>.
        /// </summary>
        public readonly UInt16 bouncinessPriority { get => PhysicsShape_GetBouncinessPriority(this); set => PhysicsShape_SetBouncinessPriority(this, value); }

        /// <summary>
	    /// The rolling resistance usually in the range [0, 1].
        /// This is assigned to the current <see cref="PhysicsShape.surfaceMaterial"/>.
        /// </summary>
        public readonly float rollingResistance { get => PhysicsShape_GetRollingResistance(this); set => PhysicsShape_SetRollingResistance(this, value); }

        /// <summary>
	    /// The tangent (surface) speed.
        /// This is assigned to the current <see cref="PhysicsShape.surfaceMaterial"/>.
        /// </summary>
        public readonly float tangentSpeed { get => PhysicsShape_GetTangentSpeed(this); set => PhysicsShape_SetTangentSpeed(this, value); }

        /// <summary>
        /// Custom debug draw color. Any color value other than <see cref="UnityEngine.Color.clear"/> (RGBA=0) will be used to render the shape..
        /// This value is passed back when using the <see cref="PhysicsWorld"/> drawing.
        /// The alpha value here is always ignored.
        /// This is assigned to the current <see cref="PhysicsShape.surfaceMaterial"/>.
        /// </summary>
        public readonly Color32 customColor { get => PhysicsShape_GetCustomColor(this); set => PhysicsShape_SetCustomColor(this, value); }

        /// <summary>
        /// The surface material for the shape comprising of many properties such as friction, bounciness, rolling resistance etc.
        /// Setting the surface material overrides any individual settings for friction, bounciness, rolling resistance etc.
        /// </summary>
        public readonly SurfaceMaterial surfaceMaterial { get => PhysicsShape_GetSurfaceMaterial(this); set => PhysicsShape_SetSurfaceMaterial(this, value); }

        /// <summary>
        /// The filter used when determining what contacts this shape participates in.
        /// </summary>
        public readonly ContactFilter contactFilter { get => PhysicsShape_GetContactFilter(this); set => PhysicsShape_SetContactFilter(this, value); }

        /// <summary>
        /// The mover data for the shape mover.
        /// </summary>
        public readonly MoverData moverData { get => PhysicsShape_GetMoverData(this); set => PhysicsShape_SetMoverData(this, value); }

        /// <summary>
        /// Controls whether this shape produces trigger events which can be retrieved after the simulation has completed.
        /// </summary>
        /// <remarks>
        /// A trigger event is only produced if both shapes involved have their triggerEvents enabled.
        /// Turning this off on a shape that is not a trigger hides it from every trigger.
        /// A trigger event will produce a <see cref="PhysicsCallbacks.ITriggerCallback"/> to the <see cref="PhysicsShape.callbackTarget"/> for both shapes involved.
        /// </remarks>
        public readonly bool triggerEvents { get => PhysicsShape_GetTriggerEvents(this); set => PhysicsShape_SetTriggerEvents(this, value); }

        /// <summary>
        /// Controls whether this shape produces contact events which can be retrieved after the simulation has completed.
        /// Any contact events can be used to call the assigned <see cref="PhysicsShape.callbackTarget"/>.
        /// A contact event is produced if either shapes involved have contactEvents enabled.
        /// A contact event will produce a <see cref="PhysicsCallbacks.IContactCallback"/> to the <see cref="PhysicsShape.callbackTarget"/> for both shapes involved.
        /// </summary>
        public readonly bool contactEvents { get => PhysicsShape_GetContactEvents(this); set => PhysicsShape_SetContactEvents(this, value); }

        /// <summary>
        /// Controls whether this shape produces hit events which can be retrieved after the simulation has completed.
        /// </summary>
        public readonly bool hitEvents { get => PhysicsShape_GetHitEvents(this); set => PhysicsShape_SetHitEvents(this, value); }

        /// <summary>
        /// Controls whether this shape produces contact filter callbacks.
        /// A contact filter callback allows direct control over whether a contact will be created between a pair of shapes.
        /// This applies to both triggers and non-triggers but only with to Dynamic bodies
        /// These are relatively expensive so disabling them can provide a significant performance benefit.
        /// A contact filter callback will call the <see cref="PhysicsShape.callbackTarget"/> for both shapes involved if they implement <see cref="PhysicsCallbacks.IContactFilterCallback"/>.
        /// </summary>
        public readonly bool contactFilterCallbacks { get => PhysicsShape_GetContactFilterCallbacks(this); set => PhysicsShape_SetContactFilterCallbacks(this, value); }

        /// <summary>
        /// Controls whether this shape produces pre-contact and pre-continuous callbacks.
        /// This only applies to Dynamic bodies and is ignored for triggers.
        /// These are relatively expensive so disabling them can provide a significant performance benefit.
        /// </summary>
        /// <remarks>
        /// A pre-contact callback calls the <see cref="PhysicsShape.callbackTarget"/> for both shapes involved if they implement <see cref="PhysicsCallbacks.IPreContactCallback"/>.
        /// A pre-continuous callback calls it if they implement <see cref="PhysicsCallbacks.IPreContinuousCallback"/>.
        /// The deprecated <see cref="PhysicsCallbacks.IPreSolveCallback"/> is also driven by this switch, for targets that only implement it.
        /// </remarks>
        public readonly bool preContactCallbacks { get => PhysicsShape_GetPreContactCallbacks(this); set => PhysicsShape_SetPreContactCallbacks(this, value); }

        /// <summary>
        /// Normally shapes on Static bodies don't create contacts when they are added to the world.
        /// This overrides that behavior and causes contact creation.
        /// This significantly slows down Static body creation which can be important when there are many Static shapes.
        /// This is implicitly always true for Triggers, Dynamic bodies and Kinematic bodies.
        ///
        /// See <see cref="PhysicsShapeDefinition.startStaticContacts"/>.
        /// </summary>
        public readonly bool startStaticContacts => PhysicsShape_GetStartStaticContacts(this);

        /// <summary>
        /// Should the body update its mass properties when this shape is created.
        /// Disabling this improves performance when multiple shapes are being added to the same body.
        /// The mass of a body can then be explicitly updated by calling <see cref="PhysicsBody.ApplyMassFromShapes"/>
        ///
        /// See <see cref="PhysicsShapeDefinition.startMassUpdate"/>.
        /// </summary>
        public readonly bool startMassUpdate => PhysicsShape_GetStartMassUpdate(this);

        /// <summary>
        /// Check if a point intersects the shape.
        /// This will only work on "closed" shapes.
        /// See<see cref="PhysicsShape.ShapeType"/>.
        /// </summary>
        /// <param name="point">The world point to check.</param>
        /// <returns>Whether an intersection was found or not.</returns>
        public readonly bool OverlapPoint(Vector2 point) => PhysicsShape_OverlapPoint(this, point);

        /// <summary>
        /// Calculate the closest point on this shape to the specified point.
        /// </summary>
        /// <param name="point">The point to check.</param>
        /// <returns>The closest point on the shape to the specified point.</returns>
        public readonly Vector2 ClosestPoint(Vector2 point) => PhysicsShape_ClosestPoint(this, point);

        /// <summary>
        /// Check if a ray intersects the shape.
        /// See <see cref="PhysicsQuery.CastResult"/>.
        /// </summary>
        /// <param name="castRayInput">The configuration of the ray to cast.</param>
        /// <returns>The intersection details, if any, that were found.</returns>
        public readonly PhysicsQuery.CastResult CastRay(PhysicsQuery.CastRayInput castRayInput) => PhysicsShape_CastRay(this, castRayInput);

        /// <summary>
        /// Calculate if a cast shape intersects the shape.
        /// Initially touching shapes are treated as a miss. You should check for overlap first if initial overlap is required.
        /// See <see cref="PhysicsQuery.CastShapeInput"/> and <see cref="PhysicsQuery.CastResult"/>.
        /// </summary>
        /// <param name="input">The cast shape input used to check for intersection.</param>
        /// <returns>The results of the intersection test.</returns>
        public readonly PhysicsQuery.CastResult CastShape(PhysicsQuery.CastShapeInput input) => PhysicsShape_CastShape(this, input);

        /// <summary>
        /// Check the intersection between this shape and another shape.
        /// </summary>
        /// <param name="otherShape">The other shape used to check intersection against.</param>
        /// <returns>The contact manifold fully detailing the intersection. Its normal points from this shape to the other, and its points are listed in the same order.</returns>
        public readonly PhysicsShape.ContactManifold Intersect(PhysicsShape otherShape) => PhysicsQuery.ShapeAndShape(this, body.transform, otherShape, otherShape.body.transform);

        /// <summary>
        /// Check the intersection between this shape and another shape.
        /// </summary>
        /// <param name="transform">The transform used to specify where this shape is positioned.</param>
        /// <param name="otherShape">The other shape used to check intersection against.</param>
        /// <param name="otherTransform">The transform used to specify where the other shape is positioned.</param>
        /// <returns>The contact manifold fully detailing the intersection. Its normal points from this shape to the other, and its points are listed in the same order.</returns>
        public readonly PhysicsShape.ContactManifold Intersect(PhysicsTransform transform, PhysicsShape otherShape, PhysicsTransform otherTransform) => PhysicsQuery.ShapeAndShape(this, transform, otherShape, otherTransform);

        /// <summary>
        /// Get the minimum distance between this shape and the specified shape.
        /// </summary>
        /// <param name="otherShape">The other shape to check the distance of.</param>
        /// <param name="useRadii">Whether to use the radii of both shapes or not.</param>
        /// <returns>The distance result.</returns>
        public readonly PhysicsQuery.DistanceResult Distance(PhysicsShape otherShape, bool useRadii = true) => Distance(otherShape, otherShape.body.transform, useRadii);

        /// <summary>
        /// Get the minimum distance between this shape and the specified shape.
        /// </summary>
        /// <param name="otherShape">The other shape to check the distance of.</param>
        /// <param name="otherTransform">The transform used to specify where the other shape is positioned.</param>
        /// <param name="useRadii">Whether to use the radii of both shapes or not.</param>
        /// <returns>The distance result.</returns>
        public readonly PhysicsQuery.DistanceResult Distance(PhysicsShape otherShape, PhysicsTransform otherTransform, bool useRadii = true)
        {
            return PhysicsQuery.ShapeDistance(
                new PhysicsQuery.DistanceInput
                {
                    shapeProxyA = this,
                    shapeProxyB = otherShape,
                    transformA = body.transform,
                    transformB = otherTransform,
                    useRadii = useRadii
                });
        }

        /// <summary>
        /// Get the minimum distance between this shape and the specified shape(s) span.
        /// </summary>
        /// <param name="otherShapes">A read-only span of the other shape to check the distance of.</param>
        /// <param name="useRadii">Whether to use the radii of both shapes or not.</param>
        /// <returns>The distance result.</returns>
        /// <exception cref="InvalidOperationException">Thrown if the current shape is invalid.</exception>
        /// <exception cref="ArgumentException">Thrown is any of the specified shapes are invalid.</exception>
        public readonly PhysicsQuery.DistanceResult Distance(ReadOnlySpan<PhysicsShape> otherShapes, bool useRadii = true)
        {
            if (!isValid)
                throw new InvalidOperationException("The current shape is invalid.");

            var bestDistance = float.MaxValue;
            PhysicsQuery.DistanceResult bestResult = default;

            // Fetch shape A details.
            var shapeProxyA = CreateShapeProxy();
            var transformA = body.transform;

            // Iterate all the shapes.
            foreach (var otherShape in otherShapes)
            {
                if (!otherShape.isValid)
                    throw new ArgumentException(nameof(otherShapes));

                // Skip if the same shape.
                if (otherShape == this)
                    continue;

                // Query the distance.
                var result = PhysicsQuery.ShapeDistance(
                    new PhysicsQuery.DistanceInput
                    {
                        shapeProxyA = shapeProxyA,
                        transformA = transformA,
                        shapeProxyB = otherShape.CreateShapeProxy(),
                        transformB = otherShape.body.transform,
                        useRadii = useRadii
                    });

                // Ignore if further away.
                if (result.distance >= bestDistance)
                    continue;

                // Found a better distance.
                bestDistance = result.distance;
                bestResult = result;
            }

            return bestResult;
        }

        /// <summary>
        /// Get the minimum distance between this shape and all the shapes attached to the specified body.
        /// </summary>
        /// <param name="physicsBody">The body whose attached shape(s) will be used to check the distance of.</param>
        /// <param name="useRadii">Whether to use the radii of all shapes or not.</param>
        /// <returns></returns>
        public readonly PhysicsQuery.DistanceResult Distance(PhysicsBody physicsBody, bool useRadii = true)
        {
            // Get all the body shapes.
            using var otherShapes = physicsBody.GetShapes();

            // Find the minimum distance to them all.
            return Distance(otherShapes, useRadii);
        }

        /// <summary>
        /// Get/Set the Circle associated with this shape.
        /// When getting the shape geometry, the shape type must match the geometry type otherwise a warning will be produced and invalid geometry will be returned.
        /// Setting the geometry will change the type of shape represented even if the shape type was different before.
        /// Setting the geometry will result in waking the body the shape is attached to.
        /// </summary>
        public readonly CircleGeometry circleGeometry { get => PhysicsShape_GetCircleGeometry(this); set => PhysicsShape_SetCircleGeometry(this, value); }

        /// <summary>
        /// Get/Set the Capsule associated with this shape.
        /// When getting the shape geometry, the shape type must match the geometry type otherwise a warning will be produced and invalid geometry will be returned.
        /// Setting the geometry will change the type of shape represented even if the shape type was different before.
        /// Setting the geometry will also result in waking the body the shape is attached to.
        /// </summary>
        public readonly CapsuleGeometry capsuleGeometry { get => PhysicsShape_GetCapsuleGeometry(this); set => PhysicsShape_SetCapsuleGeometry(this, value); }

        /// <summary>
        /// Get/Set the Polygon associated with this shape.
        /// When getting the shape geometry, the shape type must match the geometry type otherwise a warning will be produced and invalid geometry will be returned.
        /// Setting the geometry will change the type of shape represented even if the shape type was different before.
        /// Setting the geometry will also result in waking the body the shape is attached to.
        /// </summary>
        public readonly PolygonGeometry polygonGeometry { get => PhysicsShape_GetPolygonGeometry(this); set => PhysicsShape_SetPolygonGeometry(this, value); }

        /// <summary>
        /// Get/Set the Segment associated with this shape.
        /// When getting the shape geometry, the shape type must match the geometry type otherwise a warning will be produced and invalid geometry will be returned.
        /// Setting the geometry will change the type of shape represented even if the shape type was different before.
        /// Setting the geometry will also result in waking the body the shape is attached to.
        /// </summary>
        public readonly SegmentGeometry segmentGeometry { get => PhysicsShape_GetSegmentGeometry(this); set => PhysicsShape_SetSegmentGeometry(this, value); }

        /// <summary>
        /// Get/Set the Chain Segment associated with this shape.
        /// When getting the shape geometry, the shape type must match the geometry type otherwise a warning will be produced and invalid geometry will be returned.
        /// Setting the geometry will change the type of shape represented even if the shape type was different before.
        /// Setting the geometry will also result in waking the body the shape is attached to.
        /// </summary>
        public readonly ChainSegmentGeometry chainSegmentGeometry { get => PhysicsShape_GetChainSegmentGeometry(this); set => PhysicsShape_SetChainSegmentGeometry(this, value); }

        /// <summary>
        /// Check if the shape is a Chain type. A Chain type is owned by a chain.
        /// See <see cref="PhysicsShape.chain"/> and <see cref="PhysicsChain"/>.
        /// </summary>
        public readonly bool isChainSegment { get => PhysicsShape_IsChainSegmentShape(this); }

        /// <summary>
        /// Get the owning chain. The type of shape must be <see cref="PhysicsShape.ShapeType.ChainSegment"/> otherwise a warning will be produced.
        /// See <see cref="PhysicsShape.isChainSegment"/> and <see cref="PhysicsChain"/>.
        /// </summary>
        public readonly PhysicsChain chain { get => PhysicsShape_GetChain(this); }

        /// <summary>
        /// Get all the touching contacts this shape is currently participating in.
        /// </summary>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The touching contacts this shape is currently participating in. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public readonly NativeArray<PhysicsShape.Contact> GetContacts(Allocator allocator = Allocator.Temp) => PhysicsShape_GetContacts(this, allocator).ToNativeArray<PhysicsShape.Contact>();

        /// <summary>
        /// Get all the trigger visitors for this shape. The shape must be a trigger, if not, no visitors will be returned.
        /// </summary>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The trigger visitors for this shape. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public readonly NativeArray<PhysicsShape> GetTriggerVisitors(Allocator allocator = Allocator.Temp) => PhysicsShape_GetTriggerVisitors(this, allocator).ToNativeArray<PhysicsShape>();

        /// <summary>
        /// Get the world AABB that bounds this shape.
        /// The bounds of the shape is inflated slightly due to speculative collision detection.
        /// The inflation is smaller on Static shape types however it is not zero due to time-of-impact collision detection.
        /// If an exact AABB is required then you can retrieve that via the shape geometry.
        /// See <see cref="CircleGeometry.CalculateAABB(PhysicsTransform)"/>, <see cref="CapsuleGeometry.CalculateAABB(PhysicsTransform)"/>, <see cref="PolygonGeometry.CalculateAABB(PhysicsTransform)"/> and <see cref="SegmentGeometry.CalculateAABB(PhysicsTransform)"/>.
        /// </summary>
        public readonly PhysicsAABB aabb => PhysicsShape_CalculateAABB(this);

        /// <summary>
        /// Get the center of the shape, in local-space.
        /// </summary>
        public readonly Vector2 localCenter => PhysicsShape_GetLocalCenter(this);

        /// <summary>
        /// Get the length of the perimeter of the shape.
        /// </summary>
        /// <returns>The length of the perimeter of the shape.</returns>
        public readonly float GetPerimeter() => PhysicsShape_GetPerimeter(this);

        /// <summary>
        /// Get the length of the perimeter of the shape projected onto the specified axis.
        /// </summary>
        /// <param name="axis">The axis to project the perimeter of the shape.</param>
        /// <returns>The length of the perimeter of the shape projected onto the specified axis.</returns>
        public readonly float GetPerimeterProjected(Vector2 axis) => PhysicsShape_GetPerimeterProjected(this, axis);

        /// <summary>
        /// Set the owner object using the specified owner key.
        /// You can only set the owner once, multiple attempts will produce a warning.
        /// This call does not bind the lifetime of the specified owner object, it is simply a reference.
        /// Whilst it is valid to not specify an owner object (NULL), it is recommended for debugging purposes.
        /// </summary>
        /// <param name="shapes">The shapes to set ownership for.</param>
        /// <param name="owner">The object that owns this key. Whilst it is valid to not specify an owner object (NULL), it is recommended for debugging purposes.</param>
        /// <param name="ownerKey">The owner key to be used. If zero then a new owner key is derived from the owner. You can use <see cref="PhysicsWorld.CreateOwnerKey(UnityEngine.Object)"/> for this value although any non-zero integer will work.</param>
        public static void SetOwner(ReadOnlySpan<PhysicsShape> shapes, UnityEngine.Object owner, int ownerKey) => PhysicsShape_SetOwner(shapes, owner, ownerKey);

        /// <summary>
        /// Set the owner object using the specified owner key.
        /// You can only set the owner once, multiple attempts will produce a warning.
        /// This call does not bind the lifetime of the specified owner object, it is simply a reference.
        /// It is also valid to not specify an owner object (NULL) to simply gain an owner key however it can be useful, if simply for debugging purposes and discovery, to know which object is the owner.
        /// </summary>
        /// <param name="owner">The object that owns this key. This can be NULL if not required but is recommended as the key is formed in part by the hash-code of the owner object.</param>
        /// <param name="ownerKey">The owner key to be used. If zero then a new owner key is created. You can use <see cref="PhysicsWorld.CreateOwnerKey(UnityEngine.Object)"/> for this value although any non-zero integer will work.</param>
        public readonly void SetOwner(UnityEngine.Object owner, int ownerKey) => SetOwner(stackalloc PhysicsShape[1] { this }, owner, ownerKey);

        /// <summary>
        /// Set the owner object using the specified owner key.
        /// You can only set the owner once, multiple attempts will produce a warning.
        /// This call does not bind the lifetime of the specified owner object, it is simply a reference.
        /// It is also valid to not specify an owner object (NULL) to simply gain an owner key however it can be useful, if simply for debugging purposes and discovery, to know which object is the owner.
        /// </summary>
        /// <param name="owner">The object that owns this key. This can be NULL if not required but is recommended as the key is formed in part by the hash-code of the owner object.</param>
        /// <returns>The owner key assigned.</returns>
        public readonly int SetOwner(UnityEngine.Object owner)
        {
            var ownerKey = PhysicsWorld.CreateOwnerKey(owner);
            SetOwner(owner, ownerKey);
            return ownerKey;
        }

        /// <summary>
        /// Get the owner object associated with this shape as specified using <see cref="PhysicsShape.SetOwner(UnityEngine.Object)"/>.
        /// </summary>
        /// <returns>The owner object associated with this shape or NULL if no owner has been specified.</returns>
        public readonly UnityEngine.Object GetOwner() => PhysicsShape_GetOwner(this);

        /// <summary>
        /// The owner object associated with this shape, or NULL if no owner has been specified.
        /// This is a convenience property that returns the same value as <see cref="GetOwner"/>.
        /// </summary>
        public readonly UnityEngine.Object owner => GetOwner();

        /// <summary>
        /// Get if the shape is owned.
        /// See <see cref="PhysicsShape.SetOwner(UnityEngine.Object)"/>.
        /// </summary>
        public readonly bool isOwned => PhysicsShape_IsOwned(this);

        /// <summary>
        /// The group this shape belongs to, used to treat a set of shapes on one body as a single object when reporting contact and trigger begin and end events.
        /// Grouping marks the shape's contact and trigger begin/end events with whether they are the first or last event between the two groups involved.
        /// A shape starts with no group and can be assigned a group once only; the group then cannot be changed for the lifetime of the shape.
        /// Every shape given the same group must belong to the same body, otherwise the first and last marking of their events is unreliable.
        /// </summary>
        /// <remarks>
        /// See <see cref="PhysicsWorld.PhysicsGroup"/> for why grouping exists and its limitations, <see cref="PhysicsWorld.CreateGroup"/> and <see cref="PhysicsWorld.eventGroupingAllowed"/>.
        /// Attempting to assign an empty group, or assign to a shape that already has a group, produces a warning and leaves the shape unchanged.
        /// </remarks>
        public readonly PhysicsWorld.PhysicsGroup physicsGroup { get => PhysicsShape_GetPhysicsGroup(this); set => PhysicsShape_SetPhysicsGroup(this, value); }

        /// <summary>
        /// Get/Set the <see cref="System.Object"/> that callbacks for this shape will be sent to.
        /// Care should be taken with any <see cref="System.Object"/> assigned as a callback target that isn't a <see cref="UnityEngine.Object"/> as this assignment will not in itself keep the object alive and can be garbage collected.
        /// To avoid this, you should have at least a single reference to the object in your code.
        /// To remove the object assigned here, set the callback target to NULL.
        /// 
        /// This includes the following events:
        /// 
        ///- A <see cref="PhysicsEvents.ContactFilterEvent"/> with call <see cref="PhysicsCallbacks.IContactFilterCallback"/>.
        ///- A <see cref="PhysicsEvents.PreContactEvent"/> with call <see cref="PhysicsCallbacks.IPreContactCallback"/>.
        ///- A <see cref="PhysicsEvents.PreContinuousEvent"/> with call <see cref="PhysicsCallbacks.IPreContinuousCallback"/>.
        ///- A <see cref="PhysicsEvents.TriggerBeginEvent"/> with call <see cref="PhysicsCallbacks.ITriggerCallback"/>.
        ///- A <see cref="PhysicsEvents.TriggerEndEvent"/> with call <see cref="PhysicsCallbacks.ITriggerCallback"/>.
        ///- A <see cref="PhysicsEvents.ContactBeginEvent"/> with call <see cref="PhysicsCallbacks.IContactCallback"/>.
        ///- A <see cref="PhysicsEvents.ContactEndEvent"/> with call <see cref="PhysicsCallbacks.IContactCallback"/>.
        /// </summary>
        public readonly System.Object callbackTarget { get => PhysicsShape_GetCallbackTarget(this); set => PhysicsShape_SetCallbackTarget(this, value, System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(value)); }

        /// <summary>
        /// Get/Set <see cref="PhysicsUserData"/> that can be used for any purpose.
        /// The physics system doesn't use this data, it is entirely for custom use.
        /// </summary>
        public readonly PhysicsUserData userData { get => PhysicsShape_GetUserData(this); set => PhysicsShape_SetUserData(this, value); }

        /// <summary>
        /// Get <see cref="PhysicsUserData"/> that can be used for any purpose, typically by the owner only.
        /// </summary>
        public readonly PhysicsUserData ownerUserData { get => PhysicsShape_GetOwnerUserData(this); }

        /// <summary>
        /// Set <see cref="PhysicsUserData"/> that can be used for any purpose, typically by the owner only.
        /// </summary>
        /// <param name="physicsUserData">The user data to set.</param>
        /// <param name="ownerKey">Optional owner key returned when using <see cref="PhysicsShape.SetOwner(UnityEngine.Object)"/>.</param>
        public readonly void SetOwnerUserData(PhysicsUserData physicsUserData, int ownerKey = 0) => PhysicsShape_SetOwnerUserData(this, physicsUserData, ownerKey);

        /// <summary>
        /// Set <see cref="PhysicsUserData"/> on a batch of shapes that can be used for any purpose, typically by the owner only.
        /// The shapes and userDatas spans must be the same length; shapes[n] receives userDatas[n].
        /// </summary>
        /// <param name="shapes">The shapes to set the owner user data on.</param>
        /// <param name="userDatas">The user data to set, one entry per shape.</param>
        /// <param name="ownerKey">Optional owner key returned when using <see cref="PhysicsShape.SetOwner(UnityEngine.Object)"/>.</param>
        public static void SetOwnerUserData(ReadOnlySpan<PhysicsShape> shapes, ReadOnlySpan<PhysicsUserData> userDatas, int ownerKey = 0) => PhysicsShape_SetOwnerUserDataSpan(shapes, userDatas, ownerKey);

        /// <summary>
        /// Set the same <see cref="PhysicsUserData"/> on a batch of shapes that can be used for any purpose, typically by the owner only.
        /// </summary>
        /// <param name="shapes">The shapes to set the owner user data on.</param>
        /// <param name="physicsUserData">The user data to set on every shape.</param>
        /// <param name="ownerKey">Optional owner key returned when using <see cref="PhysicsShape.SetOwner(UnityEngine.Object)"/>.</param>
        public static void SetOwnerUserData(ReadOnlySpan<PhysicsShape> shapes, PhysicsUserData physicsUserData, int ownerKey = 0) => PhysicsShape_SetOwnerUserDataSpanAll(shapes, physicsUserData, ownerKey);

        /// <summary>
        /// Set <see cref="PhysicsUserData"/> on a batch of shapes that can be used for any purpose.
        /// The shapes and userDatas spans must be the same length; shapes[n] receives userDatas[n].
        /// </summary>
        /// <param name="shapes">The shapes to set the user data on.</param>
        /// <param name="userDatas">The user data to set, one entry per shape.</param>
        /// <returns>The number of shapes that were ignored (not set because the shape was invalid). A single warning is logged when any are ignored. If the spans are different lengths, nothing is set and every shape is counted as ignored.</returns>
        public static int SetUserData(ReadOnlySpan<PhysicsShape> shapes, ReadOnlySpan<PhysicsUserData> userDatas) => PhysicsShape_SetUserDataSpan(shapes, userDatas);

        /// <summary>
        /// Set the same <see cref="PhysicsUserData"/> on a batch of shapes that can be used for any purpose.
        /// </summary>
        /// <param name="shapes">The shapes to set the user data on.</param>
        /// <param name="physicsUserData">The user data to set on every shape.</param>
        /// <returns>The number of shapes that were ignored (not set because the shape was invalid). A single warning is logged when any are ignored.</returns>
        public static int SetUserData(ReadOnlySpan<PhysicsShape> shapes, PhysicsUserData physicsUserData) => PhysicsShape_SetUserDataSpanAll(shapes, physicsUserData);

        /// <summary>
        /// Set the same <see cref="PhysicsWorld.PhysicsGroup"/> on a batch of shapes.
        /// Each shape is assigned the group as <see cref="physicsGroup"/> would, and a shape that already has a group is left unchanged.
        /// </summary>
        /// <remarks>
        /// Every shape given the same group must belong to the same body, otherwise the first and last marking of their events is unreliable.
        /// Shapes on more than one body are still assigned the group, and a single warning is logged.
        /// See <see cref="PhysicsWorld.PhysicsGroup"/> and <see cref="PhysicsWorld.CreateGroup"/>.
        /// </remarks>
        /// <param name="shapes">The shapes to set the group on.</param>
        /// <param name="physicsGroup">The group to set on every shape.</param>
        /// <returns>The number of shapes that were ignored (not set because the shape was invalid or already had a group). A single warning is logged when any are ignored. If the group is empty, nothing is set and every shape is counted as ignored.</returns>
        public static int SetPhysicsGroup(ReadOnlySpan<PhysicsShape> shapes, PhysicsWorld.PhysicsGroup physicsGroup) => PhysicsShape_SetPhysicsGroupSpan(shapes, physicsGroup);

        /// <summary>
        /// Set the same <see cref="System.Object"/> that callbacks will be sent to on a batch of shapes.
        /// Each shape is assigned the callback target as <see cref="callbackTarget"/> would, and setting it to NULL removes it.
        /// </summary>
        /// <remarks>
        /// This is faster than setting <see cref="callbackTarget"/> on each shape.
        /// </remarks>
        /// <param name="shapes">The shapes to set the callback target on.</param>
        /// <param name="callbackTarget">The callback target to set on every shape, or NULL to remove it.</param>
        /// <returns>The number of shapes that were ignored (not set because the shape was invalid). A single warning is logged when any are ignored.</returns>
        public static int SetCallbackTarget(ReadOnlySpan<PhysicsShape> shapes, System.Object callbackTarget) => PhysicsShape_SetCallbackTargetSpan(shapes, callbackTarget, System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(callbackTarget));

        /// <summary>
        /// Set the <see cref="ContactFilter"/> on a batch of shapes.
        /// The shapes and filters spans must be the same length; shapes[n] receives filters[n].
        /// </summary>
        /// <param name="shapes">The shapes to set the contact filter on.</param>
        /// <param name="filters">The contact filters to set, one entry per shape.</param>
        /// <returns>The number of shapes that were ignored (not set because the shape was invalid). A single warning is logged when any are ignored. If the spans are different lengths, nothing is set and every shape is counted as ignored.</returns>
        public static int SetContactFilter(ReadOnlySpan<PhysicsShape> shapes, ReadOnlySpan<ContactFilter> filters) => PhysicsShape_SetContactFilterSpan(shapes, filters);

        /// <summary>
        /// Set the same <see cref="ContactFilter"/> on a batch of shapes.
        /// </summary>
        /// <param name="shapes">The shapes to set the contact filter on.</param>
        /// <param name="contactFilter">The contact filter to set on every shape.</param>
        /// <returns>The number of shapes that were ignored (not set because the shape was invalid). A single warning is logged when any are ignored.</returns>
        public static int SetContactFilter(ReadOnlySpan<PhysicsShape> shapes, ContactFilter contactFilter) => PhysicsShape_SetContactFilterSpanAll(shapes, contactFilter);

        /// <summary>
        /// Set the <see cref="SurfaceMaterial"/> on a batch of shapes.
        /// The shapes and surfaceMaterials spans must be the same length; shapes[n] receives surfaceMaterials[n].
        /// </summary>
        /// <param name="shapes">The shapes to set the surface material on.</param>
        /// <param name="surfaceMaterials">The surface materials to set, one entry per shape.</param>
        /// <returns>The number of shapes that were ignored (not set because the shape was invalid). A single warning is logged when any are ignored. If the spans are different lengths, nothing is set and every shape is counted as ignored.</returns>
        public static int SetSurfaceMaterial(ReadOnlySpan<PhysicsShape> shapes, ReadOnlySpan<SurfaceMaterial> surfaceMaterials) => PhysicsShape_SetSurfaceMaterialSpan(shapes, surfaceMaterials);

        /// <summary>
        /// Set the same <see cref="SurfaceMaterial"/> on a batch of shapes.
        /// </summary>
        /// <param name="shapes">The shapes to set the surface material on.</param>
        /// <param name="surfaceMaterial">The surface material to set on every shape.</param>
        /// <returns>The number of shapes that were ignored (not set because the shape was invalid). A single warning is logged when any are ignored.</returns>
        public static int SetSurfaceMaterial(ReadOnlySpan<PhysicsShape> shapes, SurfaceMaterial surfaceMaterial) => PhysicsShape_SetSurfaceMaterialSpanAll(shapes, surfaceMaterial);

        /// <summary>
        /// Create a shape proxy from the shape.
        /// </summary>
        /// <param name="useWorldSpace">Whether to create the shape proxy in world-space or not. World-space will transform by the body origin the shape is attached to.</param>
        /// <exception cref="System.ArgumentException">Thrown if the shape is not valid.</exception>
        /// <exception cref="System.ArgumentOutOfRangeException">Thrown if the shape type is unknown.</exception>
        public readonly ShapeProxy CreateShapeProxy(bool useWorldSpace = false)
        {
            if (!isValid)
                throw new ArgumentException("PhysicsShape is not valid.");

            // Extract the appropriate geometry from the shape.
            return shapeType switch
            {
                ShapeType.Circle => new ShapeProxy(useWorldSpace ? circleGeometry.Transform(body.transform) : circleGeometry),
                ShapeType.Capsule => new ShapeProxy(useWorldSpace ? capsuleGeometry.Transform(body.transform) : capsuleGeometry),
                ShapeType.Polygon => new ShapeProxy(useWorldSpace ? polygonGeometry.Transform(body.transform) : polygonGeometry),
                ShapeType.Segment => new ShapeProxy(useWorldSpace ? segmentGeometry.Transform(body.transform) : segmentGeometry),
                ShapeType.ChainSegment => new ShapeProxy(chainSegmentGeometry),
                _ => throw new ArgumentException("PhysicsShape type is unknown."),
            };
        }

        /// <summary>
        /// Create a shape proxy from the shape, transformed by the specified transform.
        /// </summary>
        /// <param name="transform">The transform used to position the shape geometry.</param>
        /// <exception cref="System.ArgumentException">Thrown if the shape is not valid.</exception>
        /// <exception cref="System.ArgumentOutOfRangeException">Thrown if the shape type is unknown.</exception>
        public readonly ShapeProxy CreateShapeProxy(PhysicsTransform transform)
        {
            if (!isValid)
                throw new ArgumentException("PhysicsShape is not valid.");

            // Extract the appropriate geometry from the shape and delegate to the geometry-level overload.
            return shapeType switch
            {
                ShapeType.Circle => circleGeometry.CreateShapeProxy(transform),
                ShapeType.Capsule => capsuleGeometry.CreateShapeProxy(transform),
                ShapeType.Polygon => polygonGeometry.CreateShapeProxy(transform),
                ShapeType.Segment => segmentGeometry.CreateShapeProxy(transform),
                ShapeType.ChainSegment => chainSegmentGeometry.CreateShapeProxy(transform),
                _ => throw new ArgumentException("PhysicsShape type is unknown."),
            };
        }

        /// <summary>
        /// Create a shape proxy from the shape, transformed by the specified transform.
        /// The maximum absolute value component from the scale will be used to scale the radius when <paramref name="scaleRadius"/> is true. Shape types without a radius ignore the flag.
        /// </summary>
        /// <param name="transform">The transform used to position the shape geometry.</param>
        /// <param name="scaleRadius">Whether to scale the radius of the shape. Only affects shape types that carry a radius (Circle, Capsule, Polygon).</param>
        /// <exception cref="System.ArgumentException">Thrown if the shape is not valid.</exception>
        /// <exception cref="System.ArgumentOutOfRangeException">Thrown if the shape type is unknown.</exception>
        public readonly ShapeProxy CreateShapeProxy(Matrix4x4 transform, bool scaleRadius)
        {
            if (!isValid)
                throw new ArgumentException("PhysicsShape is not valid.");

            // Extract the appropriate geometry from the shape and delegate to the geometry-level overload.
            // Segment and ChainSegment have no radius, so the scaleRadius flag is irrelevant for them.
            return shapeType switch
            {
                ShapeType.Circle => circleGeometry.CreateShapeProxy(transform, scaleRadius),
                ShapeType.Capsule => capsuleGeometry.CreateShapeProxy(transform, scaleRadius),
                ShapeType.Polygon => polygonGeometry.CreateShapeProxy(transform, scaleRadius),
                ShapeType.Segment => segmentGeometry.CreateShapeProxy(transform),
                ShapeType.ChainSegment => chainSegmentGeometry.CreateShapeProxy(transform),
                _ => throw new ArgumentException("PhysicsShape type is unknown."),
            };
        }

        #region Debugging

        /// <summary>
        /// Controls whether this shape is automatically drawn when the world is drawn.
        /// </summary>
        public readonly bool worldDrawing { get => PhysicsShape_GetWorldDrawing(this); set => PhysicsShape_SetWorldDrawing(this, value); }

        /// <summary>
        /// Controls whether this shape is drawn individually when the world is drawn.
        /// </summary>
        /// <remarks>
        /// The shape is only drawn when the world draw options include <see cref="PhysicsWorld.DrawOptions.SelectedShapes"/> or <see cref="PhysicsWorld.DrawOptions.SelectedShapeBounds"/>; changing the draw options never changes this state.
        /// The state persists until set to false, the shape is destroyed, or <see cref="PhysicsWorld.ClearDrawSelected"/> clears the whole world.
        /// The shape must also have <see cref="worldDrawing"/> enabled to be drawn.
        /// </remarks>
        public readonly bool selectedDrawing
        {
            get => PhysicsShape_GetSelectedDrawing(this);
            set => PhysicsShape_SetSelectedDrawing(stackalloc PhysicsShape[1] { this }, value);
        }

        /// <summary>
        /// Controls which Unity editor views this shape is drawn into.
        /// </summary>
        /// <remarks>
        /// This filters on top of the world's own <see cref="PhysicsWorld.drawTarget"/>: the world decides whether it draws into a view at all, and this decides whether this shape is included when it does.
        /// The state is not part of the shape definition and is never recorded, because it describes how the shape is being looked at rather than what it is.
        /// A player build has no Scene view, so a shape set to <see cref="PhysicsWorld.DrawTarget.SceneView"/> is never drawn in a build.
        /// </remarks>
        public readonly PhysicsWorld.DrawTarget drawTarget { get => PhysicsShape_GetDrawTarget(this); set => PhysicsShape_SetDrawTarget(this, value); }

        /// <summary>
        /// Set the selected drawing state on a batch of shapes.
        /// </summary>
        /// <remarks>
        /// The shapes can belong to different worlds; the world of each shape is locked only when it changes across the batch, so shapes should be ordered by world for the fewest locks.
        /// Any invalid shape in the batch is ignored.
        /// See <see cref="selectedDrawing"/> for what the state controls.
        /// </remarks>
        /// <param name="shapes">The shapes to set the selected drawing state on.</param>
        /// <param name="selected">The selected drawing state to set on every shape.</param>
        /// <returns>The number of shapes that were ignored (not set because the shape was invalid). A single warning is logged when any are ignored.</returns>
        public static int SetSelectedDrawing(ReadOnlySpan<PhysicsShape> shapes, bool selected) => PhysicsShape_SetSelectedDrawing(shapes, selected);

        /// <summary>
        /// Draw this shape's current state once, as custom drawing.
        /// </summary>
        /// <remarks>
        /// Unlike <see cref="selectedDrawing"/>, this does not persist: it draws once and is gone once every Scene/Game view has painted.
        /// </remarks>
        public readonly void Draw() => PhysicsShape_Draw(this);

        #endregion
    }
}
