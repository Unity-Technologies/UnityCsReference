// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Jobs.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Bindings;
// ReSharper disable SuggestVarOrType_Elsewhere

namespace Unity.AI.Navigation.LowLevel;

[StructLayout(LayoutKind.Sequential)]
struct NavMeshPointers
{
    public IntPtr m_NavMesh;
    public IntPtr m_ImmutableQuery;
    public uint m_UniqueId;
}

///<summary>A handle for the navigation mesh world, used to perform navigation query operations from jobs.</summary>
///<remarks>The navigation mesh world assembles together a collection of <see cref="NavMesh" /> surfaces and links that are used as a whole for performing navigation operations. `NavWorld` operations can be executed inside jobs (<see cref="Unity.Jobs.IJob" />, <see cref="Unity.Jobs.IJobFor" />), as opposed to the operations in the NavMesh-related structures.
///
///Operations are initialized against one `NavWorld`. They can only use the NavMeshes inside that world and aren't aware of the existence of any other `NavWorld`.
///
///Copying this object produces only a new reference to the same NavMesh data. It doesn't duplicate the data in memory. Use <see cref="NavWorld.Equals(NavWorld)" /> or the `==` operator to determine whether two `NavWorld` handles refer to the same navigation data.
///
///Every call to <see cref="NavWorld.GetDefaultWorld()" /> produces a handle that you must release with <see cref="NavWorld.Dispose()" /> when you stop using it. Obtain the handle once and keep it for as long as you run queries, rather than requesting a new one on every frame.
///
///To obtain a path between two locations on the NavMesh, first create a <see cref="NavQueryBuffer" /> with a `maxNodesToVisit` value in the range from `1` to `65535`, then call the following `NavWorld` methods in this order: <see cref="NavWorld.BeginFindPath" />, <see cref="NavWorld.ContinueFindPath" />, <see cref="NavWorld.EndFindPath" />, <see cref="NavWorld.GetResultFromFindPath" />. You can call `ContinueFindPath` repeatedly. These methods store their intermediate state within the `NavQueryBuffer`. Other methods can be called in any order since they don't change state data.
///
///All methods throw exceptions if any of their parameters aren't valid when executed in the Editor.
///
///<see cref="NavWorld.IsValid()" /> checks a `NavWorld`, a <see cref="NavNode" /> or a <see cref="NavLocation" />, so you can call it beforehand when their validity isn't already guaranteed. It doesn't cover every argument that a method validates, such as the size of an array or the agent type behind a location. These checks are optional: skip them when the surrounding code already produces valid arguments and you don't want to pay for the verification on every call.
///
///Important: Only one NavMesh world can exist at a time in Unity. Obtain a new reference to it through the <see cref="NavWorld.GetDefaultWorld()" /> method.</remarks>
///<seealso cref="NavQueryBuffer" />
///<seealso cref="Unity.Jobs.IJob" />
///<seealso cref="Unity.Jobs.IJobFor" />
[NativeContainer]
[NativeContainerIsReadOnly]
[StructLayout(LayoutKind.Sequential)]
[StaticAccessor("NavMeshLowLevel::NavWorldBindings", StaticAccessorType.DoubleColon)]
public struct NavWorld : IDisposable, IEquatable<NavWorld>
{
    [NativeDisableUnsafePtrRestriction]
    internal IntPtr m_NavMeshPtr;
    [NativeDisableUnsafePtrRestriction]
    internal IntPtr m_ImmutableQuery;
    internal uint m_UniqueId;
    internal readonly IntPtr navMeshPtr => m_NavMeshPtr;
    internal readonly uint uniqueId => m_UniqueId;

    internal AtomicSafetyHandle m_Safety;

    internal static readonly int k_StaticSafetyId = AtomicSafetyHandle.NewStaticSafetyId<NavWorld>();

    const string k_NoBufferAllocatedErrorMessage =
        "This query has no valid buffer allocated for pathfinding operations. " +
        "Create and use a new NavQueryBuffer.";

    [NativeMethod(IsThreadSafe = true)]
    static extern bool IsValidWorldInternal(IntPtr navMesh, IntPtr immutableQuery, uint uniqueId);

    ///<summary>Checks whether the NavWorld has been properly initialized.</summary>
    ///<remarks>The only way to obtain the single possible valid NavMesh world is through a call to <see cref="NavWorld.GetDefaultWorld()" />. <see cref="NavMesh.RemoveAllNavMeshData()" /> invalidates a `NavWorld` and destroys the underlying navigation data. Use <see cref="NavWorld.IsValid()" /> before you invoke any other `NavWorld` operation, to avoid exceptions that Unity throws in the Editor.</remarks>
    ///<returns>`true` if the `NavWorld` has been properly initialized, or `false` if the underlying navigation system has been destroyed.</returns>
    ///<example><code lang="cs"><![CDATA[{code Modules/AI/Tests/UTFTests/Playmode/LowLevelQueries/LowLevel/CodeExamples/IsValidWorldExample.cs}]]></code></example>
    public readonly bool IsValid()
    {
        return m_NavMeshPtr != IntPtr.Zero
            && m_ImmutableQuery != IntPtr.Zero
            && IsValidWorldInternal(m_NavMeshPtr, m_ImmutableQuery, m_UniqueId);
    }

    static extern NavMeshPointers GetDefaultWorldInternal();

    ///<summary>Obtains a reference to the navigation mesh world where all navigation operations occur.</summary>
    ///<remarks>The returned world comprises all the NavMesh surfaces and connections that are also used through the <see cref="NavMesh" />-related structures.
    ///
    ///<see cref="NavMesh.RemoveAllNavMeshData()" /> invalidates a `NavWorld` and destroys the underlying navigation data. A new call to <see cref="NavWorld.GetDefaultWorld()" /> returns a world that is different than the one that has been destroyed.
    ///
    ///Each call returns a separate handle that holds resources of its own. Pair every call with a <see cref="NavWorld.Dispose()" /> call, for example through a `using` declaration, otherwise the handles accumulate for as long as the navigation data exists.</remarks>
    ///<returns>A reference to the single <see cref="NavWorld" /> that can currently exist and be used in Unity.</returns>
    ///<seealso cref="NavWorld.IsValid()" />
    ///<seealso cref="NavWorld.Dispose()" />
    ///<seealso cref="NavMesh.AddNavMeshData(NavMeshData)" />
    ///<seealso cref="NavMesh.AddLink(NavMeshLinkData)" />
    ///<example><code lang="cs"><![CDATA[{code Modules/AI/Tests/UTFTests/Playmode/LowLevelQueries/LowLevel/CodeExamples/GetDefaultWorldExample.cs}]]></code></example>
    public static NavWorld GetDefaultWorld()
    {
        var pointers = GetDefaultWorldInternal();

        var world = new NavWorld
        {
            m_NavMeshPtr = pointers.m_NavMesh,
            m_ImmutableQuery = pointers.m_ImmutableQuery,
            m_UniqueId = pointers.m_UniqueId
        };

        if (!world.IsValid())
            throw new InvalidOperationException(
                "The default NavMesh world could not be created, " +
                "most likely because there is not enough memory left.");

        AtomicSafetyHandle.CreateHandle(out world.m_Safety, Allocator.Persistent);
        AtomicSafetyHandle.SetStaticSafetyId(ref world.m_Safety, k_StaticSafetyId);
        AddWorldSafety(world.m_NavMeshPtr, world.m_Safety);
        return world;
    }

    // Explicit cleanup of the safety handle which is otherwise
    // removed only when the underlying NavMesh is destroyed.
    ///<summary>Releases this NavWorld handle and prevents any further operations on it.</summary>
    ///<remarks>Call this method when you no longer need to use the `NavWorld`. After calling it, the `NavWorld` becomes invalid and all of its methods return invalid results or throw exceptions when executed in the Editor. Handles from separate <see cref="NavWorld.GetDefaultWorld()" /> calls aren't affected. However, copies of this `NavWorld`, such as one that you assign to another variable, are released together with it. After you dispose any one of these copies, queries through the others throw exceptions in the Editor, even though <see cref="NavWorld.IsValid()" /> can still return `true` for them. To destroy the underlying navigation system, use <see cref="NavMesh.RemoveAllNavMeshData()" />.</remarks>
    ///<example><code lang="cs"><![CDATA[{code Modules/AI/Tests/UTFTests/Playmode/LowLevelQueries/LowLevel/CodeExamples/NavWorldLifecycleExample.cs}]]></code></example>
    public void Dispose()
    {
        if (AtomicSafetyHandle.IsValidNonDefaultHandle(m_Safety))
        {
            var canRemoveSafety = AtomicSafetyHandle.GetAllowReadOrWriteAccess(m_Safety);

            AtomicSafetyHandle.DisposeHandle(ref m_Safety);

            if (canRemoveSafety && m_NavMeshPtr != IntPtr.Zero)
                RemoveWorldSafety(m_NavMeshPtr, m_Safety);
        }
        m_NavMeshPtr = IntPtr.Zero;
        m_ImmutableQuery = IntPtr.Zero;
    }

    ///<summary>Checks whether two NavWorld values refer to the same underlying NavMesh world.</summary>
    ///<remarks>This operator is a syntactic shortcut equivalent to calling <see cref="NavWorld.Equals(NavWorld)" />. Use it inside expressions where the `==` syntax is more concise than an explicit method call. Two <see cref="NavWorld" /> values are equal only when they point to the same internal navigation system.</remarks>
    ///<param name="left">The <see cref="NavWorld" /> on the left side of the operator.</param>
    ///<param name="right">The <see cref="NavWorld" /> on the right side of the operator.</param>
    ///<returns>`true` if the two <see cref="NavWorld" /> values reference the same navigation system, `false` otherwise.</returns>
    ///<example><code lang="cs"><![CDATA[{code Modules/AI/Tests/UTFTests/Playmode/LowLevelQueries/LowLevel/CodeExamples/NavWorldEqualityExample.cs}]]></code></example>
    [MethodImpl(MethodImplOptionsEx.AggressiveInlining)]
    public static bool operator ==(NavWorld left, NavWorld right)
    {
        return left.Equals(right);
    }

    ///<summary>Checks whether two NavWorld values refer to different underlying NavMesh worlds.</summary>
    ///<remarks>This operator is a syntactic shortcut equivalent to negating the result of <see cref="NavWorld.Equals(NavWorld)" />. Use it inside expressions where the `!=` syntax is more concise than an explicit method call. Two <see cref="NavWorld" /> values are different when they point to separate internal navigation systems.</remarks>
    ///<param name="left">The <see cref="NavWorld" /> on the left side of the operator.</param>
    ///<param name="right">The <see cref="NavWorld" /> on the right side of the operator.</param>
    ///<returns>`true` if the two <see cref="NavWorld" /> values reference different navigation systems, `false` otherwise.</returns>
    ///<example><code lang="cs"><![CDATA[{code Modules/AI/Tests/UTFTests/Playmode/LowLevelQueries/LowLevel/CodeExamples/NavWorldEqualityExample.cs}]]></code></example>
    [MethodImpl(MethodImplOptionsEx.AggressiveInlining)]
    public static bool operator !=(NavWorld left, NavWorld right)
    {
        return !left.Equals(right);
    }

    ///<summary>Determines whether two NavWorld handles refer to the same underlying NavMesh world.</summary>
    ///<remarks>The comparison checks whether both `NavWorld` values point to the same internal navigation system. A `NavWorld` obtained from a previous <see cref="NavWorld.GetDefaultWorld()" /> call isn't equal to one obtained after a <see cref="NavMesh.RemoveAllNavMeshData()" /> call, because the underlying world has been destroyed and re-created.</remarks>
    ///<param name="other">The `NavWorld` handle to compare this one with.</param>
    ///<returns>`true` if the two `NavWorld` values refer to the same underlying NavMesh world, and `false` otherwise.</returns>
    ///<example><code lang="cs"><![CDATA[{code Modules/AI/Tests/UTFTests/Playmode/LowLevelQueries/LowLevel/CodeExamples/NavWorldEqualityExample.cs}]]></code></example>
    [MethodImpl(MethodImplOptionsEx.AggressiveInlining)]
    public readonly bool Equals(NavWorld other)
    {
        return m_NavMeshPtr == other.m_NavMeshPtr
            && m_ImmutableQuery == other.m_ImmutableQuery
            && m_UniqueId == other.m_UniqueId;
    }

    ///<summary>Determines whether two NavWorld handles refer to the same underlying NavMesh world.</summary>
    ///<remarks>The comparison checks whether both `NavWorld` values point to the same internal navigation system. A `NavWorld` obtained from a previous <see cref="NavWorld.GetDefaultWorld()" /> call isn't equal to one obtained after a <see cref="NavMesh.RemoveAllNavMeshData()" /> call, because the underlying world has been destroyed and re-created.</remarks>
    ///<param name="obj">The object to compare with this `NavWorld`.</param>
    ///<returns>`true` if the two `NavWorld` values refer to the same underlying NavMesh world, and `false` otherwise.</returns>
    ///<example><code lang="cs"><![CDATA[{code Modules/AI/Tests/UTFTests/Playmode/LowLevelQueries/LowLevel/CodeExamples/NavWorldEqualityExample.cs}]]></code></example>
    [MethodImpl(MethodImplOptionsEx.AggressiveInlining)]
    public readonly override bool Equals(object obj)
    {
        return obj is NavWorld other && Equals(other);
    }

    ///<summary>Calculates the hash code for use in collections.</summary>
    ///<remarks>The returned value is derived from the internal identifier of the <see cref="NavWorld" /> and is suitable for storing worlds in hash-based collections such as `Dictionary` or `HashSet`. Two `NavWorld` values that compare equal through <see cref="NavWorld.Equals(NavWorld)" /> also produce the same hash code.
    ///
    ///The reverse doesn't hold. Two `NavWorld` handles that refer to different navigation data can produce the same hash code, so a matching hash code on its own doesn't establish that two handles are the same. Use <see cref="NavWorld.Equals(NavWorld)" /> or the `==` operator whenever you need to determine that.</remarks>
    ///<returns>The hash code derived from the internal identifier of this `NavWorld`, suitable for use in hash-based collections.</returns>
    ///<example><code lang="cs"><![CDATA[{code Modules/AI/Tests/UTFTests/Playmode/LowLevelQueries/LowLevel/CodeExamples/NavWorldEqualityExample.cs}]]></code></example>
    [MethodImpl(MethodImplOptionsEx.AggressiveInlining)]
    public readonly override int GetHashCode()
    {
        return HashCode.Combine(m_NavMeshPtr, m_ImmutableQuery, m_UniqueId);
    }

    readonly void CheckValidPtrAndThrow()
    {
        if (!IsValid())
            throw new InvalidOperationException(
                "The NavWorld is invalid. Call NavWorld.GetDefaultWorld() to obtain a valid world.");

        AtomicSafetyHandle.CheckReadAndThrow(m_Safety);
    }

    // Reads through the buffer's pointer, which dangles when the buffer has been disposed, so always call
    // NavQueryBuffer.CheckWriteSafetyAndThrow() first. That reports a disposed buffer as disposed and
    // avoids a use-after-free here, whether or not a new buffer has been allocated at the same address.
    readonly void CheckBufferMatchAndThrow(NavQueryBuffer queryBuffer)
    {
        // IsWorldForQueryInternal dereferences the query pointer, so a buffer that still holds one has to
        // be validated before that pointer reaches native code - a stale copy points at a destroyed query.
        // A buffer with no pointer is safe to pass and keeps reporting as a mismatch rather than as
        // disposed: a default buffer was never created for any world in the first place.
        if (!queryBuffer.isNull)
            queryBuffer.CheckValidAndThrow();

        if (!IsWorldForQueryInternal(m_NavMeshPtr, queryBuffer.navMeshQueryPtr, queryBuffer.worldUniqueId))
            throw new InvalidOperationException(
                "The NavWorld methods cannot use a NavQueryBuffer created for a different NavWorld. " +
                "Call the method with a NavQueryBuffer created for this NavWorld " +
                $"(index {uniqueId} instead of {queryBuffer.worldUniqueId}).");
    }

    [NativeMethod(IsThreadSafe = true)]
    static extern bool IsWorldForQueryInternal(IntPtr navMesh, IntPtr query, uint queryUniqueId);

    static extern void AddWorldSafety(IntPtr navMesh, AtomicSafetyHandle handle);

    static extern void RemoveWorldSafety(IntPtr navMesh, AtomicSafetyHandle handle);

    static extern void AddDependencyInternal(IntPtr navMesh, JobHandle handle);

    ///<summary>Register this job as a dependency, preventing the NavMesh world from changing until the job completes.</summary>
    ///<remarks>When jobs process <see cref="NavWorld" /> operations, it is essential that the NavMesh data doesn't change. Every time you schedule a job that contains `NavWorld` operations, call this method to pass the job's <see cref="JobHandle" /> to the `NavWorld`. If you modify the NavMesh data while such a job is running and you haven't registered its <see cref="JobHandle" /> with this method, the Unity Editor logs an error and forces the job to complete before it applies the change.</remarks>
    ///<param name="job">The job to complete before the NavMesh world changes in any way.</param>
    ///<seealso cref="Unity.Jobs.IJob" />
    ///<seealso cref="Unity.Jobs.IJobFor" />
    ///<example><code lang="cs"><![CDATA[{code Modules/AI/Tests/UTFTests/Playmode/LowLevelQueries/LowLevel/CodeExamples/NavWorldDependencyExample.cs}]]></code></example>
    ///<example><code lang="cs"><![CDATA[{code Modules/AI/Tests/UTFTests/Playmode/LowLevelQueries/LowLevel/CodeExamples/FindPathJobExample.cs}]]></code></example>
    public readonly void AddDependency(JobHandle job)
    {
        CheckValidPtrAndThrow();

        if (JobsUtility.IsExecutingJob)
            throw new InvalidOperationException("NavWorld.AddDependency cannot be called from a job.");
        AddDependencyInternal(m_NavMeshPtr, job);
    }

    [NativeMethod(IsThreadSafe = true)]
    static extern NavLocation MapLocation(IntPtr navMeshQuery, Vector3 position, Vector3 extents,
        int agentTypeID, int areaMask = NavMesh.AllAreas);

    ///<summary>Finds the closest point and NavNode on the NavMesh for a given world position.</summary>
    ///<remarks>The search applies only to the specified type of NavMesh surface, for one or more desired area types and is limited to within the specified search area. It doesn't search for positions on <see href="https://docs.unity3d.com/Packages/com.unity.ai.navigation@2.0/api/Unity.AI.Navigation.NavMeshLink.html">NavMesh Links</see>.
    ///
    ///The Humanoid agent type exists for all NavMeshes and has an ID of 0. You can define other agent types manually in the Editor, and you must bake a separate NavMesh surface for each agent type.
    ///
    ///Unity prefers nearby NavMesh surfaces directly above or below the specified position. When none exist up or down within the specified search extents, it samples the surfaces closest sideways. These directions are relative to the local space of each NavMesh surface. To obtain the position and rotation of a surface in the world, use <see cref="NavWorld.GetInstanceTransform" />.
    ///
    ///Important: The returned position isn't aligned vertically to the <see href="https://docs.unity3d.com/Packages/com.unity.ai.navigation@2.0/manual/HeightMesh.html">HeightMesh</see>, if one exists.
    ///
    ///For more information about area types and the way they influence navigation, refer to <see href="https://docs.unity3d.com/Packages/com.unity.ai.navigation@2.0/manual/AreasAndCosts.html">Areas and Costs</see>.</remarks>
    ///<param name="position">The world position for which to find the closest point on the NavMesh.</param>
    ///<param name="extents">Maximum distance from the specified <paramref name="position"/>, expanding along all three axes, within which Unity searches for NavMesh surfaces.</param>
    ///<param name="agentTypeId">The identifier for the agent type whose NavMesh surfaces this operation uses.</param>
    ///<param name="areaMask">Bitmask with values of 1 at the indices of areas that Unity samples, and values of 0 for areas that it ignores. The default value is <see cref="NavMesh.AllAreas" />.</param>
    ///<returns>An object with position and valid <see cref="NavNode" /> if Unity finds a point on the NavMesh.
    ///An invalid object if Unity doesn't find a NavMesh surface with the desired features within the search area.</returns>
    ///<seealso cref="NavMesh.SamplePosition" />
    ///<seealso cref="NavWorld.IsValid()" />
    ///<example><code lang="cs"><![CDATA[{code Modules/AI/Tests/UTFTests/Playmode/LowLevelQueries/LowLevel/CodeExamples/MapLocationExample.cs}]]></code></example>
    public readonly NavLocation MapLocation(Vector3 position, Vector3 extents, int agentTypeId,
        int areaMask = NavMesh.AllAreas)
    {
        CheckValidPtrAndThrow();
        return MapLocation(m_ImmutableQuery, position, extents, agentTypeId, areaMask);
    }

    ///<summary>Initiates a pathfinding operation between two locations on the NavMesh.</summary>
    ///<remarks>The path always begins at the specified location. If the desired end location isn't directly accessible, the search algorithm tries to find a valid location nearby.
    ///
    ///Calling this method overrides the progress made by the specified <paramref name="queryBuffer"/> in its previous pathfinding operation. Each <see cref="NavQueryBuffer" /> stores its own progress, so calling this method with a different buffer doesn't affect a search that's still in progress using another buffer.
    ///
    ///Call <see cref="NavWorld.ContinueFindPath" /> after this method to process the path search.
    ///
    ///In the Editor, most invalid arguments throw an exception instead of producing a <see cref="NavQueryStatus.Failure" /> status. This applies to the following cases:
    ///
    ///- A `NavWorld` or a <see cref="NavQueryBuffer" /> that isn't valid.
    ///- A <paramref name="start"/> or <paramref name="end"/> location whose node is no longer part of the NavMesh.
    ///- Start and end locations that belong to NavMeshes built for different agent types.
    ///- A <paramref name="costs"/> array that doesn't have exactly 32 elements or that contains a value below `1.0f`.
    ///
    ///For more information about area types and the traversal costs the search applies to them, refer to <see href="https://docs.unity3d.com/Packages/com.unity.ai.navigation@2.0/manual/AreasAndCosts.html">Areas and Costs</see>.</remarks>
    ///<param name="queryBuffer">The <see cref="NavQueryBuffer" /> used to store intermediate node data for this search operation.</param>
    ///<param name="start">The start location on the NavMesh for the path.</param>
    ///<param name="end">The location on the NavMesh where the path ends.</param>
    ///<param name="areaMask">Bitmask with values of 1 at the indices of areas that can be traversed, and values of 0 for areas that aren't traversable. The default value is <see cref="NavMesh.AllAreas" />.</param>
    ///<param name="costs">Array of custom cost values for all of the 32 possible area types. Each value must be at least `1.0f`. The default value is the set of area costs configured in the project settings.</param>
    ///<returns>
    ///A bitfield with one of the following three main flags set:
    ///
    ///- <see cref="NavQueryStatus.InProgress" /> if the operation is successful and the query is ready to search for a path.
    ///- <see cref="NavQueryStatus.Failure" />, combined with <see cref="NavQueryStatus.InvalidParameter" />, if the <paramref name="queryBuffer"/> isn't created for this `NavWorld` or is no longer valid. Outside the Editor this status also covers the other invalid arguments that the Editor reports by throwing an exception.
    ///- <see cref="NavQueryStatus.Success" /> if the pathfinding operation starts and ends in the same <see cref="NavNode" />.
    ///</returns>
    ///<example><code lang="cs"><![CDATA[{code Modules/AI/Tests/UTFTests/Playmode/LowLevelQueries/LowLevel/CodeExamples/FindPathExample.cs}]]></code></example>
    ///<example><code lang="cs"><![CDATA[{code Modules/AI/Tests/UTFTests/Playmode/LowLevelQueries/LowLevel/CodeExamples/FindPathWithAreaCostsExample.cs}]]></code></example>
    ///<seealso cref="NavQueryStatus" />
    ///<seealso cref="NavMesh.GetAreaCost" />
    public readonly unsafe NavQueryStatus BeginFindPath(NavQueryBuffer queryBuffer,
        NavLocation start, NavLocation end,
        int areaMask = NavMesh.AllAreas, NativeArray<float> costs = new())
    {
        CheckValidPtrAndThrow();
        queryBuffer.CheckWriteSafetyAndThrow();
        CheckBufferMatchAndThrow(queryBuffer);

        if (!queryBuffer.HasNodePool())
            throw new InvalidOperationException(k_NoBufferAllocatedErrorMessage);

        const int kAreaCount = 32;
        if (costs.Length != 0)
        {
            if (costs.Length != kAreaCount)
                throw new ArgumentException(
                    string.Format(
                        "The number of costs ({0}) must be exactly {1}, one for each possible area type.",
                        costs.Length, kAreaCount), nameof(costs));

            for (var i = 0; i < costs.Length; i++)
            {
                if (costs[i] < 1.0f)
                    throw new ArgumentException(
                        string.Format(
                            "The area cost ({0}) at index ({1}) must be greater or equal to 1.",
                            costs[i], i), nameof(costs));
            }
        }

        if (!IsValid(start.node))
            throw new ArgumentException(
                "The start location doesn't belong to any active NavMesh surface.",
                nameof(start));


        if (!IsValid(end.node))
            throw new ArgumentException(
                "The end location doesn't belong to any active NavMesh surface.", nameof(end));

        var agentTypeStart = GetAgentTypeIdForNode(m_NavMeshPtr, start.node);
        var agentTypeEnd = GetAgentTypeIdForNode(m_NavMeshPtr, end.node);
        if (agentTypeStart != agentTypeEnd)
            throw new ArgumentException(string.Format(
                "The start and end locations belong to different NavMesh surfaces, with agent type IDs {0} and {1}.",
                agentTypeStart, agentTypeEnd));
        if (queryBuffer.isNull || queryBuffer.worldUniqueId != m_UniqueId)
            return NavQueryStatus.Failure | NavQueryStatus.InvalidParameter;

        void* costsPtr = costs.Length > 0 ? costs.GetUnsafePtr() : null;
        return BeginFindPath(queryBuffer.navMeshQueryPtr, start, end, areaMask, costsPtr);
    }

    ///<summary>Continues a path search that is in progress.</summary>
    ///<remarks>The operation needs to have been initialized previously with <see cref="NavWorld.BeginFindPath" /> and it runs until the entire route is found or the specified number of iterations have been executed.
    ///
    ///As long as the previous call returned a state of `InProgress` this method can be called repeatedly, across different frames, until the operation is successful. Use <see cref="NavWorld.EndFindPath" /> afterwards to prepare the path data for retrieval, along with the number of contained nodes.</remarks>
    ///<param name="queryBuffer">The container used to store intermediate node data for this search operation.</param>
    ///<param name="nodesToVisit">Maximum number of nodes to be traversed by the search algorithm during this call.</param>
    ///<param name="nodesVisited">Outputs the actual number of nodes that have been traversed during this call.</param>
    ///<returns>
    ///A bitfield with one of the following three main flags set:
    ///
    ///- <see cref="NavQueryStatus.InProgress" /> if the search needs to continue further by calling <see cref="NavWorld.ContinueFindPath" /> again.
    ///- <see cref="NavQueryStatus.Success" /> if the search is completed and a path has been found or not.
    ///- <see cref="NavQueryStatus.Failure" /> if the NavMesh has changed significantly since the search started, so the search can't complete.
    ///
    ///Additionally, the returned status can contain the <see cref="NavQueryStatus.MaxNodesToVisitExceeded" /> flag when the `maxNodesToVisit` parameter of the <see cref="NavQueryBuffer" /> wasn't large enough to accommodate the search space.
    ///</returns>
    ///<example><code lang="cs"><![CDATA[{code Modules/AI/Tests/UTFTests/Playmode/LowLevelQueries/LowLevel/CodeExamples/FindPathExample.cs}]]></code></example>
    ///<seealso cref="NavQueryStatus.StatusDetailMask" />
    public readonly NavQueryStatus ContinueFindPath(NavQueryBuffer queryBuffer, int nodesToVisit, out int nodesVisited)
    {
        CheckValidPtrAndThrow();
        queryBuffer.CheckWriteSafetyAndThrow();
        CheckBufferMatchAndThrow(queryBuffer);

        if (!queryBuffer.HasNodePool())
            throw new InvalidOperationException(k_NoBufferAllocatedErrorMessage);
        if (queryBuffer.isNull || queryBuffer.worldUniqueId != m_UniqueId)
        {
            nodesVisited = 0;
            return NavQueryStatus.Failure | NavQueryStatus.InvalidParameter;
        }

        return ContinueFindPath(queryBuffer.navMeshQueryPtr, nodesToVisit, out nodesVisited);
    }

    ///<summary>Obtains the number of nodes in the path computed by a successful <see cref="NavWorld.ContinueFindPath" /> operation.</summary>
    ///<remarks>This method prepares the path data so that you can then call <see cref="NavWorld.GetResultFromFindPath" /> to retrieve the array of <see cref="NavNode" /> values that make up the path.
    ///
    ///You can call this method before <see cref="NavWorld.ContinueFindPath" /> finishes the search, for example when the search has used up the number of nodes you allow it to visit. In that case, this method finalizes the best path found so far.
    ///
    ///**Important**: Call this method only once, at the end of the pathfinding operation. Calling it more than once invalidates the stored path.</remarks>
    ///<param name="queryBuffer">The container that stores intermediate node data for this search operation.</param>
    ///<param name="pathSize">The number of NavMesh nodes in the found path. This method sets the value before it returns.</param>
    ///<returns>A bitfield with one of the following two main flags set:
    ///- <see cref="NavQueryStatus.Success" /> when the method retrieves the number of nodes in the path.
    ///- <see cref="NavQueryStatus.Failure" /> when the method can't evaluate the path size because the pathfinding operation failed.
    ///
    ///The status also has the <see cref="NavQueryStatus.PartialResult" /> flag set when the found path falls short of the desired end location, which can happen when you call this method before the search finishes. The status carries over any detail flags from the preceding <see cref="NavWorld.ContinueFindPath" /> operation.</returns>
    ///<example><code lang="cs"><![CDATA[{code Modules/AI/Tests/UTFTests/Playmode/LowLevelQueries/LowLevel/CodeExamples/FindPathExample.cs}]]></code></example>
    ///<seealso cref="NavQueryStatus.StatusDetailMask" />
    public readonly NavQueryStatus EndFindPath(NavQueryBuffer queryBuffer, out int pathSize)
    {
        CheckValidPtrAndThrow();
        queryBuffer.CheckWriteSafetyAndThrow();
        CheckBufferMatchAndThrow(queryBuffer);

        if (!queryBuffer.HasNodePool())
            throw new InvalidOperationException(k_NoBufferAllocatedErrorMessage);
        if (queryBuffer.isNull || queryBuffer.worldUniqueId != m_UniqueId)
        {
            pathSize = 0;
            return NavQueryStatus.Failure | NavQueryStatus.InvalidParameter;
        }

        return EndFindPath(queryBuffer.navMeshQueryPtr, out pathSize);
    }

    ///<summary>Copies the NavMesh nodes that form the path found by a pathfinding operation into the provided array.</summary>
    ///<remarks>Call this method after a pathfinding operation completes successfully: first <see cref="NavWorld.BeginFindPath" />, then one or more calls to <see cref="NavWorld.ContinueFindPath" />, and finally <see cref="NavWorld.EndFindPath" />.
    ///
    ///This method consumes the stored path: after it returns, the query buffer no longer holds the result. To obtain the path again, run a new pathfinding operation that starts with <see cref="NavWorld.BeginFindPath" />.
    ///
    ///If the path stored in the query is longer than the provided array, this method copies only as many nodes as the array holds, starting from the beginning of the path, and discards the rest.
    ///
    ///**Important**: The returned nodes aren't validated. A NavMesh modification after the pathfinding operation, such as removing a NavMesh surface, can invalidate some of them. Check each node with <see cref="NavWorld.IsValid(NavNode)" /> before you use it, or run the pathfinding operation again after modifying the NavMesh.</remarks>
    ///<param name="queryBuffer">The container that holds the path nodes obtained by a completed pathfinding query.</param>
    ///<param name="path">The array to fill with the sequence of NavMesh nodes that comprises the found path.</param>
    ///<returns>The number of path nodes copied into the provided array.</returns>
    ///<example><code lang="cs"><![CDATA[{code Modules/AI/Tests/UTFTests/Playmode/LowLevelQueries/LowLevel/CodeExamples/FindPathExample.cs}]]></code></example>
    public readonly unsafe int GetResultFromFindPath(NavQueryBuffer queryBuffer, NativeSlice<NavNode> path)
    {
        CheckValidPtrAndThrow();
        queryBuffer.CheckWriteSafetyAndThrow();
        CheckBufferMatchAndThrow(queryBuffer);

        if (!queryBuffer.HasNodePool())
            throw new InvalidOperationException(k_NoBufferAllocatedErrorMessage);
        if (path.Length == 0 || queryBuffer.isNull || queryBuffer.worldUniqueId != m_UniqueId)
            return 0;

        return GetResultFromFindPath(queryBuffer.navMeshQueryPtr, path.GetUnsafePtr(), path.Length);
    }

    [NativeMethod(IsThreadSafe = true)]
    static extern unsafe NavQueryStatus BeginFindPath(IntPtr navMeshQuery,
        NavLocation start, NavLocation end, int areaMask, void* costs);

    [NativeMethod(IsThreadSafe = true)]
    static extern NavQueryStatus ContinueFindPath(IntPtr navMeshQuery, int nodesToVisit, out int nodesVisited);

    [NativeMethod(IsThreadSafe = true)]
    static extern NavQueryStatus EndFindPath(IntPtr navMeshQuery, out int pathSize);

    [NativeMethod(IsThreadSafe = true)]
    static extern unsafe int GetResultFromFindPath(IntPtr navMeshQuery, void* path, int maxPath);

    [NativeMethod(IsThreadSafe = true)]
    static extern bool IsValidNode(IntPtr navMeshPtr, NavNode node);

    ///<summary>Checks whether the node referenced by the specified NavNode is active in the NavMesh.</summary>
    ///<remarks>NavMesh nodes become invalid when Unity removes the NavMesh surface or the links they belong to, or when a modification of the NavMesh in their region replaces them. Calls to <see cref="NavMesh.RemoveNavMeshData" /> or <see cref="NavMesh.RemoveLink" /> remove NavMesh surfaces and links. Calls to <see cref="NavMeshBuilder.UpdateNavMeshData" />, or carving the NavMesh with a <see cref="UnityEngine.AI.NavMeshObstacle" />, modify the NavMesh.</remarks>
    ///<param name="node">The identifier of the NavMesh node to check.</param>
    ///<returns>`true` if the node referenced by the specified NavNode is active in the NavMesh. Otherwise, `false`.</returns>
    ///<example><code lang="cs"><![CDATA[{code Modules/AI/Tests/UTFTests/Playmode/LowLevelQueries/LowLevel/CodeExamples/IsValidNodeExample.cs}]]></code></example>
    public readonly bool IsValid(NavNode node)
    {
        CheckValidPtrAndThrow();
        return node.m_PolyRef != 0 && IsValidNode(m_NavMeshPtr, node);
    }

    ///<summary>Checks whether the NavMesh node that the specified location refers to is still active.</summary>
    ///<remarks>A <see cref="NavLocation" /> returned by <see cref="NavWorld.MapLocation" /> can become invalid if the NavMesh data changes around its position, for example through carving by a <see cref="UnityEngine.AI.NavMeshObstacle" /> or a <see cref="NavMeshBuilder.UpdateNavMeshData" /> call. Verify the location before passing it to other <see cref="NavWorld" /> operations.</remarks>
    ///<param name="location">The location on the NavMesh to check. Checking the location is the same as checking `location.node` directly.</param>
    ///<returns>`true` if the NavMesh node that the specified location refers to is still active. Otherwise, `false`.</returns>
    ///<example><code lang="cs"><![CDATA[{code Modules/AI/Tests/UTFTests/Playmode/LowLevelQueries/LowLevel/CodeExamples/IsValidLocationExample.cs}]]></code></example>
    public readonly bool IsValid(NavLocation location)
    {
        return IsValid(location.node);
    }

    [NativeMethod(IsThreadSafe = true)]
    static extern int GetAgentTypeIdForNode(IntPtr navMeshPtr, NavNode node);

    ///<summary>Obtains the identifier of the agent type that the NavMesh surface or link containing the specified node is built for.</summary>
    ///<remarks>When you bake NavMesh surfaces or configure links, you must specify the **Agent Type** that can use them. A unique integer identifies each **Agent Type**. Operations such as <see cref="NavWorld.MapLocation" />, <see cref="NavMesh.GetSettingsByID" />, <see cref="NavMesh.GetSettingsNameFromID" />, <see cref="NavMeshBuilder.BuildNavMeshData" />, and <see cref="NavMesh.CalculatePath" /> all use the agent type to distinguish between NavMeshes built for different agent configurations.
    ///
    ///For more information about configuring agent types, refer to <see href="https://docs.unity3d.com/Packages/com.unity.ai.navigation@2.0/manual/NavigationWindow.html#agents-tab">Agent Types</see>.</remarks>
    ///<param name="node">The identifier of a node from a NavMesh surface or link.</param>
    ///<returns>The integer identifier of the agent type that the specified node is built or configured for. Returns -1 when the node isn't valid in this NavWorld.</returns>
    ///<example><code lang="cs"><![CDATA[{code Modules/AI/Tests/UTFTests/Playmode/LowLevelQueries/LowLevel/CodeExamples/AgentTypeForNodeExample.cs}]]></code></example>
    ///<seealso cref="NavMeshBuildSettings.agentTypeID" />
    ///<seealso cref="NavMeshLinkData.agentTypeID" />
    ///<seealso cref="NavMesh.CreateSettings" />
    public readonly int GetAgentTypeIdForNode(NavNode node)
    {
        CheckValidPtrAndThrow();
        return GetAgentTypeIdForNode(m_NavMeshPtr, node);
    }

    [NativeMethod(IsThreadSafe = true)]
    static extern int GetAreaIndexForNode(IntPtr navMeshPtr, NavNode node);

    ///<summary>Obtains the area type index assigned to the specified NavMesh node.</summary>
    ///<remarks>You define area types in the **Navigation** settings, and an index from 0 to 31 identifies each one. Use the returned value with <see cref="NavMesh.GetAreaCost" /> to look up the traversal cost for that area.
    ///
    ///For more information about defining area types, refer to <see href="https://docs.unity3d.com/Packages/com.unity.ai.navigation@2.0/manual/AreasAndCosts.html">Areas and Costs</see>.</remarks>
    ///<param name="node">The identifier of the NavMesh node to get the area type index for.</param>
    ///<returns>An integer from 0 to 31 that identifies the area type of the node.
    ///
    ///Returns 1, the index of the built-in **Not Walkable** area, when the node isn't valid in this NavWorld.</returns>
    ///<example><code lang="cs"><![CDATA[{code Modules/AI/Tests/UTFTests/Playmode/LowLevelQueries/LowLevel/CodeExamples/AreaIndexForNodeExample.cs}]]></code></example>
    public readonly int GetAreaIndexForNode(NavNode node)
    {
        CheckValidPtrAndThrow();
        return GetAreaIndexForNode(m_NavMeshPtr, node);
    }

    [NativeMethod(IsThreadSafe = true)]
    static extern NavQueryStatus GetClosestPointOnPoly(IntPtr navMeshQuery, NavNode node, Vector3 position,
        out Vector3 nearest);

    ///<summary>Creates a NavLocation by projecting a given position onto the specified NavMesh node.</summary>
    ///<remarks>When the specified node is a <see cref="NavNodeType.Polygon">polygon</see>, the returned position depends on where the specified position is relative to the polygon:
    ///
    ///- If the specified position is directly above or below the polygon, the returned position is the point on the polygon surface at the same horizontal coordinates. On a sloped polygon, this point isn't necessarily the closest point in 3D space.
    ///- Otherwise, the returned position is the point on the polygon's outer edges that is closest to the specified position.
    ///
    ///These directions are relative to the local space of the NavMesh surface that contains the polygon. To obtain the position and rotation of that surface in the world, use <see cref="NavWorld.GetInstanceTransform" />.
    ///
    ///If the specified node is a <see cref="NavNodeType.Link">link</see>, the returned position is the point on the link's end segments that is closest to the specified position. The position lies on the contact line between that segment of the link and a NavMesh surface. If either end of the link doesn't connect to a NavMesh surface, the method returns an invalid location. This can happen even when the specified link is <see cref="NavWorld.IsValid(NavNode)">valid</see>, because a link identifier stays valid while the link is disconnected. Check the returned location with <see cref="NavWorld.IsValid(NavLocation)" /> before you use it.
    ///
    ///**Important**: The returned position isn't aligned vertically to the <see href="https://docs.unity3d.com/Packages/com.unity.ai.navigation@2.0/manual/HeightMesh.html">HeightMesh</see>, if one exists.
    ///
    ///To obtain reliable positions on the NavMesh, you can also use <see cref="NavWorld.MapLocation" />, <see cref="NavWorld.MoveLocation" />, and <see cref="NavWorld.GetPortalPoints" />.</remarks>
    ///<param name="position">The world position to project onto the node.</param>
    ///<param name="node">The NavMesh node to place the location on.</param>
    ///<returns>An object that contains the specified NavMesh node and a position located on that node.
    ///
    ///If the specified node is invalid, or is a link that doesn't connect to a NavMesh surface at both ends, the returned object has an <see cref="NavNode.IsNull">empty</see> and invalid `node`, and a `position` equal to <see cref="UnityEngine.Vector3.zero" />.</returns>
    ///<example><code lang="cs"><![CDATA[{code Modules/AI/Tests/UTFTests/Playmode/LowLevelQueries/LowLevel/CodeExamples/CreateLocationExample.cs}]]></code></example>
    public readonly NavLocation CreateLocation(Vector3 position, NavNode node)
    {
        CheckValidPtrAndThrow();
        var status = GetClosestPointOnPoly(m_ImmutableQuery, node, position, out var nearest);
        return (status & NavQueryStatus.Success) != 0
            ? new NavLocation(nearest, node)
            : new NavLocation();
    }

    [NativeMethod(IsThreadSafe = true)]
    static extern unsafe void MoveLocations(IntPtr navMeshQuery, void* locations, void* targets, void* areaMasks,
        int count);

    ///<summary>Translates a series of NavMesh locations to other positions without losing contact with the surface.</summary>
    ///<remarks>This method performs the same operation as <see cref="NavWorld.MoveLocation" />, but acts sequentially on a batch of locations, given their respective destinations and area filters. All three array parameters must have the same length. Otherwise, Unity throws an <see cref="ArgumentException" /> when this method executes in the Editor.
    ///
    ///This method writes the results in place, into the <paramref name="locations" /> array.
    ///
    ///You can call this method while a pathfinding operation is in progress, because it doesn't use the <see cref="NavQueryBuffer" /> of that operation.</remarks>
    ///<param name="locations">The NavMesh locations to move across the surface. At the end of the method call, this array contains the resulting locations.</param>
    ///<param name="destinations">The world positions to use as movement targets for each of the locations.</param>
    ///<param name="areaMasks">The bitmasks of area types that each movement can traverse, one per location.</param>
    ///<example><code lang="cs"><![CDATA[{code Modules/AI/Tests/UTFTests/Playmode/LowLevelQueries/LowLevel/CodeExamples/MoveLocationsExample.cs}]]></code></example>
    ///<seealso cref="NavWorld.MoveLocation" />
    ///<seealso cref="NavLocation" />
    public readonly unsafe void MoveLocations(NativeSlice<NavLocation> locations, NativeSlice<Vector3> destinations,
        NativeSlice<int> areaMasks)
    {
        CheckValidPtrAndThrow();

        if (locations.Length != destinations.Length || locations.Length != areaMasks.Length)
            throw new ArgumentException("locations.Length, destinations.Length and areaMasks.Length must be equal");
        MoveLocations(m_ImmutableQuery, locations.GetUnsafePtr(), destinations.GetUnsafeReadOnlyPtr(),
            areaMasks.GetUnsafeReadOnlyPtr(), locations.Length);
    }

    [NativeMethod(IsThreadSafe = true)]
    static extern unsafe void MoveLocationsInSameAreas(IntPtr navMeshQuery, void* locations, void* targets,
        int count, int areaMask);

    ///<summary>Translates a series of NavMesh locations to other positions without losing contact with the surface, given one common area filter for all of them.</summary>
    ///<remarks>This method performs the same operation as <see cref="NavWorld.MoveLocations(NativeSlice{NavLocation},NativeSlice{Vector3},NativeSlice{int})" />, but applies the same area filter to all the movements. The <paramref name="locations" /> and <paramref name="destinations" /> arrays must have the same length. Otherwise, Unity throws an <see cref="ArgumentException" /> when this method executes in the Editor.
    ///
    ///You can call this method while a pathfinding operation is in progress, because it doesn't use the <see cref="NavQueryBuffer" /> of that operation.</remarks>
    ///<param name="locations">The NavMesh locations to move across the surface. At the end of the method call, this array contains the resulting locations.</param>
    ///<param name="destinations">The world positions to use as movement targets for each of the locations.</param>
    ///<param name="areaMask">The bitmask of area types that all of the movements can traverse. The default value is <see cref="NavMesh.AllAreas" />.</param>
    ///<example><code lang="cs"><![CDATA[{code Modules/AI/Tests/UTFTests/Playmode/LowLevelQueries/LowLevel/CodeExamples/MoveLocationsSharedMaskExample.cs}]]></code></example>
    ///<example><code lang="cs"><![CDATA[{code Modules/AI/Tests/UTFTests/Playmode/LowLevelQueries/LowLevel/CodeExamples/MoveLocationsSliceExample.cs}]]></code></example>
    ///<seealso cref="NavWorld.MoveLocation" />
    ///<seealso cref="NavLocation" />
    public readonly unsafe void MoveLocations(NativeSlice<NavLocation> locations,
        NativeSlice<Vector3> destinations, int areaMask = NavMesh.AllAreas)
    {
        CheckValidPtrAndThrow();

        if (locations.Length != destinations.Length)
            throw new ArgumentException("locations.Length and destinations.Length must be equal");
        MoveLocationsInSameAreas(m_ImmutableQuery, locations.GetUnsafePtr(), destinations.GetUnsafeReadOnlyPtr(),
            locations.Length, areaMask);
    }

    [NativeMethod(IsThreadSafe = true)]
    static extern NavLocation MoveLocation(IntPtr navMeshQuery, NavLocation location, Vector3 target,
        int areaMask);

    ///<summary>Translates a NavMesh location to another position without losing contact with the surface.</summary>
    ///<remarks>This method returns the location on the NavMesh that is closest to the <paramref name="destination" /> position and that also has a continuous connection on the NavMesh surface, through the allowed area types, all the way to the start position specified by the <paramref name="location" /> parameter. If the <paramref name="destination" /> position is outside the edges of the surface or of its allowed areas, this method returns a position at the edge. The search for a connected pathway is constrained to a circular area between the start and destination points. This constraint makes the operation fast, but it doesn't find a path that deviates widely to go around large obstacles.
    ///
    ///The movement doesn't cross <see href="https://docs.unity3d.com/Packages/com.unity.ai.navigation@2.0/api/Unity.AI.Navigation.NavMeshLink.html">NavMesh Links</see>.
    ///
    ///You can call this method while a pathfinding operation is in progress, because it doesn't use the <see cref="NavQueryBuffer" /> of that operation.
    ///
    ///For more information about the area types that <paramref name="areaMask" /> filters, refer to <see href="https://docs.unity3d.com/Packages/com.unity.ai.navigation@2.0/manual/AreasAndCosts.html">Areas and Costs</see>.</remarks>
    ///<param name="location">The NavMesh location to move across the surface.</param>
    ///<param name="destination">The world position to move the location toward.</param>
    ///<param name="areaMask">The bitmask of area types that the movement can traverse. A value of 1 at an area's index allows that area, and a value of 0 excludes it. The default value is <see cref="NavMesh.AllAreas" />.</param>
    ///<returns>A new location on the NavMesh placed as closely as possible to the specified <paramref name="destination" /> position.
    ///
    ///Returns the start <paramref name="location" /> when that start is inside an area that the <paramref name="areaMask" /> doesn't allow.</returns>
    ///<example><code lang="cs"><![CDATA[{code Modules/AI/Tests/UTFTests/Playmode/LowLevelQueries/LowLevel/CodeExamples/MoveLocationExample.cs}]]></code></example>
    ///<seealso cref="NavWorld.MoveLocations(NativeSlice{NavLocation},NativeSlice{Vector3},NativeSlice{int})" />
    ///<seealso cref="NavWorld.MoveLocations(NativeSlice{NavLocation},NativeSlice{Vector3},int)" />
    public readonly NavLocation MoveLocation(NavLocation location, Vector3 destination, int areaMask = NavMesh.AllAreas)
    {
        CheckValidPtrAndThrow();
        return MoveLocation(m_ImmutableQuery, location, destination, areaMask);
    }

    [NativeMethod(IsThreadSafe = true)]
    static extern bool GetPortalPoints(IntPtr navMeshQuery, NavNode node, NavNode neighbor,
        out Vector3 left, out Vector3 right);

    ///<summary>Obtains the end points of the line segment common to two adjacent NavMesh nodes.</summary>
    ///<remarks>For two polygons that are part of a NavMesh surface, this method returns the edge where both polygons meet. Any movement that crosses from one of the two nodes to the other passes through this edge. If the two polygons are in different NavMesh tiles, the connected edges can be of different length or have different start and end positions from each other. If this happens, the resulting separation edge is the overlapping part of the edges, which can be shorter than either of the individual edges.
    ///
    ///When one node is a link and the other is a polygon, the returned points are placed where the link intersects the polygon.
    ///
    ///The resulting positions are in world space. To transform them into a NavMesh's local space, use the inverse of the results from <see cref="NavWorld.GetInstanceTransform" />.</remarks>
    ///<param name="node">The first NavMesh node of the adjacent pair.</param>
    ///<param name="neighbor">The second NavMesh node of the adjacent pair.</param>
    ///<param name="left">One of the world points of the resulting separation edge. This point is the left side of the edge when traversing from the first node to the second.</param>
    ///<param name="right">One of the world points of the resulting separation edge. This point is the right side of the edge when traversing from the first node to the second.</param>
    ///<returns>`true` if a connection exists between the two NavMesh nodes. Otherwise, `false`.</returns>
    ///<example><code lang="cs"><![CDATA[{code Modules/AI/Tests/UTFTests/Playmode/LowLevelQueries/LowLevel/CodeExamples/PortalPointsExample.cs}]]></code></example>
    ///<seealso cref="NavWorld.GetEdgesAndNeighbors" />
    public readonly bool GetPortalPoints(NavNode node, NavNode neighbor, out Vector3 left, out Vector3 right)
    {
        CheckValidPtrAndThrow();
        return GetPortalPoints(m_ImmutableQuery, node, neighbor, out left, out right);
    }

    [NativeMethod(IsThreadSafe = true)]
    static extern void GetInstanceTransform(IntPtr navMesh, NavNode node,
        out Vector3 position, out Quaternion rotation);

    ///<summary>Retrieves the position and rotation of the NavMesh surface that contains the specified NavMesh node.</summary>
    ///<remarks>Unity defines the transform of a <see cref="NavMeshData" /> surface from the `position` and `rotation` values that you declare when you bake the surface with <see cref="NavMeshBuilder.BuildNavMeshData" />, or as part of a <see href="https://docs.unity3d.com/Packages/com.unity.ai.navigation@2.0/api/Unity.AI.Navigation.NavMeshSurface.html">NavMesh Surface</see>, or when you explicitly set the values for <see cref="NavMeshData.position" /> and <see cref="NavMeshData.rotation" />.
    ///
    ///You can also specify custom transforms for <see cref="NavMeshDataInstance">NavMeshDataInstances</see> when you create them, by passing explicit `position` and `rotation` values to <see cref="NavMesh.AddNavMeshData(NavMeshData, Vector3, Quaternion)" />.
    ///
    ///**Important**: This method doesn't return the position and orientation of a single NavMesh polygon. It returns the position and rotation of the surface that owns the polygon.
    ///
    ///**Note**: This method returns zero and identity instead of the actual transform for NavMesh Links that you instantiate with <see cref="NavMesh.AddLink(NavMeshLinkData, Vector3, Quaternion)" />.</remarks>
    ///<param name="node">The NavMesh node whose owner's transform to retrieve.</param>
    ///<param name="position">Outputs the world position of the NavMesh surface that owns the specified node.
    ///
    ///This is a zero vector when the NavMesh node is a <see href="https://docs.unity3d.com/Packages/com.unity.ai.navigation@2.0/api/Unity.AI.Navigation.NavMeshLink.html">NavMesh Link</see>.</param>
    ///<param name="rotation">Outputs the world rotation of the NavMesh surface that owns the specified node.
    ///
    ///This is <see cref="Quaternion.identity" /> when the NavMesh node is a NavMesh Link.</param>
    ///<example><code lang="cs"><![CDATA[{code Modules/AI/Tests/UTFTests/Playmode/LowLevelQueries/LowLevel/CodeExamples/InstanceTransformExample.cs}]]></code></example>
    ///<seealso cref="NavWorld.GetNodeType" />
    public readonly void GetInstanceTransform(NavNode node, out Vector3 position, out Quaternion rotation)
    {
        CheckValidPtrAndThrow();
        GetInstanceTransform(m_NavMeshPtr, node, out position, out rotation);
    }

    [NativeMethod(IsThreadSafe = true)]
    [StaticAccessor("NavMesh", StaticAccessorType.DoubleColon)]
    [NativeName("DecodePolyIdType")]
    static extern int GetNodeTypeInternal(NavNode node);

    ///<summary>Determines whether the NavMesh node is a polygon or a link.</summary>
    ///<remarks>Unity encodes the type in the <see cref="NavNode" /> identifier itself, so you can determine the type even after the specified node becomes invalid in the query's NavWorld. Use this method to decide whether to treat a node as a NavMesh surface polygon or as a link before you inspect its geometry.</remarks>
    ///<param name="node">The identifier of a node from a NavMesh surface or link.</param>
    ///<returns>`Polygon` when the node is a polygon on a NavMesh surface.
    ///
    ///`Link` when the node is a <see href="https://docs.unity3d.com/Packages/com.unity.ai.navigation@2.0/api/Unity.AI.Navigation.NavMeshLink.html">NavMesh Link</see> or a generated link baked into a NavMeshData object.
    ///
    ///`Undefined` when the node is empty and no query has produced it.</returns>
    ///<example><code lang="cs"><![CDATA[{code Modules/AI/Tests/UTFTests/Playmode/LowLevelQueries/LowLevel/CodeExamples/GetNodeTypeExample.cs}]]></code></example>
    ///<seealso cref="NavNodeType" />
    public readonly NavNodeType GetNodeType(NavNode node)
    {
        CheckValidPtrAndThrow();
        if (node.IsNull())
            return NavNodeType.Undefined;

        return (NavNodeType)GetNodeTypeInternal(node);
    }

    [NativeMethod(IsThreadSafe = true)]
    [StaticAccessor("GetNavMeshManager()")]
    [NativeName("GetLinkPolyRef")]
    static extern NavNode GetLinkNode(int linkInstance);

    ///<summary>Retrieves the navigation node of a link that connects to one or more NavMeshes.</summary>
    ///<remarks>The resulting link identifier is <see cref="NavWorld.IsValid(NavNode)">valid</see> for any link instance that is <see cref="NavMesh.IsLinkValid">valid</see>. This is true even if the link doesn't connect to any NavMeshes, or if the link is deactivated with <see cref="NavMesh.SetLinkActive" />. A link instance preserves its unique identifier for as long as the application runs, regardless of whether it connects to new NavMeshes or it disconnects from existing ones. The link identifier becomes invalid when the link is <see cref="NavMesh.RemoveLink">removed</see> from the navigation system, or when all data of the navigation system is <see cref="NavMesh.RemoveAllNavMeshData">removed</see>.
    ///
    ///**Note**: You can't change the properties of an existing link instance. However, you can remove the existing instance and then replace it with one that has the modified <see cref="NavMeshLinkData">properties</see>.
    ///
    ///**Note**: The navigation system doesn't provide a way to retrieve the <see cref="NavMeshLinkInstance" /> that corresponds to a <see cref="NavNode" />. You need to address that use case yourself. For example, you can store link instance and identifier pairs in a list or dictionary, which you can then search when needed.</remarks>
    ///<param name="linkInstance">The object that identifies a navigation link created between locations on one or more NavMeshes.</param>
    ///<returns>The identifier of the node that represents the link in the navigation system.</returns>
    ///<example nocheck="true"><code lang="cs"><![CDATA[{code Modules/AI/Tests/UTFTests/Playmode/LowLevelQueries/LowLevel/CodeExamples/ShowNavMeshLinkConnectivityInfo.cs}]]></code></example>
    ///<seealso cref="NavMesh.AddLink(NavMeshLinkData)" />
    ///<seealso cref="NavWorld.GetEdgesAndNeighbors" />
    public readonly NavNode GetLinkNode(NavMeshLinkInstance linkInstance)
    {
        CheckValidPtrAndThrow();
        return GetLinkNode(linkInstance.id);
    }

    // Trace a ray between two points on the NavMesh.
    [NativeMethod(IsThreadSafe = true)]
    static extern unsafe NavQueryStatus Raycast(IntPtr navMeshQuery, NavLocation start, Vector3 targetPosition,
        int areaMask, void* costs, out NavMeshHit hit, void* path, out int pathCount, int maxPath);

    ///<summary>Traces a line between two points on the NavMesh.</summary>
    ///<remarks>This method traces a ray across the NavMesh from a start location toward a target position, and reports where the ray stops.
    ///
    ///Use this method to check whether an agent can walk unobstructed between two points on the NavMesh. For example, if your character has an evasive dodge move that needs space, you can trace rays from the character's location in multiple directions to find a spot that the character can dodge to.
    ///
    ///The <paramref name="areaMask" /> bitmask uses one bit per area type, with indexes from 0 to 31. Set a bit to 1 to allow the ray to pass through that area, or to 0 to block it. The <paramref name="costs" /> array provides multipliers for each of the 32 area types and acts on the distance reported by the ray when it crosses each area. It must be either empty or exactly 32 elements long. Otherwise, Unity throws an <see cref="ArgumentException" /> when this method executes in the Editor. Unlike <see cref="NavWorld.BeginFindPath" />, this method doesn't reject individual cost values below `1.0f`. For more information, refer to <see href="https://docs.unity3d.com/Packages/com.unity.ai.navigation@2.0/manual/AreasAndCosts.html">Areas and Costs</see> and <see cref="NavMesh.GetAreaCost" />.
    ///
    ///This method is similar to <see cref="NavMesh.Raycast(Vector3, Vector3, out NavMeshHit, int)" /> and shares the same underlying implementation.
    ///
    ///This method has the following differences:
    ///
    ///- You can use it in parallel [jobs](xref:JobSystem).
    ///- It returns status flags that indicate whether the operation succeeded or failed.
    ///- The area costs affect the reported `hit.distance`.
    ///- It doesn't adjust the resulting `hit.position` on the vertical axis according to the <see href="https://docs.unity3d.com/Packages/com.unity.ai.navigation@2.0/manual/HeightMesh.html">HeightMesh</see>, if one exists.
    ///- It has a variant that also returns the list of polygons through which the ray passes.
    ///
    ///The returned `hit.distance` is measured along the straight line from `start.position` toward <paramref name="targetPosition" />, up to the point where the ray stops: <paramref name="targetPosition" /> if nothing blocks the ray, or the point on that line where the ray hits a NavMesh edge. It isn't measured to `hit.position`, which is that point projected onto the NavMesh surface. Unity multiplies the length of each part of that line that crosses a separate area by the cost of that area, and adds up the results. For a target above or below the NavMesh, `hit.distance` therefore includes the height difference along that line, even though `hit.position` lies on the NavMesh surface.
    ///
    ///First, this method verifies that the start location is valid in the NavWorld. It doesn't map the target point onto the NavMesh. It then traces a ray from the start point toward the target. If the computation succeeds, the <paramref name="hit" /> data contains information about the furthest point that the ray reaches. This happens whether or not an obstruction blocks the path from the source to the target.
    ///
    ///If the computation fails, the returned <paramref name="hit" /> contains invalid data. Most notably, the `hit.distance` field has the value <see cref="float.PositiveInfinity" />.
    ///
    ///If the raycast terminates on an outer edge, `hit.mask` is 0; otherwise it contains the area mask of the blocking polygon.
    ///
    ///This method differs from <see cref="M:UnityEngine.Physics.Raycast" />. It detects all kinds of navigation obstruction, such as holes in the ground. It also follows slopes, if the area is navigable.</remarks>
    ///<param name="hit">Receives the properties of the location where the ray terminates.</param>
    ///<param name="start">The start location of the ray on the NavMesh. `start.node` must be of the type <see cref="NavNodeType.Polygon" />.</param>
    ///<param name="targetPosition">The desired end of the ray, in world coordinates.</param>
    ///<param name="areaMask">A bitmask that correlates index positions with area types. A value of 1 allows the ray to pass through that area, and a value of 0 blocks it. The default value is <see cref="NavMesh.AllAreas" />.</param>
    ///<param name="costs">The cost multipliers for the 32 possible area types. These multipliers affect the reported ray distance. The default value is the set of area costs configured in the project settings.</param>
    ///<returns>A bitfield with one of the following two main flags set:
    ///
    ///`Success` if this method can trace the ray correctly with the provided arguments.
    ///
    ///`Failure` if the <paramref name="start" /> location isn't valid in the query's NavWorld, or if it's inside an area that the <paramref name="areaMask" /> argument doesn't permit, or if it's on a <see href="https://docs.unity3d.com/Packages/com.unity.ai.navigation@2.0/api/Unity.AI.Navigation.NavMeshLink.html">NavMesh Link</see>.</returns>
    ///<example><code lang="cs"><![CDATA[{code Modules/AI/Tests/UTFTests/Playmode/LowLevelQueries/LowLevel/CodeExamples/TargetReachable.cs}]]></code></example>
    public readonly unsafe NavQueryStatus Raycast(out NavMeshHit hit, NavLocation start, Vector3 targetPosition,
        int areaMask = NavMesh.AllAreas, NativeArray<float> costs = new())
    {
        const int kAreaCount = 32;
        CheckValidPtrAndThrow();

        if (costs.Length != 0)
        {
            if (costs.Length != kAreaCount)
                throw new ArgumentException(
                    string.Format("The number of costs ({0}) must be exactly {1}, one for each possible area type.",
                        costs.Length, kAreaCount), nameof(costs));
        }
        void* costsPtr = costs.Length == kAreaCount ? costs.GetUnsafePtr() : null;
        var status = Raycast(m_ImmutableQuery, start, targetPosition, areaMask, costsPtr, out hit, null, out _, 0);
        status &= ~NavQueryStatus.MoreDataAvailable;
        return status;
    }

    ///<summary>Traces a line between two points on the NavMesh, and returns the list of polygons through which it passes.</summary>
    ///<remarks>Even if the <paramref name="path" /> buffer is too small, it still holds as many polygons as it has room for, starting from the ray's origin location. In that case, the returned status also carries the <see cref="NavQueryStatus.MoreDataAvailable" /> flag.
    ///
    ///In every other respect, this overload behaves like <see cref="NavWorld.Raycast(out NavMeshHit, NavLocation, Vector3, int, NativeArray{float})" />. The documentation for that overload describes in detail how this method traces the ray, how the area costs affect `hit.distance`, and what the <paramref name="hit" /> data contains.</remarks>
    ///<param name="hit">Receives the properties of the location where the ray terminates.</param>
    ///<param name="path">A buffer that receives the sequence of polygons through which the ray passes.</param>
    ///<param name="pathCount">The reported number of polygons through which the ray passes, all stored in the <paramref name="path" /> buffer. It is never greater than `path.Length`.</param>
    ///<param name="start">The start location of the ray on the NavMesh. `start.node` must be of the type <see cref="NavNodeType.Polygon" />.</param>
    ///<param name="targetPosition">The desired end of the ray, in world coordinates.</param>
    ///<param name="areaMask">A bitmask that correlates index positions with area types. A value of 1 allows the ray to pass through that area, and a value of 0 blocks it. The default value is <see cref="NavMesh.AllAreas" />.</param>
    ///<param name="costs">The cost multipliers for the 32 possible area types. These multipliers affect the reported ray distance. The default value is the set of area costs configured in the project settings.</param>
    ///<returns>A bitfield with one of the following two main flags set:
    ///
    ///`Success` if this method can trace the ray correctly with the provided arguments.
    ///
    ///`Failure` if the <paramref name="start" /> location isn't valid in the query's NavWorld, or if it's inside an area that the <paramref name="areaMask" /> argument doesn't permit, or if it's on a <see href="https://docs.unity3d.com/Packages/com.unity.ai.navigation@2.0/api/Unity.AI.Navigation.NavMeshLink.html">NavMesh Link</see>.</returns>
    ///<example><code lang="cs"><![CDATA[{code Modules/AI/Tests/UTFTests/Playmode/LowLevelQueries/LowLevel/CodeExamples/StraightPathFromRay.cs}]]></code></example>
    ///<seealso cref="NavNode" />
    public readonly unsafe NavQueryStatus Raycast(out NavMeshHit hit, NativeSlice<NavNode> path, out int pathCount,
        NavLocation start, Vector3 targetPosition,
        int areaMask = NavMesh.AllAreas, NativeArray<float> costs = new())
    {
        const int kAreaCount = 32;
        CheckValidPtrAndThrow();

        if (costs.Length != 0)
        {
            if (costs.Length != kAreaCount)
                throw new ArgumentException(
                    string.Format("The number of costs ({0}) must be exactly {1}, one for each possible area type.",
                        costs.Length, kAreaCount), nameof(costs));
        }
        void* costsPtr = costs.Length == kAreaCount ? costs.GetUnsafePtr() : null;
        void* pathPtr = path.Length > 0 ? path.GetUnsafePtr() : null;
        var maxPath = pathPtr != null ? path.Length : 0;
        var status = Raycast(m_ImmutableQuery, start, targetPosition, areaMask, costsPtr, out hit, pathPtr,
            out pathCount, maxPath);
        return status;
    }

    [NativeMethod(IsThreadSafe = true)]
    static extern unsafe NavQueryStatus GetEdgesAndNeighbors(IntPtr navMeshPtr, NavNode node,
        int maxVertices, int maxNei,
        void* vertices, void* neighbors, void* edgeIndices,
        out int vertCount, out int neighborsCount);

    ///<summary>Retrieves the vertices of a specified node and the identifiers of all the navigation nodes to which it connects.</summary>
    ///<remarks><see cref="NavNodeType.Polygon">Polygonal</see> nodes of the NavMesh have a minimum of three and a maximum of six vertices, while <see cref="NavNodeType.Link">link</see> nodes always have four vertices regardless of their width. The index of an element in <paramref name="edgeIndices" /> is also an index in the <paramref name="neighbors" /> array, and the value of that <paramref name="edgeIndices" /> element is an index in the <paramref name="edgeVertices" /> array.
    ///
    ///A <see cref="NavNodeType.Polygon">polygon</see> of a NavMesh surface connects to all other neighboring polygons with which it shares an edge, as well as all the <see cref="NavNodeType.Link">NavMesh Links</see> that leave from anywhere on its surface. The polygon doesn't connect to other polygons with which it shares only a vertex.
    ///
    ///Each point returned in the <paramref name="edgeVertices" /> array represents the start of a <paramref name="node" />'s edge and the subsequent element in the array is the end point of that edge. All vertices form a closed polygonal line. The last and first elements define the last edge.
    ///
    ///A <see cref="NavNodeType.Link">NavMesh Link</see> connects to all the NavMesh polygons that each end of the link intersects with, regardless of whether the link is unidirectional.
    ///
    ///For link nodes, the returned <paramref name="edgeVertices" /> array contains two pairs of points, at indexes [0] and [1], and at indexes [2] and [3], that define the end points of the start and end edges of the link, in this order. These are the world positions that Unity establishes when it instantiates the link in the NavMesh world. For nodes of NavMesh Links with the width set to 0, the pairs contain the same value in both of their elements.
    ///
    ///A node from the <paramref name="neighbors" /> array lies at the edge returned in <paramref name="edgeIndices" /> at the same index.
    ///
    ///If both the specified <paramref name="node" /> and its neighbor are NavMesh <see cref="NavNodeType.Polygon">polygons</see>, then the corresponding <paramref name="edgeIndices" /> value represents the index of the polygon edge that leads from <paramref name="node" /> to the neighbor. For example, `edgeVertices[edgeIndices[2]]` represents the start point of the edge that is common between <paramref name="node" /> and the `neighbors[2]` node, and `edgeVertices[(edgeIndices[2] + 1) % verticesCount]` is the end point of that edge.
    ///
    ///A NavMesh polygon can have a maximum of 6 edges. This means the <paramref name="edgeIndices" /> value corresponding to a polygon-polygon connection is from 0 to 5. An edge usually connects only the two polygons that share it, but edges that sit at a tile border can connect one polygon in the first tile to multiple polygons in the second tile. In this case, <paramref name="edgeIndices" /> report the same value for all of those neighbors.
    ///
    ///If either the specified <paramref name="node" /> or the neighbor is a <see cref="NavNodeType.Link">link</see>, then the corresponding <paramref name="edgeIndices" /> value represents the side on the link where the connection is made: 0 for <see cref="NavMeshLinkData.startPosition">start</see> and 2 for <see cref="NavMeshLinkData.endPosition">end</see>. When the <paramref name="node" /> is a polygon and the neighbor is a link, the value acts only as information about the side of the link where the two nodes connect. Don't use it as an index in the <paramref name="edgeVertices" /> array.
    ///
    ///When the <paramref name="neighbors" /> and <paramref name="edgeIndices" /> buffers both have positive capacity, they must be the same size. Otherwise, Unity throws an <see cref="ArgumentException" /> when this method executes in the Editor.
    ///
    ///You can set any of the buffers to have zero capacity for the cases when you don't need the results.
    ///
    ///The returned <paramref name="verticesCount" /> and <paramref name="neighborsCount" /> values express the number of elements that make up the result in the output buffers of sufficient size. Unity still fills buffers that aren't large enough with valid results, up to their full capacity.
    ///
    ///The five result parameters (<paramref name="edgeVertices" />, <paramref name="neighbors" />, <paramref name="edgeIndices" />, <paramref name="verticesCount" />, and <paramref name="neighborsCount" />) don't act as input and don't change the internal navigation data in any way. If the operation fails, Unity doesn't write to the result buffers, and the values of <paramref name="verticesCount" /> and <paramref name="neighborsCount" /> are undefined. Check the returned status before you use any of the results.</remarks>
    ///<param name="node">The identifier of the node from a NavMesh surface or a <see href="https://docs.unity3d.com/Packages/com.unity.ai.navigation@2.0/api/Unity.AI.Navigation.NavMeshLink.html">NavMesh Link</see> to retrieve the vertices and neighbors for.</param>
    ///<param name="edgeVertices">The result buffer that receives the world positions describing the geometry of the input navigation <paramref name="node" />. It can have zero capacity.</param>
    ///<param name="neighbors">The result buffer that holds the identifiers of all the navigation nodes immediately reachable from the specified <paramref name="node" />. It can have zero capacity.</param>
    ///<param name="edgeIndices">The helper result buffer that maps each neighbor node to an edge of the specified <paramref name="node" />. It can have zero capacity.</param>
    ///<param name="verticesCount">The total number of vertices that describe the geometry of the input <paramref name="node" />. This is independent of the capacity of the <paramref name="edgeVertices" /> result buffer.</param>
    ///<param name="neighborsCount">The total number of navigation nodes the input <paramref name="node" /> connects to. This is independent of the capacity of the result buffers (<paramref name="neighbors" /> and <paramref name="edgeIndices" />).</param>
    ///<returns>A bitfield with one of the following two main flags set:
    ///
    ///`Success` if Unity can evaluate the neighbors and vertices of the specified node, regardless of the result. The <paramref name="verticesCount" /> and <paramref name="neighborsCount" /> are always valid in this case.
    ///
    ///`Failure` if Unity can't use the <paramref name="node" /> identifier to retrieve the neighbors or geometry information. In this case, Unity doesn't write to the result buffers, and the values of <paramref name="verticesCount" /> and <paramref name="neighborsCount" /> are undefined.
    ///
    ///`InvalidParameter` is part of the returned flags if the specified navigation node isn't <see cref="NavWorld.IsValid(NavNode)">valid</see> in the query's NavWorld.
    ///
    ///`MoreDataAvailable` is part of the flags that Unity returns from this method when any of the result buffers you provide has a capacity greater than zero but isn't large enough to hold all the neighbor nodes the input <paramref name="node" /> connects to, or all of its edge vertices. Buffers with zero capacity never cause this flag.</returns>
    ///<example><code lang="cs"><![CDATA[{code Modules/AI/Tests/UTFTests/Playmode/LowLevelQueries/LowLevel/CodeExamples/NavMeshNodeEdgesDrawer.cs}]]></code></example>
    ///<seealso cref="NavWorld.GetNodeType" />
    ///<seealso cref="NavWorld.GetPortalPoints" />
    public readonly unsafe NavQueryStatus GetEdgesAndNeighbors(NavNode node,
        NativeSlice<Vector3> edgeVertices, NativeSlice<NavNode> neighbors, NativeSlice<byte> edgeIndices,
        out int verticesCount, out int neighborsCount)
    {
        CheckValidPtrAndThrow();

        if (edgeIndices.Length != neighbors.Length && neighbors.Length > 0 && edgeIndices.Length > 0)
        {
            throw new ArgumentException($"The length of the {nameof(edgeIndices)} buffer ({edgeIndices.Length}) " +
                $"needs to be the same as that of the {nameof(neighbors)} buffer ({neighbors.Length}) " +
                "because the elements from the two arrays will pair up at the same index.");
        }
        void* vertPtr = edgeVertices.Length > 0 ? edgeVertices.GetUnsafePtr() : null;
        void* neiPtr = neighbors.Length > 0 ? neighbors.GetUnsafePtr() : null;
        void* edgesPtr = edgeIndices.Length > 0 ? edgeIndices.GetUnsafePtr() : null;
        var maxVertices = edgeVertices.Length;
        var maxNeighbors = neighbors.Length > 0 ? neighbors.Length : edgeIndices.Length;
        var status = GetEdgesAndNeighbors(m_NavMeshPtr, node, maxVertices, maxNeighbors,
            vertPtr, neiPtr, edgesPtr,
            out verticesCount, out neighborsCount);
        return status;
    }

    [NativeMethod(IsThreadSafe = true)]
    [StaticAccessor("GetNavMeshManager()")]
    [NativeName("GetPolyRefsForGeneratedLinks")]
    static extern unsafe int GetGeneratedLinkNodes(int navMeshDataInstance, void* nodes, int nodesLength,
        int start, int size);

    ///<summary>Retrieves the NavNode identifiers for internal navigation links baked into the specified NavMeshDataInstance.</summary>
    ///<remarks>Certain NavMesh baking workflows produce internal navigation links stored directly in the <see cref="NavMeshData" /> that act similarly to <see href="https://docs.unity3d.com/Packages/com.unity.ai.navigation@2.0/api/Unity.AI.Navigation.NavMeshLink.html">NavMesh Links</see> but aren't individually accessible as separate runtime objects. Use <see cref="NavWorld.GetGeneratedLinksCount" /> to determine how many such links a <see cref="NavMeshDataInstance" /> contains before sizing the <paramref name="linkNodes" /> buffer.
    ///
    ///The <paramref name="start" /> and <paramref name="length" /> parameters let you retrieve a subset of the full list. Retrieving a subset is useful when you process large batches.</remarks>
    ///<param name="navMeshInstance">The NavMeshDataInstance that contains the baked links.</param>
    ///<param name="linkNodes">The buffer that receives the NavNode identifiers of the baked links, starting at index 0.</param>
    ///<param name="start">The zero-based index of the first baked link to retrieve. The default value is 0.</param>
    ///<param name="length">The maximum number of baked links to retrieve. The default value is <see cref="int.MaxValue" />, which retrieves all the remaining links from <paramref name="start" />.</param>
    ///<returns>The number of NavNode identifiers written into <paramref name="linkNodes" />.</returns>
    ///<example><code lang="cs"><![CDATA[{code Modules/AI/Tests/UTFTests/Playmode/LowLevelQueries/LowLevel/CodeExamples/GeneratedLinkNodesExample.cs}]]></code></example>
    ///<seealso cref="NavWorld.GetGeneratedLinksCount" />
    ///<seealso cref="NavWorld.GetLinkNode" />
    ///<seealso cref="NavWorld.IsValid(NavNode)" />
    public readonly unsafe int GetGeneratedLinkNodes(NavMeshDataInstance navMeshInstance,
        NativeSlice<NavNode> linkNodes, int start = 0, int length = int.MaxValue)
    {
        CheckValidPtrAndThrow();
        void* nodesPtr = linkNodes.Length > 0 ? linkNodes.GetUnsafePtr() : null;
        var maxNodes = linkNodes.Length;
        return GetGeneratedLinkNodes(navMeshInstance.id, nodesPtr, maxNodes, start, length);
    }

    [NativeMethod(IsThreadSafe = true)]
    [StaticAccessor("GetNavMeshManager()")]
    [NativeName("GetGeneratedLinksCount")]
    static extern int GetGeneratedLinksCountInternal(int navMeshDataInstanceId);

    ///<summary>Obtains the total number of internal navigation links baked into the specified NavMeshDataInstance.</summary>
    ///<remarks>Use the returned count to size the buffer that you pass to <see cref="NavWorld.GetGeneratedLinkNodes" />, so that a single call retrieves all the baked links. The count covers only the links baked into the NavMeshData itself, not the links added separately to the navigation system at runtime.</remarks>
    ///<param name="navMeshInstance">The NavMeshDataInstance to count the baked links for.</param>
    ///<returns>The total number of navigation links baked into the specified NavMeshDataInstance.</returns>
    ///<example><code lang="cs"><![CDATA[{code Modules/AI/Tests/UTFTests/Playmode/LowLevelQueries/LowLevel/CodeExamples/GeneratedLinksCountExample.cs}]]></code></example>
    ///<seealso cref="NavWorld.GetGeneratedLinkNodes" />
    public readonly int GetGeneratedLinksCount(NavMeshDataInstance navMeshInstance)
    {
        CheckValidPtrAndThrow();
        return GetGeneratedLinksCountInternal(navMeshInstance.id);
    }
}
