// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Profiling;
using Unity.Scripting.LifecycleManagement;
using UnityEngine.TextCore;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.TextCore.Text;
using static UnityEngine.UIElements.MeshGenerationContext;
using UnityEngine.Bindings;

#pragma warning disable CS0618 // TextShaderUtilities, TextCoreShaderGUI, TextCoreShaderGUISDF, TextCoreShaderGUIBitmap are obsolete; handled natively by ATG

namespace UnityEngine.UIElements.UIR
{
    // For tests
    [VisibleToOtherModules("UnityEngine.UIElementsControlsModule")]
    interface IMeshGenerator
    {
        VisualElement currentElement { get; set; }
        TextJobSystem textJobSystem { get; set; }
        public void DrawText(List<NativeSlice<Vertex>> vertices, List<NativeSlice<ushort>> indices, List<Texture2D> atlases, List<GlyphRenderMode> renderModes, List<float> sdfScales, bool usesPerGlyphTextCoreSettings = false);
        public void DrawText(List<NativeSlice<Vertex>> vertices, List<NativeSlice<ushort>> indices, List<Material> materials, List<GlyphRenderMode> renderModes, bool usesPerGlyphTextCoreSettings = false);
        public void DrawText(string text, Vector2 pos, float fontSize, Color color, FontAsset font, bool useAdvanced = true);
        public void DrawRectangle(MeshGenerator.RectangleParams rectParams, DrawPhase phase = DrawPhase.Content);
        public void DrawGradientRectangle(MeshGenerator.RectangleParams rectParams, VectorImage gradientVI, BackgroundGradient gradient, Rect gradientRect, float uvScale, DrawPhase phase = DrawPhase.Content);
        public void DrawBorder(MeshGenerator.BorderParams borderParams, DrawPhase phase = DrawPhase.Content);
        public void DrawBoxShadow(MeshBuilderNative.NativeBoxShadowParams boxShadowParams, Texture profile, DrawPhase phase = DrawPhase.Content);
        public void DrawVectorImage(VectorImage vectorImage, Vector2 offset, Angle rotationAngle, Vector2 scale, int userData = 0);
        public void DrawRectangleRepeat(MeshGenerator.RectangleParams rectParams, Rect totalRect, float scaledPixelsPerPoint, DrawPhase phase = DrawPhase.Content);

        public void ScheduleJobs(MeshGenerationContext mgc);
    }

    [VisibleToOtherModules("UnityEngine.UIElementsControlsModule")]
    class MeshGenerator : IMeshGenerator, IDisposable
    {
        const string k_MemoryLabelName = $"Renderer.{nameof(MeshGenerator)}";
        static readonly MemoryLabel k_MemoryLabel = new (nameof(UIElements), k_MemoryLabelName);

        struct RepeatRectUV
        {
            public Rect rect;
            public Rect uv;
        }

        public struct BackgroundRepeatInstance
        {
            public Rect rect;
            public Rect backgroundRepeatRect;
            public Rect uv;
        }

        static readonly ProfilerMarker k_MarkerDrawRectangle = new(ProfilerCategory.UIToolkit, "MeshGenerator.DrawRectangle");
        static readonly ProfilerMarker k_MarkerDrawBorder = new(ProfilerCategory.UIToolkit, "MeshGenerator.DrawBorder");
        static readonly ProfilerMarker k_MarkerDrawVectorImage = new(ProfilerCategory.UIToolkit, "MeshGenerator.DrawVectorImage");
        static readonly ProfilerMarker k_MarkerDrawRectangleRepeat = new(ProfilerCategory.UIToolkit, "MeshGenerator.DrawRectangleRepeat");
        static readonly int k_GradientScaleId = Shader.PropertyToID("_GradientScale");

        MeshGenerationContext m_MeshGenerationContext;

        List<RepeatRectUV>[] m_RepeatRectUVList = null;

        NativePagedList<BackgroundRepeatInstance> m_BackgroundRepeatInstanceList = null;

        GCHandlePool m_GCHandlePool = new();

        NativeArray<TessellationJobParameters> m_JobParameters;

        public MeshGenerator(MeshGenerationContext mgc)
        {
            m_MeshGenerationContext = mgc;
            m_OnMeshGenerationDelegate = OnMeshGeneration;
            textJobSystem = new TextJobSystem();
        }

        public VisualElement currentElement { get; set; }

        public TextJobSystem textJobSystem { get; set; }


        public struct BorderParams
        {
            public Rect rect;
            public Color playmodeTintColor;

            public Color leftColor;
            public Color topColor;
            public Color rightColor;
            public Color bottomColor;

            public float leftWidth;
            public float topWidth;
            public float rightWidth;
            public float bottomWidth;

            public Vector2 topLeftRadius;
            public Vector2 topRightRadius;
            public Vector2 bottomRightRadius;
            public Vector2 bottomLeftRadius;

            // The color allocations
            internal ColorId leftColorId;
            internal ColorId topColorId;
            internal ColorId rightColorId;
            internal ColorId bottomColorId;

            internal void ToNativeParams(out MeshBuilderNative.NativeBorderParams nativeBorderParams)
            {
                nativeBorderParams = new MeshBuilderNative.NativeBorderParams() {
                    rect = rect,
                    leftColor = leftColor,
                    topColor = topColor,
                    rightColor = rightColor,
                    bottomColor = bottomColor,
                    leftWidth = leftWidth,
                    topWidth = topWidth,
                    rightWidth = rightWidth,
                    bottomWidth = bottomWidth,
                    topLeftRadius = topLeftRadius,
                    topRightRadius = topRightRadius,
                    bottomRightRadius = bottomRightRadius,
                    bottomLeftRadius = bottomLeftRadius,
                    leftColorId = leftColorId.ToNativeColorId(),
                    topColorId = topColorId.ToNativeColorId(),
                    rightColorId = rightColorId.ToNativeColorId(),
                    bottomColorId = bottomColorId.ToNativeColorId()
                };
            }
        }

        public struct RectangleParams
        {
            public Rect rect;
            public Rect uv;
            public Color color;

            // Normalized visible sub-region
            public Rect subRect;

            // Rectangle which clip the resulting tessellated geometry for background repeat to correctly support rounded corners.
            // When backgroundRepeatRect is not empty, it represent the clipped portion of the original visual element (represented by rect)
            // that should be repeated.
            public Rect backgroundRepeatRect;
            public NativePagedList<BackgroundRepeatInstance> backgroundRepeatInstanceList;
            public int backgroundRepeatInstanceListStartIndex;
            public int backgroundRepeatInstanceListEndIndex;

            // Allow support of background-properties
            public BackgroundPosition backgroundPositionX;
            public BackgroundPosition backgroundPositionY;
            public BackgroundRepeat backgroundRepeat;
            public BackgroundSize backgroundSize;

            public Texture texture;
            public Sprite sprite;
            public VectorImage vectorImage;
            public ScaleMode scaleMode;
            public Color playmodeTintColor;

            public Vector2 topLeftRadius;
            public Vector2 topRightRadius;
            public Vector2 bottomRightRadius;
            public Vector2 bottomLeftRadius;

            public Vector2 contentSize;
            public Vector2 textureSize;

            public int leftSlice;
            public int topSlice;
            public int rightSlice;
            public int bottomSlice;

            public float sliceScale;

            // Cached sprite geometry, which is expensive to evaluate.
            internal Rect spriteGeomRect;

            // Inset to apply before rendering (left, top, right, bottom)
            public Vector4 rectInset;

            // The color allocation
            internal ColorId colorId;

            internal MeshGenerationContext.MeshFlags meshFlags;

            // UV corners for non-axis-aligned UV mapping (e.g., rotated elements)
            // When uvCornersValid is true, these are used instead of the uv rect for bilinear interpolation
            public Vector2 uvTopLeft;
            public Vector2 uvTopRight;
            public Vector2 uvBottomRight;
            public Vector2 uvBottomLeft;
            public bool uvCornersValid;

            public static RectangleParams MakeSolid(Rect rect, Color color, Color playModeTintColor)
            {
                return new RectangleParams
                {
                    rect = rect,
                    color = color,
                    uv = new Rect(0, 0, 1, 1),
                    playmodeTintColor = playModeTintColor
                };
            }

            private static void AdjustUVsForScaleMode(Rect rect, Rect uv, Texture texture, ScaleMode scaleMode, out Rect rectOut, out Rect uvOut)
            {
                // Fill the UVs according to scale mode
                // Comparing aspects ratio is error-prone because the screenRect may end up being scaled by the
                // transform and the corners will end up being pixel aligned, possibly resulting in blurriness.

                // UUM-17136: uv width/height can be negative (e.g. when the UVs are flipped)
                float srcAspect = Mathf.Abs((texture.width * uv.width) / (texture.height * uv.height));
                float destAspect = rect.width / rect.height;

                switch (scaleMode)
                {
                    case ScaleMode.StretchToFill:
                        break;

                    case ScaleMode.ScaleAndCrop:
                        if (destAspect > srcAspect)
                        {
                            float stretch = uv.height * (srcAspect / destAspect);
                            float crop = (uv.height - stretch) * 0.5f;
                            uv = new Rect(uv.x, uv.y + crop, uv.width, stretch);
                        }
                        else
                        {
                            float stretch = uv.width * (destAspect / srcAspect);
                            float crop = (uv.width - stretch) * 0.5f;
                            uv = new Rect(uv.x + crop, uv.y, stretch, uv.height);
                        }
                        break;

                    case ScaleMode.ScaleToFit:
                        if (destAspect > srcAspect)
                        {
                            float stretch = srcAspect / destAspect;
                            rect = new Rect(rect.xMin + rect.width * (1.0f - stretch) * .5f, rect.yMin, stretch * rect.width, rect.height);
                        }
                        else
                        {
                            float stretch = destAspect / srcAspect;
                            rect = new Rect(rect.xMin, rect.yMin + rect.height * (1.0f - stretch) * .5f, rect.width, stretch * rect.height);
                        }
                        break;
                    default:
                        throw new NotImplementedException();
                }

                rectOut = rect;
                uvOut = uv;
            }

            private static void AdjustSpriteUVsForScaleMode(Rect containerRect, Rect srcRect, Rect spriteGeomRect, Sprite sprite, ScaleMode scaleMode, out Rect rectOut, out Rect uvOut)
            {
                // Adjust the sprite rect size and then determine where the sprite geometry should be inside it.

                float srcAspect = sprite.rect.width / sprite.rect.height;
                float destAspect = containerRect.width / containerRect.height;

                // Normalize the geom rect for easy scaling
                var geomRectNorm = spriteGeomRect;
                geomRectNorm.position -= (Vector2)sprite.bounds.min;
                geomRectNorm.position /= sprite.bounds.size;
                geomRectNorm.size /= sprite.bounds.size;

                // Convert to Y-down convention
                var p = geomRectNorm.position;
                p.y = 1.0f - geomRectNorm.size.y - p.y;
                geomRectNorm.position = p;

                switch (scaleMode)
                {
                    case ScaleMode.StretchToFill:
                    {
                        var scale = containerRect.size;
                        containerRect.position = geomRectNorm.position * scale;
                        containerRect.size = geomRectNorm.size * scale;
                    }
                    break;

                    case ScaleMode.ScaleAndCrop:
                    {
                        // This is the complex code path. Scale-and-crop works like the following:
                        // - Scale the sprite rect to match the largest destination rect size
                        // - Evaluate the sprite geometry rect inside that scaled sprite rect
                        // - Compute the intersection of the geometry rect with the destination rect
                        // - Re-evaluate the UVs from that intersection

                        var stretchedRect = containerRect;
                        if (destAspect > srcAspect)
                        {
                            stretchedRect.height = stretchedRect.width / srcAspect;
                            stretchedRect.position = new Vector2(stretchedRect.position.x, -(stretchedRect.height - containerRect.height) / 2.0f);
                        }
                        else
                        {
                            stretchedRect.width = stretchedRect.height * srcAspect;
                            stretchedRect.position = new Vector2(-(stretchedRect.width - containerRect.width) / 2.0f, stretchedRect.position.y);
                        }

                        var scale = stretchedRect.size;
                        stretchedRect.position += geomRectNorm.position * scale;
                        stretchedRect.size = geomRectNorm.size * scale;

                        // Intersect the stretched rect with the destination rect to compute the new UVs
                        var newRect = RectIntersection(containerRect, stretchedRect);
                        if (newRect.width < UIRUtility.k_Epsilon || newRect.height < UIRUtility.k_Epsilon)
                            newRect = Rect.zero;
                        else
                        {
                            var uvScale = newRect;
                            uvScale.position -= stretchedRect.position;
                            uvScale.position /= stretchedRect.size;
                            uvScale.size /= stretchedRect.size;

                            // Textures are using a Y-up convention
                            var scalePos = uvScale.position;
                            scalePos.y = 1.0f - uvScale.size.y - scalePos.y;
                            uvScale.position = scalePos;

                            srcRect.position += uvScale.position * srcRect.size;
                            srcRect.size *= uvScale.size;
                        }

                        containerRect = newRect;
                    }
                    break;

                    case ScaleMode.ScaleToFit:
                    {
                        if (destAspect > srcAspect)
                        {
                            float stretch = srcAspect / destAspect;
                            containerRect = new Rect(containerRect.xMin + containerRect.width * (1.0f - stretch) * .5f, containerRect.yMin, stretch * containerRect.width, containerRect.height);
                        }
                        else
                        {
                            float stretch = destAspect / srcAspect;
                            containerRect = new Rect(containerRect.xMin, containerRect.yMin + containerRect.height * (1.0f - stretch) * .5f, containerRect.width, stretch * containerRect.height);
                        }

                        containerRect.position += geomRectNorm.position * containerRect.size;
                        containerRect.size *= geomRectNorm.size;
                    }
                    break;

                    default:
                        throw new NotImplementedException();
                }


                rectOut = containerRect;
                uvOut = srcRect;
            }

            internal static Rect RectIntersection(Rect a, Rect b)
            {
                var r = Rect.zero;
                r.min = Vector2.Max(a.min, b.min);
                r.max = Vector2.Min(a.max, b.max);
                r.size = Vector2.Max(r.size, Vector2.zero);
                return r;
            }

            static Rect ComputeGeomRect(Sprite sprite)
            {
                var vMin = new Vector2(float.MaxValue, float.MaxValue);
                var vMax = new Vector2(float.MinValue, float.MinValue);
                foreach (var uv in sprite.vertices)
                {
                    vMin = Vector2.Min(vMin, uv);
                    vMax = Vector2.Max(vMax, uv);
                }
                return new Rect(vMin, vMax - vMin);
            }

            static Rect ComputeUVRect(Sprite sprite)
            {
                var uvMin = new Vector2(float.MaxValue, float.MaxValue);
                var uvMax = new Vector2(float.MinValue, float.MinValue);
                foreach (var uv in sprite.uv)
                {
                    uvMin = Vector2.Min(uvMin, uv);
                    uvMax = Vector2.Max(uvMax, uv);
                }
                return new Rect(uvMin, uvMax - uvMin);
            }

            static Rect ApplyPackingRotation(Rect uv, SpritePackingRotation rotation)
            {
                switch (rotation)
                {
                    case SpritePackingRotation.FlipHorizontal:
                    {
                        uv.position += new Vector2(uv.size.x, 0.0f);
                        var size = uv.size;
                        size.x = -size.x;
                        uv.size = size;
                    }
                    break;
                    case SpritePackingRotation.FlipVertical:
                    {
                        uv.position += new Vector2(0.0f, uv.size.y);
                        var size = uv.size;
                        size.y = -size.y;
                        uv.size = size;
                    }
                    break;
                    case SpritePackingRotation.Rotate180:
                    {
                        uv.position += uv.size;
                        uv.size = -uv.size;
                    }
                    break;
                    default:
                        break;
                }

                return uv;
            }

            public static RectangleParams MakeTextured(Rect rect, Rect uv, Texture texture, ScaleMode scaleMode, Color playModeTintColor)
            {
                AdjustUVsForScaleMode(rect, uv, texture, scaleMode, out rect, out uv);

                var textureSize = new Vector2(texture.width, texture.height);

                var rp = new RectangleParams
                {
                    rect = rect,
                    subRect = new Rect(0,0,1,1),
                    uv = uv,
                    color = Color.white,
                    texture = texture,
                    contentSize = textureSize,
                    textureSize = textureSize,
                    scaleMode = scaleMode,
                    playmodeTintColor = playModeTintColor
                };
                return rp;
            }

            public static RectangleParams MakeSprite(Rect containerRect, Rect subRect, Sprite sprite, ScaleMode scaleMode, Color playModeTintColor, bool hasRadius, ref Vector4 slices, bool useForRepeat = false)
            {
                if (sprite == null || sprite.bounds.size.x < UIRUtility.k_Epsilon || sprite.bounds.size.y < UIRUtility.k_Epsilon)
                    return new RectangleParams();

                if (sprite.texture == null)
                {
                    Debug.LogWarning($"Ignoring textureless sprite named \"{sprite.name}\", please import as a VectorImage instead");
                    return new RectangleParams();
                }

                var spriteGeomRect = ComputeGeomRect(sprite); // Min/Max Positions in the sprite
                var spriteUVRect = ComputeUVRect(sprite); // Min/Max UVs in the sprite

                // Use a textured quad (ignoring tight-mesh) if dealing with slicing or with
                // scale-and-crop scale mode. This avoids expensive CPU-side transformation and
                // polygon clipping.
                var border = sprite.border;
                bool hasSlices = (border != Vector4.zero) || (slices != Vector4.zero);
                bool hasSubRect = subRect != new Rect(0, 0, 1, 1); // In the future, we could implement flips with geometry flip
                bool useTexturedQuad = (scaleMode == ScaleMode.ScaleAndCrop) || hasSlices || hasRadius || useForRepeat || hasSubRect;

                // The sprite UVs are adjusted according to the rotation. But When we use a texture quad, we generate
                // the UVs ourselves, so we need to apply the rotation to our rect.
                if (useTexturedQuad && sprite.packed && sprite.packingRotation != SpritePackingRotation.None)
                    spriteUVRect = ApplyPackingRotation(spriteUVRect, sprite.packingRotation);

                Rect srcRect;
                if (hasSubRect)
                {
                    // Remap the subRect within the sprite rect
                    srcRect = subRect;
                    srcRect.position *= spriteUVRect.size;
                    srcRect.position += spriteUVRect.position;
                    srcRect.size *= spriteUVRect.size;
                }
                else
                    srcRect = spriteUVRect;

                AdjustSpriteUVsForScaleMode(containerRect, srcRect, spriteGeomRect, sprite, scaleMode, out Rect adjustedDstRect, out Rect adjustedSrcRect);

                // Compute normalized subRect
                var normalizedRect = spriteGeomRect;
                normalizedRect.size /= (Vector2)sprite.bounds.size;
                normalizedRect.position -= (Vector2)sprite.bounds.min;
                normalizedRect.position /= (Vector2)sprite.bounds.size;
                normalizedRect.position = new Vector2(normalizedRect.position.x, 1.0f - (normalizedRect.position.y + normalizedRect.height)); // Y-down for UIR

                var rp = new RectangleParams
                {
                    rect = adjustedDstRect,
                    uv = adjustedSrcRect,
                    subRect = normalizedRect,
                    color = Color.white,
                    texture = useTexturedQuad ? sprite.texture : null,
                    sprite = useTexturedQuad ? null : sprite,
                    contentSize = sprite.rect.size,
                    textureSize = new Vector2(sprite.texture.width, sprite.texture.height),
                    spriteGeomRect = spriteGeomRect,
                    scaleMode = scaleMode,
                    playmodeTintColor = playModeTintColor,
                    meshFlags = sprite.packed ? MeshGenerationContext.MeshFlags.SkipDynamicAtlas : MeshGenerationContext.MeshFlags.None
                };

                // Store the slices in VisualElement order (left, top, right, bottom)
                var spriteBorders = new Vector4(border.x, border.w, border.z, border.y);

                if (slices != Vector4.zero && spriteBorders != Vector4.zero && spriteBorders != slices)
                    // Both the asset slices and the style slices are defined, warn the user
                    Debug.LogWarning($"Sprite \"{sprite.name}\" borders {spriteBorders} are overridden by style slices {slices}");
                else if (slices == Vector4.zero)
                    slices = spriteBorders;

                return rp;
            }

            public static RectangleParams MakeVectorTextured(Rect rect, Rect uv, VectorImage vectorImage, ScaleMode scaleMode, Color playModeTintColor)
            {
                var rp = new RectangleParams
                {
                    rect = rect,
                    subRect = new Rect(0,0,1,1),
                    uv = uv,
                    color = Color.white,
                    vectorImage = vectorImage,
                    contentSize = new Vector2(vectorImage.width, vectorImage.height),
                    scaleMode = scaleMode,
                    playmodeTintColor = playModeTintColor
                };
                return rp;
            }

            internal bool HasRadius(float epsilon)
            {
                return ((topLeftRadius.x > epsilon) && (topLeftRadius.y > epsilon)) ||
                    ((topRightRadius.x > epsilon) && (topRightRadius.y > epsilon)) ||
                    ((bottomRightRadius.x > epsilon) && (bottomRightRadius.y > epsilon)) ||
                    ((bottomLeftRadius.x > epsilon) && (bottomLeftRadius.y > epsilon));
            }

            internal bool HasSlices(float epsilon)
            {
                return (leftSlice > epsilon) || (topSlice > epsilon) || (rightSlice > epsilon) || (bottomSlice > epsilon);
            }

            internal void ToNativeParams(out MeshBuilderNative.NativeRectParams nativeRectParams)
            {
                nativeRectParams = new MeshBuilderNative.NativeRectParams() {
                    rect = rect,
                    subRect = subRect,
                    backgroundRepeatRect = backgroundRepeatRect,
                    uv = uv,
                    color = color,
                    scaleMode = scaleMode,
                    topLeftRadius = topLeftRadius,
                    topRightRadius = topRightRadius,
                    bottomRightRadius = bottomRightRadius,
                    bottomLeftRadius = bottomLeftRadius,
                    spriteGeomRect = spriteGeomRect,
                    contentSize = contentSize,
                    textureSize = textureSize,
                    texturePixelsPerPoint = texture is Texture2D ? (texture as Texture2D).pixelsPerPoint : 1.0f,
                    leftSlice = leftSlice,
                    topSlice = topSlice,
                    rightSlice = rightSlice,
                    bottomSlice = bottomSlice,
                    sliceScale = sliceScale,
                    rectInset = rectInset,
                    colorId = colorId.ToNativeColorId(),
                    meshFlags = (int)meshFlags,
                    uvTopLeft = uvTopLeft,
                    uvTopRight = uvTopRight,
                    uvBottomRight = uvBottomRight,
                    uvBottomLeft = uvBottomLeft,
                    uvCornersValid = uvCornersValid ? 1 : 0
                };
            }
        }

        static Vector2 ConvertBorderRadiusPercentToPoints(Vector2 borderRectSize, Length length)
        {
            float x = length.value;
            float y = length.value;
            if (length.unit == LengthUnit.Percent)
            {
                x = borderRectSize.x * length.value / 100;
                y = borderRectSize.y * length.value / 100;
            }

            // Make sure to not return negative radius
            x = Mathf.Max(x, 0);
            y = Mathf.Max(y, 0);

            return new Vector2(x, y);
        }

        public static void GetVisualElementRadii(VisualElement ve, out Vector2 topLeft, out Vector2 bottomLeft, out Vector2 topRight, out Vector2 bottomRight)
        {
            IResolvedStyle style = ve.resolvedStyle;
            var borderRectSize = new Vector2(style.width, style.height);

            ref var computedStyle = ref ve.computedStyle;
            topLeft = ConvertBorderRadiusPercentToPoints(borderRectSize, computedStyle.borderTopLeftRadius);
            bottomLeft = ConvertBorderRadiusPercentToPoints(borderRectSize, computedStyle.borderBottomLeftRadius);
            topRight = ConvertBorderRadiusPercentToPoints(borderRectSize, computedStyle.borderTopRightRadius);
            bottomRight = ConvertBorderRadiusPercentToPoints(borderRectSize, computedStyle.borderBottomRightRadius);

            ScaleRadiiToFit(borderRectSize, ref topLeft, ref topRight, ref bottomRight, ref bottomLeft);
        }

        static float ScaleToFit(float length, float radiiSum)
        {
            return radiiSum > length ? length / radiiSum : 1.0f;
        }

        // CSS backgrounds-3 overlapping curves: a single factor for all radii keeps circular corners circular
        public static void ScaleRadiiToFit(Vector2 size, ref Vector2 topLeft, ref Vector2 topRight, ref Vector2 bottomRight, ref Vector2 bottomLeft)
        {
            float scale = Mathf.Min(
                Mathf.Min(ScaleToFit(size.x, topLeft.x + topRight.x), ScaleToFit(size.x, bottomLeft.x + bottomRight.x)),
                Mathf.Min(ScaleToFit(size.y, topLeft.y + bottomLeft.y), ScaleToFit(size.y, topRight.y + bottomRight.y)));
            if (scale >= 1.0f)
                return;

            topLeft *= scale;
            topRight *= scale;
            bottomRight *= scale;
            bottomLeft *= scale;
        }

        public static void AdjustBackgroundSizeForBorders(VisualElement visualElement, ref MeshGenerator.RectangleParams rectParams)
        {
            var style = visualElement.resolvedStyle;

            var inset = Vector4.zero;

            // If the border width allows it, slightly shrink the background size to avoid
            // having both the border and background blending together after antialiasing.
            if (style.borderLeftWidth >= 1.0f && style.borderLeftColor.a >= 1.0f) { inset.x = 0.5f; }
            if (style.borderTopWidth >= 1.0f && style.borderTopColor.a >= 1.0f) { inset.y = 0.5f; }
            if (style.borderRightWidth >= 1.0f && style.borderRightColor.a >= 1.0f) { inset.z = 0.5f; }
            if (style.borderBottomWidth >= 1.0f && style.borderBottomColor.a >= 1.0f) { inset.w = 0.5f; }

            rectParams.rectInset = inset;
        }

        TextCore.Text.TextInfo m_TextInfo = new TextCore.Text.TextInfo();
        TextCore.Text.TextGenerationSettings m_Settings = new TextCore.Text.TextGenerationSettings()
        {
            screenRect = Rect.zero,
            richText = true,
        };

        NativeTextGenerationSettings m_NativeSettings = NativeTextGenerationSettings.Default;
        NativeTextBuffer m_NativeTextBuffer;

        [NoAutoStaticsCleanup] // lazily initialized text library; infrastructure singleton
        static TextLib s_TextLib;

        List<List<List<int>>> m_DrawTextAdvancedMeshIndices;

        List<NativeSlice<Vertex>> m_VerticesArray = new List<NativeSlice<Vertex>>();
        List<NativeSlice<ushort>> m_IndicesArray = new List<NativeSlice<ushort>>();
        List<Texture2D> m_Atlases = new List<Texture2D>();
        List<float> m_SdfScales = new List<float>();
        List<GlyphRenderMode> m_RenderModes = new List<GlyphRenderMode>();

        public void DrawText(string text, Vector2 pos, float fontSize, Color color, FontAsset font, bool useAdvanced = true)
        {
            if (useAdvanced)
                DrawTextAdvanced(text, pos, fontSize, color, font);
            else
                DrawTextStandard(text, pos, fontSize, color, font);
        }

        void DrawTextStandard(string text, Vector2 pos, float fontSize, Color color, FontAsset font)
        {
            var textSettings = TextUtilities.GetTextSettingsFrom(currentElement);

            m_TextInfo.Clear();
            m_Settings.text = text;
            m_Settings.fontAsset = font;
            m_Settings.textSettings = textSettings;
            var scale = currentElement.scaledPixelsPerPoint;
            m_Settings.fontSize = (int)Math.Round(fontSize * scale, MidpointRounding.AwayFromZero);
            m_Settings.pixelsPerPoint = scale;
            m_Settings.color = color;
            m_Settings.textWrappingMode = TextWrappingMode.NoWrap;

            TextCore.Text.TextGenerator.GetTextGenerator().GenerateText(m_Settings, m_TextInfo);

            DrawTextBaseTextCore(m_TextInfo, pos);
        }

        static UnityEngine.TextAsset GetICUAssetForMeshGeneration(VisualElement ve)
        {
            if (ve?.panel is IRuntimePanel runtimePanel)
            {
                if (ve.panel.contextType == ContextType.Editor)
                    return TextHandle.GetICUAssetStaticFalback();
                var ps = runtimePanel.panelSettings;
                if (ps != null && ps.m_ICUDataAsset != null)
                    return ps.m_ICUDataAsset;
            }

            return TextHandle.GetICUAssetStaticFalback();
        }

        static void EnsureTextLib(VisualElement ve)
        {
            if (s_TextLib != null)
                return;

            // A missing ICU data asset is not fatal: the native side falls back
            // to minimal text segmentation (basic line breaking rules only).
            var icu = GetICUAssetForMeshGeneration(ve);
            s_TextLib = new TextLib(icu != null ? icu.bytes : Array.Empty<byte>());
        }

        void DrawTextAdvanced(string text, Vector2 pos, float fontSize, Color color, FontAsset font)
        {
            if (font == null)
                return;

            EnsureTextLib(currentElement);
            if (s_TextLib == null)
                return;

            var textSettings = TextUtilities.GetTextSettingsFrom(currentElement);
            if (textSettings == null)
                return;

#pragma warning disable CS0618 // Type or member is obsolete
            if (font.atlasPopulationMode == AtlasPopulationMode.Static)
#pragma warning restore CS0618
            {
                TextUtilities.LogStaticFontAssetError(font);
                return;
            }

            font.EnsureNativeFontAssetIsCreated();
            if (font.nativeFontAsset == IntPtr.Zero)
                return;

            textSettings.UpdateNativeTextSettings();

            m_NativeTextBuffer.CopyFrom(text ?? "");
            m_NativeSettings.SetTextBuffer(m_NativeTextBuffer.buffer, m_NativeTextBuffer.length);
            m_NativeSettings.fontAsset = font.nativeFontAsset;
            m_NativeSettings.textSettings = textSettings.nativeTextSettings;
            var scale = currentElement.scaledPixelsPerPoint;
            m_NativeSettings.fontSize = (int)Math.Round(fontSize * scale * 64, MidpointRounding.AwayFromZero);
            m_NativeSettings.pixelsPerPointFixed64 = (int)Math.Round(scale * 64);
            m_NativeSettings.color = color;
            m_NativeSettings.wordWrapEnabled = false;

            bool wasCached = false;
            FontAsset.CreateHbFaceIfNeeded();
            var nativeTextInfo = s_TextLib.GenerateText(m_NativeSettings, IntPtr.Zero, ref wasCached);

            var missingGlyphsPerFontAsset = new Dictionary<EntityId, HashSet<uint>>();
            if (s_TextLib.HasMissingGlyphs(nativeTextInfo, ref missingGlyphsPerFontAsset))
            {
                foreach (var entry in missingGlyphsPerFontAsset)
                {
                    var textAsset = Object.FindObjectFromEntityIdThreadSafe(entry.Key) as TextCore.Text.TextAsset;
                    if (textAsset is not FontAsset fa || entry.Value.Count == 0)
                        continue;

                    var glyphList = new List<uint>();
                    glyphList.AddRange(entry.Value);
                    fa.TryAddGlyphs(glyphList, populateFontFeatures: false);
                }
    
                FontAsset.UpdateFontAssetsInUpdateQueue();
            }

            if (m_DrawTextAdvancedMeshIndices == null)
                m_DrawTextAdvancedMeshIndices = new List<List<List<int>>>();
            else
            {
                foreach (var listOfAtlases in m_DrawTextAdvancedMeshIndices)
                {
                    foreach (var listOfIndices in listOfAtlases)
                        listOfIndices.Clear();
                }
            }

            s_TextLib.ProcessMeshInfos(nativeTextInfo, m_NativeSettings, ref m_DrawTextAdvancedMeshIndices, false);

            DrawTextBaseNative(nativeTextInfo, pos);
        }

        void DrawTextBaseTextCore(TextCore.Text.TextInfo textInfo, Vector2 pos)
        {
            int verticesPerAlloc = (int)(UIRenderDevice.maxVerticesPerPage & ~3); // Round down to multiple of 4
            float inverseScale = 1.0f / currentElement.scaledPixelsPerPoint;

            for (int i = 0; i < textInfo.meshInfo.Length; i++)
            {
                MeshInfo meshInfo = textInfo.meshInfo[i];
                Debug.Assert((meshInfo.vertexCount & 0b11) == 0); // Quads only
                int remainingVertexCount = meshInfo.vertexCount;

                while (remainingVertexCount > 0)
                {
                    int vertexCount = Mathf.Min(remainingVertexCount, verticesPerAlloc);
                    int quadCount = vertexCount >> 2;
                    int indexCount = quadCount * 6;

                    var texture = (Texture2D)meshInfo.material.mainTexture;
                    var renderMode = meshInfo.glyphRenderMode;

                    m_Atlases.Add(texture);
                    m_RenderModes.Add(renderMode);
                    float sdfScale = 0;
                    if (!TextGeneratorUtilities.IsBitmapRendering(m_RenderModes[^1]) && m_Atlases[^1].format == TextureFormat.Alpha8)
                        sdfScale = meshInfo.material.GetFloat(k_GradientScaleId);
                    m_SdfScales.Add(sdfScale);

                    m_MeshGenerationContext.AllocateTempMesh(vertexCount, indexCount, out var vertices, out var indices);

                    UIRUtility.ConvertSlicesToSpans(vertices, indices, out var vertexSpan, out var indexSpan);

                    for (int vDst = 0, vSrc = 0, j = 0; vDst < vertexCount; vDst += 4, vSrc += 1, j += 6)
                    {
                        ConvertTextVertexToUIRVertex(out vertexSpan[vDst + 0], ref meshInfo.vertexData[vDst + 0], pos, inverseScale, isTextCore: true);
                        ConvertTextVertexToUIRVertex(out vertexSpan[vDst + 1], ref meshInfo.vertexData[vDst + 1], pos, inverseScale, isTextCore: true);
                        ConvertTextVertexToUIRVertex(out vertexSpan[vDst + 2], ref meshInfo.vertexData[vDst + 2], pos, inverseScale, isTextCore: true);
                        ConvertTextVertexToUIRVertex(out vertexSpan[vDst + 3], ref meshInfo.vertexData[vDst + 3], pos, inverseScale, isTextCore: true);

                        indexSpan[j + 0] = (ushort)(vDst + 0);
                        indexSpan[j + 1] = (ushort)(vDst + 1);
                        indexSpan[j + 2] = (ushort)(vDst + 2);
                        indexSpan[j + 3] = (ushort)(vDst + 2);
                        indexSpan[j + 4] = (ushort)(vDst + 3);
                        indexSpan[j + 5] = (ushort)(vDst + 0);
                    }

                    m_VerticesArray.Add(vertices);
                    m_IndicesArray.Add(indices);

                    remainingVertexCount -= vertexCount;
                }
                Debug.Assert(remainingVertexCount == 0);
            }

            SubmitDrawTextBatches();
        }

        void DrawTextBaseNative(NativeTextInfo nativeTextInfo, Vector2 pos)
        {
            int verticesPerAlloc = (int)(UIRenderDevice.maxVerticesPerPage & ~3); // Round down to multiple of 4
            float inverseScale = 1.0f / currentElement.scaledPixelsPerPoint;
            Span<ATGMeshInfo> meshInfosMarshalSpan = nativeTextInfo.meshInfos;

            for (int i = 0; i < nativeTextInfo.meshInfoCount; i++)
            {
                ATGMeshInfo nativeMeshInfo = meshInfosMarshalSpan[i];
                int glyphAmount = nativeMeshInfo.textElementInfos.Length;
                int remainingVertexCount = glyphAmount * 4;
                var textAsset = Object.FindObjectFromEntityIdThreadSafe(nativeMeshInfo.textAssetId) as TextCore.Text.TextAsset;

                if (textAsset == null)
                    continue;

                FontAsset fa = null;
                SpriteAsset sa = null;
                bool isSprite = false;
                if (textAsset is FontAsset)
                    fa = textAsset as FontAsset;
                else
                {
                    isSprite = true;
                    sa = textAsset as SpriteAsset;
                }

                bool isColorFont = !isSprite && (fa.atlasRenderMode == GlyphRenderMode.COLOR || fa.atlasRenderMode == GlyphRenderMode.COLOR_HINTED);
                float regularWeight = isSprite ? 0.0f : fa.regularStyleWeight;
                Span<NativeTextElementInfo> textElementInfosSpan = nativeMeshInfo.textElementInfos;

                while (remainingVertexCount > 0)
                {
                    int vertexCount = Mathf.Min(remainingVertexCount, verticesPerAlloc);
                    int quadCount = vertexCount >> 2;
                    int indexCount = quadCount * 6;

                    Texture2D texture;
                    GlyphRenderMode renderMode;
                    if (isSprite)
                    {
                        texture = (Texture2D)sa.material.mainTexture;
                        renderMode = GlyphRenderMode.COLOR;
                    }
                    else
                    {
                        texture = (Texture2D)fa.material.mainTexture;
                        renderMode = fa.atlasRenderMode;
                    }

                    m_Atlases.Add(texture);
                    m_RenderModes.Add(renderMode);
                    float sdfScale = 0;
                    if (!TextGeneratorUtilities.IsBitmapRendering(m_RenderModes[^1]) && m_Atlases[^1].format == TextureFormat.Alpha8)
                        sdfScale = isSprite ? 0 : fa.atlasPadding + 1;
                    m_SdfScales.Add(sdfScale);

                    m_MeshGenerationContext.AllocateTempMesh(vertexCount, indexCount, out var vertices, out var indices);

                    UIRUtility.ConvertSlicesToSpans(vertices, indices, out var vertexSpan, out var indexSpan);

                    for (int vDst = 0, vSrc = 0, j = 0; vDst < vertexCount; vDst += 4, vSrc += 1, j += 6)
                    {
                        ref var tei = ref textElementInfosSpan[vSrc];
                        ConvertTextVertexToUIRVertex(out vertexSpan[vDst + 0], ref tei.bottomLeft, pos, inverseScale, isColorGlyph: isColorFont, regularWeight: regularWeight);
                        ConvertTextVertexToUIRVertex(out vertexSpan[vDst + 1], ref tei.topLeft, pos, inverseScale, isColorGlyph: isColorFont, regularWeight: regularWeight);
                        ConvertTextVertexToUIRVertex(out vertexSpan[vDst + 2], ref tei.topRight, pos, inverseScale, isColorGlyph: isColorFont, regularWeight: regularWeight);
                        ConvertTextVertexToUIRVertex(out vertexSpan[vDst + 3], ref tei.bottomRight, pos, inverseScale, isColorGlyph: isColorFont, regularWeight: regularWeight);

                        indexSpan[j + 0] = (ushort)(vDst + 0);
                        indexSpan[j + 1] = (ushort)(vDst + 1);
                        indexSpan[j + 2] = (ushort)(vDst + 2);
                        indexSpan[j + 3] = (ushort)(vDst + 2);
                        indexSpan[j + 4] = (ushort)(vDst + 3);
                        indexSpan[j + 5] = (ushort)(vDst + 0);
                    }

                    m_VerticesArray.Add(vertices);
                    m_IndicesArray.Add(indices);

                    remainingVertexCount -= vertexCount;
                }
                Debug.Assert(remainingVertexCount == 0);
            }

            SubmitDrawTextBatches();
        }

        void SubmitDrawTextBatches()
        {
            DrawText(m_VerticesArray, m_IndicesArray, m_Atlases, m_RenderModes, m_SdfScales);

            m_VerticesArray.Clear();
            m_IndicesArray.Clear();
            m_Atlases.Clear();
            m_SdfScales.Clear();
            m_RenderModes.Clear();
        }

        public void DrawText(List<NativeSlice<Vertex>> vertices, List<NativeSlice<ushort>> indices, List<Material> materials, List<GlyphRenderMode> renderModes, bool usesPerGlyphTextCoreSettings = false)
        {
            for (int i = 0; i < materials.Count; ++i)
            {
                var material = materials[i];
                m_Atlases.Add(material.mainTexture as Texture2D);
                float sdfScale = 0;
                if (!TextGeneratorUtilities.IsBitmapRendering(renderModes[i]) && m_Atlases[^1].format == TextureFormat.Alpha8)
                    sdfScale = material.GetFloat(k_GradientScaleId);
                m_SdfScales.Add(sdfScale);
            }

            DrawText(vertices, indices, m_Atlases, renderModes, m_SdfScales, usesPerGlyphTextCoreSettings);

            m_Atlases.Clear();
            m_SdfScales.Clear();
        }

        public void DrawText(List<NativeSlice<Vertex>> vertices, List<NativeSlice<ushort>> indices, List<Texture2D> atlases, List<GlyphRenderMode> renderModes, List<float> sdfScales, bool usesPerGlyphTextCoreSettings = false)
        {
            if (vertices == null)
                return;

            for (int i = 0, drawCount = vertices.Count; i < drawCount; i++)
            {
                if (vertices[i].Length == 0)
                    continue;

                // SpriteAssets and Color Glyphs use an RGBA texture
                if (atlases[i].format != TextureFormat.Alpha8)
                {
                    // Assume a sprite asset or Color Glyph
                    MakeText(
                        atlases[i],
                        vertices[i],
                        indices[i],
                        false,
                        0,
                        0,
                        true,
                        usesPerGlyphTextCoreSettings);
                }
                else
                {
                    var sharpness = 0.0f;
                    // Set the dynamic-color hint on TextCore fancy-text or the EditorUIE shader applies the
                    // tint over the fragment output, affecting the outline/shadows.
                    if (sharpness == 0.0f && currentElement.panel.contextType == ContextType.Editor)
                        sharpness = TextUtilities.textSettings.GetEditorTextSharpness();

                    // SDF scale is used to differentiate between Bitmap and SDF. The Bitmap Material doesn't have the
                    // GradientScale property which results in sdfScale always being 0.
                    MakeText(
                        atlases[i],
                        vertices[i],
                        indices[i],
                        true,
                        sdfScales[i],
                        sharpness,
                        false,
                        usesPerGlyphTextCoreSettings);
                }
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static void ConvertTextVertexToUIRVertex(out Vertex dst, ref TextCoreVertex vertex, Vector2 posOffset, float inverseScale, bool isDynamicColor = false, bool isColorGlyph = false, bool isTextCore = false, float regularWeight = 0.0f)
        {
            float x = vertex.uv2.y;
            if (!isTextCore && x == 0.0f)
                x = regularWeight;

            // vertex.uv2.y can be between -3 and 3, but we want negative to be less impactful than positive.
            // -3 = -1, -1 = -0.33, 0 = 0, 1 = 1...
            // Shader extraDilate expects a normalized 0..1 value (see UnityUIE.cginc).
            float dilate;
            if (isTextCore)
                dilate = x < 0.0f ? 1.0f : 0.0f;
            else
                dilate = x < 0.0f ? x / 3.0f : x;

            float normalizedDilate = MathUtils.Clamp01((dilate + 1.0f) * 0.25f);

            var tint = vertex.color;
            if (isColorGlyph)
                tint = new Color32(255, 255, 255, tint.a);
            if (isDynamicColor)
                tint = new Color32(255, 255, 255, 255);

            dst = default;
            dst.position = new Vector3(vertex.position.x * inverseScale + posOffset.x, vertex.position.y * inverseScale + posOffset.y);
            dst.uv = new Vector2(vertex.uv0.x, vertex.uv0.y);
            dst.tint = tint;
            dst.flags = isDynamicColor ? VertexFlags.DynamicColorEnabledText : VertexFlags.DynamicColorDisabled;
            dst.circle = new Vector4(normalizedDilate, 0, 0, 0);
        }

        void MakeText(Texture texture, NativeSlice<Vertex> vertices, NativeSlice<ushort> indices, bool isSdf, float sdfScale, float sharpness, bool multiChannel, bool usesPerGlyphTextCoreSettings = false)
        {
            if (isSdf)
                m_MeshGenerationContext.entryRecorder.DrawSdfText(m_MeshGenerationContext.parentEntry, vertices, indices, texture, sdfScale, sharpness, usesPerGlyphTextCoreSettings);
            else
                m_MeshGenerationContext.entryRecorder.DrawRasterText(m_MeshGenerationContext.parentEntry, vertices, indices, texture, multiChannel, usesPerGlyphTextCoreSettings);
        }

        public void DrawRectangle(RectangleParams rectParams, DrawPhase phase = DrawPhase.Content)
        {
            if (rectParams.rect.width < UIRUtility.k_Epsilon || rectParams.rect.height < UIRUtility.k_Epsilon)
                return; // Nothing to draw

            using (k_MarkerDrawRectangle.Auto())
            {
                if (currentElement.panel.contextType == ContextType.Editor)
                    rectParams.color *= rectParams.playmodeTintColor;

                var rectangleJobParameters = new TessellationJobParameters() { isBorderJob = false, phase = phase };
                rectParams.ToNativeParams(out rectangleJobParameters.rectParams);

                rectangleJobParameters.rectParams.texture = m_GCHandlePool.GetIntPtr(rectParams.texture);
                rectangleJobParameters.rectParams.sprite = m_GCHandlePool.GetIntPtr(rectParams.sprite);
                if (rectParams.sprite != null && rectParams.sprite.texture != null)
                {
                    rectangleJobParameters.rectParams.spriteTexture = m_GCHandlePool.GetIntPtr(rectParams.sprite.texture);
                    rectangleJobParameters.rectParams.spriteVertices = m_GCHandlePool.GetIntPtr(rectParams.sprite.vertices);
                    rectangleJobParameters.rectParams.spriteUVs = m_GCHandlePool.GetIntPtr(rectParams.sprite.uv);
                    rectangleJobParameters.rectParams.spriteTriangles = m_GCHandlePool.GetIntPtr(rectParams.sprite.triangles);
                }

                if (rectParams.backgroundRepeatInstanceList != null)
                {
                    rectangleJobParameters.rectParams.backgroundRepeatInstanceListStartIndex = rectParams.backgroundRepeatInstanceListStartIndex;
                    rectangleJobParameters.rectParams.backgroundRepeatInstanceListEndIndex = rectParams.backgroundRepeatInstanceListEndIndex;
                    rectangleJobParameters.rectParams.backgroundRepeatInstanceList = m_GCHandlePool.GetIntPtr(rectParams.backgroundRepeatInstanceList);
                }

                rectangleJobParameters.rectParams.vectorImage = m_GCHandlePool.GetIntPtr(rectParams.vectorImage);

                bool isUsingGradients = rectParams.vectorImage?.atlas != null;
                rectangleJobParameters.rectParams.meshFlags |= isUsingGradients ? (int)MeshFlags.IsUsingVectorImageGradients : (int)MeshFlags.None;

                m_MeshGenerationContext.InsertUnsafeMeshGenerationNode(out var unsafeNode);
                rectangleJobParameters.node = unsafeNode;
                m_TesselationJobParameters.Add(rectangleJobParameters);

            }
        }

        // Rounded-rect tessellation + gradient fragment shader in one entry. The
        // rectParams.texture must be the gradient's color atlas (from the baked VI);
        // per-vertex UVs are rewritten inside the job so barycentric interpolation
        // feeds the SVG-gradient shader's linear/radial math correctly.
        public void DrawGradientRectangle(RectangleParams rectParams, VectorImage gradientVI, BackgroundGradient gradient, Rect gradientRect, float uvScale, DrawPhase phase = DrawPhase.Content)
        {
            if (rectParams.rect.width < UIRUtility.k_Epsilon || rectParams.rect.height < UIRUtility.k_Epsilon)
                return;
            if (gradientVI == null)
                return;

            using (k_MarkerDrawRectangle.Auto())
            {
                if (currentElement.panel.contextType == ContextType.Editor)
                    rectParams.color *= rectParams.playmodeTintColor;

                var jobParameters = new TessellationJobParameters { isBorderJob = false, phase = phase };
                rectParams.ToNativeParams(out jobParameters.rectParams);
                jobParameters.rectParams.texture = m_GCHandlePool.GetIntPtr(rectParams.texture);
                jobParameters.gradientVI = m_GCHandlePool.GetIntPtr(gradientVI);
                jobParameters.gradientUVs = new GradientUVParams(gradient, gradientRect, uvScale);

                m_MeshGenerationContext.InsertUnsafeMeshGenerationNode(out var unsafeNode);
                jobParameters.node = unsafeNode;
                m_TesselationJobParameters.Add(jobParameters);
            }
        }

        public void DrawBorder(BorderParams borderParams, DrawPhase phase = DrawPhase.Content)
        {
            using (k_MarkerDrawBorder.Auto())
            {
                if (currentElement.panel.contextType == ContextType.Editor)
                {
                    borderParams.leftColor *= borderParams.playmodeTintColor;
                    borderParams.topColor *= borderParams.playmodeTintColor;
                    borderParams.rightColor *= borderParams.playmodeTintColor;
                    borderParams.bottomColor *= borderParams.playmodeTintColor;
                }

                var borderJobParams = new TessellationJobParameters() { isBorderJob = true, borderParams = borderParams, phase = phase };
                m_MeshGenerationContext.InsertUnsafeMeshGenerationNode(out var unsafeNode);
                borderJobParams.node = unsafeNode;
                m_TesselationJobParameters.Add(borderJobParams);

            }
        }

        public void DrawBoxShadow(MeshBuilderNative.NativeBoxShadowParams boxShadowParams, Texture profile, DrawPhase phase = DrawPhase.Content)
        {
            var jobParams = new TessellationJobParameters()
            {
                isBoxShadowJob = true,
                boxShadowParams = boxShadowParams,
                boxShadowProfile = m_GCHandlePool.GetIntPtr(profile),
                phase = phase
            };
            m_MeshGenerationContext.InsertUnsafeMeshGenerationNode(out var unsafeNode);
            jobParams.node = unsafeNode;
            m_TesselationJobParameters.Add(jobParams);
        }

        public void DrawVectorImage(VectorImage vectorImage, Vector2 offset, Angle rotationAngle, Vector2 scale, int userData = 0)
        {
            if (vectorImage == null || vectorImage.vertices.Length == 0 || vectorImage.indices.Length == 0)
                return;

            using (k_MarkerDrawVectorImage.Auto())
            {
                m_MeshGenerationContext.AllocateTempMesh(vectorImage.vertices.Length, vectorImage.indices.Length, out NativeSlice<Vertex> vertices, out NativeSlice<ushort> indices);

                bool hasGradients = vectorImage.atlas != null;
                if (hasGradients)
                    m_MeshGenerationContext.entryRecorder.DrawGradients(m_MeshGenerationContext.parentEntry, vertices, indices, vectorImage, DrawPhase.Content, userData);
                else
                    m_MeshGenerationContext.entryRecorder.DrawMesh(m_MeshGenerationContext.parentEntry, vertices, indices, DrawPhase.Content, userData);

                var matrix = Matrix4x4.TRS(offset, Quaternion.AngleAxis(rotationAngle.ToDegrees(), Vector3.forward), new Vector3(scale.x, scale.y, 1.0f));
                bool flipWinding = (scale.x < 0.0f) ^ (scale.y < 0.0f);

                UIRUtility.ConvertSlicesToSpans(vertices, indices, out var vertexSpan, out var indexSpan);

                int vertexCount = vectorImage.vertices.Length;
                for (int i = 0; i < vertexCount; ++i)
                {
                    var v = vectorImage.vertices[i];
                    var p = matrix.MultiplyPoint3x4(v.position);
                    p.z = Vertex.nearZ;
                    vertexSpan[i] = new Vertex {
                        position = p, tint = v.tint, uv = v.uv,
                        svgGradientIndex = (ushort)(v.settingIndex & 0xFFFFu),
                        flags = v.vertexFlags,
                        circle = v.circle
                    };
                }

                if (!flipWinding)
                    indices.CopyFrom(vectorImage.indices);
                else
                {
                    var srcIndices = vectorImage.indices;
                    for (int i = 0; i < srcIndices.Length; i += 3)
                    {
                        indexSpan[i + 0] = srcIndices[i + 0];
                        indexSpan[i + 1] = srcIndices[i + 2];
                        indexSpan[i + 2] = srcIndices[i + 1];
                    }
                }

            }
        }

        public void DrawRectangleRepeat(RectangleParams rectParams, Rect totalRect, float scaledPixelsPerPoint, DrawPhase phase = DrawPhase.Content)
        {
            using (k_MarkerDrawRectangleRepeat.Auto())
            {
                DoDrawRectangleRepeat(ref rectParams, totalRect, scaledPixelsPerPoint, phase);
            }
        }

        // This method should not be called directly. Use the DrawRectangleRepeat wrapper instead which is properly
        // instrumented with performance counters.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void DoDrawRectangleRepeat(ref RectangleParams rectParams, Rect totalRect, float scaledPixelsPerPoint, DrawPhase phase)
        {
            var uv = new Rect(0, 0, 1, 1);

            if (m_RepeatRectUVList == null)
            {
                m_RepeatRectUVList = new List<RepeatRectUV>[2];
                m_RepeatRectUVList[0] = new List<RepeatRectUV>();
                m_RepeatRectUVList[1] = new List<RepeatRectUV>();
            }
            else
            {
                m_RepeatRectUVList[0].Clear();
                m_RepeatRectUVList[1].Clear();
            }

            // Compute the destination size for one repetition before clipping/offset is considered.
            var targetRect = rectParams.rect;
            if (rectParams.backgroundSize.sizeType != BackgroundSizeType.Length)
            {
                if (rectParams.backgroundSize.sizeType == BackgroundSizeType.Contain)
                {
                    float ratioX = totalRect.width / targetRect.width;
                    float ratioY = totalRect.height / targetRect.height;

                    // The source is uniformly scaled to fit inside the total rect.
                    // At this point, we ignore repetitions that may be used to fill the voids.
                    Rect rect = targetRect;
                    if (ratioX < ratioY)
                    {
                        rect.width = totalRect.width;
                        rect.height = targetRect.height * totalRect.width / targetRect.width;
                    }
                    else
                    {
                        rect.width = targetRect.width * totalRect.height / targetRect.height;
                        rect.height = totalRect.height;
                    }

                    targetRect = rect;
                }
                else if (rectParams.backgroundSize.sizeType == BackgroundSizeType.Cover)
                {
                    float ratioX = totalRect.width / targetRect.width;
                    float ratioY = totalRect.height / targetRect.height;

                    // The source is uniformly scaled to completely cover the total rect.
                    // At this point, we ignore cropping, but it will happen later.
                    Rect rect = targetRect;
                    if (ratioX > ratioY)
                    {
                        rect.width = totalRect.width;
                        rect.height = targetRect.height * totalRect.width / targetRect.width;
                    }
                    else
                    {
                        rect.width = targetRect.width * totalRect.height / targetRect.height;
                        rect.height = totalRect.height;
                    }

                    targetRect = rect;
                }
            }
            else
            {
                if (!rectParams.backgroundSize.x.IsNone() || !rectParams.backgroundSize.y.IsNone())
                {
                    if ((!rectParams.backgroundSize.x.IsNone()) && (rectParams.backgroundSize.y.IsAuto()))
                    {
                        Rect rect = targetRect;
                        if (rectParams.backgroundSize.x.unit == LengthUnit.Percent)
                        {
                            rect.width = totalRect.width * rectParams.backgroundSize.x.value / 100.0f;
                            rect.height = rect.width * targetRect.height / targetRect.width;
                        }
                        else if (rectParams.backgroundSize.x.unit == LengthUnit.Pixel)
                        {
                            rect.width = rectParams.backgroundSize.x.value;
                            rect.height = rect.width * targetRect.height / targetRect.width;
                        }
                        targetRect = rect;
                    }
                    else if ((!rectParams.backgroundSize.x.IsNone()) && (!rectParams.backgroundSize.y.IsNone()))
                    {
                        Rect rect = targetRect;
                        if (!rectParams.backgroundSize.x.IsAuto())
                        {
                            if (rectParams.backgroundSize.x.unit == LengthUnit.Percent)
                            {
                                rect.width = totalRect.width * rectParams.backgroundSize.x.value / 100.0f;
                            }
                            else if (rectParams.backgroundSize.x.unit == LengthUnit.Pixel)
                            {
                                rect.width = rectParams.backgroundSize.x.value;
                            }
                        }

                        if (!rectParams.backgroundSize.y.IsAuto())
                        {
                            if (rectParams.backgroundSize.y.unit == LengthUnit.Percent)
                            {
                                rect.height = totalRect.height * rectParams.backgroundSize.y.value / 100.0f;
                            }
                            else if (rectParams.backgroundSize.y.unit == LengthUnit.Pixel)
                            {
                                rect.height = rectParams.backgroundSize.y.value;
                            }

                            if (rectParams.backgroundSize.x.IsAuto())
                            {
                                rect.width = rect.height * targetRect.width / targetRect.height;
                            }
                        }
                        targetRect = rect;
                    }
                }
            }

            // Skip invalid size
            if ((targetRect.size.x <= UIRUtility.k_Epsilon) || (targetRect.size.y <= UIRUtility.k_Epsilon))
            {
                return;
            }

            // Skip empty background
            if ((totalRect.size.x <= UIRUtility.k_Epsilon) || (totalRect.size.y <= UIRUtility.k_Epsilon))
            {
                return;
            }

            // Adjust size when background-repeat is round and other axis background-size is auto
            if ((rectParams.backgroundSize.x.IsAuto()) && (rectParams.backgroundRepeat.y == Repeat.Round))
            {
                float invTargetHeight = 1f / targetRect.height;
                int count = (int)(totalRect.height * invTargetHeight + 0.5f);
                count = Math.Max(count, 1);

                Rect rect = new Rect();
                rect.height = totalRect.height / count;
                rect.width = rect.height * targetRect.width * invTargetHeight;
                targetRect = rect;
            }
            else if ((rectParams.backgroundSize.y.IsAuto()) && (rectParams.backgroundRepeat.x == Repeat.Round))
            {
                float invTargetWidth = 1f / targetRect.width;
                int count = (int)(totalRect.width * invTargetWidth + 0.5f);
                count = Math.Max(count, 1);

                Rect rect = new Rect();
                rect.width = totalRect.width / count;
                rect.height = rect.width * targetRect.height * invTargetWidth;
                targetRect = rect;
            }

            for (int axis = 0; axis < 2; ++axis)
            {
                Repeat repeat = (axis == 0) ? rectParams.backgroundRepeat.x : rectParams.backgroundRepeat.y;

                BackgroundPosition backgroundPosition = (axis == 0) ? rectParams.backgroundPositionX : rectParams.backgroundPositionY;

                float linear_size = 0;
                if (repeat == Repeat.NoRepeat)
                {
                    RepeatRectUV repeatRectUV;
                    Rect rect = targetRect;

                    repeatRectUV.uv = uv;
                    repeatRectUV.rect = rect;
                    linear_size = rect.size[axis];
                    m_RepeatRectUVList[axis].Add(repeatRectUV);
                }
                else if (repeat == Repeat.Repeat)
                {
                    Rect rect = targetRect;

                    // We might attempt to align the texture on the pixel grid. In this process, we will offset the
                    // texture by a fraction of a pixel. For this reason, we add one pixel to the total rect size.
                    int count = (int)((totalRect.size[axis] + 1 / scaledPixelsPerPoint) / targetRect.size[axis]);

                    if (backgroundPosition.keyword == BackgroundPositionKeyword.Center)
                    {
                        // For center, we must keep an odd number of repetitions
                        if ((count & 1) == 1)
                            count += 2;
                        else
                            count++;
                    }
                    else
                    {
                        // For other alignment, always add 2, to avoid changing what's in the center.
                        count += 2;
                    }

                    for (int i = 0; i < count; ++i)
                    {
                        Vector2 r = rect.position;
                        r[axis] = (i * targetRect.size[axis]);
                        rect.position = r;

                        RepeatRectUV s;
                        s.rect = rect;
                        s.uv = uv;

                        linear_size += s.rect.size[axis];

                        m_RepeatRectUVList[axis].Add(s);
                    }
                }
                else if (repeat == Repeat.Space)
                {
                    Rect rect = targetRect;

                    int count = (int)(totalRect.size[axis] / targetRect.size[axis]);

                    if (count >= 0)
                    {
                        RepeatRectUV s;
                        s.rect = rect;
                        s.uv = uv;
                        m_RepeatRectUVList[axis].Add(s);
                        linear_size = targetRect.size[axis];
                    }

                    if (count >= 2)
                    {
                        RepeatRectUV s;

                        Vector2 r = rect.position;
                        r[axis] = totalRect.size[axis] - targetRect.size[axis];
                        rect.position = r;

                        s.rect = rect;
                        s.uv = uv;

                        m_RepeatRectUVList[axis].Add(s);
                        linear_size = totalRect.size[axis];
                    }

                    if (count > 2)
                    {
                        float spaceOffset = (totalRect.size[axis] - targetRect.size[axis] * count) / (count - 1);

                        for (int i = 0; i < (count - 2); ++i)
                        {
                            RepeatRectUV s;
                            Vector2 r = rect.position;
                            r[axis] = (targetRect.size[axis] + spaceOffset) * (1 + i);
                            rect.position = r;

                            s.rect = rect;
                            s.uv = uv;

                            m_RepeatRectUVList[axis].Add(s);
                        }
                    }
                }
                else if (repeat == Repeat.Round)
                {
                    int count = (int)((totalRect.size[axis] + targetRect.size[axis] * 0.5f) / targetRect.size[axis]);
                    count = Math.Max(count, 1);

                    float new_size = (totalRect.size[axis] / count);

                    if (backgroundPosition.keyword == BackgroundPositionKeyword.Center)
                    {
                        if ((count & 1) == 1)
                        {
                            count += 2;
                        }
                        else
                        {
                            count++;
                        }
                    }
                    else
                    {
                        count++;
                    }

                    Rect rect = targetRect;
                    Vector2 d = rect.size;

                    d[axis] = new_size;
                    rect.size = d;
                    targetRect = rect;

                    for (int i = 0; i < count; ++i)
                    {
                        RepeatRectUV s;
                        Vector2 r = rect.position;
                        r[axis] = new_size * i;
                        rect.position = r;
                        s.rect = rect;
                        s.uv = uv;
                        m_RepeatRectUVList[axis].Add(s);

                        linear_size += s.rect.size[axis];
                    }
                }

                // Adjust for position
                float offset = 0;
                bool alignToGrid = false;

                if (backgroundPosition.keyword == BackgroundPositionKeyword.Center)
                {
                    offset = (totalRect.size[axis] - linear_size) * 0.5f;
                    alignToGrid = true;
                }
                else if (repeat != Repeat.Space)
                {
                    if (backgroundPosition.offset.unit == LengthUnit.Percent)
                    {
                        offset = (totalRect.size[axis] - targetRect.size[axis]) * backgroundPosition.offset.value / 100.0f;
                        alignToGrid = true;
                    }
                    else if (backgroundPosition.offset.unit == LengthUnit.Pixel)
                    {
                        offset = backgroundPosition.offset.value;
                    }

                    if ((backgroundPosition.keyword == BackgroundPositionKeyword.Right) || (backgroundPosition.keyword == BackgroundPositionKeyword.Bottom))
                    {
                        offset = (totalRect.size[axis] - linear_size) - offset;
                    }
                }

                // UUM-36753: we need to round the offset to the nearest pixel. Otherwise, when the texture
                // junctions are not pixel aligned, we get a seam because of the blending with the background.
                // If the mesh is transformed (e.g. dynamic transform or nudging), the issues is likely to happen
                // again though. The ultimate fix will be to modify the generation algorithm to avoid blending
                // with arc-aa in the seams.
                //
                // Note that this doesn't work for non-rectangular sprites and vector images because their size
                // is based on their mesh, which can be of non-integer size. As a result, the provided rect is
                // fractional and we can't round it in a way that makes sense.
                if (alignToGrid && rectParams.sprite == null && rectParams.vectorImage == null)
                {
                    // If the height of the rect is not an integer, it's not worth aligning at all because the end
                    // is doomed to not be aligned on the pixel grid.
                    float sizeInPixels = targetRect.size[axis] * scaledPixelsPerPoint;
                    if (Mathf.Abs(Mathf.Round(sizeInPixels) - sizeInPixels) < 0.001f)
                    {
                        offset = AlignmentUtils.CeilToPixelGrid(offset, scaledPixelsPerPoint);
                    }
                }

                // adjust offset position for repeat and round
                if (repeat == Repeat.Repeat || repeat == Repeat.Round)
                {
                    float size = targetRect.size[axis];
                    if (size > UIRUtility.k_Epsilon)
                    {
                        if (offset < -size)
                        {
                            int mod = (int)(-offset / size);
                            offset += mod * size;
                        }

                        if (offset > 0.0f)
                        {
                            int mod = (int)(offset / size);
                            offset -= (1 + mod) * size;
                        }
                    }
                }

                for (int i = 0; i < m_RepeatRectUVList[axis].Count; ++i)
                {
                    RepeatRectUV item = m_RepeatRectUVList[axis][i];
                    Vector2 pos = item.rect.position;

                    pos[axis] += offset;
                    item.rect.position = pos;
                    m_RepeatRectUVList[axis][i] = item;
                }
            }

            Rect originalUV = new Rect(uv);
            int totalRepeatCount = m_RepeatRectUVList[1].Count * m_RepeatRectUVList[0].Count;
            if (totalRepeatCount > 1)
            {
                if (rectParams.vectorImage == null)
                {
                    if (m_BackgroundRepeatInstanceList == null)
                    {
                        m_BackgroundRepeatInstanceList = new NativePagedList<BackgroundRepeatInstance>(8, k_MemoryLabelName, Allocator.Persistent, Allocator.TempJob);
                    }
                    rectParams.backgroundRepeatInstanceList = m_BackgroundRepeatInstanceList;
                    rectParams.backgroundRepeatInstanceListStartIndex = m_BackgroundRepeatInstanceList.GetCount();
                }
            }

            int currentTotalRepeatCount = 0;

            foreach (var y in m_RepeatRectUVList[1])
            {
                targetRect.y = y.rect.y;
                targetRect.height = y.rect.height;
                uv.y = y.uv.y;
                uv.height = y.uv.height;

                if (targetRect.y < totalRect.y)
                {
                    float left = totalRect.y - targetRect.y;
                    float right = targetRect.height - left;

                    float total = left + right;
                    float new_height = originalUV.height * right / total;
                    float new_y = originalUV.height * left / total;

                    uv.y = new_y + originalUV.y;
                    uv.height = new_height;

                    targetRect.y = totalRect.y;
                    targetRect.height = right;
                }

                if (targetRect.yMax > totalRect.yMax)
                {
                    float right = targetRect.yMax - totalRect.yMax;
                    float left = targetRect.height - right;
                    float total = left + right;

                    float new_height = uv.height * left / total;
                    uv.height = new_height;
                    uv.y = uv.yMax - new_height;
                    targetRect.height = left;
                }

                if (rectParams.vectorImage == null)
                {
                    // offset y
                    float before = uv.y - originalUV.y;
                    float after = originalUV.yMax - uv.yMax;
                    uv.y += (after - before);
                }

                foreach (var x in m_RepeatRectUVList[0])
                {
                    targetRect.x = x.rect.x;
                    targetRect.width = x.rect.width;
                    uv.x = x.uv.x;
                    uv.width = x.uv.width;

                    if (targetRect.x < totalRect.x)
                    {
                        float left = totalRect.x - targetRect.x;
                        float right = targetRect.width - left;

                        float total = left + right;
                        float new_width = uv.width * right / total;
                        float new_x = originalUV.x + originalUV.width * left / total;

                        uv.x = new_x;
                        uv.width = new_width;

                        targetRect.x = totalRect.x;
                        targetRect.width = right;
                    }

                    if (targetRect.xMax > totalRect.xMax)
                    {
                        float right = targetRect.xMax - totalRect.xMax;
                        float left = targetRect.width - right;
                        float total = left + right;

                        float new_width = uv.width * left / total;
                        uv.width = new_width;
                        targetRect.width = left;
                    }

                    StampRectangleWithSubRect(rectParams, targetRect, totalRect, uv, ref rectParams.backgroundRepeatInstanceList, phase);
                    currentTotalRepeatCount++;

                    // Make sure to do some work in parallel
                    if (rectParams.backgroundRepeatInstanceList != null)
                    {
                        if (currentTotalRepeatCount  > 60)
                        {
                            currentTotalRepeatCount = 0;

                            rectParams.backgroundRepeatInstanceListEndIndex = m_BackgroundRepeatInstanceList.GetCount();
                            DrawRectangle(rectParams, phase);

                            rectParams.backgroundRepeatInstanceListStartIndex = rectParams.backgroundRepeatInstanceListEndIndex;
                        }
                    }
                }
            }

            if (rectParams.backgroundRepeatInstanceList != null && currentTotalRepeatCount > 0)
            {
                rectParams.backgroundRepeatInstanceListEndIndex = m_BackgroundRepeatInstanceList.GetCount();
                DrawRectangle(rectParams, phase);
            }
        }

        void StampRectangleWithSubRect(RectangleParams rectParams, Rect targetRect, Rect totalRect, Rect targetUV, ref NativePagedList<BackgroundRepeatInstance> backgroundRepeatInstanceList, DrawPhase phase)
        {
            const float epsilon = 0.001f;

            if (targetRect.width < epsilon || targetRect.height < epsilon)
                return;

            // Remap the subRect inside the targetRect
            var fullRect = targetRect;
            fullRect.size /= targetUV.size;
            fullRect.position -= new Vector2(targetUV.position.x, 1.0f - targetUV.position.y - targetUV.size.y) * fullRect.size;

            var subRect = rectParams.subRect;
            subRect.position *= fullRect.size;
            subRect.position += fullRect.position;
            subRect.size *= fullRect.size;

            if (rectParams.HasSlices(epsilon))
            {
                // Use the full target rect when working with slices. The content will stretch to the full target.
                rectParams.backgroundRepeatRect = Rect.zero;
                rectParams.rect = targetRect;
            }
            else
            {
                // Find where the subRect intersects with the targetRect.
                var rect = RectangleParams.RectIntersection(subRect, targetRect);
                if (rect.size.x < epsilon || rect.size.y < epsilon)
                    return;

                if (rect.size != subRect.size)
                {
                    // There was an intersection, we need to adjust the UVs
                    var sizeRatio = rect.size / subRect.size;
                    var newUVSize = rectParams.uv.size * sizeRatio;
                    var uvDiff = rectParams.uv.size - newUVSize;
                    if (rect.x > subRect.x)
                    {
                        float overflow = ((subRect.xMax - rect.xMax) / subRect.width) * rectParams.uv.size.x;
                        rectParams.uv.x += uvDiff.x - overflow;
                    }
                    if (rect.yMax < subRect.yMax)
                    {
                        float overflow = ((rect.y - subRect.y) / subRect.height) * rectParams.uv.size.y;
                        rectParams.uv.y += uvDiff.y - overflow;
                    }

                    rectParams.uv.size = newUVSize;
                }

                if (rectParams.vectorImage != null)
                {
                    rectParams.backgroundRepeatRect = Rect.zero;
                    rectParams.rect = rect;
                }
                else
                {
                    if (totalRect == rect)
                    {
                        rectParams.backgroundRepeatRect = Rect.zero;
                    }
                    else
                    {
                        rectParams.backgroundRepeatRect = rect;
                    }

                    rectParams.rect = totalRect;
                }
            }

            if (rectParams.vectorImage == null && backgroundRepeatInstanceList != null)
            {
                BackgroundRepeatInstance rect;
                rect.rect = rectParams.rect;
                rect.backgroundRepeatRect = rectParams.backgroundRepeatRect;
                rect.uv = rectParams.uv;
                backgroundRepeatInstanceList.Add(rect);
            }
            else
            {
                DrawRectangle(rectParams, phase);
            }
        }

        static void AdjustSpriteWinding(Vector2[] vertices, UInt16[] indices, Span<UInt16> newIndices)
        {
            for (int i = 0; i < indices.Length; i += 3)
            {
                var v0 = (Vector3)vertices[indices[i]];
                var v1 = (Vector3)vertices[indices[i + 1]];
                var v2 = (Vector3)vertices[indices[i + 2]];

                var v = (v1 - v0).normalized;
                var w = (v2 - v0).normalized;
                var c = Vector3.Cross(v, w);
                if (c.z >= 0.0f)
                {
                    newIndices[i] = indices[i + 1];
                    newIndices[i + 1] = indices[i];
                    newIndices[i + 2] = indices[i + 2];
                }
                else
                {
                    newIndices[i] = indices[i];
                    newIndices[i + 1] = indices[i + 1];
                    newIndices[i + 2] = indices[i + 2];
                }
            }
        }

        public void ScheduleJobs(MeshGenerationContext mgc)
        {
            int parameterCount = m_TesselationJobParameters.Count;
            if (parameterCount == 0)
                return;

            if (m_JobParameters.Length < parameterCount)
            {
                m_JobParameters.Dispose();
                m_JobParameters = new NativeArray<TessellationJobParameters>(parameterCount, k_MemoryLabel, NativeArrayOptions.UninitializedMemory);
            }

            for (int i = 0; i < parameterCount; ++i)
                m_JobParameters[i] = m_TesselationJobParameters[i];
            m_TesselationJobParameters.Clear();

            var job = new TessellationJob() { jobParameters = m_JobParameters.Slice(0, parameterCount) };
            mgc.GetTempMeshAllocator(out job.allocator);

            var jobHandle = job.Schedule(parameterCount, 1);

            mgc.AddMeshGenerationJob(jobHandle);
            mgc.AddMeshGenerationCallback(m_OnMeshGenerationDelegate, null, MeshGenerationCallbackType.Work, true);
        }

        UIR.MeshGenerationCallback m_OnMeshGenerationDelegate;
        void OnMeshGeneration(MeshGenerationContext ctx, object data)
        {
            if (m_BackgroundRepeatInstanceList != null)
            {
                m_BackgroundRepeatInstanceList.Reset();
            }
            m_GCHandlePool.ReturnAll();
        }

        // Just the fields the UV-rewrite pass needs — no managed refs so
        // TessellationJobParameters stays unmanaged.
        internal struct GradientUVParams
        {
            public GradientType type;
            public float angle;
            public bool angleIsToCorner;
            public Vector2 position;
            public BackgroundGradientShape shape;
            public BackgroundGradientSize size;
            public Rect rect; // source rect for element-fraction computation
            public float uvScale;

            public GradientUVParams(in BackgroundGradient gradient, Rect rect, float uvScale)
            {
                type = gradient.type;
                angle = gradient.angle;
                angleIsToCorner = gradient.angleIsToCorner;
                position = gradient.position;
                shape = gradient.shape;
                size = gradient.size;
                this.rect = rect;
                this.uvScale = uvScale;
            }

            public Vector2 UVAt(Vector2 frac)
            {
                if (type == GradientType.Radial)
                {
                    var center = new Vector2(0.5f, 0.5f);
                    return center + (BackgroundGradientBaker.RadialUV(frac, position, size, shape, rect.size) - center) * uvScale;
                }

                var uv = BackgroundGradientBaker.LinearUV(frac, angle, angleIsToCorner, rect.size);
                uv.x *= uvScale;
                return uv;
            }
        }

        internal struct TessellationJobParameters
        {
            public bool isBorderJob;
            public bool isBoxShadowJob;
            public DrawPhase phase;
            public MeshBuilderNative.NativeRectParams rectParams;
            public MeshGenerator.BorderParams borderParams;
            public MeshBuilderNative.NativeBoxShadowParams boxShadowParams;
            public IntPtr boxShadowProfile;
            public UnsafeMeshGenerationNode node;
            // Non-zero when the rect should be rendered as a gradient. Post-tessellation,
            // per-vertex UVs are rewritten from element-fraction to gradient-parameter space
            // and the entry is recorded as DrawGradients (which shares the SVG-gradient
            // fragment path with existing corner-arc clipping).
            public IntPtr gradientVI;
            public GradientUVParams gradientUVs;
        }
        List<TessellationJobParameters> m_TesselationJobParameters = new(256);

        internal struct TessellationJob : IJobParallelFor
        {
            [ReadOnly] public TempMeshAllocator allocator;
            [ReadOnly] public NativeSlice<TessellationJobParameters> jobParameters;

            public unsafe void Execute(int i)
            {
                var jobParams = jobParameters[i];

                if (jobParams.isBorderJob)
                {
                    DrawBorder(jobParams.node, ref jobParams.borderParams, jobParams.phase);
                }
                else if (jobParams.isBoxShadowJob)
                {
                    DrawMeshData(jobParams.node, MeshBuilderNative.MakeBoxShadow(ref jobParams.boxShadowParams),
                        ExtractHandle<Texture>(jobParams.boxShadowProfile), TextureOptions.SkipDynamicAtlas, jobParams.phase);
                }
                else
                {
                    ref var rectParams = ref jobParams.rectParams;
                    if (jobParams.gradientVI != IntPtr.Zero)
                        DrawGradientRectangle(jobParams.node, ref rectParams, ExtractHandle<Texture>(rectParams.texture),
                            ExtractHandle<VectorImage>(jobParams.gradientVI), jobParams.gradientUVs, jobParams.phase);
                    else if (rectParams.vectorImage != IntPtr.Zero)
                        DrawVectorImage(jobParams.node, ref rectParams, ExtractHandle<VectorImage>(rectParams.vectorImage), jobParams.phase);
                    else if (rectParams.sprite != IntPtr.Zero)
                        DrawSprite(jobParams.node, ref rectParams, ExtractHandle<Sprite>(rectParams.sprite), jobParams.phase);
                    else
                        DrawRectangle(jobParams.node, ref rectParams, ExtractHandle<Texture>(rectParams.texture), jobParams.phase);
                }
            }

            T ExtractHandle<T>(IntPtr handlePtr) where T : class
            {
                var handle = handlePtr != IntPtr.Zero ? GCHandle.FromIntPtr(handlePtr) : new GCHandle();
                return handle.IsAllocated ? handle.Target as T : null;
            }

            void DrawBorder(UnsafeMeshGenerationNode node, ref BorderParams borderParams, DrawPhase phase)
            {
                borderParams.ToNativeParams(out MeshBuilderNative.NativeBorderParams nativeBorderParams);
                DrawMeshData(node, MeshBuilderNative.MakeBorder(ref nativeBorderParams), null, TextureOptions.None, phase);
            }

            void DrawMeshData(UnsafeMeshGenerationNode node, MeshWriteDataInterface meshData, Texture texture, TextureOptions textureOptions, DrawPhase phase)
            {
                if (meshData.vertexCount == 0 || meshData.indexCount == 0)
                    return;

                NativeSlice<Vertex> nativeVertices;
                NativeSlice<UInt16> nativeIndices;
                unsafe
                {
                    nativeVertices = UIRenderDevice.PtrToSlice<Vertex>((void*)meshData.vertices, meshData.vertexCount);
                    nativeIndices = UIRenderDevice.PtrToSlice<UInt16>((void*)meshData.indices, meshData.indexCount);
                }
                if (nativeVertices.Length == 0 || nativeIndices.Length == 0)
                    return;

                allocator.AllocateTempMesh(nativeVertices.Length, nativeIndices.Length, out var vertices, out var indices);

                Debug.Assert(vertices.Length == nativeVertices.Length);
                Debug.Assert(indices.Length == nativeIndices.Length);
                vertices.CopyFrom(nativeVertices);
                indices.CopyFrom(nativeIndices);

                node.DrawMesh(vertices, indices, texture, textureOptions, phase);
            }

            void DrawRectangle(UnsafeMeshGenerationNode node, ref MeshBuilderNative.NativeRectParams rectParams, Texture tex, DrawPhase phase)
            {
                bool skipAtlas = (rectParams.meshFlags & (int)MeshFlags.SkipDynamicAtlas) == (int)MeshFlags.SkipDynamicAtlas;
                TextureOptions textureOptions = skipAtlas ? TextureOptions.SkipDynamicAtlas : TextureOptions.None;

                if (rectParams.backgroundRepeatInstanceList != IntPtr.Zero)
                {
                    GCHandle handle = (GCHandle)rectParams.backgroundRepeatInstanceList;
                    NativePagedList<BackgroundRepeatInstance> list = (handle.Target as NativePagedList<BackgroundRepeatInstance>);

                    int rectCount = rectParams.backgroundRepeatInstanceListEndIndex - rectParams.backgroundRepeatInstanceListStartIndex;

                    // In the best case, we suppose we will have all simple quads (2 triangles) after the tessellation.
                    int freeVertices = Math.Min(4 * rectCount, (int)UIRenderDevice.maxVerticesPerPage);
                    int freeIndices = Math.Min(6 * rectCount, (int)UIRenderDevice.maxVerticesPerPage * 3);
                    int nextVerticesAllocSize = freeVertices;
                    int nextIndicesAllocSize = freeIndices;

                    allocator.AllocateTempMesh(nextVerticesAllocSize, nextIndicesAllocSize, out var vertices, out var indices);

                    NativePagedList<BackgroundRepeatInstance>.Enumerator enumerator = new(list, rectParams.backgroundRepeatInstanceListStartIndex);

                    for (int i = 0; i < rectCount; ++i)
                    {
                        MeshWriteDataInterface meshData;

                        Debug.Assert(enumerator.HasNext());

                        BackgroundRepeatInstance rect = enumerator.GetNext();
                        rectParams.rect = rect.rect;
                        rectParams.backgroundRepeatRect = rect.backgroundRepeatRect;
                        rectParams.uv = rect.uv;

                        if (rectParams.texture != IntPtr.Zero)
                            meshData = MeshBuilderNative.MakeTexturedRect(ref rectParams);
                        else
                            meshData = MeshBuilderNative.MakeSolidRect(ref rectParams);

                        if (meshData.vertexCount == 0 || meshData.indexCount == 0)
                            continue;

                        NativeSlice<Vertex> nativeVertices;
                        NativeSlice<UInt16> nativeIndices;
                        unsafe
                        {
                            nativeVertices = UIRenderDevice.PtrToSlice<Vertex>((void*)meshData.vertices, meshData.vertexCount);
                            nativeIndices = UIRenderDevice.PtrToSlice<UInt16>((void*)meshData.indices, meshData.indexCount);
                        }

                        // If we do not have enough freeVertex and freeIndices, we must draw what we have
                        // accumulated and allocation a new mesh with twice the size.
                        if (freeVertices < meshData.vertexCount || freeIndices < meshData.indexCount)
                        {
                            if ((vertices.Length - freeVertices) > 0 && (indices.Length - freeIndices) > 0)
                            {
                                node.DrawMesh(
                                    vertices.Slice(0, vertices.Length - freeVertices),
                                    indices.Slice(0, indices.Length - freeIndices),
                                    tex, textureOptions, phase);
                            }

                            nextVerticesAllocSize = Math.Min(Math.Max(meshData.vertexCount, nextVerticesAllocSize) * 2, (int)UIRenderDevice.maxVerticesPerPage);
                            nextIndicesAllocSize = Math.Min(Math.Max(meshData.indexCount, nextIndicesAllocSize) * 2, (int)UIRenderDevice.maxVerticesPerPage * 3);

                            allocator.AllocateTempMesh(nextVerticesAllocSize, nextIndicesAllocSize, out vertices, out indices);

                            freeVertices = nextVerticesAllocSize;
                            freeIndices = nextIndicesAllocSize;
                        }

                        // Accumulate the new mesh in the existing allocation.
                        int start = vertices.Length - freeVertices;
                        unsafe
                        {
                            void* dstv = (void*)(((Vertex*)vertices.GetUnsafePtr()) + start);
                            int sizev = meshData.vertexCount * sizeof(Vertex);
                            UnsafeUtility.MemCpy(dstv, nativeVertices.GetUnsafePtr(), sizev);
                        }

                        // Make sure we offset the indices to correctly draw the new mesh.
                        ushort offset = (ushort)start;
                        start = indices.Length - freeIndices;
                        UIRUtility.ConvertSlicesToSpans(vertices, indices, out _, out var indexSpan);
                        unsafe
                        {
                            var srcIndexSpan = new ReadOnlySpan<ushort>(nativeIndices.GetUnsafePtr(), meshData.indexCount);
                            for (int j = 0; j < meshData.indexCount; ++j)
                                indexSpan[start + j] = (ushort)(srcIndexSpan[j] + offset);
                        }

                        freeVertices -= meshData.vertexCount;
                        freeIndices -= meshData.indexCount;
                    }

                    if ((vertices.Length - freeVertices) > 0 && (indices.Length - freeIndices) > 0)
                    {
                        node.DrawMesh(
                           vertices.Slice(0, vertices.Length - freeVertices),
                            indices.Slice(0, indices.Length - freeIndices),
                            tex, textureOptions, phase);
                    }
                }
                else
                {
                    MeshWriteDataInterface meshData;
                    if (rectParams.texture != IntPtr.Zero)
                        meshData = MeshBuilderNative.MakeTexturedRect(ref rectParams);
                    else
                        meshData = MeshBuilderNative.MakeSolidRect(ref rectParams);

                    if (meshData.vertexCount == 0 || meshData.indexCount == 0)
                        return;

                    NativeSlice<Vertex> nativeVertices;
                    NativeSlice<UInt16> nativeIndices;
                    unsafe
                    {
                        nativeVertices = UIRenderDevice.PtrToSlice<Vertex>((void*)meshData.vertices, meshData.vertexCount);
                        nativeIndices = UIRenderDevice.PtrToSlice<UInt16>((void*)meshData.indices, meshData.indexCount);
                    }
                    if (nativeVertices.Length == 0 || nativeIndices.Length == 0)
                        return;

                    allocator.AllocateTempMesh(nativeVertices.Length, nativeIndices.Length, out var vertices, out var indices);

                    Debug.Assert(vertices.Length == nativeVertices.Length);
                    Debug.Assert(indices.Length == nativeIndices.Length);
                    vertices.CopyFrom(nativeVertices);
                    indices.CopyFrom(nativeIndices);

                    node.DrawMesh(vertices, indices, tex, textureOptions, phase);
                }
            }

            // Tessellates a rounded rect (so we get arc-aa data on the vertices) then rewrites per-vertex UVs
            // into gradient-parameter space.
            void DrawGradientRectangle(UnsafeMeshGenerationNode node, ref MeshBuilderNative.NativeRectParams rectParams,
                Texture tex, VectorImage gradientVI, GradientUVParams uvp, DrawPhase phase)
            {
                var meshData = MeshBuilderNative.MakeTexturedRect(ref rectParams);
                if (meshData.vertexCount == 0 || meshData.indexCount == 0)
                    return;

                NativeSlice<Vertex> nativeVertices;
                NativeSlice<UInt16> nativeIndices;
                unsafe
                {
                    nativeVertices = UIRenderDevice.PtrToSlice<Vertex>((void*)meshData.vertices, meshData.vertexCount);
                    nativeIndices = UIRenderDevice.PtrToSlice<UInt16>((void*)meshData.indices, meshData.indexCount);
                }
                if (nativeVertices.Length == 0 || nativeIndices.Length == 0)
                    return;

                allocator.AllocateTempMesh(nativeVertices.Length, nativeIndices.Length, out var vertices, out var indices);
                indices.CopyFrom(nativeIndices);

                float invW = uvp.rect.width > 1e-6f ? 1f / uvp.rect.width : 0f;
                float invH = uvp.rect.height > 1e-6f ? 1f / uvp.rect.height : 0f;

                for (int i = 0; i < nativeVertices.Length; ++i)
                {
                    var v = nativeVertices[i];
                    // Vertex position → element-fraction (with rect.min at (0,0), rect.max at (1,1)).
                    var frac = new Vector2(
                        (v.position.x - uvp.rect.xMin) * invW,
                        (v.position.y - uvp.rect.yMin) * invH);
                    v.uv = uvp.UVAt(frac);
                    vertices[i] = v;
                }

                node.DrawGradientsInternal(vertices, indices, gradientVI, phase);
            }

            void DrawSprite(UnsafeMeshGenerationNode node, ref MeshBuilderNative.NativeRectParams rectParams, Sprite sprite, DrawPhase phase)
            {
                if (rectParams.spriteTexture == IntPtr.Zero)
                    return; // Textureless sprites not supported, should use VectorImage instead

                var spriteTexture = ExtractHandle<Texture2D>(rectParams.spriteTexture);
                var spriteVertices = ExtractHandle<Vector2[]>(rectParams.spriteVertices);
                var spriteUV = ExtractHandle<Vector2[]>(rectParams.spriteUVs);
                var spriteIndices = ExtractHandle<UInt16[]>(rectParams.spriteTriangles);

                if (spriteIndices?.Length == 0)
                    return;

                var vertexCount = spriteVertices.Length;
                allocator.AllocateTempMesh(vertexCount, spriteIndices.Length, out NativeSlice<Vertex> vertices, out NativeSlice<UInt16> indices);

                UIRUtility.ConvertSlicesToSpans(vertices, indices, out var vertexSpan, out var indexSpan);

                AdjustSpriteWinding(spriteVertices, spriteIndices, indexSpan);

                var colorId = rectParams.colorId;

                // UUM-136987 Dynamic color is now applied as a multiplier tint, so we
                // need to force the mesh color to white.
                var color = (colorId.isValid != 0) ? Color.white : rectParams.color;

                bool isDynamicColor = colorId.isValid != 0;
                VertexFlags flags = isDynamicColor ? VertexFlags.DynamicColorEnabled : VertexFlags.DynamicColorDisabled;
                ushort dynamicColorId = colorId.id;

                for (int i = 0; i < vertexCount; ++i)
                {
                    var v = spriteVertices[i];
                    v -= rectParams.spriteGeomRect.position;
                    v /= rectParams.spriteGeomRect.size;
                    v.y = 1.0f - v.y;
                    v *= rectParams.rect.size;
                    v += rectParams.rect.position;

                    vertexSpan[i] = new Vertex
                    {
                        position = new Vector3(v.x, v.y, Vertex.nearZ),
                        tint = color,
                        uv = spriteUV[i],
                        dynamicColorOrTextCoreId = dynamicColorId,
                        flags = flags,
                    };
                }

                var meshFlags = (MeshGenerationContext.MeshFlags)rectParams.meshFlags;
                bool skipAtlas = (meshFlags & MeshGenerationContext.MeshFlags.SkipDynamicAtlas) != 0;

                node.DrawMesh(vertices, indices, spriteTexture, skipAtlas ? TextureOptions.SkipDynamicAtlas : TextureOptions.None, phase);
            }

            const int k_MaxStackVectorVertices = 128;   // 8 KB of stack on the tessellation worker

            void DrawVectorImage(UnsafeMeshGenerationNode node, ref MeshBuilderNative.NativeRectParams rectParams, VectorImage vi, DrawPhase phase)
            {
                bool isUsingGradients = (rectParams.meshFlags & (int)MeshGenerationContext.MeshFlags.IsUsingVectorImageGradients) != 0;

                var srcVertices = vi.vertices;
                int vertexCount = srcVertices.Length;
                MeshWriteDataInterface meshData;
                var heapVertices = vertexCount > k_MaxStackVectorVertices
                    ? new NativeArray<Vertex>(vertexCount, Allocator.Temp, NativeArrayOptions.UninitializedMemory)
                    : default;
                try
                {
                    Span<Vertex> svgVertices = heapVertices.IsCreated ? heapVertices.AsSpan() : stackalloc Vertex[vertexCount];
                    for (int i = 0; i < vertexCount; ++i)
                    {
                        ref readonly var v = ref srcVertices[i];
                        svgVertices[i] = new Vertex() {
                            position = v.position,
                            tint = v.tint,
                            uv = v.uv,
                            svgGradientIndex = (ushort)(v.settingIndex & 0xFFFFu),
                            flags = v.vertexFlags,
                            circle = v.circle
                        };
                    }

                    if (rectParams.leftSlice <= UIRUtility.k_Epsilon &&
                        rectParams.topSlice <= UIRUtility.k_Epsilon &&
                        rectParams.rightSlice <= UIRUtility.k_Epsilon &&
                        rectParams.bottomSlice <= UIRUtility.k_Epsilon)
                    {
                        meshData = MeshBuilderNative.MakeVectorGraphicsStretchBackground(svgVertices, vi.indices, vi.size.x, vi.size.y, rectParams.rect, rectParams.uv, rectParams.scaleMode, rectParams.color, rectParams.colorId);
                    }
                    else
                    {
                        var sliceLTRB = new Vector4(rectParams.leftSlice, rectParams.topSlice, rectParams.rightSlice, rectParams.bottomSlice);
                        meshData = MeshBuilderNative.MakeVectorGraphics9SliceBackground(svgVertices, vi.indices, vi.size.x, vi.size.y, rectParams.rect, sliceLTRB, rectParams.color, rectParams.colorId);
                    }
                }
                finally
                {
                    if (heapVertices.IsCreated)
                        heapVertices.Dispose();
                }

                NativeSlice<Vertex> nativeVertices;
                NativeSlice<UInt16> nativeIndices;
                unsafe
                {
                    nativeVertices = UIRenderDevice.PtrToSlice<Vertex>((void*)meshData.vertices, meshData.vertexCount);
                    nativeIndices = UIRenderDevice.PtrToSlice<UInt16>((void*)meshData.indices, meshData.indexCount);
                }
                if (nativeVertices.Length == 0 || nativeIndices.Length == 0)
                    return;

                allocator.AllocateTempMesh(nativeVertices.Length, nativeIndices.Length, out var vertices, out var indices);

                Debug.Assert(vertices.Length == nativeVertices.Length);
                Debug.Assert(indices.Length == nativeIndices.Length);
                vertices.CopyFrom(nativeVertices);
                indices.CopyFrom(nativeIndices);

                if (isUsingGradients)
                    node.DrawGradientsInternal(vertices, indices, vi, phase);
                else
                    node.DrawMesh(vertices, indices, null, TextureOptions.None, phase);
            }
        }

        #region Dispose Pattern

        internal bool disposed { get; private set; }


        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        void Dispose(bool disposing)
        {
            if (disposed)
                return;

            if (disposing)
            {
                if (m_BackgroundRepeatInstanceList != null)
                {
                    m_BackgroundRepeatInstanceList.Dispose();
                }
                m_GCHandlePool.Dispose();
                m_JobParameters.Dispose();
                m_NativeTextBuffer.Dispose();
            }

            disposed = true;
        }

        #endregion // Dispose Pattern
    }
}

#pragma warning restore CS0618
