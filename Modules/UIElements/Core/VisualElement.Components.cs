// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine.Bindings;
using UnityEngine.UIElements.Unmanaged;

namespace UnityEngine.UIElements
{
    public partial class VisualElement
    {
        // The types live in a shared record; m_ComponentSlots holds this element's state, positionally parallel.
        ComponentTypeSet m_ComponentTypeSet = ComponentTypeSet.Empty;
        ComponentSlot[] m_ComponentSlots;

        // Introspection only (tests, debugger); the record's array is exact-sized.
        internal ReadOnlySpan<RuntimeTypeHandle> componentTypeHandles
            => new ReadOnlySpan<RuntimeTypeHandle>(m_ComponentTypeSet.types);

        // Introspection only (tests, diagnostics): the shared record holding this element's component types.
        internal ComponentTypeSet componentTypeSet => m_ComponentTypeSet;

        // Per-frame dirty record over the component slots: bit i marks slot i changed, bit 31 is the
        // overflow sentinel ("some slot >= 31 changed"). Set by MarkComponentDirty, drained once per
        // frame by VisualTreeComponentUpdater so a component's [OnComponentChanged] handler runs at most
        // once even after a burst of writes. 31 precise slots is well past the typical 1-5 components.
        const uint k_ComponentOverflowBit = 1u << 31;
        uint m_DirtyComponentMask;

        const string k_ReleaseHookMutationExceptionMessage =
            "A [ReleaseComponentResources] method can't add or remove components. It receives only the component being released, runs at a deferred point that can fall in the middle of an unrelated AddComponent, and also runs during code unload. Release the resources the component owns and nothing else.";

        // The guards and messages below are shared by the generic component methods. IL2CPP emits a
        // separate native copy of every generic body per component struct, so anything that needs only
        // the type handle is kept out of them.

        void ThrowIfComponentMutationForbidden()
        {
            if ((m_Flags & VisualElementFlags.Released) != 0)
                throw new InvalidOperationException(k_ElementReleaseExceptionMessage);

            ThrowIfRunningReleaseHook();
        }

        static void ThrowIfRunningReleaseHook()
        {
            if (ComponentManager.SharedManager.IsRunningReleaseHook)
                throw new InvalidOperationException(k_ReleaseHookMutationExceptionMessage);
        }

        void ThrowIfComponentAttached(RuntimeTypeHandle typeHandle)
        {
            if (FindComponentIndex(typeHandle) >= 0)
                throw new InvalidOperationException(
                    $"VisualElement already has a component of type '{Type.GetTypeFromHandle(typeHandle).Name}'. Only one component of a given type is allowed per element.");
        }

        void ThrowIfAddedDuringRequirementResolution(RuntimeTypeHandle typeHandle)
        {
            if (FindComponentIndex(typeHandle) >= 0)
                throw new InvalidOperationException(
                    $"Component '{Type.GetTypeFromHandle(typeHandle).Name}' was added to this VisualElement while it was being added: an [OnComponentAdded] method of one of its required components ([RequiresComponentOfType]) added it. The element keeps the component attached by that method.");
        }

        static void ThrowComponentNotAttached(RuntimeTypeHandle typeHandle)
        {
            throw new InvalidOperationException(
                $"VisualElement does not have a component of type '{Type.GetTypeFromHandle(typeHandle).Name}'.");
        }

        static void ThrowComponentStoreTornDown(RuntimeTypeHandle typeHandle)
        {
            throw new InvalidOperationException(
                $"The UI Toolkit component store for '{Type.GetTypeFromHandle(typeHandle).Name}' has been torn down (code/domain unload). Components cannot be added until it is reinitialized.");
        }

        int GetAttachedComponentIndex(RuntimeTypeHandle typeHandle)
        {
            if ((m_Flags & VisualElementFlags.Released) != 0)
                throw new InvalidOperationException(k_ElementReleaseExceptionMessage);

            var index = FindComponentIndex(typeHandle);
            if (index < 0)
                ThrowComponentNotAttached(typeHandle);

            return index;
        }

        /// <summary>
        /// Marks the element's resolved styles dirty so the next update re-resolves them, re-reading
        /// USS custom property values. The style counterpart of <see cref="MarkDirtyRepaint"/>.
        /// </summary>
        public void MarkDirtyStyles()
        {
            componentStyleSyncPending = true;
            IncrementVersion(VersionChangeType.StyleSheet);
        }

        internal bool hasComponentStyleSync => GetFlag(VisualElementFlags.HasComponentStyleSync);

        internal bool componentStyleSyncPending
        {
            get => GetFlag(VisualElementFlags.ComponentStyleSyncPending);
            set => SetFlag(VisualElementFlags.ComponentStyleSyncPending, value);
        }

        [VisibleToOtherModules("UnityEngine.UIElementsControlsModule")]
        internal void RegisterComponentStyleSync(RuntimeTypeHandle typeHandle, Action<VisualElement> sync)
        {
            var index = FindComponentIndex(typeHandle);
            if (index < 0)
                return;

            m_ComponentTypeSet.records[index].styleSync = sync;
            SetFlag(VisualElementFlags.HasComponentStyleSync, true);
        }

        [VisibleToOtherModules("UnityEngine.UIElementsControlsModule")]
        internal void UnregisterComponentStyleSync(RuntimeTypeHandle typeHandle)
        {
            var types = m_ComponentTypeSet.types;
            var records = m_ComponentTypeSet.records;
            var stillSynced = false;
            for (var i = 0; i < types.Length; i++)
            {
                if (!types[i].Equals(typeHandle) && records[i].styleSync != null)
                {
                    stillSynced = true;
                    break;
                }
            }

            SetFlag(VisualElementFlags.HasComponentStyleSync, stillSynced);
        }

        internal void InvokeComponentStyleSyncs()
        {
            var set = m_ComponentTypeSet;
            var types = set.types;
            for (var i = 0; i < types.Length; i++)
            {
                if (!ReferenceEquals(set, m_ComponentTypeSet) && FindComponentIndex(types[i]) < 0)   // a sync removed this component
                    continue;

                var sync = set.records[i].styleSync;
                if (sync == null)
                    continue;

                try
                {
                    sync(this);
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                }
            }
        }

        /// <summary>
        /// Notifies the data binding system that a field of an attached component changed, so a binding
        /// targeting that field (for example <c>${component:Tooltip}.text</c>) can publish the new value.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Call this method after you write component data directly, for example through
        /// <c>ref GetComponent&lt;T&gt;()</c>. A direct write changes data in place but doesn't update bindings
        /// on its own. The <c>UITKSG029</c> analyzer reports a missing call.
        /// </para>
        /// <para>
        /// This method publishes to bindings only. It doesn't run the component's
        /// <c>[OnComponentChanged]</c> handler. To run the handler, call <see cref="MarkComponentDirty{T}"/>.
        /// To do both, use the field's generated <c>SetXxx</c> setter when it's available. For a comparison
        /// of the ways to write component data, refer to <see cref="VisualElementComponentAttribute"/>.
        /// </para>
        /// </remarks>
        public void NotifyComponentChanged(in BindingId property)
        {
            NotifyPropertyChanged(property);
            NotifyComponentSelectorAliases(property);
        }

        // A binding matches a change by exact id, but one field can be bound as "${component:Name}.f" or
        // "${component:Ns.Name}.f"; publish every spelling that resolves to the same attached component.
        void NotifyComponentSelectorAliases(in BindingId property)
        {
            var types = m_ComponentTypeSet.types;
            if (types.Length == 0 || !ComponentBindingSelector.TrySplit(property, out var identity, out var fieldPath))
                return;

            // An ambiguous id can't tell which component changed; forwarding it would push unchanged siblings
            // through their ToSource bindings.
            if (ResolveComponentIndexByIdentity(identity, out var index) != ComponentIdentityResolution.Resolved)
                return;

            var type = Type.GetTypeFromHandle(types[index]);
            if (!string.Equals(identity, type.FullName, StringComparison.Ordinal))
                NotifyPropertyChanged(ComponentBindingSelector.Format(type, true, fieldPath));
            if (!string.Equals(identity, type.Name, StringComparison.Ordinal) && !IsShortComponentNameAmbiguous(type.Name))
                NotifyPropertyChanged(ComponentBindingSelector.Format(type, false, fieldPath));
        }

        bool IsShortComponentNameAmbiguous(string shortName)
        {
            var types = m_ComponentTypeSet.types;
            var count = 0;
            for (var i = 0; i < types.Length; i++)
            {
                if (string.Equals(Type.GetTypeFromHandle(types[i]).Name, shortName, StringComparison.Ordinal) && ++count > 1)
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Marks the attached component of type <typeparamref name="T"/> as changed, so that its
        /// <c>[OnComponentChanged]</c> handler runs once during the next update.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Call this method after you change component data directly, for example by writing through
        /// <c>ref GetComponent&lt;T&gt;()</c>. Unity doesn't detect direct writes, so without this call
        /// the handler doesn't run. You don't need to call this method when you use the generated
        /// <c>SetXxx</c> setters or a data binding; both call it for you. If no component of type
        /// <typeparamref name="T"/> is attached to this element, this method does nothing.
        /// </para>
        /// <para>
        /// This method only schedules the handler. It doesn't publish the change to bindings. To publish the
        /// change, call <see cref="NotifyComponentChanged"/>. To do both, use the field's generated
        /// <c>SetXxx</c> setter when it's available. For a comparison of the ways to write component data,
        /// refer to <see cref="VisualElementComponentAttribute"/>.
        /// </para>
        /// </remarks>
        /// <typeparam name="T">A component struct declared with <see cref="VisualElementComponentAttribute"/>.</typeparam>
        public void MarkComponentDirty<T>() where T : struct, IVisualElementComponent
        {
            MarkComponentDirty(typeof(T).TypeHandle);
        }

        internal void MarkComponentDirty(RuntimeTypeHandle typeHandle)
        {
            var i = FindComponentIndex(typeHandle);
            if (i < 0)
                return;

            // Bump the version only the first time this slot is flagged this frame. On a panel, a set bit
            // means the element is already enqueued for the next Component flush (the mask is cleared only
            // at flush), so further bumps in the same frame would fan out through every updater for nothing
            // — a write burst should cost one bump total. Off-panel the bump is a no-op and the bit alone
            // can't enqueue the element, so the dirty mask is re-armed on attach instead (see
            // ReArmDirtyComponentsOnAttach); that is also what makes this guard safe off-panel.
            var bit = i < 31 ? 1u << i : k_ComponentOverflowBit;
            if ((m_DirtyComponentMask & bit) == 0)
            {
                m_DirtyComponentMask |= bit;
                IncrementVersion(VersionChangeType.Component);
            }
        }

        // Runs the [OnComponentChanged] handler of each component flagged dirty this frame, then clears
        // the mask. Called once per frame by VisualTreeComponentUpdater. The mask is captured and cleared
        // up front, so a handler that changes another field just re-flags for the next frame (the
        // "at most once per frame" guarantee). Only dirty slots are touched, never the whole component set.
        internal void FlushComponentChanges()
        {
            var mask = m_DirtyComponentMask;
            m_DirtyComponentMask = 0;
            if (mask == 0)
                return;

            // A handler may add or remove components mid-flush, shifting entries inside these very
            // arrays; InvokeComponentChangedAt resolves each dirty bit against this snapshot.
            var set = m_ComponentTypeSet;
            var slots = m_ComponentSlots;
            var count = set.Count;

            // Precise slots 0-30: invoke only the ones whose bit is set.
            var precise = count < 31 ? count : 31;
            for (var i = 0; i < precise; i++)
            {
                if ((mask & (1u << i)) != 0)
                    InvokeComponentChangedAt(set, slots, i);
            }

            // Overflow tail (>= 31 components, rare): the sentinel can't say which, so notify the tail.
            if ((mask & k_ComponentOverflowBit) != 0)
            {
                for (var i = 31; i < count; i++)
                    InvokeComponentChangedAt(set, slots, i);
            }
        }

        // Dispatches for the component at `index` in the flush snapshot. When the live fields differ,
        // positions have shifted: dispatch only if the captured type is still attached; removed ones skip.
        void InvokeComponentChangedAt(ComponentTypeSet capturedSet, ComponentSlot[] capturedSlots, int index)
        {
            var onChanged = capturedSet.records[index].onChanged;
            if (onChanged == null)
                return;

            if (ReferenceEquals(capturedSet, m_ComponentTypeSet) && ReferenceEquals(capturedSlots, m_ComponentSlots))
            {
                InvokeComponentChangedHandler(onChanged);
                return;
            }

            if (FindComponentIndex(capturedSet.types[index]) >= 0)
                InvokeComponentChangedHandler(onChanged);
        }

        // A throwing handler is reported and the flush moves on to the next dirty slot; the mask was
        // cleared up front, so the failing handler is not retried unless a new change flags it again.
        void InvokeComponentChangedHandler(Action<VisualElement> onChanged)
        {
            if (onChanged == null)
                return;

            try
            {
                onChanged(this);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        // Called when the element (re)attaches to a panel. A change made while detached only set the dirty
        // bit: IncrementVersion was a no-op with no panel, so the element was never enqueued, and the set
        // bit would otherwise block re-arming (the guard in MarkComponentDirty bumps only on a clean bit).
        // Re-enqueue here so an off-panel change's [OnComponentChanged] handler runs once in the panel.
        internal void ReArmDirtyComponentsOnAttach()
        {
            if (m_DirtyComponentMask != 0)
                IncrementVersion(VersionChangeType.Component);
        }

        /// <summary>
        /// Attaches a component of type <typeparamref name="T"/> to this element.
        /// </summary>
        /// <param name="value">Initial component value.</param>
        /// <typeparam name="T">A component struct declared with <see cref="VisualElementComponentAttribute"/>.</typeparam>
        /// <exception cref="InvalidOperationException">
        /// Thrown if a component of the same type is already attached (an element holds at most one
        /// component of each type), if this element's resources have been released, or if called from a
        /// <see cref="ReleaseComponentResourcesAttribute">[ReleaseComponentResources]</see> method. In the
        /// Editor, also thrown if the <see cref="OnComponentAddedAttribute">[OnComponentAdded]</see> method
        /// of a component that <typeparamref name="T"/> requires adds <typeparamref name="T"/> while it is
        /// being added.
        /// </exception>
        public void AddComponent<T>(in T value) where T : struct, IVisualElementComponent
        {
            ThrowIfComponentMutationForbidden();

            value.__ValidateOwnerType(this);

            var typeHandle = typeof(T).TypeHandle;
            ThrowIfComponentAttached(typeHandle);

            AttachComponent(typeHandle, in value, out _);
        }

        /// <summary>
        /// Returns a reference to the component of type <typeparamref name="T"/> attached to this
        /// element. If the component is not attached yet, it is added first.
        /// </summary>
        /// <remarks>
        /// When the component is already attached, this method behaves exactly like
        /// <see cref="GetComponent{T}"/> and the component data is not changed. When it is not attached,
        /// a new component is created and added the same way as <see cref="AddComponent{T}"/>. The new
        /// component is created with the type's <see cref="UxmlCreateInstanceMethodAttribute"/> method
        /// when the type has one, otherwise with default values.
        /// </remarks>
        /// <typeparam name="T">A struct decorated with <see cref="VisualElementComponentAttribute"/>.</typeparam>
        /// <returns>
        /// A reference to the live component data. The reference is temporary, so don't store it in a field.
        /// For details, refer to <see cref="GetComponent{T}"/>.
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// Thrown if this element's resources have been released, or if called from a
        /// <see cref="ReleaseComponentResourcesAttribute">[ReleaseComponentResources]</see> method. In the
        /// Editor, also thrown if the <see cref="OnComponentAddedAttribute">[OnComponentAdded]</see> method
        /// of a component that <typeparamref name="T"/> requires adds <typeparamref name="T"/> while it is
        /// being added.
        /// </exception>
        public ref T GetOrAddComponent<T>() where T : struct, IVisualElementComponent
        {
            ThrowIfComponentMutationForbidden();

            var typeHandle = typeof(T).TypeHandle;
            var index = FindComponentIndex(typeHandle);
            if (index >= 0)
                return ref GetComponentRefAt<T>(index);

            var factory = ComponentManager<T>.CreateInstanceFactory;
            var value = factory != null ? factory() : default;
            value.__ValidateOwnerType(this);

            if (!AttachComponent(typeHandle, in value, out var insertIndex))
                return ref GetComponentRefAt<T>(insertIndex);

            return ref GetComponent<T>();
        }

        // Shared by AddComponent and GetOrAddComponent: stores the component and runs the add side
        // effects. Callers have already validated the owner type and rejected duplicates. Returns
        // whether the component set changed after the insert (callback registration or an
        // [OnComponentAdded] method can add or remove components); insertIndex is only reliable when false.
        unsafe bool AttachComponent<T>(RuntimeTypeHandle typeHandle, in T value, out int insertIndex) where T : struct, IVisualElementComponent
        {
            // Add the [RequiresComponentOfType] components first. This can grow the component arrays,
            // so nothing must be cached across this call.
            value.__ResolveComponentRequirements(this);
            ThrowIfAddedDuringRequirementResolution(typeHandle);

            var record = ComponentManager<T>.Record;

            if (!record.isValid)   // shut down between the code unload and the statics cleanup
                ThrowComponentStoreTornDown(typeHandle);

            var slot = new ComponentSlot();

            // Free one pending slot per slot allocated — the backstop that keeps Collect()'s per-call cap
            // from letting the queue grow under churn.
            ComponentManager.SharedManager.TryRecycleSingleFree();

            if (ComponentManager<T>.IsUnmanaged)
            {
                slot.handle = record.store.Allocate();
                var local = value;
                UnsafeUtility.CopyStructureToPtr(ref local, record.store.GetComponentDataPtr(slot.handle.Index, 0));
            }
            else
            {
                slot.managedBox = ComponentManager<T>.RentBox(in value);
            }

            record.liveCount++;

            insertIndex = InsertComponentSlot(typeHandle, record, slot);
            var typeSetAfterInsert = m_ComponentTypeSet;

            value.__RegisterComponentCallbacks(this);

            // [OnComponentAdded] runs last, so it sees the component stored and its callbacks
            // registered. A required component's own method already ran while it was added above.
            value.__InvokeComponentAdded(this);

            // The data is in place, so flag the component once: the first [OnComponentChanged] is the
            // configuration-ready point. The UXML path flags again after the authored values land.
            MarkComponentDirty(typeHandle);

            return !ReferenceEquals(m_ComponentTypeSet, typeSetAfterInsert);
        }

        /// <summary>
        /// Returns a reference to the attached component of type <typeparamref name="T"/>.
        /// </summary>
        /// <remarks>
        /// The reference points at the component's live storage. When you assign to its fields, the element
        /// updates directly, and you don't need to write the value back.
        ///
        /// The reference is temporary. It stays valid until one of the following happens:
        ///
        /// - A component is added to or removed from this element, including by a hook or by code you call.
        /// - The element's resources are released.
        /// - Unity unloads your code, for example during a code reload.
        ///
        /// Don't store the reference in a field, because it can become invalid at any of those points. To
        /// keep access to a component, store the element instead, and call <see cref="GetComponent{T}"/>
        /// each time you need the data. <see cref="GetOrAddComponent{T}"/> and
        /// <see cref="GetComponentRefOrNullRef{T}"/> return references that follow the same rules.
        /// </remarks>
        /// <typeparam name="T">A component struct declared with <see cref="VisualElementComponentAttribute"/>.</typeparam>
        /// <returns>A reference to the live component data.</returns>
        /// <exception cref="InvalidOperationException">
        /// Thrown if no such component is attached, or if this element's resources have been released.
        /// </exception>
        public ref T GetComponent<T>() where T : struct, IVisualElementComponent
        {
            return ref GetComponentRefAt<T>(GetAttachedComponentIndex(typeof(T).TypeHandle));
        }

        // No existence/bounds check: callers must resolve the index via FindComponentIndex first.
        unsafe ref T GetComponentRefAt<T>(int index) where T : struct, IVisualElementComponent
        {
            ref var slot = ref m_ComponentSlots[index];
            if (ComponentManager<T>.IsUnmanaged)
                return ref UnsafeUtility.AsRef<T>(m_ComponentTypeSet.records[index].store.GetComponentDataPtr(slot.handle.Index, 0));

            return ref ((StrongBox<T>)slot.managedBox).Value;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static ref T NullComponentRef<T>() where T : struct, IVisualElementComponent
            => ref UnsafeUtilityInternal.NullRef<T>();

        /// <summary>
        /// Returns a reference to the component of type <typeparamref name="T"/> attached to this
        /// element, or a null reference when the component is not attached. This method never adds
        /// a component.
        /// </summary>
        /// <remarks>
        /// Always check the returned reference with
        /// <c>System.Runtime.CompilerServices.Unsafe.IsNullRef</c> before using it. Reading or
        /// writing through a null reference throws <see cref="NullReferenceException"/>.
        /// When the component is attached, this method behaves exactly like
        /// <see cref="GetComponent{T}"/>.
        /// </remarks>
        /// <typeparam name="T">A struct decorated with <see cref="VisualElementComponentAttribute"/>.</typeparam>
        /// <returns>
        /// A reference to the live component data, or a null reference when the component is not
        /// attached or this element's resources have been released. A valid reference is temporary, so
        /// don't store it in a field. For details, refer to <see cref="GetComponent{T}"/>.
        /// </returns>
        public ref T GetComponentRefOrNullRef<T>() where T : struct, IVisualElementComponent
        {
            var index = FindLiveComponentIndex(typeof(T).TypeHandle);
            if (index < 0)
                return ref UnsafeUtilityInternal.NullRef<T>();

            return ref GetComponentRefAt<T>(index);
        }

        /// <summary>
        /// Checks whether a component of type <typeparamref name="T"/> is attached to this element.
        /// </summary>
        /// <typeparam name="T">A component struct declared with <see cref="VisualElementComponentAttribute"/>.</typeparam>
        /// <returns><see langword="true"/> if the component is attached; otherwise <see langword="false"/>.</returns>
        public bool HasComponent<T>() where T : struct, IVisualElementComponent
        {
            return FindLiveComponentIndex(typeof(T).TypeHandle) >= 0;
        }

        /// <summary>
        /// Removes the attached component of type <typeparamref name="T"/>.
        /// </summary>
        /// <typeparam name="T">A component struct declared with <see cref="VisualElementComponentAttribute"/>.</typeparam>
        /// <exception cref="InvalidOperationException">
        /// Thrown if no such component is attached, or if this element's resources have been released.
        /// </exception>
        public void RemoveComponent<T>() where T : struct, IVisualElementComponent
        {
            if (!TryRemoveComponent<T>())
                ThrowComponentNotAttached(typeof(T).TypeHandle);
        }

        /// <summary>
        /// Removes the attached component of type <typeparamref name="T"/>, if one is attached.
        /// </summary>
        /// <typeparam name="T">A component struct declared with <see cref="VisualElementComponentAttribute"/>.</typeparam>
        /// <returns><see langword="true"/> if a component was removed; <see langword="false"/> if none was attached.</returns>
        /// <exception cref="InvalidOperationException">
        /// Thrown if this element's resources have been released, or if called from a
        /// <see cref="ReleaseComponentResourcesAttribute">[ReleaseComponentResources]</see> method.
        /// </exception>
        public bool TryRemoveComponent<T>() where T : struct, IVisualElementComponent
        {
            ThrowIfComponentMutationForbidden();

            var typeHandle = typeof(T).TypeHandle;
            var index = FindComponentIndex(typeHandle);
            if (index < 0)
                return false;

            // The editor warns when another attached component still requires this one; player
            // builds do no check.
            WarnIfComponentStillRequired(typeHandle, index);

            // [OnComponentRemoved] runs first, while the data is live and the [RegisterCallback]
            // handlers are still registered, so it can read its own state and clean up the owner.
            if (default(T).__InvokeComponentRemoved(this))
            {
                // The method may have added or removed components, so resolve the slot again.
                index = FindComponentIndex(typeHandle);
                if (index < 0)
                    return true;
            }

            // The hook forwards to shared per-type registrations and ignores instance state, so default(T) is a valid receiver.
            default(T).__UnregisterComponentCallbacks(this);

            FreeComponentSlot(index);
            RemoveComponentSlotAt(index);
            return true;
        }

        // Logs a warning when another attached component declares the removed component as required
        // with [RequiresComponentOfType]. Editor only; compiled out of player builds.
        void WarnIfComponentStillRequired(RuntimeTypeHandle removedType, int removedIndex)
        {
            var types = m_ComponentTypeSet.types;
            for (var i = 0; i < types.Length; i++)
            {
                if (i == removedIndex)
                    continue;

                var required = ComponentRequirementRegistry.GetRequiredTypes(types[i]);
                if (required == null)
                    continue;

                for (var r = 0; r < required.Length; r++)
                {
                    if (required[r].Equals(removedType))
                    {
                        Debug.LogWarning(
                            $"[UI Toolkit] Removing component '{Type.GetTypeFromHandle(removedType).Name}' from this element, but the attached component '{Type.GetTypeFromHandle(types[i]).Name}' declares it required with [RequiresComponentOfType]. The dependent component may no longer work.");
                        break;
                    }
                }
            }
        }

        // Frees every component's storage as part of element teardown. Called from both
        // ~VisualElement (GC finalizer thread) and ReleaseResourcesNoChecks (main thread), so it
        // must stay safe to run off the main thread: it only enqueues on the manager's concurrent
        // free-queue and drops the slot arrays.
        internal void ReleaseComponentStorage(bool fromFinalizer = false)
        {
            // The only place these clear: nothing removes a private component individually.
            m_Flags &= ~VisualElementFlags.PrivateComponentMask;
            m_Flags &= ~VisualElementFlags.HasComponentStyleSync;

            var slots = m_ComponentSlots;
            if (slots == null)
                return;

            if (ComponentManager.TryGetSharedManager(out var manager))
            {
                var records = m_ComponentTypeSet.records;
                for (var i = 0; i < records.Length; i++)
                {
                    ref var slot = ref slots[i];
                    if (slot.managedBox != null)
                        manager.EnqueueFree(records[i], slot.managedBox);
                    else
                        manager.EnqueueFree(records[i], slot.handle);
                }
            }

            // ReleaseRef is main-thread only; the finalizer thread must enqueue.
            if (fromFinalizer)
                ComponentTypeSet.EnqueueRelease(m_ComponentTypeSet);
            else
                m_ComponentTypeSet.ReleaseRef();

            m_ComponentTypeSet = ComponentTypeSet.Empty;
            m_ComponentSlots = null;
            m_DirtyComponentMask = 0;
        }

        internal ComponentBindingDispatcher GetComponentBindingDispatcher(RuntimeTypeHandle typeHandle)
        {
            var index = FindComponentIndex(typeHandle);
            return index >= 0 ? m_ComponentTypeSet.records[index].bindingDispatcher : null;
        }

        // The non-throwing reads answer "absent" on a released element. ReleaseResourcesNoChecks sets the
        // flag before it detaches, so between the two the slots are already promised back to the store.
        int FindLiveComponentIndex(RuntimeTypeHandle typeHandle)
        {
            if ((m_Flags & VisualElementFlags.Released) != 0)
                return -1;

            return FindComponentIndex(typeHandle);
        }

        int FindComponentIndex(RuntimeTypeHandle typeHandle)
        {
            var types = m_ComponentTypeSet.types;
            for (var i = 0; i < types.Length; i++)
            {
                if (types[i].Equals(typeHandle))
                    return i;
            }

            return -1;
        }

        // The outcome of matching a "${component:<identity>}.field" selector against the element's own
        // attached components, which are the resolution scope shared by the runtime and the editor.
        [VisibleToOtherModules("UnityEditor.UIToolkitAuthoringModule")]
        internal enum ComponentIdentityResolution
        {
            NotFound,
            Resolved,
            Ambiguous,
        }

        // Resolves a binding selector identity against the attached components. A namespace-qualified name
        // outranks a short one, so adding a clashing component elsewhere can't steal a qualified selector.
        internal ComponentIdentityResolution ResolveComponentIndexByIdentity(string identity, out int index)
        {
            index = -1;

            var types = m_ComponentTypeSet.types;
            var bestRank = 0;
            var matchCount = 0;
            for (var i = 0; i < types.Length; i++)
            {
                var rank = ComponentBindingSelector.MatchRank(Type.GetTypeFromHandle(types[i]), identity);
                if (rank == 0 || rank < bestRank)
                    continue;

                if (rank > bestRank)
                {
                    bestRank = rank;
                    matchCount = 1;
                    index = i;
                    continue;
                }

                matchCount++;
            }

            if (matchCount == 0)
                return ComponentIdentityResolution.NotFound;

            if (matchCount > 1)
            {
                index = -1;
                return ComponentIdentityResolution.Ambiguous;
            }

            return ComponentIdentityResolution.Resolved;
        }

        // Runtime entry point for "${component:<identity>}.field" bindings. An ambiguous identity reports
        // unresolved and warns once rather than silently picking one of the clashing components.
        internal bool TryResolveComponentHandleByIdentity(string identity, out RuntimeTypeHandle handle)
        {
            handle = default;

            var resolution = ResolveComponentIndexByIdentity(identity, out var index);
            if (resolution == ComponentIdentityResolution.Ambiguous)
                ComponentBindingSelector.WarnAmbiguous(identity);

            if (resolution != ComponentIdentityResolution.Resolved)
                return false;

            handle = m_ComponentTypeSet.types[index];
            return true;
        }

        // Editor entry point: the same owner-aware resolution, answering with the component type so the
        // authoring code can look up its serialized-data description.
        [VisibleToOtherModules("UnityEditor.UIToolkitAuthoringModule")]
        internal ComponentIdentityResolution ResolveComponentTypeByIdentity(string identity, out Type type)
        {
            var resolution = ResolveComponentIndexByIdentity(identity, out var index);
            type = resolution == ComponentIdentityResolution.Resolved
                ? Type.GetTypeFromHandle(m_ComponentTypeSet.types[index])
                : null;
            return resolution;
        }

        // Debugger support: non-generic entry points for the editor UI Toolkit Debugger, which introspects a
        // live element's components without knowing their types (the public API is all generic). Cold paths,
        // so they box a copy rather than expose the unsafe storage; route edits back through SetComponentForDebug.

        internal int componentCountForDebug => m_ComponentTypeSet.Count;

        internal IEnumerable<(Type type, object value)> EnumerateComponentsForDebug()
        {
            var types = m_ComponentTypeSet.types;
            for (var i = 0; i < types.Length; i++)
            {
                // Cold path: re-resolve per yield so a removal between MoveNexts skips, never faults.
                var index = FindComponentIndex(types[i]);
                if (index < 0)
                    continue;

                yield return (Type.GetTypeFromHandle(types[i]), BoxComponentForDebug(index));
            }
        }

        internal IEnumerable<Type> EnumerateComponentTypesForDebug()
        {
            var types = m_ComponentTypeSet.types;
            for (var i = 0; i < types.Length; i++)
                yield return Type.GetTypeFromHandle(types[i]);
        }

        unsafe object BoxComponentForDebug(int index)
        {
            ref var slot = ref m_ComponentSlots[index];
            if (slot.managedBox != null)
                return ((IStrongBox)slot.managedBox).Value;

            // Copy the live bytes with the store's own stride (UnsafeUtility.SizeOf), not Marshal, so the read
            // can't diverge from how the value was written. Unmanaged-only here (no references), so pin + raw copy is valid.
            var type = Type.GetTypeFromHandle(m_ComponentTypeSet.types[index]);
            var box = Activator.CreateInstance(type);
            var handle = GCHandle.Alloc(box, GCHandleType.Pinned);
            try
            {
                UnsafeUtility.MemCpy((void*)handle.AddrOfPinnedObject(),
                    m_ComponentTypeSet.records[index].store.GetComponentDataPtr(slot.handle.Index, 0), UnsafeUtility.SizeOf(type));
            }
            finally
            {
                handle.Free();
            }
            return box;
        }

        internal unsafe void SetComponentForDebug(Type type, object value)
        {
            if (type == null || value == null)
                return;
            var index = FindComponentIndex(type.TypeHandle);
            if (index < 0)
                return;

            ref var slot = ref m_ComponentSlots[index];
            if (slot.managedBox != null)
            {
                ((IStrongBox)slot.managedBox).Value = value;
            }
            else
            {
                var handle = GCHandle.Alloc(value, GCHandleType.Pinned);
                try
                {
                    UnsafeUtility.MemCpy(m_ComponentTypeSet.records[index].store.GetComponentDataPtr(slot.handle.Index, 0),
                        (void*)handle.AddrOfPinnedObject(), UnsafeUtility.SizeOf(type));
                }
                finally
                {
                    handle.Free();
                }
            }

            // A debug write changes the bytes but fires no invalidation on its own: repaint for painter
            // components, and a style re-resolve to re-apply [StyleProperty] values. Bindings are handled by
            // the caller's NotifyComponentChanged.
            componentStyleSyncPending = true;
            IncrementVersion(VersionChangeType.Repaint | VersionChangeType.StyleSheet);
        }

        // Transitions the record and inserts the slot at the type's canonical index; returns that index.
        int InsertComponentSlot(RuntimeTypeHandle typeHandle, PerTypeStore record, ComponentSlot slot)
        {
            var set = m_ComponentTypeSet;
            var successor = ComponentTypeSet.GetWithAdded(set, typeHandle, record, out var index);

            var count = set.Count;
            var capacity = m_ComponentSlots?.Length ?? 0;
            if (count == capacity)
            {
                // Start at 1 (most elements carry a single component), then double.
                Array.Resize(ref m_ComponentSlots, capacity == 0 ? 1 : capacity * 2);
            }

            for (var i = count; i > index; i--)
                m_ComponentSlots[i] = m_ComponentSlots[i - 1];
            m_ComponentSlots[index] = slot;

            m_DirtyComponentMask = ShiftDirtyMaskForInsert(m_DirtyComponentMask, index);

            successor.AddRef();
            set.ReleaseRef();
            m_ComponentTypeSet = successor;
            return index;
        }

        void FreeComponentSlot(int index)
        {
            ref var slot = ref m_ComponentSlots[index];
            var record = m_ComponentTypeSet.records[index];
            if (slot.managedBox != null)
                ComponentManager.SharedManager.EnqueueFree(record, slot.managedBox);
            else
                ComponentManager.SharedManager.EnqueueFree(record, slot.handle);

            slot.handle = UnmanagedDataHandle.Undefined;
            slot.managedBox = null;
        }

        // Order-preserving removal: the successor record must depend only on content, never on element history.
        void RemoveComponentSlotAt(int index)
        {
            var set = m_ComponentTypeSet;
            var successor = ComponentTypeSet.GetWithRemoved(set, index);

            var last = set.Count - 1;
            m_DirtyComponentMask = ShiftDirtyMaskForRemove(m_DirtyComponentMask, index, last);

            for (var i = index; i < last; i++)
                m_ComponentSlots[i] = m_ComponentSlots[i + 1];

            // Clear the freed tail slot so it can't root a managed box past the live range. Capacity is kept,
            // even at count 0, so steady-state add/remove churn never reallocates the array.
            m_ComponentSlots[last] = default;

            successor.AddRef();
            set.ReleaseRef();
            m_ComponentTypeSet = successor;
        }

        // Pending bits at and above the insertion index move up one. Precise bits only: bit 30 merges
        // into the bit-31 overflow sentinel, the only representation for slots past 30.
        static uint ShiftDirtyMaskForInsert(uint mask, int index)
        {
            if (mask == 0 || index >= 31)
                return mask;

            var below = mask & ((1u << index) - 1);
            var atOrAbove = mask & ~((1u << index) - 1) & ~k_ComponentOverflowBit;
            return below | (atOrAbove << 1) | (mask & k_ComponentOverflowBit);
        }

        // The removed index's bit clears and precise bits above it move down one. Slot 31 lands on 30,
        // which the sentinel no longer covers, so a set sentinel also sets bit 30 and only survives while
        // a slot >= 31 remains. Coarse either way: the sentinel names no single slot.
        static uint ShiftDirtyMaskForRemove(uint mask, int index, int remainingCount)
        {
            if (mask == 0)
                return mask;

            // Removing from the tail moves no precise bit, but a sentinel left with no slot >= 31 would
            // name whatever lands in slot 31 next. Keeping it retired maintains "sentinel set => count > 31",
            // which is also what lets ShiftDirtyMaskForInsert pass a tail insertion straight through.
            if (index >= 31)
                return remainingCount > 31 ? mask : mask & ~k_ComponentOverflowBit;

            var below = mask & ((1u << index) - 1);
            var above = mask & ~((2u << index) - 1) & ~k_ComponentOverflowBit;
            var shifted = below | (above >> 1);
            if ((mask & k_ComponentOverflowBit) == 0)
                return shifted;

            shifted |= 1u << 30;
            return remainingCount > 31 ? shifted | k_ComponentOverflowBit : shifted;
        }
    }
}
