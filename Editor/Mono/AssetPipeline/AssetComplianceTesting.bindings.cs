// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using UnityEngine.Bindings;

namespace UnityEditor
{
    [NativeHeader("Editor/Modules/AssetComplianceEditor/Include/AssetComplianceEditor/AssetCompliance.h")]
    internal static class AssetComplianceTesting
    {
        // As if the compliance service delivered these comma-separated GUID lists during the session. Only the next startup applies them.
        [FreeFunction("AssetCompliance::DeliverRestrictedGuidsForTesting")]
        internal static extern void DeliverRestrictedGuids(string commaSeparatedBlocked, string commaSeparatedImportBlocked);
    }
}
