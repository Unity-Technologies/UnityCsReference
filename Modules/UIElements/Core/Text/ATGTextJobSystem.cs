// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using Unity.Scripting.LifecycleManagement;
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Unity.Collections;
using Unity.Jobs;
using Unity.Profiling;
using UnityEngine.TextCore;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements.UIR;
namespace UnityEngine.UIElements;

internal partial class ATGTextJobSystem
{
    class ManagedJobData
    {
        public TextElement textElement;
        public MeshGenerationNode node;
        // We might want to pool textInfo in order to reduce allocations.
        public NativeTextInfo textInfo;
        public bool success;

        public List<Texture2D> atlases = new();
        public List<float> sdfScales = new();
        public List<NativeSlice<Vertex>> vertices = new();
        public List<NativeSlice<ushort>> indices = new();
        public List<GlyphRenderMode> renderModes = new();
        public List<List<List<int>>> textElementIndicesByMesh = new();
        public UIRQuadMap uirQuadMap = new();
        // Key: FontAsset ID
        // Value: Set of missing glyphs (glyphID) for that font asset.
        public Dictionary<EntityId, HashSet<uint>> missingGlyphsPerFontAsset = new();
        public bool hasMissingGlyphs;

        public void Clear()
        {
            textElement = null;
            node = default;
            textInfo = default;
            success = false;
            hasMissingGlyphs = false;

            atlases.Clear();
            sdfScales.Clear();
            vertices.Clear();
            indices.Clear();
            renderModes.Clear();
            uirQuadMap.Clear();

            foreach (var listOfAtlases in textElementIndicesByMesh)
            {
                foreach (var listOfIndices in listOfAtlases)
                {
                    listOfIndices.Clear();
                }
            }

            foreach (var hashSet in missingGlyphsPerFontAsset.Values)
            {
                hashSet.Clear();
            }
        }
    }

    GCHandle textJobDatasHandle;
    List<ManagedJobData> textJobDatas = new List<ManagedJobData>();
    bool hasPendingTextWork;

    [NoAutoStaticsCleanup]
    static readonly UnityEngine.Pool.ObjectPool<ManagedJobData> s_JobDataPool =
       new(() => new ManagedJobData(),   // Creates a new instance with its own collections
           null,                          // No action needed on get
           inst => inst.Clear(),          // On release, just clear the internal data
           null,
           false);

    [NoAutoStaticsCleanup]
    static readonly UnityEngine.Pool.ObjectPool<Dictionary<EntityId, HashSet<uint>>> s_AggregatedMissingGlyphsPool = new(() =>
    {
        var inst = new Dictionary<EntityId, HashSet<uint>>();
        return inst;
    }, null,
        (dict) =>
        {
            foreach (var hashSet in dict.Values)
                hashSet.Clear();
        }, null, false);

    internal MeshGenerationCallback m_GenerateTextJobifiedCallback;
    internal MeshGenerationCallback m_PopulateGlyphsCallback;
    internal MeshGenerationCallback m_AddDrawEntriesCallback;

    static readonly ProfilerMarker k_GenerateTextMarker = new("ATGTextJob.GenerateText");
    static readonly ProfilerMarker k_ATGTextJobMarker = new("ATGTextJob");
    static readonly ProfilerMarker k_PrepareShapingMarker = new("LayoutUpdater.PrepareShaping");

    static readonly bool k_IsMultiThreaded = (bool)Debug.GetDiagnosticSwitch("EnableMultiThreadingForATG").value;

    public ATGTextJobSystem()
    {
        m_GenerateTextJobifiedCallback = GenerateTextJobified;
        m_PopulateGlyphsCallback = PopulateGlyphs;
        m_AddDrawEntriesCallback = AddDrawEntries;
    }


    static bool PrepareTextElementForJobsOnMainThread(TextElement textElement)
    {
        textElement.uitkTextHandle.EnsureIsReadyForJobs();

        if (textElement.PostProcessTextVertices != null)
            textElement.uitkTextHandle.CacheTextGenerationInfoWithEditingState();

        // Password and placeholders do not support rich text
        if (textElement.enableRichText && !textElement.edition.isPassword && !textElement.showPlaceholderText && textElement.textBuffer.length > 0)
        {
            var textSettings = TextUtilities.GetTextSettingsFrom(textElement);
            NativeRichTextAssetRegistry.PreloadAssetsFromTags(textElement.textBuffer, textSettings);
        }

        return true;
    }

    List<TextElement> m_PrepareShapingDataList = new();

    internal struct PrepareShapingJob : IJobFor
    {
        public GCHandle managedJobDataHandle;
        public void Execute(int index)
        {
            var managedJobDatas = (List<TextElement>)managedJobDataHandle.Target;
            TextElement textElement = managedJobDatas[index];
            textElement.uitkTextHandle.ShapeText();

            var tgiPtr = textElement.uitkTextHandle.textGenerationInfo;
            if (tgiPtr != IntPtr.Zero && textElement.layoutNode.UsesMeasure)
                textElement.layoutNode.TextGenerationInfoPtr = tgiPtr;
        }
    }

    // The goal of this method is to prepare the text shaping for all TextElements
    // that will get measured in the following layout pass
    // This is not currently perfectly accurate, but the rest of the system accounts for that.
    // What matters is not elements are picked up in the common case to improve performance
    internal void PrepareShapingBeforeLayout(BaseVisualElementPanel panel)
    {
        // Nothing to do if the layout is not dirty
        if (!panel.visualTree.layoutNode.IsDirty)
            return;

        // Depending on ATG configuration, it's possible that no TextElements have been registered.
        if (!panel.textElementRegistry.IsValueCreated)
            return;

        using var _ = k_PrepareShapingMarker.Auto();

        foreach (TextElement textElement in panel.textElementRegistry.Value)
        {
            // Note about display: none
            // Setting display: none on a LayoutNode will not mark its children dirty
            // This means that we could accidentally pre-shape elements that are not displayed and won't be measured
            // However, there is no direct way to compute this information from a node.
            // We would need a pretraversal of the hierarchy to update "areAncestorsAndSelfDisplayed" before the layout pass
            // However usage of display: none for large hierarchies is usually to hide elements after they were displayed
            // In which case they layoutNode will not be dirty so this code path would not be hit.
            if (textElement.layoutNode.IsDirty)
            {
                if (TextUtilities.IsAdvancedTextEnabledForElement(textElement) // Only advanced text elements need shaping
                    && TextElement.AnySizeAutoOrNone(ref textElement.computedStyle)) // Only elements without fixed width/height get measured
                {
                    if (PrepareTextElementForJobsOnMainThread(textElement))
                        m_PrepareShapingDataList.Add(textElement);
                }
            }
        }
        if (m_PrepareShapingDataList.Count > 0)
        {
            FontAsset.CreateHbFaceIfNeeded();

            var handle = GCHandle.Alloc(m_PrepareShapingDataList);

            var job = new PrepareShapingJob
            {
                managedJobDataHandle = handle
            };

            var jobHandle = job.ScheduleParallelByRef(m_PrepareShapingDataList.Count, 1, default);
            jobHandle.Complete();
            handle.Free();
        }
    }

    internal void SyncAndClearNativeMeasurePointers()
    {

        foreach (var textElement in m_PrepareShapingDataList)
            textElement.layoutNode.TextGenerationInfoPtr = IntPtr.Zero;

        m_PrepareShapingDataList.Clear();
    }

    public void GenerateText(MeshGenerationContext mgc, TextElement textElement)
    {
        mgc.InsertMeshGenerationNode(out var node);

        ManagedJobData managedJobData = s_JobDataPool.Get();
        managedJobData.textElement = textElement;
        managedJobData.node = node;

        textJobDatas.Add(managedJobData);

        if (hasPendingTextWork)
            return;

        hasPendingTextWork = true;
        textJobDatasHandle = GCHandle.Alloc(textJobDatas);

        var mgct = k_IsMultiThreaded ? MeshGenerationCallbackType.Fork : MeshGenerationCallbackType.Work;
        mgc.AddMeshGenerationCallback(m_GenerateTextJobifiedCallback, null, mgct, false);
    }

    internal struct GenerateTextJobData : IJobFor
    {
        public GCHandle managedJobDataHandle;
        [ReadOnly] public TempMeshAllocator alloc;

        public void Execute(int index)
        {
            using (k_GenerateTextMarker.Auto())
            {
                var managedJobDatas = (List<ManagedJobData>)managedJobDataHandle.Target;
                ManagedJobData managedJobData = managedJobDatas[index];
                var ve = managedJobData.textElement;
                (managedJobData.textInfo, managedJobData.success) = ve.uitkTextHandle.UpdateNative();

                managedJobData.hasMissingGlyphs = managedJobData.textElement.uitkTextHandle.HasMissingGlyphs(managedJobData.textInfo, ref managedJobData.missingGlyphsPerFontAsset);

                // No missing glyphs means we do not need to return to main thread before converting to UIR
                if (!managedJobData.hasMissingGlyphs)
                    ProcessAndConvertToUIR(managedJobData, alloc);

            }
        }
    }

    internal struct ConvertToUIRVertexJobData : IJobFor
    {
        public GCHandle managedJobDataHandle;
        [ReadOnly] public TempMeshAllocator alloc;

        public void Execute(int index)
        {
            var managedJobDatas = (List<ManagedJobData>)managedJobDataHandle.Target;
            ManagedJobData managedJobData = managedJobDatas[index];

            if (managedJobData.hasMissingGlyphs)
                ProcessAndConvertToUIR(managedJobData, alloc);
        }
    }

    void GenerateTextJobified(MeshGenerationContext mgc, object _)
    {
        using (k_ATGTextJobMarker.Auto())
        {

            mgc.GetTempMeshAllocator(out var alloc);
            var textJob = new GenerateTextJobData
            {
                managedJobDataHandle = textJobDatasHandle,
                alloc = alloc
            };

            for (int i = textJobDatas.Count - 1; i >= 0; i--)
            {
                var textData = textJobDatas[i];
                var textElement = textData.textElement;
                bool valid = PrepareTextElementForJobsOnMainThread(textElement);
                if (!valid)
                    textJobDatas.RemoveAt(i);
            }

            if (k_IsMultiThreaded)
            {
                var jobHandle = textJob.ScheduleParallelByRef(textJobDatas.Count, 1, default);
                mgc.AddMeshGenerationJob(jobHandle);
                mgc.AddMeshGenerationCallback(m_PopulateGlyphsCallback, null, MeshGenerationCallbackType.Work, true);
            }
            else
            {
                for (int i = 0; i < textJobDatas.Count; i++)
                    textJob.Execute(i);
                mgc.AddMeshGenerationCallback(m_PopulateGlyphsCallback, null, MeshGenerationCallbackType.Work, false);
            }

        }
    }

    [NoAutoStaticsCleanup]
    static readonly List<uint> s_GlyphsToAddBuffer = new List<uint>();
    [NoAutoStaticsCleanup]
    static readonly List<NativeTextInfo> s_TextInfoBuffer = new List<NativeTextInfo>();

    void PopulateGlyphs(MeshGenerationContext mgc, object _)
    {
        Dictionary<EntityId, HashSet<uint>> allUniqueMissingGlyphs = s_AggregatedMissingGlyphsPool.Get();
        bool hasGlyphsToAdd = false;
        bool anyJobNeedsOSFallbackPass = false;
        foreach (var managedJobData in textJobDatas)
        {
            if (!managedJobData.hasMissingGlyphs)
                continue;

            anyJobNeedsOSFallbackPass = true;

            foreach (var pair in managedJobData.missingGlyphsPerFontAsset)
            {
                if (pair.Value.Count == 0)
                    continue;

                hasGlyphsToAdd = true;

                if (!allUniqueMissingGlyphs.TryGetValue(pair.Key, out var unicodeSet))
                {
                    unicodeSet = new HashSet<uint>();
                    allUniqueMissingGlyphs[pair.Key] = unicodeSet;
                }

                unicodeSet.UnionWith(pair.Value);
            }
        }

        bool remappedOSFallbacks = false;
        if (anyJobNeedsOSFallbackPass)
        {
            s_TextInfoBuffer.Clear();
            foreach (var jd in textJobDatas)
                s_TextInfoBuffer.Add(jd.textInfo);
            remappedOSFallbacks = OSFontFallbackResolver.Resolve(s_TextInfoBuffer, allUniqueMissingGlyphs);
        }

        if (!hasGlyphsToAdd && !remappedOSFallbacks)
        {
            s_AggregatedMissingGlyphsPool.Release(allUniqueMissingGlyphs);
            AddDrawEntries(mgc, _);
            return;
        }

        foreach (var entry in allUniqueMissingGlyphs)
        {
            var textAsset = Object.FindObjectFromEntityIdThreadSafe(entry.Key) as TextCore.Text.TextAsset;
            if (textAsset == null || textAsset is not FontAsset fa || entry.Value.Count == 0)
                continue;

            s_GlyphsToAddBuffer.Clear();
            s_GlyphsToAddBuffer.AddRange(entry.Value);

            fa.TryAddGlyphs(s_GlyphsToAddBuffer, populateFontFeatures: false);
        }

        s_AggregatedMissingGlyphsPool.Release(allUniqueMissingGlyphs);
        FontAsset.CreateHbFaceIfNeeded();
        FontAsset.UpdateFontAssetsInUpdateQueue();

        mgc.GetTempMeshAllocator(out var alloc);
        var textJob = new ConvertToUIRVertexJobData
        {
            managedJobDataHandle = textJobDatasHandle,
            alloc = alloc
        };

        JobHandle jobHandle = textJob.ScheduleParallelByRef(textJobDatas.Count, 1, default);
        mgc.AddMeshGenerationJob(jobHandle);
        mgc.AddMeshGenerationCallback(m_AddDrawEntriesCallback, null, MeshGenerationCallbackType.Work, true);
    }

    void AddDrawEntries(MeshGenerationContext mgc, object _)
    {
        foreach (var managedJobData in textJobDatas)
        {
            if (managedJobData.success)
            {
                var drawingRenderData = managedJobData.textElement.nestedRenderData ?? managedJobData.textElement.renderData;
                mgc.Begin(managedJobData.node.GetParentEntry(), managedJobData.textElement, drawingRenderData);
                bool usesPerGlyphTcs = false;
                if (managedJobData.textElement.PostProcessTextVertices != null)
                {
                    var glyphs = new TextElement.GlyphsEnumerable(managedJobData.textElement, managedJobData.vertices, managedJobData.uirQuadMap);
                    var rd = drawingRenderData;
                    var perGlyphTcs = rd?.renderTree?.renderTreeManager?.perGlyphTcs;
                    usesPerGlyphTcs = PerGlyphTextCoreSettings.InvokePostProcessVertices(
                        perGlyphTcs, managedJobData.textElement, rd, managedJobData.vertices, in glyphs);
                }
                else
                {
                    var rd = drawingRenderData;
                    rd?.renderTree?.renderTreeManager?.perGlyphTcs?.Reset(rd);
                }
                mgc.meshGenerator.DrawText(managedJobData.vertices, managedJobData.indices, managedJobData.atlases, managedJobData.renderModes, managedJobData.sdfScales, usesPerGlyphTcs);
                managedJobData.textElement.OnGenerateTextOverNative(mgc);
                managedJobData.textElement.uitkTextHandle.UpdateATGTextEventHandler();
                if (managedJobData.textElement.uitkTextHandle.editingStateNeedsSync)
                    managedJobData.textElement.uitkTextHandle.SyncEditingStateToNative();

                mgc.End();
            }

            s_JobDataPool.Release(managedJobData);
        }

        // get ready for next batch
        textJobDatas.Clear();
        textJobDatasHandle.Free();
        hasPendingTextWork = false;
    }

    static void ProcessAndConvertToUIR(ManagedJobData jobData, TempMeshAllocator alloc)
    {
        TextElement visualElement = jobData.textElement;
        NativeTextInfo textInfo = jobData.textInfo;

        visualElement.uitkTextHandle.ProcessMeshInfos(textInfo, ref jobData.textElementIndicesByMesh);

        List<List<List<int>>> textElementIndicesByMesh = jobData.textElementIndicesByMesh;
        List<Texture2D> atlases = jobData.atlases;
        List<NativeSlice<Vertex>> verticesArray = jobData.vertices;
        List<NativeSlice<ushort>> indicesArray = jobData.indices;
        List<GlyphRenderMode> renderModes = jobData.renderModes;
        List<float> sdfScales = jobData.sdfScales;
        UIRQuadMap uirQuadMap = visualElement.PostProcessTextVertices != null ? jobData.uirQuadMap : null;

        float inverseScale = 1.0f / visualElement.scaledPixelsPerPoint;
        int meshInfoIndex = 0;

        // If multiple colors are required (e.g., color tags or gradient tags are used), then ignore the
        // dynamic-color hint since we cannot store multiple colors for a given text element.
        bool hasMultipleColors = textInfo.hasMultipleColors;
        var drawingRenderData = visualElement.nestedRenderData ?? visualElement.renderData;
        if (hasMultipleColors)
            drawingRenderData.flags |= RenderDataFlags.IsIgnoringDynamicColorHint;
        else
            drawingRenderData.flags &= ~RenderDataFlags.IsIgnoringDynamicColorHint;

        Span<ATGMeshInfo> meshInfos = textInfo.meshInfos;
        for (int i = 0; i < meshInfos.Length; i++)
        {
            int atlasCount = 0;
            ATGMeshInfo meshInfo = meshInfos[i];

            uirQuadMap?.BeginMesh(meshInfo.textElementInfos.Length);

            FontAsset fa = null;
            SpriteAsset sa = null;
            var textAsset = Object.FindObjectFromEntityIdThreadSafe(meshInfo.textAssetId) as TextCore.Text.TextAsset;
            if (textAsset == null)
                continue;
            bool isSprite = false;
            if (textAsset is FontAsset)
            {
                fa = textAsset as FontAsset;
                atlasCount = fa.atlasTextures.Length;
            }
            else
            {
                isSprite = true;
                sa = textAsset as SpriteAsset;
                atlasCount = 1;
            }

            //Debug.Assert((meshInfo.textElementInfos.Length & 0b11) == 0); // Quads only
            int verticesPerAlloc = (int)(UIRenderDevice.maxVerticesPerPage & ~3); // Round down to multiple of 4

            bool isColorFont = !isSprite && (fa.atlasRenderMode == GlyphRenderMode.COLOR || fa.atlasRenderMode == GlyphRenderMode.COLOR_HINTED);
            float regularWeight = isSprite ? 0.0f : fa.regularStyleWeight;
            Span<NativeTextElementInfo> textElementInfosSpan = meshInfo.textElementInfos;

            for (int j = 0; j < atlasCount; ++j)
            {
                var textElementInfoInAtlas = textElementIndicesByMesh[meshInfoIndex][j];
                int remainingVertexCount = textElementInfoInAtlas.Count * 4;
                int vSrc = 0;
                while (remainingVertexCount > 0)
                {
                    int vertexCount = Mathf.Min(remainingVertexCount, verticesPerAlloc);
                    int quadCount = vertexCount >> 2;
                    int indexCount = quadCount * 6;

                    if (isSprite)
                    {
                        atlases.Add((Texture2D)sa.spriteSheet);
                        renderModes.Add(GlyphRenderMode.COLOR);
                    }
                    else
                    {
                        atlases.Add(fa.atlasTextures[j]);
                        renderModes.Add(fa.atlasRenderMode);
                    }


                    float sdfScale = 0;
                    if (!isSprite && !TextGeneratorUtilities.IsBitmapRendering(renderModes[^1]))
                        sdfScale = fa.atlasPadding + 1;
                    sdfScales.Add(sdfScale);

                    bool hasGradientScale = !isSprite && fa.atlasRenderMode != GlyphRenderMode.SMOOTH && fa.atlasRenderMode != GlyphRenderMode.COLOR;
                    bool isDynamicColor = visualElement.PostProcessTextVertices == null && !hasMultipleColors && (RenderEvents.NeedsColorID(visualElement) || (hasGradientScale && RenderEvents.NeedsTextCoreSettings(visualElement)));

                    alloc.AllocateTempMesh(vertexCount, indexCount, out var vertices, out var indices);

                    UIRUtility.ConvertSlicesToSpans(vertices, indices, out var vertexSpan, out var indexSpan);

                    var pos = (visualElement).contentRect.min;
                    for (int vDst = 0, k = 0; vDst < vertexCount; vDst += 4, vSrc += 1, k += 6)
                    {
                        int teiIndex = textElementInfoInAtlas[vSrc];
                        ref var tei = ref textElementInfosSpan[teiIndex]; // by ref: the struct is 4 vertices wide

                        uirQuadMap?.Record(teiIndex, verticesArray.Count, vDst);

                        MeshGenerator.ConvertTextVertexToUIRVertex(out vertexSpan[vDst + 0], ref tei.bottomLeft, pos, inverseScale, isDynamicColor, isColorFont, regularWeight: regularWeight);
                        MeshGenerator.ConvertTextVertexToUIRVertex(out vertexSpan[vDst + 1], ref tei.topLeft, pos, inverseScale, isDynamicColor, isColorFont, regularWeight: regularWeight);
                        MeshGenerator.ConvertTextVertexToUIRVertex(out vertexSpan[vDst + 2], ref tei.topRight, pos, inverseScale, isDynamicColor, isColorFont, regularWeight: regularWeight);
                        MeshGenerator.ConvertTextVertexToUIRVertex(out vertexSpan[vDst + 3], ref tei.bottomRight, pos, inverseScale, isDynamicColor, isColorFont, regularWeight: regularWeight);

                        indexSpan[k + 0] = (ushort)(vDst + 0);
                        indexSpan[k + 1] = (ushort)(vDst + 1);
                        indexSpan[k + 2] = (ushort)(vDst + 2);
                        indexSpan[k + 3] = (ushort)(vDst + 2);
                        indexSpan[k + 4] = (ushort)(vDst + 3);
                        indexSpan[k + 5] = (ushort)(vDst + 0);
                    }

                    verticesArray.Add(vertices);
                    indicesArray.Add(indices);

                    remainingVertexCount -= vertexCount;
                }
                Debug.Assert(remainingVertexCount == 0);
            }
            meshInfoIndex++;
        }
    }
}
