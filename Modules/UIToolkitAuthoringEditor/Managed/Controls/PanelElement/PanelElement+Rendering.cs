// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using UnityEngine;
using UnityEngine.Assertions;
using UnityEngine.Experimental.Rendering;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace Unity.UIToolkit.Editor;

sealed partial class PanelElement
{
    static readonly Vector2Int k_InitialSize = new (100, 100);

    PanelSettings m_PanelSettings;
    ThemeStyleSheet m_ThemeOverride;
    ThemeStyleSheet m_AppliedTheme;

    Vector2Int m_SubPanelSize = k_InitialSize;
    Vector2 m_Offset = Vector2.zero;
    Vector2 m_Size = k_InitialSize;
    float m_ScaleFactor = 1.0f;

    ColorSpace m_PreviousColorSpace = QualitySettings.activeColorSpace;
    bool m_IsRenderTextureDirty = true;
    RenderTexture m_RenderTexture;
    bool m_RenderRequested;

    public PanelSettings PanelSettings
    {
        get => m_PanelSettings;
        set
        {
            if (m_PanelSettings == value)
                return;
            m_PanelSettings = value;
            ApplyPanelSettings(m_PanelSettings);
        }
    }

    public ThemeStyleSheet ThemeStyleSheet
    {
        get => m_ThemeOverride;
        set
        {
            // Use ReferenceEquals instead of Unity's == so that assigning actual null when
            // m_ThemeOverride holds a destroyed (fake-null) asset is not swallowed by the
            // early-return guard — Unity's == treats destroyed objects as equal to null.
            if (ReferenceEquals(m_ThemeOverride, value))
                return;
            m_ThemeOverride = value;
            UpdateAppliedTheme();
        }
    }

    void UpdateAppliedTheme()
    {
        var resolved = m_ThemeOverride ?? (m_PanelSettings ? m_PanelSettings.themeStyleSheet : null);
        if (m_AppliedTheme == resolved)
            return;

        // On the visual tree, like a runtime panel's theme: dropdown menus open at the visual tree, outside the sub-root.
        var themeRoot = SubPanel?.visualTree;
        if (m_AppliedTheme && themeRoot != null)
            themeRoot.styleSheets.Remove(m_AppliedTheme);

        m_AppliedTheme = resolved;

        if (m_AppliedTheme && themeRoot != null)
            themeRoot.styleSheets.Insert(0, m_AppliedTheme);
    }

    public Vector2Int SubPanelSize
    {
        get => m_SubPanelSize;
        private set
        {
            if (m_SubPanelSize == value)
                return;
            m_SubPanelSize = value;
            MarkTextureDirty();
        }
    }

    public Vector2 Offset
    {
        get => m_Offset;
        set
        {
            if (m_Offset == value)
                return;
            m_Offset = value;
            subRootVisualElement?.MarkDirtyRepaint();
        }
    }

    public Vector2 Size
    {
        get => m_Size;
        set
        {
            if (m_Size == value)
                return;
            m_Size = value;
            subRootVisualElement?.MarkDirtyRepaint();
        }
    }

    public float ScaleFactor
    {
        get => m_ScaleFactor;
        set
        {
            if (Mathf.Approximately(m_ScaleFactor, value))
                return;
            m_ScaleFactor = value;
            subRootVisualElement?.MarkDirtyRepaint();
        }
    }

    public Overflow ContentOverflowMode
    {
        get => subRootVisualElement?.style.overflow.value ?? Overflow.Visible;
        set
        {
            if (subRootVisualElement == null)
                return;
            subRootVisualElement.style.overflow = value;
        }
    }

    public RenderTexture RenderTexture
    {
        get => m_RenderTexture;
        private set
        {
            if (m_RenderTexture != value)
                DisposeRenderTexture();

            m_RenderTexture = value;
        }
    }

    public float SubPanelPixelsPerPoint
    {
        get => SubPanel.pixelsPerPoint;

        set
        {
            if (!Mathf.Approximately(SubPanel.pixelsPerPoint, value))
            {
                var floatSize = new Vector2(SubPanelSize.x / SubPanel.pixelsPerPoint, SubPanelSize.y/ SubPanel.pixelsPerPoint);

                var intSize = new Vector2Int(Mathf.CeilToInt(floatSize.x * value), Mathf.CeilToInt(floatSize.y * value));
                SubPanel.pixelsPerPoint = value;
                SubPanelSize = intSize;
            }
        }
    }

    public void ResizeRenderTexture(Vector2 size)
    {
        var intSize = new Vector2Int(Mathf.CeilToInt(size.x * SubPanelPixelsPerPoint),
            Mathf.CeilToInt(size.y * SubPanelPixelsPerPoint));

        subRootVisualElement.SetSize(size);
        SubPanelSize = intSize;
    }

    public void FrameUpdate()
    {
        RequestRender();
        TickUpdate();
    }

    // Ticks run outside a GPU frame, so per-frame GPU memory waits for the next frame end; render only on change.
    public void TickUpdate()
    {
        if (SubPanel == null)
            return;
        SubPanel.TickSchedulingUpdaters();
        if (SubPanel.isDirty || m_RenderRequested || (RenderTexture != null && !RenderTexture.IsCreated()))
            RenderSubPanel();
    }

    public void RequestRender() => m_RenderRequested = true;

    void RenderSubPanel()
    {
        SubPanel.Repaint();
        SubPanel.Render();
        m_RenderRequested = false;
    }

    void ApplyPanelSettingsToRuntimePanel(RuntimePanel runtimePanel, PanelSettings panelSettings)
    {
        Assert.IsNotNull(runtimePanel);
        Assert.IsNotNull(panelSettings);

        var actualRenderMode = panelSettings.renderMode;
        try
        {
            panelSettings.renderMode = PanelRenderMode.ScreenSpaceOverlay;

            PanelSettingsUtility.SetPanelPropertiesFromPanelSettings(panelSettings, RenderTexture, runtimePanel);
            // We reset the panel's scale and size here because we want to apply it to the SubRootVisualElement
            // instead. This is because the PanelElement have a concept of a render window analog to a
            // viewport and a canvas. This allows to show overflow in some cases.
            runtimePanel.scale = 1.0f / SubPanelPixelsPerPoint;
            runtimePanel.visualTree.SetSize(SubPanelSize);

            // We calculate the resolved scale manually because we don't want it based on the panel's size,
            // but on a custom root's size.
            var resolvedScale = PanelSettingsUtility.ResolveScale(panelSettings, Size);

            runtimePanel.Root.SetSize(Size * resolvedScale);
            runtimePanel.Root.style.scale = Vector2.one * (ScaleFactor * SubPanelPixelsPerPoint) / resolvedScale;
            runtimePanel.Root.style.transformOrigin = new TransformOrigin(0, 0);
            runtimePanel.Root.style.translate = Offset * SubPanelPixelsPerPoint;

            runtimePanel.panelRenderer.forceGammaRendering = QualitySettings.activeColorSpace == ColorSpace.Gamma;

            // We override these settings because we don't have a main camera to clear the buffer.
            runtimePanel.clearSettings = new PanelClearSettings
            {
                clearColor = true, color = default, clearDepthStencil = true
            };

            // But we apply the clear color on the custom root, if set.
            if (panelSettings.clearColor)
                runtimePanel.Root.style.backgroundColor = panelSettings.colorClearValue;
            else
                runtimePanel.Root.style.backgroundColor = StyleKeyword.Null;
        }
        finally
        {
            panelSettings.renderMode = actualRenderMode;
        }

        UpdateAppliedTheme();
    }

    void ApplyDefaultSettingsToRuntimePanel(RuntimePanel runtimePanel)
    {
        Assert.IsNotNull(runtimePanel);
        runtimePanel.scale = 1.0f / SubPanelPixelsPerPoint;
        runtimePanel.visualTree.SetSize(SubPanelSize);
        runtimePanel.Root.SetSize(Size);
        runtimePanel.Root.style.scale = Vector2.one * (ScaleFactor * SubPanelPixelsPerPoint);
        runtimePanel.Root.style.transformOrigin = new TransformOrigin(0, 0);
        runtimePanel.Root.style.translate = Offset * SubPanelPixelsPerPoint;
        if (runtimePanel.panelRenderer != null)
        {
            runtimePanel.panelRenderer.forceGammaRendering = false;
            runtimePanel.panelRenderer.vertexBudget = 0;
            runtimePanel.panelRenderer.textureSlotCount = TextureSlotCount.Eight;
            runtimePanel.panelRenderer.filterTextureBudget = FilterTextureBudget.Automatic;
        }

        runtimePanel.targetTexture = m_RenderTexture;
        runtimePanel.targetDisplay = 0;
        runtimePanel.SetDrawsInCameras(false);
        runtimePanel.pixelsPerUnit = 100;
        runtimePanel.isFlat = true;
        runtimePanel.clearSettings = new PanelClearSettings { clearDepthStencil = true, clearColor = true, color = Color.clear };
        runtimePanel.referenceSpritePixelsPerUnit = 100.0f;

        if (runtimePanel.dataBindingManager != null)
            runtimePanel.dataBindingManager.logLevel = BindingLogLevel.None;
        if (runtimePanel.atlas is DynamicAtlas atlas)
        {
            atlas.minAtlasSize = 0;
            atlas.maxAtlasSize = 0;
            atlas.maxSubTextureSize = 0;
            atlas.activeFilters = DynamicAtlasFilters.None;
            atlas.customFilter = null;
        }
        UpdateAppliedTheme();
    }

    void ApplyPanelSettings(PanelSettings panelSettings)
    {
        UpdateRenderTexture();
        switch (SubPanel)
        {
            case RuntimePanel runtimePanel:
                if (panelSettings)
                    ApplyPanelSettingsToRuntimePanel(runtimePanel, panelSettings);
                else
                    ApplyDefaultSettingsToRuntimePanel(runtimePanel);

                break;
            // case PanelElement.EditorPanel editorPanel:
            //     break;
        }
    }

    void MarkTextureDirty()
    {
        m_IsRenderTextureDirty = true;
    }

    void UpdateRenderTexture()
    {
        if (m_IsRenderTextureDirty || RenderTexture == null || m_PreviousColorSpace != QualitySettings.activeColorSpace)
        {
            CreateRenderTexture();
            style.backgroundImage = Background.FromRenderTexture(RenderTexture);
            m_IsRenderTextureDirty = false;
        }

        m_PreviousColorSpace = QualitySettings.activeColorSpace;
    }

    internal static GraphicsFormat GetRenderTextureGraphicsFormat()
    {
        return GetRenderTextureGraphicsFormat(QualitySettings.activeColorSpace);
    }

    internal static GraphicsFormat GetRenderTextureGraphicsFormat(ColorSpace colorSpace)
    {
        return colorSpace == ColorSpace.Linear ? GraphicsFormat.R8G8B8A8_SRGB : GraphicsFormat.R8G8B8A8_UNorm;
    }

    void CreateRenderTexture()
    {
        try
        {
            if (SubPanelSize.x == 0 || SubPanelSize.y == 0)
            {
                if (RenderTexture != null)
                {
                    RenderTexture.Release();
                    Object.DestroyImmediate(RenderTexture);
                    RenderTexture = null;
                }
            }
            else
            {
                var depthStencilFormat = GraphicsFormatUtility.GetDepthStencilFormat(24, 8);
                var descriptor = new RenderTextureDescriptor(m_SubPanelSize.x, m_SubPanelSize.y, GetRenderTextureGraphicsFormat(), depthStencilFormat);

                if (RenderTexture == null)
                {
                    RenderTexture = new RenderTexture(descriptor);
                }
                else
                {
                    RenderTexture.Release();
                    RenderTexture.descriptor = descriptor;
                    RenderTexture.Create();
                }
                m_RenderRequested = true;
            }
        }
        finally
        {
            switch (SubPanel)
            {
                case RuntimePanel runtimePanel:
                    runtimePanel.targetTexture = RenderTexture;
                    break;
                // case PanelElement.EditorPanel editorPanel:
                //     editorPanel.targetTexture = RenderTexture;
                //     break;
            }
        }
    }

    void DisposeRenderTexture()
    {
        if (RenderTexture == null)
            return;

        RenderTexture.Release();
        Object.DestroyImmediate(RenderTexture);
        RenderTexture = null;
    }
}
