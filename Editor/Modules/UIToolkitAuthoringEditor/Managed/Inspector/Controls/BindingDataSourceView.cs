// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using Unity.Properties;
using System.Diagnostics;
using UnityEditor;
using UnityEditor.Search;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.Search;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace Unity.UIToolkit.Editor;

/// <summary>
/// View that displays the binding data source information of a VisualElement.
/// </summary>
[UxmlElement]
internal partial class BindingDataSourceView : BindableElement
{
    public const string UssClassName = "unity-binding-data-source-view";
    public const string TabButtonUssClassName = "unity-binding-data-source-tab-button";
    const string k_DataSourceObjectTabStatusIndicatorName = "DataSourceAsObjTabStatusIndicator";
    const string k_DataSourceTypeTabStatusIndicatorName = "DataSourceAsTypeTabStatusIndicator";
    const string k_IsFieldConfiguredPropertyId = "__BindingDataSourceView_FieldConfigured";
    const string k_PathPickerButtonUssClassName = "unity-binding-data-source-path-picker-button";
    const string k_PathSuggestionUssClassName = "unity-binding-data-source-path-suggestion";
    const int k_PathSuggestionDelayMs = 300;
    const int k_PathSuggestionMaxVisits = 50000;
    static readonly string k_DataSourceLabel = L10n.Tr("Data Source", null);
    static readonly string k_DataSourcePathLabel = L10n.Tr("Data Source Path", null);

    internal const string k_DataSourceUnityObjectPropertyId = nameof(dataSourceUnityObject);
    internal const string k_DataSourcePathPropertyId = nameof(dataSourcePathString);

    const string k_VisualTreeAsset = "UIToolkitAuthoring/Inspector/BindingDataSourceView.uxml";

    internal const string k_BindingWindowNotResolvedPathErrorMessage = "Path cannot be resolved";

    internal struct TestAccess
    {
        public ToggleButtonGroup dataSourceButtonStrip;
        public UxmlAttributeField dataSourceObjectField;
        public UxmlAttributeField dataSourceTypeField;
        public UxmlAttributeField dataSourcePathField;
        public AnyObjectField dataSourceObjectField_VisualInput;
        public UxmlTypeReferenceField dataSourceTypeField_VisualInput;
        public TextField dataSourcePathField_VisualInput;
        public Button dataSourcePathPickerButton;
        public HelpBox pathWarningBox;
        public VisualElement dataSourceObjectTabStatusIndicator;
        public VisualElement dataSourceTypeTabStatusIndicator;
    }

    // Note: They are internal only to be accessible in tests
    internal TestAccess testAccess => new()
    {
        dataSourceButtonStrip = m_DataSourceButtonStrip,
        dataSourceObjectField = m_DataSourceObjectField,
        dataSourceTypeField = m_DataSourceTypeField,
        dataSourcePathField = m_DataSourcePathField,
        dataSourceObjectField_VisualInput = m_DataSourceObjectField.Q<AnyObjectField>(),
        dataSourceTypeField_VisualInput = m_DataSourceTypeField.Q<UxmlTypeReferenceField>(),
        dataSourcePathField_VisualInput = m_DataSourcePathField.Q<TextField>(),
        dataSourcePathPickerButton = m_DataSourcePathPickerButton,
        pathWarningBox = m_PathWarningBox,
        dataSourceObjectTabStatusIndicator = m_DataSourceObjectTabStatusIndicator,
        dataSourceTypeTabStatusIndicator = m_DataSourceTypeTabStatusIndicator,
    };

    ToggleButtonGroup m_DataSourceButtonStrip;
    VisualElement m_DataSourceObjectTabStatusIndicator;
    VisualElement m_DataSourceTypeTabStatusIndicator;
    UxmlAttributeField m_DataSourceObjectField;
    UxmlAttributeField m_DataSourceTypeField;
    UxmlAttributeField m_DataSourcePathField;
    Button m_DataSourcePathPickerButton;
    Button m_PathSuggestionButton;
    Label m_PathSuggestionPathLabel;
    Label m_PathSuggestionTypeLabel;
    string m_PathSuggestion;
    IVisualElementScheduledItem m_PathSuggestionItem;
    VisualElement m_PathPickerElement;
    DataBinding m_PathPickerBinding;
    object m_PathPickerSource;
    Type m_PathPickerType;
    HelpBox m_PathWarningBox;

    IVisualElementScheduledItem m_UpdateControlsScheduledItem;

    bool m_UsesDataSourceObject;

    bool UsesDataSourceObject
    {
        get => m_UsesDataSourceObject;
        set
        {
            if (m_UsesDataSourceObject == value)
                return;

            m_UsesDataSourceObject = value;
            if (m_DataSourceButtonStrip != null)
            {
                m_DataSourceButtonStrip.value = value
                    ? new ToggleButtonGroupState(0b01, 2)
                    : new ToggleButtonGroupState(0b10, 2);
                UpdateSourceVisibility();
            }
        }
    }

    [UxmlAttribute("binding-editing-mode")]
    public bool IsBindingEditingMode { get; set; }

    public BindingDataSourceView()
    {
        AddToClassList(UssClassName);

        var vta = EditorGUIUtility.Load(k_VisualTreeAsset) as VisualTreeAsset;
        vta.CloneTree(this);

        m_DataSourceButtonStrip = this.Q<ToggleButtonGroup>();
        m_DataSourceButtonStrip.AddToClassList(ToggleButtonGroup.alignedFieldUssClassName);
        m_DataSourceObjectTabStatusIndicator =
            m_DataSourceButtonStrip.Q<VisualElement>(k_DataSourceObjectTabStatusIndicatorName);
        m_DataSourceTypeTabStatusIndicator =
            m_DataSourceButtonStrip.Q<VisualElement>(k_DataSourceTypeTabStatusIndicatorName);

        // Allows buttons to be clicked even when the view is disabled
        foreach (var button in m_DataSourceButtonStrip.Query<Button>().ToList())
        {
            button.clickable.acceptClicksIfDisabled = true;
        }

        m_DataSourceButtonStrip.RegisterValueChangedCallback(evt =>
        {
            UsesDataSourceObject = evt.newValue[0];
            DelayedUpdateControls();
        });

        // Data Source Object
        m_DataSourceObjectField = this.Q<UxmlAttributeField>("DataSourceObjectField");
        m_DataSourceObjectField.decorator.customFieldAffordanceDataUpdate = UpdateDataSourceFieldAffordanceData;
        m_DataSourceObjectField.Q<PropertyField>().reset += () =>
        {
            var field = m_DataSourceObjectField.Q<AnyObjectField>();

            if (field.HasProperty(k_IsFieldConfiguredPropertyId))
            {
                return;
            }

            field.SetProperty(k_IsFieldConfiguredPropertyId, true);
            field.label = k_DataSourceLabel;
            field.RegisterValueChangedCallback(OnFieldValueChanged);
        };

        // Data Source Type
        m_DataSourceTypeField = this.Q<UxmlAttributeField>("DataSourceTypeField");
        m_DataSourceTypeField.decorator.customFieldAffordanceDataUpdate = UpdateDataSourceFieldAffordanceData;
        m_DataSourceTypeField.Q<PropertyField>().reset += () =>
        {
            var field = m_DataSourceTypeField.Q<UxmlTypeReferenceField>();

            if (field.HasProperty(k_IsFieldConfiguredPropertyId))
            {
                return;
            }

            field.SetProperty(k_IsFieldConfiguredPropertyId, true);
            field.label = k_DataSourceLabel;
            field.RegisterValueChangedCallback(OnFieldValueChanged);
        };

        // Data Source Path
        m_DataSourcePathField = this.Q<UxmlAttributeField>("DataSourcePathField");
        m_DataSourcePathField.Q<PropertyField>().reset += () =>
        {
            var field = m_DataSourcePathField.Q<TextField>();

            if (field.HasProperty(k_IsFieldConfiguredPropertyId))
            {
                return;
            }

            field.SetProperty(k_IsFieldConfiguredPropertyId, true);
            field.isDelayed = true;
            field.RegisterValueChangedCallback(OnFieldValueChanged);
            m_DataSourcePathPickerButton = new Button(ShowDataSourcePathPicker)
            {
                tooltip = L10n.Tr("Select a path from the data source", null),
                enabledSelf = false
            };
            m_DataSourcePathPickerButton.AddToClassList(k_PathPickerButtonUssClassName);
            m_DataSourcePathPickerButton.style.backgroundImage =
                Background.FromTexture2D(EditorGUIUtility.FindTexture("Search Icon"));
            field.Add(m_DataSourcePathPickerButton);

            m_PathSuggestionButton = new Button(() => ApplyDataSourcePath(m_PathSuggestion));
            m_PathSuggestionButton.AddToClassList(k_PathSuggestionUssClassName);
            m_PathSuggestionPathLabel = new Label();
            m_PathSuggestionPathLabel.AddToClassList(k_PathSuggestionUssClassName + "__path");
            m_PathSuggestionTypeLabel = new Label();
            m_PathSuggestionTypeLabel.AddToClassList(k_PathSuggestionUssClassName + "__type");
            m_PathSuggestionButton.Add(m_PathSuggestionPathLabel);
            m_PathSuggestionButton.Add(m_PathSuggestionTypeLabel);
            m_PathSuggestionButton.style.display = DisplayStyle.None;
            RegisterCallback<DetachFromPanelEvent>(_ => m_PathSuggestionButton.RemoveFromHierarchy());

            field.RegisterCallback<InputEvent>(OnPathInput);
            field.RegisterCallback<KeyDownEvent>(OnPathKeyDown, TrickleDown.TrickleDown);
            field.RegisterCallback<FocusOutEvent>(_ =>
                m_PathSuggestionItem = schedule.Execute(HidePathSuggestion).StartingIn(200));
        };

        m_PathWarningBox = this.Q<HelpBox>("PathWarningBox");
        UpdateSourceVisibility();
        UsesDataSourceObject = true;

        m_DataSourceObjectField.Q<PropertyField>()
            ?.RegisterCallback<SerializedPropertyBindEvent>(OnDataSourceObjectFieldBound);
        m_DataSourceTypeField.Q<PropertyField>()
            ?.RegisterCallback<SerializedPropertyBindEvent>(OnDataSourceTypeFieldBound);
    }

    void OnFieldValueChanged(EventBase evt)
    {
        DelayedUpdateControls();
    }

    void UpdateDataSourceFieldAffordanceData(UxmlAttributeFieldDecorator decorator,
        in FieldAffordanceData affordanceData, VisualElement element, Binding binding, bool isInline)
    {
        // Do not update the affordance for overridden or bound properties, but still trigger a control update
        // so tab indicators reflect whether the other tab's field has a value set.
        if (isInline || binding != null)
        {
            DelayedUpdateControls();
            return;
        }

        // If we have an inherited data source or data source type, update the affordance to show it
        if (decorator == m_DataSourceObjectField.decorator && GetInheritedDataSourceObject() != null)
        {
            affordanceData.sourceTypeInfo = FieldAffordanceSourceInfoType.Inherited;
        }
        else if (decorator == m_DataSourceTypeField.decorator && GetInheritedDataSourceType() != null)
        {
            affordanceData.sourceTypeInfo = FieldAffordanceSourceInfoType.Inherited;
        }

        DelayedUpdateControls();
    }

    void UpdateTabsIndicators()
    {
        bool isOnObjectTab = m_DataSourceButtonStrip.value == new ToggleButtonGroupState(0b01, 2);

        var typeValue = m_DataSourceTypeField.boundProperty is { isValid: true } typeProperty ? typeProperty.stringValue : null;
        bool typeHasValue = !string.IsNullOrEmpty(typeValue) || GetInheritedDataSourceType() != null;

        var objectValue = m_DataSourceObjectField.boundProperty is { isValid: true } objectProperty ? objectProperty.boxedValue : null;
        bool objectHasValue = objectValue != null || GetInheritedDataSourceObject() != null;

        m_DataSourceObjectTabStatusIndicator.style.visibility =
            (!isOnObjectTab && objectHasValue) ? Visibility.Visible : Visibility.Hidden;
        m_DataSourceTypeTabStatusIndicator.style.visibility =
            (isOnObjectTab && typeHasValue) ? Visibility.Visible : Visibility.Hidden;
    }

    /// <summary>
    /// Gets the value of data source object field.
    /// </summary>
    public Object GetDataSourceObjectValue() => m_DataSourceObjectField?.Q<AnyObjectField>()?.value;

    /// <summary>
    /// Gets the value of the data source type field.
    /// </summary>
    public Type GetDataSourceTypeValue()
    {
        var fullTypeName = m_DataSourceTypeField.Q<UxmlTypeReferenceField>()?.value;

        if (!string.IsNullOrEmpty(fullTypeName))
            return Type.GetType(fullTypeName);
        return null;
    }

    /// <summary>
    /// Gets The value of the data source path field.
    /// </summary>
    public string GetDataSourcePathValue() => m_DataSourcePathField?.Q<TextField>()?.text;

    /// <summary>
    /// Gets data source inherited from the selected VisualElement.
    /// </summary>
    public object GetInheritedDataSourceObject()
    {
        var startingElement = IsBindingEditingMode
            ? m_DataSourceObjectField.decorator.context?.element
            : m_DataSourceObjectField.decorator.context?.element?.parent;
        if (startingElement == null)
            return null;

        DataBindingUtility.TryGetRelativeDataSourceFromHierarchy(startingElement, out var source);
        return source;
    }

    /// <summary>
    /// Gets data source type inherited from the selected VisualElement.
    /// </summary>
    public Type GetInheritedDataSourceType()
    {
        var startingElement = IsBindingEditingMode
            ? m_DataSourceObjectField.decorator.context?.element
            : m_DataSourceTypeField.decorator.context?.element?.parent;
        if (startingElement == null)
            return null;

        DataBindingUtility.TryGetRelativeDataSourceTypeFromHierarchy(startingElement, out var sourceType);
        return sourceType;
    }

    void OnDataSourceObjectFieldBound(SerializedPropertyBindEvent evt)
    {
        schedule.Execute(() =>
        {
            if (panel == null)
                return;
            UpdateDataSourceObjectField();
        });
    }

    void UpdateDataSourceObjectField()
    {
        var field = m_DataSourceObjectField.Q<AnyObjectField>();

        if (field == null)
            return;

        if (m_DataSourceObjectField.boundProperty is not { isValid: true } property)
            return;

        // Get the actual value of the data source object serialized property, which may be
        // different from the field value if it is inherited.
        var dataSourceObj = property.boxedValue;

        // If there is no data source object set, try to get an inherited one
        if (dataSourceObj == null)
        {
            field.SetObjectWithoutNotify(GetInheritedDataSourceObject());
        }

        DelayedUpdateControls();
    }

    void OnDataSourceTypeFieldBound(SerializedPropertyBindEvent evt)
    {
        schedule.Execute(() =>
        {
            if (panel == null)
                return;
            UpdateDataSourceTypeField();
        });
    }

    void UpdateDataSourceTypeField()
    {
        var field = m_DataSourceTypeField.Q<BaseField<string>>();

        if (field == null)
            return;

        if (m_DataSourceTypeField.boundProperty is not { isValid: true } property)
            return;

        // Get the actual value of the data source type serialized property, which may be
        // different from the field value if it is inherited
        var sourceTypeValue = property.stringValue;

        if (string.IsNullOrEmpty(sourceTypeValue))
        {
            var type = GetInheritedDataSourceType();
            if (type != null)
            {
                var fullNameWithAssembly = $"{type.FullName}, {type.Assembly.GetName().Name}";

                field.SetValueWithoutNotify(fullNameWithAssembly);
            }
        }
    }

    void DelayedUpdateControls()
    {
        if (m_UpdateControlsScheduledItem == null)
        {
            m_UpdateControlsScheduledItem = schedule.Execute(UpdateControls);
        }
        else
        {
            m_UpdateControlsScheduledItem.Pause();
            m_UpdateControlsScheduledItem.Resume();
        }
    }

    /// <summary>
    ///  Updates the state of controls.
    /// </summary>
    void UpdateControls()
    {
        UpdateDataSourcePathPicker();
        UpdateWarningBox();
        UpdateTabsIndicators();
    }

    void UpdateDataSourcePathPicker()
    {
        if (m_DataSourcePathPickerButton == null || m_DataSourceObjectField == null || m_DataSourceTypeField == null
            || m_DataSourcePathField?.Context?.element == null
            || m_DataSourcePathField?.boundProperty is not { isValid: true })
            return;

        var context = m_DataSourcePathField.Context;

        m_PathPickerElement = context.element;
        m_PathPickerSource = UsesDataSourceObject ? GetDataSourceObjectValue() ?? GetInheritedDataSourceObject() : null;
        m_PathPickerType = UsesDataSourceObject ? null : GetDataSourceTypeValue() ?? GetInheritedDataSourceType();

        var parentProperty = m_DataSourcePathField.boundProperty.Copy();

        parentProperty.Parent();

        using (new UxmlAttributesEditingContext.DisableUndoScope(context))
        {
            var result = UxmlAssetUtilities.SynchronizePath(context, parentProperty.propertyPath, true);

            m_PathPickerBinding = result.attributeOwner as DataBinding;
        }

        m_DataSourcePathPickerButton.SetEnabled(m_PathPickerSource != null || m_PathPickerType != null);
    }

    void ShowDataSourcePathPicker()
    {
        var provider = new DataSourcePathSearchProvider(m_PathPickerElement, m_PathPickerBinding, m_PathPickerSource, m_PathPickerType);
        var query = provider.HasBinding ? $"{DataSourcePathSearchProvider.CompatibleToken}:true " : string.Empty;
        var context = SearchService.CreateContext(provider, query);
        var state = new SearchViewState(context)
        {
            title = k_DataSourcePathLabel,
            queryBuilderEnabled = true,
            hideTabs = true,
            selectHandler = SelectDataSourcePath,
            flags = SearchViewFlags.CompactView |
                    SearchViewFlags.DisableBuilderModeToggle |
                    SearchViewFlags.DisableInspectorPreview |
                    SearchViewFlags.ObjectPicker
        };
        state.resultViewDescriptorList = new SearchResultViewDescriptorList(new[] { SearchListView.GetDescriptor() });
        SearchService.ShowPicker(state);
    }

    void OnPathInput(InputEvent evt)
    {
        var text = evt.newData;
        m_PathSuggestionItem?.Pause();
        if (string.IsNullOrEmpty(text) || !m_DataSourcePathPickerButton.enabledSelf)
        {
            HidePathSuggestion();
            return;
        }

        m_PathSuggestionItem = schedule.Execute(() => ShowPathSuggestion(text))
            .StartingIn(k_PathSuggestionDelayMs);
    }

    void ShowPathSuggestion(string text)
    {
        var provider = new DataSourcePathSearchProvider(m_PathPickerElement, m_PathPickerBinding, m_PathPickerSource, m_PathPickerType);
        if (!provider.TryFindClosest(text, k_PathSuggestionMaxVisits, out var path, out var type) || path == text)
        {
            HidePathSuggestion();
            return;
        }

        m_PathSuggestion = path;
        m_PathSuggestionPathLabel.text = path;
        m_PathSuggestionTypeLabel.text = type != null ? "(" + type.Name + ")" : string.Empty;
        m_PathSuggestionButton.style.display = DisplayStyle.Flex;
        AlignPathSuggestion();
    }

    void AlignPathSuggestion()
    {
        var input = m_DataSourcePathField.Q<TextField>()?.Q(className: TextField.inputUssClassName);
        var root = panel?.visualTree;
        if (input == null || root == null || float.IsNaN(input.worldBound.x))
            return;

        if (m_PathSuggestionButton.parent != root)
        {
            for (var ancestor = this as VisualElement; ancestor != null; ancestor = ancestor.parent)
            {
                for (var i = 0; i < ancestor.styleSheets.count; i++)
                {
                    if (!m_PathSuggestionButton.styleSheets.Contains(ancestor.styleSheets[i]))
                        m_PathSuggestionButton.styleSheets.Add(ancestor.styleSheets[i]);
                }
            }

            root.Add(m_PathSuggestionButton);
        }

        var parent = root;

        m_PathSuggestionButton.style.left = input.worldBound.x - parent.worldBound.x;
        m_PathSuggestionButton.style.top = input.worldBound.yMax - parent.worldBound.y - 1;
        m_PathSuggestionButton.style.width = input.worldBound.width;
        m_PathSuggestionButton.BringToFront();
    }

    void HidePathSuggestion()
    {
        if (m_PathSuggestionButton != null)
            m_PathSuggestionButton.style.display = DisplayStyle.None;
    }

    void OnPathKeyDown(KeyDownEvent evt)
    {
        if (m_PathSuggestionButton.style.display == DisplayStyle.None)
            return;

        if (evt.keyCode == KeyCode.Tab)
        {
            ApplyDataSourcePath(m_PathSuggestion);
            evt.StopPropagation();
        }
        else if (evt.keyCode == KeyCode.Escape)
        {
            HidePathSuggestion();
            evt.StopPropagation();
        }
    }

    void SelectDataSourcePath(SearchItem item, bool cancelled)
    {
        if (cancelled)
            return;

        ApplyDataSourcePath(item?.data is PropertyPathInfo info ? info.propertyPath.ToString() : string.Empty);
    }

    void ApplyDataSourcePath(string path)
    {
        HidePathSuggestion();

        // Setting the text does not send a ChangeEvent, which the PropertyField needs to update the UXML data.
        var textField = m_DataSourcePathField.Q<TextField>();
        using var evt = ChangeEvent<string>.GetPooled(textField.value, path);
        evt.elementTarget = textField;
        textField.SetValueWithoutNotify(path);
        textField.SendEvent(evt);
    }

    void UpdateWarningBox()
    {
        if (m_PathWarningBox == null)
            return;

        string pathWarningMessage = null;
        var sourceObject = GetDataSourceObjectValue();
        var sourceType = GetDataSourceTypeValue();
        var sourcePath = GetDataSourcePathValue();

        if (sourceObject != null)
        {
            object sourceAnyObj = sourceObject;

            if (sourceAnyObj is AnyObjectField.NonUnityObjectValue value)
                sourceAnyObj = value.data;

            if (!string.IsNullOrEmpty(sourcePath) &&
                DataBindingUtility.IsPathValid(sourceAnyObj, sourcePath).returnCode != VisitReturnCode.Ok)
            {
                pathWarningMessage = k_BindingWindowNotResolvedPathErrorMessage;
            }
        }
        else if (sourceType != null)
        {
            if (!string.IsNullOrEmpty(sourcePath))
            {
                if (DataBindingUtility.IsPathValid(sourceType, sourcePath).returnCode != VisitReturnCode.Ok)
                {
                    pathWarningMessage = k_BindingWindowNotResolvedPathErrorMessage;
                }
            }
        }

        if (!string.IsNullOrEmpty(pathWarningMessage))
        {
            m_PathWarningBox.text = pathWarningMessage;
            m_PathWarningBox.style.display = DisplayStyle.Flex;
        }
        else
        {
            m_PathWarningBox.style.display = DisplayStyle.None;
        }
    }

    void UpdateSourceVisibility()
    {
        m_DataSourceObjectField.style.display = UsesDataSourceObject ? DisplayStyle.Flex : DisplayStyle.None;
        m_DataSourceTypeField.style.display = UsesDataSourceObject ? DisplayStyle.None : DisplayStyle.Flex;
    }
}
