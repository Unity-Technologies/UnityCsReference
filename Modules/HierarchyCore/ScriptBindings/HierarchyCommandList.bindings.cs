// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using UnityEngine.Bindings;
using UnityEngine.Scripting;

namespace Unity.Hierarchy
{
    /// <summary>
    /// Represents a list of commands that modify a hierarchy.
    /// </summary>
    [NativeHeader("Modules/HierarchyCore/Public/HierarchyCommandList.h")]
    [NativeHeader("Modules/HierarchyCore/HierarchyCommandListBindings.h")]
    [RequiredByNativeCode, StructLayout(LayoutKind.Sequential)]
    public sealed class HierarchyCommandList : IDisposable
    {
        internal static class BindingsMarshaller
        {
            public static IntPtr ConvertToUnmanaged(HierarchyCommandList cmdList) => cmdList.m_Ptr;
            public static HierarchyCommandList ConvertToManaged(IntPtr ptr) => new HierarchyCommandList(ptr);
        }

        IntPtr m_Ptr;
        readonly bool m_IsOwner;

        /// <summary>
        /// Determines if this object is valid and uses memory.
        /// </summary>
        public bool IsCreated => m_Ptr != IntPtr.Zero;

        /// <summary>
        /// The current size in bytes used by commands in the command list.
        /// </summary>
        public extern int Size { [NativeMethod("Size", IsThreadSafe = true)] get; }

        /// <summary>
        /// The capacity in bytes for storing commands in the command list.
        /// </summary>
        public extern int Capacity { [NativeMethod("Capacity", IsThreadSafe = true)] get; }

        /// <summary>
        /// Determines if the command list is empty.
        /// </summary>
        public extern bool IsEmpty { [NativeMethod("IsEmpty", IsThreadSafe = true)] get; }

        /// <summary>
        /// Determines if the command list is currently executing.
        /// </summary>
        public extern bool IsExecuting { [NativeMethod("IsExecuting", IsThreadSafe = true)] get; }

        /// <summary>
        /// Current read position in the command list.
        /// </summary>
        internal extern int ReadPosition { [VisibleToOtherModules, NativeMethod("ReadPosition", IsThreadSafe = true)] get; }

        internal extern int LastWritePosition { [VisibleToOtherModules, NativeMethod("LastWritePosition", IsThreadSafe = true)] get; }

        /// <summary>
        /// Constructs a new <see cref="HierarchyCommandList"/>.
        /// </summary>
        /// <param name="hierarchy">The hierarchy.</param>
        /// <param name="initialCapacity">The initial required capacity in bytes.</param>
        public HierarchyCommandList(Hierarchy hierarchy, int initialCapacity = 64 * 1024) : this(hierarchy, HierarchyNodeType.Null, initialCapacity)
        {
        }

        /// <summary>
        /// Constructs a new <see cref="HierarchyCommandList"/>.
        /// </summary>
        /// <param name="hierarchy">The hierarchy.</param>
        /// <param name="nodeType">The hierarchy node type.</param>
        /// <param name="initialCapacity">The initial required capacity in bytes.</param>
        internal HierarchyCommandList(Hierarchy hierarchy, HierarchyNodeType nodeType, int initialCapacity = 64 * 1024)
        {
            m_Ptr = Create(GCHandle.ToIntPtr(GCHandle.Alloc(this)), hierarchy, nodeType, initialCapacity);
            m_IsOwner = true;
        }

        /// <summary>
        /// Constructs a new <see cref="HierarchyCommandList"/> from a native pointer.
        /// </summary>
        /// <param name="nativePtr">The native pointer.</param>
        HierarchyCommandList(IntPtr nativePtr)
        {
            m_Ptr = nativePtr;
            m_IsOwner = false;
        }

#pragma warning disable UA5000 // The Avoid Finalizer Analyzer produces compile errors for any new finalizers. This pre-existing finalizer declaration has been suppressed, but should be rewritten if possible.
        ~HierarchyCommandList()
        {
            Dispose(false);
        }
#pragma warning restore UA5000

        /// <summary>
        /// Disposes the command list and releases its memory.
        /// </summary>
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        void Dispose(bool disposing)
        {
            if (m_Ptr != IntPtr.Zero)
            {
                if (m_IsOwner)
                    Destroy(m_Ptr);

                m_Ptr = IntPtr.Zero;
            }
        }

        /// <summary>
        /// Clears all commands from the command list.
        /// </summary>
        [NativeMethod(IsThreadSafe = true)]
        public extern void Clear();

        /// <summary>
        /// Reserves memory for nodes to use. Use this to avoid memory allocation hits when you add batches of nodes.
        /// </summary>
        /// <param name="count">The number of nodes to reserve memory for.</param>
        /// <returns><see langword="true"/> if the command was appended to the list, <see langword="false"/> otherwise.</returns>
        [NativeMethod(IsThreadSafe = true, ThrowsException = true)]
        public extern bool Reserve(int count);

        /// <summary>
        /// Adds a new node that has a specified parent node to the hierarchy.
        /// </summary>
        /// <param name="parent">The parent of the new node.</param>
        /// <param name="node">The new node if the command succeeds.</param>
        /// <returns><see langword="true"/> if the command was appended to the list, <see langword="false"/> otherwise.</returns>
        public bool Add(in HierarchyNode parent, out HierarchyNode node) => AddNode(in parent, out node);

        /// <summary>
        /// Adds multiple new nodes that have a specified parent node to the hierarchy.
        /// </summary>
        /// <param name="parent">The parent of the new nodes.</param>
        /// <param name="count">The number of nodes to create.</param>
        /// <param name="nodes">The new nodes if the command succeeds.</param>
        /// <returns><see langword="true"/> if the command was appended to the list, <see langword="false"/> otherwise.</returns>
        public bool Add(in HierarchyNode parent, int count, out HierarchyNode[] nodes)
        {
            if (count < 0)
                throw new ArgumentException($"{nameof(count)} must be positive, but was {count}");

            nodes = new HierarchyNode[count];
            return AddNodeSpan(in parent, nodes);
        }

        /// <summary>
        /// Adds multiple new nodes that have a specified parent node to the hierarchy.
        /// </summary>
        /// <param name="parent">The parent of the new nodes.</param>
        /// <param name="outNodes">The span of nodes filled with new nodes if the command succeeds.</param>
        /// <returns><see langword="true"/> if the command was appended to the list, <see langword="false"/> otherwise.</returns>
        public bool Add(in HierarchyNode parent, Span<HierarchyNode> outNodes) => AddNodeSpan(in parent, outNodes);

        /// <summary>
        /// Adds a new node that has no parent to the hierarchy.
        /// </summary>
        /// <remarks>
        /// The new node is detached: it is not reachable from <see cref="Hierarchy.Root"/> until it is attached with
        /// <see cref="SetParent(in HierarchyNode, in HierarchyNode)"/>. Nothing reclaims it: the caller must either attach
        /// it or delete it with <see cref="Remove"/>.
        /// </remarks>
        /// <param name="node">The new node if the command succeeds.</param>
        /// <returns><see langword="true"/> if the command was appended to the list, <see langword="false"/> otherwise.</returns>
        [VisibleToOtherModules]
        [FreeFunction("HierarchyCommandListBindings::AddDetachedNode", HasExplicitThis = true, IsThreadSafe = true, ThrowsException = true)]
        internal extern bool AddDetached(out HierarchyNode node);

        /// <summary>
        /// Removes a node from the hierarchy.
        /// </summary>
        /// <param name="node">The hierarchy node to remove.</param>
        /// <returns><see langword="true"/> if the command was appended to the list, <see langword="false"/> otherwise.</returns>
        [NativeMethod(IsThreadSafe = true, ThrowsException = true)]
        public extern bool Remove(in HierarchyNode node);

        /// <summary>
        /// Recursively removes all children of a node.
        /// </summary>
        /// <param name="node">The hierarchy node.</param>
        /// <returns><see langword="true"/> if the command was appended to the list, <see langword="false"/> otherwise.</returns>
        [NativeMethod(IsThreadSafe = true, ThrowsException = true)]
        public extern bool RemoveChildren(in HierarchyNode node);

        /// <summary>
        /// Sets the parent node of a hierarchy node.
        /// </summary>
        /// <param name="node">The hierarchy node to set a parent for.</param>
        /// <param name="parent">The hierarchy node to set as the parent node.</param>
        /// <returns><see langword="true"/> if the command was appended to the list, <see langword="false"/> otherwise.</returns>
        public bool SetParent(in HierarchyNode node, in HierarchyNode parent) => SetNodeParent(in node, in parent);

        /// <summary>
        /// Sets the parent node of a hierarchy node.
        /// </summary>
        /// <remarks>
        /// The index maximum value is the parent's child count, or child count minus one if moving within the same parent.
        /// </remarks>
        /// <param name="node">The hierarchy node.</param>
        /// <param name="parent">The hierarchy node to set as a parent.</param>
        /// <param name="index">The index at which to insert the node in the parent's children list.</param>
        /// <returns><see langword="true"/> if the command was appended to the list, <see langword="false"/> otherwise.</returns>
        public bool SetParent(in HierarchyNode node, in HierarchyNode parent, int index) => SetNodeParentAt(in node, in parent, index);

        /// <summary>
        /// Severs a hierarchy node from its parent, without removing it from the hierarchy.
        /// </summary>
        /// <remarks>
        /// A detached node keeps its own children but is no longer reachable from <see cref="Hierarchy.Root"/>. Nothing
        /// reclaims it: the caller must either re-attach it with
        /// <see cref="SetParent(in HierarchyNode, in HierarchyNode)"/> or delete it with <see cref="Remove"/>.
        /// </remarks>
        /// <param name="node">The hierarchy node to detach.</param>
        /// <returns><see langword="true"/> if the command was appended to the list, <see langword="false"/> otherwise.</returns>
        [NativeMethod(IsThreadSafe = true, ThrowsException = true)]
        public extern bool Detach(in HierarchyNode node);

        /// <summary>
        /// Severs every child of a hierarchy node from it, without removing them from the hierarchy.
        /// </summary>
        /// <remarks>
        /// Equivalent to calling <see cref="Detach"/> on each child, but the node's children are severed in a single
        /// operation. Each detached child keeps its own children and is no longer reachable from
        /// <see cref="Hierarchy.Root"/>. Nothing reclaims them: the caller must either re-attach them with
        /// <see cref="SetParent(in HierarchyNode, in HierarchyNode)"/> or delete them with <see cref="Remove"/>.
        /// </remarks>
        /// <param name="node">The hierarchy node whose children are detached.</param>
        /// <returns><see langword="true"/> if the command was appended to the list, <see langword="false"/> otherwise.</returns>
        [NativeMethod(IsThreadSafe = true, ThrowsException = true)]
        public extern bool DetachChildren(in HierarchyNode node);

        /// <summary>
        /// Sets the sorting index for a hierarchy node.
        /// </summary>
        /// <param name="node">The hierarchy node to set a sorting index for.</param>
        /// <param name="sortIndex">The sorting index.</param>
        /// <returns><see langword="true"/> if the command was appended to the list, <see langword="false"/> otherwise.</returns>
        [NativeMethod(IsThreadSafe = true, ThrowsException = true)]
        public extern bool SetSortIndex(in HierarchyNode node, int sortIndex);

        /// <summary>
        /// Sorts the child nodes of a hierarchy node by their sort index.
        /// </summary>
        /// <param name="node">The hierarchy node with child nodes to sort by their index.</param>
        /// <returns><see langword="true"/> if the command was appended to the list, <see langword="false"/> otherwise.</returns>
        [NativeMethod(IsThreadSafe = true, ThrowsException = true)]
        public extern bool SortChildren(in HierarchyNode node);

        /// <summary>
        /// Recursively sorts the child nodes of a hierarchy node by their sort index.
        /// </summary>
        /// <param name="node">The hierarchy node with child nodes to sort by their index.</param>
        /// <returns><see langword="true"/> if the command was appended to the list, <see langword="false"/> otherwise.</returns>
        [NativeMethod(IsThreadSafe = true, ThrowsException = true)]
        public extern bool SortChildrenRecursive(in HierarchyNode node);

        /// <summary>
        /// Marks a hierarchy node as requiring sorting of its children in the next sorting operation.
        /// </summary>
        /// <param name="node">The hierarchy node.</param>
        [NativeMethod(IsThreadSafe = true, ThrowsException = true)]
        public extern bool SetChildrenNeedsSorting(in HierarchyNode node);

        /// <summary>
        /// Sets a value for a property of a hierarchy node.
        /// </summary>
        /// <typeparam name="T">The property type.</typeparam>
        /// <param name="property">The property.</param>
        /// <param name="node">The hierarchy node.</param>
        /// <param name="value">The property value.</param>
        /// <returns><see langword="true"/> if the command was appended to the list, <see langword="false"/> otherwise.</returns>
        public bool SetProperty<T>(in HierarchyPropertyUnmanaged<T> property, in HierarchyNode node, T value) where T : unmanaged
        {
            unsafe
            {
                return SetNodePropertyRaw(in property.m_Property, in node, &value, sizeof(T));
            }
        }

        /// <summary>
        /// Sets a value for a property of a hierarchy node
        /// </summary>
        /// <param name="property">The property.</param>
        /// <param name="node">The hierarchy node.</param>
        /// <param name="value">The property value.</param>
        /// <returns><see langword="true"/> if the command was appended to the list, <see langword="false"/> otherwise.</returns>
        public bool SetProperty(in HierarchyPropertyString property, in HierarchyNode node, string value) => SetNodePropertyString(in property.m_Property, in node, value);

        /// <summary>
        /// Clears a property value for the specified hierarchy node.
        /// </summary>
        /// <typeparam name="T">The property type.</typeparam>
        /// <param name="property">The hierarchy property.</param>
        /// <param name="node">The hierarchy node.</param>
        /// <returns><see langword="true"/> if the command was appended to the list, <see langword="false"/> otherwise.</returns>
        public bool ClearProperty<T>(in HierarchyPropertyUnmanaged<T> property, in HierarchyNode node) where T : unmanaged => ClearNodeProperty(in property.m_Property, in node);

        /// <summary>
        /// Clears a property value for the specified hierarchy node.
        /// </summary>
        /// <param name="property">The hierarchy property.</param>
        /// <param name="node">The hierarchy node.</param>
        /// <returns><see langword="true"/> if the command was appended to the list, <see langword="false"/> otherwise.</returns>
        public bool ClearProperty(in HierarchyPropertyString property, in HierarchyNode node) => ClearNodeProperty(in property.m_Property, in node);

        /// <summary>
        /// Sets a name for a hierarchy node.
        /// </summary>
        /// <param name="node">The hierarchy node.</param>
        /// <param name="name">The name of the node.</param>
        /// <returns><see langword="true"/> if the command was appended to the list, <see langword="false"/> otherwise.</returns>
        [NativeMethod(IsThreadSafe = true, ThrowsException = true)]
        public extern bool SetName(in HierarchyNode node, string name);

        /// <summary>
        /// Requests an update of the hierarchy and a refresh of all its views, even if no changes are pending.
        /// </summary>
        /// <remarks>
        /// This doesn't append a command to the list, so it leaves <see cref="IsEmpty"/> unchanged.
        /// Use <see cref="Hierarchy.UpdateNeeded"/> to determine whether an update is pending.
        /// </remarks>
        /// <returns><see langword="true"/> if the update was requested, <see langword="false"/> otherwise.</returns>
        [NativeMethod(IsThreadSafe = true, ThrowsException = true)]
        public extern bool SetDirty();

        /// <summary>
        /// Executes all the commands in the hierarchy command list.
        /// </summary>
        [NativeMethod(IsThreadSafe = true, ThrowsException = true)]
        public extern void Execute();

        /// <summary>
        /// Executes one command from the hierarchy command list.
        /// </summary>
        /// <returns><see langword="true"/> if the command was appended to the list, <see langword="false"/> otherwise.</returns>
        [NativeMethod(IsThreadSafe = true, ThrowsException = true)]
        public extern bool ExecuteIncremental();

        /// <summary>
        /// Executes commands from the hierarchy command list until a time limit is reached.
        /// </summary>
        /// <param name="milliseconds">The time limit in milliseconds.</param>
        /// <returns><see langword="true"/> if additional invocations are needed to complete the execution, <see langword="false"/> otherwise.</returns>
        [NativeMethod(IsThreadSafe = true, ThrowsException = true)]
        public extern bool ExecuteIncrementalTimed(double milliseconds);

        [VisibleToOtherModules]
        [FreeFunction("HierarchyCommandListBindings::ScanAddedNodes", HasExplicitThis = true, IsThreadSafe = true)]
        internal extern HierarchyNode[] ScanAddedNodes(int startOffset, int endOffset);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static HierarchyCommandList FromIntPtr(IntPtr handlePtr) => handlePtr != IntPtr.Zero ? (HierarchyCommandList)GCHandle.FromIntPtr(handlePtr).Target : null;

        [FreeFunction("HierarchyCommandListBindings::Create", IsThreadSafe = true)]
        static extern IntPtr Create(IntPtr handlePtr, Hierarchy hierarchy, HierarchyNodeType nodeType, int initialCapacity);

        [FreeFunction("HierarchyCommandListBindings::Destroy", IsThreadSafe = true)]
        static extern void Destroy(IntPtr nativePtr);

        [FreeFunction("HierarchyCommandListBindings::AddNode", HasExplicitThis = true, IsThreadSafe = true, ThrowsException = true)]
        extern bool AddNode(in HierarchyNode parent, out HierarchyNode node);

        [FreeFunction("HierarchyCommandListBindings::AddNodeSpan", HasExplicitThis = true, IsThreadSafe = true, ThrowsException = true)]
        extern bool AddNodeSpan(in HierarchyNode parent, Span<HierarchyNode> outNodes);

        [FreeFunction("HierarchyCommandListBindings::SetNodeParent", HasExplicitThis = true, IsThreadSafe = true, ThrowsException = true)]
        extern bool SetNodeParent(in HierarchyNode node, in HierarchyNode parent);

        [FreeFunction("HierarchyCommandListBindings::SetNodeParentAt", HasExplicitThis = true, IsThreadSafe = true, ThrowsException = true)]
        extern bool SetNodeParentAt(in HierarchyNode node, in HierarchyNode parent, int index);

        [FreeFunction("HierarchyCommandListBindings::SetNodePropertyRaw", HasExplicitThis = true, IsThreadSafe = true, ThrowsException = true)]
        extern unsafe bool SetNodePropertyRaw(in HierarchyPropertyId property, in HierarchyNode node, void* ptr, int size);

        [FreeFunction("HierarchyCommandListBindings::SetNodePropertyString", HasExplicitThis = true, IsThreadSafe = true, ThrowsException = true)]
        extern bool SetNodePropertyString(in HierarchyPropertyId property, in HierarchyNode node, string value);

        [FreeFunction("HierarchyCommandListBindings::ClearNodeProperty", HasExplicitThis = true, IsThreadSafe = true, ThrowsException = true)]
        extern bool ClearNodeProperty(in HierarchyPropertyId property, in HierarchyNode node);

        #region Called from native
        [RequiredByNativeCode]
        static IntPtr CreateCommandList(IntPtr nativePtr) => GCHandle.ToIntPtr(GCHandle.Alloc(new HierarchyCommandList(nativePtr)));
        #endregion
    }
}
