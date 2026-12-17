// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Scripting;
using Unity.Scripting.LifecycleManagement;

using static Unity.U2D.Physics.Scripting2D;

namespace Unity.U2D.Physics
{
    /// <undoc/>
    [StructLayout(LayoutKind.Sequential)]
    static partial class PhysicsWorldRenderer
    {
        static readonly string s_RenderCommandBufferName = "PhysicsCore2D.PhysicsWorld.Renderer";
        // Engine-internal renderer state. This class lives in an engine module (not reloadable user code) and holds no references to user code:
        // the render callbacks point at its own methods and the resources are engine objects, all of which remain valid across a user-code reload.
        // ShutdownRendering() (invoked by native code) is what disposes these, so they are safe to persist.
        [NoAutoStaticsCleanup] static bool s_IsInitialized = false; // engine-internal init flag, no user-code reference — safe to persist across a code reload
        [NoAutoStaticsCleanup] static bool s_UsingBIRP = false; // engine-internal render-pipeline flag, no user-code reference — safe to persist across a code reload
        [NoAutoStaticsCleanup] static CommandBuffer s_RendererCommandBuffer = null; // engine CommandBuffer disposed by ShutdownRendering (native), no user-code reference — safe to persist across a code reload
        [NoAutoStaticsCleanup] static DrawerGroup[] s_DrawerGroups = null; // engine drawer groups disposed by ShutdownRendering (native), no user-code reference — safe to persist across a code reload
        [NoAutoStaticsCleanup] static Mesh s_RenderMesh = null; // engine Mesh destroyed by ShutdownRendering (native), no user-code reference — safe to persist across a code reload

        // Installed by the Editor while its draw override hides physics drawing in views with gizmos off; null renders every view.
        // It points at editor code, so ClearRenderViewCheck drops it on code unloading and the Editor installs it again when it loads.
        // It is kept when rendering shuts down outside a code reload, such as when PhysicsCore2D restarts on leaving play mode.
        // Persisted rather than auto-cleaned for the same stripping reason as the other statics in this module (see PhysicsEvents.s_PreSimulate).
        [NoAutoStaticsCleanup] internal static Func<bool> s_RenderViewCheck = null;

        // Whether the view being rendered hides physics drawing, decided once per view from the check above and read as each world's results arrive.
        [NoAutoStaticsCleanup] static bool s_ViewHidden = false; // per-view scratch value, rewritten before every draw, safe to persist across a code reload

        // Shader property IDs resolved once from fixed names and never reassigned; readonly unmanaged value types are auto-exempt.
        static readonly int s_ElementBufferShaderProperty = Shader.PropertyToID("element_buffer");
        static readonly int s_TransformPlaneShaderProperty = Shader.PropertyToID("transform_plane");
        static readonly int s_TransformPlaneMatrixShaderProperty = Shader.PropertyToID("transform_plane_matrix");
        static readonly int s_ThicknessShaderProperty = Shader.PropertyToID("thickness");
        static readonly int s_FillAlphaShaderProperty = Shader.PropertyToID("fillAlpha");

        static readonly ProfilerMarker s_DrawWorldsMarker = new ProfilerMarker("PhysicsCore2D.DrawWorlds");
        static readonly ProfilerMarker s_DrawWorldsExecuteRenderCommandsBIRPMarker = new ProfilerMarker("PhysicsCore2D.DrawWorlds.ExecuteRenderCommands (BIRP)");
        static readonly ProfilerMarker s_DrawWorldsExecuteRenderCommandsSRPMarker = new ProfilerMarker("PhysicsCore2D.DrawWorlds.ExecuteRenderCommands (SRP)");
        static readonly ProfilerMarker s_DrawWorldsAddRenderCommandsMarker = new ProfilerMarker("PhysicsCore2D.DrawWorlds.AddRenderCommands");
        static readonly ProfilerMarker s_DrawWorldsWorldDrawEventMarker = new ProfilerMarker("PhysicsCore2D.DrawWorlds.WorldDrawEvent");
        static readonly ProfilerMarker s_DrawWorldsPolygonCommandMarker = new ProfilerMarker("PhysicsCore2D.DrawWorlds.PolygonCommand");
        static readonly ProfilerMarker s_DrawWorldsCircleCommandMarker = new ProfilerMarker("PhysicsCore2D.DrawWorlds.CircleCommand");
        static readonly ProfilerMarker s_DrawWorldsCapsuleCommandMarker = new ProfilerMarker("PhysicsCore2D.DrawWorlds.CapsuleCommand");
        static readonly ProfilerMarker s_DrawWorldsLineCommandMarker = new ProfilerMarker("PhysicsCore2D.DrawWorlds.LineCommand");
        static readonly ProfilerMarker s_DrawWorldsPointCommandMarker = new ProfilerMarker("PhysicsCore2D.DrawWorlds.PointCommand");

        /// <undoc/>
        [RequiredByNativeCode]
        static void InitializeRendering()
        {
            // Finish if already initialized.
            if (s_IsInitialized)
                return;

            // Flag if using the built-in render pipeline or not.
            s_UsingBIRP = GraphicsSettings.currentRenderPipeline == null;

            // Register render callback.
            if (s_UsingBIRP)
                Camera.onPostRender += RenderWorlds_BIRP;
            else
                RenderPipelineManager.endContextRendering += RenderWorlds_SRP;

            // Flag as initialized.
            s_IsInitialized = true;
        }

        /// <undoc/>
        [OnCodeUnloading]
        [RequiredByNativeCode]
        static void ShutdownRendering()
        {
            // Runs on code unloading so the Unity objects used for rendering are released while they are still valid.
            // Native calls it outside a code reload, such as when rendering is disabled, PhysicsCore2D restarts or the editor quits.
            // The Editor view check is left in place here, as the Editor only installs it again on code load or when its draw override changes.

            // Finish if not initialized.
            if (!s_IsInitialized)
                return;

            // Unregister render callback.
            if (s_UsingBIRP)
                Camera.onPostRender -= RenderWorlds_BIRP;
            else
                RenderPipelineManager.endContextRendering -= RenderWorlds_SRP;

            // Dispose of the drawer groups.
            if (s_DrawerGroups != null)
            {
                // Dispose of all the drawers.
                foreach (var drawerGroup in s_DrawerGroups)
                {
                    drawerGroup?.Dispose();
                }

                s_DrawerGroups = null;
            }

            // Destroy the render mesh.
            if (s_RenderMesh != null)
            {
                UnityEngine.Object.DestroyImmediate(s_RenderMesh);
                s_RenderMesh = null;
            }

            // Dispose command buffer.
            if (s_RendererCommandBuffer != null)
            {
                s_RendererCommandBuffer.Dispose();
                s_RendererCommandBuffer = null;
            }

            // Flag as not initialized.
            s_IsInitialized = false;
        }

        // Drops the Editor view check on code unloading, as it points at editor code that does not survive a code reload.
        [OnCodeUnloading]
        static void ClearRenderViewCheck() => s_RenderViewCheck = null;

        /// <undoc/>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static Mesh GetMesh()
        {
            // Return any existing mesh.
            if (s_RenderMesh != null)
                return s_RenderMesh;

            // Create the mesh.
            return s_RenderMesh = new()
            {
                // A unit quad; the SDF shaders take the corner sign only and grow the quad themselves to fit the stroke.
                vertices = new Vector3[]
                {
                            new(-1f, -1f, 0f),
                            new(-1f, 1f, 0f),
                            new(1f, 1f, 0f),
                            new(1f, -1f, 0f)
                },
                normals = new[] { -Vector3.forward, -Vector3.forward, -Vector3.forward, -Vector3.forward },
                uv = new[] { Vector2.zero, new Vector2(0f, 1f), Vector2.one, new Vector2(1f, 0f) },
                triangles = new[] { 0, 1, 2, 2, 3, 0 }
            };
        }

        /// <undoc/>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static PhysicsAABB GetCameraViewAABB(Camera camera)
        {
            // Use an empty AABB if not orthographic.
            if (!camera.orthographic)
                return default;

            // Calculate the orthographic view bounds.
            var cameraPosition = (Vector2)camera.transform.position;
            var orthographicSize = camera.orthographicSize;
            var extent = new Vector2(orthographicSize * camera.aspect, orthographicSize);

            return new PhysicsAABB
            {
                lowerBound = cameraPosition - extent,
                upperBound = cameraPosition + extent
            };
        }

        /// <undoc/>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static bool IsCameraTypeValid(Camera camera) => (camera.cameraType & (CameraType.Game | CameraType.SceneView)) != 0;

        // Map a camera (already validated as Game or SceneView) to the matching DrawTarget so the per-world draw filter
        // can compare it against each world's drawTarget. A camera is only ever one view, never Both.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static PhysicsWorld.DrawTarget GetCameraDrawTarget(Camera camera) =>
            camera.cameraType == CameraType.SceneView ? PhysicsWorld.DrawTarget.SceneView : PhysicsWorld.DrawTarget.GameView;

        /// <undoc/>
        static void RenderWorlds_BIRP(Camera camera)
        {
            // Ensure the camera type is valid.
            if (!IsCameraTypeValid(camera))
                return;

            // Finish if rendering is not allowed and we're not always drawing worlds.
            var isRenderingAllowed = PhysicsWorld.isRenderingAllowed;
            var alwaysDrawWorlds = PhysicsWorld.alwaysDrawWorlds;
            if (!isRenderingAllowed && !alwaysDrawWorlds)
                return;

            using (s_DrawWorldsMarker.Auto())
            {
                // Decide once whether the Editor hides this view; SendDrawResults applies it per world as the results arrive.
                s_ViewHidden = s_RenderViewCheck != null && !s_RenderViewCheck();

                // Draw all the worlds.
                PhysicsWorld.DrawAllWorlds(drawAABB: GetCameraViewAABB(camera), cameraTarget: GetCameraDrawTarget(camera));

                // Render if allowed.
                if (isRenderingAllowed && s_RendererCommandBuffer != null)
                {
                    using (s_DrawWorldsExecuteRenderCommandsBIRPMarker.Auto())
                    {

                        // We're not custom rendering so render the final command buffer.
                        Graphics.ExecuteCommandBuffer(s_RendererCommandBuffer);

                        // Clear the render command buffer.
                        s_RendererCommandBuffer.Clear();

                    }
                }

            }
        }

        /// <undoc/>
        static void RenderWorlds_SRP(ScriptableRenderContext context, List<Camera> cameras)
        {
            // Not sure if this can happen but protect against it regardless.
            if (cameras.Count == 0)
                return;

            // Fetch the base camera.
            var camera = cameras[0];

            // Ensure the camera type is valid.
            if (!IsCameraTypeValid(camera))
                return;

            // Finish if rendering is not allowed and we're not always drawing worlds.
            var isRenderingAllowed = PhysicsWorld.isRenderingAllowed;
            var alwaysDrawWorlds = PhysicsWorld.alwaysDrawWorlds;
            if (!isRenderingAllowed && !alwaysDrawWorlds)
                return;

            {
                using (s_DrawWorldsMarker.Auto())
                {
                    // Decide once whether the Editor hides this view; SendDrawResults applies it per world as the results arrive.
                    s_ViewHidden = s_RenderViewCheck != null && !s_RenderViewCheck();

                    // Draw all the worlds.
                    PhysicsWorld.DrawAllWorlds(drawAABB: GetCameraViewAABB(camera), cameraTarget: GetCameraDrawTarget(camera));

                    // Render if allowed.
                    if (isRenderingAllowed && s_RendererCommandBuffer != null)
                    {
                        using (s_DrawWorldsExecuteRenderCommandsSRPMarker.Auto())
                        {

                            // Render the final command buffer.
                            context.ExecuteCommandBuffer(s_RendererCommandBuffer);
                            context.Submit();

                            // Clear the render command buffer.
                            s_RendererCommandBuffer.Clear();

                        }
                    }

                }
            }
        }

        /// <undoc/>
        [RequiredByNativeCode]
        static void SendDrawResults(bool isRenderingAllowed, bool alwaysDrawWorlds, PhysicsWorld physicsWorld, ref PhysicsWorld.DrawResults drawResults, PhysicsWorld.TransformPlane transformPlane, ref Matrix4x4 transformPlaneCustomMatrix, float thickness, float fillAlpha, bool disableDrawOverride)
        {
            // The Editor can hide the view being rendered; a world that opts out of the draw override is never hidden.
            // The world draw results event below still fires either way.
            if (s_ViewHidden && !disableDrawOverride)
                isRenderingAllowed = false;

            // The draw results memory is only valid during this call so the arrays read from it are only valid until it returns.
            PhysicsWorld.DrawResults.CreateSafetyHandle();
            try
            {
                // Is rendering allowed?
                if (isRenderingAllowed)
                {
                    using (s_DrawWorldsAddRenderCommandsMarker.Auto())
                    {

                        // Yes, so create/grow the drawer groups (the world array can grow on demand at runtime).
                        var worldIndex = physicsWorld.m_Index1 - 1;
                        if (s_DrawerGroups == null || s_DrawerGroups.Length <= worldIndex)
                            Array.Resize(ref s_DrawerGroups, PhysicsWorld.allocatedWorldCapacity);

                        // Create the renderer command buffer.
                        s_RendererCommandBuffer ??= new CommandBuffer { name = s_RenderCommandBufferName };

                        // Only draw the results if they're valid.
                        if (drawResults.isValid)
                        {
                            // Fetch/Initialize the drawer group.
                            var drawerGroup = s_DrawerGroups[worldIndex];
                            drawerGroup ??= s_DrawerGroups[worldIndex] = new DrawerGroup();

                            // Draw the drawer group.
                            drawerGroup.Draw(rendererCommandBuffer: s_RendererCommandBuffer, drawResults: ref drawResults, thickness: thickness, fillAlpha: fillAlpha, transformPlane: transformPlane, transformPlaneCustomMatrix: ref transformPlaneCustomMatrix);
                        }

                    }
                }

                // Is rendering allowed or are we always drawing worlds?
                if (isRenderingAllowed || alwaysDrawWorlds)
                {
                    using (s_DrawWorldsWorldDrawEventMarker.Auto())
                    {

                        // Yes, so call the world draw results event.
                        PhysicsEvents.InvokeWorldDrawResultsEvent(physicsWorld, ref drawResults);

                    }
                }
            }
            finally
            {
                PhysicsWorld.DrawResults.ReleaseSafetyHandle();
            }
        }

        /// <undoc/>
        sealed class DrawerGroup : IDisposable
        {
            BaseDrawer[] m_Drawers;

            /// <undoc/>
            public bool isValid => m_Drawers != null;

            /// <undoc/>
            public DrawerGroup()
            {
                // Create the drawers.
                m_Drawers ??= new BaseDrawer[]
                {
                    new PolygonGeometryDrawer(),
                    new CircleGeometryDrawer(),
                    new CapsuleGeometryDrawer(),
                    new LineDrawer(),
                    new PointDrawer()
                };
            }

            /// <undoc/>
            public void Draw(CommandBuffer rendererCommandBuffer, ref PhysicsWorld.DrawResults drawResults, float thickness, float fillAlpha, PhysicsWorld.TransformPlane transformPlane, ref Matrix4x4 transformPlaneCustomMatrix)
            {
                // Draw all the drawers.
                foreach (var drawer in m_Drawers)
                    drawer.Draw(rendererCommandBuffer: rendererCommandBuffer, drawResults: ref drawResults, thickness: thickness, fillAlpha: fillAlpha, transformPlane: transformPlane, transformPlaneCustomMatrix: ref transformPlaneCustomMatrix);
            }

            /// <undoc/>
            public void Dispose()
            {
                if (!isValid)
                    return;

                foreach(var drawer in m_Drawers)
                {
                    drawer.Dispose();
                }

                m_Drawers = null;
            }

            /// <summary>
            /// Base drawer when using an arbitrary drawing method.
            /// </summary>
            abstract class BaseDrawer : IDisposable
            {
                bool m_Disposed;

                protected GraphicsBuffer m_GraphicsBuffer = new(GraphicsBuffer.Target.IndirectArguments, 1, GraphicsBuffer.IndirectDrawIndexedArgs.size);
                protected GraphicsBuffer.IndirectDrawIndexedArgs[] m_CommandData = new GraphicsBuffer.IndirectDrawIndexedArgs[1];
                protected ComputeBuffer m_ElementBuffer;
                protected Material m_ShaderMaterial;
                protected MaterialPropertyBlock m_ShaderMaterialPropertyBlock;

                /// <undoc/>
                public void Dispose()
                {
                    // Finish if disposed.
                    if (m_Disposed)
                        return;

                    m_GraphicsBuffer?.Dispose();
                    m_GraphicsBuffer = null;
                    m_CommandData = null;

                    m_ElementBuffer?.Dispose();
                    m_ElementBuffer = null;

                    m_ShaderMaterialPropertyBlock = null;

                    if (m_ShaderMaterial != null)
                    {
                        Resources.UnloadAsset(m_ShaderMaterial);
                        m_ShaderMaterial = null;
                    }

                    // Flag as disposed.
                    m_Disposed = true;
                }

                /// <undoc/>
                public abstract void Draw(CommandBuffer rendererCommandBuffer, ref PhysicsWorld.DrawResults drawResults, float thickness, float fillAlpha, PhysicsWorld.TransformPlane transformPlane, ref Matrix4x4 transformPlaneCustomMatrix);
            }

            /// <summary>
            /// Polygon Geometry Drawer.
            /// </summary>
            sealed class PolygonGeometryDrawer : BaseDrawer
            {
                /// <undoc/>
                public PolygonGeometryDrawer()
                {
                    m_ShaderMaterial = PhysicsWorld_GetRenderMaterial("Physics2D/DrawElements/SDF_PolygonGeometry.mat", "Hidden/Physics2D/SDF_PolygonGeometry");
                    m_ShaderMaterialPropertyBlock = new MaterialPropertyBlock();
                }

                /// <undoc/>
                public override void Draw(CommandBuffer rendererCommandBuffer, ref PhysicsWorld.DrawResults drawResults, float thickness, float fillAlpha, PhysicsWorld.TransformPlane transformPlane, ref Matrix4x4 transformPlaneCustomMatrix)
                {
                    var polygonGeometryElements = drawResults.polygonGeometryArray;
                    var count = polygonGeometryElements.Length;
                    if (count == 0)
                        return;

                    using (s_DrawWorldsPolygonCommandMarker.Auto())
                    {

                        // Set-up command buffer.
                        m_CommandData[0].indexCountPerInstance = GetMesh().GetIndexCount(0);
                        m_CommandData[0].instanceCount = (uint)count;
                        m_GraphicsBuffer.SetData(m_CommandData);

                        // Set-up compute buffer.
                        if (m_ElementBuffer == null)
                        {
                            m_ElementBuffer = new ComputeBuffer(count, PhysicsWorld.DrawResults.PolygonGeometryElement.Size());
                        }
                        else if (m_ElementBuffer.count < count)
                        {
                            m_ElementBuffer.Release();
                            m_ElementBuffer = new ComputeBuffer(count, PhysicsWorld.DrawResults.PolygonGeometryElement.Size());
                        }
                        m_ElementBuffer.SetData(polygonGeometryElements);

                        // Set up the material property block.
                        m_ShaderMaterialPropertyBlock.SetBuffer(s_ElementBufferShaderProperty, m_ElementBuffer);
                        m_ShaderMaterialPropertyBlock.SetInteger(s_TransformPlaneShaderProperty, (int)transformPlane);
                        m_ShaderMaterialPropertyBlock.SetMatrix(s_TransformPlaneMatrixShaderProperty, transformPlaneCustomMatrix);
                        m_ShaderMaterialPropertyBlock.SetFloat(s_ThicknessShaderProperty, thickness);
                        m_ShaderMaterialPropertyBlock.SetFloat(s_FillAlphaShaderProperty, fillAlpha);

                        // Draw to the renderer command buffer.
                        rendererCommandBuffer.DrawMeshInstancedIndirect(GetMesh(), 0, m_ShaderMaterial, 0, m_GraphicsBuffer, 0, m_ShaderMaterialPropertyBlock);

                    }
                }
            }

            /// <summary>
            /// Circle Geometry Drawer.
            /// </summary>
            sealed class CircleGeometryDrawer : BaseDrawer
            {
                /// <undoc/>
                public CircleGeometryDrawer()
                {
                    m_ShaderMaterial = PhysicsWorld_GetRenderMaterial("Physics2D/DrawElements/SDF_CircleGeometry.mat", "Hidden/Physics2D/SDF_CircleGeometry");
                    m_ShaderMaterialPropertyBlock = new MaterialPropertyBlock();
                }

                /// <undoc/>
                public override void Draw(CommandBuffer rendererCommandBuffer, ref PhysicsWorld.DrawResults drawResults, float thickness, float fillAlpha, PhysicsWorld.TransformPlane transformPlane, ref Matrix4x4 transformPlaneCustomMatrix)
                {
                    var circleGeometryElements = drawResults.circleGeometryArray;
                    var count = circleGeometryElements.Length;
                    if (count == 0)
                        return;

                    using (s_DrawWorldsCircleCommandMarker.Auto())
                    {

                        // Set-up command buffer.
                        m_CommandData[0].indexCountPerInstance = GetMesh().GetIndexCount(0);
                        m_CommandData[0].instanceCount = (uint)count;
                        m_GraphicsBuffer.SetData(m_CommandData);

                        // Set-up compute buffer.
                        if (m_ElementBuffer == null)
                        {
                            m_ElementBuffer = new ComputeBuffer(count, PhysicsWorld.DrawResults.CircleGeometryElement.Size());
                        }
                        else if (m_ElementBuffer.count < count)
                        {
                            m_ElementBuffer.Release();
                            m_ElementBuffer = new ComputeBuffer(count, PhysicsWorld.DrawResults.CircleGeometryElement.Size());
                        }
                        m_ElementBuffer.SetData(circleGeometryElements);

                        // Set up the material property block.
                        m_ShaderMaterialPropertyBlock.SetBuffer(s_ElementBufferShaderProperty, m_ElementBuffer);
                        m_ShaderMaterialPropertyBlock.SetInteger(s_TransformPlaneShaderProperty, (int)transformPlane);
                        m_ShaderMaterialPropertyBlock.SetMatrix(s_TransformPlaneMatrixShaderProperty, transformPlaneCustomMatrix);
                        m_ShaderMaterialPropertyBlock.SetFloat(s_ThicknessShaderProperty, thickness);
                        m_ShaderMaterialPropertyBlock.SetFloat(s_FillAlphaShaderProperty, fillAlpha);

                        // Draw to the renderer command buffer.
                        rendererCommandBuffer.DrawMeshInstancedIndirect(GetMesh(), 0, m_ShaderMaterial, 0, m_GraphicsBuffer, 0, m_ShaderMaterialPropertyBlock);

                    }
                }
            }

            /// <summary>
            /// Capsule Geometry Drawer.
            /// </summary>
            sealed class CapsuleGeometryDrawer : BaseDrawer
            {
                /// <undoc/>
                public CapsuleGeometryDrawer()
                {
                    m_ShaderMaterial = PhysicsWorld_GetRenderMaterial("Physics2D/DrawElements/SDF_CapsuleGeometry.mat", "Hidden/Physics2D/SDF_CapsuleGeometry");
                    m_ShaderMaterialPropertyBlock = new MaterialPropertyBlock();
                }

                /// <undoc/>
                public override void Draw(CommandBuffer rendererCommandBuffer, ref PhysicsWorld.DrawResults drawResults, float thickness, float fillAlpha, PhysicsWorld.TransformPlane transformPlane, ref Matrix4x4 transformPlaneCustomMatrix)
                {
                    var capsuleGeometryElements = drawResults.capsuleGeometryArray;
                    var count = capsuleGeometryElements.Length;
                    if (count == 0)
                        return;

                    using (s_DrawWorldsCapsuleCommandMarker.Auto())
                    {

                        // Set-up command buffer.
                        m_CommandData[0].indexCountPerInstance = GetMesh().GetIndexCount(0);
                        m_CommandData[0].instanceCount = (uint)count;
                        m_GraphicsBuffer.SetData(m_CommandData);

                        // Set-up compute buffer.
                        if (m_ElementBuffer == null)
                        {
                            m_ElementBuffer = new ComputeBuffer(count, PhysicsWorld.DrawResults.CapsuleGeometryElement.Size());
                        }
                        else if (m_ElementBuffer.count < count)
                        {
                            m_ElementBuffer.Release();
                            m_ElementBuffer = new ComputeBuffer(count, PhysicsWorld.DrawResults.CapsuleGeometryElement.Size());
                        }
                        m_ElementBuffer.SetData(capsuleGeometryElements);

                        // Set up the material property block.
                        m_ShaderMaterialPropertyBlock.SetBuffer(s_ElementBufferShaderProperty, m_ElementBuffer);
                        m_ShaderMaterialPropertyBlock.SetInteger(s_TransformPlaneShaderProperty, (int)transformPlane);
                        m_ShaderMaterialPropertyBlock.SetMatrix(s_TransformPlaneMatrixShaderProperty, transformPlaneCustomMatrix);
                        m_ShaderMaterialPropertyBlock.SetFloat(s_ThicknessShaderProperty, thickness);
                        m_ShaderMaterialPropertyBlock.SetFloat(s_FillAlphaShaderProperty, fillAlpha);

                        // Draw to the renderer command buffer.
                        rendererCommandBuffer.DrawMeshInstancedIndirect(GetMesh(), 0, m_ShaderMaterial, 0, m_GraphicsBuffer, 0, m_ShaderMaterialPropertyBlock);

                    }
                }
            }

            /// <summary>
            /// Line Drawer.
            /// </summary>
            sealed class LineDrawer : BaseDrawer
            {
                /// <undoc/>
                public LineDrawer()
                {
                    m_ShaderMaterial = PhysicsWorld_GetRenderMaterial("Physics2D/DrawElements/SDF_Line.mat", "Hidden/Physics2D/SDF_Line");
                    m_ShaderMaterialPropertyBlock = new MaterialPropertyBlock();
                }

                /// <undoc/>
                public override void Draw(CommandBuffer rendererCommandBuffer, ref PhysicsWorld.DrawResults drawResults, float thickness, float fillAlpha, PhysicsWorld.TransformPlane transformPlane, ref Matrix4x4 transformPlaneCustomMatrix)
                {
                    var lineElements = drawResults.lineArray;
                    var count = lineElements.Length;
                    if (count == 0)
                        return;

                    using (s_DrawWorldsLineCommandMarker.Auto())
                    {

                        // Set-up command buffer.
                        m_CommandData[0].indexCountPerInstance = GetMesh().GetIndexCount(0);
                        m_CommandData[0].instanceCount = (uint)count;
                        m_GraphicsBuffer.SetData(m_CommandData);

                        // Set-up compute buffer.
                        if (m_ElementBuffer == null)
                        {
                            m_ElementBuffer = new ComputeBuffer(count, PhysicsWorld.DrawResults.LineElement.Size());
                        }
                        else if (m_ElementBuffer.count < count)
                        {
                            m_ElementBuffer.Release();
                            m_ElementBuffer = new ComputeBuffer(count, PhysicsWorld.DrawResults.LineElement.Size());
                        }
                        m_ElementBuffer.SetData(lineElements);

                        // Set up the material property block.
                        m_ShaderMaterialPropertyBlock.SetBuffer(s_ElementBufferShaderProperty, m_ElementBuffer);
                        m_ShaderMaterialPropertyBlock.SetInteger(s_TransformPlaneShaderProperty, (int)transformPlane);
                        m_ShaderMaterialPropertyBlock.SetMatrix(s_TransformPlaneMatrixShaderProperty, transformPlaneCustomMatrix);
                        m_ShaderMaterialPropertyBlock.SetFloat(s_ThicknessShaderProperty, thickness);

                        // Draw to the renderer command buffer.
                        rendererCommandBuffer.DrawMeshInstancedIndirect(GetMesh(), 0, m_ShaderMaterial, 0, m_GraphicsBuffer, 0, m_ShaderMaterialPropertyBlock);

                    }
                }
            }

            /// <summary>
            /// Point Drawer.
            /// </summary>
            sealed class PointDrawer : BaseDrawer
            {
                /// <undoc/>
                public PointDrawer()
                {
                    m_ShaderMaterial = PhysicsWorld_GetRenderMaterial("Physics2D/DrawElements/SDF_Point.mat", "Hidden/Physics2D/SDF_Point");
                    m_ShaderMaterialPropertyBlock = new MaterialPropertyBlock();
                }

                /// <undoc/>
                public override void Draw(CommandBuffer rendererCommandBuffer, ref PhysicsWorld.DrawResults drawResults, float thickness, float fillAlpha, PhysicsWorld.TransformPlane transformPlane, ref Matrix4x4 transformPlaneCustomMatrix)
                {
                    var pointElements = drawResults.pointArray;
                    var count = pointElements.Length;
                    if (count == 0)
                        return;

                    using (s_DrawWorldsPointCommandMarker.Auto())
                    {

                        // Set-up command buffer.
                        m_CommandData[0].indexCountPerInstance = GetMesh().GetIndexCount(0);
                        m_CommandData[0].instanceCount = (uint)count;
                        m_GraphicsBuffer.SetData(m_CommandData);

                        // Set-up compute buffer.
                        if (m_ElementBuffer == null)
                        {
                            m_ElementBuffer = new ComputeBuffer(count, PhysicsWorld.DrawResults.PointElement.Size());
                        }
                        else if (m_ElementBuffer.count < count)
                        {
                            m_ElementBuffer.Release();
                            m_ElementBuffer = new ComputeBuffer(count, PhysicsWorld.DrawResults.PointElement.Size());
                        }
                        m_ElementBuffer.SetData(pointElements);

                        // Set up the material property block.
                        m_ShaderMaterialPropertyBlock.SetBuffer(s_ElementBufferShaderProperty, m_ElementBuffer);
                        m_ShaderMaterialPropertyBlock.SetInteger(s_TransformPlaneShaderProperty, (int)transformPlane);
                        m_ShaderMaterialPropertyBlock.SetMatrix(s_TransformPlaneMatrixShaderProperty, transformPlaneCustomMatrix);

                        // Draw to the renderer command buffer.
                        rendererCommandBuffer.DrawMeshInstancedIndirect(GetMesh(), 0, m_ShaderMaterial, 0, m_GraphicsBuffer, 0, m_ShaderMaterialPropertyBlock);

                    }
                }
            }
        }
    }
}
