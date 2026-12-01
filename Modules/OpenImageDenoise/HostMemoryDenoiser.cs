// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Threading;
using Unity.Scripting.LifecycleManagement;
using UnityEngine.Scripting;

namespace UnityEngine.Rendering.Denoising
{
    /// <summary>
    /// Denoises images held in host memory -- NativeArray or raw pointers -- through the OIDN
    /// native API. "Host" describes where the buffers live, not where the work runs: the OIDN
    /// device is a constructor parameter and auto-selects by default, so this may well denoise
    /// on a GPU.
    ///
    /// Used by CommandBufferDenoiser, and by the C++ LightBaker through the ICALL bridge below.
    ///
    /// Thread-safe: each instance owns its OIDN device and filter, so several can denoise in
    /// parallel on different threads (one per lightmap, for instance).
    /// </summary>
    internal partial class HostMemoryDenoiser : IDisposable
    {
        /// <summary>
        /// Enable verbose OIDN logging (queries physical devices, shows device type, etc.)
        /// </summary>
        [NoAutoStaticsCleanup] // diagnostic toggle; survives a code reload
        internal static bool VerboseLogging { get; set; } = OIDNVerboseEnvRequested();

        // OIDN itself reads OIDN_VERBOSE at device creation; honoring it here extends the
        // same switch to this layer's device logging, so a CI job can turn on diagnostics
        // through its environment.
        static bool OIDNVerboseEnvRequested() =>
            int.TryParse(Environment.GetEnvironmentVariable("OIDN_VERBOSE"), out var level) && level > 0;

        // Per-instance OIDN resources (thread-safe when not shared)
        private OIDNDevice m_Device;
        private OIDNFilter m_Filter;
        private OIDNBuffer m_ImageRGBA;

        /// <summary>
        /// False when the requested OIDN device or the filter could not be created
        /// (e.g. the device type is not available on this machine).
        /// </summary>
        public bool IsValid => m_Device.IsValid && m_Filter.IsValid;

        private int m_Width;
        private int m_Height;
        private bool m_Disposed;

        /// <summary>
        /// Create a new host-memory denoiser.
        /// </summary>
        /// <param name="width">Width of the image to denoise</param>
        /// <param name="height">Height of the image to denoise</param>
        /// <param name="filterHint">Filter optimization hint (Lightmap, CameraSpace, etc.)</param>
        /// <param name="maxMemoryUsageMB">Maximum memory usage in MB (default 1024)</param>
        /// <param name="deviceType">OIDN device to run on. Default auto-selects, preferring a GPU</param>
        public HostMemoryDenoiser(int width, int height, FilterHint filterHint, int maxMemoryUsageMB = 1024, OIDNDeviceType deviceType = OIDNDeviceType.Default)
        {
            m_Width = width;
            m_Height = height;
            // Caught once here: every later native call would throw the same thing.
            try
            {
                if (VerboseLogging)
                    LogPhysicalDevices();

                m_Device = OIDNNative.oidnNewDevice(deviceType);
            }
            catch (DllNotFoundException e)
            {
                Debug.LogError($"HostMemoryDenoiser: the OpenImageDenoise native library is not available: {e.Message}");
                return;
            }

            if (!m_Device.IsValid)
            {
                // Not LogError: an unavailable device is an expected outcome callers query
                // through IsValid, and tests that probe invalid devices run with clean logs.
                if (VerboseLogging)
                    Debug.Log($"HostMemoryDenoiser: no OIDN device of type {deviceType} is available");
                return;
            }

            if (VerboseLogging)
                OIDNNative.oidnSetDeviceInt(m_Device, "verbose", 4);

            // Commit device configuration
            OIDNNative.oidnCommitDevice(m_Device);

            // Log created device type
            if (VerboseLogging)
            {
                LogCreatedDeviceType();
            }

            // Check for device errors
            if (!CheckError("Device initialization"))
            {
                return;
            }

            m_Filter = OIDNNative.oidnNewFilter(m_Device, IsLightmapFilter(filterHint) ? "RTLightmap" : "RT");
            if (!m_Filter.IsValid)
            {
                Debug.LogError("HostMemoryDenoiser: Failed to create OIDN filter");
                return;
            }

            // Every filter parameter derives from constructor state, so they are set once
            // here; the denoise methods only bind images and commit.
            OIDNNative.oidnSetFilterInt(m_Filter, "maxMemoryMB", maxMemoryUsageMB);
            OIDNNative.oidnSetFilterInt(m_Filter, "quality", (int)FilterHintToOIDNQuality(filterHint));

            // The color input is HDR radiance. Only the "RT" filter has an "hdr" parameter;
            // "RTLightmap" is implicitly HDR and rejects unknown parameters.
            if (!IsLightmapFilter(filterHint))
                OIDNNative.oidnSetFilterBool(m_Filter, "hdr", true);
        }

        /// <summary>
        /// Denoise a CPU buffer.
        /// The buffer is always float4 (RGBA) per pixel; channelCount selects what is denoised:
        /// 3 denoises .xyz (.w passes through), 4 additionally denoises .w as a separate image,
        /// 1 denoises .w (GetResult replicates the result to .xyz and keeps the original .w).
        /// Call GetResult to read the denoised image back.
        /// </summary>
        /// <param name="srcHostPtr">Pointer to CPU-accessible buffer (float4 per pixel)</param>
        /// <param name="channelCount">Number of channels (1, 3, or 4)</param>
        /// <returns>True on success.</returns>
        public unsafe bool DenoiseCPUBuffer(void* srcHostPtr, int channelCount)
        {
            Debug.Assert(srcHostPtr != null, "DenoiseCPUBuffer needs a buffer; callers validate their own inputs.");

            // Validate channel count (OIDN supports 1, 3, or 4 channels, not 2)
            if (channelCount < 1 || channelCount == 2 || channelCount > 4)
                return false;

            bool denoiseRGB = channelCount >= 3;
            bool denoiseSingleChannel = channelCount == 1 || channelCount == 4;

            int texelCount = m_Width * m_Height;
            UIntPtr pixelStride = (UIntPtr)(sizeof(float) * 4);
            UIntPtr bufferSize = (UIntPtr)(texelCount * sizeof(float) * 4);

            // Request Device storage explicitly: the default (Managed / USM shared) makes the
            // Level Zero driver migrate the buffer between CPU and GPU domains, which
            // aborts the process inside the driver on Arc dGPUs (driver 32.0.101.8805). The buffer is only accessed
            // through oidnWriteBuffer / oidnReadBuffer, so host visibility is not needed.
            // On CPU devices OIDN falls back to host storage internally.
            if (!m_ImageRGBA.IsValid)
            {
                m_ImageRGBA = OIDNNative.oidnNewBufferWithStorage(m_Device, bufferSize, OIDNStorage.Device);
                if (!m_ImageRGBA.IsValid)
                {
                    Debug.LogError("HostMemoryDenoiser: Failed to create image buffer");
                    return false;
                }
            }

            OIDNNative.oidnWriteBuffer(m_ImageRGBA, UIntPtr.Zero, bufferSize, (IntPtr)srcHostPtr);

            // Drop guides a previous DenoiseMultiAOV left bound to the filter.
            OIDNNative.oidnUnsetFilterImage(m_Filter, "albedo");
            OIDNNative.oidnUnsetFilterImage(m_Filter, "normal");

            if (denoiseRGB)
            {
                OIDNNative.oidnSetFilterImage(m_Filter, "color", m_ImageRGBA,
                    OIDNFormat.Float3, (UIntPtr)m_Width, (UIntPtr)m_Height,
                    UIntPtr.Zero, pixelStride, UIntPtr.Zero);
                OIDNNative.oidnSetFilterImage(m_Filter, "output", m_ImageRGBA,
                    OIDNFormat.Float3, (UIntPtr)m_Width, (UIntPtr)m_Height,
                    UIntPtr.Zero, pixelStride, UIntPtr.Zero);

                OIDNNative.oidnCommitFilter(m_Filter);
                OIDNNative.oidnExecuteFilter(m_Filter);

                if (!CheckError("RGB denoising"))
                    return false;
            }

            if (denoiseSingleChannel)
            {
                UIntPtr alphaOffset = (UIntPtr)(sizeof(float) * 3);
                UIntPtr outputOffset = channelCount == 1 ? UIntPtr.Zero : alphaOffset;

                OIDNNative.oidnSetFilterImage(m_Filter, "color", m_ImageRGBA,
                    OIDNFormat.Float, (UIntPtr)m_Width, (UIntPtr)m_Height,
                    alphaOffset, pixelStride, UIntPtr.Zero);
                OIDNNative.oidnSetFilterImage(m_Filter, "output", m_ImageRGBA,
                    OIDNFormat.Float, (UIntPtr)m_Width, (UIntPtr)m_Height,
                    outputOffset, pixelStride, UIntPtr.Zero);

                OIDNNative.oidnCommitFilter(m_Filter);
                OIDNNative.oidnExecuteFilter(m_Filter);

                if (!CheckError("Alpha denoising"))
                    return false;
            }

            return true;
        }

        /// <summary>
        /// Get the denoised result and write to output buffer.
        /// </summary>
        /// <param name="dstHostPtr">Pointer to output buffer (float4 per pixel)</param>
        /// <param name="channelCount">Number of channels (1, 3, or 4)</param>
        /// <returns>True on success.</returns>
        public unsafe bool GetResult(float* dstHostPtr, int channelCount)
        {
            Debug.Assert(dstHostPtr != null, "GetResult needs a buffer; callers validate their own inputs.");

            if (!m_ImageRGBA.IsValid)
                return false;

            int texelCount = m_Width * m_Height;
            UIntPtr bufferSize = (UIntPtr)(texelCount * sizeof(float) * 4);

            OIDNNative.oidnReadBuffer(m_ImageRGBA, UIntPtr.Zero, bufferSize, (IntPtr)dstHostPtr);
            if (!CheckError("Result readback"))
                return false;

            if (channelCount == 1)
            {
                Vector4* dstPtr = (Vector4*)dstHostPtr;
                for (int i = 0; i < texelCount; i++)
                {
                    Vector4 texel = dstPtr[i];
                    texel.y = texel.x;
                    texel.z = texel.x;
                    dstPtr[i] = texel;
                }
            }

            return true;
        }

        // Multi-AOV state, used by CommandBufferDenoiser through SetAOVBuffer + DenoiseMultiAOV.
        private unsafe void* m_ColorPtr;
        private unsafe void* m_AlbedoPtr;
        private unsafe void* m_NormalPtr;

        private OIDNBuffer m_ImageColor;
        private OIDNBuffer m_ImageAlbedo;
        private OIDNBuffer m_ImageNormal;

        /// <summary>
        /// Set an AOV buffer for multi-AOV denoising.
        /// Call this for color, albedo, and normal buffers, then call DenoiseMultiAOV().
        /// </summary>
        /// <param name="type">Which input image the buffer supplies</param>
        /// <param name="data">Pointer to float4 buffer</param>
        public unsafe void SetAOVBuffer(DenoiseBufferType type, void* data)
        {
            switch (type)
            {
                case DenoiseBufferType.Color: m_ColorPtr = data; break;
                case DenoiseBufferType.Albedo: m_AlbedoPtr = data; break;
                case DenoiseBufferType.Normal: m_NormalPtr = data; break;
                default: Debug.Assert(false, $"Unknown buffer type: {type}"); break;
            }
        }

        /// <summary>
        /// Execute multi-AOV denoising using color + optional albedo/normal inputs.
        /// Call SetAOVBuffer() for each input first, then call this method.
        /// Result is written in-place to the color buffer.
        /// </summary>
        /// <returns>True on success.</returns>
        public unsafe bool DenoiseMultiAOV()
        {
            if (m_ColorPtr == null)
                return false;

            int texelCount = m_Width * m_Height;
            UIntPtr pixelStride = (UIntPtr)(sizeof(float) * 4);
            UIntPtr bufferSize = (UIntPtr)(texelCount * sizeof(float) * 4);

            // GPU OIDN devices cannot access the CPU-side AOV pointers directly; stage
            // through Device-storage buffers (see the storage comment in DenoiseCPUBuffer).
            if (!m_ImageColor.IsValid)
                m_ImageColor = OIDNNative.oidnNewBufferWithStorage(m_Device, bufferSize, OIDNStorage.Device);
            if (!m_ImageColor.IsValid)
            {
                Debug.LogError("HostMemoryDenoiser: Failed to create color buffer");
                return false;
            }
            OIDNNative.oidnWriteBuffer(m_ImageColor, UIntPtr.Zero, bufferSize, (IntPtr)m_ColorPtr);
            OIDNNative.oidnSetFilterImage(m_Filter, "color", m_ImageColor,
                OIDNFormat.Float3, (UIntPtr)m_Width, (UIntPtr)m_Height,
                UIntPtr.Zero, pixelStride, UIntPtr.Zero);

            OIDNNative.oidnSetFilterImage(m_Filter, "output", m_ImageColor,
                OIDNFormat.Float3, (UIntPtr)m_Width, (UIntPtr)m_Height,
                UIntPtr.Zero, pixelStride, UIntPtr.Zero);

            if (m_AlbedoPtr != null)
            {
                if (!m_ImageAlbedo.IsValid)
                    m_ImageAlbedo = OIDNNative.oidnNewBufferWithStorage(m_Device, bufferSize, OIDNStorage.Device);
                if (!m_ImageAlbedo.IsValid)
                {
                    Debug.LogError("HostMemoryDenoiser: Failed to create albedo buffer");
                    return false;
                }
                OIDNNative.oidnWriteBuffer(m_ImageAlbedo, UIntPtr.Zero, bufferSize, (IntPtr)m_AlbedoPtr);
                OIDNNative.oidnSetFilterImage(m_Filter, "albedo", m_ImageAlbedo,
                    OIDNFormat.Float3, (UIntPtr)m_Width, (UIntPtr)m_Height,
                    UIntPtr.Zero, pixelStride, UIntPtr.Zero);
            }
            else
            {
                // Drop the stale filter image binding from previous request.
                OIDNNative.oidnUnsetFilterImage(m_Filter, "albedo");
            }

            if (m_NormalPtr != null)
            {
                if (!m_ImageNormal.IsValid)
                    m_ImageNormal = OIDNNative.oidnNewBufferWithStorage(m_Device, bufferSize, OIDNStorage.Device);
                if (!m_ImageNormal.IsValid)
                {
                    Debug.LogError("HostMemoryDenoiser: Failed to create normal buffer");
                    return false;
                }
                OIDNNative.oidnWriteBuffer(m_ImageNormal, UIntPtr.Zero, bufferSize, (IntPtr)m_NormalPtr);
                OIDNNative.oidnSetFilterImage(m_Filter, "normal", m_ImageNormal,
                    OIDNFormat.Float3, (UIntPtr)m_Width, (UIntPtr)m_Height,
                    UIntPtr.Zero, pixelStride, UIntPtr.Zero);
            }
            else
            {
                OIDNNative.oidnUnsetFilterImage(m_Filter, "normal");
            }

            OIDNNative.oidnCommitFilter(m_Filter);
            OIDNNative.oidnExecuteFilter(m_Filter);

            if (!CheckError("Multi-AOV denoising"))
                return false;

            OIDNNative.oidnReadBuffer(m_ImageColor, UIntPtr.Zero, bufferSize, (IntPtr)m_ColorPtr);
            if (!CheckError("Multi-AOV readback"))
                return false;

            m_ColorPtr = null;
            m_AlbedoPtr = null;
            m_NormalPtr = null;

            return true;
        }

        /// <summary>
        /// Query and log all available physical OIDN devices.
        /// </summary>
        private static void LogPhysicalDevices()
        {
            int numDevices = OIDNNative.oidnGetNumPhysicalDevices();
            Debug.Log($"HostMemoryDenoiser: Found {numDevices} physical OIDN device(s)");

            for (int i = 0; i < numDevices; i++)
            {
                int deviceType = OIDNNative.oidnGetPhysicalDeviceInt(i, "type");
                IntPtr namePtr = OIDNNative.oidnGetPhysicalDeviceString(i, "name");
                string name = namePtr != IntPtr.Zero ? Marshal.PtrToStringAnsi(namePtr) : "(unknown)";

                Debug.Log($"  Device {i}: {name}, Type: {(OIDNDeviceType)deviceType}");
            }
        }

        /// <summary>
        /// Log the type of device that was created.
        /// </summary>
        private void LogCreatedDeviceType()
        {
            int deviceType = OIDNNative.oidnGetDeviceInt(m_Device, "type");
            Debug.Log($"HostMemoryDenoiser: Created OIDN device with type: {(OIDNDeviceType)deviceType}");
        }

        /// <summary>
        /// Check for OIDN errors and log them.
        /// </summary>
        private bool CheckError(string operation)
        {
            OIDNError error = OIDNNative.oidnGetDeviceError(m_Device, out IntPtr messagePtr);
            if (error == OIDNError.None)
                return true;

            string message = messagePtr != IntPtr.Zero ? Marshal.PtrToStringAnsi(messagePtr) : "Unknown error";
            Debug.LogError($"HostMemoryDenoiser: OIDN error during {operation}: {error} - {message}");
            return false;
        }

        /// <summary>
        /// Dispose and release all OIDN resources.
        /// </summary>
        public void Dispose()
        {
            if (m_Disposed)
                return;

            m_Disposed = true;

            // Release OIDN buffers
            if (m_ImageRGBA.IsValid)
                OIDNNative.oidnReleaseBuffer(m_ImageRGBA);
            if (m_ImageColor.IsValid)
                OIDNNative.oidnReleaseBuffer(m_ImageColor);
            if (m_ImageAlbedo.IsValid)
                OIDNNative.oidnReleaseBuffer(m_ImageAlbedo);
            if (m_ImageNormal.IsValid)
                OIDNNative.oidnReleaseBuffer(m_ImageNormal);

            // Release filter and device
            if (m_Filter.IsValid)
                OIDNNative.oidnReleaseFilter(m_Filter);
            if (m_Device.IsValid)
                OIDNNative.oidnReleaseDevice(m_Device);

            // IsValid must not report a released device as usable.
            m_Filter = default;
            m_Device = default;
        }

        // Entry points for the C++ bindings layer (OpenImageDenoise.bindings.cpp calls the
        // generated proxies from bake worker threads). They catch everything: a managed
        // exception unwinding into native code is undefined behaviour, so it has to stop here.

        // Thread-safe instance tracking
        [NoAutoStaticsCleanup] // emptied by DisposeInstancesBeforeUnload, which must also release the native resources
        internal static readonly ConcurrentDictionary<IntPtr, HostMemoryDenoiser> s_Instances = new ConcurrentDictionary<IntPtr, HostMemoryDenoiser>();
        [NoAutoStaticsCleanup] // handles are held by native code across a reload, so values must never be reused
        private static int s_NextHandle = 1;

        // Unlike AppDomain.DomainUnload this also runs under CoreCLR.
        [OnAssemblyUnloading]
        static void DisposeInstancesBeforeUnload()
        {
            foreach (var denoiser in s_Instances.Values)
                denoiser.Dispose();
            s_Instances.Clear();
        }

        /// <summary>
        /// Create a new denoiser instance (THREAD-SAFE). Called from C++ worker threads
        /// during lightmap baking.
        /// </summary>
        [RequiredByNativeCode]
        internal static IntPtr HostMemoryDenoiser_Create(int width, int height, FilterHint filterHint, int maxMemoryMB, OIDNDeviceType deviceType)
        {
            try
            {
                var denoiser = new HostMemoryDenoiser(width, height, filterHint, maxMemoryMB, deviceType);

                // The C++ bridge treats any non-zero handle as successful initialization,
                // and the editor's support probe believes it.
                if (!denoiser.IsValid)
                {
                    denoiser.Dispose();
                    return IntPtr.Zero;
                }

                // Thread-safe handle generation
                IntPtr handle = new IntPtr(Interlocked.Increment(ref s_NextHandle));

                // Thread-safe dictionary add
                s_Instances[handle] = denoiser;

                return handle;
            }
            catch (Exception e)
            {
                Debug.LogError($"HostMemoryDenoiser.CreateForICall failed: {e.Message}");
                return IntPtr.Zero;
            }
        }

        /// <summary>
        /// Destroy a denoiser instance (THREAD-SAFE).
        /// </summary>
        [RequiredByNativeCode]
        internal static void HostMemoryDenoiser_Destroy(IntPtr handle)
        {
            try
            {
                if (s_Instances.TryRemove(handle, out var denoiser))
                {
                    denoiser.Dispose();
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"HostMemoryDenoiser.DestroyForICall failed: {e.Message}");
            }
        }

        /// <summary>
        /// Denoise a buffer (THREAD-SAFE). Called from C++ worker threads during lightmap
        /// baking.
        /// </summary>
        [RequiredByNativeCode]
        internal static unsafe int HostMemoryDenoiser_DenoiseBuffer(IntPtr handle, IntPtr dataIn, int channelCount)
        {
            try
            {
                if (s_Instances.TryGetValue(handle, out var denoiser))
                    return denoiser.DenoiseCPUBuffer((void*)dataIn, channelCount) ? 0 : -1;
                return -1;
            }
            catch (Exception e)
            {
                Debug.LogError($"HostMemoryDenoiser.DenoiseBufferForICall failed: {e.Message}");
                return -1;
            }
        }

        /// <summary>
        /// Get the denoised result (THREAD-SAFE).
        /// </summary>
        [RequiredByNativeCode]
        internal static unsafe int HostMemoryDenoiser_GetResult(IntPtr handle, IntPtr dataOut, int channelCount)
        {
            try
            {
                if (s_Instances.TryGetValue(handle, out var denoiser))
                    return denoiser.GetResult((float*)dataOut, channelCount) ? 0 : -1;
                return -1;
            }
            catch (Exception e)
            {
                Debug.LogError($"HostMemoryDenoiser.GetResultForICall failed: {e.Message}");
                return -1;
            }
        }

        static bool IsLightmapFilter(FilterHint hint) =>
            hint == FilterHint.Lightmap || hint == FilterHint.LightmapPreview;

        static OIDNQuality FilterHintToOIDNQuality(FilterHint hint) => hint switch
        {
            FilterHint.CameraSpace => OIDNQuality.High,
            FilterHint.CameraSpacePreview => OIDNQuality.Balanced,
            FilterHint.Lightmap => OIDNQuality.High,
            FilterHint.LightmapPreview => OIDNQuality.Fast,
            _ => OIDNQuality.High
        };
    }
}
