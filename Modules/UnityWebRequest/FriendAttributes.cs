// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System.Runtime.CompilerServices;

// needed for UnityEngine.Networking.DownloadHandler.DownloadHandler
[assembly: InternalsVisibleTo("UnityEngine.UnityWebRequestAssetBundleModule")]
[assembly: InternalsVisibleTo("UnityEngine.UnityWebRequestAudioModule")]
[assembly: InternalsVisibleTo("UnityEngine.UnityWebRequestTextureModule")]

// needed for UnityEngine.WWWTranscoder
[assembly: InternalsVisibleTo("UnityEngine.UnityWebRequestWWWModule")]

// needed for DownloadHandlerCallback and UnityWebRequest.responseVersion, exposed by the com.unity.content-build-load-preview package
[assembly: InternalsVisibleTo("ContentBuildLoadPreview")]

// tests specific
[assembly: InternalsVisibleTo("Assembly-CSharp-firstpass-testable")]
[assembly: InternalsVisibleTo("Unity.Modules.UnityWebRequest.Tests.Playmode")]
