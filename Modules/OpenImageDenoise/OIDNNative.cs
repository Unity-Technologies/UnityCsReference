// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Runtime.InteropServices;

namespace UnityEngine.Rendering.Denoising
{
    // OIDN handle types (opaque pointers)
    [StructLayout(LayoutKind.Sequential)]
    internal struct OIDNDevice
    {
        public IntPtr ptr;

        public bool IsValid => ptr != IntPtr.Zero;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct OIDNFilter
    {
        public IntPtr ptr;

        public bool IsValid => ptr != IntPtr.Zero;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct OIDNBuffer
    {
        public IntPtr ptr;

        public bool IsValid => ptr != IntPtr.Zero;
    }

    // Matches OIDNDeviceType in oidn.h.
    /// <summary>
    /// The OIDN device to denoise on. Every backend besides <see cref="CPU"/> needs hardware
    /// and a driver that meet the requirements of the Open Image Denoise version Unity ships
    /// (2.5.1 at the time of writing); when they are not met, device creation fails and
    /// <see cref="OpenImageDenoiser.Initialize"/> returns false.
    /// </summary>
    public enum OIDNDeviceType
    {
        /// <summary>Select the best available device automatically, preferring a GPU and
        /// falling back to the CPU.</summary>
        Default = 0,
        /// <summary>Denoise on the CPU. Works on every platform the module ships for
        /// (x86 or x86-64 with SSE4.1, or ARM64).</summary>
        CPU = 1,
        /// <summary>Denoise on an Intel GPU through SYCL. Requires an Intel Xe architecture
        /// GPU or newer (Arc series, Iris Xe, Data Center GPU Flex/Max) and Intel Graphics
        /// Driver 31.0.101.4953 or newer on Windows, or the 20230323 GPGPU release or newer
        /// on Linux.</summary>
        SYCL = 2,
        /// <summary>Denoise on an NVIDIA GPU through CUDA. Requires a Turing-architecture
        /// GPU or newer and NVIDIA driver 528.33 or newer on Windows, 525.60.13 or newer
        /// on Linux.</summary>
        CUDA = 3,
        /// <summary>Denoise on an AMD GPU through HIP. Requires an RDNA 2 architecture GPU
        /// or newer and an AMD driver that provides the HIP runtime these binaries were
        /// built against (currently HIP 7).</summary>
        HIP = 4,
        /// <summary>Denoise on an Apple GPU through Metal. Requires Apple silicon (M1 or
        /// newer) and macOS 13 Ventura or newer.</summary>
        Metal = 5
    }

    internal enum OIDNFormat
    {
        Undefined = 0,
        // 32-bit single-precision floating-point scalar and vector formats
        Float = 1,
        Float2 = 2,
        Float3 = 3,
        Float4 = 4,
        // 16-bit half-precision floating-point scalar and vector formats
        Half = 257,
        Half2 = 258,
        Half3 = 259,
        Half4 = 260
    }

    internal enum OIDNQuality
    {
        Default = 0,    // default quality
        Fast = 4,       // high performance (for interactive/real-time preview rendering)
        Balanced = 5,   // balanced quality/performance (for interactive/real-time rendering)
        High = 6        // high quality (for final-frame rendering)
    }

    internal enum OIDNError
    {
        None = 0,                // no error occurred
        Unknown = 1,             // an unknown error occurred
        InvalidArgument = 2,     // an invalid argument was specified
        InvalidOperation = 3,    // the operation is not allowed
        OutOfMemory = 4,         // not enough memory to execute the operation
        UnsupportedHardware = 5, // the hardware (e.g. CPU) is not supported
        Cancelled = 6            // the operation was cancelled by the user
    }

    internal enum OIDNStorage
    {
        Undefined = 0,
        Host = 1,      // stored on the host, accessible by both host and device
        Device = 2,    // stored on the device, *not* accessible by the host
        Managed = 3    // automatically migrated between host and device
    }

    internal enum OIDNExternalMemoryTypeFlag
    {
        None = 0,
        OpaqueFD = 1 << 0,             // opaque POSIX file descriptor handle
        DmaBuf = 1 << 1,               // file descriptor handle for a Linux dma_buf
        OpaqueWin32 = 1 << 2,          // NT handle
        OpaqueWin32KMT = 1 << 3,       // global share (KMT) handle
        D3D11Texture = 1 << 4,         // NT handle referring to a Direct3D 11 texture resource
        D3D11TextureKMT = 1 << 5,      // global share (KMT) handle referring to a Direct3D 11 texture resource
        D3D11Resource = 1 << 6,        // NT handle referring to a Direct3D 11 resource
        D3D11ResourceKMT = 1 << 7,     // global share (KMT) handle referring to a Direct3D 11 resource
        D3D12Heap = 1 << 8,            // NT handle referring to a Direct3D 12 heap resource
        D3D12Resource = 1 << 9         // NT handle referring to a Direct3D 12 committed resource
    }

    /// <summary>
    /// P/Invoke wrapper for OpenImageDenoise C API
    /// Provides direct access to OIDN functions for GPU-resident denoising
    /// </summary>
    internal static class OIDNNative
    {
        // Nothing links the OIDN library into any Unity binary (the C++ side is a pure
        // bridge to C#), so the names below must be resolvable by the dynamic loader alone.
        internal const string DllName = "OpenImageDenoise";

        // -------------------------------------------------------------------------------------------------
        // Device functions
        // -------------------------------------------------------------------------------------------------

        /// <summary>
        /// Creates a device of the specified type.
        /// </summary>
        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern OIDNDevice oidnNewDevice(OIDNDeviceType type);

        /// <summary>
        /// Commits all previous changes to the device.
        /// Must be called before first using the device (e.g. creating filters).
        /// </summary>
        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern void oidnCommitDevice(OIDNDevice device);

        /// <summary>
        /// Releases the device (decrements the reference count).
        /// </summary>
        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern void oidnReleaseDevice(OIDNDevice device);

        /// <summary>
        /// Sets an integer parameter of the device.
        /// </summary>
        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
        public static extern void oidnSetDeviceInt(OIDNDevice device,
            [MarshalAs(UnmanagedType.LPStr)] string name, int value);

        /// <summary>
        /// Gets an integer parameter of the device.
        /// </summary>
        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
        public static extern int oidnGetDeviceInt(OIDNDevice device,
            [MarshalAs(UnmanagedType.LPStr)] string name);

        /// <summary>
        /// Returns the first unqueried error code stored in the device for the current thread.
        /// </summary>
        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern OIDNError oidnGetDeviceError(OIDNDevice device, out IntPtr outMessage);

        /// <summary>
        /// Waits for all asynchronous operations running on the device to complete.
        /// </summary>
        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern void oidnSyncDevice(OIDNDevice device);

        // -------------------------------------------------------------------------------------------------
        // Buffer functions - KEY for GPU-resident denoising!
        // -------------------------------------------------------------------------------------------------

        /// <summary>
        /// Creates a buffer accessible to both the host and device.
        /// </summary>
        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern OIDNBuffer oidnNewBuffer(OIDNDevice device, UIntPtr byteSize);

        /// <summary>
        /// Creates a buffer with the specified storage mode.
        /// </summary>
        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern OIDNBuffer oidnNewBufferWithStorage(OIDNDevice device, UIntPtr byteSize, OIDNStorage storage);

        /// <summary>
        /// Creates a shared buffer from memory allocated and owned by the user and accessible to the device.
        /// This is the key function for GPU-resident denoising - allows passing Unity texture pointers directly!
        /// </summary>
        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern OIDNBuffer oidnNewSharedBuffer(
            OIDNDevice device, IntPtr devPtr, UIntPtr byteSize);

        /// <summary>
        /// Creates a shared buffer by importing external memory from a Win32 handle.
        /// </summary>
        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern OIDNBuffer oidnNewSharedBufferFromWin32Handle(
            OIDNDevice device,
            OIDNExternalMemoryTypeFlag handleType,
            IntPtr handle,
            IntPtr name,
            UIntPtr byteSize);

        /// <summary>
        /// Creates a shared buffer from a Metal buffer.
        /// </summary>
        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern OIDNBuffer oidnNewSharedBufferFromMetal(OIDNDevice device, IntPtr metalBuffer);

        /// <summary>
        /// Gets a pointer to the buffer data, which is accessible to the device.
        /// May return null for empty buffers or if getting pointer is not supported.
        /// </summary>
        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern IntPtr oidnGetBufferData(OIDNBuffer buffer);

        /// <summary>
        /// Gets the size of the buffer in bytes.
        /// </summary>
        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern UIntPtr oidnGetBufferSize(OIDNBuffer buffer);

        /// <summary>
        /// Gets the storage mode of the buffer.
        /// </summary>
        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern OIDNStorage oidnGetBufferStorage(OIDNBuffer buffer);

        /// <summary>
        /// Releases the buffer (decrements the reference count).
        /// </summary>
        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern void oidnReleaseBuffer(OIDNBuffer buffer);

        // -------------------------------------------------------------------------------------------------
        // Filter functions
        // -------------------------------------------------------------------------------------------------

        /// <summary>
        /// Creates a filter of the specified type (e.g. "RT" for ray tracing).
        /// </summary>
        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
        public static extern OIDNFilter oidnNewFilter(OIDNDevice device,
            [MarshalAs(UnmanagedType.LPStr)] string type);

        /// <summary>
        /// Releases the filter (decrements the reference count).
        /// </summary>
        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern void oidnReleaseFilter(OIDNFilter filter);

        /// <summary>
        /// Sets an integer parameter of the filter.
        /// </summary>
        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
        public static extern void oidnSetFilterInt(OIDNFilter filter,
            [MarshalAs(UnmanagedType.LPStr)] string name, int value);

        /// <summary>
        /// Sets a boolean parameter of the filter.
        /// </summary>
        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
        public static extern void oidnSetFilterBool(OIDNFilter filter,
            [MarshalAs(UnmanagedType.LPStr)] string name, bool value);

        /// <summary>
        /// Sets an image parameter of the filter with data stored in a buffer.
        /// If pixelByteStride and/or rowByteStride are zero, these will be computed automatically.
        /// </summary>
        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
        public static extern void oidnSetFilterImage(
            OIDNFilter filter,
            [MarshalAs(UnmanagedType.LPStr)] string name,
            OIDNBuffer buffer,
            OIDNFormat format,
            UIntPtr width,
            UIntPtr height,
            UIntPtr byteOffset,
            UIntPtr pixelByteStride,
            UIntPtr rowByteStride);

        /// <summary>
        /// Sets an image parameter of the filter with data owned by the user and accessible to the device.
        /// KEY function for GPU-resident denoising - pass Unity GPU texture pointers directly!
        /// If pixelByteStride and/or rowByteStride are zero, these will be computed automatically.
        /// </summary>
        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
        public static extern void oidnSetSharedFilterImage(
            OIDNFilter filter,
            [MarshalAs(UnmanagedType.LPStr)] string name,
            IntPtr devPtr,  // GPU pointer from Unity Texture.GetNativeTexturePtr()!
            OIDNFormat format,
            UIntPtr width,
            UIntPtr height,
            UIntPtr byteOffset,
            UIntPtr pixelByteStride,
            UIntPtr rowByteStride);

        /// <summary>
        /// Unsets an image parameter of the filter that was previously set.
        /// </summary>
        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
        public static extern void oidnUnsetFilterImage(OIDNFilter filter,
            [MarshalAs(UnmanagedType.LPStr)] string name);

        /// <summary>
        /// Commits all previous changes to the filter.
        /// Must be called before first executing the filter.
        /// </summary>
        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern void oidnCommitFilter(OIDNFilter filter);

        /// <summary>
        /// Executes the filter (synchronously).
        /// </summary>
        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern void oidnExecuteFilter(OIDNFilter filter);

        /// <summary>
        /// Executes the filter asynchronously.
        /// </summary>
        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern void oidnExecuteFilterAsync(OIDNFilter filter);

        // -------------------------------------------------------------------------------------------------
        // Physical Device Query functions (for diagnostics)
        // -------------------------------------------------------------------------------------------------

        /// <summary>
        /// Returns the number of physical devices available on the system.
        /// </summary>
        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern int oidnGetNumPhysicalDevices();

        /// <summary>
        /// Gets an integer parameter of a physical device.
        /// </summary>
        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
        public static extern int oidnGetPhysicalDeviceInt(int deviceID,
            [MarshalAs(UnmanagedType.LPStr)] string name);

        /// <summary>
        /// Gets a string parameter of a physical device.
        /// </summary>
        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
        public static extern IntPtr oidnGetPhysicalDeviceString(int deviceID,
            [MarshalAs(UnmanagedType.LPStr)] string name);

        // -------------------------------------------------------------------------------------------------
        // Buffer Read/Write functions (for CPU memory denoising)
        // -------------------------------------------------------------------------------------------------

        /// <summary>
        /// Writes data to a buffer.
        /// </summary>
        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern void oidnWriteBuffer(OIDNBuffer buffer,
            UIntPtr byteOffset, UIntPtr byteSize, IntPtr data);

        /// <summary>
        /// Reads data from a buffer.
        /// </summary>
        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern void oidnReadBuffer(OIDNBuffer buffer,
            UIntPtr byteOffset, UIntPtr byteSize, IntPtr data);
    }
}

