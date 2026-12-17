// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Diagnostics;
using Unity.Profiling;

namespace UnityEngine.UIElements
{
    internal class VisualTreeHierarchyFlagsUpdater : BaseVisualTreeUpdater
    {
        private uint m_Version = 0;
        private uint m_LastVersion = 0;

        // The name of this updater is kind of confusing, but overall what is does in its Update()
        // can summarized as updating the actual bounds of elements and everything that depends on that
        private static readonly string s_Description = "UIElements.UpdateElementBounds";
        private static readonly ProfilerMarker s_ProfilerMarker = new ProfilerMarker(ProfilerCategory.UIToolkit, s_Description);
        public override ProfilerMarker profilerMarker => s_ProfilerMarker;

        // According to the flags, what operations must be done?
        private const VersionChangeType WorldTransformChanged = VersionChangeType.Transform;
        private const VersionChangeType WorldClipChanged = VersionChangeType.Transform | VersionChangeType.Size | VersionChangeType.Overflow | VersionChangeType.BorderWidth;
        private const VersionChangeType EventParentCategoriesChanged = VersionChangeType.Hierarchy | VersionChangeType.EventCallbackCategories;

        protected const VersionChangeType BoundingBoxChanged = VersionChangeType.Transform | VersionChangeType.Size | VersionChangeType.Overflow | VersionChangeType.Hierarchy;
        protected const VersionChangeType ChildrenChanged = WorldTransformChanged | WorldClipChanged | EventParentCategoriesChanged;
        protected const VersionChangeType VersionChanged = WorldTransformChanged | WorldClipChanged | VersionChangeType.Hierarchy | VersionChangeType.Picking;

        protected const VersionChangeType AnythingChanged = ChildrenChanged | BoundingBoxChanged | VersionChanged;

        protected const VisualElementTransformFlags BoundingBoxDirtyFlags =
            VisualElementTransformFlags.BoundingBoxDirty | VisualElementTransformFlags.WorldBoundingBoxDirty | VisualElementTransformFlags.BoundingBoxDirtiedSinceLastLayoutPass;

        public override void OnVersionChanged(VisualElement ve, VersionChangeType versionChangeType)
        {
            if ((versionChangeType & AnythingChanged) == 0)
                return;

            if ((versionChangeType & ChildrenChanged) != 0)
            {
                DirtyChildrenHierarchy(ve, GetChildrenMustDirtyFlags(ve, versionChangeType));
            }

            if ((versionChangeType & BoundingBoxChanged) != 0)
            {
                DirtyBoundingBoxHierarchy(ve, versionChangeType);
            }

            if ((versionChangeType & VersionChanged) != 0)
            {
                ++m_Version;
            }
        }

        protected static (VisualElementFlags flags, VisualElementTransformFlags transformFlags, bool clip) GetChildrenMustDirtyFlags(VisualElement ve, VersionChangeType versionChangeType)
        {
            VisualElementFlags mustDirty = 0;
            VisualElementTransformFlags mustDirtyTransform = 0;

            if ((versionChangeType & WorldTransformChanged) != 0)
                mustDirtyTransform |= VisualElementTransformFlags.WorldTransformDirty | VisualElementTransformFlags.WorldBoundingBoxDirty;
            if ((versionChangeType & EventParentCategoriesChanged) != 0)
                mustDirty |= VisualElementFlags.EventInterestParentCategoriesDirty;

            return (mustDirty, mustDirtyTransform, (versionChangeType & WorldClipChanged) != 0);
        }

        protected static void DirtyChildrenHierarchy(VisualElement ve, (VisualElementFlags flags, VisualElementTransformFlags transformFlags, bool clip) mustDirty)
        {
            // Are these operations already done?
            var needDirtyFlags = mustDirty.flags & ~ve.flags;
            var needDirtyTransformFlags = mustDirty.transformFlags & ~ve.transformFlags;
            bool childrenNeedDirtyClip = mustDirty.clip && MarkClippingRectDirty(ve);
            if (needDirtyFlags == 0 && needDirtyTransformFlags == 0 && !childrenNeedDirtyClip)
                return;

            // We use VisualElementFlags to track changes across the hierarchy since all those values come from flags.
            ve.flags |= needDirtyFlags;
            ve.transformFlags |= needDirtyTransformFlags;

            int count = ve.hierarchy.childCount;
            for (int i = 0; i < count; i++)
            {
                var child = ve.hierarchy[i];
                DirtyChildrenHierarchy(child, (needDirtyFlags, needDirtyTransformFlags, childrenNeedDirtyClip));
            }
        }

        // A dirty RenderData has dirty children, so the walk stops where the children's RenderData parent is already
        // dirty. They hang under nestedRenderData when there is one.
        static bool MarkClippingRectDirty(VisualElement ve)
        {
            var renderData = ve.renderData;
            if (renderData == null)
                return false; // No RenderData below either, and a new one starts dirty

            var nestedRenderData = ve.nestedRenderData;
            bool childrenNeedIt = !(nestedRenderData ?? renderData).isClippingRectDirty;
            renderData.MarkClippingRectDirty();
            nestedRenderData?.MarkClippingRectDirty();
            return childrenNeedIt;
        }

        private static void DirtyBoundingBoxHierarchy(VisualElement ve, VersionChangeType versionChangeType)
        {
            // The local bounding box (own rect and children, in local space) doesn't depend on the element's own transform.
            ve.transformFlags |= (versionChangeType & BoundingBoxChanged) == VersionChangeType.Transform
                ? BoundingBoxDirtyFlags & ~VisualElementTransformFlags.BoundingBoxDirty
                : BoundingBoxDirtyFlags;

            // Even if all the local bounding box flags are dirty already, we need to check the first parent too.
            // This is because other factors can impact the parent boundingBox besides our own boundingBox changing
            // (for instance, if our ShouldClip() method or resolvedStyle.display return a different value).
            DirtyParentHierarchy(ve.hierarchy.parent, BoundingBoxDirtyFlags);
        }

        private static void DirtyParentHierarchy(VisualElement ve, VisualElementTransformFlags flags)
        {
            while (ve != null && (ve.transformFlags & flags) != flags)
            {
                ve.transformFlags |= flags;
                ve = ve.hierarchy.parent;
            }
        }

        public override void Update()
        {
            if (m_Version == m_LastVersion)
                return;

            m_LastVersion = m_Version;

            panel.visualTree.UpdateBoundingBox();

            bool hasChanged = panel.UpdateElementUnderPointers();

            // Runtime panels are re-applying styles during the rendering playerloop callback
            // Editor panels must re-evaluate styles to properly render hover states on the first frame a change occured
            if (hasChanged && panel.contextType == ContextType.Editor)
            {
                panel.ApplyStyles();
            }
        }
    }

    /// <summary>
    /// We try to reduce the impact on the non-WorldSpace code path as much as possible by having no virtual calls
    /// in the VisualTreeHierarchyFlagsUpdater base class.
    /// Instead, we copy the logic in this derived class and we modify the flags and the operations to add the
    /// Picking3D Bounds logic only where it's needed.
    /// </summary>
    internal class VisualTreeWorldSpaceHierarchyFlagsUpdater : VisualTreeHierarchyFlagsUpdater
    {
        // A filter or render hint change can start or stop the render texture that flattens the children's 3D bounds.
        private const VersionChangeType RenderTextureMayHaveChanged = VersionChangeType.Repaint | VersionChangeType.RenderHints;

        public override void OnVersionChanged(VisualElement ve, VersionChangeType versionChangeType)
        {
            if ((versionChangeType & RenderTextureMayHaveChanged) != 0)
                DirtyBounds3DIfFlatteningChanged(ve);

            if ((versionChangeType & AnythingChanged) == 0)
                return;

            // Sticky panel-level curvature gate: -unity-curvature versions with Transform, so every element
            // becoming curved passes through here. Elements moving in with curvature already applied are caught
            // by the hasCurvature check in SetPanelBatched.
            if ((versionChangeType & BoundingBoxChanged) != 0 && ve.hasCurvature)
                panel.mayHaveCurvedElements = true;

            if ((versionChangeType & ChildrenChanged) != 0)
            {
                DirtyChildrenHierarchy(ve, GetChildrenMustDirtyFlags(ve, versionChangeType));
            }

            if ((versionChangeType & BoundingBoxChanged) != 0)
            {
                DirtyBoundingBoxHierarchy(ve, versionChangeType);
            }
        }

        // Curved UI: a curved element conforms its WHOLE subtree onto its surface, so every descendant
        // is bent and must use the 3D (curved) pick path + 3D picking bounds. That is InCurvedSubtree, pushed DOWN
        // here, and kept apart from Needs3DBounds, which also propagates UP: the downward walk stops at the first
        // node that already has the flag, which is only sound when the flag is never set on a node alone.
        // Pushing it slightly past an explicit-0deg flat barrier is harmless — those elements have CountChain == 0
        // and fall back to the flat pick regardless — so the barrier is not special-cased.
        private new static (VisualElementFlags flags, VisualElementTransformFlags transformFlags, bool clip) GetChildrenMustDirtyFlags(
            VisualElement ve, VersionChangeType versionChangeType)
        {
            var (flags, transformFlags, clip) = VisualTreeHierarchyFlagsUpdater.GetChildrenMustDirtyFlags(ve, versionChangeType);
            if (ve.hasCurvature || ve.hierarchy.parent is { inCurvedSubtree: true })
                transformFlags |= VisualElementTransformFlags.InCurvedSubtree;
            return (flags, transformFlags, clip);
        }

        private new const VisualElementTransformFlags BoundingBoxDirtyFlags =
            VisualTreeHierarchyFlagsUpdater.BoundingBoxDirtyFlags |
            VisualElementTransformFlags.BoundingBoxWithoutNestedDirty |
            VisualElementTransformFlags.LocalBounds3DDirty |
            VisualElementTransformFlags.LocalBoundsWithoutNested3DDirty;

        private static VisualElementTransformFlags GetParentMustDirtyFlags(VisualElement ve)
        {
            var mustDirty = BoundingBoxDirtyFlags;

            // A 3D transform or a non-flat -unity-curvature (Curved UI) gives the element real depth, so
            // it and its ancestors need 3D picking bounds. Curvature's downward propagation to the conformed
            // subtree is handled by GetChildrenMustDirtyFlags.
            if (ve.has3DTransform || ve.hasCurvature)
                mustDirty |= VisualElementTransformFlags.Needs3DBounds;

            return mustDirty;
        }

        // The 3D local bounds stay dirty: a curved element's sag bounds depend on its own transform.
        private const VisualElementTransformFlags LocalBoundingBox2DFlags =
            VisualElementTransformFlags.BoundingBoxDirty | VisualElementTransformFlags.BoundingBoxWithoutNestedDirty;

        private static void DirtyBoundingBoxHierarchy(VisualElement ve, VersionChangeType versionChangeType)
        {
            var flags = GetParentMustDirtyFlags(ve);
            ve.transformFlags |= (versionChangeType & BoundingBoxChanged) == VersionChangeType.Transform
                ? flags & ~LocalBoundingBox2DFlags
                : flags;

            if (ve is IPanelComponentRootElement)
                // We crossed a panel component boundary, don't dirty the "without nested" flags anymore
                flags &= ~VisualElementTransformFlags.LocalBoundsWithoutNested3DDirty;

            DirtyParentHierarchy(ve.hierarchy.parent, flags);
        }

        private static void DirtyBounds3DIfFlatteningChanged(VisualElement ve)
        {
            if (!ve.needs3DBounds)
                return;

            bool flattened = (ve.transformFlags & VisualElementTransformFlags.Bounds3DFlattenChildren) != 0;
            if (ve.useRenderTexture == flattened)
                return;

            DirtyParentHierarchy(ve, VisualElementTransformFlags.LocalBounds3DDirty | VisualElementTransformFlags.LocalBoundsWithoutNested3DDirty);
        }

        private static void DirtyParentHierarchy(VisualElement ve, VisualElementTransformFlags flags)
        {
            while (ve != null && (ve.transformFlags & flags) != flags)
            {
                ve.transformFlags |= flags;

                if (ve is IPanelComponentRootElement)
                    // We crossed a panel component boundary, don't dirty the "without nested" flags anymore
                    flags &= ~VisualElementTransformFlags.LocalBoundsWithoutNested3DDirty;

                ve = ve.hierarchy.parent;
            }
        }

        public override void Update()
        {
            // Nothing to update. Don't call UpdateElementUnderPointers for world-space panels.
        }
    }
}
