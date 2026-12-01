// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Text;
using System.Threading;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Scripting.APIUpdating;

namespace UnityEngine.Rendering.Denoising
{
    /// <summary>
    /// The CommandBufferDenoiser class can denoise images that are stored as render textures. The operations are asynchronous and are recorded in a command buffer.
    /// </summary>
    [MovedFrom(true, "UnityEngine.Rendering.Denoising", "Unity.Rendering.Denoising.Runtime")]
    public class CommandBufferDenoiser : IDisposable
    {
        private bool m_Disposed = false;

        #region Public API

        /// <summary>
        /// The state of a denoising operation.
        /// </summary>
        public enum State
        {
            /// <summary>
            /// The denoising operation failed.
            /// </summary>
            Failure = -1,
            /// <summary>
            /// The denoising operation was successful.
            /// </summary>
            Success = 0,
            /// <summary>
            /// The denoising operation is still executing.
            /// </summary>
            Executing = 1
        }

        /// <summary>
        /// Create a denoiser. Call <see cref="Init"/> before submitting requests.
        /// </summary>
        public CommandBufferDenoiser() {}

        /// <summary>
        /// Initialize the denoiser for the given image size.
        /// </summary>
        /// <param name="width">The width of the image buffer to be denoised.</param>
        /// <param name="height">The height of the image buffer to be denoised.</param>
        /// <returns>Returns the state of the initialization operation, whether __Success__ or __Failure__.</returns>
        public State Init(int width, int height)
        {
            // DenoisePass calls Init every frame and disposes between accumulation cycles,
            // so Init must revive a disposed instance and must not create the OIDN device
            // (that happens lazily in ExecuteDenoiseRequest).
            m_Disposed = false;

            m_RequestWidth = width;
            m_RequestHeight = height;
            return State.Success;
        }


        /// <summary>
        /// Disposes a denoiser.
        /// </summary>
        [Obsolete("CommandBufferDenoiser.DisposeDenoiser is obsolete. Use Dispose instead. (UnityUpgradable) -> Dispose()", false)]
        public void DisposeDenoiser() => Dispose();

        /// <summary>
        /// Disposes a denoiser
        /// </summary>
        public void Dispose()
        {
            if (m_Disposed)
                return;

            m_Disposed = true;

            // Wait for worker thread to complete before disposing resources: everything
            // released below (readback arrays, the OIDN denoiser) is in use on that thread.
            if (m_WorkerThread != null && m_WorkerThread.IsAlive)
            {
                if (!m_WorkerThread.Join(2000))
                {
                    Debug.LogWarning("CommandBufferDenoiser: worker thread still executing after 2s in Dispose(), waiting for it to complete");
                    m_WorkerThread.Join();
                }
                m_WorkerThread = null;
            }

            InternalReset();

            if (m_Denoiser != null)
            {
                m_Denoiser.Dispose();
                m_Denoiser = null;
            }

            InternalDestroy(m_DenoisedHistory);
            m_DenoisedHistory = null;

            InternalDestroy(m_ColorTexture);
            m_ColorTexture = null;

            InternalDestroy(m_AlbedoTexture);
            m_AlbedoTexture = null;

            InternalDestroy(m_NormalsTexture);
            m_NormalsTexture = null;
        }

        /// <summary>
        /// Create a denoising request using a render texture as input.
        /// </summary>
        /// <param name="cmd">The command buffer where Unity records the denoise request.</param>
        /// <param name="type">Which input image the render texture supplies.</param>
        /// <param name="src">The input texture used for denoising.</param>
        /// <returns>The state of the denoising operation. The valid states are __Success__ and __Failure__.</returns>
        public State DenoiseRequest(CommandBuffer cmd, DenoiseBufferType type, RenderTexture src)
        {
            if (m_Disposed)
            {
                Debug.LogError("Cannot call DenoiseRequest on a disposed CommandBufferDenoiser");
                return State.Failure;
            }

            // A null source is a caller bug, but returning keeps the failure defined.
            Debug.Assert(src != null, "DenoiseRequest requires a source texture.");
            if (src == null)
                return State.Failure;

            switch (type)
            {
                case DenoiseBufferType.Color:
                    m_AsyncColorDone = false;
                    DoReadBack(cmd, src, ref m_ColorTexture, ColorReadBack);
                    break;
                case DenoiseBufferType.Albedo:
                    m_AsyncAlbedoDone = false;
                    DoReadBack(cmd, src, ref m_AlbedoTexture, AlbedoReadBack);
                    m_UseAlbedo = true;
                    break;
                case DenoiseBufferType.Normal:
                    m_AsyncNormalDone = false;
                    DoReadBack(cmd, src, ref m_NormalsTexture, NormalsReadBack);
                    m_UseNormal = true;
                    break;
                default:
                    Debug.LogError($"Unknown buffer type in denoising request: {type}");
                    return State.Failure;
            }

            m_DenoiseLaunched = false;

            if (m_DenoisedHistory == null || m_DenoisedHistory.width != m_RequestWidth || m_DenoisedHistory.height != m_RequestHeight)
            {
                var format = GraphicsFormat.R32G32B32A32_SFloat;
                InternalDestroy(m_DenoisedHistory);
                m_DenoisedHistory = new Texture2D(m_RequestWidth, m_RequestHeight, format, TextureCreationFlags.None);
            }

            return State.Success;
        }

        /// <summary>
        /// Records a denoising request, naming the input by string.
        /// </summary>
        /// <param name="cmd">The command buffer where Unity records the denoise request.</param>
        /// <param name="type">"color", "albedo" or "normal".</param>
        /// <param name="src">The input texture used for denoising.</param>
        /// <returns>The state of the denoising operation. The valid states are __Success__ and __Failure__.</returns>
        [Obsolete("Use the DenoiseBufferType overload.", false)]
        public State DenoiseRequest(CommandBuffer cmd, string type, RenderTexture src)
        {
            if (!DenoiseBufferTypeName.TryParse(type, out var parsed))
            {
                Debug.LogError($"Unknown buffer type in denoising request: {type}");
                return State.Failure;
            }

            return DenoiseRequest(cmd, parsed, src);
        }

        /// <summary>
        /// Query the completion of a denoising request.
        /// </summary>
        /// <returns>Returns __Executing__ if the denoising operation is not yet completed. If denoising is completed, returns __Success__ or __Failure__.</returns>
        public State QueryCompletion()
        {
            if (m_Disposed)
            {
                Debug.LogError("Cannot call QueryCompletion on a disposed CommandBufferDenoiser");
                return State.Failure;
            }

            if (m_ReadbackFailed)
            {
                m_DenoiseLaunched = true;
                m_InternalState = State.Failure;
                return m_InternalState;
            }

            bool isReadbackDone = m_AsyncColorDone
                && (!m_UseAlbedo || m_AsyncAlbedoDone)
                && (!m_UseNormal || m_AsyncNormalDone);

            if (m_RequestWidth == -1 || m_RequestHeight == -1)
                isReadbackDone = false;

            if (!isReadbackDone)
                return State.Executing;

            if (!m_DenoiseLaunched)
            {
                m_DenoiseLaunched = true;
                m_InternalState = State.Executing;
                m_WorkerThread = new Thread(ThreadWorker);
                m_WorkerThread.Start();
                return State.Executing;
            }

            if (m_InternalState != State.Executing)
                m_WorkerThread = null;

            return m_InternalState;
        }

        /// <summary>
        /// Retrieve the results of a denoise request.
        /// </summary>
        /// <param name="cmd">The command buffer where Unity records this operation.</param>
        /// <param name="dst">The destination texture that receives the denoise results.</param>
        /// <returns>Returns the state of the operation, whether __Success__ or __Failure__.</returns>
        public unsafe State GetResults(CommandBuffer cmd, RenderTexture dst)
        {
            if (m_Disposed)
            {
                Debug.LogError("Cannot call GetResults on a disposed CommandBufferDenoiser");
                return State.Failure;
            }

            if (m_DenoiseLaunched && m_InternalState == State.Failure)
            {
                InternalReset();
                return State.Failure;
            }

            if (!m_DenoiseLaunched || !m_ColorData.IsCreated || m_DenoisedHistory == null)
            {
                Debug.LogError("Cannot call GetResults without a completed denoise request");
                return State.Failure;
            }

            if (m_InternalState == State.Executing)
            {
                Debug.LogError("Cannot call GetResults while the denoise request is still executing");
                return State.Failure;
            }

            m_DenoisedHistory.SetPixelData<Vector4>(m_ColorData, 0);
            m_DenoisedHistory.Apply(false);
            cmd.CopyTexture(m_DenoisedHistory, 0, 0, 0, 0, m_RequestWidth, m_RequestHeight, dst, 0, 0, 0, 0);
            InternalReset();
            return State.Success;
        }

        /// <summary>
        /// Wait until the denoise request has finished executing.
        /// </summary>
        /// <param name="renderContext">The scriptable render context used for rendering.</param>
        /// <param name="cmd">The command buffer where Unity records this operation.</param>
        /// <returns>Returns the state of the operation, whether __Success__ or __Failure__.</returns>
        public State WaitForCompletion(ScriptableRenderContext renderContext, CommandBuffer cmd)
        {
            if (m_Disposed)
            {
                Debug.LogError("Cannot call WaitForCompletion on a disposed CommandBufferDenoiser");
                return State.Failure;
            }

            cmd.WaitAllAsyncReadbackRequests();

            renderContext.ExecuteCommandBuffer(cmd);
            cmd.Clear();
            renderContext.Submit();

            m_DenoiseLaunched = true;
            m_InternalState = ExecuteDenoiseRequest();
            return m_InternalState;
        }

        #endregion // Public API

        #region Internal Implementation

        internal static void InternalDestroy(Object obj)
        {
            if (obj != null)
            {
                Object.DestroyImmediate(obj);
            }
        }

        private void ThreadWorker()
        {
            try
            {
                ExecuteDenoiseRequest();
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                m_InternalState = State.Failure;
            }
        }

        internal unsafe State ExecuteDenoiseRequest()
        {
            if (m_Disposed)
            {
                m_InternalState = State.Failure;
                return m_InternalState;
            }

            if (m_RequestWidth == -1 || m_RequestHeight == -1)
            {
                m_InternalState = State.Failure;
                return m_InternalState;
            }

            if (m_UseNormal && !m_UseAlbedo)
            {
                Debug.LogError("CommandBufferDenoiser: a Normal buffer requires an Albedo buffer in the same request");
                m_InternalState = State.Failure;
                return m_InternalState;
            }

            int texelCount = m_RequestWidth * m_RequestHeight;
            if (!HasTexels(m_ColorData, texelCount)
                || (m_UseAlbedo && !HasTexels(m_AlbedoData, texelCount))
                || (m_UseNormal && !HasTexels(m_NormalData, texelCount)))
            {
                m_InternalState = State.Failure;
                return m_InternalState;
            }

            if (m_Denoiser != null && (m_DenoiserWidth != m_RequestWidth || m_DenoiserHeight != m_RequestHeight))
            {
                m_Denoiser.Dispose();
                m_Denoiser = null;
            }

            if (m_Denoiser is null)
            {
                m_Denoiser = new HostMemoryDenoiser(m_RequestWidth, m_RequestHeight, FilterHint.CameraSpace);
                m_DenoiserWidth = m_RequestWidth;
                m_DenoiserHeight = m_RequestHeight;
            }

            if (!m_Denoiser.IsValid)
            {
                m_InternalState = State.Failure;
                return m_InternalState;
            }

            float* ptrColor = (float*)NativeArrayUnsafeUtility.GetUnsafePtr(m_ColorData);
            bool denoised;

            if (m_UseAlbedo)
            {
                m_Denoiser.SetAOVBuffer(DenoiseBufferType.Color, (void*)ptrColor);
                m_Denoiser.SetAOVBuffer(DenoiseBufferType.Albedo, NativeArrayUnsafeUtility.GetUnsafePtr(m_AlbedoData));
                m_Denoiser.SetAOVBuffer(DenoiseBufferType.Normal,
                    m_UseNormal ? NativeArrayUnsafeUtility.GetUnsafePtr(m_NormalData) : null);

                denoised = m_Denoiser.DenoiseMultiAOV();
                if (!denoised)
                {
                    m_InternalState = State.Failure;
                    return m_InternalState;
                }
            }
            else
            {
                const int channels = 4;
                denoised = m_Denoiser.DenoiseCPUBuffer((void*)ptrColor, channels);
                if (!denoised)
                {
                    m_InternalState = State.Failure;
                    return m_InternalState;
                }

                denoised = m_Denoiser.GetResult(ptrColor, channels);
            }
            if (!denoised)
            {
                m_InternalState = State.Failure;
                return m_InternalState;
            }

            m_InternalState = State.Success;
            return m_InternalState;
        }

        static bool HasTexels(NativeArray<Vector4> data, int texelCount) => data.IsCreated && data.Length == texelCount;

        internal void InternalReset()
        {
            m_RequestGeneration++;

            m_RequestWidth = -1;
            m_RequestHeight = -1;
            m_AsyncColorDone = false;
            m_AsyncAlbedoDone = false;
            m_AsyncNormalDone = false;
            m_UseAlbedo = false;
            m_UseNormal = false;
            m_ReadbackFailed = false;
            m_DenoiseLaunched = false;

            if (m_ColorData.IsCreated)
            {
                m_ColorData.Dispose();
            }
            if (m_AlbedoData.IsCreated)
            {
                m_AlbedoData.Dispose();
            }
            if (m_NormalData.IsCreated)
            {
                m_NormalData.Dispose();
            }
        }

        internal void ColorReadBack(AsyncGPUReadbackRequest request, int generation)
        {
            if (AcceptReadBack(request, generation, ref m_ColorData))
                m_AsyncColorDone = true;
        }

        internal void AlbedoReadBack(AsyncGPUReadbackRequest request, int generation)
        {
            if (AcceptReadBack(request, generation, ref m_AlbedoData))
                m_AsyncAlbedoDone = true;
        }

        internal void NormalsReadBack(AsyncGPUReadbackRequest request, int generation)
        {
            if (AcceptReadBack(request, generation, ref m_NormalData))
                m_AsyncNormalDone = true;
        }

        bool AcceptReadBack(AsyncGPUReadbackRequest request, int generation, ref NativeArray<Vector4> data)
        {
            // The readback can complete after Dispose; recreating the buffer then would leak it.
            if (m_Disposed || generation != m_RequestGeneration)
                return false;

            if (request.hasError)
            {
                m_ReadbackFailed = true;
                return false;
            }

            var src = request.GetData<Vector4>();
            if (data.IsCreated)
                data.Dispose();
            data = new NativeArray<Vector4>(src.Length, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
            data.CopyFrom(src);
            return true;
        }

        internal void DoReadBack(CommandBuffer cmd, RenderTexture src, ref RenderTexture stagingTexture, Action<AsyncGPUReadbackRequest, int> callback)
        {
            int generation = m_RequestGeneration;
            Action<AsyncGPUReadbackRequest> onReadBack = request => callback(request, generation);

            const GraphicsFormat readBackFormat = GraphicsFormat.R32G32B32A32_SFloat;

            // If denoiser size and texture size does not match, then make a copy of the data in a new texture
            if (m_RequestWidth != src.width || m_RequestHeight != src.height)
            {
                if (stagingTexture == null || stagingTexture.width != m_RequestWidth || stagingTexture.height != m_RequestHeight
                    || stagingTexture.graphicsFormat != src.graphicsFormat)
                {
                    InternalDestroy(stagingTexture);
                    stagingTexture = new RenderTexture(m_RequestWidth, m_RequestHeight, 0, src.graphicsFormat);
                }
                cmd.CopyTexture(src, 0, 0, 0, 0, m_RequestWidth, m_RequestHeight, stagingTexture, 0, 0, 0, 0);
                cmd.RequestAsyncReadback(stagingTexture, 0, readBackFormat, onReadBack);
            }
            else
            {
                cmd.RequestAsyncReadback(src, 0, readBackFormat, onReadBack);
            }
        }

        HostMemoryDenoiser m_Denoiser = null;
        int m_DenoiserWidth;
        int m_DenoiserHeight;

        int m_RequestGeneration;
        bool m_ReadbackFailed = false;

        // The denoising runs in a worker thread when the user is using the async API (QueryCompletion instead of WaitForCompletion)
        Thread m_WorkerThread;
        NativeArray<Vector4> m_ColorData;
        bool m_AsyncColorDone = false;

        NativeArray<Vector4> m_AlbedoData;
        bool m_AsyncAlbedoDone = false;

        NativeArray<Vector4> m_NormalData;
        bool m_AsyncNormalDone = false;

        RenderTexture m_ColorTexture;
        RenderTexture m_AlbedoTexture;
        RenderTexture m_NormalsTexture;

        Texture2D m_DenoisedHistory;
        bool m_UseAlbedo = false;
        bool m_UseNormal = false;
        int m_RequestWidth = -1;
        int m_RequestHeight = -1;

        // The readback-done flags stay set until the next request, so the state machine needs
        // its own marker that this request's denoise already ran; without it a repeated
        // QueryCompletion after completion would denoise the same data again.
        bool m_DenoiseLaunched = false;

        // Written by the worker thread, read on the main thread; volatile so the buffer writes
        // that precede the worker's final state store are visible when the state is observed.
        volatile State m_InternalState = State.Success;

        #endregion // Internal Implementation
    }
}
