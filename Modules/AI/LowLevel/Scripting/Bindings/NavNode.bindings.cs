// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace Unity.AI.Navigation.LowLevel;

///<summary>Represents a compact identifier for the data of a navigation graph node.</summary>
///<remarks><see cref="NavWorld" /> operations use it to pinpoint and access nodes in the NavMesh or NavMesh Links. Only one agent type can use each node.
///
///This identifier becomes invalid once the node is removed from the NavMesh, either by completely removing the surface or by modifying the surface in the node's immediate vicinity.
///
///For more information about the surfaces that nodes describe, refer to <see href="https://docs.unity3d.com/Packages/com.unity.ai.navigation@2.0/manual/NavInnerWorkings.html#walkable-areas">Walkable Areas</see>.</remarks>
///<seealso cref="NavWorld.IsValid(NavNode)" />
///<example><code lang="cs"><![CDATA[{code Modules/AI/Tests/UTFTests/Playmode/LowLevelQueries/LowLevel/CodeExamples/NavNodeExample.cs}]]></code></example>
public struct NavNode : IEquatable<NavNode>
{
    internal ulong m_PolyRef;

    ///<summary>Returns true if two `NavNode` values refer to the same NavMesh node.</summary>
    ///<remarks>This operator is a syntactic shortcut equivalent to calling <see cref="NavNode.Equals(NavNode)" />. Use it inside expressions where the `==` syntax is more concise than an explicit method call. Two null <see cref="NavNode" /> values are considered equal.</remarks>
    ///<param name="left">The `NavNode` on the left side of the operator.</param>
    ///<param name="right">The `NavNode` on the right side of the operator.</param>
    ///<returns>`true` if the two `NavNode` values share the same identifier or are both null, `false` otherwise.</returns>
    ///<seealso cref="NavNode.IsNull()" />
    ///<example><code lang="cs"><![CDATA[{code Modules/AI/Tests/UTFTests/Playmode/LowLevelQueries/LowLevel/CodeExamples/NavNodeEqualOperatorExample.cs}]]></code></example>
    [MethodImpl(MethodImplOptionsEx.AggressiveInlining)]
    public static bool operator ==(NavNode left, NavNode right) { return left.m_PolyRef == right.m_PolyRef; }

    ///<summary>Returns true if two `NavNode` values refer to different NavMesh nodes.</summary>
    ///<remarks>This operator is a syntactic shortcut equivalent to negating the result of <see cref="NavNode.Equals(NavNode)" />. Use it inside expressions where the `!=` syntax is more concise than an explicit method call. A null <see cref="NavNode" /> is considered different from any non-null one.</remarks>
    ///<param name="left">The `NavNode` on the left side of the operator.</param>
    ///<param name="right">The `NavNode` on the right side of the operator.</param>
    ///<returns>`true` if the two `NavNode` values reference different nodes or differ in null state, `false` otherwise.</returns>
    ///<seealso cref="NavNode.IsNull()" />
    ///<example><code lang="cs"><![CDATA[{code Modules/AI/Tests/UTFTests/Playmode/LowLevelQueries/LowLevel/CodeExamples/NavNodeNotEqualOperatorExample.cs}]]></code></example>
    [MethodImpl(MethodImplOptionsEx.AggressiveInlining)]
    public static bool operator !=(NavNode left, NavNode right) { return left.m_PolyRef != right.m_PolyRef; }

    ///<summary>Checks whether this `NavNode` refers to the same navigation node as another.</summary>
    ///<remarks>The comparison uses the internal identifier of the node. Two <see cref="NavNode" /> values are equal even if they refer to a node that has since been removed from the NavMesh, because the identifier itself doesn't change. Use <see cref="NavWorld.IsValid(NavNode)" /> to determine whether the node is still active in the NavMesh.</remarks>
    ///<param name="other">A `NavNode` to compare this one with.</param>
    ///<returns>`true` if two `NavNode` objects refer to the same NavMesh node, and `false` otherwise.</returns>
    ///<example><code lang="cs"><![CDATA[{code Modules/AI/Tests/UTFTests/Playmode/LowLevelQueries/LowLevel/CodeExamples/NavNodeEqualsExample.cs}]]></code></example>
    [MethodImpl(MethodImplOptionsEx.AggressiveInlining)]
    public readonly bool Equals(NavNode other) { return m_PolyRef == other.m_PolyRef; }

    ///<summary>Checks whether this `NavNode` refers to the same navigation node as another.</summary>
    ///<remarks>The comparison uses the internal identifier of the node. Two <see cref="NavNode" /> values are equal even if they refer to a node that has since been removed from the NavMesh, because the identifier itself doesn't change. Use <see cref="NavWorld.IsValid(NavNode)" /> to determine whether the node is still active in the NavMesh.</remarks>
    ///<param name="obj">An object to interpret as a `NavNode` and to compare this one with.</param>
    ///<returns>`true` if two `NavNode` objects refer to the same NavMesh node, and `false` otherwise.</returns>
    ///<example><code lang="cs"><![CDATA[{code Modules/AI/Tests/UTFTests/Playmode/LowLevelQueries/LowLevel/CodeExamples/NavNodeEqualsExample.cs}]]></code></example>
    [MethodImpl(MethodImplOptionsEx.AggressiveInlining)]
    public readonly override bool Equals(object obj)
    {
        return obj is NavNode other && m_PolyRef == other.m_PolyRef;
    }

    ///<summary>Obtains the hash code of this `NavNode` for use in collections.</summary>
    ///<remarks>The returned value is derived from the internal identifier of the <see cref="NavNode" /> and is suitable for storing nodes in hash-based collections such as <see cref="System.Collections.Generic.Dictionary{TKey,TValue}" /> or <see cref="System.Collections.Generic.HashSet{T}" />. Two `NavNode` values that compare equal through <see cref="NavNode.Equals(NavNode)" /> also produce the same hash code.</remarks>
    ///<returns>The hash code derived from the node identifier, suitable for use in hash-based collections.</returns>
    ///<example><code lang="cs"><![CDATA[{code Modules/AI/Tests/UTFTests/Playmode/LowLevelQueries/LowLevel/CodeExamples/NavNodeHashExample.cs}]]></code></example>
    [MethodImpl(MethodImplOptionsEx.AggressiveInlining)]
    public readonly override int GetHashCode() { return m_PolyRef.GetHashCode(); }

    ///<summary>Determines whether this `NavNode` is empty of any information.</summary>
    ///<remarks>A null <see cref="NavNode" /> is the default value of the struct and represents the absence of a reference to any node. This is distinct from a `NavNode` that once referenced a real node that has since been removed; in that case `IsNull` still returns `false`. Use <see cref="NavWorld.IsValid(NavNode)" /> to check whether a non-null node is currently active in the NavMesh.</remarks>
    ///<returns>`true` if the `NavNode` has been created empty and has never pointed to any node in the NavMesh, or `false` otherwise.</returns>
    ///<example><code lang="cs"><![CDATA[{code Modules/AI/Tests/UTFTests/Playmode/LowLevelQueries/LowLevel/CodeExamples/NavNodeIsNullExample.cs}]]></code></example>
    [MethodImpl(MethodImplOptionsEx.AggressiveInlining)]
    public readonly bool IsNull() { return m_PolyRef == 0; }
}
