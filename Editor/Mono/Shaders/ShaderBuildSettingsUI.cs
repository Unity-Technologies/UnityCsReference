// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using UnityEditor.Build.Profile;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;

namespace UnityEditor.Shaders
{
    internal class ShaderBuildSettingsUI
    {
        private List<ShaderBuildSettings.KeywordDeclarationOverride> m_KeywordDeclarationOverrides = new();
        private List<string> m_ConstantDefines = new();
        private List<string> m_InternalConstantDefines = new();
        private List<ShaderBuildSettings.ShaderCompilerSettings> m_CompilerBackendSettings = new();
        private SerializedObject m_SettingsDataStore = null;
        private SerializedProperty m_SettingsProperty = null;
        private bool m_IsTargetingBuildProfile = false;
        private BuildProfile m_CachedBuildProfile = null;
        private BuildTarget? m_LastBuildTarget = null;
        private List<GraphicsDeviceType> m_SelectableApisCache = null;

        private ListView m_KeywordDeclarationOverridesListView;
        private ListView m_ConstantDefinesListView;
        private ListView m_CompilerBackendListView;
        private HelpBox m_CompilerBackendEmptyApisHelpBox;
        private Button m_ApplyButton;
        private Button m_RevertButton;

        private Toggle m_EnableDebugSymbolsToggle;
        private PopupField<ShaderBuildSettings.ShaderOptimizationLevel> m_OptimizationLevelDropdown;
        private HelpBox m_DebugSymbolsWarningHelpBox;
        private HelpBox m_OptimizationLevelWarningHelpBox;
        private ShaderBuildSettings.ShaderOptimizationLevel m_OptLevelBeforeDebugForced = ShaderBuildSettings.ShaderOptimizationLevel.Default;
        private string m_DebugSymbolsBaseTooltip = string.Empty;
        private List<GraphicsDeviceType> m_LastWarnedEnabledApis;
        private BuildTarget? m_LastLoadedDebugOptTarget = null;
        private static readonly ShaderBuildSettings.ShaderOptimizationLevel[] s_OptimizationLevels =
            (ShaderBuildSettings.ShaderOptimizationLevel[])Enum.GetValues(typeof(ShaderBuildSettings.ShaderOptimizationLevel));

        private VisualTreeAsset m_ConstantDefineUXML;
        private VisualTreeAsset m_CompilerBackendRowUXML;

        private VisualElement m_FastBuildSettings;
        private DropdownField m_FastBuildDropdown;
        private Label m_ActiveModeLabel;
        private HelpBox m_FastBuildInfoBox;
        private bool m_AppliedFastBuildEnabled;
        private Func<ShaderKeywordDeclarationInfo[]> m_KeywordDeclarationSource = ShaderKeywordDeclarations.GatherFromProject;
        private ShaderKeywordDeclarationInfo[] m_GatheredDeclarations;
        private IVisualElementScheduledItem m_RefreshAfterProjectChange;
        private bool m_FastBuildEnabled;
        // Shown in place of the settings data while Fast Build is on. Never saved; see BuildFastBuildDisplayedOverrides.
        private readonly List<ShaderBuildSettings.KeywordDeclarationOverride> m_FastBuildDisplayedOverrides = new();

        private readonly List<ShaderBuildSettings.KeywordDeclarationOverride> m_AppliedKeywordDeclarationOverrides = new();
        private readonly List<ShaderBuildSettings.ShaderCompilerSettings> m_AppliedCompilerBackendSettings = new();
        private readonly List<string> m_AppliedConstantDefines = new();
        private bool m_AppliedDebugSymbols;
        private ShaderBuildSettings.ShaderOptimizationLevel m_AppliedOptimizationLevel;
        private ShaderBuildSettingsPendingState m_PendingState;
        private const string k_AddKeywordOverrideUndoName = "Add Keyword Declaration Override";
        private const string k_RemoveKeywordOverrideUndoName = "Remove Keyword Declaration Override";
        internal const string k_ReorderKeywordOverrideUndoName = "Reorder Keyword Declaration Overrides";
        internal const string k_EditKeywordsUndoName = "Edit Keyword Declaration Override Keywords";
        internal const string k_PasteKeywordsUndoName = "Paste Keyword Declaration Overrides";
        internal const string k_ChangeVariantGenerationModeUndoName = "Change Variant Generation Mode";
        internal const string k_ToggleKeywordInBuildUndoName = "Toggle Keyword In Build";
        private const string k_ChangeFastBuildModeUndoName = "Change Fast Build Mode";
        private const string k_AddConstantDefinesUndoName = "Add Shader Constant Defines";
        private const string k_RemoveConstantDefinesUndoName = "Remove Shader Constant Defines";
        private const string k_ReorderConstantDefinesUndoName = "Reorder Shader Constant Defines";
        private const string k_EditConstantDefinesUndoName = "Edit Shader Constant Defines";
        private const string k_PasteConstantDefinesUndoName = "Paste Shader Constant Defines";
        private const string k_AddCompilerBackendUndoName = "Add Compiler Backend Settings";
        private const string k_RemoveCompilerBackendUndoName = "Remove Compiler Backend Settings";
        private const string k_ChangeCompilerBackendAPIUndoName = "Change Compiler Backend API Settings";
        private const string k_PasteCompilerBackendUndoName = "Paste Compiler Backend Settings";
        private const string k_ChangeCompilerBackendCompilerUndoName = "Change Compiler Backend Settings";
        private const string k_ChangeEnableDebugSymbolsUndoName = "Change Enable Debug Symbols";
        private const string k_ChangeOptimizationLevelUndoName = "Change Optimization Level";
        private const string k_RevertUndoName = "Revert Shader Build Settings";
        private int m_ConstantDefinesTypingUndoGroup = -1;
        private int m_RecentlyAddedConstantDefineIndex = -1;

        private bool m_SkipUnsavedChangesDialog;

        private const string k_UnsavedChangesSessionKeyPrefix = "ShaderBuildSettingsUI.UnsavedChanges.";
        internal const string k_UnsavedChangesBuildTargetKeySuffix = ".BuildTarget";

        enum DuplicatesChoiceOnPaste { KeepExisting = 0, Cancel = 1, Replace = 2 }


        private static string CompilerDisplayName(ShaderBuildSettings.ShaderCompilerToolchain compiler)
        {
            switch (compiler)
            {
                case ShaderBuildSettings.ShaderCompilerToolchain.FXC: return L10n.Tr("Effect-Compiler Tool (FXC)", null);
                case ShaderBuildSettings.ShaderCompilerToolchain.DXC: return L10n.Tr("DirectX Shader Compiler (DXC)", null);
                case ShaderBuildSettings.ShaderCompilerToolchain.Default: return L10n.Tr("Default", null);
                default: return compiler.ToString();
            }
        }

        private static string PlatformOrShared(string platformText, string sharedText)
            => string.IsNullOrEmpty(platformText) ? sharedText : platformText;

        private static string CompilerDisplayNameFor(GraphicsDeviceType api, ShaderBuildSettings.ShaderCompilerToolchain compiler)
            => PlatformOrShared(ShaderBuildSettings.GetCompilerDisplayNameForAPI(api, compiler), CompilerDisplayName(compiler));

        private static string CompilerTooltipFor(GraphicsDeviceType api, ShaderBuildSettings.ShaderCompilerToolchain compiler)
            => PlatformOrShared(ShaderBuildSettings.GetCompilerTooltipForAPI(api, compiler), CompilerTooltip(compiler));

        private static string CompilerTooltip(ShaderBuildSettings.ShaderCompilerToolchain compiler)
        {
            switch (compiler)
            {
                case ShaderBuildSettings.ShaderCompilerToolchain.FXC:
                case ShaderBuildSettings.ShaderCompilerToolchain.DXC:
                    return L10n.Tr("Compiler used for shaders targeting the selected graphics API. Per-shader '#pragma use_dxc' / '#pragma never_use_dxc' directives override this project setting.", null);
                case ShaderBuildSettings.ShaderCompilerToolchain.Default:
                default:
                    return L10n.Tr("Compiler used for shaders targeting the selected graphics API.", null);
            }
        }

        // When Undoing all the way back it reads it as clean.
        public bool HasUnsavedChanges =>
            m_FastBuildEnabled != m_AppliedFastBuildEnabled ||
            !ListsEqual(m_KeywordDeclarationOverrides, m_AppliedKeywordDeclarationOverrides,
                static (a, b) => a.ValueEquals(b)) ||
            !ListsEqual(m_ConstantDefines, m_AppliedConstantDefines, static (a, b) => a == b) ||
            !ListsEqual(m_CompilerBackendSettings, m_AppliedCompilerBackendSettings,
                static (a, b) => a.ValueEquals(b)) ||
            (m_EnableDebugSymbolsToggle != null && m_EnableDebugSymbolsToggle.value != m_AppliedDebugSymbols) ||
            (m_OptimizationLevelDropdown != null && m_OptimizationLevelDropdown.value != m_AppliedOptimizationLevel);

        public void Initialize(VisualElement root, SerializedObject settingsDataStore, bool isTargetingBuildProfile)
        {
            m_IsTargetingBuildProfile = isTargetingBuildProfile;
            m_SettingsDataStore = settingsDataStore;
            if (m_SettingsDataStore != null)
                m_SettingsProperty = m_SettingsDataStore.FindProperty("m_ShaderBuildSettings");

            m_CachedBuildProfile = null;
            m_LastBuildTarget = null;
            m_SelectableApisCache = null;
            m_LastLoadedDebugOptTarget = null;
            if (m_IsTargetingBuildProfile && m_SettingsDataStore != null && m_SettingsDataStore.targetObject != null)
            {
                var assetPath = AssetDatabase.GetAssetPath(m_SettingsDataStore.targetObject);
                if (!string.IsNullOrEmpty(assetPath))
                    m_CachedBuildProfile = AssetDatabase.LoadMainAssetAtPath(assetPath) as BuildProfile;
            }

            var shaderBuildSettingsUI = root.Q<VisualElement>("ShaderBuildSettings");

            m_ConstantDefineUXML = EditorGUIUtility.Load("ShaderBuildSettings/UXML/ShaderConstantDefine.uxml") as VisualTreeAsset;
            m_CompilerBackendRowUXML = EditorGUIUtility.Load("ShaderBuildSettings/UXML/ShaderCompilerBackendRow.uxml") as VisualTreeAsset;

            m_KeywordDeclarationOverridesListView = shaderBuildSettingsUI.Q<ListView>("KeywordDeclarationOverrides");
            m_KeywordDeclarationOverridesListView.itemsSource = m_KeywordDeclarationOverrides;
            m_KeywordDeclarationOverridesListView.bindItem = BindKeywordFoldoutItem;
            m_KeywordDeclarationOverridesListView.unbindItem = UnbindKeywordFoldoutItem;
            m_KeywordDeclarationOverridesListView.makeItem = MakeKeywordFoldoutItem;

            m_KeywordDeclarationOverridesListView.itemsAdded += OnKeywordOverridesAdded;
            m_KeywordDeclarationOverridesListView.onRemove = RemoveKeywordOverrides;
            m_KeywordDeclarationOverridesListView.itemIndexChanged += OnKeywordOverrideIndexChanged;
            m_KeywordDeclarationOverridesListView.RegisterCallback<ValidateCommandEvent>(OnKeywordOverrideValidateCommand);
            m_KeywordDeclarationOverridesListView.RegisterCallback<ExecuteCommandEvent>(OnKeywordOverrideExecuteCommand);
            m_KeywordDeclarationOverridesListView.RegisterCallback<FocusOutEvent>(OnKeywordOverrideListFocusOut);

            m_ConstantDefinesListView = shaderBuildSettingsUI.Q<ListView>("ShaderConstDefines");
            m_ConstantDefinesListView.itemsSource = m_ConstantDefines;
            m_ConstantDefinesListView.makeItem = MakeConstantDefineItem;
            m_ConstantDefinesListView.bindItem = BindConstantDefineItem;
            m_ConstantDefinesListView.unbindItem = UnbindConstantDefineItem;
            m_ConstantDefinesListView.itemsAdded += OnConstantDefinesAdded;
            m_ConstantDefinesListView.onRemove = RemoveConstantDefines;
            m_ConstantDefinesListView.itemIndexChanged += OnConstantDefinesIndexChanged;
            m_ConstantDefinesListView.RegisterCallback<FocusOutEvent>(OnConstantDefinesListFocusOut);
            m_ConstantDefinesListView.RegisterCallback<ValidateCommandEvent>(OnConstantDefinesValidateCommand);
            m_ConstantDefinesListView.RegisterCallback<ExecuteCommandEvent>(OnConstantDefinesExecuteCommand);

            var compilerBackendFoldout = shaderBuildSettingsUI.Q<Foldout>("CompilerBackendFoldout");
            if (m_IsTargetingBuildProfile)
            {
                m_CompilerBackendListView = shaderBuildSettingsUI.Q<ListView>("CompilerBackendList");
                m_CompilerBackendListView.itemsSource = m_CompilerBackendSettings;
                m_CompilerBackendListView.makeItem = MakeCompilerBackendItem;
                m_CompilerBackendListView.bindItem = BindCompilerBackendItem;
                m_CompilerBackendListView.unbindItem = UnbindCompilerBackendItem;
                m_CompilerBackendListView.itemsRemoved += OnCompilerBackendItemsRemoved;
                m_CompilerBackendListView.overridingAddButtonBehavior = AddCompilerBackendRow;
                m_CompilerBackendListView.RegisterCallback<ValidateCommandEvent>(OnCompilerBackendValidateCommand);
                m_CompilerBackendListView.RegisterCallback<ExecuteCommandEvent>(OnCompilerBackendExecuteCommand);

                m_CompilerBackendEmptyApisHelpBox = new HelpBox(
                    L10n.Tr("Shader compiler toolchain selection is not available for this build target. Unity will use the default toolchain.", null),
                    HelpBoxMessageType.Info);
                m_CompilerBackendEmptyApisHelpBox.style.display = DisplayStyle.None;
                compilerBackendFoldout?.Insert(0, m_CompilerBackendEmptyApisHelpBox);
            }
            else if (compilerBackendFoldout != null)
            {
                var listView = shaderBuildSettingsUI.Q<ListView>("CompilerBackendList");
                if (listView != null)
                    listView.style.display = DisplayStyle.None;
                var helpBox = new HelpBox(
                    L10n.Tr("Shader compiler toolchain selection is configured per Build Profile.", null),
                    HelpBoxMessageType.Info);
                compilerBackendFoldout.Insert(0, helpBox);
            }

            SetupDebugOptControls(shaderBuildSettingsUI);
            SetupFastBuildControls(shaderBuildSettingsUI);

            m_ApplyButton = shaderBuildSettingsUI.Q<Button>("ApplyButton");
            m_ApplyButton.RegisterCallback<ClickEvent>(OnApplyClicked);

            m_RevertButton = shaderBuildSettingsUI.Q<Button>("RevertButton");
            m_RevertButton.RegisterCallback<ClickEvent>(OnRevertClicked);

            // Make sure it's a clean undo history
            ClearEditorEventsAndUndo();
            m_PendingState = ScriptableObject.CreateInstance<ShaderBuildSettingsPendingState>();
            m_PendingState.hideFlags = HideFlags.HideAndDontSave;
            Undo.undoRedoEvent += OnUndoRedo;

            EditorApplication.wantsToQuit += OnEditorWantsToQuit;
            EditorApplication.quitting += OnEditorQuitting; // EditorApplication.Exit should exit without asking to save changes
            EditorApplication.projectChanged += OnProjectChanged;
            m_RefreshAfterProjectChange = m_KeywordDeclarationOverridesListView.schedule.Execute(RefreshKeywordOverrideMatches);
            m_RefreshAfterProjectChange.Pause();

            LoadSettingsData();
            RestoreUnsavedChanges();
        }

        public void ClearEditorEventsAndUndo()
        {
            EditorApplication.wantsToQuit -= OnEditorWantsToQuit;
            EditorApplication.quitting -= OnEditorQuitting;
            EditorApplication.projectChanged -= OnProjectChanged;
            m_RefreshAfterProjectChange?.Pause();
            Undo.undoRedoEvent -= OnUndoRedo;

            if (m_PendingState == null)
                return;

            Undo.ClearUndo(m_PendingState);
            UnityEngine.Object.DestroyImmediate(m_PendingState);
            m_PendingState = null;
        }

        private VisualElement MakeKeywordFoldoutItem()
        {
            return new ShaderKeywordDeclarationOverrideFoldout();
        }

        private void BindKeywordFoldoutItem(VisualElement element, int index)
        {
            var customFoldout = element.Q<ShaderKeywordDeclarationOverrideFoldout>();

            // While Fast Build is on the displayed entries come from the computed approximation, not the settings data.
            var rows = DisplayedKeywordOverrides;

            customFoldout.ParentShaderBuildSettingsUI = this;
            customFoldout.DataSource = rows;
            customFoldout.DataIndex = index;

            var dataItem = rows[index];

            // Build up existing keyword list string for the keyword input field
            string keywords = dataItem.keywords == null
                ? string.Empty
                : string.Join(" ", Array.ConvertAll(dataItem.keywords, kwInfo => kwInfo.name));

            // Before SetKeywords, which builds the keep-in-build toggles and needs to know whether the
            // row is editable.
            customFoldout.SetReadOnly(m_FastBuildEnabled);

            // Binding must not notify: rows are recycled, and a change event here reads as a user edit.
            var keywordsField = customFoldout.Q<TextField>("KeywordListField");
            keywordsField.SetValueWithoutNotify(keywords);
            customFoldout.SetKeywords(dataItem.keywords);

            customFoldout.SetVariantGenerationMode(dataItem.variantGenerationMode);

            customFoldout.RegisterChangeEventCallbacks();
        }

        private void UnbindKeywordFoldoutItem(VisualElement element, int index)
        {
            var customFoldout = element.Q<ShaderKeywordDeclarationOverrideFoldout>();
            customFoldout.UnregisterChangeEventCallbacks();
        }

        private VisualElement MakeConstantDefineItem()
        {
            return m_ConstantDefineUXML.Instantiate();
        }

        private void ValidateConstantDefineAndUpdateErrorBox(VisualElement element, string define, int defineIndex)
        {
            // A row added with "+" starts empty, so its error waits until focus leaves the list.
            bool isHiddenEmptyDefine = defineIndex == m_RecentlyAddedConstantDefineIndex && string.IsNullOrWhiteSpace(define);
            string validationMsg = "";
            bool isValid = true, isDuplicate = false;

            if (!isHiddenEmptyDefine)
            {
                isValid = ShaderBuildSettings.SplitAndValidateDefine(define, out var identifier, out _, out validationMsg);
                if (isValid)
                {
                    int internalDefineCount = m_InternalConstantDefines.Count;
                    m_InternalConstantDefines.InsertRange(m_InternalConstantDefines.Count, m_ConstantDefines);
                    isDuplicate = ShaderBuildSettings.IsConstantDefineDuplicate(m_InternalConstantDefines.ToArray(),
                        (uint)internalDefineCount, identifier, defineIndex, out validationMsg);
                    m_InternalConstantDefines.RemoveRange(internalDefineCount, m_InternalConstantDefines.Count - internalDefineCount);
                }
            }

            var errorBox = element.Q<HelpBox>("DefineError");
            if (errorBox != null)
            {
                if (!isValid || isDuplicate)
                {
                    errorBox.text = validationMsg;
                    errorBox.style.display = DisplayStyle.Flex;
                }
                else
                {
                    errorBox.style.display = DisplayStyle.None;
                }
            }
        }

        private void BindConstantDefineItem(VisualElement element, int index)
        {
            var textField = element.Q<TextField>("DefineField");
            if (textField == null)
                return;

            if (index < m_ConstantDefines.Count)
            {
                textField.SetValueWithoutNotify(m_ConstantDefines[index]);
                textField.userData = index;
                ValidateConstantDefineAndUpdateErrorBox(element, m_ConstantDefines[index], index);
            }

            textField.RegisterValueChangedCallback(OnConstantDefineValueChanged);
            textField.RegisterCallback<FocusInEvent>(OnConstantDefinesFieldFocusIn);
            textField.RegisterCallback<FocusOutEvent>(OnConstantDefinesFieldFocusOut);
        }

        private void UnbindConstantDefineItem(VisualElement element, int index)
        {
            var textField = element.Q<TextField>("DefineField");
            if (textField != null)
            {
                textField.userData = null;
                textField.UnregisterValueChangedCallback(OnConstantDefineValueChanged);
                textField.UnregisterCallback<FocusInEvent>(OnConstantDefinesFieldFocusIn);
                textField.UnregisterCallback<FocusOutEvent>(OnConstantDefinesFieldFocusOut);
                CollapseConstantDefinesTyping();
            }
        }

        private void OnConstantDefineValueChanged(ChangeEvent<string> evt)
        {
            var textField = evt.target as TextField;
            if (textField != null && textField.userData is int index)
            {
                if (index >= 0 && index < m_ConstantDefines.Count)
                {
                    m_ConstantDefines[index] = evt.newValue;
                    RecordPendingState(k_EditConstantDefinesUndoName);
                }
            }
        }

        private void OnConstantDefinesFieldFocusIn(FocusInEvent evt)
        {
            Undo.IncrementCurrentGroup();
            m_ConstantDefinesTypingUndoGroup = Undo.GetCurrentGroup();
        }

        private void OnConstantDefinesFieldFocusOut(FocusOutEvent evt)
        {
            CollapseConstantDefinesTyping();
        }

        private void OnConstantDefinesListFocusOut(FocusOutEvent evt)
        {
            if (!(evt.relatedTarget is VisualElement next && m_ConstantDefinesListView.Contains(next)))
                m_RecentlyAddedConstantDefineIndex = -1;

            RefreshItemsOncePointerReleased(m_ConstantDefinesListView);
        }

        private static void RefreshItemsOncePointerReleased(ListView listView)
        {
            // RefreshItems can show an error box that shifts the UI layout mid-click, so refresh after the event has been completed
            if (listView.panel?.GetCapturingElement(PointerId.mousePointerId) is VisualElement capturingElement)
                capturingElement.RegisterCallbackOnce<PointerCaptureOutEvent, ListView>(OnPointerCaptureOutRefreshItems, listView);
            else
                listView.RefreshItems();
        }

        private static void OnPointerCaptureOutRefreshItems(PointerCaptureOutEvent evt, ListView listView)
        {
            listView.RefreshItems();
        }

        private void OnConstantDefinesValidateCommand(ValidateCommandEvent evt)
        {
            if ((evt.commandName == EventCommandNames.Copy && m_ConstantDefinesListView.selectedIndex >= 0)
                || (evt.commandName == EventCommandNames.Paste && ShaderConstantDefinesClipboard.CanPaste()))
            {
                evt.StopPropagation();
            }
        }

        private void OnConstantDefinesExecuteCommand(ExecuteCommandEvent evt)
        {
            if (evt.commandName == EventCommandNames.Copy)
            {
                var selectedDefines = new List<string>();
                foreach (var index in m_ConstantDefinesListView.selectedIndices)
                {
                    selectedDefines.Add(m_ConstantDefines[index]);
                }

                if (selectedDefines.Count > 0)
                {
                    Clipboard.SetCustomValue(new ShaderConstantDefinesClipboard { defines = selectedDefines.ToArray() });
                    evt.StopPropagation();
                }
            }
            else if (evt.commandName == EventCommandNames.Paste)
            {
                var data = Clipboard.GetCustomValue<ShaderConstantDefinesClipboard>();
                if (data?.defines == null)
                    return;

                string message = m_IsTargetingBuildProfile ? L10n.Tr("{0} of the {1} pasted shader constant defines already exist in this build profile:\n{2}" +
                            "\nKeep your existing defines or replace them with the pasted ones?", null) :
                            L10n.Tr("{0} of the {1} pasted shader constant defines already exist in Graphics Settings:\n{2}" +
                            "\nKeep your existing defines or replace them with the pasted ones?", null);

                bool changed = PasteWithDuplicateCheck(m_ConstantDefines, data.defines,
                    ShaderBuildSettings.DefinesHaveSameIdentifier,
                    define => define,
                    define => define,
                    message);
                if (changed)
                {
                    RecordPendingState(k_PasteConstantDefinesUndoName);
                    m_ConstantDefinesListView.RefreshItems();
                }

                evt.StopPropagation();
            }
        }

        private void CollapseConstantDefinesTyping()
        {
            if (m_ConstantDefinesTypingUndoGroup < 0)
                return;

            Undo.CollapseUndoOperations(m_ConstantDefinesTypingUndoGroup);
            m_ConstantDefinesTypingUndoGroup = -1;
        }

        private void RefreshApplyRevertButtons()
        {
            if (m_ApplyButton == null)
                return;

            bool hasChanges = HasUnsavedChanges;
            m_ApplyButton.SetEnabled(hasChanges);
            m_RevertButton.SetEnabled(hasChanges);
        }

        private void OnConstantDefinesAdded(IEnumerable<int> items)
        {
            // LINQ helpers like .Last() should be avoided
            foreach (var index in items)
            {
                m_RecentlyAddedConstantDefineIndex = index;
            }

            RecordPendingState(k_AddConstantDefinesUndoName);
        }

        private void RemoveConstantDefines(BaseListView listView)
        {
            var indices = new List<int>(listView.selectedIndices);
            if (indices.Count == 0 && m_ConstantDefines.Count > 0)
                indices.Add(m_ConstantDefines.Count - 1);
            if (indices.Count == 0)
                return;

            listView.viewController.RemoveItems(indices);
            listView.ClearSelection();

            RecordPendingState(k_RemoveConstantDefinesUndoName);
            m_RecentlyAddedConstantDefineIndex = -1;
            listView.RefreshItems();
        }

        private void OnConstantDefinesIndexChanged(int oldIndex, int newIndex)
        {
            RecordPendingState(k_ReorderConstantDefinesUndoName);
            m_RecentlyAddedConstantDefineIndex = -1;
            m_ConstantDefinesListView.RefreshItems();
        }

        private void OnKeywordOverridesAdded(IEnumerable<int> items)
        {
            RecordPendingState(k_AddKeywordOverrideUndoName);
        }

        private void OnKeywordOverrideIndexChanged(int oldIndex, int newIndex)
        {
            RecordPendingState(k_ReorderKeywordOverrideUndoName);
        }

        private void OnKeywordOverrideValidateCommand(ValidateCommandEvent evt)
        {
            if ((evt.commandName == EventCommandNames.Copy && m_KeywordDeclarationOverridesListView.selectedIndex >= 0)
                || (evt.commandName == EventCommandNames.Paste && !m_FastBuildEnabled &&
                    ShaderKeywordDeclarationOverridesClipboard.CanPaste()))
            {
                evt.StopPropagation();
            }
        }

        private void OnKeywordOverrideExecuteCommand(ExecuteCommandEvent evt)
        {
            if (evt.commandName == EventCommandNames.Copy)
            {
                List<ShaderBuildSettings.KeywordDeclarationOverride> selectedOverrides =
                    new List<ShaderBuildSettings.KeywordDeclarationOverride>();
                // Intentionally enabling copy from Fast Build so users can create custom overrides from it.
                foreach (var index in m_KeywordDeclarationOverridesListView.selectedIndices)
                {
                    selectedOverrides.Add(DisplayedKeywordOverrides[index]);
                }

                if (selectedOverrides.Count > 0)
                {
                    Clipboard.SetCustomValue(new ShaderKeywordDeclarationOverridesClipboard{ overrides = selectedOverrides.ToArray()});
                    evt.StopPropagation();
                }
            }
            else if (evt.commandName == EventCommandNames.Paste &&
                    ShaderKeywordDeclarationOverridesClipboard.CanPaste() && !m_FastBuildEnabled)
            {
                var data = Clipboard.GetCustomValue<ShaderKeywordDeclarationOverridesClipboard>();
                if (data?.overrides == null)
                    return;

                string message = m_IsTargetingBuildProfile ? L10n.Tr("{0} of the {1} pasted overrides already exist in this build profile:\n{2}" +
                            "\nKeep your existing overrides or replace them with the pasted ones?", null) :
                            L10n.Tr("{0} of the {1} pasted overrides already exist in Graphics Settings:\n{2}" +
                            "\nKeep your existing overrides or replace them with the pasted ones?", null);

                bool changed = PasteWithDuplicateCheck(m_KeywordDeclarationOverrides, data.overrides,
                    (pasted, existing) => pasted.EqualKeywords(existing),
                    keywordOverride => string.Join(" ", Array.ConvertAll(keywordOverride.keywords, kwInfo => kwInfo.name)),
                    keywordOverride => keywordOverride.DeepCopy(),
                    message);
                if (changed)
                {
                    RecordPendingState(k_PasteKeywordsUndoName);
                    m_KeywordDeclarationOverridesListView.RefreshItems();
                }

                evt.StopPropagation();
            }
        }

        private void OnKeywordOverrideListFocusOut(FocusOutEvent evt)
        {
            RefreshItemsOncePointerReleased(m_KeywordDeclarationOverridesListView);
        }

        private static bool PasteWithDuplicateCheck<T>(
            List<T> target,
            T[] itemsToPaste,
            Func<T, T, bool> isDuplicateItem,
            Func<T, string> duplicateDescription,
            Func<T, T> copy,
            string duplicatesMessageFormat)
        {
            var duplicates = new Dictionary<int, int>();
            int totalItemsToPaste = itemsToPaste.Length;
            for (int copiedIndex = 0; copiedIndex < totalItemsToPaste; ++copiedIndex)
            {
                for (int originalIndex = 0; originalIndex < target.Count; ++originalIndex)
                {
                    if (isDuplicateItem(itemsToPaste[copiedIndex], target[originalIndex]))
                    {
                        duplicates.Add(copiedIndex, originalIndex);
                        break;
                    }
                }
            }

            int duplicatesCount = duplicates.Count;
            bool replaceDuplicates = false;
            if (duplicatesCount > 0)
            {
                var duplicateNames = new List<string>(duplicatesCount);
                foreach (var duplicateIndex in duplicates.Keys)
                {
                    duplicateNames.Add(duplicateDescription(itemsToPaste[duplicateIndex]));
                }
                string allDuplicatesMsg = string.Join(",\n", duplicateNames);

                switch (EditorUtility.DisplayDialogComplex(L10n.Tr("Pasting will override current setup", null),
                            string.Format(duplicatesMessageFormat, duplicatesCount, totalItemsToPaste, allDuplicatesMsg),
                            L10n.Tr("Keep existing", null),
                            L10n.Tr("Cancel", null),
                            L10n.Tr("Replace", null)))
                {
                    case (int)DuplicatesChoiceOnPaste.KeepExisting:
                        if (duplicatesCount == totalItemsToPaste)
                            return false;
                        break;
                    case (int)DuplicatesChoiceOnPaste.Replace:
                        replaceDuplicates = true;
                        break;
                    case (int)DuplicatesChoiceOnPaste.Cancel:
                        return false;
                }
            }

            for (int i = 0; i < totalItemsToPaste; ++i)
            {
                if (duplicates.TryGetValue(i, out int existingIndex))
                {
                    if (replaceDuplicates)
                        target[existingIndex] = copy(itemsToPaste[i]);
                }
                else
                    target.Add(copy(itemsToPaste[i]));
            }

            return true;
        }

        private void RemoveKeywordOverrides(BaseListView listView)
        {
            var indices = new List<int>(listView.selectedIndices);
            if (indices.Count == 0 && m_KeywordDeclarationOverrides.Count > 0)
                indices.Add(m_KeywordDeclarationOverrides.Count - 1);
            if (indices.Count == 0)
                return;

            listView.viewController.RemoveItems(indices);
            listView.ClearSelection();

            RecordPendingState(k_RemoveKeywordOverrideUndoName);
        }

        // The pending state still holds the previous values when recorded, so this runs after the working state changed.
        internal void RecordPendingState(string undoName)
        {
            Undo.RecordObject(m_PendingState, undoName);
            CopyWorkingStateToPendingState();
            RefreshApplyRevertButtons();
        }

        private void CopyWorkingStateToPendingState()
        {
            CopyKeywordOverrides(m_KeywordDeclarationOverrides, m_PendingState.m_KeywordDeclarationOverrides);
            m_PendingState.m_FastBuildEnabled = m_FastBuildEnabled;
            CopyBetweenLists(m_ConstantDefines, m_PendingState.m_ShaderConstantDefines);
            CopyBetweenLists(m_CompilerBackendSettings, m_PendingState.m_CompilerBackendSettings);
            m_PendingState.m_EnableDebugSymbols = m_EnableDebugSymbolsToggle.value;
            m_PendingState.m_OptimizationLevel = m_OptimizationLevelDropdown.value;
            m_PendingState.m_OptLevelBeforeDebugForced = m_OptLevelBeforeDebugForced;
        }

        private void OnUndoRedo(in UndoRedoInfo info)
        {
            if (m_PendingState == null)
                return;

            LoadWorkingStateFromPendingState();
        }

        private void LoadWorkingStateFromPendingState()
        {
            if (!(m_PendingState.m_FastBuildEnabled == m_FastBuildEnabled &&
                  ListsEqual(m_PendingState.m_KeywordDeclarationOverrides, m_KeywordDeclarationOverrides, static (a, b) => a.ValueEquals(b))))
            {
                m_KeywordDeclarationOverridesListView.ClearSelection();
                CopyKeywordOverrides(m_PendingState.m_KeywordDeclarationOverrides, m_KeywordDeclarationOverrides);
                m_FastBuildEnabled = m_PendingState.m_FastBuildEnabled;

                BuildFastBuildDisplayedOverrides();
                RefreshKeywordOverridesListView();
            }

            if (m_ConstantDefinesListView != null &&
                    !ListsEqual(m_PendingState.m_ShaderConstantDefines, m_ConstantDefines,
                        static (a, b) => a == b))
            {
                m_ConstantDefinesListView.ClearSelection();
                CopyBetweenLists(m_PendingState.m_ShaderConstantDefines, m_ConstantDefines);
                m_RecentlyAddedConstantDefineIndex = -1;
                m_ConstantDefinesListView.RefreshItems();
            }

            if (m_CompilerBackendListView != null &&
                !ListsEqual(m_PendingState.m_CompilerBackendSettings, m_CompilerBackendSettings,
                    static (a, b) => a.ValueEquals(b)))
            {
                m_CompilerBackendListView.ClearSelection();
                CopyBetweenLists(m_PendingState.m_CompilerBackendSettings, m_CompilerBackendSettings);
                m_CompilerBackendListView.RefreshItems();
                UpdateAddCompilerBackendButtonState();
            }

            m_OptLevelBeforeDebugForced = m_PendingState.m_OptLevelBeforeDebugForced;
            m_EnableDebugSymbolsToggle.SetValueWithoutNotify(m_PendingState.m_EnableDebugSymbols);
            m_OptimizationLevelDropdown.SetValueWithoutNotify(m_PendingState.m_OptimizationLevel);
            UpdateOptimizationLevelEnabledState();
            RefreshApiDependentUI(GetEnabledApisForCurrentTarget());

            RefreshApplyRevertButtons();
        }

        private static void CopyBetweenLists<T>(List<T> source, List<T> destination)
        {
            destination.Clear();
            foreach (var item in source)
            {
                destination.Add(item);
            }
        }

        private static void CopyKeywordOverrides(List<ShaderBuildSettings.KeywordDeclarationOverride> source,
            List<ShaderBuildSettings.KeywordDeclarationOverride> destination)
        {
            destination.Clear();
            foreach (var keywordOverride in source)
            {
                destination.Add(keywordOverride.DeepCopy());
            }
        }

        private static bool ListsEqual<T>(List<T> lhs, List<T> rhs, Func<T, T, bool> elementsEqual)
        {
            if (lhs.Count != rhs.Count)
                return false;

            for (int i = 0; i < lhs.Count; ++i)
            {
                if (!elementsEqual(lhs[i], rhs[i]))
                    return false;
            }

            return true;
        }

        private void OnEditorQuitting()
        {
            m_SkipUnsavedChangesDialog = true;
        }

        private bool OnEditorWantsToQuit()
        {
            if (!HasUnsavedChanges || !UnityEditorInternal.InternalEditorUtility.isHumanControllingUs)
                return true;

            switch (EditorUtility.DisplayDialogComplex(L10n.Tr("Unapplied Changes", null),
                        GetUnsavedChangesDialogMessage(), L10n.Tr("Apply", null),
                        L10n.Tr("Cancel", null), L10n.Tr("Revert", null)))
            {
                case 0:
                    return ApplySettings();
                case 2:
                    RevertSettings();
                    return true;
                default:
                    return false;
            }
        }

        private void OnProjectChanged()
        {
            m_GatheredDeclarations = null;
            m_RefreshAfterProjectChange.Resume();
        }

        private void RefreshKeywordOverrideMatches()
        {
            if (m_FastBuildEnabled)
            {
                BuildFastBuildDisplayedOverrides();
                RefreshKeywordOverridesListView();
            }
            else
            {
                m_KeywordDeclarationOverridesListView.RefreshItems();
            }
        }

        public void HandleUnsavedChangesDialog()
        {
            if (!HasUnsavedChanges || m_SkipUnsavedChangesDialog)
                return;

            if (EditorUtility.DisplayDialog(
                L10n.Tr("Unapplied Changes", null),
                GetUnsavedChangesDialogMessage(),
                L10n.Tr("Apply", null),
                L10n.Tr("Revert", null)))
            {
                if (!ApplySettings())
                {
                    KeepUnsavedChangesAfterFailedApply();
                    EditorUtility.DisplayDialog(
                        L10n.Tr("Shader Build Settings Not Applied", null),
                        GetFailedApplyDialogMessage(),
                        L10n.Tr("OK", null));
                }
            }
            else
            {
                RevertSettings();
            }
        }

        internal string GetUnsavedChangesSessionKey()
        {
            if (m_SettingsDataStore == null || m_SettingsDataStore.targetObject == null)
                return null;

            return k_UnsavedChangesSessionKeyPrefix + m_SettingsDataStore.targetObject.GetEntityId();
        }

        // The dialog runs while the UI is torn down, so unsaved changes wait for the next Initialize of the same settings.
        internal void KeepUnsavedChangesAfterFailedApply()
        {
            var key = GetUnsavedChangesSessionKey();
            if (key == null)
                return;

            CopyWorkingStateToPendingState();
            SessionState.SetString(key, JsonUtility.ToJson(m_PendingState));
            SessionState.SetInt(key + k_UnsavedChangesBuildTargetKeySuffix, (int)GetCurrentBuildTarget());
        }

        private void RestoreUnsavedChanges()
        {
            var key = GetUnsavedChangesSessionKey();
            var json = key == null ? null : SessionState.GetString(key, null);
            if (string.IsNullOrEmpty(json))
                return;

            var buildTargetKey = key + k_UnsavedChangesBuildTargetKeySuffix;
            var currentTarget = GetCurrentBuildTarget();
            bool sameTarget = SessionState.GetInt(buildTargetKey, (int)currentTarget) == (int)currentTarget;
            SessionState.EraseString(key);
            SessionState.EraseInt(buildTargetKey);

            bool debugSymbols = m_EnableDebugSymbolsToggle.value;
            var optimizationLevel = m_OptimizationLevelDropdown.value;
            var optLevelBeforeDebugForced = m_OptLevelBeforeDebugForced;
            JsonUtility.FromJsonOverwrite(json, m_PendingState);

            // Debug and optimization controls hold the values for one build target, so keep the ones loaded for this target.
            if (!sameTarget)
            {
                m_PendingState.m_EnableDebugSymbols = debugSymbols;
                m_PendingState.m_OptimizationLevel = optimizationLevel;
                m_PendingState.m_OptLevelBeforeDebugForced = optLevelBeforeDebugForced;
            }

            LoadWorkingStateFromPendingState();
        }

        private string GetUnsavedChangesDialogMessage()
        {
            string buildProfileName = null;
            if (m_CachedBuildProfile != null)
                buildProfileName = m_CachedBuildProfile.name;

            return string.IsNullOrEmpty(buildProfileName)
                ? L10n.Tr("Shader Build Settings have been modified.\nDo you want to apply changes?", null)
                : string.Format(L10n.Tr("Shader Build Settings have been modified in build profile \"{0}\".\nDo you want to apply changes?",
                    null), buildProfileName);
        }

        private string GetFailedApplyDialogMessage()
        {
            return m_CachedBuildProfile == null
                ? L10n.Tr("The Shader Build Settings in Graphics Settings are invalid and were not applied. Your changes are kept and will show again when you reopen Graphics Settings. See the Console for details.", null)
                : string.Format(L10n.Tr("The Shader Build Settings in build profile \"{0}\" are invalid and were not applied. Your changes are kept and will show again when you reopen the build profile. See the Console for details.",
                    null), m_CachedBuildProfile.name);
        }

        internal bool ApplySettings()
        {
            string kdoValidationErrorMsg, defineValidationErrorMsg, compilerValidationErrorMsg;
            int internalDefineCount = m_InternalConstantDefines.Count;
            m_InternalConstantDefines.InsertRange(m_InternalConstantDefines.Count, m_ConstantDefines); // temporarily combine the two define lists
            bool isValidData = ShaderBuildSettings.ValidateKeywordDeclarationOverrides(m_KeywordDeclarationOverrides.ToArray(), out kdoValidationErrorMsg);
            isValidData &= ShaderBuildSettings.ValidateDefinesInternal(m_InternalConstantDefines.ToArray(), (uint)internalDefineCount, out defineValidationErrorMsg);
            compilerValidationErrorMsg = "";
            var mergedCompilerSettings = BuildMergedCompilerSettings();
            isValidData &= ShaderBuildSettings.ValidateShaderCompilerSettings(mergedCompilerSettings, out compilerValidationErrorMsg);
            m_InternalConstantDefines.RemoveRange(internalDefineCount, m_InternalConstantDefines.Count - internalDefineCount); // revert the list back

            if (isValidData)
            {
                SaveSettingsData(mergedCompilerSettings);
                bool usesKeywordOverrides = m_KeywordDeclarationOverrides.Count > 0;
                bool usesConstantDefines = m_ConstantDefines.Count > 0;
                ShaderBuildSettingsAnalytics.SendSettingsApplied(ShaderBuildSettingsAnalytics.CreateData(GetCurrentBuildTarget(),
                    usesSettingsOnBuildProfile: m_IsTargetingBuildProfile, usesFastBuildMode: m_FastBuildEnabled,
                    usesKeywordOverrides: usesKeywordOverrides, usesConstantDefines: usesConstantDefines,
                    compilerSettings: mergedCompilerSettings));
                SaveAppliedStates();
                UpdateFastBuildControls();
                RefreshApplyRevertButtons();

                // Applying can be the first import of a shader authored since the last gather, reimport will be triggered anyway.
                m_GatheredDeclarations = null;
                EnsureKeywordDeclarationsGathered();

                Undo.ClearUndo(m_PendingState);
                return true;
            }
            else
            {
                if (kdoValidationErrorMsg.Length > 0)
                    Debug.LogError(kdoValidationErrorMsg);

                if (defineValidationErrorMsg.Length > 0)
                {
                    Debug.LogError(defineValidationErrorMsg);
                    m_RecentlyAddedConstantDefineIndex = -1;
                    m_ConstantDefinesListView.RefreshItems();
                }

                if (compilerValidationErrorMsg.Length > 0)
                    Debug.LogError(compilerValidationErrorMsg);

                return false;
            }
        }

        private void OnApplyClicked(ClickEvent evt)
        {
            ApplySettings();
        }

        private void OnRevertClicked(ClickEvent evt)
        {
            RevertSettingsWithUndo();
        }

        internal void RevertSettingsWithUndo()
        {
            Undo.RecordObject(m_PendingState, k_RevertUndoName);
            RevertSettings();
        }

        internal void RevertSettings()
        {
            LoadSettingsData();
            RefreshApplyRevertButtons();
        }

        private SerializedProperty GetKeywordDeclarationOverridesProperty()
        {
            return m_SettingsProperty.FindPropertyRelative("keywordDeclarationOverrides");
        }

        private SerializedProperty GetFastBuildModeProperty()
        {
            return m_SettingsProperty.FindPropertyRelative("fastBuildMode");
        }

        private SerializedProperty GetConstantDefinesProperty(out int firstUserDefineIndex)
        {
            var indexProp = m_SettingsProperty.FindPropertyRelative("numInternalDefines");
            if (indexProp != null && indexProp.intValue >= 0)
            {
                firstUserDefineIndex = indexProp.intValue;
            }
            else
            {
                firstUserDefineIndex = 0;
            }

            return m_SettingsProperty.FindPropertyRelative("defines");
        }

        private SerializedProperty GetKeywordsProperty(SerializedProperty kwDeclarationOverridesArray, int index)
        {
            var kwoProp = kwDeclarationOverridesArray.GetArrayElementAtIndex(index);
            return kwoProp.FindPropertyRelative("keywords");
        }

        private void GetKeywordInfoProperties(SerializedProperty keywordsArray, int index, out SerializedProperty nameProp, out SerializedProperty keepInBuildProp)
        {
            var kwInfoProp = keywordsArray.GetArrayElementAtIndex(index);
            nameProp = kwInfoProp.FindPropertyRelative("name");
            keepInBuildProp = kwInfoProp.FindPropertyRelative("keepInBuild");
        }

        private SerializedProperty GetVariantGenerationModeProperty(SerializedProperty kwDeclarationOverridesArray, int index)
        {
            var kwoProp = kwDeclarationOverridesArray.GetArrayElementAtIndex(index);
            return kwoProp.FindPropertyRelative("variantGenerationMode");
        }

        private SerializedProperty GetCompilerSettingsProperty()
        {
            return m_SettingsProperty?.FindPropertyRelative("compilerSettings");
        }

        private ShaderBuildSettings.FastBuildMode ReadFastBuildMode()
        {
            var modeProperty = GetFastBuildModeProperty();
            return modeProperty == null
                ? ShaderBuildSettings.FastBuildMode.Off
                : (ShaderBuildSettings.FastBuildMode)modeProperty.intValue;
        }

        private void WriteFastBuildMode(ShaderBuildSettings.FastBuildMode mode)
        {
            var modeProperty = GetFastBuildModeProperty();
            if (modeProperty != null)
                modeProperty.intValue = (int)mode;
        }

        private void ReadKeywordDeclarationOverrides(SerializedProperty arrayProperty,
            List<ShaderBuildSettings.KeywordDeclarationOverride> result)
        {
            if (arrayProperty == null)
                return;

            for (int i = 0, n = arrayProperty.arraySize; i < n; ++i)
            {
                var kwList = new List<ShaderBuildSettings.KeywordOverrideInfo>();
                var keywordsProp = GetKeywordsProperty(arrayProperty, i);

                for (int j = 0, m = keywordsProp.arraySize; j < m; ++j)
                {
                    GetKeywordInfoProperties(keywordsProp, j, out var nameProp, out var keepInBuildProp);
                    kwList.Add(new ShaderBuildSettings.KeywordOverrideInfo(nameProp.stringValue, keepInBuildProp.boolValue));
                }

                result.Add(new ShaderBuildSettings.KeywordDeclarationOverride
                {
                    keywords = kwList.ToArray(),
                    variantGenerationMode = (ShaderBuildSettings.ShaderVariantGenerationMode)
                        GetVariantGenerationModeProperty(arrayProperty, i).intValue,
                });
            }
        }

        private void WriteKeywordDeclarationOverrides(SerializedProperty arrayProperty,
            List<ShaderBuildSettings.KeywordDeclarationOverride> source)
        {
            if (arrayProperty == null)
                return;

            arrayProperty.ClearArray();
            for (int i = 0, n = source.Count; i < n; ++i)
            {
                arrayProperty.InsertArrayElementAtIndex(i);
                var keywordsProp = GetKeywordsProperty(arrayProperty, i);
                keywordsProp.ClearArray();

                for (int j = 0, m = source[i].keywords.Length; j < m; ++j)
                {
                    keywordsProp.InsertArrayElementAtIndex(j);
                    GetKeywordInfoProperties(keywordsProp, j, out var nameProp, out var keepInBuildProp);
                    nameProp.stringValue = source[i].keywords[j].name;
                    keepInBuildProp.boolValue = source[i].keywords[j].keepInBuild;
                }

                GetVariantGenerationModeProperty(arrayProperty, i).intValue = (int)source[i].variantGenerationMode;
            }
        }

        private void LoadSettingsData()
        {
            // Clean stale selections before shrinking the list of keywords.
            m_KeywordDeclarationOverridesListView.ClearSelection();
            m_ConstantDefinesListView.ClearSelection();

            m_KeywordDeclarationOverrides.Clear();
            m_FastBuildDisplayedOverrides.Clear();
            m_GatheredDeclarations = null;
            m_KeywordDeclarationOverridesListView.RefreshItems();
            m_InternalConstantDefines.Clear();
            m_ConstantDefines.Clear();
            m_ConstantDefinesListView.RefreshItems();
            m_CompilerBackendSettings.Clear();
            m_CompilerBackendListView?.RefreshItems();

            // When this UI is used for project settings, the serialized object is created from native GraphicsSettings.
            // Therefore the boxedValue etc are not usable here and we need to find the individual serialized properties manually.
            if (m_SettingsProperty != null)
            {
                ReadKeywordDeclarationOverrides(GetKeywordDeclarationOverridesProperty(), m_KeywordDeclarationOverrides);

                m_FastBuildEnabled = ReadFastBuildMode() == ShaderBuildSettings.FastBuildMode.On;

                BuildFastBuildDisplayedOverrides();

                int firstUserDefineIndex;
                var constantDefinesProp = GetConstantDefinesProperty(out firstUserDefineIndex);
                if (constantDefinesProp != null)
                {
                    for (int i = 0, n = firstUserDefineIndex; i < n; ++i)
                    {
                        var element = constantDefinesProp.GetArrayElementAtIndex(i);
                        m_InternalConstantDefines.Add(element.stringValue);
                    }

                    for (int i = firstUserDefineIndex, n = constantDefinesProp.arraySize; i < n; ++i)
                    {
                        var element = constantDefinesProp.GetArrayElementAtIndex(i);
                        m_ConstantDefines.Add(element.stringValue);
                    }
                }

                if (m_IsTargetingBuildProfile)
                {
                    // Opt/debug-only rows (e.g. D3D11) would render with no selectable API; LoadDebugOptAndRefreshWarnings covers them.
                    foreach (var row in ReadPersistedCompilerRows())
                    {
                        if (!ShaderBuildSettings.SupportsCompilerToolchainOverride(row.graphicsAPI))
                            continue;
                        m_CompilerBackendSettings.Add(new ShaderBuildSettings.ShaderCompilerSettings
                        {
                            graphicsAPI = row.graphicsAPI,
                            compilerToolchainOverride = row.compilerToolchainOverride,
                        });
                    }
                }
            }

            RefreshKeywordOverridesListView();
            m_ConstantDefinesListView.RefreshItems();
            m_CompilerBackendListView?.RefreshItems();
            UpdateAddCompilerBackendButtonState();

            LoadDebugOptAndRefreshWarnings();

            // Intentionally called after LoadDebugOptAndRefreshWarnings (it's what sets the debug and optimization controls).
            SaveAppliedStates();
        }

        private void SaveAppliedStates()
        {
            m_AppliedFastBuildEnabled = m_FastBuildEnabled;
            CopyKeywordOverrides(m_KeywordDeclarationOverrides, m_AppliedKeywordDeclarationOverrides);
            CopyBetweenLists(m_ConstantDefines, m_AppliedConstantDefines);
            CopyBetweenLists(m_CompilerBackendSettings, m_AppliedCompilerBackendSettings);
            m_AppliedDebugSymbols = m_EnableDebugSymbolsToggle.value;
            m_AppliedOptimizationLevel = m_OptimizationLevelDropdown.value;

            CopyWorkingStateToPendingState();
        }

        private void SaveSettingsData(ShaderBuildSettings.ShaderCompilerSettings[] merged)
        {
            // The same manual serialized property process and reasoning as for loading the data.
            if (m_SettingsProperty != null)
            {
                WriteKeywordDeclarationOverrides(GetKeywordDeclarationOverridesProperty(), m_KeywordDeclarationOverrides);

                WriteFastBuildMode(m_FastBuildEnabled
                    ? ShaderBuildSettings.FastBuildMode.On
                    : ShaderBuildSettings.FastBuildMode.Off);

                int firstUserDefineIndex;
                var constantDefinesProp = GetConstantDefinesProperty(out firstUserDefineIndex);
                if (constantDefinesProp != null)
                {
                    // resize the array to match current data amount
                    constantDefinesProp.arraySize = m_ConstantDefines.Count + firstUserDefineIndex;

                    // then set the user define values (leave the internal ones untouched)
                    for (int i = 0, n = m_ConstantDefines.Count; i < n; ++i)
                    {
                        var element = constantDefinesProp.GetArrayElementAtIndex(firstUserDefineIndex + i);
                        element.stringValue = m_ConstantDefines[i];
                    }
                }

                var compilerSettingsProp = GetCompilerSettingsProperty();
                if (compilerSettingsProp != null)
                {
                    compilerSettingsProp.arraySize = merged.Length;
                    for (int i = 0, n = merged.Length; i < n; ++i)
                    {
                        var element = compilerSettingsProp.GetArrayElementAtIndex(i);
                        element.FindPropertyRelative("graphicsAPI").intValue = (int)merged[i].graphicsAPI;
                        element.FindPropertyRelative("compilerToolchainOverride").intValue = (int)merged[i].compilerToolchainOverride;
                        element.FindPropertyRelative("optimizationLevel").intValue = (int)merged[i].optimizationLevel;
                        element.FindPropertyRelative("enableDebugSymbols").boolValue = merged[i].enableDebugSymbols;
                    }
                }

                // Apply shouldn't generate an Undo
                m_SettingsDataStore.ApplyModifiedPropertiesWithoutUndo();

                // Ensure that the re-imports are triggered if the currently active settings were touched
                BuildProfile activeBuildProfile = BuildProfile.GetActiveBuildProfile();

                bool commonGraphicsSettingsUIWithoutActiveBuildProfile = (activeBuildProfile == null && !m_IsTargetingBuildProfile);
                bool settingsTargetsActiveBuildProfile = (activeBuildProfile != null && activeBuildProfile.graphicsSettings == m_SettingsDataStore.targetObject);

                if (commonGraphicsSettingsUIWithoutActiveBuildProfile ||
                    settingsTargetsActiveBuildProfile)
                {
                    AssetDatabase.Refresh();
                }
            }
        }

        // --- Keyword Declaration Matching -----------------------------------------------------

        private List<ShaderBuildSettings.KeywordDeclarationOverride> DisplayedKeywordOverrides =>
            m_FastBuildEnabled ? m_FastBuildDisplayedOverrides : m_KeywordDeclarationOverrides;

        // ShaderKeywordDeclarations.GatherFromProject() can be expensive and is already used for Fast Build.
        // It's needed too to warn users if the override has an effect or not.
        // Sharing one per load to avoid running it multiple times.
        private ShaderKeywordDeclarationInfo[] EnsureKeywordDeclarationsGathered()
        {
            m_GatheredDeclarations ??= m_KeywordDeclarationSource() ?? Array.Empty<ShaderKeywordDeclarationInfo>();
            return m_GatheredDeclarations;
        }

        internal bool IsKeywordOverrideUsedInProject(int index)
        {
            var overrides = DisplayedKeywordOverrides;
            if (index < 0 || index >= overrides.Count)
                return false;

            m_GatheredDeclarations = EnsureKeywordDeclarationsGathered();

            if (m_GatheredDeclarations == null)
                return false;

            var keywordOverride = overrides[index];
            if (keywordOverride.keywords == null || keywordOverride.keywords.Length == 0)
                return false;

            return ShaderBuildSettings.HasMatchingKeywordDeclaration(keywordOverride, m_GatheredDeclarations);
        }

        // --- Fast Build -----------------------------------------------------------------------

        private const int k_FastBuildOff = 0;
        private const int k_FastBuildOn = 1;

        // Substituted by tests: the real gather walks every shader in the project, and the declaration
        // sets the tests need are not the ones a fixed project happens to declare.
        internal Func<ShaderKeywordDeclarationInfo[]> KeywordDeclarationSource
        {
            set => m_KeywordDeclarationSource = value;
        }

        internal bool FastBuildEnabled => m_FastBuildEnabled;
        internal IReadOnlyList<ShaderBuildSettings.KeywordDeclarationOverride> UserOverrides => m_KeywordDeclarationOverrides;

        private void SetupFastBuildControls(VisualElement shaderBuildSettingsUI)
        {
            m_FastBuildSettings = shaderBuildSettingsUI.Q<VisualElement>("FastBuildSettings");
            if (m_FastBuildSettings == null)
                return;

            m_FastBuildDropdown = m_FastBuildSettings.Q<DropdownField>("FastBuildDropdown");
            m_ActiveModeLabel = m_FastBuildSettings.Q<Label>("ActiveModeLabel");
            m_FastBuildInfoBox = m_FastBuildSettings.Q<HelpBox>("FastBuildInfoBox");
            m_FastBuildDropdown?.RegisterValueChangedCallback(
                _ => SetFastBuildEnabled(m_FastBuildDropdown.index == k_FastBuildOn));

            if (m_FastBuildInfoBox != null)
            {
                m_FastBuildInfoBox.text = L10n.Tr("In Fast Build mode, Unity converts compatible multi_compile keywords to dynamic branching to reduce shader compilation time. Other keywords keep their regular behavior. The list below shows an approximation of the overrides in effect. Custom overrides are restored when Fast Build is disabled.", null);
            }
        }

        internal void SetFastBuildEnabled(bool enabled)
        {
            if (enabled == m_FastBuildEnabled)
                return;

            m_FastBuildEnabled = enabled;

            BuildFastBuildDisplayedOverrides();
            RefreshKeywordOverridesListView();
            RecordPendingState(k_ChangeFastBuildModeUndoName);
        }

        // An approximation of what Fast Build resolves to for the project as it stands, shown instead
        // of the user's overrides. Display data only: never saved, and the build does not read it.
        //
        // Follows ShaderBuildSettings::ApplyOverridesOnKeywordDeclaration as closely as a project-wide
        // list can: shader_feature declarations and their overrides are left alone, an override reducing
        // a declaration to a single keyword survives, since dynamic branching has nothing left to
        // collapse, and any other override is taken over.
        private void BuildFastBuildDisplayedOverrides()
        {
            m_FastBuildDisplayedOverrides.Clear();

            if (!m_FastBuildEnabled)
                return;

            var gatheredDeclarations = EnsureKeywordDeclarationsGathered();
            var takenOverUserOverride = new bool[m_KeywordDeclarationOverrides.Count];

            foreach (var declaration in gatheredDeclarations)
            {
                if (declaration.IsRestrictedInEveryInstance(ShaderKeywordOverrideRestriction.NoDynamicBranch))
                    continue;

                if (IsDeclaredOnlyAsShaderFeature(declaration))
                    continue;

                var convertedOverride = new ShaderBuildSettings.KeywordDeclarationOverride();
                convertedOverride.variantGenerationMode = ShaderBuildSettings.ShaderVariantGenerationMode.SingleVariantWithDynamicBranching;
                convertedOverride.keywords = new ShaderBuildSettings.KeywordOverrideInfo[declaration.keywords.Length];
                for (int i = 0; i < declaration.keywords.Length; ++i)
                {
                    convertedOverride.keywords[i] = new ShaderBuildSettings.KeywordOverrideInfo(declaration.keywords[i], true);
                }

                bool showConvertedOverride = true;
                for (int i = 0; i < m_KeywordDeclarationOverrides.Count; ++i)
                {
                    if (!m_KeywordDeclarationOverrides[i].EqualKeywords(convertedOverride))
                        continue;

                    int keptKeywords = 0;
                    foreach (var keyword in m_KeywordDeclarationOverrides[i].keywords)
                    {
                        if (keyword.keepInBuild)
                            keptKeywords++;
                    }

                    if (keptKeywords == 1) // only a single variant left -> not converted, the user's row stands
                        showConvertedOverride = false;
                    else
                        takenOverUserOverride[i] = true;

                    break; // we expect only ever a single override with the exact same keyword set
                }

                if (showConvertedOverride)
                    m_FastBuildDisplayedOverrides.Add(convertedOverride);
            }

            // Then the user's own rows that Fast Build did not take over. Copied so that the rows on show
            // can never write back into the settings data.
            for (int i = 0; i < m_KeywordDeclarationOverrides.Count; ++i)
            {
                if (!takenOverUserOverride[i])
                    m_FastBuildDisplayedOverrides.Add(m_KeywordDeclarationOverrides[i].DeepCopy());
            }
        }

        // A declaration that is multi_compile or dynamic_branch in any shader is converted in that shader
        private static bool IsDeclaredOnlyAsShaderFeature(ShaderKeywordDeclarationInfo declaration)
        {
            return declaration.IsDeclaredAs(ShaderBuildSettings.ShaderVariantGenerationMode.MaterialUsageBasedVariants) &&
                !declaration.IsDeclaredAs(ShaderBuildSettings.ShaderVariantGenerationMode.AllVariants) &&
                !declaration.IsDeclaredAs(ShaderBuildSettings.ShaderVariantGenerationMode.SingleVariantWithDynamicBranching);
        }

        private void RefreshKeywordOverridesListView()
        {
            m_KeywordDeclarationOverridesListView.ClearSelection();
            // Rebound because Fast Build shows a resolved list in place of the settings data.
            m_KeywordDeclarationOverridesListView.itemsSource = DisplayedKeywordOverrides;
            m_KeywordDeclarationOverridesListView.reorderable = !m_FastBuildEnabled;
            m_KeywordDeclarationOverridesListView.showAddRemoveFooter = !m_FastBuildEnabled;
            m_KeywordDeclarationOverridesListView.RefreshItems();
            UpdateFastBuildControls();
        }

        private void UpdateFastBuildControls()
        {
            if (m_FastBuildDropdown == null)
                return;

            m_FastBuildDropdown.SetValueWithoutNotify(
                m_FastBuildDropdown.choices[m_FastBuildEnabled ? k_FastBuildOn : k_FastBuildOff]);

            if (m_ActiveModeLabel != null)
            {
                m_ActiveModeLabel.text = m_AppliedFastBuildEnabled
                    ? L10n.Tr("Active mode: On", null)
                    : L10n.Tr("Active mode: Off", null);
            }

            if (m_FastBuildInfoBox != null)
                m_FastBuildInfoBox.style.display = m_FastBuildEnabled ? DisplayStyle.Flex : DisplayStyle.None;
        }

        // --- Shader Compiler Backend Selection -----------------------------------------------

        private VisualElement MakeCompilerBackendItem()
        {
            var element = m_CompilerBackendRowUXML.Instantiate();
            FillSlotWithPopup<GraphicsDeviceType>(element, "GraphicsAPIDropdown",
                "compiler-backend-api-dropdown", v => v.ToString(), OnCompilerBackendApiChanged);
            FillSlotWithPopup<ShaderBuildSettings.ShaderCompilerToolchain>(element, "CompilerDropdown",
                "compiler-backend-compiler-dropdown", CompilerDisplayName, OnCompilerBackendCompilerChanged);
            return element;
        }

        // UXML can't express PopupField<T> for non-string T, so the template leaves an empty slot to swap out here.
        private static PopupField<T> FillSlotWithPopup<T>(VisualElement root, string name, string ussClass,
            Func<T, string> formatter, EventCallback<ChangeEvent<T>> changedCallback)
        {
            var slot = root.Q<VisualElement>(name);
            if (slot == null)
                return null;
            var parent = slot.parent;
            int idx = parent.IndexOf(slot);
            parent.Remove(slot);
            var popup = new PopupField<T>
            {
                name = name,
                choices = new List<T>(),
                formatListItemCallback = formatter,
                formatSelectedValueCallback = formatter,
            };
            popup.AddToClassList(ussClass);
            popup.RegisterValueChangedCallback(changedCallback);
            parent.Insert(idx, popup);
            return popup;
        }

        private BuildTarget GetCurrentBuildTarget()
        {
            if (m_IsTargetingBuildProfile && m_CachedBuildProfile != null)
                return m_CachedBuildProfile.buildTarget;
            return EditorUserBuildSettings.activeBuildTarget;
        }

        // Cached; invalidated only on build target change.
        private List<GraphicsDeviceType> GetSelectableApisForCurrentTarget()
        {
            var currentTarget = GetCurrentBuildTarget();
            if (m_SelectableApisCache != null && m_LastBuildTarget == currentTarget)
                return m_SelectableApisCache;

            m_LastBuildTarget = currentTarget;
            var result = new List<GraphicsDeviceType>();
            GraphicsDeviceType[] targetSupported;
            try
            {
                targetSupported = PlayerSettings.GetSupportedGraphicsAPIs(currentTarget)
                    ?? Array.Empty<GraphicsDeviceType>();
            }
            catch
            {
                targetSupported = Array.Empty<GraphicsDeviceType>();
            }

            for (int i = 0; i < targetSupported.Length; ++i)
            {
                var api = targetSupported[i];
                if (ShaderBuildSettings.SupportsCompilerToolchainOverride(api))
                    result.Add(api);
            }
            m_SelectableApisCache = result;
            return result;
        }

        private void BindCompilerBackendItem(VisualElement element, int index)
        {
            var apiPopup = element.Q<PopupField<GraphicsDeviceType>>("GraphicsAPIDropdown");
            var compilerPopup = element.Q<PopupField<ShaderBuildSettings.ShaderCompilerToolchain>>("CompilerDropdown");
            if (apiPopup == null || compilerPopup == null)
                return;

            if (index < 0 || index >= m_CompilerBackendSettings.Count)
                return;

            var row = m_CompilerBackendSettings[index];
            var selectable = GetSelectableApisForCurrentTarget();

            var inUseByOthers = new HashSet<GraphicsDeviceType>();
            for (int j = 0, n = m_CompilerBackendSettings.Count; j < n; ++j)
            {
                if (j != index)
                    inUseByOthers.Add(m_CompilerBackendSettings[j].graphicsAPI);
            }

            var apiChoices = new List<GraphicsDeviceType>(selectable.Count);
            for (int i = 0; i < selectable.Count; ++i)
            {
                var candidate = selectable[i];
                if (!inUseByOthers.Contains(candidate))
                    apiChoices.Add(candidate);
            }

            apiPopup.choices = apiChoices;
            apiPopup.SetValueWithoutNotify(row.graphicsAPI);
            apiPopup.tooltip = L10n.Tr("Select the graphics API this compiler choice applies to.", null);

            var supportedCompilers = ShaderBuildSettings.GetSupportedCompilerToolchainsForAPI(row.graphicsAPI)
                ?? new[] { ShaderBuildSettings.ShaderCompilerToolchain.Default };
            compilerPopup.choices = new List<ShaderBuildSettings.ShaderCompilerToolchain>(supportedCompilers);
            compilerPopup.SetValueWithoutNotify(row.compilerToolchainOverride);
            compilerPopup.SetEnabled(supportedCompilers.Length > 1);
            compilerPopup.tooltip = CompilerTooltipFor(row.graphicsAPI, row.compilerToolchainOverride);

            var rowApi = row.graphicsAPI;
            Func<ShaderBuildSettings.ShaderCompilerToolchain, string> displayNameForRow = c => CompilerDisplayNameFor(rowApi, c);
            compilerPopup.formatListItemCallback = displayNameForRow;
            compilerPopup.formatSelectedValueCallback = displayNameForRow;

            // Callbacks are registered once in MakeCompilerBackendItem; userData carries the row index they read.
            apiPopup.userData = index;
            compilerPopup.userData = index;
        }

        private void UnbindCompilerBackendItem(VisualElement element, int index)
        {
            var apiPopup = element.Q<PopupField<GraphicsDeviceType>>("GraphicsAPIDropdown");
            var compilerPopup = element.Q<PopupField<ShaderBuildSettings.ShaderCompilerToolchain>>("CompilerDropdown");
            if (apiPopup != null) apiPopup.userData = null;
            if (compilerPopup != null) compilerPopup.userData = null;
        }

        private static bool TryGetRowIndex(EventBase evt, int max, out int rowIndex)
        {
            rowIndex = -1;
            if ((evt.target as VisualElement)?.userData is not int idx)
                return false;
            if (idx < 0 || idx >= max)
                return false;
            rowIndex = idx;
            return true;
        }

        private void OnCompilerBackendApiChanged(ChangeEvent<GraphicsDeviceType> evt)
        {
            if (!TryGetRowIndex(evt, m_CompilerBackendSettings.Count, out int rowIndex))
                return;

            var api = evt.newValue;
            var row = m_CompilerBackendSettings[rowIndex];
            row.graphicsAPI = api;
            // Pre-select the recommended compiler for the new API, matching AddCompilerBackendRow.
            row.compilerToolchainOverride = PickRecommendedCompilerToolchainForAPI(api);
            m_CompilerBackendSettings[rowIndex] = row;
            m_CompilerBackendListView.RefreshItems();
            UpdateAddCompilerBackendButtonState();
            RecordPendingState(k_ChangeCompilerBackendAPIUndoName);
        }

        private void OnCompilerBackendCompilerChanged(ChangeEvent<ShaderBuildSettings.ShaderCompilerToolchain> evt)
        {
            if (!TryGetRowIndex(evt, m_CompilerBackendSettings.Count, out int rowIndex))
                return;

            var compiler = evt.newValue;
            var row = m_CompilerBackendSettings[rowIndex];
            row.compilerToolchainOverride = compiler;
            m_CompilerBackendSettings[rowIndex] = row;
            if (evt.target is VisualElement el)
                el.tooltip = CompilerTooltipFor(row.graphicsAPI, compiler);
            RecordPendingState(k_ChangeCompilerBackendCompilerUndoName);
        }

        // Recommended = first non-Default in the native list; Default if the API has no override entry.
        private static ShaderBuildSettings.ShaderCompilerToolchain PickRecommendedCompilerToolchainForAPI(GraphicsDeviceType api)
        {
            var supported = ShaderBuildSettings.GetSupportedCompilerToolchainsForAPI(api);
            if (supported != null)
            {
                for (int i = 0; i < supported.Length; ++i)
                {
                    if (supported[i] != ShaderBuildSettings.ShaderCompilerToolchain.Default)
                        return supported[i];
                }
            }
            return ShaderBuildSettings.ShaderCompilerToolchain.Default;
        }

        private GraphicsDeviceType? FindFirstUnusedSelectableApi()
        {
            var selectable = GetSelectableApisForCurrentTarget();
            var inUse = new HashSet<GraphicsDeviceType>();
            for (int j = 0, n = m_CompilerBackendSettings.Count; j < n; ++j)
                inUse.Add(m_CompilerBackendSettings[j].graphicsAPI);

            for (int i = 0; i < selectable.Count; ++i)
            {
                if (!inUse.Contains(selectable[i]))
                    return selectable[i];
            }
            return null;
        }

        private void AddCompilerBackendRow(BaseListView listView, Button addButton)
        {
            var apiOpt = FindFirstUnusedSelectableApi();
            if (apiOpt == null)
                return;

            var api = apiOpt.Value;
            m_CompilerBackendSettings.Add(new ShaderBuildSettings.ShaderCompilerSettings
            {
                graphicsAPI = api,
                compilerToolchainOverride = PickRecommendedCompilerToolchainForAPI(api),
            });
            m_CompilerBackendListView.RefreshItems();
            UpdateAddCompilerBackendButtonState();
            RecordPendingState(k_AddCompilerBackendUndoName);
        }

        private void OnCompilerBackendValidateCommand(ValidateCommandEvent evt)
        {
            if ((evt.commandName == EventCommandNames.Copy && m_CompilerBackendListView.selectedIndex >= 0)
                || (evt.commandName == EventCommandNames.Paste && ShaderCompilerBackendClipboard.CanPaste()))
            {
                evt.StopPropagation();
            }
        }

        private void OnCompilerBackendExecuteCommand(ExecuteCommandEvent evt)
        {
            if (evt.commandName == EventCommandNames.Copy)
            {
                var selectedSettings = new List<ShaderBuildSettings.ShaderCompilerSettings>();
                foreach (var index in m_CompilerBackendListView.selectedIndices)
                {
                    selectedSettings.Add(m_CompilerBackendSettings[index]);
                }

                if (selectedSettings.Count > 0)
                {
                    Clipboard.SetCustomValue(new ShaderCompilerBackendClipboard { compilerSettings = selectedSettings.ToArray() });
                    evt.StopPropagation();
                }
            }
            else if (evt.commandName == EventCommandNames.Paste)
            {
                var data = Clipboard.GetCustomValue<ShaderCompilerBackendClipboard>();
                if (data?.compilerSettings == null)
                    return;

                var settingsToPaste = FilterSettingsForSelectableApis(data.compilerSettings, out string skippedAPIsMsg);
                if(skippedAPIsMsg.Length > 0)
                    Debug.LogWarning(skippedAPIsMsg);
                bool changed = settingsToPaste.Length > 0 && PasteWithDuplicateCheck(m_CompilerBackendSettings, settingsToPaste,
                    (pasted, existing) => pasted.graphicsAPI == existing.graphicsAPI,
                    compilerSettings => compilerSettings.graphicsAPI.ToString(),
                    compilerSettings => compilerSettings,
                    L10n.Tr("{0} of the {1} pasted settings are for graphics APIs that already have settings in this build profile:\n{2}" +
                            "\nKeep your existing settings or replace them with the pasted ones?", null));
                if (changed)
                {
                    RecordPendingState(k_PasteCompilerBackendUndoName);
                    m_CompilerBackendListView.RefreshItems();
                    UpdateAddCompilerBackendButtonState();
                }

                evt.StopPropagation();
            }
        }

        private ShaderBuildSettings.ShaderCompilerSettings[] FilterSettingsForSelectableApis(ShaderBuildSettings.ShaderCompilerSettings[] settings, out string msg)
        {
            var selectable = GetSelectableApisForCurrentTarget();
            var kept = new List<ShaderBuildSettings.ShaderCompilerSettings>(settings.Length);
            var skippedApis = new List<string>();
            msg = string.Empty;
            foreach (var setting in settings)
            {
                if (selectable.Contains(setting.graphicsAPI))
                    kept.Add(setting);
                else
                    skippedApis.Add(setting.graphicsAPI.ToString());
            }

            if (skippedApis.Count > 0)
                msg = "Did not paste compiler backend settings for graphics APIs that " +
                      GetCurrentBuildTarget() + " does not support: " + string.Join(", ", skippedApis);

            return kept.ToArray();
        }

        private void OnCompilerBackendItemsRemoved(IEnumerable<int> indices)
        {
            m_CompilerBackendListView?.schedule.Execute(UpdateAddCompilerBackendButtonState);
            RecordPendingState(k_RemoveCompilerBackendUndoName);
        }

        private void UpdateAddCompilerBackendButtonState()
        {
            if (m_CompilerBackendListView == null)
                return;

            m_CompilerBackendListView.allowAdd = FindFirstUnusedSelectableApi() != null;
            bool hasSelectableApis = GetSelectableApisForCurrentTarget().Count > 0;
            m_CompilerBackendListView.style.display = hasSelectableApis ? DisplayStyle.Flex : DisplayStyle.None;
            if (m_CompilerBackendEmptyApisHelpBox != null)
                m_CompilerBackendEmptyApisHelpBox.style.display = hasSelectableApis ? DisplayStyle.None : DisplayStyle.Flex;
        }

        // --- Debug Symbols & Optimization Level -----------------------------------------------

        private void SetupDebugOptControls(VisualElement shaderBuildSettingsUI)
        {
            var container = shaderBuildSettingsUI.Q<VisualElement>("CompilerDebugOptSettings");
            if (container == null)
                return;

            m_EnableDebugSymbolsToggle = shaderBuildSettingsUI.Q<Toggle>("EnableDebugSymbolsToggle");
            if (m_EnableDebugSymbolsToggle != null)
                m_DebugSymbolsBaseTooltip = m_EnableDebugSymbolsToggle.tooltip ?? string.Empty;

            m_OptimizationLevelDropdown = FillSlotWithPopup<ShaderBuildSettings.ShaderOptimizationLevel>(
                shaderBuildSettingsUI, "OptimizationLevelDropdown", "optimization-level-dropdown",
                OptimizationLevelDisplayName, OnOptimizationLevelChanged);
            if (m_OptimizationLevelDropdown != null)
            {
                m_OptimizationLevelDropdown.label = L10n.Tr("Optimization Level", null);
                m_OptimizationLevelDropdown.choices = new List<ShaderBuildSettings.ShaderOptimizationLevel>(s_OptimizationLevels);
                m_OptimizationLevelDropdown.AddToClassList(BaseField<ShaderBuildSettings.ShaderOptimizationLevel>.alignedFieldUssClassName);
            }

            m_DebugSymbolsWarningHelpBox = new HelpBox(string.Empty, HelpBoxMessageType.Info);
            m_DebugSymbolsWarningHelpBox.style.display = DisplayStyle.None;
            m_OptimizationLevelWarningHelpBox = new HelpBox(string.Empty, HelpBoxMessageType.Info);
            m_OptimizationLevelWarningHelpBox.style.display = DisplayStyle.None;

            if (m_EnableDebugSymbolsToggle != null)
                container.Insert(container.IndexOf(m_EnableDebugSymbolsToggle) + 1, m_DebugSymbolsWarningHelpBox);
            if (m_OptimizationLevelDropdown != null)
                container.Insert(container.IndexOf(m_OptimizationLevelDropdown) + 1, m_OptimizationLevelWarningHelpBox);

            m_EnableDebugSymbolsToggle?.RegisterValueChangedCallback(OnDebugSymbolsChanged);

            container.RegisterCallback<AttachToPanelEvent>(_ =>
            {
                // Unsubscribe first so a detach/reattach can't register the handler twice.
                ObjectChangeEvents.changesPublished -= OnObjectChangesPublished;
                ObjectChangeEvents.changesPublished += OnObjectChangesPublished;
            });
            container.RegisterCallback<DetachFromPanelEvent>(_ => ObjectChangeEvents.changesPublished -= OnObjectChangesPublished);
        }

        private void OnObjectChangesPublished(ref ObjectChangeEventStream stream)
        {
            if (ReloadDebugOptIfBuildTargetChanged())
                return;

            RefreshApiDependentUIIfApisChanged();
        }

        private bool ReloadDebugOptIfBuildTargetChanged()
        {
            if (HasUnsavedChanges || m_LastLoadedDebugOptTarget == GetCurrentBuildTarget())
                return false;

            LoadDebugOptAndRefreshWarnings();
            SaveAppliedStates();
            return true;
        }

        private void OnDebugSymbolsChanged(ChangeEvent<bool> evt)
        {
            if (m_OptimizationLevelDropdown != null)
            {
                if (evt.newValue)
                {
                    m_OptLevelBeforeDebugForced = m_OptimizationLevelDropdown.value;
                    RecordPendingState(k_ChangeOptimizationLevelUndoName);
                }
                else
                    m_OptimizationLevelDropdown.SetValueWithoutNotify(m_OptLevelBeforeDebugForced);
            }
            UpdateOptimizationLevelEnabledState();
            RefreshApiDependentUI(GetEnabledApisForCurrentTarget());
            RecordPendingState(k_ChangeEnableDebugSymbolsUndoName);
        }

        private void OnOptimizationLevelChanged(ChangeEvent<ShaderBuildSettings.ShaderOptimizationLevel> evt)
        {
            RefreshApiDependentUI(GetEnabledApisForCurrentTarget());
            RecordPendingState(k_ChangeOptimizationLevelUndoName);
        }


        private void UpdateOptimizationLevelEnabledState()
        {
            if (m_OptimizationLevelDropdown == null || m_EnableDebugSymbolsToggle == null)
                return;

            bool debugOn = m_EnableDebugSymbolsToggle.value;
            if (debugOn && m_OptimizationLevelDropdown.value != ShaderBuildSettings.ShaderOptimizationLevel.Disabled)
                m_OptimizationLevelDropdown.SetValueWithoutNotify(ShaderBuildSettings.ShaderOptimizationLevel.Disabled);
            m_OptimizationLevelDropdown.SetEnabled(!debugOn);
            m_OptimizationLevelDropdown.tooltip = debugOn
                ? L10n.Tr("Optimization is disabled while debug symbols are enabled.", null)
                : L10n.Tr("Optimization level is applied to shaders for graphics APIs that support it.", null);
        }

        private static string OptimizationLevelDisplayName(ShaderBuildSettings.ShaderOptimizationLevel level)
        {
            switch (level)
            {
                case ShaderBuildSettings.ShaderOptimizationLevel.Default: return L10n.Tr("Default", null);
                case ShaderBuildSettings.ShaderOptimizationLevel.Disabled: return L10n.Tr("Disabled", null);
                case ShaderBuildSettings.ShaderOptimizationLevel.Low: return L10n.Tr("Low", null);
                case ShaderBuildSettings.ShaderOptimizationLevel.Medium: return L10n.Tr("Medium", null);
                case ShaderBuildSettings.ShaderOptimizationLevel.High: return L10n.Tr("High", null);
                default: return level.ToString();
            }
        }

        private static string ApiDisplayNameFor(GraphicsDeviceType api)
            => PlatformOrShared(ShaderBuildSettings.GetDisplayNameForAPI(api), ApiDisplayName(api));

        private static string ApiDisplayName(GraphicsDeviceType api)
        {
            switch (api)
            {
                case GraphicsDeviceType.Direct3D11: return L10n.Tr("DirectX 11 (FXC)", null);
                case GraphicsDeviceType.Direct3D12: return L10n.Tr("DirectX 12 (DXC)", null);
                case GraphicsDeviceType.Vulkan: return L10n.Tr("Vulkan", null);
                case GraphicsDeviceType.Metal: return L10n.Tr("Metal", null);
                case GraphicsDeviceType.OpenGLCore: return L10n.Tr("OpenGL (GLSL)", null);
                case GraphicsDeviceType.OpenGLES3: return L10n.Tr("OpenGL ES (GLSL)", null);
                case GraphicsDeviceType.WebGPU: return L10n.Tr("WebGPU", null);
                default: return api.ToString();
            }
        }

        // Warnings compare the single chosen value against the APIs the project actually builds for.
        private List<GraphicsDeviceType> GetEnabledApisForCurrentTarget()
        {
            var result = new List<GraphicsDeviceType>();
            try
            {
                var target = GetCurrentBuildTarget();
                // GetGraphicsAPIs reflects the active/global profile, not the one being edited, so prefer the edited profile's own override.
                GraphicsDeviceType[] apis = null;
                if (m_IsTargetingBuildProfile && m_CachedBuildProfile != null && m_CachedBuildProfile.buildProfilePlayerSettings != null)
                    apis = m_CachedBuildProfile.buildProfilePlayerSettings.GetGraphicsAPIs(target);

                apis ??= GetProjectSettingsGraphicsApis(target);
                apis ??= PlayerSettings.GetGraphicsAPIs(target);
                result.AddRange(apis ?? Array.Empty<GraphicsDeviceType>());
            }
            catch
            {
            }
            return result;
        }

        private static GraphicsDeviceType[] GetProjectSettingsGraphicsApis(BuildTarget target)
        {
            var projectSettingsPlayerSettings = PlayerSettings.GetProjectSettingsPlayerSettings();
            return projectSettingsPlayerSettings != null ? projectSettingsPlayerSettings.GetGraphicsAPIs_Internal(target) : null;
        }

        private void RefreshCapabilityWarnings(List<GraphicsDeviceType> enabledApis)
        {
            if (m_DebugSymbolsWarningHelpBox == null || m_OptimizationLevelWarningHelpBox == null)
                return;

            bool debugOn = m_EnableDebugSymbolsToggle != null && m_EnableDebugSymbolsToggle.value;
            var currentOptLevel = m_OptimizationLevelDropdown != null
                ? m_OptimizationLevelDropdown.value
                : ShaderBuildSettings.ShaderOptimizationLevel.Default;
            bool customOptOn = !debugOn && currentOptLevel != ShaderBuildSettings.ShaderOptimizationLevel.Default;

            var debugUnsupported = new List<GraphicsDeviceType>();
            var optUnsupported = new List<GraphicsDeviceType>();
            foreach (var api in enabledApis)
            {
                if (debugOn && !ShaderBuildSettings.SupportsDebugSymbols(api))
                    debugUnsupported.Add(api);
                if (customOptOn && !ShaderBuildSettings.SupportsOptimizationLevel(api))
                    optUnsupported.Add(api);
            }

            SetCapabilityWarning(m_DebugSymbolsWarningHelpBox, debugUnsupported, isDebug: true);
            SetCapabilityWarning(m_OptimizationLevelWarningHelpBox, optUnsupported, isDebug: false);
        }

        private void RefreshApiDependentUI(List<GraphicsDeviceType> enabledApis)
        {
            RefreshCapabilityWarnings(enabledApis);
            UpdateDebugSymbolsTooltip(enabledApis);
            m_LastWarnedEnabledApis = enabledApis;
        }

        private void UpdateDebugSymbolsTooltip(List<GraphicsDeviceType> enabledApis)
        {
            if (m_EnableDebugSymbolsToggle == null)
                return;

            m_EnableDebugSymbolsToggle.tooltip = PlatformOrShared(FindPlatformDebugSymbolsTooltip(enabledApis), m_DebugSymbolsBaseTooltip);
        }

        private static string FindPlatformDebugSymbolsTooltip(List<GraphicsDeviceType> enabledApis)
        {
            foreach (var api in enabledApis)
            {
                var platformTooltip = ShaderBuildSettings.GetDebugSymbolsTooltipForAPI(api);
                if (!string.IsNullOrEmpty(platformTooltip))
                    return platformTooltip;
            }

            return null;
        }

        // The enabled-API list can change from another inspector, so refresh only when the set actually differs.
        private void RefreshApiDependentUIIfApisChanged()
        {
            var enabledApis = GetEnabledApisForCurrentTarget();
            if (!EnabledApisEqual(enabledApis, m_LastWarnedEnabledApis))
                RefreshApiDependentUI(enabledApis);
        }

        private static bool EnabledApisEqual(List<GraphicsDeviceType> a, List<GraphicsDeviceType> b)
        {
            if (a == null || b == null)
                return a == b;
            if (a.Count != b.Count)
                return false;
            for (int i = 0, n = a.Count; i < n; ++i)
            {
                if (a[i] != b[i])
                    return false;
            }
            return true;
        }

        private static void SetCapabilityWarning(HelpBox box, List<GraphicsDeviceType> unsupported, bool isDebug)
        {
            if (unsupported.Count == 0)
            {
                box.style.display = DisplayStyle.None;
                return;
            }

            var names = string.Join(", ", unsupported.ConvertAll(ApiDisplayNameFor));
            string msg;
            if (unsupported.Count == 1)
                msg = isDebug
                    ? string.Format(L10n.Tr("{0} doesn't support debug symbols and will skip this setting.", null), names)
                    : string.Format(L10n.Tr("{0} doesn't support the selected optimization level and will use its default optimization level.", null), names);
            else
                msg = isDebug
                    ? string.Format(L10n.Tr("Some Graphics APIs don't support debug symbols and will skip this setting: {0}.", null), names)
                    : string.Format(L10n.Tr("Some Graphics APIs don't support the selected optimization level and will use their default optimization level: {0}.", null), names);

            box.text = msg;
            box.style.display = DisplayStyle.Flex;
        }

        private List<ShaderBuildSettings.ShaderCompilerSettings> ReadPersistedCompilerRows()
        {
            var rows = new List<ShaderBuildSettings.ShaderCompilerSettings>();
            var prop = GetCompilerSettingsProperty();
            if (prop != null)
            {
                for (int i = 0, n = prop.arraySize; i < n; ++i)
                {
                    var element = prop.GetArrayElementAtIndex(i);
                    rows.Add(new ShaderBuildSettings.ShaderCompilerSettings
                    {
                        graphicsAPI = (GraphicsDeviceType)element.FindPropertyRelative("graphicsAPI").intValue,
                        compilerToolchainOverride = (ShaderBuildSettings.ShaderCompilerToolchain)element.FindPropertyRelative("compilerToolchainOverride").intValue,
                        optimizationLevel = (ShaderBuildSettings.ShaderOptimizationLevel)element.FindPropertyRelative("optimizationLevel").intValue,
                        enableDebugSymbols = element.FindPropertyRelative("enableDebugSymbols").boolValue,
                    });
                }
            }
            return rows;
        }

        private ShaderBuildSettings.ShaderCompilerSettings[] ReadSanitizedCompilerRows()
        {
            return ShaderBuildSettings.SanitizeShaderCompilerSettings(ReadPersistedCompilerRows().ToArray());
        }

        private void LoadDebugOptAndRefreshWarnings()
        {
            bool debug = false;
            var level = ShaderBuildSettings.ShaderOptimizationLevel.Default;
            var enabledApis = GetEnabledApisForCurrentTarget();
            m_LastLoadedDebugOptTarget = GetCurrentBuildTarget();

            var enabledForTarget = new HashSet<GraphicsDeviceType>(enabledApis);
            foreach (var row in ReadSanitizedCompilerRows())
            {
                var api = row.graphicsAPI;
                if (!enabledForTarget.Contains(api))
                    continue;
                if (!ShaderBuildSettings.SupportsOptimizationLevel(api) && !ShaderBuildSettings.SupportsDebugSymbols(api))
                    continue;
                debug = row.enableDebugSymbols;
                level = row.optimizationLevel;
                break;
            }

            m_OptLevelBeforeDebugForced = level;
            m_EnableDebugSymbolsToggle?.SetValueWithoutNotify(debug);
            m_OptimizationLevelDropdown?.SetValueWithoutNotify(level);
            UpdateOptimizationLevelEnabledState();
            RefreshApiDependentUI(enabledApis);
        }

        private ShaderBuildSettings.ShaderCompilerSettings[] BuildMergedCompilerSettings()
        {
            var byApi = new Dictionary<GraphicsDeviceType, ShaderBuildSettings.ShaderCompilerSettings>();
            foreach (var row in ReadSanitizedCompilerRows())
                byApi[row.graphicsAPI] = row;

            if (m_IsTargetingBuildProfile)
            {
                foreach (var api in new List<GraphicsDeviceType>(byApi.Keys))
                {
                    if (!ShaderBuildSettings.SupportsCompilerToolchainOverride(api))
                        continue;
                    var s = byApi[api];
                    s.compilerToolchainOverride = ShaderBuildSettings.ShaderCompilerToolchain.Default;
                    byApi[api] = s;
                }
                foreach (var row in m_CompilerBackendSettings)
                {
                    if (!byApi.TryGetValue(row.graphicsAPI, out var s))
                        s = new ShaderBuildSettings.ShaderCompilerSettings
                        {
                            graphicsAPI = row.graphicsAPI,
                            optimizationLevel = ShaderBuildSettings.ShaderOptimizationLevel.Default,
                            enableDebugSymbols = false,
                        };
                    s.compilerToolchainOverride = row.compilerToolchainOverride;
                    byApi[row.graphicsAPI] = s;
                }
            }

            bool debug = m_EnableDebugSymbolsToggle != null && m_EnableDebugSymbolsToggle.value;
            var level = m_OptimizationLevelDropdown != null
                ? m_OptimizationLevelDropdown.value
                : ShaderBuildSettings.ShaderOptimizationLevel.Default;

            if (debug)
                level = m_OptLevelBeforeDebugForced;

            return ShaderBuildSettings.MergeCompilerSettings(byApi.Values, debug, level, GetEnabledApisForCurrentTarget());
        }
    }
}
