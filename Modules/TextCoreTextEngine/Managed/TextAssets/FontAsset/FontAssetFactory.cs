// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using Unity.Jobs.LowLevel.Unsafe;
using Unity.Scripting.LifecycleManagement;
using UnityEngine.Bindings;
using UnityEngine.TextCore.LowLevel;

namespace UnityEngine.TextCore.Text;
#nullable enable


[VisibleToOtherModules("UnityEditor.CoreModule", "UnityEngine.UIElementsModule")]
internal class FontAssetFactory
{
    internal const GlyphRenderMode k_SmoothEditorBitmapGlyphRenderMode = GlyphRenderMode.SMOOTH_HINTED;
    // Use the editor-internal RASTER_HINTED_STRONG mode (strong mono-target hinting via the autohinter) instead
    // of the public RASTER_HINTED, which is reserved for faithful 1-bit rasters of arbitrary user fonts and must
    // not change behavior for end users of the Font Asset Creator. See UUM-142852.
    internal const GlyphRenderMode k_RasterEditorBitmapGlyphRenderMode = GlyphRenderModeInternal.RASTER_HINTED_STRONG;
    [NoAutoStaticsCleanup] // Scratch set cleared at the start of every traversal; never holds references across reloads.
    static readonly HashSet<FontAsset> visitedFontAssets = new();

    public static FontAsset? CloneFontAssetWithBitmapRendering(FontAsset baseFontAsset, int fontSize, bool isRaster)
    {
        visitedFontAssets.Clear();
        return CloneFontAssetWithBitmapRenderingInternal(baseFontAsset, fontSize, isRaster);
    }

    static FontAsset? CloneFontAssetWithBitmapRenderingInternal(FontAsset baseFontAsset, int fontSize, bool isRaster)
    {
        visitedFontAssets.Add(baseFontAsset);
        FontAsset? resultFontAsset = CloneFontAssetWithBitmapSettings(baseFontAsset, fontSize, isRaster);

        if (resultFontAsset != null)
        {
            ProcessFontWeights(resultFontAsset, baseFontAsset, fontSize, isRaster);
            ProcessFallbackFonts(resultFontAsset, baseFontAsset, fontSize, isRaster);
        }

        return resultFontAsset;
    }

    static bool SourceFontFieldMissingForJobs(Font? font)
    {
        if (JobsUtility.IsExecutingJob)
        {
            return ReferenceEquals(font, null);
        }
        else
        {
            return font == null;
        }
    }

    static FontAsset? CloneFontAssetWithBitmapSettings(FontAsset source, int size, bool isRaster)
    {
        bool shouldInstantiate = source.atlasRenderMode != GlyphRenderMode.SDFAA || !source.IsEditorFont || SourceFontFieldMissingForJobs(source.sourceFontFile);
        FontAsset? newFontAsset;

        if (source.atlasPopulationMode == AtlasPopulationMode.DynamicOS)
        {
            newFontAsset = FontAsset.CreateFontAsset(source.faceInfo.familyName, source.faceInfo.styleName, size, 6, isRaster ? k_RasterEditorBitmapGlyphRenderMode : k_SmoothEditorBitmapGlyphRenderMode);
            if (newFontAsset != null) SetupFontAssetForBitmapSettings(newFontAsset);
        }
        else if (shouldInstantiate) // Color Glyph or Empty Container
        {
            newFontAsset = Object.Instantiate(source);
            if (newFontAsset != null)
            {
                newFontAsset.fallbackFontAssetTable = new List<FontAsset>();
                newFontAsset.m_IsClone = true;
                newFontAsset.IsEditorFont = true;
                newFontAsset.UpdateIsEditorFont();
                SetHideFlags(newFontAsset);
            }
        }
        else
        {
            newFontAsset = FontAsset.CreateFontAsset(source.sourceFontFile, size, 6, isRaster ? k_RasterEditorBitmapGlyphRenderMode : k_SmoothEditorBitmapGlyphRenderMode, source.atlasWidth, source.atlasHeight);
            if (newFontAsset != null) SetupFontAssetForBitmapSettings(newFontAsset);
        }

        return newFontAsset;
    }

    static void ProcessFontWeights(FontAsset resultFontAsset, FontAsset baseFontAsset, int fontSize, bool isRaster)
    {
        for (int i = 0; i < baseFontAsset.fontWeightTable.Length; i++)
        {
            var fontWeight = baseFontAsset.fontWeightTable[i];
            if (fontWeight.regularTypeface != null)
            {
                resultFontAsset.fontWeightTable[i].regularTypeface = CloneFontAssetWithBitmapSettings(fontWeight.regularTypeface, fontSize, isRaster);
            }
            if (fontWeight.italicTypeface != null)
            {
                resultFontAsset.fontWeightTable[i].italicTypeface = CloneFontAssetWithBitmapSettings(fontWeight.italicTypeface, fontSize, isRaster);
            }
        }
    }

    static void ProcessFallbackFonts(FontAsset resultFontAsset, FontAsset baseFontAsset, int fontSize, bool isRaster)
    {
        if (baseFontAsset.fallbackFontAssetTable == null)
            return;

        foreach (var fallbackFontAsset in baseFontAsset.fallbackFontAssetTable)
        {
            if (fallbackFontAsset != null && !visitedFontAssets.Contains(fallbackFontAsset))
            {
                visitedFontAssets.Add(fallbackFontAsset);
                resultFontAsset.fallbackFontAssetTable ??= new List<FontAsset>();
                var newFallbackFontAsset = CloneFontAssetWithBitmapRenderingInternal(fallbackFontAsset, fontSize, isRaster);
                if (newFallbackFontAsset)
                    resultFontAsset.fallbackFontAssetTable.Add(newFallbackFontAsset);
            }
        }
    }

    internal static FontAsset? ConvertFontToFontAsset(Font font, bool persistent = true, bool isIMGUI = true)
    {
        if (font == null)
            return null;

        FontAsset? fontAsset = FontAsset.CreateFontAsset(font, 0, 90, 9, GlyphRenderMode.DEFAULT, 1024, 1024, AtlasPopulationMode.Dynamic, true);

        if (fontAsset != null)
        {
            SetupFontAssetSettings(fontAsset, persistent);

            if (!isIMGUI)
            {
                fontAsset.material.SetTexture("_GUIClipTexture", Texture2D.whiteTexture);
                fontAsset.material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
        }

        return fontAsset;
    }

    internal static void SetupFontAssetSettings(FontAsset fontAsset, bool persistent = true)
    {
        if (!fontAsset)
            return;

        SetHideFlags(fontAsset, persistent);
        fontAsset.isMultiAtlasTexturesEnabled = true;
        fontAsset.IsEditorFont = true;
        fontAsset.UpdateIsEditorFont();
    }

    static void SetupFontAssetForBitmapSettings(FontAsset fontAsset)
    {
        if (!fontAsset)
            return;

        SetHideFlags(fontAsset);

        fontAsset.IsEditorFont = true;
        fontAsset.UpdateIsEditorFont();
        fontAsset.isMultiAtlasTexturesEnabled = true;

        // When the checkerboard switch is enabled, the font atlas texture should be bilinear filtered so that we can see the pattern being blurrred when not perfectly aligned.
        // The text could be rendered with point filtering all the time for bitmap fonts otherwise.

        fontAsset.atlasTexture.filterMode = TextGenerator.EnableCheckerboardPattern ? FilterMode.Bilinear : FilterMode.Point;
    }

    public static void SetHideFlags(FontAsset fontAsset, bool persistent = true)
    {
        if (!fontAsset)
            return;

        // Transient assets drop DontUnloadUnusedAsset so Unity can reclaim them when unreferenced.
        var flags = persistent ? HideFlags.DontSave : HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild;
        fontAsset.hideFlags = flags;
        fontAsset.atlasTextures[0].hideFlags = flags;
        fontAsset.material.hideFlags = flags;
    }

    internal static List<FontAsset> CreateFontAssetOSFallbackList(string[] fallbacksFamilyNames, int pointSize = 90, bool persistent = true)
    {
        List<FontAsset> fallbackList = new List<FontAsset>();

        foreach (var familyName in fallbacksFamilyNames)
        {
            FontAsset? currentFontAsset = CreateFontAssetFromFamilyName(familyName, pointSize, persistent);

            if (currentFontAsset == null)
                continue;

            fallbackList.Add(currentFontAsset);
        }

        return fallbackList;
    }

    internal static FontAsset? CreateFontAssetFromFamilyName(string familyName, int pointSize = 90, bool persistent = true)
    {
        FontAsset? fontAsset = null;

        if (FontEngine.TryGetSystemFontReference(familyName, null, out FontReference fontRef))
            fontAsset = FontAsset.CreateFontAsset(fontRef.filePath, fontRef.faceIndex, pointSize, 9, GlyphRenderMode.DEFAULT, 1024, 1024, AtlasPopulationMode.DynamicOS, true);

        if (fontAsset == null)
            return null;

        SetupFontAssetSettings(fontAsset, persistent);
        fontAsset.InternalDynamicOS = true;

        return fontAsset;
    }
}


