// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Unity.Jobs.LowLevel.Unsafe;
using Unity.Scripting.LifecycleManagement;
using UnityEngine.Bindings;
using UnityEngine.TextCore.LowLevel;

#pragma warning disable CS0618

namespace UnityEngine.TextCore.Text
{
    public partial class FontAsset
    {
        internal IntPtr nativeFontAsset
        {
            [VisibleToOtherModules("UnityEngine.UIElementsModule", "UnityEngine.IMGUIModule")]
            get
            {
                EnsureNativeFontAssetIsCreated();
                return m_NativeFontAsset;
            }
        }

        [VisibleToOtherModules("UnityEngine.UIElementsModule")]
        internal void EnsureNativeFontAssetIsCreated()
        {
            if (m_NativeFontAsset != IntPtr.Zero)
                return;

            // We always try to create the asset on the main thread. If we are here on a job, it means the asset is invalid.
            if (JobsUtility.IsExecutingJob)
                return;

            if (atlasPopulationMode == AtlasPopulationMode.Static && characterTable.Count > 0)
            {
                Debug.LogWarning($"Advanced text system cannot use static font asset {name}.");
                return;
            }

            if (atlasPopulationMode == AtlasPopulationMode.Dynamic && sourceFontFile == null)
            {
                Debug.LogWarning($"{name} FontAsset is invalid. Please assign a Source Font File.");
                return;
            }

            var fallbacks = GetFallbacks();
            var weightFallbacks = GetWeightFallbacks();

            Font sourceFont_editorRef = null;
            sourceFont_editorRef = SourceFont_EditorRef;

            m_NativeFontAsset = Create(faceInfo, sourceFontFile, sourceFont_editorRef, m_SourceFontFilePath, entityId, fallbacks, weightFallbacks.Item1, weightFallbacks.Item2, m_AtlasRenderMode, italicStyleSlant, boldStyleWeight, (int)(boldStyleSpacing * 64.0f), tabMultiple, (int)(regularStyleSpacing * 64.0f), MarshalledUnityObject.MarshalNotNull(this));
            UpdateIsEditorFont();
        }


        internal void UpdateFontEditorRef()
        {
            UpdateFontEditorRef(nativeFontAsset, SourceFont_EditorRef);
        }

        internal void UpdateSourceFontFile()
        {
            if (m_NativeFontAsset == IntPtr.Zero)
                return;
            UpdateSourceFontFile(m_NativeFontAsset, m_SourceFontFile);
        }

        internal void UpdateIsEditorFont()
        {
            if (m_NativeFontAsset == IntPtr.Zero)
                return;
            UpdateIsEditorFont(m_NativeFontAsset, IsEditorFont);
        }

        internal void UpdateFallbacks()
        {
            UpdateFallbacks(nativeFontAsset, GetFallbacks());
        }

        internal void UpdateWeightFallbacks()
        {
            var weights = GetWeightFallbacks();
            UpdateWeightFallbacks(nativeFontAsset, weights.Item1, weights.Item2);
        }

        internal void UpdateNativeProperties()
        {
            UpdateFaceInfo();
            UpdateRenderMode();
            UpdateItalicAngle();
            UpdateBoldWeight();
            UpdateBoldSpacing();
            UpdateTabMultiple();
            UpdateRegularStyleSpacing();
        }

        internal void UpdateFaceInfo()
        {
            UpdateFaceInfo(nativeFontAsset, faceInfo);
        }

        internal void UpdateRenderMode()
        {
            UpdateRenderMode(nativeFontAsset, m_AtlasRenderMode);
        }

        internal void UpdateItalicAngle()
        {
            UpdateItalicAngle(nativeFontAsset, italicStyleSlant);
        }

        internal void UpdateBoldWeight()
        {
            UpdateBoldWeight(nativeFontAsset, boldStyleWeight);
        }

        internal void UpdateBoldSpacing()
        {
            UpdateBoldSpacing(nativeFontAsset, (int)(boldStyleSpacing * 64.0f));
        }

        internal void UpdateTabMultiple()
        {
            UpdateTabMultiple(nativeFontAsset, tabMultiple);
        }

        internal void UpdateRegularStyleSpacing()
        {
            UpdateNormalSpacingOffset(nativeFontAsset, (int)(regularStyleSpacing * 64.0f));
        }

        internal IntPtr[] GetFallbacks()
        {
            List<IntPtr> fallbackList = new List<IntPtr>();
            if (fallbackFontAssetTable == null)
                return fallbackList.ToArray();

            foreach (var fallback in fallbackFontAssetTable)
            {
                if (fallback == null)
                    continue;

                if (fallback.atlasPopulationMode == AtlasPopulationMode.Static && fallback.characterTable.Count > 0)
                {
                    Debug.LogWarning($"Advanced text system cannot use static font asset {fallback.name} as fallback.");
                    continue;
                }

                if (HasRecursion(fallback))
                {
                    continue;
                }

                // When native creation fails (e.g. missing source font), hoist the fallback's own
                // chain so its descendants stay reachable instead of dropping the whole subtree
                var nativeFallback = fallback.nativeFontAsset;
                if (nativeFallback == IntPtr.Zero)
                {
                    fallbackList.AddRange(fallback.GetFallbacks());
                    continue;
                }

                fallbackList.Add(nativeFallback);
            }
            return fallbackList.ToArray();
        }

        [AutoStaticsCleanupOnCodeReload]
        // Scratch set for one fallback traversal: cleared before every walk, so the set cleared on
        // reload is refilled by the next traversal.
        [IgnoreForUAL0015("Per-traversal scratch set, cleared and refilled on every fallback walk")]
        private static HashSet<EntityId> visitedFontAssets = new HashSet<EntityId>();
        private bool HasRecursion(FontAsset fontAsset)
        {
            visitedFontAssets.Clear();
            return HasRecursionInternal(fontAsset);
        }

        private bool HasRecursionInternal(FontAsset fontAsset)
        {
            // Check if the node has already been visited
            if (visitedFontAssets.Contains(fontAsset.entityId))
            {
                return true;
            }

            // Mark the node as visited
            visitedFontAssets.Add(fontAsset.entityId);

            if (fontAsset.fallbackFontAssetTable != null)
            {
                // Recursively check children for recursion
                foreach (var child in fontAsset.fallbackFontAssetTable)
                {
                    if (child == null)
                        continue;

                    if (HasRecursionInternal(child))
                    {
                        return true;
                    }
                }
            }

            // Recursively check children for recursion
            for (int i = 0; i < fontAsset.fontWeightTable.Length; i++)
            {
                var pair = fontAsset.fontWeightTable[i];
                if (pair.regularTypeface != null)
                {
                    if (HasRecursionInternal(pair.regularTypeface))
                    {
                        return true;
                    }
                }

                if (pair.italicTypeface != null)
                {
                    if (HasRecursionInternal(pair.italicTypeface))
                    {
                        return true;
                    }
                }
            }

            // Remove the node from the visited set when backtracking
            visitedFontAssets.Remove(fontAsset.entityId);

            return false;
        }

        private (IntPtr[], IntPtr[]) GetWeightFallbacks()
        {
            // Font weight fallback arrays must be exactly size 10 to match native mapping
            // Array indices correspond to TextFontWeight enum values as follows:
            // [0] = unused (reserved)
            // [1] = Thin (100)
            // [2] = ExtraLight (200)
            // [3] = Light (300)
            // [4] = Regular (400)
            // [5] = Medium (500)
            // [6] = SemiBold (600)
            // [7] = Bold (700)
            // [8] = Heavy (800)
            // [9] = Black (900)
            IntPtr[] regularTypefaces = new IntPtr[10];
            IntPtr[] italicTypefaces = new IntPtr[10];

            for (int i = 0; i < fontWeightTable.Length; i++)
            {
                var pair = fontWeightTable[i];
                if (pair.regularTypeface != null)
                {
                    if (pair.regularTypeface.atlasPopulationMode == AtlasPopulationMode.Static && pair.regularTypeface.characterTable.Count > 0)
                    {
                        Debug.LogWarning($"Advanced text system cannot use static font asset {pair.regularTypeface.name} as fallback.");
                        continue;
                    }
                    if (HasRecursion(pair.regularTypeface))
                    {
                        Debug.LogWarning($"Circular reference detected. Cannot add {pair.regularTypeface.name} to the fallbacks.");
                        continue;
                    }
                    regularTypefaces[i] = pair.regularTypeface.nativeFontAsset;
                }

                if (pair.italicTypeface != null)
                {
                    if (pair.italicTypeface.atlasPopulationMode == AtlasPopulationMode.Static && pair.italicTypeface.characterTable.Count > 0)
                    {
                        Debug.LogWarning($"Advanced text system cannot use static font asset {pair.italicTypeface.name} as fallback.");
                        continue;
                    }
                    if (HasRecursion(pair.italicTypeface))
                    {
                        Debug.LogWarning($"Circular reference detected. Cannot add {pair.italicTypeface.name} to the fallbacks.");
                        continue;
                    }
                    italicTypefaces[i] = pair.italicTypeface.nativeFontAsset;
                }
            }

            return (regularTypefaces, italicTypefaces);
        }

        // Bridges for external text systems (TMP)
        internal static IntPtr CreateNativeFontAsset(FaceInfo faceInfo, Font sourceFontFile, Font sourceFontEditorRef, string sourceFontFilePath, EntityId fontEntityId, IntPtr[] fallbacks, IntPtr[] weightFallbacks, IntPtr[] italicFallbacks, GlyphRenderMode renderMode, byte italicSlant, float boldWeight, int boldSpacing, byte tabMultiple, int normalSpacingOffset, Object owner)
        {
            return Create(faceInfo, sourceFontFile, sourceFontEditorRef, sourceFontFilePath, fontEntityId, fallbacks, weightFallbacks, italicFallbacks, renderMode, italicSlant, boldWeight, boldSpacing, tabMultiple, normalSpacingOffset, MarshalledUnityObject.MarshalNotNull(owner));
        }

        internal static void DestroyNativeFontAsset(IntPtr nativeFontAsset, Object owner)
        {
            Destroy(nativeFontAsset, MarshalledUnityObject.MarshalNotNull(owner));
        }

        internal static void UpdateNativeFallbacks(IntPtr nativeFontAsset, IntPtr[] fallbacks)
        {
            UpdateFallbacks(nativeFontAsset, fallbacks);
        }

        internal static void UpdateNativeSourceFontFile(IntPtr nativeFontAsset, Font sourceFontFile)
        {
            UpdateSourceFontFile(nativeFontAsset, sourceFontFile);
        }

        internal static void UpdateNativeFaceInfo(IntPtr nativeFontAsset, FaceInfo faceInfo)
        {
            UpdateFaceInfo(nativeFontAsset, faceInfo);
        }

        internal static void UpdateNativeRenderMode(IntPtr nativeFontAsset, GlyphRenderMode renderMode)
        {
            UpdateRenderMode(nativeFontAsset, renderMode);
        }

        // Tab stops are faceInfo.tabWidth * tabMultiple apart; 0 keeps the layout default (a width of spaces).
        internal static void UpdateNativeTabMultiple(IntPtr nativeFontAsset, byte tabMultiple)
        {
            UpdateTabMultiple(nativeFontAsset, tabMultiple);
        }

        // Extra advance of every glyph, in hundredths of an em (Fixed Point).
        internal static void UpdateNativeNormalSpacingOffset(IntPtr nativeFontAsset, int normalSpacingOffset)
        {
            UpdateNormalSpacingOffset(nativeFontAsset, normalSpacingOffset);
        }

        internal static void UpdateNativeItalicAngle(IntPtr nativeFontAsset, byte italicAngle)
        {
            UpdateItalicAngle(nativeFontAsset, italicAngle);
        }

        internal static void UpdateNativeBoldWeight(IntPtr nativeFontAsset, float boldWeight)
        {
            UpdateBoldWeight(nativeFontAsset, boldWeight);
        }

        // Bold spacing in hundredths of an em (Fixed Point).
        internal static void UpdateNativeBoldSpacing(IntPtr nativeFontAsset, int boldSpacing)
        {
            UpdateBoldSpacing(nativeFontAsset, boldSpacing);
        }

        static extern void UpdateFontEditorRef(IntPtr ptr, Font sourceFont_EditorRef);

        static extern void UpdateSourceFontFile(IntPtr ptr, Font sourceFontFile);

        static extern void UpdateFallbacks(IntPtr ptr, IntPtr[] fallbacks);
        static extern void UpdateWeightFallbacks(IntPtr ptr, IntPtr[] regularFallbacks, IntPtr[] italicFallbacks);

        static extern IntPtr Create(FaceInfo faceInfo, Font sourceFontFile, Font sourceFont_EditorRef, string sourceFontFilePath, EntityId fontEntityId, IntPtr[] fallbacks, IntPtr[] weightFallbacks, IntPtr[] italicFallbacks, GlyphRenderMode renderMode, byte italicSlant, float boldWeight, int boldSpacing, byte tabMultiple, int normalSpacingOffset, IntPtr managedObject);
        static extern void UpdateFaceInfo(IntPtr ptr, FaceInfo faceInfo);
        static extern void UpdateRenderMode(IntPtr ptr, GlyphRenderMode renderMode);
        static extern void UpdateItalicAngle(IntPtr ptr, byte italicAngle);
        static extern void UpdateBoldWeight(IntPtr ptr, float boldWeight);
        static extern void UpdateBoldSpacing(IntPtr ptr, int boldSpacing);
        static extern void UpdateTabMultiple(IntPtr ptr, byte tabMultiple);
        static extern void UpdateNormalSpacingOffset(IntPtr ptr, int normalSpacingOffset);
        static extern void UpdateIsEditorFont(IntPtr ptr, bool isEditorFont);

        static extern bool TryGetGlyphIndex(IntPtr ptr, uint unicode, out uint glyphIndex);
        static extern bool TryGetGlyphMetrics(IntPtr ptr, uint glyphIndex, out GlyphMetrics metrics);

        [FreeFunction("FontAsset::Destroy")]
        static extern void Destroy(IntPtr ptr, IntPtr managedObject);

        // Resetting the Unity FontObject destroys the FontEngine; hb faces may be invalid until recreated on the main thread.
        [VisibleToOtherModules("UnityEngine.UIElementsModule", "UnityEngine.IMGUIModule")]
        [FreeFunction("FontAsset::CreateHbFaceIfNeeded")]
        internal static extern void CreateHbFaceIfNeeded();

        internal static class BindingsMarshaller
        {
            public static IntPtr ConvertToNative(FontAsset fontAsset) => fontAsset.m_NativeFontAsset;
        }
    }
}

#pragma warning restore CS0618

