// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using UnityEngine.Bindings;

namespace UnityEngine.Rendering.Denoising
{
    /// <summary>
    /// Filter hint for denoising.
    /// </summary>
    public enum FilterHint
    {
        /// <summary>Camera space, generic ray tracing filter (slow, high quality)</summary>
        CameraSpace = 0,
        /// <summary>Camera space, generic ray tracing filter (fast, balanced quality)</summary>
        CameraSpacePreview = 1,
        /// <summary>Lightmap space, maximum quality (slow)</summary>
        Lightmap = 2,
        /// <summary>Lightmap space, draft quality (fast)</summary>
        LightmapPreview = 3
    }

    /// <summary>
    /// Which input image a buffer supplies to the denoiser.
    /// </summary>
    public enum DenoiseBufferType
    {
        /// <summary>The noisy image to denoise.</summary>
        Color = 0,
        /// <summary>Albedo guide image. Denoising uses it to preserve texture detail.</summary>
        Albedo = 1,
        /// <summary>Normal guide image. Denoising uses it to preserve geometric edges.</summary>
        Normal = 2
    }

    /// <summary>
    /// Which channels of a denoise buffer carry the signal. The buffer is always four floats
    /// per pixel; this selects what is denoised, not the memory layout.
    /// </summary>
    public enum DenoiseChannels
    {
        /// <summary>The signal is in .w. The result is replicated to .xyz and .w keeps the input value.</summary>
        SingleChannel = 1,
        /// <summary>.xyz is denoised and .w passes through unchanged.</summary>
        RGB = 3,
        /// <summary>.xyz is denoised and .w is denoised as its own single-channel image.</summary>
        RGBA = 4
    }

    static class DenoiseBufferTypeName
    {
        internal static bool TryParse(string name, out DenoiseBufferType type)
        {
            switch (name?.ToLowerInvariant())
            {
                case "color": type = DenoiseBufferType.Color; return true;
                case "albedo": type = DenoiseBufferType.Albedo; return true;
                case "normal": type = DenoiseBufferType.Normal; return true;
                default: type = default; return false;
            }
        }
    }

    /// <summary>
    /// Denoises images held in CPU-accessible memory with Intel Open Image Denoise.
    /// To denoise render textures through a command buffer, use <see cref="CommandBufferDenoiser"/>.
    /// </summary>
    [NativeHeader("Modules/OpenImageDenoise/OpenImageDenoise.bindings.h")]
    [StaticAccessor("DenoiserBindings::OpenImageDenoiser", StaticAccessorType.DoubleColon)]
    public class OpenImageDenoiser : IDisposable
    {
        /// <summary>
        /// True when OpenImageDenoise is supported on the current platform.
        /// </summary>
        public static bool IsSupported => true;

        internal IntPtr m_Ptr;
        internal bool m_OwnsPtr;
        private bool m_Disposed;
        internal HostMemoryDenoiser m_HostDenoiser;

        [NativeMethod(IsThreadSafe = true)]
        static extern IntPtr Internal_Create();

        [NativeMethod(IsThreadSafe = true)]
        static extern void Internal_Destroy(IntPtr ptr);

        /// <summary>
        /// Create a denoiser. Call <see cref="Initialize"/> before denoising.
        /// </summary>
        public OpenImageDenoiser()
        {
            m_Ptr = Internal_Create();
            m_OwnsPtr = true;
            m_Disposed = false;
        }
        /// <summary>
        /// Wrap an existing native denoiser instance without taking ownership of it.
        /// </summary>
        /// <param name="ptr">Pointer to the native instance.</param>
        public OpenImageDenoiser(IntPtr ptr)
        {
            m_Ptr = ptr;
            m_OwnsPtr = false;
            m_Disposed = false;
        }
        /// <summary>
        /// Release the denoiser's device, filter and buffers.
        /// </summary>
        public void Dispose()
        {
            if (m_Disposed)
                return;

            m_Disposed = true;

            if (m_HostDenoiser != null)
            {
                m_HostDenoiser.Dispose();
                m_HostDenoiser = null;
            }

            if (m_OwnsPtr && m_Ptr != IntPtr.Zero)
            {
                IntPtr ptrToDestroy = m_Ptr;
                m_Ptr = IntPtr.Zero;
                m_OwnsPtr = false;
                Internal_Destroy(ptrToDestroy);
            }
        }

        internal static class BindingsMarshaller
        {
            public static IntPtr ConvertToNative(OpenImageDenoiser obj) => obj.m_Ptr;
        }

        /// <summary>
        /// Initialize the denoiser for the given image size.
        /// </summary>
        /// <param name="width">Image width in pixels.</param>
        /// <param name="height">Image height in pixels.</param>
        /// <param name="filterHint">The kind of image being denoised; selects the OIDN filter.</param>
        /// <param name="deviceType">The OIDN device to denoise on.</param>
        /// <returns>True when the device and filter were created; false when the requested
        /// device is not available on this machine.</returns>
        public bool Initialize(int width, int height, FilterHint filterHint = FilterHint.Lightmap, OIDNDeviceType deviceType = OIDNDeviceType.Default)
        {
            // Re-initialization replaces the denoiser; dispose the previous one first or
            // its OIDN device and filter leak (no finalizer exists).
            m_HostDenoiser?.Dispose();

            int maxMemoryUsageMB = 1024;
            m_HostDenoiser = new HostMemoryDenoiser(width, height, filterHint, maxMemoryUsageMB, deviceType);
            return m_HostDenoiser.IsValid;
        }

        /// <summary>
        /// Denoise an image.
        /// </summary>
        /// <param name="type">Which input image the buffer supplies.</param>
        /// <param name="dataIn">The image to denoise, four floats per pixel.</param>
        /// <param name="channels">Which channels of the buffer carry the signal.</param>
        /// <returns>0 on success, -1 on failure.</returns>
        public unsafe int DenoiseBuffer(DenoiseBufferType type, float* dataIn, DenoiseChannels channels)
        {
            if (m_HostDenoiser == null || dataIn == null)
                return -1;

            // Albedo and normal guides belong to the multi-AOV path on CommandBufferDenoiser.
            if (type != DenoiseBufferType.Color)
                return -1;

            return m_HostDenoiser.DenoiseCPUBuffer((void*)dataIn, (int)channels) ? 0 : -1;
        }

        /// <summary>
        /// Denoise a buffer, naming the input by string.
        /// </summary>
        /// <param name="type">"color".</param>
        /// <param name="dataIn">The image to denoise, four floats per pixel.</param>
        /// <param name="channels">Which channels of the buffer carry the signal.</param>
        /// <returns>0 on success, -1 on failure.</returns>
        [Obsolete("Use the DenoiseBufferType overload.", false)]
        public unsafe int DenoiseBuffer(string type, float* dataIn, DenoiseChannels channels) =>
            DenoiseBufferTypeName.TryParse(type, out var parsed) ? DenoiseBuffer(parsed, dataIn, channels) : -1;

        /// <summary>
        /// Retrieve the denoised image.
        /// </summary>
        /// <param name="dataOut">The output buffer, four floats per pixel.</param>
        /// <param name="channels">Which channels of the buffer carry the signal.</param>
        /// <returns>0 on success, -1 on failure.</returns>
        public unsafe int GetResult(float* dataOut, DenoiseChannels channels)
        {
            if (m_HostDenoiser == null || dataOut == null)
                return -1;

            return m_HostDenoiser.GetResult(dataOut, (int)channels) ? 0 : -1;
        }
    }
}
