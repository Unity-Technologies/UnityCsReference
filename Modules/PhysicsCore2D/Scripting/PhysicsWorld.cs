// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Jobs;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine.Scripting.APIUpdating;
using UnityEngine.Serialization;
using Unity.Scripting.LifecycleManagement;
using static Unity.U2D.Physics.Scripting2D;

namespace Unity.U2D.Physics
{
    /// <summary>
    /// A world is a container for all other physics objects such as <see cref="PhysicsBody"/>, <see cref="PhysicsShape"/>, <see cref="PhysicsJoint"/> etc.
    /// A world can be simulated in isolation from all other worlds.
    /// The number of worlds allocated up-front is defined by <see cref="PhysicsCoreSettings2D.initialWorldCapacity"/>, after which more are allocated on demand as required.
    /// A world is completely isolated from all other worlds.
    /// </summary>
    /// <remarks>
    /// Unity automatically creates a default world (<see cref="PhysicsWorld.defaultWorld"/>) so you don't need to create a world before adding bodies to it, although you can create additional, isolated worlds that run in parallel.
    /// </remarks>
    /// <example>
    /// <code lang="cs">
    /// <![CDATA[
    /// // Create a body in the world, with a definition object that sets the position
    /// // and enables physics, then attach a circle shape to it.
    /// using UnityEngine;
    /// using Unity.U2D.Physics;
    ///
    /// public class Example2DPhysics : MonoBehaviour
    /// {
    ///     void Start()
    ///     {
    ///         // Get the default world.
    ///         PhysicsWorld world = PhysicsWorld.defaultWorld;
    ///
    ///         // Create a body in the world, with a definition object that sets the
    ///         // position and enables physics.
    ///         PhysicsBody object1 = world.CreateBody(new PhysicsBodyDefinition
    ///         {
    ///             position = new Vector2(0.5f, 8f),
    ///             type = PhysicsBody.BodyType.Dynamic
    ///         });
    ///
    ///         // Attach a circle shape to the first body.
    ///         PhysicsShape objectShape1 = object1.CreateShape(new CircleGeometry());
    ///
    ///         // Create a second body in the world, with a definition object that
    ///         // sets the position and disables physics.
    ///         PhysicsBody object2 = world.CreateBody(new PhysicsBodyDefinition
    ///         {
    ///             position = new Vector2(0f, 0f),
    ///             type = PhysicsBody.BodyType.Static
    ///         });
    ///
    ///         // Attach a circle shape to the second body.
    ///         object2.CreateShape(new CircleGeometry
    ///         {
    ///             radius = 3f,
    ///         });
    ///     }
    /// }
    /// ]]>
    /// </code>
    /// </example>
    /// <seealso cref="PhysicsBody"/>
    /// <seealso cref="PhysicsShape"/>
    /// <seealso cref="PhysicsBodyDefinition"/>
    [StructLayout(LayoutKind.Sequential)]
    [MovedFrom(autoUpdateAPI: ScriptUpdateConstants.AutoUpdateAPI, sourceNamespace: ScriptUpdateConstants.SourceNamespace, sourceAssembly: ScriptUpdateConstants.SourceAssembly)]
    public readonly partial struct PhysicsWorld : IEquatable<PhysicsWorld>
    {
        #region Id

        internal readonly UInt16 m_Index1;
        readonly UInt16 m_Generation;

        /// <undoc/>
        public override readonly string ToString() => $"index={m_Index1}, generation={m_Generation}, isValid={isValid}";

        /// <summary>
        /// Get the world handle index.
        /// </summary>
        public readonly Int32 index => m_Index1;

        /// <summary>
        /// Get the world handle generation.
        /// </summary>
        public readonly UInt16 generation => m_Generation;

        #endregion

        #region Equality

        /// <undoc/>
        public override bool Equals(object obj) => obj is PhysicsWorld other && Equals(other);

        /// <undoc/>
        public bool Equals(PhysicsWorld other) { return m_Index1 == other.m_Index1 && m_Generation == other.m_Generation; }

        /// <undoc/>
        public static bool operator ==(PhysicsWorld lhs, PhysicsWorld rhs) => lhs.Equals(rhs);

        /// <undoc/>
        public static bool operator !=(PhysicsWorld lhs, PhysicsWorld rhs) => !(lhs == rhs);

        /// <undoc/>
        public override int GetHashCode() { return HashCode.Combine(m_Index1, m_Generation); }

        #endregion

        /// <summary>
        /// Defines when the simulation will run.
        /// </summary>
        public enum SimulationType
        {
            /// <summary>
            /// The simulation will automatically run during the FixedUpdate.
            /// </summary>
            FixedUpdate = 0,

            /// <summary>
            /// The simulation will automatically run during the Update.
            /// </summary>
            Update = 1,

            /// <summary>
            /// The simulation will only run when manually called with <see cref="PhysicsWorld.Simulate(float)"/>.
            /// </summary>
            Script = 2
        }

        /// <summary>
        /// Defines when changes to <see cref="UnityEngine.Transform"/> that are registered with <see cref="PhysicsWorld.RegisterTransformChange(Transform, PhysicsCallbacks.ITransformChangedCallback)"/> are called.
        /// 
        /// NOTE: In the Unity Editor when not in Play Mode, Transform change callbacks are always and only sent at the start of the frame for authoring purposes.
        /// </summary>
        public enum TransformChangeMode
        {
            /// <summary>
            /// Transform Change callbacks are not sent in play mode.
            /// </summary>
            Off,

            /// <summary>
            /// Transform Change callbacks are sent at the start of a frame prior to the "FixedUpdate" or "Update" script callbacks.
            /// This is typically used when any changes to Transform from the previous frame need to be handled before anything else runs.
            /// </summary>
            FrameStart,

            /// <summary>
            /// Transform Change callbacks are sent after the "FixedUpdate" script callbacks but before any "FixedUpdate" simulation(s).
            /// This is typically used when any changes to Transforms occur in the "FixedUpdate" script callbacks need to be handled before any "FixedUpdate" simulation(s).
            /// </summary>
            FixedUpdate,

            /// <summary>
            /// Transform Change callbacks are sent after the "Update" script callbacks but before any "Update" simulation(s).
            /// This is typically used when any changes to Transforms during the "Update" script callbacks need to be handled before any "Update" simulation(s).
            /// </summary>
            Update
        }

        /// <summary>
        /// Options for what happens to bodies and worlds when a scene loads in Single mode, or when you open a scene in the Editor.
        /// </summary>
        /// <remarks>
        /// A Single mode load closes every open scene, which destroys the GameObjects in them.
        /// Bodies and worlds are not GameObjects, so this setting decides which of them are destroyed at the same time.
        ///
        /// Whatever the setting, a body or world is never destroyed when its owner is a GameObject, or a component on a GameObject, that the load keeps.
        /// The load keeps a GameObject that you moved to the DontDestroyOnLoad scene with <see cref="UnityEngine.Object.DontDestroyOnLoad"/>, or one that has <see cref="HideFlags.DontSave"/> set.
        /// Any other owner does not keep its bodies and worlds, including an asset such as a ScriptableObject, even though the load does not unload the asset.
        /// You set a body's owner with <see cref="PhysicsBody.SetOwner(UnityEngine.Object)"/> and a world's owner with <see cref="PhysicsWorld.SetOwner(UnityEngine.Object)"/>.
        /// A world is also kept while it holds a body whose owner survives.
        ///
        /// A body keeps its shapes and chains.
        /// A joint is destroyed when either of the two bodies it connects is destroyed.
        /// A world that is kept, including the default world, keeps any settings your scripts changed, such as its gravity.
        ///
        /// This setting has no effect on an additive scene load, on unloading a scene, or on entering and exiting Play mode in the Editor.
        /// Additive loads and unloads never destroy bodies or worlds.
        /// Entering and exiting Play mode destroys every body and world and creates the default world again from the project settings.
        /// The one exception is entering Play mode with both Reload Domain and Reload Scene disabled, which keeps everything.
        ///
        /// Set it in the project settings with <see cref="PhysicsCoreSettings2D.sceneLoadMode"/>, and read it at runtime with <see cref="PhysicsWorld.sceneLoadMode"/>.
        /// </remarks>
        /// <example>
        /// <code lang="cs">
        /// <![CDATA[
        /// // Keep a body when the next scene loads, by giving it an owner that survives the load.
        /// using UnityEngine;
        /// using Unity.U2D.Physics;
        ///
        /// public class KeepBodyAcrossScenes : MonoBehaviour
        /// {
        ///     PhysicsBody m_Body;
        ///     int m_OwnerKey;
        ///
        ///     void Start()
        ///     {
        ///         // Move this GameObject to the DontDestroyOnLoad scene so it survives a Single mode load.
        ///         DontDestroyOnLoad(gameObject);
        ///
        ///         // Create a body owned by this component, so the body is kept when a scene loads.
        ///         m_Body = PhysicsWorld.defaultWorld.CreateBody();
        ///         m_OwnerKey = m_Body.SetOwner(this);
        ///     }
        ///
        ///     void OnDestroy()
        ///     {
        ///         // An owned body can only be destroyed with the owner key that SetOwner returned.
        ///         if (m_Body.isValid)
        ///             m_Body.Destroy(m_OwnerKey);
        ///     }
        /// }
        /// ]]>
        /// </code>
        /// </example>
        public enum SceneLoadMode
        {
            /// <summary>
            /// Destroys the bodies and worlds whose owner does not survive the load, apart from the default world, which is always kept.
            /// </summary>
            /// <remarks>
            /// When nothing at all survives the load, the default world is also reset, so a scene behaves the same way every time it loads.
            /// When something survives, the default world is not reset.
            /// A script that survives the load can still hold a handle to a destroyed body, and after a reset a new body could take that body's handle, so the script would act on the wrong body.
            /// </remarks>
            Automatic,

            /// <summary>
            /// Keeps every body and world, so your scripts decide what to destroy.
            /// </summary>
            /// <remarks>
            /// The default world is not reset.
            /// To reset it yourself, destroy everything in it, then call <see cref="PhysicsWorld.Reset"/>.
            /// </remarks>
            Manual
        }

        /// <summary>
        /// Defines how the 2D Transforms from each <see cref="PhysicsBody"/> are written to the 3D Transform system.
        /// </summary>
        public enum TransformWriteMode
        {
            /// <summary>
            /// Transforms are never written. This is the fastest operation.
            /// </summary>
            Off,

            /// <summary>
            /// Transforms are written but the rotation is converted to a <see cref="UnityEngine.Quaternion"/> where only a single axis is written, all others will be set to zero rotation.
            /// This is the fastest method of writing transforms however, any 3D rotations or rotations on the unused axis will be reset to zero.
            /// The rotational axis written to depends on the current <see cref="PhysicsWorld.TransformPlane"/> selected with <see cref="PhysicsWorld.transformPlane"/> where it will always be perpendicular to the transform plane.
            /// </summary>
            Fast2D,

            /// <summary>
            /// Transforms are written but the rotation is converted to a <see cref="UnityEngine.Quaternion"/> where the rotation of the body transform is merged into the existing 3D rotation.
            /// This is the slowest method of writing transforms however, all 3D rotations are preserved.
            /// The rotational axis written to depends on the current <see cref="PhysicsWorld.TransformPlane"/> selected with <see cref="PhysicsWorld.transformPlane"/> where it will always be perpendicular to the transform plane.
            /// </summary>
            Slow3D,

            /// <summary>
            /// Transforms are not written.
            /// Instead, the callback target set with <see cref="PhysicsWorld.transformWriteCallbackTarget"/> which must implement <see cref="PhysicsCallbacks.ITransformWriteCallback"/> will have <see cref="PhysicsCallbacks.ITransformWriteCallback.OnTransformWrite(PhysicsEvents.TransformWriteEvent)"/> called allowing custom transform writing.
            /// </summary>
            Custom
        }

        /// <summary>
        /// Defines if and how Transform tweens are calculated and/or written.
        /// </summary>
        public enum TransformTweenMode
        {
            /// <summary>
            /// Transform tweens are not calculated or written.
            /// </summary>
            Off,

            /// <summary>
            /// Transform tweens are calculated and written in parallel using a <see cref="UnityEngine.Jobs.TransformAccess"/>.
            /// </summary>
            Parallel,

            /// <summary>
            /// Transform tweens are calculated and written linearly on a single thread, likely the main-thread.
            /// This may be faster than using <see cref="PhysicsWorld.TransformTweenMode.Parallel"/> if the majority of the <see cref="UnityEngine.Transform"/> are not split across hierarchies so that they can be written in parallel.
            /// To further clarify, if most of the <see cref="UnityEngine.Transform"/> are not interleaved across different hierarchies, this non-parallel (sequential) mode may be faster than <see cref="PhysicsWorld.TransformTweenMode.Parallel"/>,
            /// because it avoids the overhead of splitting and synchronizing work across multiple threads when there is not enough independent hierarchy work to parallelize efficiently.
            /// </summary>
            Sequential,

            /// <summary>
            /// Transform tweens are not calculated or written.
            /// Instead, the callback target set with <see cref="PhysicsWorld.transformWriteCallbackTarget"/> which must implement <see cref="PhysicsCallbacks.ITransformWriteCallback"/> will be have <see cref="PhysicsCallbacks.ITransformWriteCallback.OnTransformTweenWrite(PhysicsEvents.TransformTweenWriteEvent)"/> called allowing custom transform tween writing.
            /// </summary>
            Custom
        }

        /// <summary>
        /// Defines the reason why a <see cref="UnityEngine.Transform"/> changed.
        /// Register and unregister for transform changes with <see cref="PhysicsWorld.RegisterTransformChange(Transform, PhysicsCallbacks.ITransformChangedCallback)"/> and <see cref="PhysicsWorld.UnregisterTransformChange(Transform, PhysicsCallbacks.ITransformChangedCallback)"/>.
        /// </summary>
        [Flags]
        public enum TransformChangeReason
        {
            /// <summary>
            /// The World-space position of the transform changed.
            /// Changing a parent results in an event in children transform too.
            /// See <see cref="UnityEngine.Transform.position"/>.
            /// </summary>
            WorldPosition = 1 << 0,

            /// <summary>
            /// The World-space rotation of the transform changed.
            /// Changing a parent results in an event in children transform too.
            /// See <see cref="UnityEngine.Transform.rotation"/>.
            /// </summary>
            WorldRotation = 1 << 1,

            /// <summary>
            /// The World-space scale of the transform changed.
            /// Changing a parent results in an event in children transform too.
            /// See <see cref="UnityEngine.Transform.lossyScale"/>.
            /// </summary>
            WorldScale = 1 << 2,

            /// <summary>
            /// The local position of the transform changed.
            /// This does not propagate to children or parent transforms.
            /// See <see cref="UnityEngine.Transform.localPosition"/>.
            /// </summary>
            LocalPosition = 1 << 3,

            /// <summary>
            /// The local rotation of the transform changed.
            /// This does not propagate to children or parent transforms.
            /// See <see cref="UnityEngine.Transform.localRotation"/>.
            /// </summary>
            LocalRotation = 1 << 4,

            /// <summary>
            /// The local scale of the transform changed.
            /// This does not propagate to children or parent transforms.
            /// See <see cref="UnityEngine.Transform.localScale"/>.
            /// </summary>
            LocalScale = 1 << 5,

            /// <summary>
            /// The animation system wrote a physics-based world-space TRS change.
            /// </summary>
            Animation = 1 << 6,

            /// <summary>
            /// The parent transform hierarchy changed.
            /// Indicates that a direct or indirect parent has been added, removed or re-parented.
            /// </summary>
            ParentHierarchy = 1 << 7,

            /// <summary>
            /// The world-space position, rotation or scale of the transform changed.
            /// </summary>
            AnyWorld = WorldPosition | WorldRotation | WorldScale,

            /// <summary>
            /// The local position, rotation or scale of the transform changed.
            /// </summary>
            AnyLocal = LocalPosition | LocalRotation | LocalScale,

            /// <summary>
            /// Any transform change.
            /// </summary>
            Any = AnyWorld | AnyLocal | Animation | ParentHierarchy
        }

        /// <summary>
        /// Defines the 2D Transform plane where Transform writes will occur.
        /// This also defines the rotation axis which will automatically be perpendicular to the selected plane.
        /// See <see cref="PhysicsWorld.transformPlane"/>.
        /// </summary>
        public enum TransformPlane
        {
            /// <summary>
            /// XY plane with anti-clockwise Z rotation.
            /// </summary>
            XY = 0,

            /// <summary>
            /// XZ plane with anti-clockwise Y rotation.
            /// </summary>
            XZ = 1,

            /// <summary>
            /// ZY plane with anti-clockwise X rotation.
            /// </summary>
            ZY = 2,

            /// <summary>
            /// Use the assigned <see cref="PhysicsWorld.transformPlaneCustom"/> to allow transformation writing and reading to/from a custom 2D plane.
            /// </summary>
            Custom = 3
        }

        /// <summary>
        /// A transformation applied to the transform write if <see cref="PhysicsWorld.transformPlane"/> is set to <see cref="PhysicsWorld.TransformPlane.Custom"/>.
        /// </summary>
        [Serializable]
        public partial record struct TransformPlaneCustom : ISerializationCallbackReceiver
        {
            /// <summary>
            /// Create a transform plane custom as identity.
            /// </summary>
            public TransformPlaneCustom()
            {
                m_Translate = default;
                m_Rotate = default;

                CalculatePlaneCustom();
            }

            /// <summary>
            /// Create a transform plane custom.
            /// </summary>
            /// <param name="translate">The custom translation.</param>
            /// <param name="rotate">The custom EULER rotation.</param>
            public TransformPlaneCustom(Vector3 translate, Vector3 rotate)
            {
                m_Translate = translate;
                m_Rotate = rotate;

                CalculatePlaneCustom();
            }

            /// <summary>
            /// Get the custom translation.
            /// </summary>
            public readonly Vector3 translate => m_Translate;

            /// <summary>
            /// Get the custom rotation.
            /// </summary>
            public readonly Vector3 rotate => m_Rotate;

            /// <summary>
            /// Get the custom matrix defining how to transform from <see cref="PhysicsWorld"/> space to the custom world-space.
            ///
            /// NOTE: This is the inverse of the <see cref="PhysicsWorld.TransformPlaneCustom.fromCustom"/> matrix.
            /// </summary>
            public readonly Matrix4x4 toCustom => m_ToCustom;

            /// <summary>
            /// Get the custom matrix defining how to transform from the custom world-space to the <see cref="PhysicsWorld"/> space.
            ///
            /// NOTE: This is the inverse of the <see cref="PhysicsWorld.TransformPlaneCustom.toCustom"/> matrix.
            /// </summary>
            public readonly Matrix4x4 fromCustom => m_FromCustom;

            /// <summary>
            /// Project the position and rotation to the custom transform plane.
            /// </summary>
            /// <param name="physicsTransform">The physics transform to project.</param>
            /// <param name="position">The 3D transformed position.</param>
            /// <param name="rotation">The 3D transformed rotation.</param>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            internal readonly void PlaneProjection(in PhysicsTransform physicsTransform, out Vector3 position, out Quaternion rotation)
            {
                position = ToPosition(physicsTransform.position);

                var physicsRotation = PhysicsRotate.FromRadians(physicsTransform.rotation.radians * 0.5f);
                rotation = m_CustomRotation * new Quaternion(0.0f, 0.0f, physicsRotation.sin, physicsRotation.cos);
            }

            /// <summary>
            /// Transform a 2D <see cref="PhysicsWorld"/> position to a 3D custom world-space position.
            /// </summary>
            /// <param name="position">The 2D position to transform.</param>
            /// <returns>The transformed 3D position.</returns>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public readonly Vector3 ToPosition(Vector2 position) => toCustom.MultiplyPoint(position);

            /// <summary>
            /// Transform from a 3D custom world-space position back to a 2D <see cref="PhysicsWorld"/> position.
            /// </summary>
            /// <param name="position">The 3D position to transform.</param>
            /// <returns>The transformed 2D position.</returns>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public readonly Vector2 FromPosition(Vector3 position) => fromCustom.MultiplyPoint(position);

            // Calculate the resultant custom transform plane.
            void CalculatePlaneCustom()
            {
                // Calculate the projection rotation.
                m_CustomRotation = Quaternion.Euler(m_Rotate);

                // Calculate the matrices.
                m_ToCustom = Matrix4x4.TRS(m_Translate, m_CustomRotation, Vector3.one);
                m_FromCustom = m_ToCustom.inverse;
            }

            // ISerializationCallbackReceiver.
            void ISerializationCallbackReceiver.OnBeforeSerialize() => CalculatePlaneCustom();
            void ISerializationCallbackReceiver.OnAfterDeserialize() => CalculatePlaneCustom();

            /// <undoc/>
            public override readonly string ToString() => base.ToString();

            #region Internal

            [SerializeField] internal Vector3 m_Translate;
            [SerializeField] internal Vector3 m_Rotate;
            Matrix4x4 m_ToCustom;
            Matrix4x4 m_FromCustom;
            Quaternion m_CustomRotation;

            #endregion
        }

        /// <summary>
        /// A ignore flags are a narrow selection of objects/types in the world which needs to be ignored.
        /// </summary>
        [Flags]
        public enum IgnoreFilter : int
        {
            /// <summary>
            /// No draw filtering occurs.
            /// </summary>
            None = 0,

            /// <summary>
            /// Ignore <see cref="PhysicsBody"/> of type <see cref="PhysicsBody.BodyType.Static"/>.
            /// </summary>
            IgnoreStaticBodies = 1 << 0,

            /// <summary>
            /// Ignore <see cref="PhysicsBody"/> of type <see cref="PhysicsBody.BodyType.Kinematic"/>.
            /// </summary>
            IgnoreKinematicBodies = 1 << 1,

            /// <summary>
            /// Ignore <see cref="PhysicsBody"/> of type <see cref="PhysicsBody.BodyType.Dynamic"/>.
            /// </summary>
            IgnoreDynamicBodies = 1 << 2,

            /// <summary>
            /// Ignore <see cref="PhysicsShape"/> that are configured as a trigger.
            /// See <see cref="PhysicsShape.isTrigger"/>.
            /// </summary>
            IgnoreTriggerShapes = 1 << 3,

            /// <summary>
            /// Ignore <see cref="PhysicsShape"/> that are not configured as a trigger.
            /// See <see cref="PhysicsShape.isTrigger"/>.
            /// </summary>
            IgnoreNonTriggerShapes = 1 << 4,

            /// <summary>
            /// Ignore <see cref="PhysicsShape"/> of type <see cref="PhysicsShape.ShapeType.Circle"/>.
            /// See <see cref="PhysicsShape.shapeType"/>.
            /// </summary>
            IgnoreCircleShapes = 1 << 5,

            /// <summary>
            /// Ignore <see cref="PhysicsShape"/> of type <see cref="PhysicsShape.ShapeType.Capsule"/>.
            /// See <see cref="PhysicsShape.shapeType"/>.
            /// </summary>
            IgnoreCapsuleShapes = 1 << 6,

            /// <summary>
            /// Ignore <see cref="PhysicsShape"/> of type <see cref="PhysicsShape.ShapeType.Polygon"/>.
            /// See <see cref="PhysicsShape.shapeType"/>.
            /// </summary>
            IgnorePolygonShapes = 1 << 7,

            /// <summary>
            /// Ignore <see cref="PhysicsShape"/> of type <see cref="PhysicsShape.ShapeType.Segment"/>.
            /// See <see cref="PhysicsShape.shapeType"/>.
            /// </summary>
            IgnoreSegmentShapes = 1 << 8,

            /// <summary>
            /// Ignore <see cref="PhysicsShape"/> of type <see cref="PhysicsShape.ShapeType.ChainSegment"/>.
            /// See <see cref="PhysicsShape.shapeType"/> and <see cref="PhysicsChain"/>.
            /// </summary>
            IgnoreChainSegmentShapes = 1 << 9
        }

        /// <summary>
        /// Controls drawing and rendering is allowed.
        /// 
        /// NOTE: Drawing and rendering are always available in the Unity Editor however rendering requires compute buffer support on any device it is used without which no rendering will occur.
        /// </summary>
        public enum RenderingMode
        {
            /// <summary>
            /// Drawing and rendering is only available in the Editor and not in a player build.
            /// </summary>
            EditorOnly,

            /// <summary>
            /// Drawing and rendering is available in both the Editor and a Development player build.
            /// </summary>
            DevelopmentPlayer,

            /// <summary>
            /// Drawing and rendering is available in the Editor and any player build.
            /// </summary>
            AnyPlayer,
        };

        /// <summary>
        /// Controls which properties of a <see cref="PhysicsShape.ContactManifold.ManifoldPoint"/> are drawn when drawing contact points.
        /// </summary>
        public enum DrawContactType
        {
            /// <summary>
            /// This will draw <see cref="PhysicsShape.ContactManifold.ManifoldPoint.pointA"/>.
            /// </summary>
            Point = 1,

            /// <summary>
            /// This will draw <see cref="PhysicsShape.ContactManifold.ManifoldPoint.anchorA"/>.
            /// </summary>
            AnchorA = 2,

            /// <summary>
            /// This will draw <see cref="PhysicsShape.ContactManifold.ManifoldPoint.anchorB"/>.
            /// </summary>
            AnchorB = 3,

            /// <summary>
            /// This will draw the position half-way between <see cref="PhysicsShape.ContactManifold.ManifoldPoint.anchorA"/> and <see cref="PhysicsShape.ContactManifold.ManifoldPoint.anchorB"/>.
            /// </summary>
            Average = 4
        }

        /// <summary>
        /// Controls which Unity editor views a <see cref="PhysicsWorld"/> is drawn into.
        /// This only filters the built-in viewport rendering and does not control whether drawing occurs at all, which is governed by <see cref="PhysicsWorld.DrawOptions"/> and <see cref="PhysicsCoreSettings2D.renderingMode"/>.
        /// </summary>
        public enum DrawTarget
        {
            /// <summary>
            /// The world is drawn in both the Scene view and the Game view.
            /// </summary>
            Both = 0,

            /// <summary>
            /// The world is drawn only in the Scene view.
            /// A player build has no Scene view, so selecting this means the world is never drawn in a build.
            /// </summary>
            SceneView = 1,

            /// <summary>
            /// The world is drawn only in the Game view.
            /// </summary>
            GameView = 2
        }

        #region Globals

        /// <summary>
        /// Get the number of worlds currently allocated.
        /// The world array grows on demand, so this can exceed <see cref="PhysicsCoreSettings2D.initialWorldCapacity"/> and can also differ from it if that setting was changed without restarting the physics system.
        /// </summary>
        public static int allocatedWorldCapacity => PhysicsGlobal_GetAllocatedWorldCapacity();

        /// <summary>
        /// Get/Set whether safety threading locks are enabled or not.
        /// Locks are enabled by default however on platforms that do not support threading, locks are not used.
        /// Disabling locks can result in a small performance boost however, please note the following EXTREME CAUTIONS.
        /// 
        /// Typically, per-world, multiple read operations can happen in parallel however only a single write operation can occur concurrently.
        /// 
        /// Read and write operations can never happen at the same time.
        /// Locking is a self-balancing reader-preferred system that tries to reduce writers "starving".
        /// Once a writer is in a queue, it registers incoming readers as waiting readers and, once active readers are handled, it starts processing a single writer.
        /// After that writer has been handled, it flips waiting readers into active readers and processes them.
        /// Whilst this system is extremely fast, it does have a very small overhead.
        /// Disabling this system can give a small performance boost but is nearly always not worth it therefore this option should be used for testing only.
        /// 
        /// EXTREME CAUTION should be taken if disabling locks on platforms that support threading!
        /// A majority of this API is thread-safe and is is due to the safety locks!
        /// Locks are used to ensure that read and write operations do not interfere with each other.
        /// Locks also ensure that no read or write operations happen during a simulation step.
        /// Overlapping read or write operations will almost certainly result in corruptions and a subsequent crash, so unless you are absolutely sure this is not the case, do not disable locks!
        /// </summary>
        public static bool safetyLocksEnabled { get => PhysicsGlobal_GetSafetyLocksEnabled(); set => PhysicsGlobal_SetSafetyLocksEnabled(value); }

        /// <summary>
        /// Get if the automatic simulation of any <see cref="PhysicsWorld"/> is temporarily disabled.
        /// When true, no automatic simulation will occur.
        /// When false, normal operation occurs with automatic simulation.
        /// This can be controlled via <see cref="PhysicsCoreSettings2D.disableSimulation"/>.
        /// </summary>
        public static bool disableSimulation => PhysicsGlobal_GetDisableSimulation();

        /// <summary>
        /// Get if worlds are always drawn independent of whether rendering is currently active or not as specified by <see cref="PhysicsWorld.renderingMode"/>.
        /// When true, world drawing is always active and a <see cref="PhysicsEvents.WorldDrawResults"/> event is produced containing the <see cref="PhysicsWorld.DrawResults"/>.
        /// When false, world drawing only occurs depending on the <see cref="PhysicsWorld.renderingMode"/> setting.
        /// This can be controlled via <see cref="PhysicsCoreSettings2D.alwaysDrawWorlds"/>.
        /// </summary>
        public static bool alwaysDrawWorlds => PhysicsGlobal_GetAlwaysDrawWorlds();

        /// <summary>
        /// Get if rendering is currently allowed.
        /// Rendering is always allowed in the Editor however it is only allowed elsewhere depending on <see cref="PhysicsCoreSettings2D.renderingMode"/>.
        /// </summary>
        public static bool isRenderingAllowed => PhysicsGlobal_IsRenderingAllowed();

        /// <summary>
        /// Get the number of created worlds.
        /// This will be a value in the range of 1 to <see cref="allocatedWorldCapacity"/>.
        /// </summary>
        public static int worldCount => PhysicsWorld_GetWorldCount();

        /// <summary>
        /// Gets how many simulations can be started in parallel.
        /// 
        /// Whilst running simulations in parallel can improver overall performance, workers should ideally be left free for the simulation solver otherwise it may degrade solving performance.
        /// The actual quantity of workers used will always be capped to those available on the current device.
        /// If the total number of workers available is below 4 then parallel simulation won't occur as generally this would reduce overall performance, however parallel solving of each simulation using workers will still be used.
        /// This should not be confused with the quantity of workers used when solving a simulation.
        /// </summary>
        public static int concurrentSimulations { get => PhysicsGlobal_GetConcurrentSimulations(); }

        /// <summary>
        /// Get the internal length units per meter. Changes won't take effect until exiting play mode.
        /// The physics system relates all length units on meters but you may need different units for your project.
        /// You can set this value to use different units but it should only be modified before any other calls to the physics system occur and only modified once.
        /// Changing this value after any physics object has been created can result in severe simulation instabilities.
        ///
        /// For example, if your game uses pixels for units you can use pixels for all length values sent to the physics system.
        /// There should be no extra cost however, the physics system has some internal tolerances and thresholds that have been tuned for meters.
        /// By calling this function, the physics system is better able to adjust those tolerances and thresholds to improve accuracy.
        /// A good rule of thumb is to pass the height of your player character to this function. So if your player character is 32 pixels high, then pass 32 to this function.
        /// Then you may confidently use pixels for all the length values sent to the physics system.
        /// All length values returned from the physics system will also then be in pixels because the physics system does not do any scaling internally,
        /// however, you are now on the hook for coming up with good values for gravity, density, and forces.
        ///
        /// The default value is 1.
        /// </summary>
        public static float lengthUnitsPerMeter => PhysicsGlobal_GetLengthUnitsPerMeter();

        /// <summary>
        /// Get if the option of <see cref="PhysicsCoreSettings2D.usePhysicsLayers"/> is active or not.
        /// If no <see cref="PhysicsCoreSettings2D"/> asset is assigned, this option will return false (inactive).
        /// When active, the physics 64-bit layers are used (see <see cref="PhysicsCoreSettings2D.physicsLayerNames"/>) for property drawers and <see cref="PhysicsLayers.GetLayerMask(string[])"/>.
        /// When inactive, the 32-bit layers are used (see <see cref="UnityEngine.LayerMask"/>)  for property drawers and <see cref="PhysicsLayers.GetLayerMask(string[])"/>.
        /// In all cases, the physics system itself will always use the full 64-bit layers assigned, however when using 32-bit layers, the top 32-bits will be set to zero.
        /// </summary>
        public static bool usePhysicsLayers => PhysicsGlobal_GetUsePhysicsLayers();

        /// <summary>
        /// Get the current value of <see cref="PhysicsCoreSettings2D.transformChangeMode"/>.
        /// See <see cref="PhysicsWorld.TransformChangeMode"/>.
        /// </summary>
        public static TransformChangeMode transformChangeMode => PhysicsGlobal_GetTransformChangeMode();

        /// <summary>
        /// Get the current value of <see cref="PhysicsCoreSettings2D.renderingMode"/>.
        /// 
        /// NOTE: Drawing and rendering are always available in the Unity Editor however rendering requires compute buffer support on any device it is used without which no rendering will occur.
        /// </summary>
        public static RenderingMode renderingMode => PhysicsGlobal_GetRenderingMode();

        /// <summary>
        /// The bodies and worlds destroyed when a scene loads in Single mode, as set in the project settings.
        /// </summary>
        /// <remarks>
        /// This is the value of <see cref="PhysicsCoreSettings2D.sceneLoadMode"/> in the project settings, and you cannot change it from a script.
        /// See <see cref="PhysicsWorld.SceneLoadMode"/> for what each value does.
        /// </remarks>
        public static SceneLoadMode sceneLoadMode => PhysicsGlobal_GetSceneLoadMode();

        /// <summary>
        /// Get the current value of <see cref="PhysicsCoreSettings2D.contactFilterMode"/>.
        /// </summary>
        /// <remarks>
        /// This is the project-wide mode. A world uses it only while its <see cref="contactFilterModeOverride"/> is <see cref="PhysicsShape.ContactFilterModeOverride.Global"/>.
        /// </remarks>
        public static PhysicsShape.ContactFilterMode contactFilterMode => PhysicsGlobal_GetContactFilterMode();

        /// <summary>
        /// Get the current value of <see cref="PhysicsCoreSettings2D.contactFilterGroupMode"/>.
        /// </summary>
        /// <remarks>
        /// This is the project-wide mode. A world uses it only while its <see cref="contactFilterGroupModeOverride"/> is <see cref="PhysicsShape.ContactFilterGroupModeOverride.Global"/>.
        /// </remarks>
        public static PhysicsShape.ContactFilterGroupMode contactFilterGroupMode => PhysicsGlobal_GetContactFilterGroupMode();

        /// <summary>
        /// Gets what physics considers a large extent in the world.
        /// Positions greater than approximately 16km will have precision problems, so 100km as a limit should be fine in all cases. This is used to detect bad values.
        /// This value is 100000.0f * <see cref="PhysicsWorld.lengthUnitsPerMeter"/>.
        /// </summary>
        public static float hugeWorldExtent => PhysicsWorld_GetHugeWorldExtent();

        /// <summary>
        /// Get the small length used as a collision and constraint tolerance, in meters. Usually it is chosen to be numerically significant, but visually insignificant.
        /// This value is 0.005f * <see cref="PhysicsWorld.lengthUnitsPerMeter"/>. Normally this is 0.5cm.
        /// </summary>
        public static float linearSlop => PhysicsWorld_GetLinearSlop();

        /// <summary>
        /// Get the minimum length allowed between the two points that define a segment-like edge (Segment, Capsule, ChainSegment), below which the edge is degenerate.
        /// This value is <see cref="PhysicsWorld.linearSlop"/>.
        /// </summary>
        public static float minEdgeLength => linearSlop;

        /// <summary>
        /// Get the minimum length of an edge in a polygon built from arbitrary vertices. Two vertices closer together than this are welded into one when the polygon is built.
        /// This value is 0.5f * <see cref="PhysicsWorld.linearSlop"/>.
        /// </summary>
        public static float minPolygonEdgeLength => 0.5f * linearSlop;

        /// <summary>
        /// Get the minimum perpendicular distance a vertex must be from the line through its neighbors in a polygon built from arbitrary vertices. A vertex closer than this is treated as collinear and removed when the polygon is built.
        /// This value is 2.0f * <see cref="PhysicsWorld.linearSlop"/>.
        /// </summary>
        public static float minPolygonCollinearDistance => 2.0f * linearSlop;

        /// <summary>
        /// Get the distance at which speculative contacts will be calculated. This reduces jitter.
        /// This value is 4.0f * <see cref="PhysicsWorld.lengthUnitsPerMeter"/>. Normally this is 2cm.
        /// </summary>
        public static float speculativeContactDistance => PhysicsWorld_GetSpeculativeContactDistance();

        /// <summary>
        /// Get the distance used to expand AABBs in the broadphase dynamic tree, in meters. This allows broadphase proxies to move by a small amount without triggering a tree adjustment.
        /// This value is 0.05f * <see cref="PhysicsWorld.lengthUnitsPerMeter"/>. Normally this is 5cm.
        /// </summary>
        public static float aabbMargin => PhysicsWorld_GetAABBMargin();

        /// <summary>
        /// Get the maximum rotation of a body per time step, in degrees. This limit is very large and is used to prevent numerical problems.
        /// This value is approximately 45-degrees or 0.25f * <see cref="PhysicsMath.PI"/> radians.
        /// </summary>
        public static float bodyMaxRotation => PhysicsWorld_GetBodyMaxRotation();

        /// <summary>
        /// Get the time that a body must be still before it will go to sleep, in seconds.
        /// This value is 0.5 seconds.
        /// </summary>
        public static float bodyTimeToSleep => PhysicsWorld_GetBodyTimeToSleep();

        /// <summary>
        /// Get the default world created at start-up.
        /// This world cannot be destroyed as it is permanently owned by Unity itself.
        /// See <see cref="PhysicsWorld.SetOwner(UnityEngine.Object)"/> and <see cref="PhysicsWorld.isOwned"/>.
        /// </summary>
        public static PhysicsWorld defaultWorld => PhysicsGlobal_GetDefaultWorld();

        /// <summary>
        /// Set the <see cref="UnityEngine.Transform"/> position without causing a <see cref="PhysicsEvents.TransformChangeEvent"/> to be generated by default.
        /// See <see cref="PhysicsWorld.RegisterTransformChange(Transform, PhysicsCallbacks.ITransformChangedCallback)"/>.
        /// </summary>
        /// <param name="transform">The transform to change.</param>
        /// <param name="position">The global position to set the transform to.</param>
        /// <param name="transformChangedEvent">By default, no transform changed event will be produced however this behaviour can be overridden with this argument.</param>
        public static void SetTransform(Transform transform, ref Vector3 position, bool transformChangedEvent = false)
        {
            var rotation = transform.rotation;
            PhysicsWorld_SetTransform(transform, ref position, ref rotation, transformChangedEvent);
        }

        /// <summary>
        /// Set the <see cref="UnityEngine.Transform"/> position and rotation without causing a <see cref="PhysicsEvents.TransformChangeEvent"/> to be generated.
        /// See <see cref="PhysicsWorld.RegisterTransformChange(Transform, PhysicsCallbacks.ITransformChangedCallback)"/>.
        /// </summary>
        /// <param name="transform">The transform to change.</param>
        /// <param name="position">The global position to set the transform to.</param>
        /// <param name="rotation">The global rotation to set the transform to.</param>
        /// <param name="transformChangedEvent">By default, no transform changed event will be produced however this behaviour can be overridden with this argument.</param>
        public static void SetTransform(Transform transform, ref Vector3 position, ref Quaternion rotation, bool transformChangedEvent = false) => PhysicsWorld_SetTransform(transform, ref position, ref rotation, transformChangedEvent);

        /// <summary>
        /// Set the <see cref="UnityEngine.Jobs.TransformAccess"/> position without causing a <see cref="PhysicsEvents.TransformChangeEvent"/> to be generated.
        /// See <see cref="PhysicsWorld.RegisterTransformChange(Transform, PhysicsCallbacks.ITransformChangedCallback)"/>.
        /// </summary>
        /// <param name="transformAccess">The <see cref="UnityEngine.Jobs.TransformAccess"/>used to change the transform.</param>
        /// <param name="position">The global position to set the transform to.</param>
        /// <param name="transformChangedEvent">By default, no transform changed event will be produced however this behaviour can be overridden with this argument.</param>
        public static void SetTransformAccess(ref TransformAccess transformAccess, ref Vector3 position, bool transformChangedEvent = false)
        {
            var rotation = transformAccess.rotation;
            PhysicsWorld_SetTransformAccess(ref transformAccess, ref position, ref rotation, transformChangedEvent);
        }

        /// <summary>
        /// Set the <see cref="UnityEngine.Jobs.TransformAccess"/> position and rotation without causing a <see cref="PhysicsEvents.TransformChangeEvent"/> to be generated.
        /// See <see cref="PhysicsWorld.RegisterTransformChange(Transform, PhysicsCallbacks.ITransformChangedCallback)"/>.
        /// </summary>
        /// <param name="transformAccess">The <see cref="UnityEngine.Jobs.TransformAccess"/>used to change the transform.</param>
        /// <param name="position">The global position to set the transform to.</param>
        /// <param name="rotation">The global rotation to set the transform to.</param>
        /// <param name="transformChangedEvent">By default, no transform changed event will be produced however this behaviour can be overridden with this argument.</param>
        public static void SetTransformAccess(ref TransformAccess transformAccess, ref Vector3 position, ref Quaternion rotation, bool transformChangedEvent = false) => PhysicsWorld_SetTransformAccess(ref transformAccess, ref position, ref rotation, transformChangedEvent);

        /// <summary>
        /// Register a transform watcher to call the specified callback when a transform changes.
        /// See <see cref="PhysicsEvents.TransformChangeEvent"/> for the types of transform changes that are watched for.
        ///
        /// You MUST unregister this when no longer needed with <see cref="PhysicsWorld.UnregisterTransformChange(Transform, PhysicsCallbacks.ITransformChangedCallback)"/> otherwise you will receive warnings.
        /// </summary>
        /// <param name="transform">The transform to watch for changes.</param>
        /// <param name="callback">The callback to perform when a transform change is detected.</param>
        public static void RegisterTransformChange(Transform transform, PhysicsCallbacks.ITransformChangedCallback callback) => PhysicsTransformWatcher.RegisterWatcher(transform, callback);

        /// <summary>
        /// Unregister a transform watched to stop calling the specified callback when a transform changes.
        /// See <see cref="PhysicsEvents.TransformChangeEvent"/> for the types of transform changes that are watched for.
        /// </summary>
        /// <param name="transform">The transform to stop watching changes on.</param>
        /// <param name="callback">The callback to stop being called when a transform change is detected.</param>
        public static void UnregisterTransformChange(Transform transform, PhysicsCallbacks.ITransformChangedCallback callback) => PhysicsTransformWatcher.UnregisterWatcher(transform, callback);

        /// <summary>
        /// Checks for any transform changes.
        /// Anything using <see cref="PhysicsWorld.RegisterTransformChange(Transform, PhysicsCallbacks.ITransformChangedCallback)"/> will immediately be notified of any changes.
        /// This should be used sparingly otherwise it may impact performance.
        /// The preference should be not using this but instead control transform changes to be monitored with <see cref="PhysicsWorld.transformChangeMode"/>.
        /// </summary>
        /// <returns>The number of changed transforms that were detected.</returns>
        public static int CheckTransformChanges() => PhysicsGlobal_CheckTransformChanges();

        #endregion

        /// <summary>
        /// Get all the active <see cref="PhysicsWorld"/>.
        /// This includes the <see cref="PhysicsWorld.defaultWorld"/> so will always contain at least a single world.
        /// </summary>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The active world results. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public static NativeArray<PhysicsWorld> GetWorlds(Allocator allocator = Unity.Collections.Allocator.Temp) => PhysicsWorld_GetWorlds(allocator).ToNativeArray<PhysicsWorld>();

        /// <summary>
        /// Get all the active <see cref="PhysicsBody"/> in the specified world.
        /// </summary>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The active body results. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public readonly NativeArray<PhysicsBody> GetBodies(Allocator allocator = Unity.Collections.Allocator.Temp) => PhysicsWorld_GetBodies(this, allocator).ToNativeArray<PhysicsBody>();

        /// <summary>
        /// Get all the active <see cref="PhysicsJoint"/> in the specified world.
        /// </summary>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The active joints results. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public readonly NativeArray<PhysicsJoint> GetJoints(Allocator allocator = Unity.Collections.Allocator.Temp) => PhysicsWorld_GetJoints(this, allocator).ToNativeArray<PhysicsJoint>();

        /// <summary>
        /// Get the <see cref="UnityEngine.Transform"/> that owns each <see cref="PhysicsBody"/>, <see cref="PhysicsShape"/> and <see cref="PhysicsJoint"/> in this world.
        /// Only owners that are a <see cref="UnityEngine.Component"/> contribute a Transform, and each Transform is included only once.
        /// This must be called from the main thread.
        /// </summary>
        /// <returns>The owned transform results as a <see cref="UnityEngine.Jobs.TransformAccessArray"/>. This must be disposed of after use otherwise leaks will occur.</returns>
        public readonly unsafe TransformAccessArray GetOwnedTransforms()
        {
            var transforms = new TransformAccessArray(0);
            PhysicsWorld_GetOwnedTransforms(this, new IntPtr(&transforms));
            return transforms;
        }

        /// <summary>
        /// Create a PhysicsWorld using the <see cref="PhysicsWorldDefinition.defaultDefinition"/>.
        /// </summary>
        /// <returns>The created world.</returns>
        public static PhysicsWorld Create() => Create(PhysicsWorldDefinition.defaultDefinition);

        /// <summary>
        /// Create a PhysicsWorld.
        /// </summary>
        /// <remarks>
        /// You don't need to create a world before you add physics objects, because Unity automatically creates one you can fetch with <see cref="PhysicsWorld.defaultWorld"/>.
        /// This method isn't thread-safe. Call it only from the main thread.
        /// A world starts running as soon as you create it. Set <see cref="PhysicsWorld.paused"/> to `true` to pause its simulation.
        /// </remarks>
        /// <param name="definition">The world definition to use when creating the new physics world.</param>
        /// <returns>The created world.</returns>
        /// <example>
        /// <code lang="cs">
        /// <![CDATA[
        /// // Create a public world definition so its properties display in the
        /// // Inspector window, then create a world from it.
        /// using UnityEngine;
        /// using Unity.U2D.Physics;
        ///
        /// public class CreateWorld : MonoBehaviour
        /// {
        ///     public PhysicsWorldDefinition worldDefinition = new PhysicsWorldDefinition();
        ///     public PhysicsWorld world;
        ///
        ///     void Awake()
        ///     {
        ///         world = PhysicsWorld.Create(worldDefinition);
        ///     }
        /// }
        /// ]]>
        /// </code>
        /// </example>
        /// <seealso cref="PhysicsWorld.defaultWorld"/>
        /// <seealso cref="PhysicsWorldDefinition"/>
        public static PhysicsWorld Create(PhysicsWorldDefinition definition) => PhysicsWorld_Create(definition);

        /// <summary>
        /// An opaque, point-in-time capture of a <see cref="PhysicsWorld"/> simulation state, produced by <see cref="PhysicsWorld.CreateSnapshot"/>.
        /// Restore it into the same world with <see cref="PhysicsWorld.ApplySnapshot"/>, or create a new world from it with <see cref="PhysicsWorld.Create(Snapshot, PhysicsWorldDefinition)"/>.
        /// </summary>
        /// <remarks>
        /// A snapshot owns native memory and must be disposed after use.
        /// A snapshot is only valid for the same Unity build that produced it and is not a portable on-disk format.
        /// A snapshot stores the world's <see cref="PhysicsBody"/>, <see cref="PhysicsShape"/>, <see cref="PhysicsChain"/> and <see cref="PhysicsJoint"/> objects.
        /// It also stores their user data, owner user data and owner, and the transform write mode of each body.
        /// Restoring a snapshot keeps each object's owner as information, but nothing restored is owned, because every owner key is restored as zero.
        /// No restored body has a <see cref="PhysicsBody.transformObject"/>, so a restored world never writes to a Transform until you set one again.
        /// Callback targets are not restored, and the world's own state, such as its user data, name and draw settings, is never changed by a restore.
        /// </remarks>
        public struct Snapshot : IDisposable
        {
            internal Snapshot(NativeArray<byte> image) => m_Image = image;

            /// <summary>
            /// Whether this snapshot holds a valid captured image.
            /// </summary>
            public readonly bool IsCreated => m_Image.IsCreated;

            /// <summary>
            /// The size of the snapshot image in bytes.
            /// </summary>
            public readonly int Length => m_Image.IsCreated ? m_Image.Length : 0;

            /// <summary>
            /// Release the native memory held by this snapshot.
            /// </summary>
            public void Dispose()
            {
                if (m_Image.IsCreated)
                    m_Image.Dispose();
            }

            internal readonly ReadOnlySpan<byte> AsReadOnlySpan() => m_Image.AsReadOnlySpan();

            #region Internal

            NativeArray<byte> m_Image;

            #endregion
        }

        /// <summary>
        /// Capture the current simulation state of this world into a <see cref="Snapshot"/>.
        /// </summary>
        /// <param name="allocator">The allocator for the snapshot memory. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>A snapshot of the world that must be disposed of after use. The snapshot is not created if the world or allocator is invalid.</returns>
        public readonly Snapshot CreateSnapshot(Allocator allocator = Allocator.Persistent) => new(PhysicsWorld_CreateSnapshot(this, allocator).ToNativeArray<byte>());

        /// <summary>
        /// Restore this world to the state captured in <paramref name="snapshot"/>, in place.
        /// The world keeps the same handles, so any <see cref="PhysicsBody"/>, <see cref="PhysicsShape"/> and <see cref="PhysicsJoint"/> you already hold remain valid.
        /// Applying a snapshot taken from a different world means existing handles for this world may alias objects restored from the snapshot or report invalid.
        /// The snapshot image is fully validated before the world is touched, so a rejected snapshot leaves the world unchanged.
        /// A restore changes and destroys objects without their owner keys.
        /// It is refused when this world is owned, or when any of its bodies, shapes, chains or joints is owned.
        /// The default world is permanently owned by Unity, so a snapshot can be applied to it as long as none of its objects are owned.
        /// </summary>
        /// <remarks>
        /// A world containing objects created by physics components can't be restored over itself, because those objects are owned.
        /// Copy it into a new world instead, with <see cref="PhysicsWorld.Create(Snapshot, PhysicsWorldDefinition)"/> or <see cref="Clone(bool)"/>.
        /// See <see cref="Snapshot"/> for what a restore brings back.
        /// Use <see cref="ApplySnapshot(Snapshot, bool)"/> to destroy the objects that were owned when the snapshot was created.
        /// Validating and applying a snapshot processes the whole image, so this is not intended to be called at high frequency.
        /// </remarks>
        /// <param name="snapshot">A snapshot produced by <see cref="CreateSnapshot"/> on a compatible world.</param>
        /// <returns>
        /// Whether the world was restored.
        /// Returns false if the snapshot or world is invalid, the world or any of its objects is owned, or the image is rejected, in which case the world is unchanged.
        /// </returns>
        public readonly bool ApplySnapshot(Snapshot snapshot) => ApplySnapshot(snapshot, false);

        /// <summary>
        /// Restore this world to the state captured in <paramref name="snapshot"/>, in place, optionally destroying the objects that were owned when the snapshot was created.
        /// With <paramref name="removeOwned"/> set, each owned body is destroyed along with its attached shapes, chains and joints, whether or not they were owned.
        /// An owned shape on a body that was not owned is destroyed and the body is kept.
        /// </summary>
        /// <remarks>
        /// The restore is refused in the same cases as <see cref="ApplySnapshot(Snapshot)"/>, which this matches when <paramref name="removeOwned"/> is false.
        /// See <see cref="Snapshot"/> for what a restore brings back.
        /// Validating and applying a snapshot processes the whole image, so this is not intended to be called at high frequency.
        /// </remarks>
        /// <param name="snapshot">A snapshot produced by <see cref="CreateSnapshot"/> on a compatible world.</param>
        /// <param name="removeOwned">Whether to destroy the objects that were owned when the snapshot was created, instead of keeping them as unowned objects.</param>
        /// <returns>
        /// Whether the world was restored.
        /// Returns false if the snapshot or world is invalid, the world or any of its objects is owned, or the image is rejected, in which case the world is unchanged.
        /// </returns>
        public readonly bool ApplySnapshot(Snapshot snapshot, bool removeOwned)
        {
            if (!snapshot.IsCreated)
                return false;

            return PhysicsWorld_RestoreSnapshot(this, snapshot.AsReadOnlySpan(), removeOwned);
        }

        /// <summary>
        /// Creates a new <see cref="PhysicsWorld"/> from <paramref name="snapshot"/>, using <paramref name="definition"/> for the settings a snapshot does not store.
        /// </summary>
        /// <remarks>
        /// A snapshot restores the full simulation configuration, so these <see cref="PhysicsWorldDefinition"/> properties are taken from <paramref name="snapshot"/> and their values in <paramref name="definition"/> are ignored:
        /// <see cref="PhysicsWorldDefinition.gravity"/>, <see cref="PhysicsWorldDefinition.bounceThreshold"/>, <see cref="PhysicsWorldDefinition.bounceIterations"/>, <see cref="PhysicsWorldDefinition.bouncePropagation"/>, <see cref="PhysicsWorldDefinition.contactHitEventThreshold"/>, <see cref="PhysicsWorldDefinition.contactFrequency"/>, <see cref="PhysicsWorldDefinition.contactDamping"/>, <see cref="PhysicsWorldDefinition.contactSpeed"/>, <see cref="PhysicsWorldDefinition.contactRecycleDistance"/>, <see cref="PhysicsWorldDefinition.maximumLinearSpeed"/>, <see cref="PhysicsWorldDefinition.sleepingAllowed"/>, <see cref="PhysicsWorldDefinition.continuousAllowed"/>, <see cref="PhysicsWorldDefinition.eventGroupingAllowed"/> and <see cref="PhysicsWorldDefinition.capacity"/>.
        /// All other <paramref name="definition"/> properties are applied normally, for example <see cref="PhysicsWorldDefinition.simulationWorkers"/> and <see cref="PhysicsWorldDefinition.simulationSubSteps"/>.
        /// To use a value other than the snapshot's, set the matching property on the returned world after this call.
        /// Nothing in the new world is owned, but each object keeps its owner as information.
        /// No body has a transform object, so the new world never writes to the Transforms the source world drives.
        /// Use <see cref="Create(Snapshot, PhysicsWorldDefinition, bool)"/> to leave out the objects that were owned when the snapshot was created.
        /// Creating and restoring a world processes the whole image, so this is not intended to be called at high frequency.
        /// </remarks>
        /// <param name="snapshot">A snapshot produced by <see cref="CreateSnapshot"/>.</param>
        /// <param name="definition">The world definition supplying the settings the snapshot does not store.</param>
        /// <returns>The created world restored to the snapshot state, or an invalid world if the snapshot was rejected or no world could be created.</returns>
        public static PhysicsWorld Create(Snapshot snapshot, PhysicsWorldDefinition definition) => Create(snapshot, definition, false);

        /// <summary>
        /// Creates a new <see cref="PhysicsWorld"/> from <paramref name="snapshot"/>, optionally leaving out the objects that were owned when the snapshot was created.
        /// With <paramref name="removeOwned"/> set, each owned body is left out along with its attached shapes, chains and joints, whether or not they were owned.
        /// An owned shape on a body that was not owned is left out and the body is kept.
        /// </summary>
        /// <remarks>
        /// Use this to copy a world built by physics components into a separate world without the objects those components own.
        /// The settings come from <paramref name="snapshot"/> and <paramref name="definition"/> in the same way as <see cref="Create(Snapshot, PhysicsWorldDefinition)"/>.
        /// Nothing in the new world is owned, but each object keeps its owner as information.
        /// No body has a transform object, so the new world never writes to the Transforms the source world drives.
        /// Creating and restoring a world processes the whole image, so this is not intended to be called at high frequency.
        /// </remarks>
        /// <param name="snapshot">A snapshot produced by <see cref="CreateSnapshot"/>.</param>
        /// <param name="definition">The world definition supplying the settings the snapshot does not store.</param>
        /// <param name="removeOwned">Whether to leave out the objects that were owned when the snapshot was created, instead of keeping them as unowned objects.</param>
        /// <returns>The created world restored to the snapshot state, or an invalid world if the snapshot was rejected or no world could be created.</returns>
        public static PhysicsWorld Create(Snapshot snapshot, PhysicsWorldDefinition definition, bool removeOwned)
        {
            // Create returns an invalid world when no world slots remain (a finite resource, see allocatedWorldCapacity); skip the restore in that case.
            var world = Create(definition);
            if (!world.isValid)
                return default;

            // A rejected snapshot leaves the fresh world empty rather than restored, so hand back an invalid world instead of a silently empty one.
            if (!world.ApplySnapshot(snapshot, removeOwned))
            {
                world.Destroy();
                return default;
            }

            return world;
        }

        /// <summary>
        /// Creates a new <see cref="PhysicsWorld"/> that is a copy of this world, including all of its <see cref="PhysicsBody"/>, <see cref="PhysicsShape"/> and <see cref="PhysicsJoint"/>.
        /// </summary>
        /// <remarks>
        /// The clone is a separate world, so handles you hold for this world do not resolve against it; enumerate the clone with <see cref="GetBodies"/> and similar.
        /// The clone is not owned and its <see cref="userData"/> is not copied; callback options come across but any callback targets must be set on the clone.
        /// Nothing in the clone is owned, but each object keeps its owner as information.
        /// No body has a transform object, so the clone never writes to the Transforms this world drives.
        /// </remarks>
        /// <returns>The cloned world.</returns>
        public readonly PhysicsWorld Clone() => Clone(false);

        /// <summary>
        /// Creates a new <see cref="PhysicsWorld"/> that is a copy of this world, optionally leaving out the objects that are owned.
        /// With <paramref name="removeOwned"/> set, each owned body is left out along with its attached shapes, chains and joints, whether or not they were owned.
        /// An owned shape on a body that is not owned is left out and the body is kept.
        /// </summary>
        /// <remarks>
        /// Use this to copy a world built by physics components into a separate world without the objects those components own.
        /// The clone is a separate world, so handles you hold for this world do not resolve against it; enumerate the clone with <see cref="GetBodies"/> and similar.
        /// The clone is not owned and its <see cref="userData"/> is not copied; callback options come across but any callback targets must be set on the clone.
        /// Nothing in the clone is owned, but each object keeps its owner as information.
        /// No body has a transform object, so the clone never writes to the Transforms this world drives.
        /// </remarks>
        /// <param name="removeOwned">Whether to leave out the objects that are owned, instead of copying them as unowned objects.</param>
        /// <returns>The cloned world.</returns>
        public readonly PhysicsWorld Clone(bool removeOwned)
        {
            // Persistent rather than Temp: the intermediate image can be large for a big world, and this is not a hot path.
            using var snapshot = CreateSnapshot(Allocator.Persistent);
            return Create(snapshot, definition, removeOwned);
        }

        /// <summary>
        /// Destroy a world, destroying all objects contained within it such as all <see cref="PhysicsBody"/> and attached <see cref="PhysicsShape"/> and <see cref="PhysicsJoint"/>.
        /// If the object is owned with <see cref="PhysicsWorld.SetOwner(UnityEngine.Object)"/> then you must provide the owner key it returned. Failing to do so will return a warning and the world will not be destroyed.
        /// You cannot destroy the <see cref="PhysicsWorld.defaultWorld"/> as it is permanently owned by Unity itself.
        /// </summary>
        /// <param name="ownerKey">Optional owner key returned when using <see cref="PhysicsWorld.SetOwner(UnityEngine.Object)"/>.</param>
        /// <returns>If the world was destroyed or not.</returns>
        public readonly bool Destroy(int ownerKey = 0) => PhysicsWorld_Destroy(this, ownerKey);

        /// <summary>
        /// Get/Set a world definition by accessing all of its current properties.
        /// This is provided as convenience only and should not be used when performance is important as all the properties defined in the definition are accessed sequentially.
        /// You should try to only use the specific properties you need rather than using this feature.
        /// </summary>
        public PhysicsWorldDefinition definition { get => PhysicsWorld_ReadDefinition(this); set => PhysicsWorld_WriteDefinition(this, value, false); }

        /// <summary>
        /// An identity shared by a set of shapes on one body so they are treated as a single object when reporting contact and trigger begin and end events.
        /// Assign a group only to shapes that belong to the same body.
        /// Two objects made of many shapes produce a begin and end event for every pair of shapes that touch.
        /// When each object's shapes share a group, the world marks the first begin event and the last end event between the two groups, so a callback can act on those alone and receive a single begin and end for each pair of objects.
        /// The marking is designed to be cheap, so it only examines the contacts of the two bodies involved, which is why a group cannot span more than one body.
        /// </summary>
        /// <remarks>
        /// Create a group with <see cref="CreateGroup"/> and assign it with <see cref="PhysicsShape.physicsGroup"/>.
        /// Each group is globally unique across all worlds, and a default group has a <see cref="groupIndex"/> of zero, meaning no group.
        /// Grouping has these limitations:
        /// Assigning one group to shapes on more than one body is not supported, and the first and last marking of their events is then unreliable, so several events between the same two groups can each be marked first or last.
        /// Marking only applies between two groups, so an event between a grouped shape and a shape with no group is always marked both first and last.
        /// When <see cref="eventGroupingAllowed"/> is disabled, every event is marked both first and last.
        /// </remarks>
        [StructLayout(LayoutKind.Sequential)]
        public readonly struct PhysicsGroup
        {
            /// <summary>
            /// The group index.
            /// The value is unique per group; a value of zero means no group.
            /// </summary>
            public UInt64 groupIndex => m_GroupIndex;

            /// <undoc/>
            public override string ToString() => $"GroupIndex={m_GroupIndex}";

            #region Internal

            private readonly UInt64 m_GroupIndex;

            #endregion
        }

        /// <summary>
        /// Create a new globally unique group.
        /// Groups are created from a rolling index, so the first group created has a group index of one and a group index of zero always means no group.
        /// Assign the group only to shapes that belong to the same body.
        /// </summary>
        /// <remarks>
        /// See <see cref="PhysicsGroup"/> and <see cref="PhysicsShape.physicsGroup"/>.
        /// </remarks>
        /// <returns>The new group.</returns>
        public static PhysicsGroup CreateGroup() => PhysicsWorld_CreateGroup();

        /// <summary>
        /// Create an owner key.
        /// </summary>
        /// <param name="owner">The object that owns this key. Whilst it is valid to not specify an owner object (NULL), it is recommended as the owner key can use the hash-code of the object to generate a more unique key.</param>
        /// <returns>The new owner key.</returns>
        public static int CreateOwnerKey(UnityEngine.Object owner) => PhysicsWorld_CreateOwnerKey(owner);

        /// <summary>
        /// Set the owner object using the specified owner key.
        /// You can only set the owner once, multiple attempts will produce a warning.
        /// This call does not bind the lifetime of the specified owner object, it is simply a reference.
        /// Whilst it is valid to not specify an owner object (NULL), it is recommended for debugging purposes.
        /// </summary>
        /// <remarks>
        /// The owner also decides whether the worlds are kept when a scene loads in Single mode.
        /// They are kept when their owner is a GameObject, or a component on one, that is in the DontDestroyOnLoad scene or has <see cref="HideFlags.DontSave"/> set.
        /// See <see cref="PhysicsWorld.SceneLoadMode"/>.
        /// </remarks>
        /// <param name="worlds">The worlds to set ownership for.</param>
        /// <param name="owner">The object that owns this key. Whilst it is valid to not specify an owner object (NULL), it is recommended for debugging purposes.</param>
        /// <param name="ownerKey">The owner key to be used. The value must be non-zero. You can use <see cref="PhysicsWorld.CreateOwnerKey(UnityEngine.Object)"/> for this value although any non-zero integer will work.</param>
        public static void SetOwner(ReadOnlySpan<PhysicsWorld> worlds, UnityEngine.Object owner, int ownerKey) => PhysicsWorld_SetOwner(worlds, owner, ownerKey);

        /// <summary>
        /// Set the owner object using the specified owner key.
        /// You can only set the owner once, multiple attempts will produce a warning.
        /// This call does not bind the lifetime of the specified owner object, it is simply a reference.
        /// It is also valid to not specify an owner object (NULL) to simply gain an owner key however it can be useful, if simply for debugging purposes and discovery, to know which object is the owner.
        /// </summary>
        /// <remarks>
        /// The owner also decides whether the world is kept when a scene loads in Single mode.
        /// The world is kept when its owner is a GameObject, or a component on one, that is in the DontDestroyOnLoad scene or has <see cref="HideFlags.DontSave"/> set.
        /// See <see cref="PhysicsWorld.SceneLoadMode"/>.
        /// </remarks>
        /// <param name="owner">The object that owns this key. This can be NULL if not required but is recommended as the key is formed in part by the hash-code of the owner object.</param>
        /// <param name="ownerKey">The owner key to be used. If zero then a new owner key is created. You can use <see cref="PhysicsWorld.CreateOwnerKey(UnityEngine.Object)"/> for this value although any non-zero integer will work.</param>
        public readonly void SetOwner(UnityEngine.Object owner, int ownerKey) => SetOwner(stackalloc PhysicsWorld[1] { this }, owner, ownerKey);

        /// <summary>
        /// Set the owner object using the specified owner key.
        /// You can only set the owner once, multiple attempts will produce a warning.
        /// This call does not bind the lifetime of the specified owner object, it is simply a reference.
        /// It is also valid to not specify an owner object (NULL) to simply gain an owner key however it can be useful, if simply for debugging purposes and discovery, to know which object is the owner.
        /// </summary>
        /// <remarks>
        /// The owner also decides whether the world is kept when a scene loads in Single mode.
        /// The world is kept when its owner is a GameObject, or a component on one, that is in the DontDestroyOnLoad scene or has <see cref="HideFlags.DontSave"/> set.
        /// See <see cref="PhysicsWorld.SceneLoadMode"/>.
        /// </remarks>
        /// <param name="owner">The object that owns this key. This can be NULL if not required but is recommended as the key is formed in part by the hash-code of the owner object.</param>
        /// <returns>The owner key assigned.</returns>
        public readonly int SetOwner(UnityEngine.Object owner)
        {
            var ownerKey = CreateOwnerKey(owner);
            SetOwner(owner, ownerKey);
            return ownerKey;
        }

        /// <summary>
        /// Get the owner object associated with this world as specified using <see cref="PhysicsWorld.SetOwner(UnityEngine.Object)"/>.
        /// </summary>
        /// <returns>The owner object associated with this world or NULL if no owner has been specified.</returns>
        public readonly UnityEngine.Object GetOwner() => PhysicsWorld_GetOwner(this);

        /// <summary>
        /// The owner object associated with this world, or NULL if no owner has been specified.
        /// This is a convenience property that returns the same value as <see cref="GetOwner"/>.
        /// </summary>
        public readonly UnityEngine.Object owner => GetOwner();

        /// <summary>
        /// Get if the world is owned.
        /// See <see cref="PhysicsWorld.SetOwner(UnityEngine.Object)"/>.
        /// </summary>
        public readonly bool isOwned => PhysicsWorld_IsOwned(this);

        /// <summary>
        /// Get/Set <see cref="PhysicsUserData"/> that can be used for any purpose.
        /// This cannot be set on the <see cref="PhysicsWorld.defaultWorld"/> and will always be at the default.
        /// The physics system doesn't use this data, it is entirely for custom use.
        /// </summary>
        public readonly PhysicsUserData userData { get => PhysicsWorld_GetUserData(this); set => PhysicsWorld_SetUserData(this, value); }

        /// <summary>
        /// Get <see cref="PhysicsUserData"/> that can be used for any purpose, typically by the owner only.
        /// </summary>
        public readonly PhysicsUserData ownerUserData { get => PhysicsWorld_GetOwnerUserData(this); }

        /// <summary>
        /// Set <see cref="PhysicsUserData"/> that can be used for any purpose, typically by the owner only.
        /// </summary>
        /// <param name="physicsUserData">The user data to set.</param>
        /// <param name="ownerKey">Optional owner key returned when using <see cref="PhysicsWorld.SetOwner(UnityEngine.Object)"/>.</param>
        public readonly void SetOwnerUserData(PhysicsUserData physicsUserData, int ownerKey = 0) => PhysicsWorld_SetOwnerUserData(this, physicsUserData, ownerKey);

        /// <summary>
        /// Get the name of the world, or "World #N" where N is the <see cref="index"/> when no name has been set.
        /// The <see cref="PhysicsWorld.defaultWorld"/> is always named "Default World".
        /// </summary>
        /// <remarks>
        /// A new string is allocated each call, as with any API returning a string such as <see cref="ToString"/>.
        /// See <see cref="SetName"/>.
        /// </remarks>
        /// <returns>The name of the world.</returns>
        public readonly string GetName()
        {
            var name = PhysicsWorld_GetName(this);
            return string.IsNullOrEmpty(name) ? $"World #{index}" : name;
        }

        /// <summary>
        /// Set the name of the world, truncated to <see cref="PhysicsConstants.MaxWorldNameLength"/> characters.
        /// The name of the <see cref="PhysicsWorld.defaultWorld"/> cannot be set and will always be "Default World".
        /// </summary>
        /// <remarks>
        /// See <see cref="GetName"/>.
        /// </remarks>
        /// <param name="name">The name to set.</param>
        /// <param name="ownerKey">Optional owner key returned when using <see cref="PhysicsWorld.SetOwner(UnityEngine.Object)"/>.</param>
        public readonly void SetName(string name, int ownerKey = 0)
        {
            // Truncate here rather than natively, where the name is encoded as bytes and the limit could not be applied in characters.
            if (name != null && name.Length > PhysicsConstants.MaxWorldNameLength)
            {
                var length = PhysicsConstants.MaxWorldNameLength;

                // Don't split a character that is encoded as a surrogate pair.
                if (char.IsHighSurrogate(name[length - 1]))
                    --length;

                name = name.Substring(0, length);
            }

            PhysicsWorld_SetName(this, name, ownerKey);
        }

        /// <summary>
        /// Reset the world to a canonical state so that it will reproduce identical results each time. The world must be empty for this to be called otherwise a warning is produced.
        /// </summary>
        public readonly void Reset() => PhysicsWorld_Reset(this);

        /// <summary>
        /// Check if the world is valid.
        /// </summary>
        public readonly bool isValid => PhysicsWorld_IsValid(this);

        /// <summary>
        /// Check if the world is empty as defined by having no bodies, shapes or joints.
        /// </summary>
        public readonly bool isEmpty => PhysicsWorld_IsEmpty(this);

        /// <summary>
        /// Check if this is the default <see cref="PhysicsWorld"/>.
        /// The default world is automatically created at start-up.
        /// </summary>
        public readonly bool isDefaultWorld => PhysicsWorld_IsDefaultWorld(this);

        /// <summary>
        /// Get/Set if the world is paused. When paused, any simulation attempted will be ignored whether it be automatic or manual.
        /// </summary>
        public readonly bool paused { get => PhysicsWorld_GetPaused(this); set => PhysicsWorld_SetPaused(this, value); }

        /// <summary>
        /// Controls whether this world ignores the Editor draw override and always draws with its own draw settings.
        /// The Editor draw override lets a user replace the draw settings of every world from the Editor preferences, without changing any world or project setting.
        /// Set this to true for a world whose drawing must never change that way, such as a world that exists only to draw editor tooling.
        /// This is not part of the world definition, so writing a definition to the world leaves it unchanged.
        /// It has no effect in a player, where there is no override.
        /// </summary>
        public readonly bool disableDrawOverride { get => PhysicsWorld_GetDisableDrawOverride(this); set => PhysicsWorld_SetDisableDrawOverride(this, value); }

        /// <summary>
        /// Controls if bodies go to sleep when not moving and not interacting.
        /// Sleeping can provide a significant performance improvement when many Dynamic or Kinematic bodies are in the world.
        /// </summary>
        public readonly bool sleepingAllowed { get => PhysicsWorld_GetSleepingAllowed(this); set => PhysicsWorld_SetSleepingAllowed(this, value); }

        /// <summary>
        /// Controls if continuous collision detection will be used between Dynamic and Static bodies.
        /// Generally you should keep continuous collision enabled to prevent fast moving objects from going through Static objects.
        /// The performance gain from disabling continuous collision is minor.
        /// </summary>
        public readonly bool continuousAllowed { get => PhysicsWorld_GetContinuousAllowed(this); set => PhysicsWorld_SetContinuousAllowed(this, value); }

        /// <summary>
        /// A hash of the whole simulation state, covering every body's pose and velocity and every contact's manifold.
        /// Two worlds that have simulated identically produce the same value, so comparing it across runs or machines is a way to check that a simulation is deterministic.
        /// </summary>
        /// <remarks>
        /// This is recomputed from scratch over the entire world every time it is read, and is never cached, so treat it as a diagnostic rather than something to read every frame.
        /// The value identifies a state, not an object, so it is not stable across engine versions and should not be stored as a persistent identifier.
        /// </remarks>
        public readonly ulong stateHash => PhysicsWorld_GetStateHash(this);

        /// <summary>
        /// Controls if contact and trigger begin/end events for shapes assigned a group are marked as being the first or last event between the two groups involved.
        /// This allows the many events produced between two groups of shapes to be reduced to a single begin and end, such as when treating multiple shapes on one body as a single object.
        /// The marking is only calculated for shapes assigned a group and only when a begin or end event is produced, so the cost of leaving this enabled is minor.
        /// </summary>
        /// <remarks>
        /// Every shape in a group must belong to the same body; see <see cref="PhysicsGroup"/> for the limitations.
        /// See <see cref="PhysicsShape.physicsGroup"/> and <see cref="CreateGroup"/>.
        /// </remarks>
        public readonly bool eventGroupingAllowed { get => PhysicsWorld_GetEventGroupingAllowed(this); set => PhysicsWorld_SetEventGroupingAllowed(this, value); }

        /// <summary>
        /// Controls if contact filter callbacks will be called.
        /// A contact filter callback allows direct control over whether a contact will be created between a pair of shapes.
        /// This applies to both triggers and non-triggers but only with Dynamic bodies.
        /// These are relatively expensive so disabling them can provide a significant performance benefit.
        /// A contact filter callback will call the <see cref="PhysicsShape.callbackTarget"/> for both shapes involved if they implement <see cref="PhysicsCallbacks.IContactFilterCallback"/>.
        /// </summary>
        public readonly bool contactFilterCallbacks { get => PhysicsWorld_GetContactFilterCallbacks(this); set => PhysicsWorld_SetContactFilterCallbacks(this, value); }

        /// <summary>
        /// Controls if pre-contact and pre-continuous callbacks will be called.
        /// This only applies to Dynamic bodies and is ignored for triggers.
        /// These are relatively expensive so disabling them can provide a significant performance benefit.
        /// </summary>
        /// <remarks>
        /// A shape only produces these callbacks if its own <see cref="PhysicsShape.preContactCallbacks"/> is also set.
        /// The deprecated <see cref="PhysicsCallbacks.IPreSolveCallback"/> is also driven by this switch, for targets that only implement it.
        /// </remarks>
        public readonly bool preContactCallbacks { get => PhysicsWorld_GetPreContactCallbacks(this); set => PhysicsWorld_SetPreContactCallbacks(this, value); }

        /// <summary>
        /// Controls if body update callback targets are automatically called.
        /// See <see cref="PhysicsWorld.SendBodyUpdateCallbacks"/>
        /// </summary>
        public readonly bool autoBodyUpdateCallbacks { get => PhysicsWorld_GetAutoBodyUpdateCallbacks(this); set => PhysicsWorld_SetAutoBodyUpdateCallbacks(this, value); }

        /// <summary>
        /// Controls if joint threshold callback targets are automatically called.
        /// See <see cref="PhysicsWorld.SendJointThresholdCallbacks"/>
        /// </summary>
        public readonly bool autoJointThresholdCallbacks { get => PhysicsWorld_GetAutoJointThresholdCallbacks(this); set => PhysicsWorld_SetAutoJointThresholdCallbacks(this, value); }

        /// <summary>
        /// Is warm-starting allowed in the world?
        /// Disabling warming-starting will severely impact stability. This is typically used for testing only!
        /// </summary>
        public readonly bool warmStartingAllowed { get => PhysicsWorld_GetWarmStartingAllowed(this); set => PhysicsWorld_SetWarmStartingAllowed(this, value); }

        /// <summary>
        /// Adjust the bounce threshold, usually in meters per second. It is recommended not to make this value very small because it will prevent bodies from sleeping.
        /// </summary>
        public readonly float bounceThreshold { get => PhysicsWorld_GetBounceThreshold(this); set => PhysicsWorld_SetBounceThreshold(this, value); }

        /// <summary>
        /// The number of bounce passes the world runs each simulation step, after contacts and joints have been solved.
        /// Each pass pushes apart the bodies of every contact that struck with a bounciness above zero, at the speed its bounciness allows, and never adds energy.
        /// More passes let a bounce settle more accurately, which reduces unwanted spinning of bouncing boxes, and each pass adds work for every bouncy contact in the world.
        /// The value must be from the minimum up to the maximum bounce pass count.
        /// </summary>
        /// <remarks>
        /// The bounce pass count range is <see cref="PhysicsConstants.MinBounceIterations"/> to <see cref="PhysicsConstants.MaxBounceIterations"/>.
        /// Setting a value outside that range logs a warning and leaves the current value unchanged.
        /// See <see cref="bouncePropagation"/> and <see cref="PhysicsShape.SurfaceMaterial.bounciness"/>.
        /// </remarks>
        public readonly int bounceIterations { get => PhysicsWorld_GetBounceIterations(this); set => PhysicsWorld_SetBounceIterations(this, value); }

        /// <summary>
        /// Controls whether the bounce passes also solve contacts that have no bounciness.
        /// With this disabled, only contacts with a bounciness above zero take part in the bounce passes.
        /// A bounce then does not carry through neighboring bodies in the same pass, so a stack of boxes on a bouncy surface bounces from the bottom box up rather than together.
        /// With this enabled, every contact takes part, so a bounce carries through groups of touching bodies within the same simulation step.
        /// This visits every contact in the world on every bounce pass, which is significantly more expensive, so only enable it when bodies in contact must bounce together.
        /// Carrying a bounce through a taller group of bodies needs more bounce passes.
        /// </summary>
        /// <remarks>
        /// See <see cref="bounceIterations"/>.
        /// </remarks>
        public readonly bool bouncePropagation { get => PhysicsWorld_GetBouncePropagation(this); set => PhysicsWorld_SetBouncePropagation(this, value); }

        /// <summary>
        /// Controls whether two shapes in this world need both of their contact filters to accept each other before they make contact, or only one.
        /// Global makes the world use the contact filter mode from the project settings, and follow it if that setting changes.
        /// </summary>
        /// <remarks>
        /// Changing the mode makes the world check every existing contact against the new mode.
        /// Contacts the new mode rejects end, and pairs of shapes it now allows start making contact on the next simulation step.
        /// This can be expensive in a world with many shapes, so set the mode before the world has contacts, typically with <see cref="PhysicsWorldDefinition.contactFilterModeOverride"/>, rather than changing it during gameplay.
        /// The project-wide mode is reported by <see cref="contactFilterMode"/>.
        /// See <see cref="PhysicsShape.ContactFilterModeOverride"/>.
        /// </remarks>
        public readonly PhysicsShape.ContactFilterModeOverride contactFilterModeOverride { get => PhysicsWorld_GetContactFilterModeOverride(this); set => PhysicsWorld_SetContactFilterModeOverride(this, value); }

        /// <summary>
        /// Controls how the group index of each shape's contact filter affects whether two shapes in this world make contact.
        /// Global makes the world use the contact filter group mode from the project settings, and follow it if that setting changes.
        /// </summary>
        /// <remarks>
        /// Changing the mode makes the world check every existing contact against the new mode.
        /// Contacts the new mode rejects end, and pairs of shapes it now allows start making contact on the next simulation step.
        /// This can be expensive in a world with many shapes, so set the mode before the world has contacts, typically with <see cref="PhysicsWorldDefinition.contactFilterGroupModeOverride"/>, rather than changing it during gameplay.
        /// The project-wide mode is reported by <see cref="contactFilterGroupMode"/>.
        /// See <see cref="PhysicsShape.ContactFilterGroupModeOverride"/>.
        /// </remarks>
        public readonly PhysicsShape.ContactFilterGroupModeOverride contactFilterGroupModeOverride { get => PhysicsWorld_GetContactFilterGroupModeOverride(this); set => PhysicsWorld_SetContactFilterGroupModeOverride(this, value); }

        /// <summary>
        /// The contact hit event threshold controls the collision speed needed to generate a contact hit event, usually in meters per second.
        /// See <see cref="PhysicsEvents.ContactHitEvent"/>.
        /// </summary>
        public readonly float contactHitEventThreshold { get => PhysicsWorld_GetContactHitEventThreshold(this); set => PhysicsWorld_SetContactHitEventThreshold(this, value); }

        /// <summary>
        /// The contact stiffness, in cycles per second.
        /// </summary>
        public readonly float contactFrequency { get => PhysicsWorld_GetContactFrequency(this); set => PhysicsWorld_SetContactFrequency(this, value); }

        /// <summary>
        /// The contact bounciness with 1 being critical damping (non-dimensional).
        /// </summary>
        public readonly float contactDamping { get => PhysicsWorld_GetContactDamping(this); set => PhysicsWorld_SetContactDamping(this, value); }

        /// <summary>
        /// The contact recycle distance, in meters.
        /// Setting this to zero disables contact point recycling.
        /// Contact recycling reuses contact points across simulation time-steps when the relative movement is small.
        /// This feature improves stability and performance by around 25% (approximately).
        /// Contact points are not recalculated until shapes move more than 5cm (default) relative to each other.
        /// Contact recycling skips some updates such as friction, pre-solve (etc) until the contacts are no longer recycled.
        /// </summary>
        public readonly float contactRecycleDistance { get => PhysicsWorld_GetContactRecycleDistance(this); set => PhysicsWorld_SetContactRecycleDistance(this, value); }

        /// <summary>
        /// The contact speed used to solve overlaps, in meters per second.
        /// </summary>
        public readonly float contactSpeed { get => PhysicsWorld_GetContactSpeed(this); set => PhysicsWorld_SetContactSpeed(this, value); }

        /// <summary>
        /// The fastest any body in the world can move, in meters per second.
        /// Each simulation step, a body moving faster than this is slowed to it, which stops a body covering so much distance in one step that the simulation becomes unstable.
        /// </summary>
        /// <remarks>
        /// A value from zero up to <see cref="PhysicsConstants.MinMaximumLinearSpeed"/> is raised to that minimum.
        /// A negative value logs a warning and leaves the current value unchanged.
        /// </remarks>
        public readonly float maximumLinearSpeed { get => PhysicsWorld_GetMaximumLinearSpeed(this); set => PhysicsWorld_SetMaximumLinearSpeed(this, value); }

        /// <summary>
        /// Get/Set the gravity vector applied to all bodies in the world, usually in m/s^2.
        /// </summary>
        public readonly Vector2 gravity { get => PhysicsWorld_GetGravity(this); set => PhysicsWorld_SetGravity(this, value); }

        /// <summary>
        /// Get/Set the simulation worker count for the world.
        /// A single simulation worker is always used for simulation therefore a worker count of one means single thread simulation only.
        /// The actual quantity of workers used will always be capped to those available on the current device and reading the property will return the number of workers actually being used by the device.
        /// Changing the worker count continuously is not recommend and will impact performance as it requires the task queue be recreated.
        /// See <see cref="PhysicsWorldDefinition.simulationWorkers"/>.
        /// </summary>
        public readonly int simulationWorkers { get => PhysicsWorld_GetSimulationWorkers(this); set => PhysicsWorld_SetSimulationWorkers(this, value); }

        /// <summary>
        /// Get/Set the simulation type which controls when or if the simulation will be automatically simulated.
        /// See <see cref="PhysicsWorld.SimulationType"/>.
        /// </summary>
        public readonly SimulationType simulationType { get => PhysicsWorld_GetSimulationType(this); set => PhysicsWorld_SetSimulationType(this, value); }

        /// <summary>
        /// Get/Set the simulation sub-steps to use during simulation.
        /// See <see cref="PhysicsWorld.Simulate(float)"/>.
        /// </summary>
        public readonly int simulationSubSteps { get => PhysicsWorld_GetSimulationSubSteps(this); set => PhysicsWorld_SetSimulationSubSteps(this, value); }

        /// <summary>
        /// Get the timestamp when the last simulation was run.
        /// </summary>
        public readonly double lastSimulationTimestamp => PhysicsWorld_GetLastSimulationTimestamp(this);

        /// <summary>
        /// Get the delta-time used for the last simulation run.
        /// </summary>
        public readonly float lastSimulationDeltaTime => PhysicsWorld_GetLastSimulationDeltaTime(this);

        /// <summary>
        /// Controls the transform plane that the world uses when writing transforms.
        /// See <see cref="PhysicsWorld.transformWriteMode"/>.
        /// </summary>
        /// <remarks>
        /// Set this property to run 2D physics in 3D space, for example to lay a 2D world flat on the ground.
        /// </remarks>
        /// <example>
        /// <code lang="cs">
        /// <![CDATA[
        /// using Unity.Collections;
        /// using UnityEngine;
        /// using Unity.U2D.Physics;
        ///
        /// public class CreateXZPlane : MonoBehaviour
        /// {
        ///     public PhysicsWorld world;
        ///
        ///     private void Start()
        ///     {
        ///         // Create a world with a transform plane of XZ, which is the floor in 3D space.
        ///         PhysicsWorldDefinition worldProperties = new PhysicsWorldDefinition
        ///         {
        ///             transformPlane = PhysicsWorld.TransformPlane.XZ,
        ///             gravity = Vector2.zero
        ///         };
        ///         world = PhysicsWorld.Create(worldProperties);
        ///
        ///         // Create a square boundary.
        ///         PhysicsBody boundary = world.CreateBody();
        ///         using NativeList<Vector2> extentPoints = new NativeList<Vector2>(Allocator.Temp)
        ///         {
        ///             new(-4f, 4f),
        ///             new(4f, 4f),
        ///             new(4f, -4f),
        ///             new(-4f, -4f)
        ///         };
        ///         ChainGeometry boundaryWalls = new ChainGeometry(extentPoints.AsArray());
        ///         boundary.CreateChain(boundaryWalls, PhysicsChainDefinition.defaultDefinition);
        ///
        ///         // Create a body and set it moving.
        ///         PhysicsBodyDefinition bodyDefinition = new PhysicsBodyDefinition();
        ///         bodyDefinition.type = PhysicsBody.BodyType.Dynamic;
        ///         bodyDefinition.linearVelocity = new Vector2(7.3f, 5.7f);
        ///         bodyDefinition.angularVelocity = 0f;
        ///         PhysicsBody body = world.CreateBody(bodyDefinition);
        ///
        ///         // Add a shape with a bouncy material.
        ///         body.transformObject = transform;
        ///         PhysicsShapeDefinition shapeDefinition = new PhysicsShapeDefinition();
        ///         shapeDefinition.surfaceMaterial = new PhysicsShape.SurfaceMaterial { bounciness = 1f, friction = 0f };
        ///         body.CreateShape(new CircleGeometry { radius = 1f }, shapeDefinition);
        ///     }
        ///
        ///     private void OnDisable()
        ///     {
        ///         world.Destroy();
        ///     }
        /// }
        /// ]]>
        /// </code>
        /// </example>
        public readonly TransformPlane transformPlane { get => PhysicsWorld_GetTransformPlane(this); set => PhysicsWorld_SetTransformPlane(this, value); }

        /// <summary>
        /// Controls the transformation for the <see cref="PhysicsWorld.TransformPlane.Custom"/> to allow transformation writing and reading to/from a custom 2D plane.
        /// See <see cref="PhysicsWorld.TransformPlaneCustom"/>.
        /// </summary>
        public readonly TransformPlaneCustom transformPlaneCustom { get => PhysicsWorld_GetTransformPlaneCustom(this); set => PhysicsWorld_SetTransformPlaneCustom(this, value); }

        /// <summary>
        /// Controls how transform writing is handled.
        /// Only bodies that have their <see cref="PhysicsBody.transformWriteMode"/> active and produce a <see cref="PhysicsEvents.BodyUpdateEvent"/> will write to a transform.
        /// See <see cref="PhysicsWorld.TransformWriteMode"/>.
        /// </summary>
        public readonly TransformWriteMode transformWriteMode { get => PhysicsWorld_GetTransformWriteMode(this); set => PhysicsWorld_SetTransformWriteMode(this, value); }

        /// <summary>
        /// Get/Set the custom <see cref="System.Object"/> that implements the <see cref="PhysicsCallbacks.ITransformWriteCallback"/> to which <see cref="PhysicsEvents.TransformWriteEvent"/> and <see cref="PhysicsEvents.TransformTweenWriteEvent"/> will be sent.
        /// The callback will only occur if <see cref="PhysicsWorld.transformWriteMode"/> is set to <see cref="PhysicsWorld.TransformWriteMode.Custom"/> and there are <see cref="PhysicsWorld.bodyUpdateEvents"/> available.
        /// The object assigned here will be kept alive, not allowing the GC to dispose of it.
        /// To remove the object assigned here, set the callback target to NULL.
        /// </summary>
        public readonly System.Object transformWriteCallbackTarget { get => PhysicsWorld_GetTransformWriteCallbackTarget(this); set => PhysicsWorld_SetTransformWriteCallbackTarget(this, value); }

        /// <summary>
        /// Controls if and how Transform tweens are calculated and/or written.
        /// Transform tweening is where bodies that have their <see cref="PhysicsBody.transformObject"/> set, write to the <see cref="UnityEngine.Transform"/> each frame
        /// depending on the specific body <see cref="PhysicsBody.TransformWriteMode"/> set.
        /// Regardless of this setting, Transform tweening is never used if the <see cref="PhysicsWorld.simulationType"/> is <see cref="PhysicsWorld.SimulationType.Update"/> or <see cref="PhysicsWorld.transformWriteMode"/> is <see cref="PhysicsWorld.TransformWriteMode.Off"/>.
        /// </summary>
        public readonly TransformTweenMode transformTweenMode { get => PhysicsWorld_GetTransformTweenMode(this); set => PhysicsWorld_SetTransformTweenMode(this, value); }

        /// <summary>
        /// Controls if an extra write pass prior to the script fixed-update callback is made for any interpolation tweens to ensure that transforms are synchronized to the final body pose.
        /// Because this is an extra write pass, it has an impact on overall performance so only enable if you require transforms synchronized this way.
        ///
        /// NOTE: This only affects <see cref="PhysicsBody"/> that have their <see cref="PhysicsBody.transformWriteMode"/> set to <see cref="PhysicsBody.TransformWriteMode.Interpolate"/>.
        /// </summary>
        public readonly bool syncInterpolation { get => PhysicsWorld_GetSyncInterpolation(this); set => PhysicsWorld_SetSyncInterpolation(this, value); }

        /// <summary>
        /// Clear all the existing Transform Write Tweens.
        /// See <see cref="PhysicsBody.TransformWriteTween"/> and <see cref="PhysicsBody.TransformWriteMode"/>.
        /// </summary>
        internal readonly void ClearTransformWriteTweens() => PhysicsWorld_ClearTransformWriteTweens(this);

        /// <summary>
        /// Sets all the Transform Write Tweens to be handled per-frame.
        /// See <see cref="PhysicsBody.TransformWriteTween"/> and <see cref="PhysicsBody.TransformWriteMode"/>.
        /// </summary>
        /// <param name="transformWriteTweens">The new transform write tweens to be used.</param>
        internal readonly void SetTransformWriteTweens(ReadOnlySpan<PhysicsBody.TransformWriteTween> transformWriteTweens) => PhysicsWorld_SetTransformWriteTweens(this, transformWriteTweens);

        /// <summary>
        /// Gets all the existing Transform Write Tweens that are handled per-frame.
        /// If the <see cref="PhysicsWorld.transformTweenMode"/> is <see cref="PhysicsWorld.TransformTweenMode.Sequential"/> then the tweens are sorted into ascending transform depth allowing writing to the Transform hierarchy by simply iterating the tweens .
        /// If the <see cref="PhysicsWorld.transformTweenMode"/> is <see cref="PhysicsWorld.TransformTweenMode.Sequential"/> then the tweens are unsorted as a <see cref="UnityEngine.Jobs.TransformAccessArray"/> is used to write them.
        /// See <see cref="PhysicsBody.TransformWriteTween"/> and <see cref="PhysicsBody.TransformWriteMode"/>.
        ///
        /// The returned <see cref="NativeArray{T}"/> aliases the per-frame internal buffer owned by the world; it does not own its memory (so disposing it does nothing).
        /// The contents are only valid until the next simulation step runs, after which the buffer may be reused or destroyed.
        /// If a longer-lived copy is required, copy the contents into a caller-owned <see cref="NativeArray{T}"/>.
        /// </summary>
        /// <returns>A world-owned view of the existing Transform Write Tweens that are handled per-frame.
        /// Contents are invalidated by the next simulation step.</returns>
        public readonly NativeArray<PhysicsBody.TransformWriteTween> GetTransformWriteTweens() => PhysicsWorld_GetTransformWriteTweens(this).ToNativeArray<PhysicsBody.TransformWriteTween>();

        /// <summary>
        /// Simulate the world.
        /// If <paramref name="deltaTime"/> is zero then only contact and trigger events will be updated and no velocity or position integration or constraint updates will occur.
        /// </summary>
        /// <param name="deltaTime">The amount of time to forward simulate the world.</param>
        public readonly void Simulate(float deltaTime) => PhysicsWorld_Simulate(stackalloc PhysicsWorld[1] { this }, deltaTime);

        /// <summary>
        /// Simulate a batch of worlds.
        /// If <paramref name="deltaTime"/> is zero then only contact and trigger events will be updated and no velocity or position integration or constraint updates will occur.
        /// The worlds can be simulated concurrently depending on the setting of <see cref="PhysicsCoreSettings2D.concurrentSimulations"/>.
        /// </summary>
        /// <param name="worlds">The worlds to forward simulate.</param>
        /// <param name="deltaTime">The amount of time to forward simulate the world.</param>
        /// <returns>The number of worlds that were ignored (not simulated because the world was invalid). A single warning is logged when any are ignored. If the delta time is invalid, nothing is simulated and every world is counted as ignored.</returns>
        public static int Simulate(ReadOnlySpan<PhysicsWorld> worlds, float deltaTime) => PhysicsWorld_Simulate(worlds, deltaTime);

        #region Explode

        /// <summary>
        /// Used to define the parameters when using <see cref="PhysicsWorld.Explode(PhysicsWorld.ExplosionDefinition)"/>.
        /// </summary>
        [Serializable]
        [StructLayout(LayoutKind.Sequential)]
        public struct ExplosionDefinition
        {
            /// <summary>
            /// Create a default explode definition.
            /// </summary>
            public static ExplosionDefinition defaultDefinition => PhysicsWorld_GetDefaultExplosionDefinition();

            /// <summary>
            /// Create a default explode definition.
            /// </summary>
            public ExplosionDefinition() { this = PhysicsWorld_GetDefaultExplosionDefinition(); }

            /// <summary>
            /// The categories that will produce hits.
            /// </summary>
            public PhysicsMask hitCategories { readonly get => m_HitCategories; set => m_HitCategories = value; }

            /// <summary>
            /// The center of the explosion in world space.
            /// </summary>
            public Vector2 position { readonly get => m_Position; set => m_Position = value; }

            /// <summary>
            /// The radius of the explosion.
            /// </summary>
            public float radius { readonly get => m_Radius; set => m_Radius = Mathf.Max(0f, value); }

            /// <summary>
            /// The falloff distance beyond the radius. Impulse is reduced to zero at this distance.
            /// </summary>
            public float falloff { readonly get => m_Falloff; set => m_Falloff = Mathf.Max(0f, value); }

            /// <summary>
            /// The maximum magnitude allowed for <see cref="impulsePerLength"/>.
            /// Larger magnitudes have no useful effect because body speeds are capped each simulation step, so values are clamped into this range.
            /// </summary>
            public const float MaxImpulse = 100000f;

            /// <summary>
            /// Impulse per unit length. This applies an impulse according to the shape perimeter that is facing the explosion.
            /// Explosions only apply to circles, capsules, and polygons.
            /// This may be negative for implosions.
            /// The magnitude is clamped to <see cref="MaxImpulse"/>.
            /// </summary>
            public float impulsePerLength { readonly get => m_ImpulsePerLength; set => m_ImpulsePerLength = Mathf.Clamp(value, -MaxImpulse, MaxImpulse); }

            /// <summary>
            /// Whether trigger shapes receive the explosion impulse alongside non-trigger shapes.
            /// A trigger shape reports overlaps rather than producing a physical response, so it is skipped by default and only a non-trigger shape is pushed by the explosion.
            /// Set this to true when a trigger shape should be pushed as well, for instance when the same shape is used both to detect an overlap and to be thrown by a blast.
            /// Defaults to false.
            /// </summary>
            public bool useTriggers { readonly get => m_UseTriggers; set => m_UseTriggers = value; }

            /// <undoc/>
            public override readonly string ToString() => $"position={m_Position}, radius={m_Radius}, impulsePerLength={m_ImpulsePerLength}";

            #region Internal

            [SerializeField] PhysicsMask m_HitCategories;
            [SerializeField] Vector2 m_Position;
            [SerializeField] [Min(0.0f)] float m_Radius;
            [SerializeField] [Min(0.0f)] float m_Falloff;
            [SerializeField] float m_ImpulsePerLength;
            [SerializeField] bool m_UseTriggers;

            #endregion
        }

        /// <summary>
        /// Apply a radial explosion applying impulses away from the position to all bodies found within in the radius.
        /// </summary>
        /// <param name="definition">The explosion definition describing how the explosion should be handled.</param>
        public readonly void Explode(ExplosionDefinition definition) => PhysicsWorld_Explode(this, definition);

        #endregion

        #region PhysicsEvents

        /// <summary>
        /// Get all <see cref="PhysicsBody.userData"/> assigned to each <see cref="PhysicsBody"/> returned with <see cref="PhysicsWorld.bodyUpdateEvents"/>.
        /// The Native Array returned will be of the same length and be ordered the same as the <see cref="PhysicsEvents.BodyUpdateEvent"/> returned with <see cref="PhysicsWorld.bodyUpdateEvents"/>.
        /// Any <see cref="PhysicsBody"/> that are not valid will return a default <see cref="PhysicsUserData"/>.
        /// </summary>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>A Native Array containing all <see cref="PhysicsUserData"/> for each <see cref="PhysicsEvents.BodyUpdateEvent"/> returned with <see cref="PhysicsWorld.bodyUpdateEvents"/>.</returns>
        public NativeArray<PhysicsUserData> GetBodyUpdateUserData(Allocator allocator = Unity.Collections.Allocator.Temp) => PhysicsWorld_GetBodyUpdateUserData(this, false, allocator).ToNativeArray<PhysicsUserData>();

        /// <summary>
        /// Get all <see cref="PhysicsBody.ownerUserData"/> assigned to each <see cref="PhysicsBody"/> returned with <see cref="PhysicsWorld.bodyUpdateEvents"/>.
        /// The Native Array returned will be of the same length and be ordered the same as the <see cref="PhysicsEvents.BodyUpdateEvent"/> returned with <see cref="PhysicsWorld.bodyUpdateEvents"/>.
        /// Any <see cref="PhysicsBody"/> that are not valid will return a default <see cref="PhysicsUserData"/>.
        /// </summary>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>A Native Array containing all <see cref="PhysicsUserData"/> for each <see cref="PhysicsEvents.BodyUpdateEvent"/> returned with <see cref="PhysicsWorld.bodyUpdateEvents"/>.</returns>
        public NativeArray<PhysicsUserData> GetBodyUpdateOwnerUserData(Allocator allocator = Unity.Collections.Allocator.Temp) => PhysicsWorld_GetBodyUpdateUserData(this, true, allocator).ToNativeArray<PhysicsUserData>();

        /// <summary>
        /// Get the body events from the last simulation.
        /// The <see cref="PhysicsBody"/> objects returned should be checked to see if they are valid before accessing as they may have been deleted since this event was produced (see <see cref="PhysicsBody.isValid"/>).
        /// Any change to the world state can invalidate this data so referring to this data afterwards may cause an unavoidable crash!
        /// You must immediately extract what information you need and not directly reference the returned data as it will be cleared immediately after being provided.
        /// See <see cref="PhysicsEvents.BodyUpdateEvent"/>.
        /// </summary>
        public readonly ReadOnlySpan<PhysicsEvents.BodyUpdateEvent> bodyUpdateEvents => PhysicsWorld_GetBodyUpdateEvents(this).ToReadOnlySpan<PhysicsEvents.BodyUpdateEvent>();

        /// <summary>
        /// Get the trigger begin events from the last simulation.
        /// The <see cref="PhysicsShape"/> objects returned should be checked to see if they are valid before accessing as they may have been deleted since this event was produced (see <see cref="PhysicsShape.isValid"/>).
        /// Any change to the world state can invalidate this data so referring to this data afterwards may cause an unavoidable crash!
        /// You must immediately extract what information you need and not directly reference the returned data as it will be cleared immediately after being provided.
        /// See <see cref="PhysicsEvents.TriggerBeginEvent"/>.
        /// </summary>
        public readonly ReadOnlySpan<PhysicsEvents.TriggerBeginEvent> triggerBeginEvents => PhysicsWorld_GetTriggerBeginEvents(this).ToReadOnlySpan<PhysicsEvents.TriggerBeginEvent>();

        /// <summary>
        /// Get the trigger end events from the last simulation.
        /// The <see cref="PhysicsShape"/> objects returned should be checked to see if they are valid before accessing as they may have been deleted since this event was produced (see <see cref="PhysicsShape.isValid"/>).
        /// Any change to the world state can invalidate this data so referring to this data afterwards may cause an unavoidable crash!
        /// You must immediately extract what information you need and not directly reference the returned data as it will be cleared immediately after being provided.
        /// See <see cref="PhysicsEvents.TriggerEndEvent"/>.
        /// </summary>
        public readonly ReadOnlySpan<PhysicsEvents.TriggerEndEvent> triggerEndEvents => PhysicsWorld_GetTriggerEndEvents(this).ToReadOnlySpan<PhysicsEvents.TriggerEndEvent>();

        /// <summary>
        /// Get the contact begin events from the last simulation.
        /// The <see cref="PhysicsShape"/> objects returned should be checked to see if they are valid before accessing as they may have been deleted since this event was produced (see <see cref="PhysicsShape.isValid"/>).
        /// The <see cref="PhysicsShape.Contact"/> objects returned should be checked to see if they are valid before accessing as they may have been deleted since this event was produced.
        /// Any change to the world state can invalidate this data so referring to this data afterwards may cause an unavoidable crash!
        /// You must immediately extract what information you need and not directly reference the returned data as it will be cleared immediately after being provided.
        /// See <see cref="PhysicsEvents.ContactBeginEvent"/>.
        /// </summary>
        public readonly ReadOnlySpan<PhysicsEvents.ContactBeginEvent> contactBeginEvents => PhysicsWorld_GetContactBeginEvents(this).ToReadOnlySpan<PhysicsEvents.ContactBeginEvent>();

        /// <summary>
        /// Get the contact end events from the last simulation.
        /// The <see cref="PhysicsShape"/> objects returned should be checked to see if they are valid before accessing as they may have been deleted since this event was produced (see <see cref="PhysicsShape.isValid"/>).
        /// The <see cref="PhysicsShape.Contact"/> objects returned should be checked to see if they are valid before accessing as they may have been deleted since this event was produced.
        /// Any change to the world state can invalidate this data so referring to this data afterwards may cause an unavoidable crash!
        /// You must immediately extract what information you need and not directly reference the returned data as it will be cleared immediately after being provided.
        /// See <see cref="PhysicsEvents.ContactEndEvent"/>.
        /// </summary>
        public readonly ReadOnlySpan<PhysicsEvents.ContactEndEvent> contactEndEvents => PhysicsWorld_GetContactEndEvents(this).ToReadOnlySpan<PhysicsEvents.ContactEndEvent>();

        /// <summary>
        /// Get the contact hit events from the last simulation.
        /// The <see cref="PhysicsShape"/> objects returned should be checked to see if they are valid before accessing as they may have been deleted since this event was produced (see <see cref="PhysicsShape.isValid"/>).
        /// Any change to the world state can invalidate this data so referring to this data afterwards may cause an unavoidable crash!
        /// You must immediately extract what information you need and not directly reference the returned data as it will be cleared immediately after being provided.
        /// See <see cref="PhysicsEvents.ContactHitEvent"/>.
        /// </summary>
        public readonly ReadOnlySpan<PhysicsEvents.ContactHitEvent> contactHitEvents => PhysicsWorld_GetContactHitEvents(this).ToReadOnlySpan<PhysicsEvents.ContactHitEvent>();

        /// <summary>
        /// Get the joint events from the last simulation.
        /// An event is produced by a Joint which exceeds either its <see cref="PhysicsJoint.forceThreshold"/> or <see cref="PhysicsJoint.torqueThreshold"/>.
        /// The <see cref="PhysicsJoint"/> objects returned should be checked to see if they are valid before accessing as they may have been deleted since this event was produced (see <see cref="PhysicsJoint.isValid"/>).
        /// Any change to the world state can invalidate this data so referring to this data afterwards may cause an unavoidable crash!
        /// You must immediately extract what information you need and not directly reference the returned data as it will be cleared immediately after being provided.
        /// See <see cref="PhysicsEvents.JointThresholdEvent"/>.
        /// </summary>
        public readonly ReadOnlySpan<PhysicsEvents.JointThresholdEvent> jointThresholdEvents => PhysicsWorld_GetJointThresholdEvents(this).ToReadOnlySpan<PhysicsEvents.JointThresholdEvent>();

        #endregion

        #region Target Callbacks

        /// <summary>
        /// Send all callbacks to targets:
        /// 
        ///- <see cref="PhysicsWorld.SendBodyUpdateCallbacks"/>
        ///- <see cref="PhysicsWorld.SendTriggerCallbacks"/>
        ///- <see cref="PhysicsWorld.SendContactCallbacks"/>
        ///- <see cref="PhysicsWorld.SendJointThresholdCallbacks"/>
        /// </summary>
        public readonly void SendAllCallbacks()
        {
            SendBodyUpdateCallbacks();
            SendTriggerCallbacks();
            SendContactCallbacks();
            SendJointThresholdCallbacks();
        }

        /// <summary>
        /// Send all current <see cref="PhysicsWorld.bodyUpdateEvents"/> where the <see cref="PhysicsBody"/> involved are valid (see <see cref="PhysicsBody.isValid"/>) and have a callback target assigned (see <see cref="PhysicsBody.callbackTarget"/>).
        /// Only callback targets that implement <see cref="PhysicsCallbacks.IBodyUpdateCallback"/> will be called.
        /// This will be called automatically if <see cref="PhysicsWorld.autoBodyUpdateCallbacks"/> is true.
        /// This must be called on the main thread.
        /// </summary>
        public readonly void SendBodyUpdateCallbacks() => PhysicsWorld_SendBodyUpdateCallbacks(this);

        /// <summary>
        /// Send all current <see cref="PhysicsWorld.contactBeginEvents"/> and <see cref="PhysicsWorld.contactEndEvents"/> where either of the <see cref="PhysicsShape"/> involved are valid (see <see cref="PhysicsShape.isValid"/>) and have a callback target assigned (see <see cref="PhysicsShape.callbackTarget"/>).
        /// Only callback targets that implement <see cref="PhysicsCallbacks.IContactCallback"/> will be called.
        /// This is called automatically every simulation step.
        /// This must be called on the main thread.
        /// </summary>
        public readonly void SendContactCallbacks() => PhysicsWorld_SendContactCallbacks(this);

        /// <summary>
        /// Send all current <see cref="PhysicsWorld.triggerBeginEvents"/> and <see cref="PhysicsWorld.triggerEndEvents"/> where either of the <see cref="PhysicsShape"/> involved are valid (see <see cref="PhysicsShape.isValid"/>) and have a callback target assigned (see <see cref="PhysicsShape.callbackTarget"/>).
        /// These events will only be created if one of the shape pairs has <see cref="PhysicsShape.triggerEvents"/> set to true.
        /// Only callback targets that implement <see cref="PhysicsCallbacks.ITriggerCallback"/> will be called.
        /// This is called automatically every simulation step.
        /// This must be called on the main thread.
        /// </summary>
        public readonly void SendTriggerCallbacks() => PhysicsWorld_SendTriggerCallbacks(this);

        /// <summary>
        /// Send all current <see cref="PhysicsWorld.jointThresholdEvents"/> where the <see cref="PhysicsJoint"/> involved are valid (see <see cref="PhysicsJoint.isValid"/>) and have a callback target assigned (see <see cref="PhysicsJoint.callbackTarget"/>).
        /// These events will only be created if the joint exceeds its <see cref="PhysicsJoint.forceThreshold"/> or <see cref="PhysicsJoint.torqueThreshold"/>.
        /// Only callback targets that implement <see cref="PhysicsCallbacks.IJointThresholdCallback"/> will be called.
        /// This will be called automatically if <see cref="PhysicsWorld.autoJointThresholdCallbacks"/> is true.
        /// This must be called on the main thread.
        /// </summary>
        public readonly void SendJointThresholdCallbacks() => PhysicsWorld_SendJointThresholdCallbacks(this);

        /// <summary>
        /// Get all current <see cref="PhysicsWorld.bodyUpdateEvents"/> where either of the <see cref="PhysicsBody"/> involved are valid (see <see cref="PhysicsBody.isValid"/>) and have a callback target assigned (see <see cref="PhysicsBody.callbackTarget"/>).
        /// </summary>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The contact callback target results. This must be disposed of after use otherwise leaks will occur. The exception to this is if there are no targets returned.</returns>
        public PhysicsCallbacks.BodyUpdateCallbackTargets GetBodyUpdateCallbackTargets(Allocator allocator = Unity.Collections.Allocator.Temp) => new PhysicsCallbacks.BodyUpdateCallbackTargets(PhysicsWorld_GetBodyUpdateCallbackTargets(this, allocator));

        /// <summary>
        /// Get all current <see cref="PhysicsWorld.triggerBeginEvents"/> and <see cref="PhysicsWorld.triggerEndEvents"/> where either of the <see cref="PhysicsShape"/> involved are valid (see <see cref="PhysicsShape.isValid"/>) and have a callback target assigned (see <see cref="PhysicsShape.callbackTarget"/>).
        /// </summary>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The trigger callback target results. This must be disposed of after use otherwise leaks will occur. The exception to this is if there are no targets returned.</returns>
        public PhysicsCallbacks.TriggerCallbackTargets GetTriggerCallbackTargets(Allocator allocator = Unity.Collections.Allocator.Temp) => new PhysicsCallbacks.TriggerCallbackTargets(PhysicsWorld_GetTriggerCallbackTargets(this, allocator));

        /// <summary>
        /// Get all current <see cref="PhysicsWorld.contactBeginEvents"/> and <see cref="PhysicsWorld.contactEndEvents"/> where either of the <see cref="PhysicsShape"/> involved are valid (see <see cref="PhysicsShape.isValid"/>) and have a callback target assigned (see <see cref="PhysicsShape.callbackTarget"/>).
        /// </summary>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The contact callback target results. This must be disposed of after use otherwise leaks will occur. The exception to this is if there are no targets returned.</returns>
        public PhysicsCallbacks.ContactCallbackTargets GetContactCallbackTargets(Allocator allocator = Unity.Collections.Allocator.Temp) => new PhysicsCallbacks.ContactCallbackTargets(PhysicsWorld_GetContactCallbackTargets(this, allocator));

        /// <summary>
        /// Get all current <see cref="PhysicsWorld.jointThresholdEvents"/> where either of the <see cref="PhysicsJoint"/> involved are valid (see <see cref="PhysicsJoint.isValid"/>) and have a callback target assigned (see <see cref="PhysicsJoint.callbackTarget"/>).
        /// </summary>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The joint callback target results. This must be disposed of after use otherwise leaks will occur. The exception to this is if there are no targets returned.</returns>
        public PhysicsCallbacks.JointThresholdCallbackTargets GetJointThresholdCallbackTargets(Allocator allocator = Unity.Collections.Allocator.Temp) => new PhysicsCallbacks.JointThresholdCallbackTargets(PhysicsWorld_GetJointThresholdCallbackTargets(this, allocator));

#endregion

        #region Queries

        /// <summary>
        /// Tests if the provided AABB potentially overlaps any shapes.
        /// The overlap is between AABB of shapes in the world therefore it may not result in an exact overlap of any shape itself.
        /// See <see cref="PhysicsAABB"/> and <see cref="PhysicsQuery.QueryFilter"/>.
        /// </summary>
        /// <param name="aabb">The AABB used to check overlap. This must be in world-space.</param>
        /// <param name="filter">The filter to control the result returned.</param>
        /// <returns>If the query overlaps anything.</returns>
        public readonly bool TestOverlapAABB(PhysicsAABB aabb, PhysicsQuery.QueryFilter filter) => TestOverlapAABB(stackalloc PhysicsAABB[1] { aabb }, filter);

        /// <summary>
        /// Tests if the provided AABBs potentially overlap any shapes.
        /// The overlap is between AABB of shapes in the world therefore it may not result in an exact overlap of any shape itself.
        /// See <see cref="PhysicsAABB"/> and <see cref="PhysicsQuery.QueryFilter"/>.
        /// </summary>
        /// <param name="aabbs">The AABB used to check overlap. These must be in world-space.</param>
        /// <param name="filter">The filter to control the result returned.</param>
        /// <returns>If the query overlaps anything.</returns>
        public readonly bool TestOverlapAABB(ReadOnlySpan<PhysicsAABB> aabbs, PhysicsQuery.QueryFilter filter) => PhysicsWorld_TestOverlapAABB(this, aabbs, filter);

        /// <summary>
        /// Tests if the provided shape overlaps any shapes.
        /// The selected shape is excluded from any results and must be in this world otherwise a warning will be produced.
        /// </summary>
        /// <param name="shape">The shape used to check overlap.</param>
        /// <param name="filter">The filter to control the result returned.</param>
        /// <returns>If the query overlaps anything.</returns>
        public readonly bool TestOverlapShape(PhysicsShape shape, PhysicsQuery.QueryFilter filter)
        {
            ReadOnlySpan<PhysicsShape.ShapeProxy> span = stackalloc PhysicsShape.ShapeProxy[1] { shape.CreateShapeProxy(true) };
            return PhysicsWorld_TestOverlapShapeProxy(this, span, Vector2.zero, filter, shape);
        }

        /// <summary>
        /// Tests if the provided shape overlaps any shapes.
        /// The selected shape is excluded from any results and must be in this world otherwise a warning will be produced.
        /// </summary>
        /// <param name="shape">The shape used to check overlap.</param>
        /// <param name="origin">The point, in world space, the shape's local geometry is tested at. The shape's body is not moved and its position is not used, so the same shape can be tested anywhere.</param>
        /// <param name="filter">The filter to control the result returned.</param>
        /// <returns>If the query overlaps anything.</returns>
        public readonly bool TestOverlapShape(PhysicsShape shape, Vector2 origin, PhysicsQuery.QueryFilter filter)
        {
            ReadOnlySpan<PhysicsShape.ShapeProxy> span = stackalloc PhysicsShape.ShapeProxy[1] { shape.CreateShapeProxy() };
            return PhysicsWorld_TestOverlapShapeProxy(this, span, origin, filter, shape);
        }

        /// <summary>
        /// Test if the provided shape proxy overlaps any shapes.
        /// </summary>
        /// <param name="shapeProxy">The shape proxy to use. This must be in world-space.</param>
        /// <param name="filter">The filter to control the result returned.</param>
        /// <returns>If the query overlaps anything.</returns>
        public readonly bool TestOverlapShapeProxy(PhysicsShape.ShapeProxy shapeProxy, PhysicsQuery.QueryFilter filter) => TestOverlapShapeProxy(stackalloc PhysicsShape.ShapeProxy[1] { shapeProxy }, filter);

        /// <summary>
        /// Test if the provided shape proxy overlaps any shapes.
        /// </summary>
        /// <param name="shapeProxy">The shape proxy to use. This must be in local-space, relative to <paramref name="origin"/>.</param>
        /// <param name="origin">The point, in world space, that the shape proxy is defined relative to. This lets the proxy be authored in a local frame instead of being translated into world space before the query.</param>
        /// <param name="filter">The filter to control the result returned.</param>
        /// <returns>If the query overlaps anything.</returns>
        public readonly bool TestOverlapShapeProxy(PhysicsShape.ShapeProxy shapeProxy, Vector2 origin, PhysicsQuery.QueryFilter filter) => TestOverlapShapeProxy(stackalloc PhysicsShape.ShapeProxy[1] { shapeProxy }, origin, filter);

        /// <summary>
        /// Test if the provided shape proxies overlaps any shapes.
        /// </summary>
        /// <param name="shapeProxies">The shape proxy to use. This must be in world-space.</param>
        /// <param name="filter">The filter to control the result returned.</param>
        /// <returns>If the query overlaps anything.</returns>
        public readonly bool TestOverlapShapeProxy(ReadOnlySpan<PhysicsShape.ShapeProxy> shapeProxies, PhysicsQuery.QueryFilter filter) => TestOverlapShapeProxy(shapeProxies, Vector2.zero, filter);

        /// <summary>
        /// Test if the provided shape proxies overlaps any shapes.
        /// </summary>
        /// <param name="shapeProxies">The shape proxy to use. These must be in local-space, relative to <paramref name="origin"/>.</param>
        /// <param name="origin">The point, in world space, that the shape proxies are defined relative to. This lets the proxies be authored in a local frame instead of being translated into world space before the query.</param>
        /// <param name="filter">The filter to control the result returned.</param>
        /// <returns>If the query overlaps anything.</returns>
        public readonly bool TestOverlapShapeProxy(ReadOnlySpan<PhysicsShape.ShapeProxy> shapeProxies, Vector2 origin, PhysicsQuery.QueryFilter filter) => PhysicsWorld_TestOverlapShapeProxy(this, shapeProxies, origin, filter, default);

        /// <summary>
        /// Tests if the provided point overlaps any shapes.
        /// See <see cref="PhysicsQuery.QueryFilter"/>.
        /// </summary>
        /// <param name="point">The point used to check overlap. This must be in world-space.</param>
        /// <param name="filter">The filter to control the result returned.</param>
        /// <returns>If the query overlaps anything.</returns>
        public readonly bool TestOverlapPoint(Vector2 point, PhysicsQuery.QueryFilter filter) => TestOverlapPoint(stackalloc Vector2[1] { point }, filter);

        /// <summary>
        /// Tests if the provided point(s) overlap any shapes.
        /// See <see cref="PhysicsQuery.QueryFilter"/>.
        /// </summary>
        /// <param name="points">The points used to check overlap. These must be in world-space.</param>
        /// <param name="filter">The filter to control the result returned.</param>
        /// <returns>If the query overlaps anything.</returns>
        public readonly bool TestOverlapPoint(ReadOnlySpan<Vector2> points, PhysicsQuery.QueryFilter filter) => PhysicsWorld_TestOverlapPoint(this, points, filter);

        /// <summary>
        /// Tests if the provided Circle geometry overlaps any shapes.
        /// A circle with a radius of zero is equivalent to <see cref="PhysicsWorld.TestOverlapPoint(Vector2, PhysicsQuery.QueryFilter)"/>.
        /// See <see cref="CircleGeometry"/> and <see cref="PhysicsQuery.QueryFilter"/>.
        /// </summary>
        /// <param name="geometry">The Circle geometry used to check overlap. This must be in world-space.</param>
        /// <param name="filter">The filter to control the result returned.</param>
        /// <returns>If the query overlaps anything.</returns>
        public readonly bool TestOverlapGeometry(CircleGeometry geometry, PhysicsQuery.QueryFilter filter) => TestOverlapGeometry(stackalloc CircleGeometry[1] { geometry }, filter);

        /// <summary>
        /// Tests if the provided Circle geometry overlaps any shapes.
        /// A circle with a radius of zero is equivalent to <see cref="PhysicsWorld.TestOverlapPoint(Vector2, PhysicsQuery.QueryFilter)"/>.
        /// See <see cref="CircleGeometry"/> and <see cref="PhysicsQuery.QueryFilter"/>.
        /// </summary>
        /// <param name="geometry">The Circle geometry used to check overlap. These must be in world-space.</param>
        /// <param name="filter">The filter to control the result returned.</param>
        /// <returns>If the query overlaps anything.</returns>
        public readonly bool TestOverlapGeometry(ReadOnlySpan<CircleGeometry> geometry, PhysicsQuery.QueryFilter filter) => PhysicsWorld_TestOverlapCircleGeometry(this, geometry, Vector2.zero, filter);

        /// <summary>
        /// Tests if the provided Circle geometry overlaps any shapes.
        /// A circle with a radius of zero is equivalent to <see cref="PhysicsWorld.TestOverlapPoint(Vector2, PhysicsQuery.QueryFilter)"/>.
        /// See <see cref="CircleGeometry"/> and <see cref="PhysicsQuery.QueryFilter"/>.
        /// </summary>
        /// <param name="geometry">The Circle geometry used to check overlap. This must be in local-space, relative to <paramref name="origin"/>.</param>
        /// <param name="origin">The point, in world space, that the geometry is defined relative to. This lets the geometry be authored in a local frame instead of being translated into world space before the query.</param>
        /// <param name="filter">The filter to control the result returned.</param>
        /// <returns>If the query overlaps anything.</returns>
        public readonly bool TestOverlapGeometry(CircleGeometry geometry, Vector2 origin, PhysicsQuery.QueryFilter filter) => TestOverlapGeometry(stackalloc CircleGeometry[1] { geometry }, origin, filter);

        /// <summary>
        /// Tests if the provided Circle geometry overlaps any shapes.
        /// A circle with a radius of zero is equivalent to <see cref="PhysicsWorld.TestOverlapPoint(Vector2, PhysicsQuery.QueryFilter)"/>.
        /// See <see cref="CircleGeometry"/> and <see cref="PhysicsQuery.QueryFilter"/>.
        /// </summary>
        /// <param name="geometry">The Circle geometry used to check overlap. These must be in local-space, relative to <paramref name="origin"/>.</param>
        /// <param name="origin">The point, in world space, that the geometry is defined relative to. This lets the geometry be authored in a local frame instead of being translated into world space before the query.</param>
        /// <param name="filter">The filter to control the result returned.</param>
        /// <returns>If the query overlaps anything.</returns>
        public readonly bool TestOverlapGeometry(ReadOnlySpan<CircleGeometry> geometry, Vector2 origin, PhysicsQuery.QueryFilter filter) => PhysicsWorld_TestOverlapCircleGeometry(this, geometry, origin, filter);

        /// <summary>
        /// Tests if the provided Capsule geometry overlaps any shapes.
        /// See <see cref="CapsuleGeometry"/> and <see cref="PhysicsQuery.QueryFilter"/>.
        /// </summary>
        /// <param name="geometry">The Capsule geometry used to check overlap. This must be in world-space.</param>
        /// <param name="filter">The filter to control the result returned.</param>
        /// <returns>If the query overlaps anything.</returns>
        public readonly bool TestOverlapGeometry(CapsuleGeometry geometry, PhysicsQuery.QueryFilter filter) => TestOverlapGeometry(stackalloc CapsuleGeometry[1] { geometry }, filter);

        /// <summary>
        /// Tests if the provided Capsule geometry overlaps any shapes.
        /// See <see cref="CapsuleGeometry"/> and <see cref="PhysicsQuery.QueryFilter"/>.
        /// </summary>
        /// <param name="geometry">The Capsule geometry used to check overlap. These must be in world-space.</param>
        /// <param name="filter">The filter to control the result returned.</param>
        /// <returns>If the query overlaps anything.</returns>
        public readonly bool TestOverlapGeometry(ReadOnlySpan<CapsuleGeometry> geometry, PhysicsQuery.QueryFilter filter) => PhysicsWorld_TestOverlapCapsuleGeometry(this, geometry, Vector2.zero, filter);

        /// <summary>
        /// Tests if the provided Capsule geometry overlaps any shapes.
        /// See <see cref="CapsuleGeometry"/> and <see cref="PhysicsQuery.QueryFilter"/>.
        /// </summary>
        /// <param name="geometry">The Capsule geometry used to check overlap. This must be in local-space, relative to <paramref name="origin"/>.</param>
        /// <param name="origin">The point, in world space, that the geometry is defined relative to. This lets the geometry be authored in a local frame instead of being translated into world space before the query.</param>
        /// <param name="filter">The filter to control the result returned.</param>
        /// <returns>If the query overlaps anything.</returns>
        public readonly bool TestOverlapGeometry(CapsuleGeometry geometry, Vector2 origin, PhysicsQuery.QueryFilter filter) => TestOverlapGeometry(stackalloc CapsuleGeometry[1] { geometry }, origin, filter);

        /// <summary>
        /// Tests if the provided Capsule geometry overlaps any shapes.
        /// See <see cref="CapsuleGeometry"/> and <see cref="PhysicsQuery.QueryFilter"/>.
        /// </summary>
        /// <param name="geometry">The Capsule geometry used to check overlap. These must be in local-space, relative to <paramref name="origin"/>.</param>
        /// <param name="origin">The point, in world space, that the geometry is defined relative to. This lets the geometry be authored in a local frame instead of being translated into world space before the query.</param>
        /// <param name="filter">The filter to control the result returned.</param>
        /// <returns>If the query overlaps anything.</returns>
        public readonly bool TestOverlapGeometry(ReadOnlySpan<CapsuleGeometry> geometry, Vector2 origin, PhysicsQuery.QueryFilter filter) => PhysicsWorld_TestOverlapCapsuleGeometry(this, geometry, origin, filter);

        /// <summary>
        /// Tests if the provided Polygon geometry overlaps any shapes.
        /// See <see cref="PolygonGeometry"/> and <see cref="PhysicsQuery.QueryFilter"/>.
        /// </summary>
        /// <param name="geometry">The Polygon geometry used to check overlap. This must be in world-space.</param>
        /// <param name="filter">The filter to control the result returned.</param>
        /// <returns>If the query overlaps anything.</returns>
        public readonly bool TestOverlapGeometry(PolygonGeometry geometry, PhysicsQuery.QueryFilter filter) => TestOverlapGeometry(stackalloc PolygonGeometry[1] { geometry }, filter);

        /// <summary>
        /// Tests if the provided Polygon geometry overlaps any shapes.
        /// See <see cref="PolygonGeometry"/> and <see cref="PhysicsQuery.QueryFilter"/>.
        /// </summary>
        /// <param name="geometry">The Polygon geometry used to check overlap. These must be in world-space.</param>
        /// <param name="filter">The filter to control the result returned.</param>
        /// <returns>If the query overlaps anything.</returns>
        public readonly bool TestOverlapGeometry(ReadOnlySpan<PolygonGeometry> geometry, PhysicsQuery.QueryFilter filter) => PhysicsWorld_TestOverlapPolygonGeometry(this, geometry, Vector2.zero, filter);

        /// <summary>
        /// Tests if the provided Polygon geometry overlaps any shapes.
        /// See <see cref="PolygonGeometry"/> and <see cref="PhysicsQuery.QueryFilter"/>.
        /// </summary>
        /// <param name="geometry">The Polygon geometry used to check overlap. This must be in local-space, relative to <paramref name="origin"/>.</param>
        /// <param name="origin">The point, in world space, that the geometry is defined relative to. This lets the geometry be authored in a local frame instead of being translated into world space before the query.</param>
        /// <param name="filter">The filter to control the result returned.</param>
        /// <returns>If the query overlaps anything.</returns>
        public readonly bool TestOverlapGeometry(PolygonGeometry geometry, Vector2 origin, PhysicsQuery.QueryFilter filter) => TestOverlapGeometry(stackalloc PolygonGeometry[1] { geometry }, origin, filter);

        /// <summary>
        /// Tests if the provided Polygon geometry overlaps any shapes.
        /// See <see cref="PolygonGeometry"/> and <see cref="PhysicsQuery.QueryFilter"/>.
        /// </summary>
        /// <param name="geometry">The Polygon geometry used to check overlap. These must be in local-space, relative to <paramref name="origin"/>.</param>
        /// <param name="origin">The point, in world space, that the geometry is defined relative to. This lets the geometry be authored in a local frame instead of being translated into world space before the query.</param>
        /// <param name="filter">The filter to control the result returned.</param>
        /// <returns>If the query overlaps anything.</returns>
        public readonly bool TestOverlapGeometry(ReadOnlySpan<PolygonGeometry> geometry, Vector2 origin, PhysicsQuery.QueryFilter filter) => PhysicsWorld_TestOverlapPolygonGeometry(this, geometry, origin, filter);

        /// <summary>
        /// Tests if the provided Segment geometry overlaps any shapes.
        /// See <see cref="SegmentGeometry"/> and <see cref="PhysicsQuery.QueryFilter"/>.
        /// </summary>
        /// <param name="geometry">The Segment geometry used to check overlap. This must be in world-space.</param>
        /// <param name="filter">The filter to control the result returned.</param>
        /// <returns>If the query overlaps anything.</returns>
        public readonly bool TestOverlapGeometry(SegmentGeometry geometry, PhysicsQuery.QueryFilter filter) => TestOverlapGeometry(stackalloc SegmentGeometry[1] { geometry }, filter);

        /// <summary>
        /// Tests if the provided Segment geometry overlaps any shapes.
        /// See <see cref="SegmentGeometry"/> and <see cref="PhysicsQuery.QueryFilter"/>.
        /// </summary>
        /// <param name="geometry">The Segment geometry used to check overlap. These must be in world-space.</param>
        /// <param name="filter">The filter to control the result returned.</param>
        /// <returns>If the query overlaps anything.</returns>
        public readonly bool TestOverlapGeometry(ReadOnlySpan<SegmentGeometry> geometry, PhysicsQuery.QueryFilter filter) => PhysicsWorld_TestOverlapSegmentGeometry(this, geometry, Vector2.zero, filter);

        /// <summary>
        /// Tests if the provided Segment geometry overlaps any shapes.
        /// See <see cref="SegmentGeometry"/> and <see cref="PhysicsQuery.QueryFilter"/>.
        /// </summary>
        /// <param name="geometry">The Segment geometry used to check overlap. This must be in local-space, relative to <paramref name="origin"/>.</param>
        /// <param name="origin">The point, in world space, that the geometry is defined relative to. This lets the geometry be authored in a local frame instead of being translated into world space before the query.</param>
        /// <param name="filter">The filter to control the result returned.</param>
        /// <returns>If the query overlaps anything.</returns>
        public readonly bool TestOverlapGeometry(SegmentGeometry geometry, Vector2 origin, PhysicsQuery.QueryFilter filter) => TestOverlapGeometry(stackalloc SegmentGeometry[1] { geometry }, origin, filter);

        /// <summary>
        /// Tests if the provided Segment geometry overlaps any shapes.
        /// See <see cref="SegmentGeometry"/> and <see cref="PhysicsQuery.QueryFilter"/>.
        /// </summary>
        /// <param name="geometry">The Segment geometry used to check overlap. These must be in local-space, relative to <paramref name="origin"/>.</param>
        /// <param name="origin">The point, in world space, that the geometry is defined relative to. This lets the geometry be authored in a local frame instead of being translated into world space before the query.</param>
        /// <param name="filter">The filter to control the result returned.</param>
        /// <returns>If the query overlaps anything.</returns>
        public readonly bool TestOverlapGeometry(ReadOnlySpan<SegmentGeometry> geometry, Vector2 origin, PhysicsQuery.QueryFilter filter) => PhysicsWorld_TestOverlapSegmentGeometry(this, geometry, origin, filter);

        /// <summary>
        /// Tests if the provided Chain-Segment geometry overlaps any shapes.
        /// See <see cref="ChainSegmentGeometry"/> and <see cref="PhysicsQuery.QueryFilter"/>.
        /// </summary>
        /// <param name="geometry">The Chain-Segment geometry used to check overlap. This must be in world-space.</param>
        /// <param name="filter">The filter to control the result returned.</param>
        /// <returns>If the query overlaps anything.</returns>
        public readonly bool TestOverlapGeometry(ChainSegmentGeometry geometry, PhysicsQuery.QueryFilter filter) => TestOverlapGeometry(stackalloc ChainSegmentGeometry[1] { geometry }, filter);

        /// <summary>
        /// Tests if the provided Chain-Segment geometry overlaps any shapes.
        /// See <see cref="ChainSegmentGeometry"/> and <see cref="PhysicsQuery.QueryFilter"/>.
        /// </summary>
        /// <param name="geometry">The Chain-Segment geometry used to check overlap. These must be in world-space.</param>
        /// <param name="filter">The filter to control the result returned.</param>
        /// <returns>If the query overlaps anything.</returns>
        public readonly bool TestOverlapGeometry(ReadOnlySpan<ChainSegmentGeometry> geometry, PhysicsQuery.QueryFilter filter) => PhysicsWorld_TestOverlapChainSegmentGeometry(this, geometry, Vector2.zero, filter);

        /// <summary>
        /// Tests if the provided Chain-Segment geometry overlaps any shapes.
        /// See <see cref="ChainSegmentGeometry"/> and <see cref="PhysicsQuery.QueryFilter"/>.
        /// </summary>
        /// <param name="geometry">The Chain-Segment geometry used to check overlap. This must be in local-space, relative to <paramref name="origin"/>.</param>
        /// <param name="origin">The point, in world space, that the geometry is defined relative to. This lets the geometry be authored in a local frame instead of being translated into world space before the query.</param>
        /// <param name="filter">The filter to control the result returned.</param>
        /// <returns>If the query overlaps anything.</returns>
        public readonly bool TestOverlapGeometry(ChainSegmentGeometry geometry, Vector2 origin, PhysicsQuery.QueryFilter filter) => TestOverlapGeometry(stackalloc ChainSegmentGeometry[1] { geometry }, origin, filter);

        /// <summary>
        /// Tests if the provided Chain-Segment geometry overlaps any shapes.
        /// See <see cref="ChainSegmentGeometry"/> and <see cref="PhysicsQuery.QueryFilter"/>.
        /// </summary>
        /// <param name="geometry">The Chain-Segment geometry used to check overlap. These must be in local-space, relative to <paramref name="origin"/>.</param>
        /// <param name="origin">The point, in world space, that the geometry is defined relative to. This lets the geometry be authored in a local frame instead of being translated into world space before the query.</param>
        /// <param name="filter">The filter to control the result returned.</param>
        /// <returns>If the query overlaps anything.</returns>
        public readonly bool TestOverlapGeometry(ReadOnlySpan<ChainSegmentGeometry> geometry, Vector2 origin, PhysicsQuery.QueryFilter filter) => PhysicsWorld_TestOverlapChainSegmentGeometry(this, geometry, origin, filter);

        /// <summary>
        /// Returns all shapes that potentially overlap the provided AABB.
        /// The overlap is between AABB of shapes in the world therefore it may not result in an exact overlap of the shape itself.
        /// See <see cref="PhysicsAABB"/>, <see cref="PhysicsQuery.QueryFilter"/>, <see cref="PhysicsQuery.WorldOverlapResult"/> and <see cref="Unity.Collections.Allocator"/>.
        /// </summary>
        /// <param name="aabb">The AABB used to check overlap. This must be in world-space.</param>
        /// <param name="filter">The filter to control what results are returned.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The query overlap results. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public readonly NativeArray<PhysicsQuery.WorldOverlapResult> OverlapAABB(PhysicsAABB aabb, PhysicsQuery.QueryFilter filter, Allocator allocator = Unity.Collections.Allocator.Temp) => OverlapAABB(stackalloc PhysicsAABB[1] { aabb }, filter, allocator);

        /// <summary>
        /// Returns all shapes that potentially overlap the provided AABBs.
        /// The overlap is between AABB of shapes in the world therefore it may not result in an exact overlap of the shape itself.
        /// See <see cref="PhysicsAABB"/>, <see cref="PhysicsQuery.QueryFilter"/>, <see cref="PhysicsQuery.WorldOverlapResult"/> and <see cref="Unity.Collections.Allocator"/>.
        /// </summary>
        /// <param name="aabbs">The AABBs used to check overlap. These must be in world-space.</param>
        /// <param name="filter">The filter to control what results are returned.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The query overlap results. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public readonly NativeArray<PhysicsQuery.WorldOverlapResult> OverlapAABB(ReadOnlySpan<PhysicsAABB> aabbs, PhysicsQuery.QueryFilter filter, Allocator allocator = Unity.Collections.Allocator.Temp) => PhysicsWorld_OverlapAABB(this, aabbs, filter, allocator).ToNativeArray<PhysicsQuery.WorldOverlapResult>();

        /// <summary>
        /// Apply buoyancy, flow and damping forces to every dynamic body shape that overlaps <paramref name="aabb"/> in this world.
        /// The same <see cref="PhysicsBody.BuoyancyInput"/> is applied to all overlapping shapes. Shapes whose body is not <see cref="PhysicsBody.BodyType.Dynamic"/> are silently skipped.
        /// Forces and torques are continuous (not impulses), so this is expected to be called every simulation step.
        /// </summary>
        /// <param name="aabb">The world-space axis-aligned box describing the fluid volume. Only shapes whose broadphase AABB overlaps this box are processed.</param>
        /// <param name="input">The fluid and force configuration. See <see cref="PhysicsBody.BuoyancyInput"/>.</param>
        /// <param name="deltaTime">The simulation step duration in seconds. Used to clamp damping so it cannot overshoot in a single step.</param>
        public readonly void ApplyBuoyancy(PhysicsAABB aabb, PhysicsBody.BuoyancyInput input, float deltaTime) => PhysicsBody.ApplyBuoyancy(this, aabb, input, deltaTime);

        /// <summary>
        /// Apply wind forces to every dynamic body shape that overlaps <paramref name="aabb"/> in this world.
        /// The same <see cref="PhysicsBody.WindInput"/> is applied to all overlapping shapes; shapes whose body is not <see cref="PhysicsBody.BodyType.Dynamic"/> are silently skipped.
        /// Forces are continuous (not impulses), so this is expected to be called every simulation step.
        /// </summary>
        /// <param name="aabb">The world-space axis-aligned box describing the wind volume. Only shapes whose broadphase AABB overlaps this box are processed.</param>
        /// <param name="input">The wind configuration. See <see cref="PhysicsBody.WindInput"/>.</param>
        public readonly void ApplyWind(PhysicsAABB aabb, PhysicsBody.WindInput input) => PhysicsBody.ApplyWind(this, aabb, input);

        /// <summary>
        /// Returns all shapes that overlap the provided shape.
        /// The selected shape is excluded from any results and must be in this world otherwise a warning will be produced.
        /// </summary>
        /// <param name="shape">The shape used to check overlap.</param>
        /// <param name="filter">The filter to control what results are returned.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The query overlap results. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public readonly NativeArray<PhysicsQuery.WorldOverlapResult> OverlapShape(PhysicsShape shape, PhysicsQuery.QueryFilter filter, Allocator allocator = Unity.Collections.Allocator.Temp)
        {
            ReadOnlySpan<PhysicsShape.ShapeProxy> span = stackalloc PhysicsShape.ShapeProxy[1] { shape.CreateShapeProxy(true) };
            return PhysicsWorld_OverlapShapeProxy(this, span, Vector2.zero, filter, shape, allocator).ToNativeArray<PhysicsQuery.WorldOverlapResult>();
        }

        /// <summary>
        /// Returns all shapes that overlap the provided shape.
        /// The selected shape is excluded from any results and must be in this world otherwise a warning will be produced.
        /// </summary>
        /// <param name="shape">The shape used to check overlap.</param>
        /// <param name="origin">The point, in world space, the shape's local geometry is tested at. The shape's body is not moved and its position is not used, so the same shape can be tested anywhere.</param>
        /// <param name="filter">The filter to control what results are returned.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The query overlap results. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public readonly NativeArray<PhysicsQuery.WorldOverlapResult> OverlapShape(PhysicsShape shape, Vector2 origin, PhysicsQuery.QueryFilter filter, Allocator allocator = Unity.Collections.Allocator.Temp)
        {
            ReadOnlySpan<PhysicsShape.ShapeProxy> span = stackalloc PhysicsShape.ShapeProxy[1] { shape.CreateShapeProxy() };
            return PhysicsWorld_OverlapShapeProxy(this, span, origin, filter, shape, allocator).ToNativeArray<PhysicsQuery.WorldOverlapResult>();
        }

        /// <summary>
        /// Returns all shapes that overlap the shape proxy.
        /// See <see cref="PhysicsQuery.QueryFilter"/>. <see cref="PhysicsQuery.WorldOverlapResult"/> and <see cref="Unity.Collections.Allocator"/>.
        /// </summary>
        /// <param name="shapeProxy">The shape proxy to use. This must be in world-space.</param>
        /// <param name="filter">The filter to control what results are returned.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The query overlap results. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public readonly NativeArray<PhysicsQuery.WorldOverlapResult> OverlapShapeProxy(PhysicsShape.ShapeProxy shapeProxy, PhysicsQuery.QueryFilter filter, Allocator allocator = Unity.Collections.Allocator.Temp) => OverlapShapeProxy(stackalloc PhysicsShape.ShapeProxy[1] { shapeProxy }, filter, allocator);

        /// <summary>
        /// Returns all shapes that overlap the shape proxy.
        /// See <see cref="PhysicsQuery.QueryFilter"/>. <see cref="PhysicsQuery.WorldOverlapResult"/> and <see cref="Unity.Collections.Allocator"/>.
        /// </summary>
        /// <param name="shapeProxy">The shape proxy to use. This must be in local-space, relative to <paramref name="origin"/>.</param>
        /// <param name="origin">The point, in world space, that the shape proxy is defined relative to. This lets the proxy be authored in a local frame instead of being translated into world space before the query.</param>
        /// <param name="filter">The filter to control what results are returned.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The query overlap results. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public readonly NativeArray<PhysicsQuery.WorldOverlapResult> OverlapShapeProxy(PhysicsShape.ShapeProxy shapeProxy, Vector2 origin, PhysicsQuery.QueryFilter filter, Allocator allocator = Unity.Collections.Allocator.Temp) => OverlapShapeProxy(stackalloc PhysicsShape.ShapeProxy[1] { shapeProxy }, origin, filter, allocator);

        /// <summary>
        /// Returns all shapes that overlap the shape proxies.
        /// See <see cref="PhysicsQuery.QueryFilter"/>. <see cref="PhysicsQuery.WorldOverlapResult"/> and <see cref="Unity.Collections.Allocator"/>.
        /// </summary>
        /// <param name="shapeProxies">The shape proxies to use. These must be in world-space.</param>
        /// <param name="filter">The filter to control what results are returned.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The query overlap results. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public readonly NativeArray<PhysicsQuery.WorldOverlapResult> OverlapShapeProxy(ReadOnlySpan<PhysicsShape.ShapeProxy> shapeProxies, PhysicsQuery.QueryFilter filter, Allocator allocator = Unity.Collections.Allocator.Temp) => OverlapShapeProxy(shapeProxies, Vector2.zero, filter, allocator);

        /// <summary>
        /// Returns all shapes that overlap the shape proxies.
        /// See <see cref="PhysicsQuery.QueryFilter"/>. <see cref="PhysicsQuery.WorldOverlapResult"/> and <see cref="Unity.Collections.Allocator"/>.
        /// </summary>
        /// <param name="shapeProxies">The shape proxies to use. These must be in local-space, relative to <paramref name="origin"/>.</param>
        /// <param name="origin">The point, in world space, that the shape proxies are defined relative to. This lets the proxies be authored in a local frame instead of being translated into world space before the query.</param>
        /// <param name="filter">The filter to control what results are returned.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The query overlap results. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public readonly NativeArray<PhysicsQuery.WorldOverlapResult> OverlapShapeProxy(ReadOnlySpan<PhysicsShape.ShapeProxy> shapeProxies, Vector2 origin, PhysicsQuery.QueryFilter filter, Allocator allocator = Unity.Collections.Allocator.Temp) => PhysicsWorld_OverlapShapeProxy(this, shapeProxies, origin, filter, default, allocator).ToNativeArray<PhysicsQuery.WorldOverlapResult>();

        /// <summary>
        /// Returns all shapes that overlap the provided point.
        /// This first converts the shape to a <see cref="PhysicsShape.ShapeProxy"/> and uses <see cref="PhysicsWorld.TestOverlapShapeProxy(PhysicsShape.ShapeProxy, PhysicsQuery.QueryFilter)"/>.
        /// See <see cref="PhysicsQuery.QueryFilter"/>, <see cref="PhysicsQuery.WorldOverlapResult"/> and <see cref="Unity.Collections.Allocator"/>.
        /// </summary>
        /// <param name="point">The point used to check overlap. This must be in world-space.</param>
        /// <param name="filter">The filter to control what results are returned.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The query overlap results. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public readonly NativeArray<PhysicsQuery.WorldOverlapResult> OverlapPoint(Vector2 point, PhysicsQuery.QueryFilter filter, Allocator allocator = Unity.Collections.Allocator.Temp) => OverlapPoint(stackalloc Vector2[1] { point }, filter, allocator);

        /// <summary>
        /// Returns all shapes that overlap the provided point(s).
        /// This first converts the shape to a <see cref="PhysicsShape.ShapeProxy"/> and uses <see cref="PhysicsWorld.TestOverlapShapeProxy(PhysicsShape.ShapeProxy, PhysicsQuery.QueryFilter)"/>.
        /// See <see cref="PhysicsQuery.QueryFilter"/>, <see cref="PhysicsQuery.WorldOverlapResult"/> and <see cref="Unity.Collections.Allocator"/>.
        /// </summary>
        /// <param name="points">The points used to check overlap. These must be in world-space.</param>
        /// <param name="filter">The filter to control what results are returned.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The query overlap results. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public readonly NativeArray<PhysicsQuery.WorldOverlapResult> OverlapPoint(ReadOnlySpan<Vector2> points, PhysicsQuery.QueryFilter filter, Allocator allocator = Unity.Collections.Allocator.Temp) => PhysicsWorld_OverlapPoint(this, points, filter, allocator).ToNativeArray<PhysicsQuery.WorldOverlapResult>();

        /// <summary>
        /// Returns all shapes that overlap the provided Circle geometry.
        /// A circle with a radius of zero is equivalent to <see cref="PhysicsWorld.OverlapPoint(Vector2, PhysicsQuery.QueryFilter, Allocator)"/>.
        /// See <see cref="CircleGeometry"/>, <see cref="PhysicsQuery.QueryFilter"/>, <see cref="PhysicsQuery.WorldOverlapResult"/> and <see cref="Unity.Collections.Allocator"/>
        /// </summary>
        /// <param name="geometry">The Circle geometry used to check overlap. This must be in world-space.</param>
        /// <param name="filter">The filter to control what results are returned.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The query overlap results. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public readonly NativeArray<PhysicsQuery.WorldOverlapResult> OverlapGeometry(CircleGeometry geometry, PhysicsQuery.QueryFilter filter, Allocator allocator = Unity.Collections.Allocator.Temp) => OverlapGeometry(stackalloc CircleGeometry[1] { geometry }, filter, allocator);

        /// <summary>
        /// Returns all shapes that overlap the provided Circle geometry.
        /// A circle with a radius of zero is equivalent to <see cref="PhysicsWorld.OverlapPoint(Vector2, PhysicsQuery.QueryFilter, Allocator)"/>.
        /// See <see cref="CircleGeometry"/>, <see cref="PhysicsQuery.QueryFilter"/>, <see cref="PhysicsQuery.WorldOverlapResult"/> and <see cref="Unity.Collections.Allocator"/>
        /// </summary>
        /// <param name="geometry">The Circle geometry used to check overlap. These must be in world-space.</param>
        /// <param name="filter">The filter to control what results are returned.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The query overlap results. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public readonly NativeArray<PhysicsQuery.WorldOverlapResult> OverlapGeometry(ReadOnlySpan<CircleGeometry> geometry, PhysicsQuery.QueryFilter filter, Allocator allocator = Unity.Collections.Allocator.Temp) => PhysicsWorld_OverlapCircleGeometry(this, geometry, Vector2.zero, filter, allocator).ToNativeArray<PhysicsQuery.WorldOverlapResult>();

        /// <summary>
        /// Returns all shapes that overlap the provided Circle geometry.
        /// See <see cref="CircleGeometry"/>, <see cref="PhysicsQuery.QueryFilter"/>, <see cref="PhysicsQuery.WorldOverlapResult"/> and <see cref="Unity.Collections.Allocator"/>.
        /// </summary>
        /// <param name="geometry">The Circle geometry used to check overlap. This must be in local-space, relative to <paramref name="origin"/>.</param>
        /// <param name="origin">The point, in world space, that the geometry is defined relative to. This lets the geometry be authored in a local frame instead of being translated into world space before the query.</param>
        /// <param name="filter">The filter to control what results are returned.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The query overlap results. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public readonly NativeArray<PhysicsQuery.WorldOverlapResult> OverlapGeometry(CircleGeometry geometry, Vector2 origin, PhysicsQuery.QueryFilter filter, Allocator allocator = Unity.Collections.Allocator.Temp) => OverlapGeometry(stackalloc CircleGeometry[1] { geometry }, origin, filter, allocator);

        /// <summary>
        /// Returns all shapes that overlap the provided Circle geometry.
        /// See <see cref="CircleGeometry"/>, <see cref="PhysicsQuery.QueryFilter"/>, <see cref="PhysicsQuery.WorldOverlapResult"/> and <see cref="Unity.Collections.Allocator"/>.
        /// </summary>
        /// <param name="geometry">The Circle geometry used to check overlap. These must be in local-space, relative to <paramref name="origin"/>.</param>
        /// <param name="origin">The point, in world space, that the geometry is defined relative to. This lets the geometry be authored in a local frame instead of being translated into world space before the query.</param>
        /// <param name="filter">The filter to control what results are returned.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The query overlap results. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public readonly NativeArray<PhysicsQuery.WorldOverlapResult> OverlapGeometry(ReadOnlySpan<CircleGeometry> geometry, Vector2 origin, PhysicsQuery.QueryFilter filter, Allocator allocator = Unity.Collections.Allocator.Temp) => PhysicsWorld_OverlapCircleGeometry(this, geometry, origin, filter, allocator).ToNativeArray<PhysicsQuery.WorldOverlapResult>();

        /// <summary>
        /// Returns all shapes that overlap the provided Capsule geometry.
        /// See <see cref="CapsuleGeometry"/>, <see cref="PhysicsQuery.QueryFilter"/>, <see cref="PhysicsQuery.WorldOverlapResult"/> and  <see cref="Unity.Collections.Allocator"/>.
        /// </summary>
        /// <param name="geometry">The Capsule geometry used to check overlap. This must be in world-space.</param>
        /// <param name="filter">The filter to control what results are returned.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The query overlap results. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public readonly NativeArray<PhysicsQuery.WorldOverlapResult> OverlapGeometry(CapsuleGeometry geometry, PhysicsQuery.QueryFilter filter, Allocator allocator = Unity.Collections.Allocator.Temp) => OverlapGeometry(stackalloc CapsuleGeometry[1] { geometry }, filter, allocator);

        /// <summary>
        /// Returns all shapes that overlap the provided Capsule geometry.
        /// See <see cref="CapsuleGeometry"/>, <see cref="PhysicsQuery.QueryFilter"/>, <see cref="PhysicsQuery.WorldOverlapResult"/> and  <see cref="Unity.Collections.Allocator"/>.
        /// </summary>
        /// <param name="geometry">The Capsule geometry used to check overlap. These must be in world-space.</param>
        /// <param name="filter">The filter to control what results are returned.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The query overlap results. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public readonly NativeArray<PhysicsQuery.WorldOverlapResult> OverlapGeometry(ReadOnlySpan<CapsuleGeometry> geometry, PhysicsQuery.QueryFilter filter, Allocator allocator = Unity.Collections.Allocator.Temp) => PhysicsWorld_OverlapCapsuleGeometry(this, geometry, Vector2.zero, filter, allocator).ToNativeArray<PhysicsQuery.WorldOverlapResult>();

        /// <summary>
        /// Returns all shapes that overlap the provided Capsule geometry.
        /// See <see cref="CapsuleGeometry"/>, <see cref="PhysicsQuery.QueryFilter"/>, <see cref="PhysicsQuery.WorldOverlapResult"/> and <see cref="Unity.Collections.Allocator"/>.
        /// </summary>
        /// <param name="geometry">The Capsule geometry used to check overlap. This must be in local-space, relative to <paramref name="origin"/>.</param>
        /// <param name="origin">The point, in world space, that the geometry is defined relative to. This lets the geometry be authored in a local frame instead of being translated into world space before the query.</param>
        /// <param name="filter">The filter to control what results are returned.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The query overlap results. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public readonly NativeArray<PhysicsQuery.WorldOverlapResult> OverlapGeometry(CapsuleGeometry geometry, Vector2 origin, PhysicsQuery.QueryFilter filter, Allocator allocator = Unity.Collections.Allocator.Temp) => OverlapGeometry(stackalloc CapsuleGeometry[1] { geometry }, origin, filter, allocator);

        /// <summary>
        /// Returns all shapes that overlap the provided Capsule geometry.
        /// See <see cref="CapsuleGeometry"/>, <see cref="PhysicsQuery.QueryFilter"/>, <see cref="PhysicsQuery.WorldOverlapResult"/> and <see cref="Unity.Collections.Allocator"/>.
        /// </summary>
        /// <param name="geometry">The Capsule geometry used to check overlap. These must be in local-space, relative to <paramref name="origin"/>.</param>
        /// <param name="origin">The point, in world space, that the geometry is defined relative to. This lets the geometry be authored in a local frame instead of being translated into world space before the query.</param>
        /// <param name="filter">The filter to control what results are returned.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The query overlap results. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public readonly NativeArray<PhysicsQuery.WorldOverlapResult> OverlapGeometry(ReadOnlySpan<CapsuleGeometry> geometry, Vector2 origin, PhysicsQuery.QueryFilter filter, Allocator allocator = Unity.Collections.Allocator.Temp) => PhysicsWorld_OverlapCapsuleGeometry(this, geometry, origin, filter, allocator).ToNativeArray<PhysicsQuery.WorldOverlapResult>();

        /// <summary>
        /// Returns all shapes that overlap the provided Polygon geometry.
        /// See <see cref="PolygonGeometry"/>, <see cref="PhysicsQuery.QueryFilter"/>, <see cref="PhysicsQuery.WorldOverlapResult"/> and <see cref="Unity.Collections.Allocator"/>.
        /// </summary>
        /// <param name="geometry">The Polygon geometry used to check overlap. This must be in world-space.</param>
        /// <param name="filter">The filter to control what results are returned.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The query overlap results. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public readonly NativeArray<PhysicsQuery.WorldOverlapResult> OverlapGeometry(PolygonGeometry geometry, PhysicsQuery.QueryFilter filter, Allocator allocator = Unity.Collections.Allocator.Temp) => OverlapGeometry(stackalloc PolygonGeometry[1] { geometry }, filter, allocator);

        /// <summary>
        /// Returns all shapes that overlap the provided Polygon geometry.
        /// See <see cref="PolygonGeometry"/>, <see cref="PhysicsQuery.QueryFilter"/>, <see cref="PhysicsQuery.WorldOverlapResult"/> and <see cref="Unity.Collections.Allocator"/>.
        /// </summary>
        /// <param name="geometry">The Polygon geometry used to check overlap. These must be in world-space.</param>
        /// <param name="filter">The filter to control what results are returned.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The query overlap results. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public readonly NativeArray<PhysicsQuery.WorldOverlapResult> OverlapGeometry(ReadOnlySpan<PolygonGeometry> geometry, PhysicsQuery.QueryFilter filter, Allocator allocator = Unity.Collections.Allocator.Temp) => PhysicsWorld_OverlapPolygonGeometry(this, geometry, Vector2.zero, filter, allocator).ToNativeArray<PhysicsQuery.WorldOverlapResult>();

        /// <summary>
        /// Returns all shapes that overlap the provided Polygon geometry.
        /// See <see cref="PolygonGeometry"/>, <see cref="PhysicsQuery.QueryFilter"/>, <see cref="PhysicsQuery.WorldOverlapResult"/> and <see cref="Unity.Collections.Allocator"/>.
        /// </summary>
        /// <param name="geometry">The Polygon geometry used to check overlap. This must be in local-space, relative to <paramref name="origin"/>.</param>
        /// <param name="origin">The point, in world space, that the geometry is defined relative to. This lets the geometry be authored in a local frame instead of being translated into world space before the query.</param>
        /// <param name="filter">The filter to control what results are returned.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The query overlap results. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public readonly NativeArray<PhysicsQuery.WorldOverlapResult> OverlapGeometry(PolygonGeometry geometry, Vector2 origin, PhysicsQuery.QueryFilter filter, Allocator allocator = Unity.Collections.Allocator.Temp) => OverlapGeometry(stackalloc PolygonGeometry[1] { geometry }, origin, filter, allocator);

        /// <summary>
        /// Returns all shapes that overlap the provided Polygon geometry.
        /// See <see cref="PolygonGeometry"/>, <see cref="PhysicsQuery.QueryFilter"/>, <see cref="PhysicsQuery.WorldOverlapResult"/> and <see cref="Unity.Collections.Allocator"/>.
        /// </summary>
        /// <param name="geometry">The Polygon geometry used to check overlap. These must be in local-space, relative to <paramref name="origin"/>.</param>
        /// <param name="origin">The point, in world space, that the geometry is defined relative to. This lets the geometry be authored in a local frame instead of being translated into world space before the query.</param>
        /// <param name="filter">The filter to control what results are returned.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The query overlap results. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public readonly NativeArray<PhysicsQuery.WorldOverlapResult> OverlapGeometry(ReadOnlySpan<PolygonGeometry> geometry, Vector2 origin, PhysicsQuery.QueryFilter filter, Allocator allocator = Unity.Collections.Allocator.Temp) => PhysicsWorld_OverlapPolygonGeometry(this, geometry, origin, filter, allocator).ToNativeArray<PhysicsQuery.WorldOverlapResult>();

        /// <summary>
        /// Returns all shapes that overlap the provided Segment geometry.
        /// See <see cref="SegmentGeometry"/>, <see cref="PhysicsQuery.QueryFilter"/>, <see cref="PhysicsQuery.WorldOverlapResult"/> and <see cref="Unity.Collections.Allocator"/>.
        /// </summary>
        /// <param name="geometry">The Segment geometry used to check overlap. This must be in world-space.</param>
        /// <param name="filter">The filter to control what results are returned.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The query overlap results. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public readonly NativeArray<PhysicsQuery.WorldOverlapResult> OverlapGeometry(SegmentGeometry geometry, PhysicsQuery.QueryFilter filter, Allocator allocator = Unity.Collections.Allocator.Temp) => OverlapGeometry(stackalloc SegmentGeometry[1] { geometry }, filter, allocator);

        /// <summary>
        /// Returns all shapes that overlap the provided Segment geometry.
        /// See <see cref="SegmentGeometry"/>, <see cref="PhysicsQuery.QueryFilter"/>, <see cref="PhysicsQuery.WorldOverlapResult"/> and <see cref="Unity.Collections.Allocator"/>.
        /// </summary>
        /// <param name="geometry">The Segment geometry used to check overlap. These must be in world-space.</param>
        /// <param name="filter">The filter to control what results are returned.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The query overlap results. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public readonly NativeArray<PhysicsQuery.WorldOverlapResult> OverlapGeometry(ReadOnlySpan<SegmentGeometry> geometry, PhysicsQuery.QueryFilter filter, Allocator allocator = Unity.Collections.Allocator.Temp) => PhysicsWorld_OverlapSegmentGeometry(this, geometry, Vector2.zero, filter, allocator).ToNativeArray<PhysicsQuery.WorldOverlapResult>();

        /// <summary>
        /// Returns all shapes that overlap the provided Segment geometry.
        /// See <see cref="SegmentGeometry"/>, <see cref="PhysicsQuery.QueryFilter"/>, <see cref="PhysicsQuery.WorldOverlapResult"/> and <see cref="Unity.Collections.Allocator"/>.
        /// </summary>
        /// <param name="geometry">The Segment geometry used to check overlap. This must be in local-space, relative to <paramref name="origin"/>.</param>
        /// <param name="origin">The point, in world space, that the geometry is defined relative to. This lets the geometry be authored in a local frame instead of being translated into world space before the query.</param>
        /// <param name="filter">The filter to control what results are returned.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The query overlap results. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public readonly NativeArray<PhysicsQuery.WorldOverlapResult> OverlapGeometry(SegmentGeometry geometry, Vector2 origin, PhysicsQuery.QueryFilter filter, Allocator allocator = Unity.Collections.Allocator.Temp) => OverlapGeometry(stackalloc SegmentGeometry[1] { geometry }, origin, filter, allocator);

        /// <summary>
        /// Returns all shapes that overlap the provided Segment geometry.
        /// See <see cref="SegmentGeometry"/>, <see cref="PhysicsQuery.QueryFilter"/>, <see cref="PhysicsQuery.WorldOverlapResult"/> and <see cref="Unity.Collections.Allocator"/>.
        /// </summary>
        /// <param name="geometry">The Segment geometry used to check overlap. These must be in local-space, relative to <paramref name="origin"/>.</param>
        /// <param name="origin">The point, in world space, that the geometry is defined relative to. This lets the geometry be authored in a local frame instead of being translated into world space before the query.</param>
        /// <param name="filter">The filter to control what results are returned.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The query overlap results. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public readonly NativeArray<PhysicsQuery.WorldOverlapResult> OverlapGeometry(ReadOnlySpan<SegmentGeometry> geometry, Vector2 origin, PhysicsQuery.QueryFilter filter, Allocator allocator = Unity.Collections.Allocator.Temp) => PhysicsWorld_OverlapSegmentGeometry(this, geometry, origin, filter, allocator).ToNativeArray<PhysicsQuery.WorldOverlapResult>();

        /// <summary>
        /// Returns all shapes that overlap the provided Chain-Segment geometry.
        /// See <see cref="ChainSegmentGeometry"/>, <see cref="PhysicsQuery.QueryFilter"/>, <see cref="PhysicsQuery.WorldOverlapResult"/> and <see cref="Unity.Collections.Allocator"/>.
        /// </summary>
        /// <param name="geometry">The Chain-Segment geometry used to check overlap. This must be in world-space.</param>
        /// <param name="filter">The filter to control what results are returned.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The query overlap results. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public readonly NativeArray<PhysicsQuery.WorldOverlapResult> OverlapGeometry(ChainSegmentGeometry geometry, PhysicsQuery.QueryFilter filter, Allocator allocator = Unity.Collections.Allocator.Temp) => OverlapGeometry(stackalloc ChainSegmentGeometry[1] { geometry }, filter, allocator);

        /// <summary>
        /// Returns all shapes that overlap the provided Chain-Segment geometry.
        /// See <see cref="ChainSegmentGeometry"/>, <see cref="PhysicsQuery.QueryFilter"/>, <see cref="PhysicsQuery.WorldOverlapResult"/> and <see cref="Unity.Collections.Allocator"/>.
        /// </summary>
        /// <param name="geometry">The Chain-Segment geometry used to check overlap. These must be in world-space.</param>
        /// <param name="filter">The filter to control what results are returned.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The query overlap results. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public readonly NativeArray<PhysicsQuery.WorldOverlapResult> OverlapGeometry(ReadOnlySpan<ChainSegmentGeometry> geometry, PhysicsQuery.QueryFilter filter, Allocator allocator = Unity.Collections.Allocator.Temp) => PhysicsWorld_OverlapChainSegmentGeometry(this, geometry, Vector2.zero, filter, allocator).ToNativeArray<PhysicsQuery.WorldOverlapResult>();

        /// <summary>
        /// Returns all shapes that overlap the provided Chain-Segment geometry.
        /// See <see cref="ChainSegmentGeometry"/>, <see cref="PhysicsQuery.QueryFilter"/>, <see cref="PhysicsQuery.WorldOverlapResult"/> and <see cref="Unity.Collections.Allocator"/>.
        /// </summary>
        /// <param name="geometry">The Chain-Segment geometry used to check overlap. This must be in local-space, relative to <paramref name="origin"/>.</param>
        /// <param name="origin">The point, in world space, that the geometry is defined relative to. This lets the geometry be authored in a local frame instead of being translated into world space before the query.</param>
        /// <param name="filter">The filter to control what results are returned.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The query overlap results. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public readonly NativeArray<PhysicsQuery.WorldOverlapResult> OverlapGeometry(ChainSegmentGeometry geometry, Vector2 origin, PhysicsQuery.QueryFilter filter, Allocator allocator = Unity.Collections.Allocator.Temp) => OverlapGeometry(stackalloc ChainSegmentGeometry[1] { geometry }, origin, filter, allocator);

        /// <summary>
        /// Returns all shapes that overlap the provided Chain-Segment geometry.
        /// See <see cref="ChainSegmentGeometry"/>, <see cref="PhysicsQuery.QueryFilter"/>, <see cref="PhysicsQuery.WorldOverlapResult"/> and <see cref="Unity.Collections.Allocator"/>.
        /// </summary>
        /// <param name="geometry">The Chain-Segment geometry used to check overlap. These must be in local-space, relative to <paramref name="origin"/>.</param>
        /// <param name="origin">The point, in world space, that the geometry is defined relative to. This lets the geometry be authored in a local frame instead of being translated into world space before the query.</param>
        /// <param name="filter">The filter to control what results are returned.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The query overlap results. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public readonly NativeArray<PhysicsQuery.WorldOverlapResult> OverlapGeometry(ReadOnlySpan<ChainSegmentGeometry> geometry, Vector2 origin, PhysicsQuery.QueryFilter filter, Allocator allocator = Unity.Collections.Allocator.Temp) => PhysicsWorld_OverlapChainSegmentGeometry(this, geometry, origin, filter, allocator).ToNativeArray<PhysicsQuery.WorldOverlapResult>();

        /// <summary>
        /// Returns the shape(s) that intersect the specified Ray.
        /// Technically this is a line-segment and not an infinite ray.
        /// See <see cref="PhysicsQuery.QueryFilter"/>, <see cref="PhysicsQuery.WorldCastMode"/>, <see cref="PhysicsQuery.WorldCastResult"/> and <see cref="Unity.Collections.Allocator"/>.
        /// </summary>
        /// <param name="input">The configuration of the ray to cast.</param>
        /// <param name="filter">The filter to control what results are returned.</param>
        /// <param name="castMode">Controls how many and in what order the results are returned.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The query cast results. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public readonly NativeArray<PhysicsQuery.WorldCastResult> CastRay(PhysicsQuery.CastRayInput input, PhysicsQuery.QueryFilter filter, PhysicsQuery.WorldCastMode castMode = PhysicsQuery.WorldCastMode.Closest, Allocator allocator = Unity.Collections.Allocator.Temp) => PhysicsWorld_CastRay(this, input, filter, castMode, allocator).ToNativeArray<PhysicsQuery.WorldCastResult>();

        /// <summary>
        /// Returns the shape(s) that intersect the specified shape as it is cast through the world.
        /// The selected shape is excluded from any results and must be in this world otherwise a warning will be produced.
        /// Neither <see cref="PhysicsShape.ShapeType.Segment"/> or <see cref="PhysicsShape.ShapeType.ChainSegment"/> shape types are supported.
        /// See <see cref="PhysicsQuery.QueryFilter"/>, <see cref="PhysicsQuery.WorldCastMode"/>, <see cref="PhysicsQuery.WorldCastResult"/> and <see cref="Unity.Collections.Allocator"/>.
        /// </summary>
        /// <param name="shape">The shape used to cast through the world.</param>
        /// <param name="translation">The translation relative to the shape pose defining the direction the shape geometry will move through the world.</param>
        /// <param name="filter">The filter to control what results are returned.</param>
        /// <param name="castMode">Controls how many and in what order the results are returned.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The query cast results. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        /// <exception cref="System.ArgumentException">Thrown if an invalid shape is used.</exception>
        public readonly NativeArray<PhysicsQuery.WorldCastResult> CastShape(PhysicsShape shape, Vector2 translation, PhysicsQuery.QueryFilter filter, PhysicsQuery.WorldCastMode castMode = PhysicsQuery.WorldCastMode.Closest, Allocator allocator = Unity.Collections.Allocator.Temp)
        {
            if (shape.isValid)
                return PhysicsWorld_CastShape(this, shape.CreateShapeProxy(true), Vector2.zero, translation, filter, castMode, shape, allocator).ToNativeArray<PhysicsQuery.WorldCastResult>();

            throw new ArgumentException("Invalid shape used for cast.");
        }

        /// <summary>
        /// Returns the shape(s) that intersect the specified shape as it is cast through the world.
        /// The selected shape is excluded from any results and must be in this world otherwise a warning will be produced.
        /// Neither <see cref="PhysicsShape.ShapeType.Segment"/> or <see cref="PhysicsShape.ShapeType.ChainSegment"/> shape types are supported.
        /// See <see cref="PhysicsQuery.QueryFilter"/>, <see cref="PhysicsQuery.WorldCastMode"/>, <see cref="PhysicsQuery.WorldCastResult"/> and <see cref="Unity.Collections.Allocator"/>.
        /// </summary>
        /// <param name="shape">The shape used to cast through the world.</param>
        /// <param name="origin">The point, in world space, the shape's local geometry is cast from. The shape's body is not moved and its position is not used, so the same shape can be cast from anywhere. It has no effect on <paramref name="translation"/>, which is a direction.</param>
        /// <param name="translation">The translation relative to the shape pose defining the direction the shape geometry will move through the world.</param>
        /// <param name="filter">The filter to control what results are returned.</param>
        /// <param name="castMode">Controls how many and in what order the results are returned.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The query cast results. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        /// <exception cref="System.ArgumentException">Thrown if an invalid shape is used.</exception>
        public readonly NativeArray<PhysicsQuery.WorldCastResult> CastShape(PhysicsShape shape, Vector2 origin, Vector2 translation, PhysicsQuery.QueryFilter filter, PhysicsQuery.WorldCastMode castMode = PhysicsQuery.WorldCastMode.Closest, Allocator allocator = Unity.Collections.Allocator.Temp)
        {
            if (shape.isValid)
                return PhysicsWorld_CastShape(this, shape.CreateShapeProxy(), origin, translation, filter, castMode, shape, allocator).ToNativeArray<PhysicsQuery.WorldCastResult>();

            throw new ArgumentException("Invalid shape used for cast.");
        }

        /// <summary>
        /// Returns the shape(s) that intersect the specified shape proxy as it is cast through the world.
        /// Neither <see cref="PhysicsShape.ShapeType.Segment"/> or <see cref="PhysicsShape.ShapeType.ChainSegment"/> shape types are supported.
        /// See <see cref="PhysicsQuery.QueryFilter"/>, <see cref="PhysicsQuery.WorldCastMode"/>, <see cref="PhysicsQuery.WorldCastResult"/> and <see cref="Unity.Collections.Allocator"/>.
        /// </summary>
        /// <param name="shapeProxy">The shape proxy to use. This must be in world-space.</param>
        /// <param name="translation">The translation relative to the shape proxy defining the direction the shape proxy will move through the world.</param>
        /// <param name="filter">The filter to control what results are returned.</param>
        /// <param name="castMode">Controls how many and in what order the results are returned.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The query cast results. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public readonly NativeArray<PhysicsQuery.WorldCastResult> CastShapeProxy(PhysicsShape.ShapeProxy shapeProxy, Vector2 translation, PhysicsQuery.QueryFilter filter, PhysicsQuery.WorldCastMode castMode = PhysicsQuery.WorldCastMode.Closest, Allocator allocator = Unity.Collections.Allocator.Temp) => CastShapeProxy(shapeProxy, Vector2.zero, translation, filter, castMode, allocator);

        /// <summary>
        /// Returns the shape(s) that intersect the specified shape proxy as it is cast through the world.
        /// Neither <see cref="PhysicsShape.ShapeType.Segment"/> or <see cref="PhysicsShape.ShapeType.ChainSegment"/> shape types are supported.
        /// See <see cref="PhysicsQuery.QueryFilter"/>, <see cref="PhysicsQuery.WorldCastMode"/>, <see cref="PhysicsQuery.WorldCastResult"/> and <see cref="Unity.Collections.Allocator"/>.
        /// </summary>
        /// <param name="shapeProxy">The shape proxy to use. This must be in local-space, relative to <paramref name="origin"/>.</param>
        /// <param name="origin">The point, in world space, that the shape proxy is defined relative to. This lets the proxy be authored in a local frame instead of being translated into world space before the cast. It has no effect on <paramref name="translation"/>, which is a direction.</param>
        /// <param name="translation">The translation relative to the shape proxy defining the direction the shape proxy will move through the world.</param>
        /// <param name="filter">The filter to control what results are returned.</param>
        /// <param name="castMode">Controls how many and in what order the results are returned.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The query cast results. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public readonly NativeArray<PhysicsQuery.WorldCastResult> CastShapeProxy(PhysicsShape.ShapeProxy shapeProxy, Vector2 origin, Vector2 translation, PhysicsQuery.QueryFilter filter, PhysicsQuery.WorldCastMode castMode = PhysicsQuery.WorldCastMode.Closest, Allocator allocator = Unity.Collections.Allocator.Temp) => PhysicsWorld_CastShape(this, shapeProxy, origin, translation, filter, castMode, default, allocator).ToNativeArray<PhysicsQuery.WorldCastResult>();

        /// <summary>
        /// Cast a "Mover" which is geometry designed to collide with the world and solve its movement.
        /// Everything is specified via the <see cref="PhysicsQuery.WorldMoverInput"/> with results returned in <see cref="PhysicsQuery.WorldMoverResult"/>.
        /// </summary>
        /// <param name="input">The configuration of the mover to cast.</param>
        /// <returns>The solved mover results.</returns>
        public readonly PhysicsQuery.WorldMoverResult CastMover(PhysicsQuery.WorldMoverInput input) => new PhysicsQuery.WorldMoverResult(PhysicsWorld_CastMover(this, input));

        /// <summary>
        /// Returns the shape(s) that intersect the specified Circle geometry as it is cast through the world.
        /// See <see cref="PhysicsQuery.QueryFilter"/>, <see cref="PhysicsQuery.WorldCastMode"/>, <see cref="PhysicsQuery.WorldCastResult"/> and <see cref="Unity.Collections.Allocator"/>
        /// </summary>
        /// <param name="geometry">The Circle geometry used to cast through the world. This must be in world-space.</param>
        /// <param name="translation">The translation relative to the geometry defining the direction the geometry will move through the world.</param>
        /// <param name="filter">The filter to control what results are returned.</param>
        /// <param name="castMode">Controls how many and in what order the results are returned.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The query cast results. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public readonly NativeArray<PhysicsQuery.WorldCastResult> CastGeometry(CircleGeometry geometry, Vector2 translation, PhysicsQuery.QueryFilter filter, PhysicsQuery.WorldCastMode castMode = PhysicsQuery.WorldCastMode.Closest, Allocator allocator = Unity.Collections.Allocator.Temp) => CastShapeProxy(new PhysicsShape.ShapeProxy(geometry), Vector2.zero, translation, filter, castMode, allocator);

        /// <summary>
        /// Returns the shape(s) that intersect the specified Circle geometry as it is cast through the world.
        /// See <see cref="PhysicsQuery.QueryFilter"/>, <see cref="PhysicsQuery.WorldCastMode"/>, <see cref="PhysicsQuery.WorldCastResult"/> and <see cref="Unity.Collections.Allocator"/>.
        /// </summary>
        /// <param name="geometry">The Circle geometry used to cast through the world. This must be in local-space, relative to <paramref name="origin"/>.</param>
        /// <param name="origin">The point, in world space, that the geometry is defined relative to. This lets the geometry be authored in a local frame instead of being translated into world space before the cast. It has no effect on <paramref name="translation"/>, which is a direction.</param>
        /// <param name="translation">The translation relative to the geometry defining the direction the geometry will move through the world.</param>
        /// <param name="filter">The filter to control what results are returned.</param>
        /// <param name="castMode">Controls how many and in what order the results are returned.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The query cast results. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public readonly NativeArray<PhysicsQuery.WorldCastResult> CastGeometry(CircleGeometry geometry, Vector2 origin, Vector2 translation, PhysicsQuery.QueryFilter filter, PhysicsQuery.WorldCastMode castMode = PhysicsQuery.WorldCastMode.Closest, Allocator allocator = Unity.Collections.Allocator.Temp) => CastShapeProxy(new PhysicsShape.ShapeProxy(geometry), origin, translation, filter, castMode, allocator);

        /// <summary>
        /// Returns the shape(s) that intersect the specified Capsule geometry as it is cast through the world.
        /// See <see cref="PhysicsQuery.QueryFilter"/>, <see cref="PhysicsQuery.WorldCastMode"/>, <see cref="PhysicsQuery.WorldCastResult"/> and <see cref="Unity.Collections.Allocator"/>.
        /// </summary>
        /// <param name="geometry">The Capsule geometry used to cast through the world. This must be in world-space.</param>
        /// <param name="translation">The translation relative to the geometry defining the direction the geometry will move through the world.</param>
        /// <param name="filter">The filter to control what results are returned.</param>
        /// <param name="castMode">Controls how many and in what order the results are returned.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The query cast results. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public readonly NativeArray<PhysicsQuery.WorldCastResult> CastGeometry(CapsuleGeometry geometry, Vector2 translation, PhysicsQuery.QueryFilter filter, PhysicsQuery.WorldCastMode castMode = PhysicsQuery.WorldCastMode.Closest, Allocator allocator = Unity.Collections.Allocator.Temp) => CastShapeProxy(new PhysicsShape.ShapeProxy(geometry), Vector2.zero, translation, filter, castMode, allocator);

        /// <summary>
        /// Returns the shape(s) that intersect the specified Capsule geometry as it is cast through the world.
        /// See <see cref="PhysicsQuery.QueryFilter"/>, <see cref="PhysicsQuery.WorldCastMode"/>, <see cref="PhysicsQuery.WorldCastResult"/> and <see cref="Unity.Collections.Allocator"/>.
        /// </summary>
        /// <param name="geometry">The Capsule geometry used to cast through the world. This must be in local-space, relative to <paramref name="origin"/>.</param>
        /// <param name="origin">The point, in world space, that the geometry is defined relative to. This lets the geometry be authored in a local frame instead of being translated into world space before the cast. It has no effect on <paramref name="translation"/>, which is a direction.</param>
        /// <param name="translation">The translation relative to the geometry defining the direction the geometry will move through the world.</param>
        /// <param name="filter">The filter to control what results are returned.</param>
        /// <param name="castMode">Controls how many and in what order the results are returned.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The query cast results. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public readonly NativeArray<PhysicsQuery.WorldCastResult> CastGeometry(CapsuleGeometry geometry, Vector2 origin, Vector2 translation, PhysicsQuery.QueryFilter filter, PhysicsQuery.WorldCastMode castMode = PhysicsQuery.WorldCastMode.Closest, Allocator allocator = Unity.Collections.Allocator.Temp) => CastShapeProxy(new PhysicsShape.ShapeProxy(geometry), origin, translation, filter, castMode, allocator);

        /// <summary>
        /// Returns the shape(s) that intersect the specified Polygon geometry as it is cast through the world.
        /// See <see cref="PhysicsQuery.QueryFilter"/>, <see cref="PhysicsQuery.WorldCastMode"/>, <see cref="PhysicsQuery.WorldCastResult"/> and <see cref="Unity.Collections.Allocator"/>.
        /// </summary>
        /// <param name="geometry">The Polygon geometry used to cast through the world. This must be in world-space.</param>
        /// <param name="translation">The translation relative to the geometry defining the direction the geometry will move through the world.</param>
        /// <param name="filter">The filter to control what results are returned.</param>
        /// <param name="castMode">Controls how many and in what order the results are returned.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The query cast results. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public readonly NativeArray<PhysicsQuery.WorldCastResult> CastGeometry(PolygonGeometry geometry, Vector2 translation, PhysicsQuery.QueryFilter filter, PhysicsQuery.WorldCastMode castMode = PhysicsQuery.WorldCastMode.Closest, Allocator allocator = Unity.Collections.Allocator.Temp) => CastShapeProxy(new PhysicsShape.ShapeProxy(geometry), Vector2.zero, translation, filter, castMode, allocator);

        /// <summary>
        /// Returns the shape(s) that intersect the specified Polygon geometry as it is cast through the world.
        /// See <see cref="PhysicsQuery.QueryFilter"/>, <see cref="PhysicsQuery.WorldCastMode"/>, <see cref="PhysicsQuery.WorldCastResult"/> and <see cref="Unity.Collections.Allocator"/>.
        /// </summary>
        /// <param name="geometry">The Polygon geometry used to cast through the world. This must be in local-space, relative to <paramref name="origin"/>.</param>
        /// <param name="origin">The point, in world space, that the geometry is defined relative to. This lets the geometry be authored in a local frame instead of being translated into world space before the cast. It has no effect on <paramref name="translation"/>, which is a direction.</param>
        /// <param name="translation">The translation relative to the geometry defining the direction the geometry will move through the world.</param>
        /// <param name="filter">The filter to control what results are returned.</param>
        /// <param name="castMode">Controls how many and in what order the results are returned.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The query cast results. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public readonly NativeArray<PhysicsQuery.WorldCastResult> CastGeometry(PolygonGeometry geometry, Vector2 origin, Vector2 translation, PhysicsQuery.QueryFilter filter, PhysicsQuery.WorldCastMode castMode = PhysicsQuery.WorldCastMode.Closest, Allocator allocator = Unity.Collections.Allocator.Temp) => CastShapeProxy(new PhysicsShape.ShapeProxy(geometry), origin, translation, filter, castMode, allocator);

        #endregion

        #region Create / Destroy

        /// <summary>
        /// Create a body using the <see cref="PhysicsBodyDefinition.defaultDefinition"/> in the world.
        /// See <see cref="PhysicsBody.Create(PhysicsWorld)"/>.
        /// </summary>
        /// <returns>The created body.</returns>
        public readonly PhysicsBody CreateBody() => PhysicsBody.Create(this);

        /// <summary>
        /// Create a body in the world.
        /// See <see cref="PhysicsBody.Create(PhysicsWorld, PhysicsBodyDefinition)"/>.
        /// </summary>
        /// <param name="definition">The body definition to use.</param>
        /// <returns>The created body.</returns>
        public readonly PhysicsBody CreateBody(PhysicsBodyDefinition definition) => PhysicsBody.Create(this, definition);

        /// <summary>
        /// Create a batch of bodies in the world.
        /// </summary>
        /// <remarks>
        /// Use this method to create many bodies that share the same configuration, instead of calling <see cref="PhysicsWorld.CreateBody(PhysicsBodyDefinition)"/> in a loop.
        /// </remarks>
        /// <param name="definition">The body definition to use.</param>
        /// <param name="bodyCount">The number of bodies to create.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The created bodies. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        /// <example>
        /// <code lang="cs">
        /// <![CDATA[
        /// // Create 500 bodies using a single definition.
        /// using UnityEngine;
        /// using Unity.Collections;
        /// using Unity.U2D.Physics;
        ///
        /// public class CreateBodyBatchExample : MonoBehaviour
        /// {
        ///     public PhysicsBodyDefinition bodyDefinition = PhysicsBodyDefinition.defaultDefinition;
        ///
        ///     void Start()
        ///     {
        ///         PhysicsWorld world = PhysicsWorld.defaultWorld;
        ///         using NativeArray<PhysicsBody> fiveHundredBodies = world.CreateBodyBatch(bodyDefinition, 500);
        ///     }
        /// }
        /// ]]>
        /// </code>
        /// </example>
        public NativeArray<PhysicsBody> CreateBodyBatch(PhysicsBodyDefinition definition, int bodyCount, Allocator allocator = Unity.Collections.Allocator.Temp) => PhysicsBody.CreateBatch(this, definition, bodyCount, allocator);

        /// <summary>
        /// Create a batch of bodies in the world, assigning the given owner to every created body.
        /// </summary>
        /// <param name="definition">The body definition to use.</param>
        /// <param name="bodyCount">The number of bodies to create.</param>
        /// <param name="owner">The owner object to assign to every created body. If null, no owner is assigned.</param>
        /// <param name="ownerKey">The owner key to assign. Must be non-zero when owner is not null. See <see cref="PhysicsWorld.CreateOwnerKey(UnityEngine.Object)"/>.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <remarks>See <see cref="PhysicsBody.SetOwner(UnityEngine.Object)"/>.</remarks>
        /// <returns>The created bodies. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public NativeArray<PhysicsBody> CreateBodyBatch(PhysicsBodyDefinition definition, int bodyCount, UnityEngine.Object owner, int ownerKey, Allocator allocator = Unity.Collections.Allocator.Temp) => PhysicsBody.CreateBatch(this, definition, bodyCount, owner, ownerKey, allocator);

        /// <summary>
        /// Create a batch of bodies in the world.
        /// </summary>
        /// <param name="definitions">The definitions used to create the bodies. The number of bodies produced is implicitly controlled by the number of definitions in this span.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <returns>The created bodies. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public NativeArray<PhysicsBody> CreateBodyBatch(ReadOnlySpan<PhysicsBodyDefinition> definitions, Allocator allocator = Unity.Collections.Allocator.Temp) => PhysicsBody.CreateBatch(this, definitions, allocator);

        /// <summary>
        /// Create a batch of bodies in the world, assigning the given owner to every created body.
        /// </summary>
        /// <param name="definitions">The definitions used to create the bodies. The number of bodies produced is implicitly controlled by the number of definitions in this span.</param>
        /// <param name="owner">The owner object to assign to every created body. If null, no owner is assigned.</param>
        /// <param name="ownerKey">The owner key to assign. Must be non-zero when owner is not null. See <see cref="PhysicsWorld.CreateOwnerKey(UnityEngine.Object)"/>.</param>
        /// <param name="allocator">The memory allocator to use for the results. This can only be <see cref="Unity.Collections.Allocator.Temp"/>, <see cref="Unity.Collections.Allocator.TempJob"/> or <see cref="Unity.Collections.Allocator.Persistent"/>.</param>
        /// <remarks>See <see cref="PhysicsBody.SetOwner(UnityEngine.Object)"/>.</remarks>
        /// <returns>The created bodies. This NativeArray must be disposed of after use otherwise leaks will occur. The exception to this is if the array is empty.</returns>
        public NativeArray<PhysicsBody> CreateBodyBatch(ReadOnlySpan<PhysicsBodyDefinition> definitions, UnityEngine.Object owner, int ownerKey, Allocator allocator = Unity.Collections.Allocator.Temp) => PhysicsBody.CreateBatch(this, definitions, owner, ownerKey, allocator);

        /// <summary>
        /// Destroy a batch of bodies.
        /// Any invalid bodies will be ignored.
        /// Owned bodies will produce a warning and will not be destroyed (See <see cref="PhysicsBody.SetOwner(UnityEngine.Object)"/>).
        /// </summary>
        /// <remarks>
        /// Use this method to destroy the bodies you create with <see cref="PhysicsWorld.CreateBodyBatch(PhysicsBodyDefinition, int, Allocator)"/>.
        /// </remarks>
        /// <param name="bodies">The bodies to destroy.</param>
        /// <example>
        /// <code lang="cs">
        /// <![CDATA[
        /// // Destroy a batch of bodies created with CreateBodyBatch.
        /// using UnityEngine;
        /// using Unity.Collections;
        /// using Unity.U2D.Physics;
        ///
        /// public class DestroyBodyBatchExample : MonoBehaviour
        /// {
        ///     public PhysicsBodyDefinition bodyDefinition = PhysicsBodyDefinition.defaultDefinition;
        ///
        ///     void Start()
        ///     {
        ///         PhysicsWorld world = PhysicsWorld.defaultWorld;
        ///         NativeArray<PhysicsBody> bodies = world.CreateBodyBatch(bodyDefinition, 500);
        ///         PhysicsWorld.DestroyBodyBatch(bodies);
        ///         bodies.Dispose();
        ///     }
        /// }
        /// ]]>
        /// </code>
        /// </example>
        public static void DestroyBodyBatch(ReadOnlySpan<PhysicsBody> bodies) => PhysicsBody.DestroyBatch(bodies);

        /// <summary>
        /// Destroy a batch of bodies.
        /// Any invalid bodies are ignored.
        /// A body owned by a different owner key is skipped and left valid; a body with no owner, or one matching the given owner key, is destroyed.
        /// One summary warning reports how many bodies were skipped this way, rather than one warning per body.
        /// </summary>
        /// <remarks>See <see cref="PhysicsBody.SetOwner(UnityEngine.Object)"/>.</remarks>
        /// <param name="bodies">The bodies to destroy.</param>
        /// <param name="ownerKey">Optional owner key returned when using <see cref="PhysicsBody.SetOwner(UnityEngine.Object)"/>.</param>
        public static void DestroyBodyBatch(ReadOnlySpan<PhysicsBody> bodies, int ownerKey) => PhysicsBody.DestroyBatch(bodies, ownerKey);

        /// <summary>
        /// Destroy a batch of shapes, destroying all <see cref="PhysicsShape.Contact"/> the shapes are involved in.
        /// Any invalid shapes will be ignored including chain segment shapes created via a <see cref="PhysicsChain"/> (the chain must be destroyed)."
        /// Owned shapes will produce a warning and will not be destroyed (<see cref="PhysicsShape.SetOwner(UnityEngine.Object)"/>).
        /// See <see cref="PhysicsBody.MassConfiguration"/>.
        /// </summary>
        /// <remarks>
        /// Use this method to destroy the shapes you create with <see cref="PhysicsBody.CreateShapeBatch(ReadOnlySpan{CircleGeometry}, PhysicsShapeDefinition, Allocator)"/>.
        /// </remarks>
        /// <param name="shapes">The shapes to destroy.</param>
        /// <param name="updateBodyMass">Whether to update the body mass configuration. Not doing so is faster, especially when destroying multiple shapes.</param>
        /// <example>
        /// <code lang="cs">
        /// <![CDATA[
        /// // Destroy a batch of shapes created with CreateShapeBatch.
        /// using UnityEngine;
        /// using Unity.Collections;
        /// using Unity.U2D.Physics;
        ///
        /// public class DestroyShapeBatchExample : MonoBehaviour
        /// {
        ///     void Start()
        ///     {
        ///         PhysicsWorld world = PhysicsWorld.defaultWorld;
        ///         PhysicsBody body = world.CreateBody();
        ///         using NativeArray<CircleGeometry> circleGeometries = new NativeArray<CircleGeometry>(
        ///             new[] { new CircleGeometry { radius = 1f } }, Allocator.Temp);
        ///
        ///         NativeArray<PhysicsShape> shapes = body.CreateShapeBatch(circleGeometries, PhysicsShapeDefinition.defaultDefinition);
        ///         PhysicsWorld.DestroyShapeBatch(shapes, updateBodyMass: true);
        ///         shapes.Dispose();
        ///     }
        /// }
        /// ]]>
        /// </code>
        /// </example>
        public static void DestroyShapeBatch(ReadOnlySpan<PhysicsShape> shapes, bool updateBodyMass) => PhysicsShape.DestroyBatch(shapes, updateBodyMass);

        /// <summary>
        /// Destroy a batch of shapes, destroying all contacts the shapes are involved in.
        /// Any invalid shapes are ignored, including chain segment shapes created by a chain, which must be destroyed through their owning chain instead.
        /// A shape owned by a different owner key is skipped and left valid; a shape with no owner, or one matching the given owner key, is destroyed.
        /// One summary warning reports how many shapes were skipped this way, rather than one warning per shape.
        /// </summary>
        /// <remarks>See <see cref="PhysicsShape.Contact"/>, <see cref="PhysicsChain"/>, <see cref="PhysicsBody.MassConfiguration"/> and <see cref="PhysicsShape.SetOwner(UnityEngine.Object)"/>.</remarks>
        /// <param name="shapes">The shapes to destroy.</param>
        /// <param name="updateBodyMass">Whether to update the body mass configuration. Not doing so is faster, especially when destroying multiple shapes.</param>
        /// <param name="ownerKey">Optional owner key returned when using <see cref="PhysicsShape.SetOwner(UnityEngine.Object)"/>.</param>
        public static void DestroyShapeBatch(ReadOnlySpan<PhysicsShape> shapes, bool updateBodyMass, int ownerKey) => PhysicsShape.DestroyBatch(shapes, updateBodyMass, ownerKey);

        /// <summary>
        /// Destroy a batch of joints.
        /// Any invalid joints will be ignored.
        /// Owned joints will produce a warning and will not be destroyed (<see cref="PhysicsJoint.SetOwner(UnityEngine.Object)"/>).
        /// </summary>
        /// <param name="joints">The joints to destroy.</param>
        public static void DestroyJointBatch(ReadOnlySpan<PhysicsJoint> joints) => PhysicsJoint.DestroyBatch(joints);

        /// <summary>
        /// Destroy a batch of joints.
        /// Any invalid joints are ignored.
        /// A joint owned by a different owner key is skipped and left valid; a joint with no owner, or one matching the given owner key, is destroyed.
        /// One summary warning reports how many joints were skipped this way, rather than one warning per joint.
        /// </summary>
        /// <remarks>See <see cref="PhysicsJoint.SetOwner(UnityEngine.Object)"/>.</remarks>
        /// <param name="joints">The joints to destroy.</param>
        /// <param name="ownerKey">Optional owner key returned when using <see cref="PhysicsJoint.SetOwner(UnityEngine.Object)"/>.</param>
        public static void DestroyJointBatch(ReadOnlySpan<PhysicsJoint> joints, int ownerKey) => PhysicsJoint.DestroyBatch(joints, ownerKey);

        /// <summary>
        /// Create a PhysicsDistanceJoint in the world.
        /// See <see cref="PhysicsDistanceJoint.Create(PhysicsWorld, PhysicsDistanceJointDefinition)"/>.
        /// </summary>
        /// <remarks>
        /// Use this method to connect two bodies with a distance constraint, keeping them a set distance apart, similarly to a spring or a rope.
        /// </remarks>
        /// <param name="definition">The joint definition to use.</param>
        /// <returns>The created joint.</returns>
        /// <example>
        /// <code lang="cs">
        /// <![CDATA[
        /// // Connect two existing bodies with a distance joint.
        /// using UnityEngine;
        /// using Unity.U2D.Physics;
        ///
        /// public class CreateDistanceJointExample : MonoBehaviour
        /// {
        ///     void Start()
        ///     {
        ///         PhysicsWorld world = PhysicsWorld.defaultWorld;
        ///         PhysicsBody body1 = world.CreateBody();
        ///         PhysicsBody body2 = world.CreateBody();
        ///
        ///         PhysicsDistanceJointDefinition jointDefinition = new PhysicsDistanceJointDefinition
        ///         {
        ///             bodyA = body1,
        ///             bodyB = body2,
        ///             autoDistance = false,
        ///             distance = 2f
        ///         };
        ///         PhysicsJoint distanceJoint = world.CreateJoint(jointDefinition);
        ///     }
        /// }
        /// ]]>
        /// </code>
        /// </example>
        public readonly PhysicsDistanceJoint CreateJoint(PhysicsDistanceJointDefinition definition) => PhysicsDistanceJoint.Create(this, definition);

        /// <summary>
        /// Create a PhysicsRelativeJoint in the world.
        /// See <see cref="PhysicsRelativeJoint.Create(PhysicsWorld, PhysicsRelativeJointDefinition)"/>.
        /// </summary>
        /// <param name="definition">The joint definition to use.</param>
        /// <returns>The created joint.</returns>
        public readonly PhysicsRelativeJoint CreateJoint(PhysicsRelativeJointDefinition definition) => PhysicsRelativeJoint.Create(this, definition);

        /// <summary>
        /// Create an PhysicsIgnoreJoint in the world.
        /// See <see cref="PhysicsIgnoreJoint.Create(PhysicsWorld, PhysicsIgnoreJointDefinition)"/>.
        /// </summary>
        /// <param name="definition">The joint definition to use.</param>
        /// <returns>The created joint.</returns>
        public readonly PhysicsIgnoreJoint CreateJoint(PhysicsIgnoreJointDefinition definition) => PhysicsIgnoreJoint.Create(this, definition);

        /// <summary>
        /// Create a PhysicsSliderJoint in the world.
        /// See <see cref="PhysicsSliderJoint.Create(PhysicsWorld, PhysicsSliderJointDefinition)"/>.
        /// </summary>
        /// <param name="definition">The joint definition to use.</param>
        /// <returns>The created joint.</returns>
        public readonly PhysicsSliderJoint CreateJoint(PhysicsSliderJointDefinition definition) => PhysicsSliderJoint.Create(this, definition);

        /// <summary>
        /// Create a PhysicsHingeJoint in the world.
        /// See <see cref="PhysicsHingeJoint.Create(PhysicsWorld, PhysicsHingeJointDefinition)"/>.
        /// </summary>
        /// <param name="definition">The joint definition to use.</param>
        /// <returns>The created joint.</returns>
        public readonly PhysicsHingeJoint CreateJoint(PhysicsHingeJointDefinition definition) => PhysicsHingeJoint.Create(this, definition);

        /// <summary>
        /// Create a PhysicsFixedJoint in the world.
        /// See <see cref="PhysicsFixedJoint.Create(PhysicsWorld, PhysicsFixedJointDefinition)"/>.
        /// </summary>
        /// <param name="definition">The joint definition to use.</param>
        /// <returns>The created joint.</returns>
        public readonly PhysicsFixedJoint CreateJoint(PhysicsFixedJointDefinition definition) => PhysicsFixedJoint.Create(this, definition);

        /// <summary>
        /// Create a PhysicsWheelJoint in the world.
        /// See <see cref="PhysicsWheelJoint.Create(PhysicsWorld, PhysicsWheelJointDefinition)"/>.
        /// </summary>
        /// <param name="definition">The joint definition to use.</param>
        /// <returns>The created joint.</returns>
        public readonly PhysicsWheelJoint CreateJoint(PhysicsWheelJointDefinition definition) => PhysicsWheelJoint.Create(this, definition);

        #endregion

        #region Debugging

        /// <summary>
        /// PhysicsWorld counters that give details of the world simulation size.
        /// </summary>
        [Serializable]
        [StructLayout(LayoutKind.Sequential)]
        public partial record struct WorldCounters
        {
            /// <summary>
            /// The number of all body types.
            /// </summary>
            public int bodyCount { readonly get => m_BodyCount; set => m_BodyCount = value; }

            /// <summary>
            /// The number of shapes.
            /// </summary>
            public int shapeCount { readonly get => m_ShapeCount; set => m_ShapeCount = value; }

            /// <summary>
            /// The number of contacts.
            /// </summary>
            public int contactCount { readonly get => m_ContactCount; set => m_ContactCount = value; }

            /// <summary>
            /// The number of contacts active during the previous simulation step.
            /// </summary>
            public int awakeContactCount { readonly get => m_AwakeContactCount; set => m_AwakeContactCount = value; }

            /// <summary>
            /// The number of contacts recycled in the previous simulation step.
            /// </summary>
            public int recycledContactCount { readonly get => m_RecycledContactCount; set => m_RecycledContactCount = value; }

            /// <summary>
            /// The number of joints.
            /// </summary>
            public int jointCount { readonly get => m_JointCount; set => m_JointCount = value; }

            /// <summary>
            /// The number of islands.
            /// </summary>
            public int islandCount { readonly get => m_IslandCount; set => m_IslandCount = value; }

            /// <summary>
            /// The number of bytes assigned to the Stack allocator.
            /// </summary>
            public int stackUsed { readonly get => m_StackUsed; set => m_StackUsed = value; }

            /// <summary>
            /// The total byte allocation used by the physics system.
            /// </summary>
            public long usedMemory { readonly get => m_UsedMemory; set => m_UsedMemory = value; }

            /// <summary>
            /// The broadphase tree height for Static bodies.
            /// </summary>
            public int staticBroadphaseHeight { readonly get => m_StaticBroadphaseHeight; set => m_StaticBroadphaseHeight = value; }

            /// <summary>
            /// The broadphase tree height for both Dynamic and Kinematic bodies.
            /// </summary>
            public int broadphaseHeight { readonly get => m_BroadphaseHeight; set => m_BroadphaseHeight = value; }

            /// <summary>
            /// The number of multi-threaded tasks requested solving the simulation.
            /// </summary>
            public int taskCount { readonly get => m_TaskCount; set => m_TaskCount = value; }

            /// <summary>
            /// Add the specified world counters together.
            /// </summary>
            /// <param name="countersA">The first world counters to add.</param>
            /// <param name="countersB">The second world counters to add.</param>
            /// <returns>The world counters added together.</returns>
            public static WorldCounters Add(WorldCounters countersA, WorldCounters countersB)
            {
                // Add the counters.
                return new WorldCounters
                {
                    bodyCount = countersA.bodyCount + countersB.bodyCount,
                    shapeCount = countersA.shapeCount + countersB.shapeCount,
                    contactCount = countersA.contactCount + countersB.contactCount,
                    awakeContactCount = countersA.awakeContactCount + countersB.awakeContactCount,
                    recycledContactCount = countersA.recycledContactCount + countersB.recycledContactCount,
                    jointCount = countersA.jointCount + countersB.jointCount,
                    islandCount = countersA.islandCount + countersB.islandCount,
                    stackUsed = countersA.stackUsed + countersB.stackUsed,
                    usedMemory = countersA.usedMemory + countersB.usedMemory,
                    staticBroadphaseHeight = countersA.staticBroadphaseHeight + countersB.staticBroadphaseHeight,
                    broadphaseHeight = countersA.broadphaseHeight + countersB.broadphaseHeight,
                    taskCount = countersA.taskCount + countersB.taskCount
                };
            }            

            /// <summary>
            /// Find the maximum values the specified world counters.
            /// </summary>
            /// <param name="countersA">The first world counters to find the maximum of.</param>
            /// <param name="countersB">The second world counters to find the maximum of.</param>
            /// <returns>The maximum values from both world counters.</returns>
            public static WorldCounters Maximum(WorldCounters countersA, WorldCounters countersB)
            {
                // Find the maximum of the counters.
                return new WorldCounters
                {
                    bodyCount = Mathf.Max(countersA.bodyCount, countersB.bodyCount),
                    shapeCount = Mathf.Max(countersA.shapeCount, countersB.shapeCount),
                    contactCount = Mathf.Max(countersA.contactCount, countersB.contactCount),
                    awakeContactCount = Mathf.Max(countersA.awakeContactCount, countersB.awakeContactCount),
                    recycledContactCount = Mathf.Max(countersA.recycledContactCount, countersB.recycledContactCount),
                    jointCount = Mathf.Max(countersA.jointCount, countersB.jointCount),
                    islandCount = Mathf.Max(countersA.islandCount, countersB.islandCount),
                    stackUsed = Mathf.Max(countersA.stackUsed, countersB.stackUsed),
                    usedMemory = System.Math.Max(countersA.usedMemory, countersB.usedMemory),
                    staticBroadphaseHeight = Mathf.Max(countersA.staticBroadphaseHeight, countersB.staticBroadphaseHeight),
                    broadphaseHeight = Mathf.Max(countersA.broadphaseHeight, countersB.broadphaseHeight),
                    taskCount = Mathf.Max(countersA.taskCount, countersB.taskCount)
                };
            }

            /// <summary>
            /// The per-color solver counts that end the native counters, which are not exposed here.
            /// The buffer must still be present so the managed layout matches the native one when the counters are copied across.
            /// It lives in its own plain struct because a record cannot hold a fixed buffer directly, while a struct-typed field containing one is fine.
            /// </summary>
            [StructLayout(LayoutKind.Sequential)]
            private unsafe struct ColorCounts : IEquatable<ColorCounts>
            {
                internal fixed int m_Counts[PhysicsConstants.SolverGraphColorCount];

                /// <summary>
                /// Typed equality so the containing record compares this field without the boxing fallback.
                /// </summary>
                /// <param name="other">The other color counts to compare with.</param>
                /// <returns>Whether every count is equal.</returns>
                public bool Equals(ColorCounts other)
                {
                    for (var i = 0; i < PhysicsConstants.SolverGraphColorCount; ++i)
                    {
                        if (m_Counts[i] != other.m_Counts[i])
                            return false;
                    }

                    return true;
                }

                /// <undoc/>
                public override bool Equals(object obj) => obj is ColorCounts other && Equals(other);

                /// <undoc/>
                public override int GetHashCode()
                {
                    var hash = new HashCode();

                    for (var i = 0; i < PhysicsConstants.SolverGraphColorCount; ++i)
                        hash.Add(m_Counts[i]);

                    return hash.ToHashCode();
                }
            }

            /// <undoc/>
            public override readonly string ToString() => base.ToString();

            #region Internal

            [SerializeField, FormerlySerializedAs("m_MemoryUsed")] long m_UsedMemory;
            [SerializeField] int m_BodyCount;
            [SerializeField] int m_ShapeCount;
            [SerializeField] int m_ContactCount;
            [SerializeField] int m_AwakeContactCount;
            [SerializeField] int m_RecycledContactCount;
            [SerializeField] int m_JointCount;
            [SerializeField] int m_IslandCount;
            [SerializeField] int m_StackUsed;
            [SerializeField] int m_StaticBroadphaseHeight;
            [SerializeField] int m_BroadphaseHeight;
            [SerializeField] int m_TaskCount;
            private ColorCounts m_ColorCounts;

            #endregion
        }

        /// <summary>
        /// Describes the expected world capacities used to presize internal allocations when a <see cref="PhysicsWorld"/> is created.
        /// All counts default to zero, in which case the engine uses its own minimum defaults.
        /// Every count is in the range zero to <see cref="MaxCapacity"/> and any value outside that range is clamped into it.
        /// </summary>
        /// <remarks>
        /// See <see cref="PhysicsWorldDefinition.capacity"/> and <see cref="PhysicsWorld.capacity"/>.
        /// </remarks>
        [Serializable]
        [StructLayout(LayoutKind.Sequential)]
        public record struct WorldCapacity
        {
            /// <summary>
            /// The maximum value allowed for each of the counts.
            /// Each count presizes an internal allocation, so this ceiling keeps the memory a single world can reserve up-front to a sane amount.
            /// </summary>
            public const int MaxCapacity = ushort.MaxValue;

            /// <summary>
            /// The expected number of static shapes, in the range zero to <see cref="MaxCapacity"/>.
            /// Values outside that range are clamped into it.
            /// </summary>
            public int staticShapeCount { readonly get => m_StaticShapeCount; set => m_StaticShapeCount = Mathf.Clamp(value, 0, MaxCapacity); }

            /// <summary>
            /// The expected number of dynamic and kinematic shapes, in the range zero to <see cref="MaxCapacity"/>.
            /// Values outside that range are clamped into it.
            /// </summary>
            public int dynamicShapeCount { readonly get => m_DynamicShapeCount; set => m_DynamicShapeCount = Mathf.Clamp(value, 0, MaxCapacity); }

            /// <summary>
            /// The expected number of static bodies, in the range zero to <see cref="MaxCapacity"/>.
            /// Values outside that range are clamped into it.
            /// </summary>
            public int staticBodyCount { readonly get => m_StaticBodyCount; set => m_StaticBodyCount = Mathf.Clamp(value, 0, MaxCapacity); }

            /// <summary>
            /// The expected number of dynamic and kinematic bodies, in the range zero to <see cref="MaxCapacity"/>.
            /// Values outside that range are clamped into it.
            /// </summary>
            public int dynamicBodyCount { readonly get => m_DynamicBodyCount; set => m_DynamicBodyCount = Mathf.Clamp(value, 0, MaxCapacity); }

            /// <summary>
            /// The expected number of contacts, in the range zero to <see cref="MaxCapacity"/>.
            /// Values outside that range are clamped into it.
            /// </summary>
            public int contactCount { readonly get => m_ContactCount; set => m_ContactCount = Mathf.Clamp(value, 0, MaxCapacity); }

            /// <undoc/>
            public override readonly string ToString() => base.ToString();

            #region Internal

            [SerializeField] [Range(0, MaxCapacity)] int m_StaticShapeCount;
            [SerializeField] [Range(0, MaxCapacity)] int m_DynamicShapeCount;
            [SerializeField] [Range(0, MaxCapacity)] int m_StaticBodyCount;
            [SerializeField] [Range(0, MaxCapacity)] int m_DynamicBodyCount;
            [SerializeField] [Range(0, MaxCapacity)] int m_ContactCount;

            // Mirrors the native arena reserve so the layout matches; it is not exposed, so it stays zero and the engine uses its own minimum.
            private int m_ArenaByteCount;

            #endregion
        }

        /// <summary>
        /// PhysicsWorld profile that contains the timings of specific world simulation stages. All times are in milliseconds.
        /// </summary>
        [Serializable]
        [StructLayout(LayoutKind.Sequential)]
        public partial record struct WorldProfile
        {
            /// <summary>
            /// Time spent stepping the simulation forward.
            /// </summary>
	        public float simulationStep { readonly get => m_SimulationStep; set => m_SimulationStep = value; }

            /// <summary>
            /// Time spent updating collision pairs and creating contacts.
            /// </summary>
	        public float contactPairs { readonly get => m_ContactPairs; set => m_ContactPairs = value; }

            /// <summary>
            /// Time spent updating contacts.
            /// </summary>
	        public float contactUpdates { readonly get => m_ContactUpdates; set => m_ContactUpdates = value; }

            /// <summary>
            /// Time spent integrating velocities, solving velocity constraints, and integrating positions.
            /// </summary>
	        public float solving { readonly get => m_Solving; set => m_Solving = value; }

            /// <summary>
            /// Time spent setting up the solver.
            /// </summary>
	        public float solverSetup { readonly get => m_PrepareStages; set => m_PrepareStages = value; }

            /// <summary>
            /// Time spent solving constraints.
            /// </summary>
	        public float constraints { readonly get => m_SolveConstraints; set => m_SolveConstraints = value; }

            /// <summary>
            /// Time spent preparing joint and contact constraints.
            /// </summary>
	        public float prepareConstraints { readonly get => m_PrepareConstraints; set => m_PrepareConstraints = value; }

            /// <summary>
            /// Time spent integrating velocities.
            /// </summary>
	        public float integrateVelocities { readonly get => m_IntegrateVelocities; set => m_IntegrateVelocities = value; }

            /// <summary>
            /// Time spent warm-starting.
            /// </summary>
	        public float warmStarting { readonly get => m_WarmStarting; set => m_WarmStarting = value; }

            /// <summary>
            /// Time spent solving impulses.
            /// </summary>
	        public float solveImpulses { readonly get => m_SolveImpulses; set => m_SolveImpulses = value; }

            /// <summary>
            /// Time spent integrating transforms.
            /// </summary>
	        public float integrateTransforms { readonly get => m_IntegrateTransforms; set => m_IntegrateTransforms = value; }

            /// <summary>
            /// Time spent relaxing constraint impulses.
            /// </summary>
	        public float relaxImpulses { readonly get => m_RelaxImpulses; set => m_RelaxImpulses = value; }

            /// <summary>
            /// Time spent applying bounce impulses after the other constraints are solved.
            /// </summary>
	        public float bounceImpulses { readonly get => m_BounceImpulses; set => m_BounceImpulses = value; }

            /// <summary>
            /// Time spent storing impulses.
            /// </summary>
	        public float storeImpulses { readonly get => m_StoreImpulses; set => m_StoreImpulses = value; }

            /// <summary>
            /// Time spent splitting islands because some contacts and/or joints have been removed.
            /// </summary>
	        public float splitIslands { readonly get => m_SplitIslands; set => m_SplitIslands = value; }

            /// <summary>
            /// Time spent updating body transforms.
            /// </summary>
	        public float bodyTransforms { readonly get => m_BodyTransforms; set => m_BodyTransforms = value; }

            /// <summary>
            /// Time spent calculate fast triggers for bodies.
            /// </summary>
            public float fastTriggers { readonly get => m_FastTriggers; set => m_FastTriggers = value; }

            /// <summary>
            /// Time spent generating joint threshold events.
            /// </summary>
            public float jointEvents { readonly get => m_JointEvents; set => m_JointEvents = value; }

            /// <summary>
            /// Time spent generating contact hit events.
            /// </summary>
	        public float hitEvents { readonly get => m_HitEvents; set => m_HitEvents = value; }

            /// <summary>
            /// Time spent refitting the broadphase.
            /// </summary>
	        public float broadphaseUpdates { readonly get => m_BroadphaseUpdates; set => m_BroadphaseUpdates = value; }

            /// <summary>
            /// Time spent solving continuous collision detection.
            /// </summary>
	        public float solveContinuous { readonly get => m_SolveContinuous; set => m_SolveContinuous = value; }

            /// <summary>
            /// Time spent updating islands that need to sleep.
            /// </summary>
	        public float sleepIslands { readonly get => m_SleepIslands; set => m_SleepIslands = value; }

            /// <summary>
            /// Time spent updating triggers.
            /// </summary>
            public float updateTriggers { readonly get => m_UpdateTriggers; set => m_UpdateTriggers = value; }

            /// <summary>
            /// Time spent writing the body poses to the transform system.
            /// </summary>
            public float writeTransforms { readonly get => m_WriteTransforms; set => m_WriteTransforms = value; }

            /// <summary>
            /// Add the specified world profiles together.
            /// </summary>
            /// <param name="profileA">The first world profiles to add.</param>
            /// <param name="profileB">The second world profiles to add.</param>
            /// <returns>The world profiles added together.</returns>
            public static WorldProfile Add(WorldProfile profileA, WorldProfile profileB)
            {
                // Add the counters.
                return new WorldProfile
                {
                    simulationStep = profileA.simulationStep + profileB.simulationStep,
                    contactPairs = profileA.contactPairs + profileB.contactPairs,
                    contactUpdates = profileA.contactUpdates + profileB.contactUpdates,
                    solving = profileA.solving + profileB.solving,
                    solverSetup = profileA.solverSetup + profileB.solverSetup,
                    constraints = profileA.constraints + profileB.constraints,
                    prepareConstraints = profileA.prepareConstraints + profileB.prepareConstraints,
                    integrateVelocities = profileA.integrateVelocities + profileB.integrateVelocities,
                    warmStarting = profileA.warmStarting + profileB.warmStarting,
                    solveImpulses = profileA.solveImpulses + profileB.solveImpulses,
                    integrateTransforms = profileA.integrateTransforms + profileB.integrateTransforms,
                    relaxImpulses = profileA.relaxImpulses + profileB.relaxImpulses,
                    bounceImpulses = profileA.bounceImpulses + profileB.bounceImpulses,
                    storeImpulses = profileA.storeImpulses + profileB.storeImpulses,
                    splitIslands = profileA.splitIslands + profileB.splitIslands,
                    bodyTransforms = profileA.bodyTransforms + profileB.bodyTransforms,
                    fastTriggers = profileA.fastTriggers + profileB.fastTriggers,
                    jointEvents = profileA.jointEvents + profileB.jointEvents,
                    hitEvents = profileA.hitEvents + profileB.hitEvents,
                    broadphaseUpdates = profileA.broadphaseUpdates + profileB.broadphaseUpdates,
                    solveContinuous = profileA.solveContinuous + profileB.solveContinuous,
                    sleepIslands = profileA.sleepIslands + profileB.sleepIslands,
                    updateTriggers = profileA.updateTriggers + profileB.updateTriggers,
                    writeTransforms = profileA.writeTransforms + profileB.writeTransforms
                };
            }

            /// <summary>
            /// Find the maximum values the specified world profiles.
            /// </summary>
            /// <param name="profileA">The first world profile to find the maximum of.</param>
            /// <param name="profileB">The second world profile to find the maximum of.</param>
            /// <returns>The maximum values from both world profile.</returns>
            public static WorldProfile Maximum(WorldProfile profileA, WorldProfile profileB)
            {
                return new WorldProfile
                {
                    simulationStep = Mathf.Max(profileA.simulationStep, profileB.simulationStep),
                    contactPairs = Mathf.Max(profileA.contactPairs, profileB.contactPairs),
                    contactUpdates = Mathf.Max(profileA.contactUpdates, profileB.contactUpdates),
                    solving = Mathf.Max(profileA.solving, profileB.solving),
                    solverSetup = Mathf.Max(profileA.solverSetup, profileB.solverSetup),
                    constraints = Mathf.Max(profileA.constraints, profileB.constraints),
                    prepareConstraints = Mathf.Max(profileA.prepareConstraints, profileB.prepareConstraints),
                    integrateVelocities = Mathf.Max(profileA.integrateVelocities, profileB.integrateVelocities),
                    warmStarting = Mathf.Max(profileA.warmStarting, profileB.warmStarting),
                    solveImpulses = Mathf.Max(profileA.solveImpulses, profileB.solveImpulses),
                    integrateTransforms = Mathf.Max(profileA.integrateTransforms, profileB.integrateTransforms),
                    relaxImpulses = Mathf.Max(profileA.relaxImpulses, profileB.relaxImpulses),
                    bounceImpulses = Mathf.Max(profileA.bounceImpulses, profileB.bounceImpulses),
                    storeImpulses = Mathf.Max(profileA.storeImpulses, profileB.storeImpulses),
                    splitIslands = Mathf.Max(profileA.splitIslands, profileB.splitIslands),
                    bodyTransforms = Mathf.Max(profileA.bodyTransforms, profileB.bodyTransforms),
                    fastTriggers = Mathf.Max(profileA.fastTriggers, profileB.fastTriggers),
                    jointEvents = Mathf.Max(profileA.jointEvents, profileB.jointEvents),
                    hitEvents = Mathf.Max(profileA.hitEvents, profileB.hitEvents),
                    broadphaseUpdates = Mathf.Max(profileA.broadphaseUpdates, profileB.broadphaseUpdates),
                    solveContinuous = Mathf.Max(profileA.solveContinuous, profileB.solveContinuous),
                    sleepIslands = Mathf.Max(profileA.sleepIslands, profileB.sleepIslands),
                    updateTriggers = Mathf.Max(profileA.updateTriggers, profileB.updateTriggers),
                    writeTransforms = Mathf.Max(profileA.writeTransforms, profileB.writeTransforms)
                };
            }

            /// <undoc/>
            public override readonly string ToString() => base.ToString();

            #region Internal

	        [SerializeField] float m_SimulationStep;
	        [SerializeField] float m_ContactPairs;
	        [SerializeField] float m_ContactUpdates;
	        [SerializeField] float m_Solving;
	        [SerializeField] float m_PrepareStages;
	        [SerializeField] float m_SolveConstraints;
	        [SerializeField] float m_PrepareConstraints;
	        [SerializeField] float m_IntegrateVelocities;
	        [SerializeField] float m_WarmStarting;
	        [SerializeField] float m_SolveImpulses;
	        [SerializeField] float m_IntegrateTransforms;
	        [SerializeField] float m_RelaxImpulses;
	        [SerializeField] float m_BounceImpulses;
	        [SerializeField] float m_StoreImpulses;
	        [SerializeField] float m_SplitIslands;
	        [SerializeField] float m_BodyTransforms;
            [SerializeField] float m_FastTriggers;
            [SerializeField] float m_JointEvents;
	        [SerializeField] float m_HitEvents;
	        [SerializeField] float m_BroadphaseUpdates;
	        [SerializeField] float m_SolveContinuous;
	        [SerializeField] float m_SleepIslands;
            [SerializeField] float m_UpdateTriggers;
            [SerializeField] float m_WriteTransforms;

            #endregion
        }

        /// <summary>
        /// Get the number of awake bodies in the world.
        /// </summary>
        public readonly int awakeBodyCount => PhysicsWorld_GetAwakeBodyCount(this);

        /// <summary>
        /// Get the number of distinct callback targets held by the bodies, chains, shapes and joints in the world.
        /// Objects that share the same callback target object count it once, however many of them there are.
        /// </summary>
        /// <remarks>
        /// See <see cref="PhysicsBody.callbackTarget"/>, <see cref="PhysicsChain.callbackTarget"/>, <see cref="PhysicsShape.callbackTarget"/> and <see cref="PhysicsJoint.callbackTarget"/>.
        /// A callback target set on a shape or joint that is destroyed along with its body, or on a chain segment destroyed along with its chain, can still be counted until the world reuses that object's handle or the world is destroyed.
        /// </remarks>
        public readonly int callbackTargetCount => PhysicsWorld_GetCallbackTargetCount(this);

        /// <summary>
        /// Get the world counters.
        /// </summary>
        public readonly WorldCounters counters => PhysicsWorld_GetCounters(this);

        /// <summary>
        /// Get the bounding box that encloses all the shapes in the world.
        /// </summary>
        public readonly PhysicsAABB bounds => PhysicsWorld_GetBounds(this);

        /// <summary>
        /// Get the world counters, summed for all the active worlds.
        /// </summary>
        public static WorldCounters globalCounters => PhysicsWorld_GetGlobalCounters();

        /// <summary>
        /// Get the world timing profile.
        /// </summary>
        public readonly WorldProfile profile => PhysicsWorld_GetProfile(this);

        /// <summary>
        /// Get the world timing profile, summed for all the active worlds.
        /// </summary>
        public static WorldProfile globalProfile => PhysicsWorld_GetGlobalProfile();

        /// <summary>
        /// Get the current world capacities reached since the world was created.
        /// This reflects the peak object counts and can be used to presize a <see cref="PhysicsWorldDefinition.capacity"/> for similar worlds.
        /// Peaks are not capped, so a peak above <see cref="WorldCapacity.MaxCapacity"/> is clamped to it when used to presize another world.
        /// </summary>
        /// <remarks>
        /// See <see cref="PhysicsWorldDefinition.capacity"/>.
        /// </remarks>
        public readonly WorldCapacity capacity => PhysicsWorld_GetMaxCapacity(this);

        #endregion

        #region Drawing

        /// <summary>
        /// Draw Options limits what gets drawn to a broad selection.
        /// </summary>
        [Flags]
        public enum DrawOptions
        {
            /// <summary>
            /// No drawing.
            /// </summary>
            Off = 0,

            /// <summary>
            /// Draw the bodies that have selected drawing enabled.
            /// </summary>
            /// <remarks>
            /// Enable selected drawing per body with <see cref="PhysicsBody.selectedDrawing"/>.
            /// This option only controls whether those bodies are drawn. It never changes the property itself.
            /// </remarks>
            SelectedBodies = 1 << 0,

            /// <summary>
            /// Draw the shapes that have selected drawing enabled.
            /// </summary>
            /// <remarks>
            /// Enable selected drawing per shape with <see cref="PhysicsShape.selectedDrawing"/>.
            /// This option only controls whether those shapes are drawn. It never changes the property itself.
            /// </remarks>
            SelectedShapes = 1 << 1,

            /// <summary>
            /// Draw the bounds of the shapes that have selected drawing enabled.
            /// </summary>
            /// <remarks>
            /// Enable selected drawing per shape with <see cref="PhysicsShape.selectedDrawing"/>.
            /// This option only controls whether those shapes' bounds are drawn. It never changes the property itself.
            /// </remarks>
            SelectedShapeBounds = 1 << 2,

            /// <summary>
            /// Draw the joints that have selected drawing enabled.
            /// </summary>
            /// <remarks>
            /// Enable selected drawing per joint with <see cref="PhysicsJoint.selectedDrawing"/>.
            /// This option only controls whether those joints are drawn. It never changes the property itself.
            /// </remarks>
            SelectedJoints = 1 << 3,

            /// <summary>
            /// Draw all bodies in the world.
            /// </summary>
            AllBodies = 1 << 4,

            /// <summary>
            /// Draw all the shapes in the world.
            /// </summary>
            AllShapes = 1 << 5,

            /// <summary>
            /// Draw all the shape bounds in the world.
            /// </summary>
            AllShapeBounds = 1 << 6,

            /// <summary>
            /// Draw all the joints in the world.
            /// </summary>
            AllJoints = 1 << 7,

            /// <summary>
            /// Draw all the contact points in the world.
            /// </summary>
            AllContactPoints = 1 << 8,

            /// <summary>
            /// Draw all the contact normals in the world.
            /// </summary>
            AllContactNormal = 1 << 9,

            /// <summary>
            /// Draw all the contact forces in the world.
            /// </summary>
            [EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
            [Obsolete("Enum member DrawOptions.AllContactImpulse is deprecated. Use DrawOptions.AllContactForces (UnityUpgradable) -> AllContactForces", false)]
            AllContactImpulse = 1 << 10,

            /// <summary>
            /// Draw all the contact forces in the world.
            /// </summary>
            AllContactForces = 1 << 10,

            /// <summary>
            /// Draw all the contact friction (tangent) in the world.
            /// </summary>
            AllContactFriction = 1 << 11,

            /// <summary>
            /// Draw all the custom drawing.
            /// 
            /// NOTE: This is only used in a player build as custom drawing is permanently enabled in the Unity Editor.
            /// </summary>
            AllCustom = 1 << 12,

            /// <summary>
            /// Draw all the solver islands in the world.
            /// </summary>
            AllSolverIslands = 1 << 13,

            /// <summary>
            /// The default drawing when drawing all. Draw all the shapes, joints and custom drawing in the world.
            /// </summary>
            DefaultAll = AllShapes | AllJoints | AllCustom,

            /// <summary>
            /// The default drawing when drawing selections. Draw selected shapes, joints and custom drawing in the world.
            /// </summary>
            DefaultSelected = SelectedShapes | SelectedJoints | AllCustom
        }

        /// <summary>
        /// Controls how shape geometry is filled when drawing.
        /// </summary>
        [Flags]
        public enum DrawFillOptions : int
        {
            /// <summary>
            /// The interior of the area is drawn.
            /// </summary>
            Interior = 1 << 0,

            /// <summary>
            /// The outline of the area is drawn.
            /// </summary>
            Outline = 1 << 1,

            /// <summary>
            /// The orientation of the area is drawn (if applicable). This is only drawn if the Outline is drawn.
            /// </summary>
            Orientation = 1 << 2,

            /// <summary>
            /// A combination drawn of:
            /// 
            ///- <see cref="PhysicsWorld.DrawFillOptions.Interior"/>
            ///- <see cref="PhysicsWorld.DrawFillOptions.Outline"/>
            ///- <see cref="PhysicsWorld.DrawFillOptions.Orientation"/>
            /// </summary>
            All = Interior | Outline | Orientation,
        }

        /// <summary>
        /// The draw results retrieved from the world.
        /// You must immediately extract what information you need and not directly reference the returned data as it will be cleared immediately after being provided.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        public readonly struct DrawResults
        {
            internal readonly PhysicsBuffer m_PolygonGeometryElements;
            internal readonly PhysicsBuffer m_CircleGeometryElements;
            internal readonly PhysicsBuffer m_CapsuleGeometryElements;
            internal readonly PhysicsBuffer m_LineElements;
            internal readonly PhysicsBuffer m_PointElements;

            // The safety handle shared by every array read from the draw results while they are being sent, so arrays kept afterwards throw when used.
            [NoAutoStaticsCleanup] static AtomicSafetyHandle s_SafetyHandle; // created and released around every send of the draw results, safe to persist across a code reload

            // Create the shared safety handle before the draw results are sent.
            internal static void CreateSafetyHandle()
            {
                s_SafetyHandle = AtomicSafetyHandle.Create();
            }

            // Release the shared safety handle after the draw results are sent, invalidating every array read from them.
            // Any job still using those arrays is completed first, as the draw results memory is cleared once the send finishes.
            internal static void ReleaseSafetyHandle()
            {
                AtomicSafetyHandle.EnforceAllBufferJobsHaveCompletedAndRelease(s_SafetyHandle);
            }

            // Wrap draw results memory in an array that does not own it and uses the shared safety handle.
            static unsafe NativeArray<T> ToNativeArray<T>(PhysicsBuffer physicsBuffer) where T : struct
            {
                if (physicsBuffer.isEmpty)
                    return default;

                var nativeArray = NativeArrayUnsafeUtility.ConvertExistingDataToNativeArray<T>(physicsBuffer.buffer.ToPointer(), physicsBuffer.size, Allocator.None);

                NativeArrayUnsafeUtility.SetAtomicSafetyHandle(ref nativeArray, s_SafetyHandle);
                return nativeArray;
            }

            /// <undoc/>
            public override readonly string ToString() => $"PolygonGeometry:{m_PolygonGeometryElements}, CircleGeometry:{m_CircleGeometryElements}, CapsuleGeometry:{m_CapsuleGeometryElements}, Line:{m_LineElements}, Point: {m_PointElements}";

            /// <summary>
            /// Get if the draw results are valid i.e. they contain any data at all.
            /// </summary>
            public bool isValid =>
                m_PolygonGeometryElements.isValid ||
                m_CircleGeometryElements.isValid ||
                m_CapsuleGeometryElements.isValid ||
                m_LineElements.isValid ||
                m_PointElements.isValid;

            /// <summary>
            /// A Polygon Geometry Element.
            /// </summary>
            [StructLayout(LayoutKind.Sequential)]
            public readonly struct PolygonGeometryElement
            {
                /// <summary>
                /// The transform of the polygon element.
                /// </summary>
                public readonly PhysicsTransform transform;

                /// <summary>
                /// The point #0 of the polygon element.
                /// </summary>
                public readonly Vector2 p0;

                /// <summary>
                /// The point #1 of the polygon element.
                /// </summary>
                public readonly Vector2 p1;

                /// <summary>
                /// The point #2 of the polygon element.
                /// </summary>
                public readonly Vector2 p2;

                /// <summary>
                /// The point #3 of the polygon element.
                /// </summary>
                public readonly Vector2 p3;

                /// <summary>
                /// The point #4 of the polygon element.
                /// </summary>
                public readonly Vector2 p4;

                /// <summary>
                /// The point #5 of the polygon element.
                /// </summary>
                public readonly Vector2 p5;

                /// <summary>
                /// The point #6 of the polygon element.
                /// </summary>
                public readonly Vector2 p6;

                /// <summary>
                /// The point #7 of the polygon element.
                /// </summary>
                public readonly Vector2 p7;

                /// <summary>
                /// The number of points in the polygon element.
                /// </summary>
                public readonly int count;

                /// <summary>
                /// The radius of the polygon element.
                /// </summary>
                public readonly float radius;

                /// <summary>
                /// The depth of the element.
                /// </summary>
                public readonly float elementDepth;

                /// <summary>
                /// How the geometry element is filled with the color.
                /// See <see cref="PhysicsWorld.DrawFillOptions"/>.
                /// </summary>
                public readonly DrawFillOptions drawFillOptions;

                /// <summary>
                /// The color of the polygon element.
                /// </summary>
                public readonly Color color;

                /// <summary>
                /// The data size of the polygon element.
                /// This can be useful in understanding the memory stride in a <see cref="ComputeBuffer"/> or other structure.
                /// </summary>
                /// <returns>The size in bytes.</returns>
                public static int Size()
                {
                    return sizeof(float) * 4 +      // Transform
                            sizeof(float) * 2 * 8 + // p0-p7
                            sizeof(int) +           // count
                            sizeof(float) +         // radius
                            sizeof(float) +         // element depth
                            sizeof(int) +           // drawFillOptions
                            sizeof(float) * 4;      // color
                }
            }

            /// <summary>
            /// A Circle Geometry Element.
            /// </summary>
            [StructLayout(LayoutKind.Sequential)]
            public readonly struct CircleGeometryElement
            {
                /// <summary>
                /// The transform of the circle element.
                /// </summary>
                public readonly PhysicsTransform transform;

                /// <summary>
                /// The radius of the circle element.
                /// </summary>
                public readonly float radius;

                /// <summary>
                /// The depth of the element.
                /// </summary>
                public readonly float elementDepth;

                /// <summary>
                /// How the geometry element is filled with the color.
                /// See <see cref="PhysicsWorld.DrawFillOptions"/>.
                /// </summary>
                public readonly DrawFillOptions drawFillOptions;

                /// <summary>
                /// The color of the circle element.
                /// </summary>
                public readonly Color color;

                /// <summary>
                /// The data size of the circle element.
                /// This can be useful in understanding the memory stride in a <see cref="ComputeBuffer"/> or other structure.
                /// </summary>
                /// <returns>The size in bytes.</returns>
                public static int Size()
                {
                    return sizeof(float) * 4 +  // Transform
                            sizeof(float) +     // radius
                            sizeof(float) +     // element depth
                            sizeof(int) +       // drawFillOptions
                            sizeof(float) * 4;  // color
                }
            };

            /// <summary>
            /// A Capsule Geometry Element.
            /// </summary>
            [StructLayout(LayoutKind.Sequential)]
            public readonly struct CapsuleGeometryElement
            {
                /// <summary>
                /// The transform of the capsule element.
                /// </summary>
                public readonly PhysicsTransform transform;

                /// <summary>
                /// The radius of the capsule element.
                /// </summary>
                public readonly float radius;

                /// <summary>
                /// The length of the capsule element.
                /// </summary>
                public readonly float length;

                /// <summary>
                /// The depth of the element.
                /// </summary>
                public readonly float elementDepth;

                /// <summary>
                /// How the geometry element is filled with the color.
                /// See <see cref="PhysicsWorld.DrawFillOptions"/>.
                /// </summary>
                public readonly DrawFillOptions drawFillOptions;

                /// <summary>
                /// The color of the capsule element.
                /// </summary>
                public readonly Color color;

                /// <summary>
                /// The data size of the capsule element.
                /// This can be useful in understanding the memory stride in a <see cref="ComputeBuffer"/> or other structure.
                /// </summary>
                /// <returns>The size in bytes.</returns>
                public static int Size()
                {
                    return sizeof(float) * 4 +  // Transform
                            sizeof(float) +     // radius
                            sizeof(float) +     // length
                            sizeof(float) +     // element depth
                            sizeof(int) +       // drawFillOptions
                            sizeof(float) * 4;  // color
                }
            };

            /// <summary>
            /// A Line Element.
            /// </summary>
            [StructLayout(LayoutKind.Sequential)]
            public readonly struct LineElement
            {
                /// <summary>
                /// The transform of the line element.
                /// </summary>
                public readonly PhysicsTransform transform;

                /// <summary>
                /// The length of the line element.
                /// </summary>
                public readonly float length;

                /// <summary>
                /// The depth of the element.
                /// </summary>
                public readonly float elementDepth;

                /// <summary>
                /// The color of the line element.
                /// </summary>
                public readonly Color color;

                /// <summary>
                /// The data size of the line element.
                /// This can be useful in understanding the memory stride in a <see cref="ComputeBuffer"/> or other structure.
                /// </summary>
                /// <returns>The size in bytes.</returns>
                public static int Size()
                {
                    return sizeof(float) * 4 +  // Transform
                            sizeof(float) +     // length
                            sizeof(float) +     // element depth
                            sizeof(float) * 4;  // color
                }
            };

            /// <summary>
            /// A Point Element.
            /// </summary>
            [StructLayout(LayoutKind.Sequential)]
            public readonly struct PointElement
            {
                /// <summary>
                /// The position of the point element.
                /// </summary>
                public readonly Vector2 position;

                /// <summary>
                /// The radius of the point element (in pixels).
                /// </summary>
                public readonly float radius;

                /// <summary>
                /// The depth of the element.
                /// </summary>
                public readonly float elementDepth;

                /// <summary>
                /// The color of the point element.
                /// </summary>
                public readonly Color color;

                /// <summary>
                /// The data size of the point element.
                /// This can be useful in understanding the memory stride in a <see cref="ComputeBuffer"/> or other structure.
                /// </summary>
                /// <returns>The size in bytes.</returns>
                public static int Size()
                {
                    return sizeof(float) * 2 +  // position
                            sizeof(float) +     // radius
                            sizeof(float) +     // element depth
                            sizeof(float) * 4;  // color
                }
            };

            /// <summary>
            /// Retrieve the Polygon Geometry Elements.
            /// Any new <see cref="PhysicsWorld"/> drawing will invalidate this data so referring to this data afterwards may cause an unavoidable crash!
            /// You must immediately extract what information you need and not directly reference the returned data as it will be cleared immediately after being provided.
            /// </summary>
            public readonly NativeArray<PolygonGeometryElement> polygonGeometryArray => ToNativeArray<PolygonGeometryElement>(m_PolygonGeometryElements);

            /// <summary>
            /// Retrieve the Circle Geometry Elements.
            /// Any new <see cref="PhysicsWorld"/> drawing will invalidate this data so referring to this data afterwards may cause an unavoidable crash!
            /// You must immediately extract what information you need and not directly reference the returned data as it will be cleared immediately after being provided.
            /// </summary>
            public readonly NativeArray<CircleGeometryElement> circleGeometryArray => ToNativeArray<CircleGeometryElement>(m_CircleGeometryElements);

            /// <summary>
            /// Retrieve the Capsule Geometry Element.
            /// Any new <see cref="PhysicsWorld"/> drawing will invalidate this data so referring to this data afterwards may cause an unavoidable crash!
            /// You must immediately extract what information you need and not directly reference the returned data as it will be cleared immediately after being provided.
            /// </summary>
            public readonly NativeArray<CapsuleGeometryElement> capsuleGeometryArray => ToNativeArray<CapsuleGeometryElement>(m_CapsuleGeometryElements);

            /// <summary>
            /// Retrieve the Line Elements.
            /// Any new <see cref="PhysicsWorld"/> drawing will invalidate this data so referring to this data afterwards may cause an unavoidable crash!
            /// You must immediately extract what information you need and not directly reference the returned data as it will be cleared immediately after being provided.
            /// </summary>
            public readonly NativeArray<LineElement> lineArray => ToNativeArray<LineElement>(m_LineElements);

            /// <summary>
            /// Retrieve the Point Elements.
            /// Any new <see cref="PhysicsWorld"/> drawing will invalidate this data so referring to this data afterwards may cause an unavoidable crash!
            /// You must immediately extract what information you need and not directly reference the returned data as it will be cleared immediately after being provided.
            /// </summary>
            public readonly NativeArray<PointElement> pointArray => ToNativeArray<PointElement>(m_PointElements);

            /// <summary>
            /// Retrieve the Polygon Geometry Elements.
            /// Any new <see cref="PhysicsWorld"/> drawing will invalidate this data so referring to this data afterwards may cause an unavoidable crash!
            /// You must immediately extract what information you need and not directly reference the returned data as it will be cleared immediately after being provided.
            /// </summary>
            public readonly Span<PolygonGeometryElement> polygonGeometrySpan => m_PolygonGeometryElements.ToSpan<PolygonGeometryElement>();

            /// <summary>
            /// Retrieve the Circle Geometry Elements.
            /// Any new <see cref="PhysicsWorld"/> drawing will invalidate this data so referring to this data afterwards may cause an unavoidable crash!
            /// You must immediately extract what information you need and not directly reference the returned data as it will be cleared immediately after being provided.
            /// </summary>
            public readonly Span<CircleGeometryElement> circleGeometrySpan => m_CircleGeometryElements.ToSpan<CircleGeometryElement>();

            /// <summary>
            /// Retrieve the Capsule Geometry Elements.
            /// Any new <see cref="PhysicsWorld"/> drawing will invalidate this data so referring to this data afterwards may cause an unavoidable crash!
            /// You must immediately extract what information you need and not directly reference the returned data as it will be cleared immediately after being provided.
            /// </summary>
            public readonly Span<CapsuleGeometryElement> capsuleGeometrySpan => m_CapsuleGeometryElements.ToSpan<CapsuleGeometryElement>();

            /// <summary>
            /// Retrieve the Line Elements.
            /// Any new <see cref="PhysicsWorld"/> drawing will invalidate this data so referring to this data afterwards may cause an unavoidable crash!
            /// You must immediately extract what information you need and not directly reference the returned data as it will be cleared immediately after being provided.
            /// </summary>
            public readonly Span<LineElement> lineSpan => m_LineElements.ToSpan<LineElement>();

            /// <summary>
            /// Retrieve the Point Elements.
            /// Any new <see cref="PhysicsWorld"/> drawing will invalidate this data so referring to this data afterwards may cause an unavoidable crash!
            /// You must immediately extract what information you need and not directly reference the returned data as it will be cleared immediately after being provided.
            /// </summary>
            public readonly Span<PointElement> pointSpan => m_PointElements.ToSpan<PointElement>();
        }

        /// <summary>
        /// The colors used to draw <see cref="PhysicsBody"/>, <see cref="PhysicsShape"/>, <see cref="PhysicsJoint"/> etc.
        /// </summary>
        [Serializable]
        [StructLayout(LayoutKind.Sequential)]
        public struct DrawColors
        {
            /// <summary>
            /// The X component of the Transform axis.
            /// </summary>
            public Color transformAxisX;

            /// <summary>
            /// The Y component of the Transform axis.
            /// </summary>
            public Color transformAxisY;

            /// <summary>
            /// A shape that is attached to a dynamic body with zero mass.
            /// </summary>
            public Color bodyBad;

            /// <summary>
            /// A shape that is attached to a disabled body.
            /// </summary>
            public Color bodyDisabled;

            /// <summary>
            /// A shape that is attached to an awake body.
            /// </summary>
            public Color bodyAwake;

            /// <summary>
            /// A shape that is attached to a body with a Static body type.
            /// </summary>
            public Color bodyStatic;

            /// <summary>
            /// A shape that is attached to a body with a Kinematic body type.
            /// </summary>
            public Color bodyKinematic;

            /// <summary>
            /// A shape that is attached to a body that had a time-of-impact event.
            /// </summary>
            public Color bodyTimeOfImpactEvent;

            /// <summary>
            /// A shape that is attached to a body that is awake and has fast collisions allowed.
            /// </summary>
            public Color bodyFastCollisions;

            /// <summary>
            /// A shape that is attached to a body that is currently moving fast.
            /// </summary>
            public Color bodyMovingFast;

            /// <summary>
            /// A shape that is attached to a body that is currently having its speed capped.
            /// </summary>
            public Color bodySpeedCapped;

            /// <summary>
            /// A shape that is marked as a trigger.
            /// </summary>
            public Color shapeTrigger;

            /// <summary>
            /// The default color used when no other shape state is indicated.
            /// </summary>
            public Color shapeOther;

            /// <summary>
            /// The shape bounds.
            /// </summary>
            public Color shapeBounds;

            /// <summary>
            /// The line connecting the anchors of a joint.
            /// </summary>
            public Color jointLine;

            /// <summary>
            /// The anchor points of a joint.
            /// </summary>
            public Color jointAnchor;

            /// <summary>
            /// The spring target of a joint.
            /// </summary>
            public Color jointSpring;

            /// <summary>
            /// A contact that is speculative.
            /// </summary>
            public Color contactSpeculative;

            /// <summary>
            /// A contact that was added during the last simulation step.
            /// </summary>
            public Color contactAdded;

            /// <summary>
            /// A contact that already existed at the start of the last simulation step.
            /// </summary>
            public Color contactPersisted;

            /// <summary>
            /// A contact normal.
            /// </summary>
            public Color contactNormal;

            /// <summary>
            /// The contact impulse being applied.
            /// </summary>
            public Color contactImpulse;

            /// <summary>
            /// The contact friction being applied.
            /// </summary>
            public Color contactFriction;

            /// <summary>
            /// A solver island region.
            /// </summary>
            public Color solverIsland;

            /// <summary>
            /// A collection of constraint graph colors.
            /// </summary>
            readonly ConstraintGraphArray m_ConstraintGraph;

            /// <undoc/>
            [StructLayout(LayoutKind.Sequential)]
            struct ConstraintGraphArray
            {
                /// <undoc/>
                public Color graphConstraint0;

                /// <undoc/>
                public Color graphConstraint1;

                /// <undoc/>
                public Color graphConstraint2;

                /// <undoc/>
                public Color graphConstraint3;

                /// <undoc/>
                public Color graphConstraint4;

                /// <undoc/>
                public Color graphConstraint5;

                /// <undoc/>
                public Color graphConstraint6;

                /// <undoc/>
                public Color graphConstraint7;

                /// <undoc/>
                public Color graphConstraint8;

                /// <undoc/>
                public Color graphConstraint9;

                /// <undoc/>
                public Color graphConstraint10;

                /// <undoc/>
                public Color graphConstraint11;

                /// <undoc/>
                public Color graphConstraint12;

                /// <undoc/>
                public Color graphConstraint13;

                /// <undoc/>
                public Color graphConstraint14;

                /// <undoc/>
                public Color graphConstraint15;

                /// <undoc/>
                public Color graphConstraint16;

                /// <undoc/>
                public Color graphConstraint17;

                /// <undoc/>
                public Color graphConstraint18;

                /// <undoc/>
                public Color graphConstraint19;

                /// <undoc/>
                public Color graphConstraint20;

                /// <undoc/>
                public Color graphConstraint21;

                /// <undoc/>
                public Color graphConstraint22;

                /// <undoc/>
                public Color graphConstraint23;

                /// <summary>
                /// Accessor for the graph array.
                /// </summary>
                /// <param name="index">The index to access.</param>
                /// <returns>The array index value.</returns>
                /// <exception cref="System.IndexOutOfRangeException">Thrown if the index is not in the range [0, <see cref="PhysicsConstants.SolverGraphColorCount"/> -1].</exception>
                public unsafe ref Color this[int index]
                {
                    [MethodImpl(MethodImplOptions.AggressiveInlining)]
                    get
                    {
                        if (index >= 0 && index < PhysicsConstants.SolverGraphColorCount)
                        {
                            fixed (Color* pThis = &graphConstraint0)
                            {
                                return ref pThis[index];
                            }
                        }

                        throw new IndexOutOfRangeException($"{index} must be in the range [0, {PhysicsConstants.SolverGraphColorCount - 1}]");
                    }
                }
            }
        };

        /// <undoc/>
        [Serializable]
        [StructLayout(LayoutKind.Sequential)]
        internal struct DrawOverrides
        {
            // The Editor draw override values sent to native, matching the native DrawOverrides field for field.
            // The override bits are held as an int so this module has no dependency on the editor type that names them.
            [SerializeField] internal int m_OverrideOptions;
            [SerializeField] internal DrawOptions m_DrawOptions;
            [SerializeField] internal DrawFillOptions m_DrawFillOptions;
            [SerializeField] internal DrawContactType m_DrawContactType;
            [SerializeField] internal IgnoreFilter m_DrawFilter;
            [SerializeField] internal DrawTarget m_DrawTarget;
            [SerializeField] internal float m_DrawThickness;
            [SerializeField] internal float m_DrawFillAlpha;
            [SerializeField] internal float m_DrawPointScale;
            [SerializeField] internal float m_DrawNormalScale;
            [SerializeField] internal float m_DrawForceScale;
            [SerializeField] internal bool m_DrawAtTransform;
            [SerializeField] internal DrawColors m_DrawColors;
        }

        /// <summary>
        /// Limits what gets drawn to a broad selection.
        /// See <see cref="PhysicsWorld.DrawOptions"/>.
        /// </summary>
        public readonly DrawOptions drawOptions { get => PhysicsWorld_GetDrawOptions(this); set => PhysicsWorld_SetDrawOptions(this, value); }

        /// <summary>
        /// Controls how shape geometry is filled when drawing.
        /// See <see cref="PhysicsWorld.DrawFillOptions"/>.
        /// </summary>
        public readonly DrawFillOptions drawFillOptions { get => PhysicsWorld_GetDrawFillOptions(this); set => PhysicsWorld_SetDrawFillOptions(this, value); }

        /// <summary>
        /// Limits what gets drawn to a narrow selection.
        /// This only affects <see cref="PhysicsWorld.DrawOptions"/> that are drawing all bodies, shapes etc.
        /// It does not affect selected elements or custom drawing.
        /// See <see cref="PhysicsWorld.IgnoreFilter"/>.
        /// </summary>
        public readonly IgnoreFilter drawFilter { get => PhysicsWorld_GetDrawFilter(this); set => PhysicsWorld_SetDrawFilter(this, value); }

        /// <summary>
        /// Controls which Unity editor views this world is drawn into (Scene view, Game view or both).
        /// This only filters the built-in viewport rendering; it does not control whether drawing occurs at all.
        /// See <see cref="PhysicsWorldDefinition.drawTarget"/>.
        /// </summary>
        public readonly DrawTarget drawTarget { get => PhysicsWorld_GetDrawTarget(this); set => PhysicsWorld_SetDrawTarget(this, value); }

        /// <summary>
        /// Controls the draw thickness (outline and orientation).
        /// </summary>
        public readonly float drawThickness { get => PhysicsWorld_GetDrawThickness(this); set => PhysicsWorld_SetDrawThickness(this, value); }

        /// <summary>
        /// Controls the draw fill alpha. This is used to scale the interior fill alpha and is only used when <see cref="PhysicsWorld.DrawFillOptions.Outline"/> is used so that the interior color can be distinguished from the outline color by transparency.
        /// </summary>
        public readonly float drawFillAlpha { get => PhysicsWorld_GetDrawFillAlpha(this); set => PhysicsWorld_SetDrawFillAlpha(this, value); }

        /// <summary>
        /// Controls the draw point scale used when drawing points.
        /// </summary>
        public readonly float drawPointScale { get => PhysicsWorld_GetDrawPointScale(this); set => PhysicsWorld_SetDrawPointScale(this, value); }

        /// <summary>
        /// Controls the joint contact normal scale used when drawing contact normals.
        /// </summary>
        public readonly float drawNormalScale { get => PhysicsWorld_GetDrawNormalScale(this); set => PhysicsWorld_SetDrawNormalScale(this, value); }

        /// <summary>
        /// Controls the joint contact force scale used when drawing contact forces.
        /// </summary>
        public readonly float drawForceScale { get => PhysicsWorld_GetDrawForceScale(this); set => PhysicsWorld_SetDrawForceScale(this, value); }

        /// <summary>
        /// Controls what colors are used to draw <see cref="PhysicsBody"/>, <see cref="PhysicsShape"/>, <see cref="PhysicsJoint"/> etc.
        /// </summary>
        public readonly DrawColors drawColors { get => PhysicsWorld_GetDrawColors(this); set => PhysicsWorld_SetDrawColors(this, value); }

        /// <summary>
        /// Controls the <see cref="PhysicsWorld.DrawContactType"/> used when drawing contact points.
        /// </summary>
        public readonly DrawContactType drawContactType { get => PhysicsWorld_GetDrawContactType(this); set => PhysicsWorld_SetDrawContactType(this, value);  }

        /// <summary>
        /// Controls the relative order this world is drawn in across all worlds.
        /// Worlds with a lower draw order are drawn first, so worlds with a higher draw order are drawn on top.
        /// See <see cref="PhysicsWorldDefinition.drawOrder"/>.
        /// </summary>
        public readonly int drawOrder { get => PhysicsWorld_GetDrawOrder(this); set => PhysicsWorld_SetDrawOrder(this, value); }

        /// <summary>
        /// Draws a body, its shapes and its joints at its assigned Transform's current world pose instead of its
        /// simulated physics pose, whenever that body is writing its pose to the Transform.
        /// Turning this on costs extra computation for every body drawn, and what gets drawn is no longer a picture
        /// of the simulation: shapes can appear to be touching, overlapping, or separated from each other when the
        /// simulation itself says otherwise.
        /// </summary>
        /// <remarks>
        /// Only affects a body whose write mode produces a pose that can differ from the simulated one,
        /// <see cref="PhysicsBody.TransformWriteMode.Interpolate"/> or <see cref="PhysicsBody.TransformWriteMode.Extrapolate"/>.
        /// A body left at <see cref="PhysicsBody.TransformWriteMode.Current"/> or <see cref="PhysicsBody.TransformWriteMode.Off"/>
        /// keeps drawing from its simulated pose either way. See <see cref="PhysicsBody.transformWriteMode"/>.
        /// </remarks>
        public readonly bool drawAtTransform { get => PhysicsWorld_GetDrawAtTransform(this); set => PhysicsWorld_SetDrawAtTransform(this, value); }

        /// <summary>
        /// Controls whether this world's custom draw is automatically cleared each frame.
        /// When enabled (the default), custom draw elements with a lifetime of zero are cleared each frame so they must be submitted every frame to remain visible.
        /// When disabled, custom draw is retained until <see cref="PhysicsWorld.ClearDraw"/> is called, so it persists across frames and repaints without being resubmitted.
        /// </summary>
        public readonly bool autoClearCustom { get => PhysicsWorld_GetAutoClearCustom(this); set => PhysicsWorld_SetAutoClearCustom(this, value); }

        /// <summary>
        /// The depth that custom drawing is drawn at when it is not tied to a body, in world space, along the axis perpendicular to the transform plane.
        /// </summary>
        /// <remarks>
        /// Custom drawing of geometry, points and lines has no body to take a depth from, so it is drawn at this depth.
        /// Set the depth before performing the custom drawing it applies to.
        /// The depth axis is Z for <see cref="PhysicsWorld.TransformPlane.XY"/>, Y for <see cref="PhysicsWorld.TransformPlane.XZ"/> and X for <see cref="PhysicsWorld.TransformPlane.ZY"/>.
        /// Drawing that belongs to a body, such as a body, shape or joint being drawn by the world, uses the depth of that body instead.
        /// See <see cref="PhysicsBody.drawDepth"/>.
        /// A value that is not finite is rejected and leaves the depth unchanged.
        /// The depth stays as set until it is changed or <see cref="PhysicsWorld.ClearDraw"/> is called, which resets it to zero.
        /// </remarks>
        public readonly float drawDepth { get => PhysicsWorld_GetDrawDepth(this); set => PhysicsWorld_SetDrawDepth(this, value); }

        /// <summary>
        /// Sets the draw depth from a 3D position, using the axis that matches the current transform plane.
        /// </summary>
        /// <remarks>
        /// The relevant axis is taken from the position using the current <see cref="PhysicsWorld.transformPlane"/>.
        /// If <see cref="PhysicsWorld.TransformPlane.Custom"/> is used, the draw depth is set to zero.
        /// See <see cref="PhysicsWorld.drawDepth"/>.
        /// </remarks>
        /// <param name="position">The 3D position to take the draw depth from.</param>
        public readonly void SetDrawDepth3D(Vector3 position)
        {
            var worldTransformPlane = transformPlane;
            drawDepth = worldTransformPlane != TransformPlane.Custom ? PhysicsMath.GetTranslationIgnoredAxis(position, transformPlane) : 0.0f;
        }

        /// <summary>
        /// Clear all the custom drawn items.
        /// </summary>
        public readonly void ClearDraw() => PhysicsWorld_ClearDraw(this, clearWorldDraw: false, clearCustomDraw: true, clearTimedDraw: true);

        /// <summary>
        /// Clear the selected drawing state on every body, shape and joint in the world.
        /// </summary>
        /// <remarks>
        /// This clears every selected drawing state in the world regardless of who set it.
        /// See <see cref="PhysicsBody.selectedDrawing"/>, <see cref="PhysicsShape.selectedDrawing"/> and <see cref="PhysicsJoint.selectedDrawing"/>.
        /// </remarks>
        public readonly void ClearDrawSelected() => PhysicsWorld_ClearDrawSelected(this);

        /// <summary>
        /// Draw the specified Circle Geometry.
        /// </summary>
        /// <param name="geometry">The geometry to draw.</param>
        /// <param name="transform">The transform to use on the specified geometry.</param>
        /// <param name="color">The color to draw with. Here, the color alpha is used only for the interior fill color but will never be completely opaque.</param>
        /// <param name="lifetime">How long the element should be drawn for, in seconds. The default is zero indicating that it should only be drawn once. Lifetime is only used when the world is playing.</param>
        /// <param name="drawFillOptions">Controls what aspects of the primitive is drawn.</param>
        public readonly void DrawGeometry(CircleGeometry geometry, PhysicsTransform transform, Color color, float lifetime = 0.0f, DrawFillOptions drawFillOptions = DrawFillOptions.All) => PhysicsWorld_DrawCircleGeometrySpan(this, stackalloc CircleGeometry[1] { geometry }, transform, color, lifetime, drawFillOptions);

        /// <summary>
        /// Draw the specified span of Circle Geometry.
        /// </summary>
        /// <param name="geometry">The geometry to draw.</param>
        /// <param name="transform">The transform to use on the specified geometry.</param>
        /// <param name="color">The color to draw with. Here, the color alpha is used only for the interior fill color but will never be completely opaque.</param>
        /// <param name="lifetime">How long the element should be drawn for, in seconds. The default is zero indicating that it should only be drawn once. Lifetime is only used when the world is playing.</param>
        /// <param name="drawFillOptions">Controls what aspects of the primitive is drawn.</param>
        public readonly void DrawGeometry(ReadOnlySpan<CircleGeometry> geometry, PhysicsTransform transform, Color color, float lifetime = 0.0f, DrawFillOptions drawFillOptions = DrawFillOptions.All) => PhysicsWorld_DrawCircleGeometrySpan(this, geometry, transform, color, lifetime, drawFillOptions);

        /// <summary>
        /// Draw the specified Capsule geometry.
        /// </summary>
        /// <param name="geometry">The geometry to draw.</param>
        /// <param name="transform">The transform to use on the specified geometry.</param>
        /// <param name="color">The color to draw with. Here, the color alpha is used only for the interior fill color but will never be completely opaque.</param>
        /// <param name="lifetime">How long the element should be drawn for, in seconds. The default is zero indicating that it should only be drawn once. Lifetime is only used when the world is playing.</param>
        /// <param name="drawFillOptions">Controls what aspects of the primitive is drawn.</param>
        public readonly void DrawGeometry(CapsuleGeometry geometry, PhysicsTransform transform, Color color, float lifetime = 0.0f, DrawFillOptions drawFillOptions = DrawFillOptions.All) => PhysicsWorld_DrawCapsuleGeometrySpan(this, stackalloc CapsuleGeometry[1] { geometry }, transform, color, lifetime, drawFillOptions);

        /// <summary>
        /// Draw the specified span of Capsule geometry.
        /// </summary>
        /// <param name="geometry">The geometry to draw.</param>
        /// <param name="transform">The transform to use on the specified geometry.</param>
        /// <param name="color">The color to draw with. Here, the color alpha is used only for the interior fill color but will never be completely opaque.</param>
        /// <param name="lifetime">How long the element should be drawn for, in seconds. The default is zero indicating that it should only be drawn once. Lifetime is only used when the world is playing.</param>
        /// <param name="drawFillOptions">Controls what aspects of the primitive is drawn.</param>
        public readonly void DrawGeometry(ReadOnlySpan<CapsuleGeometry> geometry, PhysicsTransform transform, Color color, float lifetime = 0.0f, DrawFillOptions drawFillOptions = DrawFillOptions.All) => PhysicsWorld_DrawCapsuleGeometrySpan(this, geometry, transform, color, lifetime, drawFillOptions);

        /// <summary>
        /// Draw the specified Polygon geometry.
        /// </summary>
        /// <param name="geometry">The geometry to draw.</param>
        /// <param name="transform">The transform to use on the specified geometry.</param>
        /// <param name="color">The color to draw with. Here, the color alpha is used only for the interior fill color but will never be completely opaque.</param>
        /// <param name="lifetime">How long the element should be drawn for, in seconds. The default is zero indicating that it should only be drawn once. Lifetime is only used when the world is playing.</param>
        /// <param name="drawFillOptions">Controls what aspects of the primitive is drawn.</param>
        public readonly void DrawGeometry(PolygonGeometry geometry, PhysicsTransform transform, Color color, float lifetime = 0.0f, DrawFillOptions drawFillOptions = DrawFillOptions.All) => PhysicsWorld_DrawPolygonGeometrySpan(this, stackalloc PolygonGeometry[1] { geometry }, transform, color, lifetime, drawFillOptions);

        /// <summary>
        /// Draw the specified span of Polygon geometry.
        /// </summary>
        /// <param name="geometry">The geometry to draw.</param>
        /// <param name="transform">The transform to use on the specified geometry.</param>
        /// <param name="color">The color to draw with. Here, the color alpha is used only for the interior fill color but will never be completely opaque.</param>
        /// <param name="lifetime">How long the element should be drawn for, in seconds. The default is zero indicating that it should only be drawn once. Lifetime is only used when the world is playing.</param>
        /// <param name="drawFillOptions">Controls what aspects of the primitive is drawn.</param>
        public readonly void DrawGeometry(ReadOnlySpan<PolygonGeometry> geometry, PhysicsTransform transform, Color color, float lifetime = 0.0f, DrawFillOptions drawFillOptions = DrawFillOptions.All) => PhysicsWorld_DrawPolygonGeometrySpan(this, geometry, transform, color, lifetime, drawFillOptions);

        /// <summary>
        /// Draw the specified Segment geometry.
        /// </summary>
        /// <param name="geometry">The geometry to draw.</param>
        /// <param name="transform">The transform to use on the specified geometry.</param>
        /// <param name="color">The color to draw with.</param>
        /// <param name="lifetime">How long the element should be drawn for, in seconds. The default is zero indicating that it should only be drawn once. Lifetime is only used when the world is playing.</param>
        public readonly void DrawGeometry(SegmentGeometry geometry, PhysicsTransform transform, Color color, float lifetime = 0.0f) => PhysicsWorld_DrawSegmentGeometrySpan(this, stackalloc SegmentGeometry[1] { geometry }, transform, color, lifetime);

        /// <summary>
        /// Draw the specified span of Segment geometry.
        /// </summary>
        /// <param name="geometry">The geometry to draw.</param>
        /// <param name="transform">The transform to use on the specified geometry.</param>
        /// <param name="color">The color to draw with.</param>
        /// <param name="lifetime">How long the element should be drawn for, in seconds. The default is zero indicating that it should only be drawn once. Lifetime is only used when the world is playing.</param>
        public readonly void DrawGeometry(ReadOnlySpan<SegmentGeometry> geometry, PhysicsTransform transform, Color color, float lifetime = 0.0f) => PhysicsWorld_DrawSegmentGeometrySpan(this, geometry, transform, color, lifetime);

        /// <summary>
        /// Draw a <see cref="PhysicsShape.ShapeProxy"/>.
        /// </summary>
        /// <param name="shapeProxy">The ShapeProxy to draw.</param>
        /// <param name="transform">The transform to use on the specified points.</param>
        /// <param name="color">The color to draw with.</param>
        /// <param name="lifetime">How long the element should be drawn for, in seconds. The default is zero indicating that it should only be drawn once. Lifetime is only used when the world is playing.</param>
        /// <param name="drawFillOptions">Controls what aspects of the primitive is drawn.</param>
        public readonly void DrawShapeProxy(PhysicsShape.ShapeProxy shapeProxy, PhysicsTransform transform, Color color, float lifetime = 0.0f, DrawFillOptions drawFillOptions = DrawFillOptions.Outline) => PhysicsWorld_DrawShapeProxySpan(this, stackalloc PhysicsShape.ShapeProxy[1] { shapeProxy }, transform, color, lifetime, drawFillOptions);

        /// <summary>
        /// Draw the specified span of <see cref="PhysicsShape.ShapeProxy"/>.
        /// </summary>
        /// <param name="shapeProxies">The ShapeProxies to draw.</param>
        /// <param name="transform">The transform to use on the specified points.</param>
        /// <param name="color">The color to draw with.</param>
        /// <param name="lifetime">How long the element should be drawn for, in seconds. The default is zero indicating that it should only be drawn once. Lifetime is only used when the world is playing.</param>
        /// <param name="drawFillOptions">Controls what aspects of the primitive is drawn.</param>
        public readonly void DrawShapeProxy(ReadOnlySpan<PhysicsShape.ShapeProxy> shapeProxies, PhysicsTransform transform, Color color, float lifetime = 0.0f, DrawFillOptions drawFillOptions = DrawFillOptions.Outline) => PhysicsWorld_DrawShapeProxySpan(this, shapeProxies, transform, color, lifetime, drawFillOptions);

        /// <summary>
        /// Draw an AABB.
        /// </summary>
        /// <param name="aabb">The AABB to draw.</param>
        /// <param name="color">The color to draw with.</param>
        /// <param name="lifetime">How long the element should be drawn for, in seconds. The default is zero indicating that it should only be drawn once. Lifetime is only used when the world is playing.</param>
        /// <param name="drawFillOptions">Controls what aspects of the primitive is drawn.</param>
        public readonly void DrawAABB(PhysicsAABB aabb, Color color, float lifetime = 0.0f, DrawFillOptions drawFillOptions = DrawFillOptions.Outline) => PhysicsWorld_DrawAABB(this, aabb, color, lifetime, drawFillOptions);

        /// <summary>
        /// Draw a Box.
        /// </summary>
        /// <param name="transform">The transform to use on the specified points.</param>
        /// <param name="size">The size of the box.</param>
        /// <param name="radius">The radius of the box.</param>
        /// <param name="color">The color to draw with.</param>
        /// <param name="lifetime">How long the element should be drawn for, in seconds. The default is zero indicating that it should only be drawn once. Lifetime is only used when the world is playing.</param>
        /// <param name="drawFillOptions">Controls what aspects of the primitive is drawn.</param>
        public readonly void DrawBox(PhysicsTransform transform, Vector2 size, float radius, Color color, float lifetime = 0.0f, DrawFillOptions drawFillOptions = DrawFillOptions.Outline) => PhysicsWorld_DrawBox(this, transform, size, radius, color, lifetime, drawFillOptions);

        /// <summary>
        /// Draw a Circle outline.
        /// For further information on the parameters, see <see cref="CircleGeometry"/>.
        /// </summary>
        /// <param name="center">The center of the circle in PhysicsWorld space.</param>
        /// <param name="radius">The radius of the circle.</param>
        /// <param name="color">The color to draw with.</param>
        /// <param name="lifetime">How long the element should be drawn for, in seconds. The default is zero indicating that it should only be drawn once. Lifetime is only used when the world is playing.</param>
        /// <param name="drawFillOptions">Controls what aspects of the primitive is drawn.</param>
        public readonly void DrawCircle(Vector2 center, float radius, Color color, float lifetime = 0.0f, DrawFillOptions drawFillOptions = DrawFillOptions.Outline) => PhysicsWorld_DrawCircle(this, center, radius, color, lifetime, drawFillOptions);

        /// <summary>
        /// Draw a Capsule outline.
        /// For further information on the parameters, see <see cref="CapsuleGeometry"/>.
        /// </summary>
        /// <param name="transform">The transform to use on the specified centers.</param>
        /// <param name="center1">The local center of the first semi-circle.</param>
        /// <param name="center2">The local center of the second semi-circle.</param>
        /// <param name="radius">The radius of the capsule.</param>
        /// <param name="color">The color to draw with.</param>
        /// <param name="lifetime">How long the element should be drawn for, in seconds. The default is zero indicating that it should only be drawn once. Lifetime is only used when the world is playing.</param>
        /// <param name="drawFillOptions">Controls what aspects of the primitive is drawn.</param>
        public readonly void DrawCapsule(PhysicsTransform transform, Vector2 center1, Vector2 center2, float radius, Color color, float lifetime = 0.0f, DrawFillOptions drawFillOptions = DrawFillOptions.Outline) => PhysicsWorld_DrawCapsule(this, transform, center1, center2, radius, color, lifetime, drawFillOptions);

        /// <summary>
        /// Draw a Point.
        /// A Point is similar to a filled Circle except the radius here is specified in pixels rather than world units.
        /// </summary>
        /// <param name="position">The position of the point in PhysicsWorld space.</param>
        /// <param name="radius">The radius of the point, in pixels (approximately).</param>
        /// <param name="color">The color to draw with.</param>
        /// <param name="lifetime">How long the element should be drawn for, in seconds. The default is zero indicating that it should only be drawn once. Lifetime is only used when the world is playing.</param>
        public readonly void DrawPoint(Vector2 position, float radius, Color color, float lifetime = 0.0f) => PhysicsWorld_DrawPointSpan(this, stackalloc Vector2[1] { position }, radius, color, lifetime);

        /// <summary>
        /// Draw a set of Points that all share the same radius and color.
        /// A Point is similar to a filled Circle except the radius here is specified in pixels rather than world units.
        /// Nothing is drawn, and an error is reported, if the span is empty or the radius is not greater than zero.
        /// </summary>
        /// <param name="points">The positions of the points in PhysicsWorld space.</param>
        /// <param name="radius">The radius of every point, in pixels (approximately).</param>
        /// <param name="color">The color to draw with.</param>
        /// <param name="lifetime">How long the elements should be drawn for, in seconds. The default is zero indicating that they should only be drawn once. Lifetime is only used when the world is playing.</param>
        public readonly void DrawPoint(ReadOnlySpan<Vector2> points, float radius, Color color, float lifetime = 0.0f) => PhysicsWorld_DrawPointSpan(this, points, radius, color, lifetime);

        /// <summary>
        /// Draw a Line.
        /// </summary>
        /// <remarks>
        /// Use this method, and the other `Draw` methods of <see cref="PhysicsWorld"/>, to draw your own debug shapes.
        /// A drawn shape only lasts for one frame unless you set `lifetime` to keep it visible for longer.
        /// </remarks>
        /// <param name="point0">The start of the line.</param>
        /// <param name="point1">The end of the line.</param>
        /// <param name="color">The color to draw with.</param>
        /// <param name="lifetime">How long the element should be drawn for, in seconds. The default is zero indicating that it should only be drawn once. Lifetime is only used when the world is playing.</param>
        /// <example>
        /// <code lang="cs">
        /// <![CDATA[
        /// // Get the main physics world.
        /// using UnityEngine;
        /// using Unity.U2D.Physics;
        ///
        /// public class DrawDebugShapesExample : MonoBehaviour
        /// {
        ///     void Update()
        ///     {
        ///         PhysicsWorld world = PhysicsWorld.defaultWorld;
        ///
        ///         // Draw a line from the origin to (30, 40) in "cornflower blue".
        ///         world.DrawLine(Vector2.zero, new Vector2(30f, 40f), Color.cornflowerBlue);
        ///
        ///         // Draw a circle from the origin to (30, 40) in "forest green".
        ///         world.DrawCircle(new Vector2(30f, 40f), 2f, Color.forestGreen);
        ///
        ///         // Draw a point with a 3 pixel radius at (-5, 10) in "gold".
        ///         world.DrawPoint(new Vector2(-5f, 10f), 3f, Color.gold);
        ///
        ///         // Draw a circle for 5 seconds instead of a single frame.
        ///         const float lifeTime = 5f;
        ///         world.DrawGeometry(new CircleGeometry { radius = 2f }, PhysicsTransform.identity, Color.cornflowerBlue, lifeTime);
        ///     }
        /// }
        /// ]]>
        /// </code>
        /// </example>
        /// <seealso cref="PhysicsWorld.DrawCircle"/>
        /// <seealso cref="PhysicsWorld.DrawPoint"/>
        public readonly void DrawLine(Vector2 point0, Vector2 point1, Color color, float lifetime = 0.0f) => PhysicsWorld_DrawLine(this, point0, point1, color, lifetime);

        /// <summary>
        /// Draw a set of vertices as lines joined to each other.
        /// </summary>
        /// <param name="transform">The transform to use on the specified vertices.</param>
        /// <param name="vertices">The vertices defining the lines. A minimum of two vertices must be present.</param>
        /// <param name="loop">Should the first and last vertices be joined by a line?</param>
        /// <param name="color">The color to draw with.</param>
        /// <param name="lifetime">How long the element should be drawn for, in seconds. The default is zero indicating that it should only be drawn once. Lifetime is only used when the world is playing.</param>
        public readonly void DrawLineStrip(PhysicsTransform transform, ReadOnlySpan<Vector2> vertices, bool loop, Color color, float lifetime = 0.0f) => PhysicsWorld_DrawLineStrip(this, transform, vertices, loop, color, lifetime);

        /// <summary>
        /// Draw a Transform axis.
        /// </summary>
        /// <param name="transform">The Transform axis to draw.</param>
        /// <param name="scale"></param>
        /// <param name="lifetime">How long the element should be drawn for, in seconds. The default is zero indicating that it should only be drawn once. Lifetime is only used when the world is playing.</param>
        public readonly void DrawTransformAxis(PhysicsTransform transform, float scale, float lifetime = 0.0f) => PhysicsWorld_DrawTransformAxis(this, transform, scale, lifetime);

        /// <summary>
        /// Draw a batch of shapes once, as custom drawing, each drawn into the world it belongs to.
        /// </summary>
        /// <remarks>
        /// The shapes can belong to different worlds; the world of each shape is locked only when it changes across the batch, so shapes should be ordered by world for the fewest locks.
        /// Any invalid shape in the batch is ignored.
        /// Unlike <see cref="PhysicsShape.selectedDrawing"/>, this does not persist: it draws once and is gone once every Scene/Game view has painted.
        /// See <see cref="PhysicsShape.Draw"/> for drawing a single shape.
        /// </remarks>
        /// <param name="shapes">The shapes to draw.</param>
        /// <returns>The number of shapes that were ignored (not drawn because the shape was invalid). A single warning is logged when any are ignored.</returns>
        public static int DrawShapes(ReadOnlySpan<PhysicsShape> shapes) => PhysicsWorld_DrawShapes(shapes);

        /// <undoc/>
        internal static void DrawAllWorlds(PhysicsAABB drawAABB, DrawTarget cameraTarget) => PhysicsWorld_DrawAllWorlds(drawAABB, cameraTarget);

        #region Query Drawing

        /// <summary>
        /// Draw the <see cref="PhysicsWorld.CastRay(PhysicsQuery.CastRayInput, PhysicsQuery.QueryFilter, PhysicsQuery.WorldCastMode, Allocator)"/> query input.
        /// </summary>
        /// <param name="input">The query input to draw.</param>
        /// <param name="color">The color to draw with.</param>
        /// <param name="lifetime">How long the element should be drawn for, in seconds. The default is zero indicating that it should only be drawn once. Lifetime is only used when the world is playing.</param>
        /// <param name="drawEnd">Whether to draw the arrow at the end of the translation or not.</param>
        public readonly void DrawQueryCastRay(PhysicsQuery.CastRayInput input, Color color, float lifetime = 0.0f, bool drawEnd = false) => DrawQueryCastRay(stackalloc PhysicsQuery.CastRayInput[1] { input }, color, lifetime, drawEnd);

        /// <summary>
        /// Draw the <see cref="PhysicsWorld.CastRay(PhysicsQuery.CastRayInput, PhysicsQuery.QueryFilter, PhysicsQuery.WorldCastMode, Allocator)"/> query inputs.
        /// </summary>
        /// <param name="inputs">The query inputs to draw.</param>
        /// <param name="color">The color to draw with.</param>
        /// <param name="lifetime">How long the element should be drawn for, in seconds. The default is zero indicating that it should only be drawn once. Lifetime is only used when the world is playing.</param>
        /// <param name="drawEnd">Whether to draw the arrow at the end of the translation or not.</param>
        public readonly void DrawQueryCastRay(ReadOnlySpan<PhysicsQuery.CastRayInput> inputs, Color color, float lifetime = 0.0f, bool drawEnd = false) => PhysicsWorld_DrawQueryCastRaySpan(this, inputs, color, lifetime, drawEnd);

        /// <summary>
        /// Draw the <see cref="PhysicsWorld.CastGeometry(CircleGeometry, Vector2, PhysicsQuery.QueryFilter, PhysicsQuery.WorldCastMode, Allocator)"/> query input.
        /// </summary>
        /// <param name="geometry">The Circle geometry used to cast through the world. This must be in world-space.</param>
        /// <param name="translation">The translation relative to the geometry defining the direction the geometry will move through the world.</param>
        /// <param name="color">The color to draw with.</param>
        /// <param name="lifetime">How long the element should be drawn for, in seconds. The default is zero indicating that it should only be drawn once. Lifetime is only used when the world is playing.</param>
        /// <param name="drawFillOptions">Controls what aspects of the primitive is drawn.</param>
        /// <param name="drawEnd">Whether to draw the geometry at the end of the translation or not.</param>
        public readonly void DrawQueryCastGeometry(CircleGeometry geometry, Vector2 translation, Color color, float lifetime = 0.0f, DrawFillOptions drawFillOptions = DrawFillOptions.Outline, bool drawEnd = true) => DrawQueryCastShapeProxy(geometry, translation, color, lifetime, drawFillOptions, drawEnd);

        /// <summary>
        /// Draw the <see cref="PhysicsWorld.CastGeometry(CapsuleGeometry, Vector2, PhysicsQuery.QueryFilter, PhysicsQuery.WorldCastMode, Allocator)"/> query input.
        /// </summary>
        /// <param name="geometry">The Circle geometry used to cast through the world. This must be in world-space.</param>
        /// <param name="translation">The translation relative to the geometry defining the direction the geometry will move through the world.</param>
        /// <param name="color">The color to draw with.</param>
        /// <param name="lifetime">How long the element should be drawn for, in seconds. The default is zero indicating that it should only be drawn once. Lifetime is only used when the world is playing.</param>
        /// <param name="drawFillOptions">Controls what aspects of the primitive is drawn.</param>
        /// <param name="drawEnd">Whether to draw the geometry at the end of the translation or not.</param>
        public readonly void DrawQueryCastGeometry(CapsuleGeometry geometry, Vector2 translation, Color color, float lifetime = 0.0f, DrawFillOptions drawFillOptions = DrawFillOptions.Outline, bool drawEnd = true) => DrawQueryCastShapeProxy(geometry, translation, color, lifetime, drawFillOptions, drawEnd);

        /// <summary>
        /// Draw the <see cref="PhysicsWorld.CastGeometry(PolygonGeometry, Vector2, PhysicsQuery.QueryFilter, PhysicsQuery.WorldCastMode, Allocator)"/> query input.
        /// </summary>
        /// <param name="geometry">The Circle geometry used to cast through the world. This must be in world-space.</param>
        /// <param name="translation">The translation relative to the geometry defining the direction the geometry will move through the world.</param>
        /// <param name="color">The color to draw with.</param>
        /// <param name="lifetime">How long the element should be drawn for, in seconds. The default is zero indicating that it should only be drawn once. Lifetime is only used when the world is playing.</param>
        /// <param name="drawFillOptions">Controls what aspects of the primitive is drawn.</param>
        /// <param name="drawEnd">Whether to draw the geometry at the end of the translation or not.</param>
        public readonly void DrawQueryCastGeometry(PolygonGeometry geometry, Vector2 translation, Color color, float lifetime = 0.0f, DrawFillOptions drawFillOptions = DrawFillOptions.Outline, bool drawEnd = true) => DrawQueryCastShapeProxy(geometry, translation, color, lifetime, drawFillOptions, drawEnd);

        /// <summary>
        /// Draw the <see cref="PhysicsWorld.CastShape(PhysicsShape, Vector2, PhysicsQuery.QueryFilter, PhysicsQuery.WorldCastMode, Allocator)"/> query input.
        /// </summary>
        /// <param name="shape">The shape used to cast through the world.</param>
        /// <param name="translation">The translation relative to the shape pose defining the direction the geometry will move through the world.</param>
        /// <param name="color">The color to draw with.</param>
        /// <param name="lifetime">How long the element should be drawn for, in seconds. The default is zero indicating that it should only be drawn once. Lifetime is only used when the world is playing.</param>
        /// <param name="drawFillOptions">Controls what aspects of the primitive is drawn.</param>
        /// <param name="drawEnd">Whether to draw the shape at the end of the translation or not.</param>
        /// <exception cref="System.ArgumentException">Thrown if an invalid shape type is used, specifically if <see cref="PhysicsShape.ShapeType.Segment"/> or <see cref="PhysicsShape.ShapeType.ChainSegment"/> shape types are used.</exception>
        public readonly void DrawQueryCastShape(PhysicsShape shape, Vector2 translation, Color color, float lifetime = 0.0f, DrawFillOptions drawFillOptions = DrawFillOptions.Outline, bool drawEnd = true)
        {
            switch(shape.shapeType)
            {
                case PhysicsShape.ShapeType.Circle:
                case PhysicsShape.ShapeType.Capsule:
                case PhysicsShape.ShapeType.Polygon:
                {
                    DrawQueryCastShapeProxy(shape.CreateShapeProxy(useWorldSpace: true), translation, color, lifetime, drawFillOptions, drawEnd);
                    break;
                }

                default:
                    throw new ArgumentException("Invalid shape type used for shape.", nameof(shape));
            }
        }

        /// <summary>
        /// Draw the <see cref="PhysicsWorld.CastShapeProxy(PhysicsShape.ShapeProxy, Vector2, PhysicsQuery.QueryFilter, PhysicsQuery.WorldCastMode, Allocator)"/> query input.
        /// </summary>
        /// <param name="shapeProxy">The shape proxy to use. This must be in world-space.</param>
        /// <param name="translation">The translation relative to the shape proxy defining the direction the shape proxy will move through the world.</param>
        /// <param name="color">The color to draw with.</param>
        /// <param name="lifetime">How long the element should be drawn for, in seconds. The default is zero indicating that it should only be drawn once. Lifetime is only used when the world is playing.</param>
        /// <param name="drawFillOptions">Controls what aspects of the primitive is drawn.</param>
        /// <param name="drawEnd">Whether to draw the shape proxy at the end of the translation or not.</param>
        /// <exception cref="System.ArgumentException">Thrown if an invalid shape type for the shape proxy is used, specifically if <see cref="PhysicsShape.ShapeType.Segment"/> or <see cref="PhysicsShape.ShapeType.ChainSegment"/> shape types are used.</exception>
        public readonly void DrawQueryCastShapeProxy(PhysicsShape.ShapeProxy shapeProxy, Vector2 translation, Color color, float lifetime = 0.0f, DrawFillOptions drawFillOptions = DrawFillOptions.Outline, bool drawEnd = true)
        {
            var shapeType = shapeProxy.shapeType;
            if (shapeType == PhysicsShape.ShapeType.Segment || shapeType == PhysicsShape.ShapeType.ChainSegment)
                throw new ArgumentException("Invalid shape type used for shape proxy.", nameof(shapeProxy));

            PhysicsWorld_DrawQueryCastShapeProxy(this, shapeProxy, translation, color, lifetime, drawFillOptions, drawEnd);
        }

        /// <summary>
        /// Draw the <see cref="PhysicsQuery.CastResult"/> returned from multiple queries.
        /// Only a result where <see cref="PhysicsQuery.CastResult.hit"/> is true is drawn.
        /// </summary>
        /// <param name="result">The result to use.</param>
        /// <param name="color">The color to draw with.</param>
        /// <param name="lifetime">How long the element should be drawn for, in seconds. The default is zero indicating that it should only be drawn once. Lifetime is only used when the world is playing.</param>
        /// <param name="drawPoint">Whether to draw the point in the result or not.</param>
        /// <param name="drawNormal">Whether to draw the normal in the result or not.</param>
        public readonly void DrawQueryResult(PhysicsQuery.CastResult result, Color color, float lifetime = 0.0f, bool drawPoint = true, bool drawNormal = true) => DrawQueryResult(stackalloc PhysicsQuery.CastResult[1] { result }, color, lifetime, drawPoint, drawNormal);

        /// <summary>
        /// Draw the <see cref="PhysicsQuery.CastResult"/> returned from multiple queries.
        /// Only a result where <see cref="PhysicsQuery.CastResult.hit"/> is true is drawn.
        /// </summary>
        /// <param name="results">The results to use.</param>
        /// <param name="color">The color to draw with.</param>
        /// <param name="lifetime">How long the element should be drawn for, in seconds. The default is zero indicating that it should only be drawn once. Lifetime is only used when the world is playing.</param>
        /// <param name="drawPoint">Whether to draw the point in the result or not.</param>
        /// <param name="drawNormal">Whether to draw the normal in the result or not.</param>
        public readonly void DrawQueryResult(ReadOnlySpan<PhysicsQuery.CastResult> results, Color color, float lifetime = 0.0f, bool drawPoint = true, bool drawNormal = true) => PhysicsWorld_DrawQueryCastResult(this, results, color, lifetime, drawPoint, drawNormal);

        /// <summary>
        /// Draw the <see cref="PhysicsQuery.WorldCastResult"/> returned from multiple queries.
        /// </summary>
        /// <param name="result">The result to use.</param>
        /// <param name="color">The color to draw with.</param>
        /// <param name="lifetime">How long the element should be drawn for, in seconds. The default is zero indicating that it should only be drawn once. Lifetime is only used when the world is playing.</param>
        /// <param name="drawPoint">Whether to draw the point in the result or not.</param>
        /// <param name="drawNormal">Whether to draw the normal in the result or not.</param>
        public readonly void DrawQueryResult(PhysicsQuery.WorldCastResult result, Color color, float lifetime = 0.0f, bool drawPoint = true, bool drawNormal = true) => DrawQueryResult(stackalloc PhysicsQuery.WorldCastResult[1] { result }, color, lifetime, drawPoint, drawNormal);

        /// <summary>
        /// Draw the <see cref="PhysicsQuery.WorldCastResult"/> returned from multiple queries.
        /// </summary>
        /// <param name="results">The results to use.</param>
        /// <param name="color">The color to draw with.</param>
        /// <param name="lifetime">How long the element should be drawn for, in seconds. The default is zero indicating that it should only be drawn once. Lifetime is only used when the world is playing.</param>
        /// <param name="drawPoint">Whether to draw the point in the result or not.</param>
        /// <param name="drawNormal">Whether to draw the normal in the result or not.</param>
        public readonly void DrawQueryResult(ReadOnlySpan<PhysicsQuery.WorldCastResult> results, Color color, float lifetime = 0.0f, bool drawPoint = true, bool drawNormal = true) => PhysicsWorld_DrawQueryWorldCastResult(this, results, color, lifetime, drawPoint, drawNormal);

        #endregion

        #endregion
    }
}
