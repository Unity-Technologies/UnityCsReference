// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using Unity.Properties;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.UIElements;
using UnityEngine.Pool;
using UnityEngine.UIElements;

namespace Unity.UIToolkit.Editor;

[UxmlElement]
internal sealed partial class StyleRuleInspector : UIInspector
{
    class __SelectorElement : VisualElement;
    class __SelectorScopeElement : VisualElement;

    public static readonly BindingId StyleRuleProperty = nameof(StyleRule);
    public static readonly BindingId IsReadOnlyProperty = nameof(IsReadOnly);

    public const string UssClass = "unity-style-rule-inspector";
    public const string StyleInspectorClass = UssClass + "__style-inspector";
    public const string ReadOnlyStyleInspectorClass = "unity-visual-element-inspector__style-inspector--readonly";
    private const string k_VisualTreeAsset = "UIToolkitAuthoring/Inspector/StyleRuleInspector.uxml";
    private const string k_StyleSheetDark = "UIToolkitAuthoring/Inspector/UIToolkitAuthoringInspectorDark.uss";
    private const string k_StyleSheetLight = "UIToolkitAuthoring/Inspector/UIToolkitAuthoringInspectorLight.uss";

    internal const string VariablesFoldoutName = "style-inspector__style-section__variables";
    internal const string AnimationFoldoutName = "style-inspector__style-section__animation";
    internal const string GridFoldoutName = "style-inspector__style-section__grid";

    private readonly StyleInspectorElement m_StyleInspector;
    private StyleInspectorDefaultContent m_StyleInspectorDefaultContent;
    private VariablesInspector m_VariablesSection;

    private StyleRule m_StyleRule;
    private bool m_IsReadOnly;

    private PanelElement m_PanelElement;
    private __SelectorElement m_Element;
    // Holds the style sheets, so that their :root rules match it rather than the inspected rule's element.
    private __SelectorScopeElement m_ScopeElement;
    private UIDocumentSession m_Session;
    private bool m_IsUpdating;
    StyleSheet m_ThemeStyleSheet;

    /// <summary>
    /// The context of the inspected rule, which supplies the canvas theme and the document's panel settings.
    /// </summary>
    internal AuthoringContext Context { get; set; } = AuthoringContext.Global;

    [CreateProperty]
    public StyleRule StyleRule
    {
        get => m_StyleRule;
        set
        {
            m_StyleRule = value;

            if (m_StyleRule == null)
            {
                m_StyleInspector.Target = default;
                m_VariablesSection?.Refresh(null);
            }
            else
            {
                if (m_Element != null)
                {
                    SetSelectorElementInlineStyles();
                }
                else
                {
                    // If the element is still null, don't set the inline styles yet because the panel is still null.
                    // Wait until AttachToPanel.
                    m_Element = new __SelectorElement();
                }

                m_StyleInspector.Target = new StyleInspectorTarget(m_Element, m_StyleRule.styleSheet, m_StyleRule);
                m_VariablesSection?.Refresh(m_StyleRule);
            }

            MarkSearchDirty();
            NotifyPropertyChanged(StyleRuleProperty);
        }
    }

    [CreateProperty]
    public bool IsReadOnly
    {
        get => m_IsReadOnly;
        set
        {
            if (m_IsReadOnly == value && m_StyleInspector.IsReadOnly == value)
                return;
            m_IsReadOnly = value;
            m_StyleInspector.IsReadOnly = value;
            m_StyleInspector.EnableInClassList(ReadOnlyStyleInspectorClass, value);
            NotifyPropertyChanged(IsReadOnlyProperty);
        }
    }

    // Pushes the animation recording context onto the style fields so a selected rule's edits
    // route into its clip while the Animation Window records (mirrors VisualElementInspector).
    internal override void RefreshRecordingState(StyleInspectorAnimationRecordingContext controller)
    {
        m_StyleInspector.SetAnimationController(controller);
    }

    public StyleRuleInspector()
    {
        AddToClassList(UssClass);

        var vta = EditorGUIUtility.Load(k_VisualTreeAsset) as VisualTreeAsset;
        vta.CloneTree(this);

        var styleSheetPath = EditorGUIUtility.isProSkin ? k_StyleSheetDark : k_StyleSheetLight;
        var styleSheet = EditorGUIUtility.Load(styleSheetPath) as StyleSheet;
        styleSheets.Add(styleSheet);
        m_StyleInspector = this.Q<StyleInspectorElement>(className:StyleInspectorClass);
        IsReadOnly = false;
    }

    void OnPreviewThemeChanged(in CommandContext context)
    {
        m_ThemeStyleSheet = ((SetPreviewThemeCommand)context.Command).Theme;
        SetSelectorElementInlineStyles();
    }

    void RefreshRulePreviewAndVariables()
    {
        SetSelectorElementInlineStyles();
        m_VariablesSection?.Refresh(m_StyleRule);
    }

    // Style sheets added to or removed from the document are handled when it is re-cloned, in OnDocumentCloned.
    void OnVariablesOrImportsChange(in CommandContext context)
    {
        if (m_IsUpdating)
            return;
        if ((context.Command.Category & CommandCategory.Variables) == 0 &&
            context.Command is not (AddStyleSheetImportCommand or RemoveStyleSheetImportCommand))
            return;
        RefreshRulePreviewAndVariables();
    }

    // Adding, removing or reordering the document's style sheets re-clones it, after the command that did it.
    void OnDocumentCloned(UIDocumentSession session)
    {
        if (m_IsUpdating || m_StyleRule == null)
            return;
        RefreshRulePreviewAndVariables();
    }

    void TrackSession(UIDocumentSession session)
    {
        if (session == m_Session)
            return;

        if (m_Session != null)
            m_Session.DocumentCloned -= OnDocumentCloned;
        m_Session = session;
        if (m_Session != null)
            m_Session.DocumentCloned += OnDocumentCloned;
    }

    void OnUndoRedoPerformed()
    {
        if (m_PanelElement == null || m_StyleRule?.styleSheet == null)
            return;

        if (m_IsUpdating)
            return;

        m_IsUpdating = true;
        try
        {
            RefreshRulePreviewAndVariables();
        }
        finally
        {
            m_IsUpdating = false;
        }
    }

    [EventInterest(typeof(AttachToPanelEvent), typeof(DetachFromPanelEvent))]
    protected override void HandleEventBubbleUp(EventBase evt)
    {
        switch (evt)
        {
            case AttachToPanelEvent attachToPanelEvent:
            {
                if (attachToPanelEvent.destinationPanel == null)
                    return;
                m_PanelElement = new PanelElement();
                m_PanelElement.CreateSubPanel();
                // The preview element resolves to the rule's context, like the elements of the document it styles.
                if (!Context.IsGlobal && !Context.IsDisposed)
                    Context.Claim(m_PanelElement);
                m_Element ??= new __SelectorElement();
                m_ScopeElement = new __SelectorScopeElement();
                m_ScopeElement.Add(m_Element);
                m_PanelElement.SubPanel.visualTree.Add(m_ScopeElement);

                m_ThemeStyleSheet = GetCanvasThemeQuery.Get(Context);
                SetSelectorElementInlineStyles();

                m_StyleInspector.contentContainer.Add(m_StyleInspectorDefaultContent = StyleInspectorDefaultContent.Get());
                InitializeVariablesSection();
                InitializeAnimationSectionVisibility();

                m_StyleInspector.Target = new StyleInspectorTarget(m_Element, m_StyleRule?.styleSheet, m_StyleRule);

                Panel.beforeTickingAnyScheduledPanel += OnBeforeTickingAnyScheduledPanel;
                Undo.undoRedoPerformed += OnUndoRedoPerformed;
                Context.Messages.RegisterHandler<SetPreviewThemeCommand>(OnPreviewThemeChanged);
                UICommandQueue.RegisterHandlerForCategory(CommandCategory.Variables | CommandCategory.StylingContext, OnVariablesOrImportsChange);
                break;
            }
            case DetachFromPanelEvent detachFromPanelEvent:
            {
                if (detachFromPanelEvent.originPanel == null)
                    return;

                if (m_StyleInspectorDefaultContent != null)
                {
                    m_StyleInspectorDefaultContent.contentWasGenerated -= OnDefaultContentGenerated;
                    m_StyleInspectorDefaultContent.contentWasGenerated -= OnContentGeneratedForAnimation;
                }
                m_StyleInspectorDefaultContent?.RemoveFromHierarchy();
                StyleInspectorDefaultContent.Release(m_StyleInspectorDefaultContent);
                m_StyleInspectorDefaultContent = null;

                m_VariablesSection = null;

                m_StyleInspector.Target = default;

                Panel.beforeTickingAnyScheduledPanel -= OnBeforeTickingAnyScheduledPanel;
                Context.Release(m_PanelElement);
                m_PanelElement.DestroySubPanel();
                TrackSession(null);
                m_Element = null;
                m_ScopeElement = null;
                m_PanelElement = null;
                m_ThemeStyleSheet = null;

                Undo.undoRedoPerformed -= OnUndoRedoPerformed;
                Context.Messages.UnregisterHandler<SetPreviewThemeCommand>(OnPreviewThemeChanged);
                UICommandQueue.UnregisterHandlerForCategory(CommandCategory.Variables | CommandCategory.StylingContext, OnVariablesOrImportsChange);
                break;
            }
        }
        base.HandleEventBubbleUp(evt);
    }

    void InitializeVariablesSection()
    {
        m_VariablesSection = m_StyleInspectorDefaultContent.Q<VariablesInspector>();
        if (m_VariablesSection != null)
        {
            m_VariablesSection.Refresh(m_StyleRule);
            return;
        }

        m_StyleInspectorDefaultContent.contentWasGenerated += OnDefaultContentGenerated;
    }

    void OnDefaultContentGenerated(StyleInspectorDefaultContent content)
    {
        content.contentWasGenerated -= OnDefaultContentGenerated;

        m_VariablesSection = content.Q<VariablesInspector>();
        m_VariablesSection?.Refresh(m_StyleRule);
    }

    void InitializeAnimationSectionVisibility()
    {
        if (m_StyleInspectorDefaultContent.Q(AnimationFoldoutName) != null)
        {
            HookGridSectionVisibility(m_StyleInspectorDefaultContent);
            // Style rules have no specific element to name; dialog uses its default subject.
            AnimationClipNewButtonController.ConnectButton(m_StyleInspectorDefaultContent, getDialogSubject: null);
            return;
        }

        m_StyleInspectorDefaultContent.contentWasGenerated += OnContentGeneratedForAnimation;
    }

    void OnContentGeneratedForAnimation(StyleInspectorDefaultContent content)
    {
        content.contentWasGenerated -= OnContentGeneratedForAnimation;
        HookGridSectionVisibility(content);
        AnimationClipNewButtonController.ConnectButton(content, getDialogSubject: null);
    }

    // The CSS Grid flag applies live, so the section tracks onEnableGridLayoutChanged for as
    // long as it is attached rather than reading a boot snapshot.
    internal static void HookGridSectionVisibility(VisualElement content)
    {
        var gridSection = content.Q(GridFoldoutName);
        if (gridSection == null)
            return;

        void Apply(bool enabled) => gridSection.style.display = enabled ? StyleKeyword.Null : DisplayStyle.None;
        Apply(UIToolkitProjectSettings.enableGridLayout);
        gridSection.RegisterCallback<AttachToPanelEvent>(_ =>
        {
            UIToolkitProjectSettings.onEnableGridLayoutChanged -= Apply;
            UIToolkitProjectSettings.onEnableGridLayoutChanged += Apply;
            Apply(UIToolkitProjectSettings.enableGridLayout);
        });
        gridSection.RegisterCallback<DetachFromPanelEvent>(_ => UIToolkitProjectSettings.onEnableGridLayoutChanged -= Apply);
    }

    // The sub-panel is excluded from runtime panel updates, so the host tick is its only driver.
    void OnBeforeTickingAnyScheduledPanel(Panel p)
    {
        if (p != panel)
            return;

        var subPanel = m_PanelElement?.SubPanel;
        if (subPanel == null)
            return;

        subPanel.ApplyStyles();
        subPanel.UpdateAuthoring();
    }

    void SetSelectorElementInlineStyles()
    {
        if (m_StyleRule == null || m_StyleRule.styleSheet == null || m_ScopeElement == null)
            return;

        TrackSession(Context.Session);
        m_ScopeElement.styleSheets.Clear();

        // Inject theme so theme variables appear in variableContext.
        var effectiveTheme = m_ThemeStyleSheet
            ?? Context.PanelSettings?.themeStyleSheet;
        if (effectiveTheme != null)
            m_ScopeElement.styleSheets.Add(effectiveTheme);

        AddDocumentStyleSheets();

        m_ScopeElement.styleSheets.Add(m_StyleRule.styleSheet);

        m_Element.UpdateInlineRule(m_StyleRule.styleSheet, m_StyleRule);
        m_Element.IncrementVersion(VersionChangeType.StyleSheet | VersionChangeType.Styles);

        // Force immediate style resolution to update the element's variableContext
        m_PanelElement.SubPanel.ApplyStyles();
    }

    // The document's style sheets supply the variables that the rule can use. When a template is edited in context,
    // the sheets of the documents it is instantiated in, along its ancestors, apply to it too.
    void AddDocumentStyleSheets()
    {
        if (m_Session is { IsDocumentShown: true } && m_Session.ResolveLocalRoot() is { } localRoot)
        {
            AddLiveStyleSheets(localRoot);
            return;
        }

        // Without a shown document, the sheets are found in the assets the document is cloned from.
        if (!Context.TryGetDocument(out var document))
            return;

        if (document.SubDocumentOptions == SubDocumentOptions.InContext)
        {
            using var _ = ListPool<UxmlAsset>.Get(out var ancestors);
            var visualTreeAsset = document.RootVisualTreeAsset;
            foreach (var templateAsset in document.SubDocumentPath)
            {
                var root = visualTreeAsset?.visualTreeNoAlloc;
                AddStyleSheets(root);

                ancestors.Clear();
                for (UxmlAsset asset = templateAsset; asset != null && asset != root; asset = asset.parentAsset)
                    ancestors.Add(asset);
                for (var i = ancestors.Count - 1; i >= 0; --i)
                    AddStyleSheets(ancestors[i] as VisualElementAsset);

                visualTreeAsset = templateAsset?.ResolveTemplate();
            }
        }

        AddStyleSheets(document.EditedVisualTreeAsset?.visualTreeNoAlloc);
    }

    // The sheets the live element and its ancestors hold, from the top: the cascade the document's elements get.
    // Themes are left out, as the preview's theme is chosen above.
    void AddLiveStyleSheets(VisualElement localRoot)
    {
        using var _ = ListPool<VisualElement>.Get(out var ancestors);
        for (var element = localRoot; element != null; element = element.hierarchy.parent)
            ancestors.Add(element);

        for (var i = ancestors.Count - 1; i >= 0; --i)
        {
            var styleSheets = ancestors[i].styleSheets;
            for (var j = 0; j < styleSheets.count; ++j)
            {
                if (styleSheets[j] is not ThemeStyleSheet)
                    m_ScopeElement.styleSheets.Add(styleSheets[j]);
            }
        }
    }

    // Like cloning the document: the path references first, then the asset references.
    void AddStyleSheets(VisualElementAsset asset)
    {
        if (asset == null)
            return;

        // The preview is rebuilt on every styling change, so a missing sheet is skipped without a warning.
        if (asset.hasStylesheetPaths)
        {
            foreach (var styleSheetPath in asset.stylesheetPaths)
            {
                if (Panel.LoadResource(styleSheetPath, typeof(StyleSheet), 1) is StyleSheet styleSheet)
                    m_ScopeElement.styleSheets.Add(styleSheet);
            }
        }

        if (asset.hasStylesheets)
        {
            foreach (var styleSheet in asset.stylesheets)
            {
                if (styleSheet != null)
                    m_ScopeElement.styleSheets.Add(styleSheet);
            }
        }
    }
}
