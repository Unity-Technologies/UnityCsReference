// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace UnityEngine.UIElements.UIR
{
    static partial class BackdropFilterHelper
    {
        // The editor window's sampleable back buffer (the GUIView aux RT) and its content row order
        // (isTopOrigin: texel row 0 is the top of the window; platform windowing convention).
        [AutoStaticsCleanupOnCodeReload] // delegate into editor code; RetainedMode's cctor re-registers it after reload
        // Installed by RetainedMode.Initialize(), which runs on every code load, so the slot cleared by
        // cleanup is wired again before any editor UI uses it.
        [IgnoreForUAL0015("Editor IoC slot reinstalled on every code load by RetainedMode.Initialize()")]
        public static System.Func<(RenderTexture texture, bool isTopOrigin)> editorWindowBackdropSource { private get; set; }

        [NoAutoStaticsCleanup] // persist the cached texture; nulling it would orphan the native HideAndDontSave object
        static Texture2D s_EmptyBackdrop;
        // Bound when a capture is skipped: the recorded mesh still samples the TextureId, and an unbound
        // dynamic id resolves to null, which leaves whatever was bound before showing through.
        static Texture2D emptyBackdrop
        {
            get
            {
                if (s_EmptyBackdrop == null)
                {
                    s_EmptyBackdrop = new Texture2D(1, 1, TextureFormat.ARGB32, false);
                    s_EmptyBackdrop.hideFlags = HideFlags.HideAndDontSave;
                    s_EmptyBackdrop.SetPixel(0, 0, Color.clear);
                    s_EmptyBackdrop.Apply();
                }
                return s_EmptyBackdrop;
            }
        }

        // On force-gamma panels the chain runs on raw gamma values and the backdrop quad samples its output unconverted.
        static RenderTextureReadWrite GetColorSpace(bool chainRunsInGamma)
        {
            // Linear chain -> sRGB temps: the sRGB backdrop source decodes on sample and the sRGB target encodes
            // once on store. Raw temps here double-encoded on the sRGB game-view target (the backdrop-filter wash).
            return chainRunsInGamma ? RenderTextureReadWrite.Linear : RenderTextureReadWrite.Default;
        }

        // Reserves the TextureId. The actual GPU texture is bound to it later, during command
        // execution by GenerateBackdropFilterTexture.
        public static void AllocBackdropFilterTextureId(RenderTreeManager renderTreeManager, RenderData owner)
        {
            if (owner.hasBackdropFilterAllocated)
                return;

            // The registry can be full; raising the flag on a failed alloc would make SyncBackdropFilterState
            // count and register an element that has no texture.
            TextureId textureId = renderTreeManager.textureRegistry.AllocAndAcquireDynamic();
            if (!textureId.IsValid())
                return;

            renderTreeManager.GetOrAddExtraData(owner).backdropFilterTextureId = textureId;
            owner.flags |= RenderDataFlags.HasBackdropFilter;
        }

        // Releases the TextureId and any pooled temporary RT. Safe to call when no resources are held.
        public static void ReleaseBackdropFilterResources(RenderTreeManager renderTreeManager, RenderData owner)
        {
            if (owner.hasExtraData)
            {
                ExtraRenderData extraData = renderTreeManager.GetExtraData(owner);

                if (owner.hasBackdropFilterAllocated)
                {
                    renderTreeManager.textureRegistry.Release(extraData.backdropFilterTextureId);
                    if (extraData.backdropFilterTemporaryTexture != null)
                        RenderTexture.ReleaseTemporary(extraData.backdropFilterTemporaryTexture);

                    extraData.backdropFilterTextureId = TextureId.invalid;
                    extraData.backdropFilterTemporaryTexture = null;
                    extraData.backdropFilterRecordedRect = Rect.zero;
                    owner.flags &= ~RenderDataFlags.HasBackdropFilter;
                }

                // Idempotent, so FreeExtraData may repeat it
                extraData.backdropFilterParameters.Release(renderTreeManager);
            }
        }

        static void BindEmptyBackdrop(TextureRegistry textureRegistry, ExtraRenderData extraData)
        {
            textureRegistry.UpdateDynamic(extraData.backdropFilterTextureId, emptyBackdrop);
            if (extraData.backdropFilterTemporaryTexture != null)
            {
                RenderTexture.ReleaseTemporary(extraData.backdropFilterTemporaryTexture);
                extraData.backdropFilterTemporaryTexture = null;
            }
        }

        // A nested tree rendered above the panel's density magnifies the capture by that factor too
        static Vector2 IncludeTreeDensity(VisualElement ve, RenderData owner, Vector2 contentScale)
        {
            float panelPixelsPerPoint = ve.scaledPixelsPerPoint;
            if (panelPixelsPerPoint <= 0)
                return contentScale;
            Vector2 treePixelsPerPoint = FilterHelper.GetRenderTreePixelsPerPoint(owner.renderTree, panelPixelsPerPoint);
            return Vector2.Scale(contentScale, treePixelsPerPoint / panelPixelsPerPoint);
        }

        // Scale of the element relative to its render tree root. The backdrop is captured
        // post-transform, so point-based filter parameters (blur sigma, shadow offsets, capture
        // margins) must scale by this on top of the DPI factor. Not the full world scale: a nested
        // tree's compositing transform re-applies the outer scale to the filtered output.
        static Vector2 ComputeContentScale(RenderData owner)
        {
            UIRUtility.ComputeMatrixRelativeToRenderTree(owner, out Matrix4x4 m);
            return UIRUtility.GetAxisScale(in m);
        }

        // In the owner's render tree points, the area a nested tree's capture starts from
        static Rect ComputeBoundsInRenderTree(RenderData owner, out Vector2 contentScale)
        {
            UIRUtility.ComputeMatrixRelativeToRenderTree(owner, out Matrix4x4 elementToTree);
            contentScale = UIRUtility.GetAxisScale(in elementToTree);
            return VisualElement.CalculateConservativeRect(ref elementToTree, new Rect(Vector2.zero, owner.owner.layoutSize));
        }

        // In the owner's render tree points: its bounds, what its capture copies, and how far past any point its chain reads within that capture
        public static void ComputeReadGeometryInRenderTree(RenderData owner, out Rect bounds, out Rect capture, out float reach)
        {
            var filters = owner.owner.computedStyle.backdropFilter;
            bounds = ComputeBoundsInRenderTree(owner, out Vector2 contentScale);
            capture = UIRUtility.InflateByMargins(bounds, FilterHelper.ComputeBackdropCaptureReadMargins(filters), contentScale);

            var margins = FilterHelper.ComputeChainReadMargins(filters);
            float maxMargin = Mathf.Max(Mathf.Max(margins.left, margins.right), Mathf.Max(margins.top, margins.bottom));

            // A downscaled blur also samples a bilinear footprint, which ComputeDownscaleShift keeps within one sigma
            maxMargin += ComputeMaxChainSigma(filters);

            // Sigma scales per element axis while the capture blurs along the tree's axes, so the larger scale bounds both
            reach = maxMargin * Mathf.Max(contentScale.x, contentScale.y);
        }

        // Smallest per-pass sigma worth downsampling for; below it the kernel is already cheap.
        const float k_MinChainSigma = 2f;

        // Largest built-in sigma in the chain, in points. Custom filters contribute nothing: their
        // cost is unknown, so they never trigger downscaling and always run at full resolution.
        public static float ComputeMaxChainSigma(System.ReadOnlySpan<UnmanagedFilterFunction> filters, bool includeDropShadow = true)
        {
            float maxSigma = 0f;
            for (int i = 0; i < filters.Length; i++)
            {
                var filterFunc = ((FilterFunction)filters[i]).GetClampedToDefinition();
                if (filterFunc.type == FilterFunctionType.Blur && filterFunc.parameterCount > 0)
                    maxSigma = Mathf.Max(maxSigma, filterFunc.parameters[0].floatValue);
                else if (includeDropShadow && filterFunc.type == FilterFunctionType.DropShadow && filterFunc.parameterCount > 2)
                    maxSigma = Mathf.Max(maxSigma, filterFunc.parameters[2].floatValue);
            }
            return maxSigma;
        }

        // Number of 2x downscale steps the filter chain runs at, keeping the kernel cost bounded when
        // the content scale grows (blur(img downscaled by k, sigma/k) upscaled ~= blur(img, sigma)).
        // Power of two so the update and render phases compute the exact same factor. Bounded by the
        // content scale (0 at scale <= 1, so unscaled rendering stays bit-identical; never below
        // authored resolution) and by the chain's largest sigma (a chain without a built-in blur,
        // e.g. tint-only, must stay crisp).
        public static int ComputeDownscaleShift(System.ReadOnlySpan<UnmanagedFilterFunction> filters, Vector2 contentScale, float scaledPixelsPerPoint)
        {
            return ComputeDownscaleShift(ComputeMaxChainSigma(filters), contentScale, scaledPixelsPerPoint);
        }

        public static int ComputeDownscaleShift(float maxSigma, Vector2 contentScale, float scaledPixelsPerPoint)
        {
            float minScale = Mathf.Min(contentScale.x, contentScale.y);
            if (minScale <= 1f)
                return 0;

            float sigmaDevice = maxSigma * scaledPixelsPerPoint * Mathf.Sqrt(contentScale.x * contentScale.y);
            float budget = Mathf.Min(minScale, sigmaDevice / k_MinChainSigma);
            if (budget <= 1f)
                return 0;

            return Mathf.FloorToInt(Mathf.Log(budget, 2f));
        }

        // Update-phase entry point: writes the chain's parameters while no render target is bound.
        public static void InvokeBackdropFilterCallbacks(RenderTreeManager renderTreeManager, RenderData owner)
        {
            VisualElement ve = owner.owner;
            if (ve == null)
                return;

            var backdropFilters = ve.computedStyle.backdropFilter;
            if (backdropFilters.Length == 0)
                return;

            int passCount = FilterHelper.CountFilterChainPasses(backdropFilters, out bool hasSettingsCallback);
            if (passCount == 0)
            {
                // Zero-pass chains still capture/blit the backdrop, so release only the parameters, not the texture.
                if (owner.hasExtraData)
                    renderTreeManager.GetExtraData(owner).backdropFilterParameters.Release(renderTreeManager);
                return;
            }

            // A callback removing its own element frees the extra data mid-walk; keep local references.
            ref var chain = ref renderTreeManager.GetOrAddExtraData(owner).backdropFilterParameters;
            chain.Prepare(renderTreeManager, passCount, hasSettingsCallback);
            var blocks = chain.blocks;
            var parameterValues = chain.values;

            bool readsGamma = renderTreeManager.filtersReadGamma;

            // Per-axis so a non-uniform content scale keeps drop-shadow offsets and per-pass blur
            // sigmas on the right axis; the downscale shift divides out what the chain will not
            // render at (see ComputeDownscaleShift).
            Vector2 contentScale = IncludeTreeDensity(ve, owner, ComputeContentScale(owner));
            int downscaleShift = ComputeDownscaleShift(backdropFilters, contentScale, ve.scaledPixelsPerPoint);
            Vector2 pixelsPerPoint = contentScale * (ve.scaledPixelsPerPoint / (1 << downscaleShift));

            // Backdrop-filter preserves the color space across the chain, so every pass writes what it reads.
            FilterHelper.InvokeFilterCallbacks(
                backdropFilters,
                blocks,
                readsGamma: readsGamma,
                writesGamma: readsGamma,
                lastPassWritesGamma: readsGamma,
                pixelsPerPoint,
                parameterValues);
        }

        // Recomputed every mesh-record pass: the UV corners depend on the world transform. Returns false
        // when there is nothing to capture, in which case the caller must not record a backdrop mesh.
        public static bool UpdateBackdropFilterUVCorners(VisualElement ve, RenderData owner, ExtraRenderData extraData)
        {
            Rect recordedRect = ve.worldBound;
            if (recordedRect.width <= UIRUtility.k_Epsilon || recordedRect.height <= UIRUtility.k_Epsilon)
                return false;

            // The output texture spans this rect, so a zoomed element's world rect can exceed
            // maxRenderTextureSize (UUM-149927). Only then fall back to the ancestor clip: the recorded rect
            // sets the texel grid and the UV normalization, so clipping it unconditionally shifts the output of
            // every clipped element by up to a pixel, and the capture is clamped to that clip regardless.
            float scale = ve.scaledPixelsPerPoint;
            int maxSize = SystemInfo.maxRenderTextureSize;
            if (recordedRect.width * scale > maxSize || recordedRect.height * scale > maxSize)
            {
                // A nested tree's clippingRect is in the tree root's space rather than this rect's, so it
                // cannot bound it.
                if (owner.renderTree.rootRenderData.isNestedRenderTreeRoot)
                    return false;

                recordedRect = RenderData.IntersectClipRects(recordedRect, owner.clippingRect);
                if (recordedRect.width <= UIRUtility.k_Epsilon || recordedRect.height <= UIRUtility.k_Epsilon)
                    return false;

                // clippingRect falls back to k_UnlimitedRect for an element with no panel, so still check.
                if (recordedRect.width * scale > maxSize || recordedRect.height * scale > maxSize)
                    return false;
            }

            extraData.backdropFilterRecordedRect = recordedRect;
            ComputeBackdropFilterUVCorners(ve, recordedRect, extraData);
            return true;
        }

        // Maps each local corner to world space, then to a UV within the recorded rect (handles rotation).
        static void ComputeBackdropFilterUVCorners(VisualElement ve, Rect recordedRect, ExtraRenderData extraData)
        {
            var veSize = ve.layoutSize;
            Matrix4x4 worldTransform = ve.worldTransform;

            // UV = (worldPos - recordedRect.min) / size. V is flipped: screen Y is down, texture V=0 is bottom.
            float invWidth = recordedRect.width > UIRUtility.k_Epsilon ? 1f / recordedRect.width : 0f;
            float invHeight = recordedRect.height > UIRUtility.k_Epsilon ? 1f / recordedRect.height : 0f;

            // Maps a local corner to world space, then to its UV within the rect. Local function called
            // directly, so the capture of worldTransform/recordedRect/inv* allocates nothing.
            Vector2 CornerUV(float localX, float localY)
            {
                Vector3 world = worldTransform.MultiplyPoint3x4(new Vector3(localX, localY, 0));
                return new Vector2(
                    (world.x - recordedRect.x) * invWidth,
                    1f - (world.y - recordedRect.y) * invHeight);
            }

            // Local corners: BL(0,h), TL(0,0), TR(w,0), BR(w,h)
            extraData.backdropFilterUVBottomLeft = CornerUV(0, veSize.y);
            extraData.backdropFilterUVTopLeft = CornerUV(0, 0);
            extraData.backdropFilterUVTopRight = CornerUV(veSize.x, 0);
            extraData.backdropFilterUVBottomRight = CornerUV(veSize.x, veSize.y);
        }

        // Captures the backdrop region, applies filters, and binds the result to the (pre-allocated) TextureId.
        // The output RenderTexture is stored in the backdrop state and released next frame.
        public static void GenerateBackdropFilterTexture(DrawParams drawParams, VisualElement ve, RenderData owner)
        {
            RenderTreeManager renderTreeManager = owner.renderTree.renderTreeManager;
            var textureRegistry = renderTreeManager.textureRegistry;

            // The TextureId should already be allocated during mesh generation
            if (!owner.hasBackdropFilterAllocated)
                return;

            ExtraRenderData extraData = renderTreeManager.GetExtraData(owner);

            Rect recordedRect = extraData.backdropFilterRecordedRect;
            if (recordedRect.width <= UIRUtility.k_Epsilon || recordedRect.height <= UIRUtility.k_Epsilon)
                return;

            // A render tree backed by a nested RT projects in the tree root's space, not panel space,
            // so it needs a different rect-to-pixel mapping (below).
            bool isNestedRT = owner.renderTree.rootRenderData.isNestedRenderTreeRoot;

            // In editor windows the "back buffer" is GUIView's sampleable aux RT (RenderTexture.active is null there).
            RenderTexture source = RenderTexture.active;
            bool sourceIsAuxBackBuffer = false;
            bool auxIsTopOrigin = false;
            if (source == null && ve.panel.contextType == ContextType.Editor)
            {
                (source, auxIsTopOrigin) = editorWindowBackdropSource?.Invoke() ?? default;
                sourceIsAuxBackBuffer = source != null;
            }
            // No sampleable target (e.g. an overlay drawn straight to the back buffer): render as if unfiltered.
            if (source == null)
            {
                BindEmptyBackdrop(textureRegistry, extraData);
                return;
            }

            Debug.Assert(!(isNestedRT && sourceIsAuxBackBuffer), "A nested render tree keeps RenderTexture.active non-null, so the aux back buffer is never its source.");

            // Single source of truth for the capture's row order: every rect below (inflation sides,
            // crop placement) must agree on it.
            bool topOriginRows = sourceIsAuxBackBuffer && auxIsTopOrigin;

            // Read margins (points, CSS sides): the capture is inflated only for passes that need real
            // neighborhood content (drop-shadow), so offset shadows stay exact. Blur kernels instead read
            // edge-clamped samples, matching how browsers clamp the backdrop at the element bounds.
            // InflateCapture maps the CSS sides onto the capture's row order.
            var chainMargins = FilterHelper.ComputeBackdropCaptureReadMargins(ve.computedStyle.backdropFilter);

            Rect drawBounds = drawParams.drawBounds;
            RectInt activeViewport = Utility.GetActiveViewport();
            float scaleX = drawParams.pixelScale.x;
            float scaleY = drawParams.pixelScale.y;

            RectInt pixelRect;
            RectInt captureRect;
            Vector2 contentScale;
            if (!isNestedRT)
            {
                pixelRect = RenderChainCommand.RectPointsToPixels(recordedRect, drawBounds.min, scaleX, scaleY, activeViewport);
                if (pixelRect.width <= 0 || pixelRect.height <= 0)
                    return;

                // Clamp to the ancestor clip in the capture's own space: clippingRect (panel space, covers overflow:hidden)
                // for a normal element, but the scissor for a filtered element captured in a nested tree (UI-5094).
                Rect clipRect = object.ReferenceEquals(owner, ve.renderData) ? owner.clippingRect : drawParams.scissor.Peek();
                RectInt clipRectInt = RenderChainCommand.RectPointsToPixels(clipRect, drawBounds.min, scaleX, scaleY, activeViewport);

                // A top-origin aux RT needs the bottom-origin rects reflected about the full source
                // height (not the viewport) into raw-row space; bottom-origin rows already match.
                if (topOriginRows)
                {
                    pixelRect.y = source.height - pixelRect.y - pixelRect.height;
                    clipRectInt.y = source.height - clipRectInt.y - clipRectInt.height;
                }

                captureRect = pixelRect;
                contentScale = ComputeContentScale(owner);
                InflateCapture(ref captureRect, chainMargins, topOriginRows,
                    scaleX * contentScale.x, scaleY * contentScale.y);

                if (!ClampCapture(ref captureRect, clipRectInt))
                    return;
            }
            else
            {
                // Nested render texture: remap the element's local rect into the nested tree root's
                // space and through the active viewport. The ancestor scissor is clamped below in that same space.
                Rect treeBound = ComputeBoundsInRenderTree(owner, out contentScale);
                if (treeBound.width <= UIRUtility.k_Epsilon || treeBound.height <= UIRUtility.k_Epsilon)
                    return;

                pixelRect = RenderChainCommand.RectPointsToPixels(treeBound, drawBounds.min, scaleX, scaleY, activeViewport);
                if (pixelRect.width <= 0 || pixelRect.height <= 0)
                    return;

                captureRect = pixelRect;
                InflateCapture(ref captureRect, chainMargins, topOriginRows,
                    scaleX * contentScale.x, scaleY * contentScale.y);

                // Clamp to the ancestor scissor, mapped through the same nested projection as pixelRect. The scissor
                // stack holds the correct tree-root-space clip here; owner.clippingRect would be the panel rect (UI-5094).
                Rect scissorRect = drawParams.scissor.Peek();
                RectInt scissorRectInt = RenderChainCommand.RectPointsToPixels(scissorRect, drawBounds.min, scaleX, scaleY, activeViewport);

                if (!ClampCapture(ref captureRect, scissorRectInt))
                    return;
            }

            // Last resort: a nested tree projects through the active viewport, a scale the bound applied when
            // the rect was recorded cannot account for. Skipping beats a failed allocation, but the recorded
            // mesh still draws this TextureId, so wipe last frame's RT or it shows as a stale, mis-scaled backdrop.
            int maxRenderTextureSize = SystemInfo.maxRenderTextureSize;
            if (pixelRect.width > maxRenderTextureSize || pixelRect.height > maxRenderTextureSize)
            {
                if (extraData.backdropFilterTemporaryTexture != null)
                {
                    RenderTexture oldRT = RenderTexture.active;
                    RenderTexture.active = extraData.backdropFilterTemporaryTexture;
                    GL.Clear(false, true, Color.clear);
                    RenderTexture.active = oldRT;
                }
                else
                    textureRegistry.UpdateDynamic(extraData.backdropFilterTextureId, emptyBackdrop);

                return;
            }

            // Clamp to source bounds; the recorded rect can extend past the RT (custom Camera.rect, split-screen),
            // which would make the CopyRegion below throw on out-of-range coords.
            if (!ClampCapture(ref captureRect, new RectInt(0, 0, source.width, source.height)))
                return;

            RenderTextureReadWrite colorSpace = GetColorSpace(renderTreeManager.filtersReadGamma);

            // Release only after UpdateDynamic rebinds the TextureId below; releasing now could let the
            // GetTemporary calls recycle this RT while it's still bound.
            RenderTexture previousFrameRT = extraData.backdropFilterTemporaryTexture;

            RenderTexture backdrop = CaptureBackdrop(source, captureRect, colorSpace, CanLowerAlpha(ve.computedStyle.backdropFilter));
            if (backdrop == null)
                return;

            // Flip a top-origin aux capture to bottom-origin. Under force-gamma it holds gamma values, so 8 bits are enough.
            if (sourceIsAuxBackBuffer)
            {
                RenderTextureFormat normalizedFormat = renderTreeManager.forceGammaRendering ? RenderTextureFormat.ARGB32 : backdrop.format;
                RenderTexture normalized = RenderTexture.GetTemporary(backdrop.width, backdrop.height, 0, normalizedFormat, colorSpace);
                normalized.filterMode = FilterMode.Bilinear;

                // Not Graphics.Blit: it clobbers the projection matrix mid-EvaluateChain.
                UIRUtility.Resample(backdrop, auxIsTopOrigin ? new Rect(0, 1, 1, -1) : new Rect(0, 0, 1, 1), normalized, gammaToLinear: false);

                RenderTexture.ReleaseTemporary(backdrop);
                backdrop = normalized;
            }

            // Run the chain on a downscaled capture when the content scale allows it; the update phase
            // divided the callbacks' sigma/offsets by the same power of two, so the visual result only
            // changes by the resampling. Stepped by 2x so each bilinear tap is a proper prefilter.
            int downscaleShift = ComputeDownscaleShift(ve.computedStyle.backdropFilter, IncludeTreeDensity(ve, owner, contentScale), ve.scaledPixelsPerPoint);
            if (downscaleShift > 0)
            {
                for (int i = 0; i < downscaleShift; i++)
                {
                    RenderTexture half = RenderTexture.GetTemporary(
                        Mathf.Max(1, (backdrop.width + 1) >> 1),
                        Mathf.Max(1, (backdrop.height + 1) >> 1),
                        0, backdrop.format, colorSpace);
                    half.filterMode = FilterMode.Bilinear;
                    UIRUtility.Resample(backdrop, new Rect(0, 0, 1, 1), half, gammaToLinear: false);
                    RenderTexture.ReleaseTemporary(backdrop);
                    backdrop = half;
                }
            }

            // Filtered alpha = captured coverage scaled by the filter chain (tint/opacity alpha<1 -> translucent,
            // empty capture -> transparent), so compositing premultiplied-over matches the runtime's backdrop opacity.
            RenderTexture filtered = ApplyBackdropFilters(backdrop, ve, owner, colorSpace);

            // Stretch the chain output back to capture resolution so the crop/copy below stays in
            // source pixels; bilinear upscaling of blurred content is visually lossless.
            if (downscaleShift > 0)
            {
                RenderTexture upscaled = RenderTexture.GetTemporary(captureRect.width, captureRect.height, 0, filtered.format, colorSpace);
                upscaled.filterMode = FilterMode.Bilinear;
                UIRUtility.Resample(filtered, new Rect(0, 0, 1, 1), upscaled, gammaToLinear: false);
                if (filtered != backdrop)
                    RenderTexture.ReleaseTemporary(filtered);
                RenderTexture.ReleaseTemporary(backdrop);
                backdrop = upscaled;
                filtered = upscaled;
            }

            void ReleaseCaptures()
            {
                if (filtered != backdrop)
                    RenderTexture.ReleaseTemporary(filtered);
                RenderTexture.ReleaseTemporary(backdrop);
            }

            // Crop the (margin-inflated) filtered capture back to the element rect.
            RectInt innerRect = captureRect;
            if (!ClampCapture(ref innerRect, pixelRect))
            {
                ReleaseCaptures();
                return;
            }

            // Output is the element's full pixel rect; the capture is blitted into its matching sub-rect.
            RenderTexture outputTexture = RenderTexture.GetTemporary(
                pixelRect.width,
                pixelRect.height,
                0,
                filtered.format, // Match filtered so the CopyRegion in BlitToTarget is format-compatible.
                colorSpace
            );
            outputTexture.filterMode = FilterMode.Bilinear;
            // The texture spans the clipped rect while the mesh spans the whole element, so the recorded UVs
            // leave [0,1]; pooled RTs default to Repeat, which would sample the opposite edge at a clipped one.
            outputTexture.wrapMode = TextureWrapMode.Clamp;

            var srcOffset = new Vector2Int(innerRect.xMin - captureRect.xMin, innerRect.yMin - captureRect.yMin);
            int destX = innerRect.xMin - pixelRect.xMin;
            // Top-origin rects place the sub-rect from the top; bottom-origin rects from the bottom.
            int destY = topOriginRows
                ? pixelRect.yMax - innerRect.yMax
                : innerRect.yMin - pixelRect.yMin;
            BlitToTarget(filtered, outputTexture, new RectInt(destX, destY, innerRect.width, innerRect.height), srcOffset);

            textureRegistry.UpdateDynamic(extraData.backdropFilterTextureId, outputTexture);
            extraData.backdropFilterTemporaryTexture = outputTexture;

            // Now safe to release the previous frame's RT: the TextureId no longer references it.
            if (previousFrameRT != null)
                RenderTexture.ReleaseTemporary(previousFrameRT);

            ReleaseCaptures();
        }

        // Intersects captureRect with bounds (true rectangular intersection); returns false when the result is
        // empty. Note: RectInt.ClampToBounds is NOT equivalent -- it repositions the rect into bounds instead of
        // intersecting, so a fully-outside rect would yield a bogus in-bounds rect rather than an empty one.
        static bool ClampCapture(ref RectInt captureRect, RectInt bounds)
        {
            captureRect.xMin = Mathf.Max(captureRect.xMin, bounds.xMin);
            captureRect.yMin = Mathf.Max(captureRect.yMin, bounds.yMin);
            captureRect.xMax = Mathf.Min(captureRect.xMax, bounds.xMax);
            captureRect.yMax = Mathf.Min(captureRect.yMax, bounds.yMax);
            return captureRect.width > 0 && captureRect.height > 0;
        }

        // Margins are in CSS sides (points): CSS top is the yMax side of a bottom-origin rect;
        // top-origin rows swap the vertical mapping.
        static void InflateCapture(ref RectInt captureRect, in PostProcessingMargins margins, bool topOriginRows, float scaleX, float scaleY)
        {
            float yMinSide = topOriginRows ? margins.top : margins.bottom;
            float yMaxSide = topOriginRows ? margins.bottom : margins.top;
            captureRect.xMin -= Mathf.CeilToInt(margins.left * scaleX);
            captureRect.xMax += Mathf.CeilToInt(margins.right * scaleX);
            captureRect.yMin -= Mathf.CeilToInt(yMinSide * scaleY);
            captureRect.yMax += Mathf.CeilToInt(yMaxSide * scaleY);
        }

        static void BlitToTarget(RenderTexture source, RenderTexture target, RectInt destRect, Vector2Int srcOffset)
        {
            // The GetTemporary above can hand back a buffer holding a previous frame's backdrop, and the
            // CopyRegion below only overwrites destRect (a clipped capture leaves a margin), so wipe stale
            // pooled content first -- unless the copy fully covers the target, where the clear is redundant.
            bool fullyCovered = destRect.x == 0 && destRect.y == 0
                && destRect.width == target.width && destRect.height == target.height;
            if (!fullyCovered)
            {
                RenderTexture oldRT = RenderTexture.active;
                RenderTexture.active = target;
                GL.Clear(false, true, Color.clear);
                RenderTexture.active = oldRT;
            }

            // Verbatim copy, NOT an alpha-blend: `filtered` is already premultiplied, so alpha-blending it would
            // re-multiply by alpha (double premultiply -> darkened backdrop). CopyRegion overwrites exactly.
            // srcOffset selects the element sub-rect out of the margin-inflated capture.
            UIRUtility.CopyRegion(source, new RectInt(srcOffset.x, srcOffset.y, destRect.width, destRect.height),
                target, new Vector2Int(destRect.x, destRect.y));
        }

        static RenderTexture CaptureBackdrop(RenderTexture source, RectInt region, RenderTextureReadWrite colorSpace, bool chainCanLowerAlpha)
        {
            if (region.width <= 0 || region.height <= 0)
                return null;

            // The chain and output inherit the capture format, so it must hold the filters' alpha at full precision.
            bool copyable = !chainCanLowerAlpha || HasFullAlpha(source.graphicsFormat);
            RenderTexture backdrop = RenderTexture.GetTemporary(
                region.width,
                region.height,
                0,  // No depth buffer needed
                copyable ? source.format : RenderTextureFormat.ARGBHalf,
                colorSpace
            );

            backdrop.filterMode = FilterMode.Bilinear;

            if (copyable)
            {
                // 1:1 texel copy; avoids DrawTexture's alpha-blend and sub-pixel drift. Bottom-left origin pixels.
                UIRUtility.CopyRegion(source, region, backdrop, Vector2Int.zero);
            }
            else
            {
                RenderTexture drawSource = source;
                RectInt drawRegion = region;
                if (source.dimension != TextureDimension.Tex2D)
                {
                    // A 2D draw cannot sample an array slice, so copy the region out first.
                    drawSource = RenderTexture.GetTemporary(region.width, region.height, 0, source.graphicsFormat);
                    Graphics.CopyTexture(source, 0, 0, region.xMin, region.yMin, region.width, region.height,
                                         drawSource, 0, 0, 0, 0);
                    drawRegion = new RectInt(0, 0, region.width, region.height);
                }

                // CopyTexture cannot change format; a 1:1 draw samples each source texel center once.
                var sourceUVRect = new Rect(
                    (float)drawRegion.xMin / drawSource.width,
                    (float)drawRegion.yMin / drawSource.height,
                    (float)drawRegion.width / drawSource.width,
                    (float)drawRegion.height / drawSource.height);
                UIRUtility.Resample(drawSource, sourceUVRect, backdrop, gammaToLinear: false);

                if (drawSource != source)
                    RenderTexture.ReleaseTemporary(drawSource);
            }

            return backdrop;
        }

        // A capture from an alpha-less source is opaque; only these filters can make it translucent.
        static bool CanLowerAlpha(System.ReadOnlySpan<UnmanagedFilterFunction> filters)
        {
            for (int i = 0; i < filters.Length; i++)
            {
                var filter = (FilterFunction)filters[i];
                switch (filter.type)
                {
                    case FilterFunctionType.Custom:
                        return true;
                    case FilterFunctionType.Opacity:
                        if (filter.parameterCount > 0 && filter.parameters[0].floatValue < 1f)
                            return true;
                        break;
                    case FilterFunctionType.Tint:
                        if (filter.parameterCount > 0 && filter.parameters[0].colorValue.a < 1f)
                            return true;
                        break;
                }
            }
            return false;
        }

        [NoAutoStaticsCleanup] // pure format -> property cache, valid across reloads
        static GraphicsFormat s_LastCaptureSourceFormat;
        [NoAutoStaticsCleanup] // pure format -> property cache, valid across reloads
        static bool s_LastCaptureSourceHasFullAlpha;

        // Packed formats with alpha (A2B10G10R10, R5G5B5A1, R4G4B4A4) hold too few alpha bits for filter output.
        static bool HasFullAlpha(GraphicsFormat format)
        {
            if (format != s_LastCaptureSourceFormat)
            {
                s_LastCaptureSourceFormat = format;
                s_LastCaptureSourceHasFullAlpha = GraphicsFormatUtility.HasAlphaChannel(format) && !GraphicsFormatUtility.IsPackedFormat(format);
            }
            return s_LastCaptureSourceHasFullAlpha;
        }

        static RenderTexture ApplyBackdropFilters(RenderTexture source, VisualElement ve, RenderData owner, RenderTextureReadWrite colorSpace)
        {
            var backdropFilters = ve.computedStyle.backdropFilter;

            int passCount = FilterHelper.CountFilterChainPasses(backdropFilters);
            if (passCount == 0)
                return source;

            // When the chain changed after the update-phase walk, ApplyFilterChain draws every pass with its defaults
            var renderTreeManager = owner.renderTree.renderTreeManager;
            var extraData = renderTreeManager.GetOrAddExtraData(owner);
            return FilterHelper.ApplyFilterChain(
                source,
                backdropFilters,
                colorSpace,
                extraData.backdropFilterParameters.blocks,
                extraData.backdropFilterParameters.values,
                renderTreeManager.filterParameterStorage,
                renderTreeManager.filtersReadGamma,
                usePixelMatrix: true);
        }

        public static class Testing
        {
            // A parameter that the update phase wrote for the pass at passSlot, in flat chain order
            public static Vector4 GetParameter(RenderTreeManager renderTreeManager, RenderData owner, int passSlot, string name)
            {
                var values = renderTreeManager.GetExtraData(owner).backdropFilterParameters.values;
                if (values == null || !values.TryGet(passSlot, Shader.PropertyToID(name), out var entry))
                    throw new System.ArgumentException($"Pass {passSlot} has no parameter '{name}'.");
                return entry.vector;
            }
        }
    }
}
