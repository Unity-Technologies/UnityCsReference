// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;

namespace Unity.AI.Navigation.LowLevel;

// Keep in sync with the values in NavMeshTypes.h
///<summary>An enum of bit flags that represent the status of <see cref="NavWorld" /> methods.</summary>
///<remarks>`NavWorld` methods return one main status: `Success`, `Failure`, or `InProgress`. Some methods also set secondary statuses to provide more detail. Use the <see cref="NavQueryStatus.StatusDetailMask" /> enum value as a bitmask to retain only secondary statuses.</remarks>
///<example><code lang="cs"><![CDATA[{code Modules/AI/Tests/UTFTests/Playmode/LowLevelQueries/LowLevel/CodeExamples/NavQueryStatusDetailMaskExample.cs}]]></code></example>
[Flags]
public enum NavQueryStatus
{
    // High level status.
    ///<summary>The <see cref="NavWorld" /> method was unsuccessful and produced an unusable result.</summary>
    ///<remarks>The main status `Failure` is set in the following cases:
    ///
    ///- When you specify a null or invalid <see cref="NavNode" /> as an input parameter. In this case the method also sets <see cref="NavQueryStatus.InvalidParameter" /> as a secondary status.
    ///- When <see cref="NavWorld.ContinueFindPath" /> finds that the start or end node stored by <see cref="NavWorld.BeginFindPath" /> is no longer valid. In this case no secondary status is set.
    ///- When <see cref="NavWorld.BeginFindPath" /> finds that the area type of the start node isn't allowed by the area mask. In this case no secondary status is set.</remarks>
    Failure = 1 << 31,

    ///<summary>The <see cref="NavWorld" /> method was successful and produced a usable result.</summary>
    ///<remarks>Check the status for secondary statuses. Some methods set secondary statuses to provide more detail. Apply <see cref="NavQueryStatus.StatusDetailMask" /> as a bitmask to retain only secondary statuses.</remarks>
    Success = 1 << 30,

    ///<summary>The <see cref="NavWorld" /> operation hasn't finished. It might require additional method calls to continue.</summary>
    ///<remarks>For example, if <see cref="NavWorld.BeginFindPath" /> returned the `InProgress` status, repeat calls to <see cref="NavWorld.ContinueFindPath" /> while the method returns the `InProgress` status.</remarks>
    InProgress = 1 << 29,

    // Detail information for status.
    ///<summary>Use this special enum value as a bit mask to retain secondary statuses.</summary>
    ///<remarks>This enum bit flag sets 0 for the `Success`, `Failure`, and `InProgress` bits and 1 for all other statuses. Use its bitwise complement to retain the main statuses, which are mutually exclusive.</remarks>
    StatusDetailMask = 0x0ffffff,

    ///<summary>A parameter contains invalid information.</summary>
    ///<remarks>This is a secondary status that accompanies a main status. Use <see cref="NavWorld.IsValid" /> to check if a <see cref="NavWorld" />, a <see cref="NavNode" />, or a <see cref="NavLocation" /> is valid before you pass it to a method.</remarks>
    InvalidParameter = 1 << 3, // An input parameter was invalid.

    ///<summary>The output buffer is too small for the results.</summary>
    ///<remarks>To solve this issue, provide the method with a larger output buffer. The <see cref="NavWorld.GetEdgesAndNeighbors" /> method and the <see cref="NavWorld.Raycast(out UnityEngine.AI.NavMeshHit, Unity.Collections.NativeSlice{NavNode}, out int, NavLocation, UnityEngine.Vector3, int, Unity.Collections.NativeArray{float})" /> overload method return this secondary status.</remarks>
    MoreDataAvailable = 1 << 4, // Result buffer for the query was too small to store all results.

    ///<summary>The <see cref="NavWorld" /> operation exceeded the maximum number of nodes in the <see cref="NavQueryBuffer" />.</summary>
    ///<remarks>To fix this status, create the `NavQueryBuffer` with a greater value for the `maxNodesToVisit` parameter. <see cref="NavWorld.ContinueFindPath" /> returns this secondary status together with the `InProgress` or `Success` main status.</remarks>
    MaxNodesToVisitExceeded = 1 << 5, // Query ran out of nodes during search.

    ///<summary>Query didn't reach the end location, returning best guess.</summary>
    ///<remarks>Unity sets this flag on the status that <see cref="NavWorld.EndFindPath" /> returns when the search reached the closest position it could find instead of the requested end location. The resulting path is still usable.</remarks>
    PartialResult = 1 << 6 // Query did not reach the end location, returning best guess.
}

// Flags describing node properties. Keep in sync with the enum declared in NavMesh.h
///<summary>The types of nodes in the navigation data.</summary>
///<remarks>Navigation data is made up of polygons and links connected together. Polygon nodes describe the walkable surfaces that an agent moves across. Link nodes describe the point-to-point connections between two positions on walkable surfaces. Use <see cref="NavWorld.GetNodeType" /> to determine which of the two a given <see cref="NavNode" /> represents.</remarks>
///<seealso cref="NavWorld.GetNodeType" />
///<seealso cref="UnityEngine.AI.NavMeshData" />
///<seealso cref="UnityEngine.AI.NavMeshLinkData" />
///<example><code lang="cs"><![CDATA[{code Modules/AI/Tests/UTFTests/Playmode/LowLevelQueries/LowLevel/CodeExamples/GetNodeTypeExample.cs}]]></code></example>
public enum NavNodeType
{
    ///<summary>Represents a node that has no type.</summary>
    ///<remarks><see cref="NavWorld.GetNodeType" /> returns this value for a null <see cref="NavNode" />, which occurs when it isn't obtained from a <see cref="NavWorld" /> method. Use <see cref="NavNode.IsNull" /> to check if a `NavNode` is null.</remarks>
    Undefined = -1,

    ///<summary>Represents a node in the NavMesh that is a single surface polygon.</summary>
    Polygon = 0, // Regular ground polygons.

    ///<summary>Represents a node in the NavMesh that is a point-to-point connection between two positions on the NavMesh surface.</summary>
    Link = 1 // Off-mesh connections.
}
