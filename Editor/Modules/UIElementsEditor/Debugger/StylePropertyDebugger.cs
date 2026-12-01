// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.UIElements.StyleSheets;
using UnityEditor.UIElements.StyleSheets;
using UnityEngine.Assertions;
using UnityEngine.TextCore.Text;
using Cursor = UnityEngine.UIElements.Cursor;

namespace UnityEditor.UIElements.Debugger
{
    internal struct StylePropertyInfo
    {
        public string name;
        public StylePropertyId id;
        public Type type;
        public string[] longhands; // For shorthands property only

        public bool isShorthand => longhands != null;
    }

    internal static class SpecificityLabels
    {
        public static readonly string UnityStyleSheet = L10n.Tr("Unity stylesheet", null);
        public static readonly string Inherited = L10n.Tr("inherited", null);
        public static readonly string Inline = L10n.Tr("inline", null);
        public static readonly string Default = L10n.Tr("default", null);
        public static readonly string Selector = L10n.Tr("selector", null);
    }

    internal partial class StylePropertyDebugger : VisualElement
    {
        [NoAutoStaticsCleanup] // style property metadata cache; populated by OnCodeLoaded, reused across inspectors
        static readonly List<StylePropertyInfo> s_StylePropertyInfos = new List<StylePropertyInfo>();

        private Dictionary<StylePropertyId, StyleField> m_IdToFieldDictionary = new Dictionary<StylePropertyId, StyleField>();
        private Dictionary<StylePropertyId, int> m_PropertySpecificityDictionary = new Dictionary<StylePropertyId, int>();

        internal const string customPropertiesFoldoutUssClassName = "unity-style-debugger__custom-properties";
        static readonly string s_CustomPropertiesLabel = L10n.Tr("Custom Properties", null);

        private Toolbar m_Toolbar;
        private Foldout m_CustomPropertiesFoldout;
        private bool m_CustomPropertiesExpandedBeforeSearch;
        private bool m_UserCollapsedDuringSearch;
        private Dictionary<string, TextField> m_CustomPropertyFieldsDictionary = new Dictionary<string, TextField>();
        private readonly HashSet<string> m_SeenCustomProperties = new HashSet<string>();
        private readonly List<string> m_CustomPropertiesToRemove = new List<string>();
        private VisualElement m_FieldsContainer;
        private string m_SearchFilter;
        private bool m_ShowAll;

        private VisualElement m_SelectedElement;

        internal bool showAll
        {
            get => m_ShowAll;
            set => m_ShowAll = value;
        }

        [OnCodeLoaded]
        static void InitializeStylePropertyInfos()
        {
            s_StylePropertyInfos.Clear();
            var names = StyleDebug.GetStylePropertyNames();
            foreach (var name in names)
            {
                var id = StyleDebug.GetStylePropertyIdFromName(name);

                var info = new StylePropertyInfo();
                info.name = name;
                info.id = id;
                info.type = StyleDebug.GetInlineStyleType(name);
                info.longhands = StyleDebug.GetLonghandPropertyNames(name);

                s_StylePropertyInfos.Add(info);
            }
        }

        public StylePropertyDebugger(VisualElement debuggerSelection)
        {
            m_SelectedElement = debuggerSelection;

            m_Toolbar = new Toolbar();
            Add(m_Toolbar);

            var searchField = new ToolbarSearchField();
            searchField.AddToClassList("unity-style-debugger-search");
            searchField.RegisterValueChangedCallback(e =>
            {
                var wasSearching = !string.IsNullOrEmpty(m_SearchFilter);
                var isSearching = !string.IsNullOrEmpty(e.newValue);
                if (!wasSearching && isSearching)
                {
                    m_CustomPropertiesExpandedBeforeSearch = m_CustomPropertiesFoldout.value;
                    m_UserCollapsedDuringSearch = false;
                }
                m_SearchFilter = e.newValue;
                // Restore through the value setter so the pre-search state is what gets persisted as view data.
                if (wasSearching && !isSearching)
                    m_CustomPropertiesFoldout.value = m_CustomPropertiesExpandedBeforeSearch;
                #pragma warning disable UAL0015 // rebuilt/resubscribed wholesale on the next reload via this object's own lifecycle; a stale value in the interim is never observed
                BuildFields();
                #pragma warning restore UAL0015
            });
            m_Toolbar.Add(searchField);

            var showAllToggle = new ToolbarToggle();
            showAllToggle.AddToClassList("unity-style-debugger-toggle");
            showAllToggle.text = "Show all";
            showAllToggle.RegisterValueChangedCallback(e =>
            {
                m_ShowAll = e.newValue;
                BuildFields();
            });
            m_Toolbar.Add(showAllToggle);

            m_CustomPropertiesFoldout = new Foldout { value = false, viewDataKey = "CustomPropertiesFoldout" };
            m_CustomPropertiesFoldout.AddToClassList(customPropertiesFoldoutUssClassName);
            m_CustomPropertiesFoldout.RegisterValueChangedCallback(e =>
            {
                if (e.target != m_CustomPropertiesFoldout)
                    return;
                if (!string.IsNullOrEmpty(m_SearchFilter))
                    m_UserCollapsedDuringSearch = !e.newValue;
                // Fields are not built while collapsed, so build them on expand.
                if (e.newValue && m_SelectedElement.IsLive())
                    RefreshCustomProperties();
            });
            Add(m_CustomPropertiesFoldout);
            m_CustomPropertiesFoldout.style.display = DisplayStyle.None;

            m_FieldsContainer = new VisualElement();
            Add(m_FieldsContainer);

            if (m_SelectedElement != null)
                BuildFields();

            AddToClassList("unity-style-debugger");
        }

        public void Refresh()
        {
            RefreshFields();
        }

        public void SetMatchRecords(VisualElement selectedElement, IEnumerable<SelectorMatchRecord> matchRecords)
        {
            m_SelectedElement = selectedElement;
            m_PropertySpecificityDictionary.Clear();

            if (selectedElement != null)
                StyleDebug.FindSpecifiedStyles(selectedElement.computedStyle, matchRecords, m_PropertySpecificityDictionary);

            BuildFields();
        }

        private void FindInlineStyles()
        {
            if (m_SelectedElement.inlineStyleAccess == null)
                return;

            var inlineRuleProperties = m_SelectedElement.inlineStyleAccess.inlineRule.properties;
            if (inlineRuleProperties != null)
            {
                foreach (var property in inlineRuleProperties)
                {
                    m_PropertySpecificityDictionary[property.id] = StyleDebug.InlineSpecificity;
                }
            }

            foreach (var id in StylePropertyUtil.AllPropertyIds())
            {
                if (m_SelectedElement.inlineStyleAccess.IsValueSet(id))
                    m_PropertySpecificityDictionary[id] = StyleDebug.InlineSpecificity;
            }
        }

        internal void BuildFields()
        {
            m_FieldsContainer.Clear();
            m_IdToFieldDictionary.Clear();

            RefreshFields();
        }

        private void RefreshFields()
        {
            if (!m_SelectedElement.IsLive())
                return;

            FindInlineStyles();

            RefreshCustomProperties();

            foreach (var propertyInfo in s_StylePropertyInfos)
            {
                if (propertyInfo.isShorthand)
                    continue;

                var styleName = propertyInfo.name;
                if (!string.IsNullOrEmpty(m_SearchFilter) &&
                    styleName.IndexOf(m_SearchFilter, StringComparison.InvariantCultureIgnoreCase) == -1)
                    continue;

                try
                {
                    var id = propertyInfo.id;
                    var val = StyleDebug.GetComputedStyleValue(m_SelectedElement.computedStyle, id);

                    var specificity = m_PropertySpecificityDictionary.GetValueOrDefault(id, CSSSpec.InvalidSpecificityScore);

                    StyleField sf = null;
                    m_IdToFieldDictionary.TryGetValue(id, out sf);
                    if (m_ShowAll || specificity != StyleDebug.UndefinedSpecificity)
                    {
                        if (sf != null)
                        {
                            sf.RefreshPropertyValue(val, specificity);
                        }
                        else
                        {
                            sf = new StyleField(m_SelectedElement, propertyInfo, val, specificity);
                            m_FieldsContainer.Add(sf);
                            m_IdToFieldDictionary[id] = sf;
                        }
                    }
                    else if (sf != null)
                    {
                        // Style property is not applied anymore, remove the field
                        m_IdToFieldDictionary.Remove(id);
                        m_FieldsContainer.Remove(sf);
                    }
                }
                catch (Exception e)
                {
                    throw (new Exception($"Error while updating style property: {styleName}", e));
                }
            }
        }

        private void RefreshCustomProperties()
        {
            var customProperties = m_SelectedElement.computedStyle.customProperties;
            var hasFilter = !string.IsNullOrEmpty(m_SearchFilter);
            var totalCount = customProperties.Count;
            var matchCount = 0;

            foreach (var customProperty in customProperties)
            {
                var styleName = customProperty.Key.ToString();
                if (hasFilter && styleName.IndexOf(m_SearchFilter, StringComparison.InvariantCultureIgnoreCase) == -1)
                    continue;
                matchCount++;
            }

            m_CustomPropertiesFoldout.text = hasFilter && matchCount != totalCount
                ? $"{s_CustomPropertiesLabel} ({matchCount}/{totalCount})"
                : $"{s_CustomPropertiesLabel} ({totalCount})";
            m_CustomPropertiesFoldout.style.display = matchCount > 0 ? DisplayStyle.Flex : DisplayStyle.None;

            // Auto-expand when search finds matches, unless the user already collapsed during this search.
            // SetValueWithoutNotify does not save view data, so the persisted state stays the user's choice.
            if (hasFilter && matchCount > 0 && !m_UserCollapsedDuringSearch)
                m_CustomPropertiesFoldout.SetValueWithoutNotify(true);

            // While collapsed only the header is updated; the fields are built when the foldout is expanded.
            if (!m_CustomPropertiesFoldout.value)
                return;

            // Update fields in place to preserve focus and text selection.
            var seen = m_SeenCustomProperties;
            seen.Clear();
            foreach (var customProperty in customProperties)
            {
                var styleName = customProperty.Key.ToString();
                if (hasFilter && styleName.IndexOf(m_SearchFilter, StringComparison.InvariantCultureIgnoreCase) == -1)
                    continue;

                var valueStr = customProperty.Value.sheet.ReadAsString(customProperty.Value.handle);
                if (m_CustomPropertyFieldsDictionary.TryGetValue(styleName, out var textField))
                {
                    textField.SetValueWithoutNotify(valueStr);
                }
                else
                {
                    textField = new TextField(styleName) { isReadOnly = true };
                    textField.AddToClassList("unity-style-field");
                    textField.SetValueWithoutNotify(valueStr);
                    m_CustomPropertiesFoldout.Add(textField);
                    m_CustomPropertyFieldsDictionary[styleName] = textField;
                }
                seen.Add(styleName);
            }

            // Remove fields for properties no longer present or no longer matching the filter.
            var toRemove = m_CustomPropertiesToRemove;
            toRemove.Clear();
            foreach (var key in m_CustomPropertyFieldsDictionary.Keys)
            {
                if (!seen.Contains(key))
                    toRemove.Add(key);
            }
            foreach (var key in toRemove)
            {
                m_CustomPropertiesFoldout.Remove(m_CustomPropertyFieldsDictionary[key]);
                m_CustomPropertyFieldsDictionary.Remove(key);
            }
        }

        internal static string GetUSSPropertyNameFromComputedStyleName(string computedStyleName)
        {
            var sb = new StringBuilder();

            if (computedStyleName == "unityFontStyleAndWeight")
                sb.Append("unity-font-style");
            else
            {
                foreach (var c in computedStyleName)
                {
                    if (char.IsUpper(c))
                        sb.Append("-");

                    sb.Append(char.ToLowerInvariant(c));
                }
            }

            return sb.ToString();
        }
    }

    internal class StyleField : VisualElement
    {
        private VisualElement m_SelectedElement;
        private Label m_SpecificityLabel;
        private readonly StylePropertyInfo m_PropertyInfo;
        private readonly string m_PropertyName;

        internal const string invalidUssClassName = "unity-style-field--invalid";

        public StyleField(VisualElement selectedElement, StylePropertyInfo propInfo, object value, int specificity)
        {
            AddToClassList("unity-style-field");

            m_SelectedElement = selectedElement;
            m_PropertyInfo = propInfo;
            m_PropertyName = propInfo.name;

            m_SpecificityLabel = new Label();
            m_SpecificityLabel.AddToClassList("unity-style-field__specificity-label");
            m_SpecificityLabel.style.minWidth = 130;

            #pragma warning disable UAL0015 // rebuilt/resubscribed wholesale on the next reload via this object's own lifecycle; a stale value in the interim is never observed
            RefreshPropertyValue(value, specificity);
            #pragma warning restore UAL0015

            this.AddManipulator(new ContextualMenuManipulator((evt) =>
            {
                evt.menu.AppendAction("Set Initial", (x) => SetKeyword(StyleKeyword.Initial), DropdownMenuAction.AlwaysEnabled);
                evt.menu.AppendAction("Set Null keyword (Remove Inline style set through code)", (x) => SetKeyword(StyleKeyword.Null),
                    (_) => m_SelectedElement?.inlineStyleAccess?.IsValueSet(m_PropertyInfo.id) ?? false ? DropdownMenuAction.Status.Normal : DropdownMenuAction.Status.Disabled);

                foreach (var value in StyleDebug.GetValidKeyword(m_PropertyInfo.id))
                    evt.menu.AppendAction($"Set {value.ToString()}", (x) => SetKeyword(value), DropdownMenuAction.AlwaysEnabled);
            }));
        }

        public void SetKeyword(StyleKeyword keyword)
        {
            StyleDebug.SetInlineKeyword(m_SelectedElement.style, m_PropertyInfo.id, keyword);
            FullUpdateParents();
        }

        void FullUpdateParents()
        {
            //Find the parent and update the list of properties.
            // This is needed when unsetting a property because the match rules need to be updated
            var propDebug = parent;
            while (propDebug != null)
            {
                if (propDebug is StylesDebugger prop)
                {
                    prop.UpdateMatches();
                    break;
                }
                propDebug = propDebug.parent;
            }
        }

        public void RefreshPropertyValue(object val, int specificity)
        {
            if (val is float floatValue)
            {
                UpdateORCreateField<FloatField, float>(val);
            }
            else if (val is int intValue)
            {
                if (m_PropertyInfo.id == StylePropertyId.ZIndex)
                {
                    if (childCount > 0 && ElementAt(0) is not AutoIntegerField)
                        Clear();
                    UpdateORCreateField<AutoIntegerField, int>(val);
                }
                else
                {
                    UpdateORCreateField<IntegerField, int>(val);
                }
            }
            else if (val is Length lengthValue)
            {
                UpdateORCreateField<StyleLengthField, StyleLength>(new StyleLength(lengthValue));
            }
            else if (val is Color)
            {
                UpdateORCreateField<ColorField, Color>(val);
            }
            // Note: val may be null in case of reference type like "Font"
            else if (m_PropertyInfo.type == typeof(StyleFont))
            {
                var field = GetOrCreateObjectField<Font>();
                if (!IsFocused(field))
                    field.SetValueWithoutNotify(val as Font);
            }
            else if (val is FontDefinition fontDefinition)
            {
                ObjectField field;
                if (fontDefinition.fontAsset != null)
                {
                    field = GetOrCreateObjectField<FontAsset>();
                }
                else
                {
                    field = GetOrCreateObjectField<Font>();
                }

                if (!IsFocused(field))
                    field.SetValueWithoutNotify(fontDefinition.fontAsset != null ? (UnityEngine.Object)fontDefinition.fontAsset : (UnityEngine.Object)fontDefinition.font);
            }
            // val can also be null here
            else if (m_PropertyInfo.type == typeof(StyleUIAnimationClip))
            {
                var field = GetOrCreateObjectField<UIAnimationClip>();
                if (!IsFocused(field))
                    field.SetValueWithoutNotify(val as UIAnimationClip);
            }
            else if (val is Background bgValue)
            {
                // Show USS text rather than the baked VectorImage asset name.
                if (!bgValue.gradient.IsEmpty())
                {
                    Clear();
                    var field = new TextField(m_PropertyName) { isReadOnly = true, value = bgValue.gradient.ToString() };
                    Add(field);
                    Add(m_SpecificityLabel);
                }
                else
                {
                    // The background field can only be assigned the same type of background as it currently have?
                    // TODO: this should probably be changed to accept multiple type as input
                    ObjectField field;
                    if (bgValue.vectorImage != null)
                        field = GetOrCreateObjectField<VectorImage>();
                    else if (bgValue.sprite != null)
                        field = GetOrCreateObjectField<Sprite>();
                    else if (bgValue.renderTexture != null)
                        field = GetOrCreateObjectField<RenderTexture>();
                    else
                        field = GetOrCreateObjectField<Texture2D>();
                    if (!IsFocused(field))
                        field.SetValueWithoutNotify(
                            bgValue.vectorImage != null ? (UnityEngine.Object)bgValue.vectorImage :
                            (bgValue.sprite != null ? (UnityEngine.Object)bgValue.sprite :
                                (bgValue.renderTexture != null ? (UnityEngine.Object)bgValue.renderTexture :
                                    (UnityEngine.Object)bgValue.texture)));
                    Add(m_SpecificityLabel);
                }
            }
            else if (val is Cursor cursorValue)
            {
                // Recreate the cursor fields every time since StyleCursor
                // can be made of different fields (based on the value)
                Clear();

                if (cursorValue.texture != null)
                {
                    var uiTextureField = new ObjectField(m_PropertyName) { value = cursorValue.texture };
                    uiTextureField.RegisterValueChangedCallback(e =>
                    {
                        var currentCursor = (Cursor)StyleDebug.GetComputedStyleValue(m_SelectedElement.computedStyle, m_PropertyInfo.id);
                        currentCursor.texture = e.newValue as Texture2D;
                        SetPropertyValue(new StyleCursor(currentCursor));
                    });
                    Add(uiTextureField);

                    var uiHotspotField = new Vector2Field("hotspot") { value = cursorValue.hotspot };
                    uiHotspotField.RegisterValueChangedCallback(e =>
                    {
                        var currentCursor = (Cursor)StyleDebug.GetComputedStyleValue(m_SelectedElement.computedStyle, m_PropertyInfo.id);
                        currentCursor.hotspot = e.newValue;
                        SetPropertyValue(new StyleCursor(currentCursor));
                    });
                    Add(uiHotspotField);
                }
                else
                {
                    var mouseId = cursorValue.defaultCursorId;
                    var uiField = new EnumField(m_PropertyName, (MouseCursor)mouseId);
                    uiField.RegisterValueChangedCallback(e =>
                    {
                        var cursorId = Convert.ToInt32(e.newValue);
                        var cursor = new Cursor() { defaultCursorId = cursorId };
                        SetPropertyValue(new StyleCursor(cursor));
                    });
                    Add(uiField);
                }
                Add(m_SpecificityLabel);
            }
            else if (val is TextShadow textShadow)
            {
                var colorFieldfield = GetOrCreateFields<ColorField, Color>(m_PropertyName, 0);
                if (!IsFocused(colorFieldfield))
                    colorFieldfield.SetValueWithoutNotify(textShadow.color);

                var vector2Field = GetOrCreateFields<Vector2Field, Vector2>("offset", 1);
                if (!IsFocused(vector2Field))
                    vector2Field.SetValueWithoutNotify(textShadow.offset);

                var floatField = GetOrCreateFields<FloatField, float>("blur", 2);
                if (!IsFocused(floatField))
                    floatField.SetValueWithoutNotify(textShadow.blurRadius);
                floatField.Q<Label>().style.minWidth = 40;
                floatField.style.minWidth = 60;

                Add(m_SpecificityLabel);
            }
            else if (val is TextAutoSize textAutoSize)
            {
                UpdateORCreateField<TextAutoSizeField, TextAutoSize>(textAutoSize);
            }
            else if (val is Rotate)
            {
                UpdateORCreateField<RotateField, Rotate >(val);
            }
            else if (val is Curvature)
            {
                UpdateORCreateField<CurvatureField, Curvature>(val);
            }
            else if (val is BoxShadow)
            {
                UpdateORCreateField<BoxShadowField, BoxShadow>(val);
            }
            else if (val is Scale scale)
            {
                var vector3Field = UpdateORCreateField<Vector3Field, Vector3>(scale.value);
                vector3Field.Query<FloatField>().Children<Label>().ForEach(l => l.style.minWidth = 0);

            }
            else if (val is Translate)
            {
                UpdateORCreateField<TranslateField, Translate>(val);
            }
            else if (val is TransformOrigin transformOrigin)
            {
                UpdateORCreateField<TransformOriginField, TransformOrigin>(val);
            }
            else if (val is Enum)
            {
                var enumValue = (Enum)val;
                var field = GetOrCreateEnumField(enumValue);
                if (!IsFocused(field))
                    field.SetValueWithoutNotify(enumValue);
                Add(m_SpecificityLabel);
            }
            else if (val is BackgroundPosition backgroundPosition)
            {
                var keyword = backgroundPosition.keyword;
                var field = GetOrCreateEnumField(keyword);
                if (!IsFocused(field))
                    field.SetValueWithoutNotify(keyword);

                var propertyName = m_PropertyName.EndsWith("x") ? "x" : "y";
                var fieldX = GetOrCreateFields<StyleLengthField, StyleLength>(propertyName, 1);
                if (!IsFocused(fieldX))
                    fieldX.SetValueWithoutNotify(backgroundPosition.offset);
                fieldX.Query<Label>().ForEach(l => l.style.minWidth = 0);
                fieldX.style.minWidth = 60;

                Add(m_SpecificityLabel);
            }
            else if (val is BackgroundRepeat backgroundRepeat)
            {
                UpdateORCreateField<BackgroundRepeatField, BackgroundRepeat>(val);
            }
            else if (val is BackgroundSize backgroundSize)
            {
                var type = backgroundSize.sizeType;
                var field = GetOrCreateEnumField(type);
                if (!IsFocused(field))
                    field.SetValueWithoutNotify(type);

                var fieldX = GetOrCreateFields<StyleLengthField, StyleLength>("x", 1);
                if (!IsFocused(fieldX))
                    fieldX.SetValueWithoutNotify(backgroundSize.x);

                var fieldY = GetOrCreateFields<StyleLengthField, StyleLength>("y", 2);
                if (!IsFocused(fieldY))
                    fieldY.SetValueWithoutNotify(backgroundSize.y);

                fieldX.Query<Label>().ForEach(l => l.style.minWidth = 0);
                fieldY.Query<Label>().ForEach(l => l.style.minWidth = 0);
                fieldX.style.minWidth = 60;
                fieldY.style.minWidth = 60;

                Add(m_SpecificityLabel);
            }
            else if (val is List<FilterFunction> filter)
            {
                // There are two types of filters: builtin and custom.
                // We display the builtin filters as they are defined in USS (e.g. blur(5px))
                StringBuilder filterString = new StringBuilder();
                for (int i = 0; i < filter.Count; i++)
                {
                    if (i > 0)
                        filterString.Append(" ");
                    var f = filter[i];
                    filterString.Append(f.ToString());
                }

                TextField field = GetOrCreateField<TextField, string>();
                if (!IsFocused(field))
                    field.SetValueWithoutNotify(filterString.ToString());
            }
            else if (val is Ratio ratio)
            {
                StyleRatioField field = GetOrCreateField<StyleRatioField, StyleRatio>();
                if (!IsFocused(field))
                    field.SetValueWithoutNotify(ratio.value);
            }
            else if (val is List<GridTrackSize> gridTracks)
            {
                // CSS Grid: show the track list space-separated, e.g. "1fr 1fr 100px".
                StringBuilder trackString = new StringBuilder();
                for (int i = 0; i < gridTracks.Count; i++)
                {
                    if (i > 0)
                        trackString.Append(" ");
                    trackString.Append(gridTracks[i].ToString());
                }
                TextField field = GetOrCreateField<TextField, string>();
                if (!IsFocused(field))
                    field.SetValueWithoutNotify(trackString.ToString());
            }
            else if (val is MaterialDefinition materialDef)
            {
                var field = GetOrCreateObjectField<Material>();
                if (!IsFocused(field))
                    field.SetValueWithoutNotify(materialDef.material);
            }
            else if (val is GridLine gridLine)
            {
                // CSS Grid line placement: auto, a 1-based line, or "span <n>".
                TextField field = GetOrCreateField<TextField, string>();
                if (!IsFocused(field))
                    field.SetValueWithoutNotify(gridLine.ToString());
            }
            else
            {
                var type = val.GetType();
                Debug.Assert(type.IsArrayOrList(), "Expected List type");

                var listValue = val as System.Collections.IList;
                var valueString = string.Empty;
                if (listValue != null)
                {
                    for (int i = 0; i < listValue.Count; i++)
                    {
                        if (i > 0)
                            valueString += ", ";
                        // A null entry is an unset slot (e.g. an empty animation-name), not a value to dereference.
                        valueString += listValue[i] switch
                        {
                            null => "none",
                            EasingFunction easing => StyleSheetUtility.GetEnumExportString(easing.mode),
                            Enum enumValue => StyleSheetUtility.GetEnumExportString(enumValue),
                            var item => item.ToString()
                        };
                    }
                }
                TextField field = GetOrCreateField<TextField, string>();
                if (!IsFocused(field))
                    field.SetValueWithoutNotify(valueString);
            }

            SetSpecificity(specificity);
        }

        private static bool IsFocused(VisualElement ve)
        {
            return ve.focusController != null && ve.focusController.IsFocused(ve);
        }

        private ObjectField GetOrCreateObjectField<T>()
        {
            var isCreation = childCount == 0;
            var field = GetOrCreateField<ObjectField, UnityEngine.Object>();
            if (isCreation)
                field.objectType = typeof(T);
            return field;
        }

        private EnumField GetOrCreateEnumField(Enum enumValue)
        {
            var isCreation = childCount == 0;
            var field = GetOrCreateFields<EnumField, Enum>(m_PropertyName, 0);
            if (isCreation)
                field.Init(enumValue);
            return field;
        }

        // This method has been temporarily added for TextShadow. It should be removed once we add a TextShadowField.
        // Make sure this is called in the right order (index = 0, index = 1, index = 2...)
        private T GetOrCreateFields<T, U>(string propertyName, int index = 0) where T : BaseField<U>, new()
        {
            Assert.IsFalse(index > (childCount + 1), "It seems GetOrCreateFields is called in the wrong order.");
            T field = null;
            if (childCount == index)
            {
                field = new T();
                field.label = propertyName;
                field.RegisterValueChangedCallback(e =>
                    SetPropertyValue(e.newValue, index));
                Add(field);
            }
            else
            {
                field = (T)ElementAt(index);
            }

            return field;
        }

        private T UpdateORCreateField<T, U>(object value) where T : BaseField<U>, new ()
        {
            var field = GetOrCreateField<T, U>();
            if (!IsFocused(field))
                field.SetValueWithoutNotify((U)value);
            return field;
        }

        private T GetOrCreateField<T, U>() where T : BaseField<U>, new()
        {
            T field = null;
            if (childCount == 0)
            {
                field = new T();
                field.label = m_PropertyName;
                field.RegisterValueChangedCallback(e => SetPropertyValue(e.newValue, 0));
                if (field is TextField)
                    field.RegisterCallback<BlurEvent>(e =>
                    {
                        if (!(e.relatedTarget is VisualElement next && Contains(next)))
                            DiscardInvalidText();
                    }, TrickleDown.TrickleDown);
                Add(field);
                Add(m_SpecificityLabel);
            }
            else
            {
                field = (T)ElementAt(0);
            }

            return field;
        }

        int m_specificity;
        private void SetSpecificity(int specificity)
        {
            m_specificity = specificity;
            var specificityString = "";
            var tooltip = "";
            switch (specificity)
            {
                case StyleDebug.UnitySpecificity:
                    specificityString = SpecificityLabels.UnityStyleSheet;
                    tooltip = "The value is coming from a Unity style sheet or a theme style sheet.";
                    break;
                case StyleDebug.InheritedSpecificity:
                    specificityString = SpecificityLabels.Inherited;
                    tooltip = "The value is inherited since there are no matching selector.";
                    break;
                case StyleDebug.InlineSpecificity:
                    specificityString = SpecificityLabels.Inline;
                    tooltip = "The value has been inlined and will ignore the matching selector.";
                    break;
                case StyleDebug.UndefinedSpecificity:
                    break;
                default:
                    var s = new Specificity(specificity);
                    specificityString = s.ToString();
                    tooltip = s.isUniversal
                        ? "The matching selector is a universal selector."
                        : $"The matching selector contains {s.idScore} id{(s.idScore > 0 ? "s" : "")}, {s.classScore} class{(s.classScore > 0 ? "es" : "")}/pseudo-class{(s.classScore > 0 ? "es" : "")} and {s.typeScore} type{(s.typeScore > 0 ? "s" : "")}.";

                    break;
            }

            m_SpecificityLabel.text = specificityString;
            m_SpecificityLabel.tooltip = tooltip;
        }

        private void SetPropertyValue(object newValue, int childIndex = -1)
        {
            var val = StyleDebug.GetComputedStyleValue(m_SelectedElement.computedStyle, m_PropertyInfo.id);
            var type = m_PropertyInfo.type;

            if (newValue == null)
            {
                if (type == typeof(StyleBackground))
                    val = new StyleBackground();

                if (type == typeof(StyleFont))
                    val = new StyleFont();

                if (type == typeof(StyleFontDefinition))
                    val = new StyleFontDefinition();

                if (type == typeof(StyleMaterialDefinition))
                    val = new StyleMaterialDefinition();

                if (type == typeof(StyleUIAnimationClip))
                    val = new StyleUIAnimationClip();
            }
            else if (type == newValue.GetType())
            {
                // For StyleLengthField
                val = newValue;
            }
            else
            {
                if (type == typeof(StyleBackground))
                {
                    val = new StyleBackground(newValue as Texture2D);
                }
                else if (type == typeof(StyleFontDefinition))
                {
                    val = new StyleFontDefinition(newValue);
                }
                else if (val is TextShadow textShadow)
                {
                    if (newValue is Color newColor)
                        textShadow.color = newColor;
                    if (newValue is Vector2 newOffset)
                        textShadow.offset = newOffset;
                    if (newValue is float newBlur)
                        textShadow.blurRadius = newBlur;

                    val = new StyleTextShadow(textShadow);
                }
                else if (type == typeof(StyleMaterialDefinition))
                {
                    val = new StyleMaterialDefinition(newValue as Material);
                }
                else if (val is TextAutoSize textAutoSize)
                {
                    val = new StyleTextAutoSize((TextAutoSize)newValue);
                }
                else if (type == typeof(StyleEnum<Overflow>) && newValue is OverflowInternal)
                {
                    OverflowInternal newV = (OverflowInternal)newValue;
                    Overflow v = newV == OverflowInternal.Hidden ? Overflow.Hidden : Overflow.Visible;
                    val = new StyleEnum<Overflow>(v);
                }
                else if (val is Scale scale && newValue is Vector3 newScale)
                {
                    val = new StyleScale(new Scale(newScale));
                }
                else if (newValue is Rotate rotate)
                {
                    val = new StyleRotate(rotate);
                }
                else if (newValue is Curvature curvature)
                {
                    val = new StyleCurvature(curvature);
                }
                else if (newValue is BoxShadow boxShadow)
                {
                    val = new StyleBoxShadow(boxShadow);
                }
                else if (val is BackgroundPosition backgroundPosition)
                {
                    if (childIndex == 0)
                    {
                        backgroundPosition.keyword = (BackgroundPositionKeyword)newValue;
                    }
                    else if (childIndex == 1)
                    {
                        if (newValue is StyleLength l)
                        {
                            backgroundPosition.offset = l.value;
                        }
                    }

                    val = new StyleBackgroundPosition(backgroundPosition);
                }
                else if (val is BackgroundRepeat backgroundRepeat)
                {
                    val = new StyleBackgroundRepeat((BackgroundRepeat)newValue);
                }
                else if (val is BackgroundSize backgroundSize)
                {
                    if (childIndex == 0)
                    {
                        backgroundSize.sizeType = (BackgroundSizeType)newValue;
                    }
                    else if (childIndex == 1)
                    {
                        if (newValue is StyleLength l)
                        {
                            backgroundSize.x = l.value;
                        }
                    }
                    else if (childIndex == 2)
                    {
                        if (newValue is StyleLength l)
                        {
                            backgroundSize.y = l.value;
                        }
                    }

                    val = new StyleBackgroundSize(backgroundSize);
                }
                else if (newValue is string gridLineText && type == typeof(StyleGridLine))
                {
                    if (!GridLine.TryParse(gridLineText, out var gridLine))
                    {
                        AddToClassList(invalidUssClassName);
                        return;
                    }

                    val = new StyleGridLine(gridLine);
                }
                else if (newValue is string ussValue && type.IsGenericType && type.GetGenericTypeDefinition() == typeof(StyleList<>))
                {
                    if (!TryParseListValue(ussValue, out var parsedList))
                    {
                        AddToClassList(invalidUssClassName);
                        return;
                    }

                    val = Activator.CreateInstance(type, parsedList);
                }
                else
                {
                    var underlyingType = type.GetProperty("value").PropertyType;
                    var ctor = type.GetConstructor(new[] { underlyingType });
                    try
                    {
                        val = ctor.Invoke(new[] { newValue });
                    }
                    catch (Exception)
                    {
                        Debug.LogError($"Invalid value for property '{m_PropertyName}'");
                        return;
                    }
                }
            }

            RemoveFromClassList(invalidUssClassName);
            StyleDebug.SetInlineStyleValue(m_SelectedElement.style, m_PropertyInfo.id, val);
            SetSpecificity(StyleDebug.InlineSpecificity);
        }

        private void DiscardInvalidText()
        {
            if (!ClassListContains(invalidUssClassName))
                return;

            RemoveFromClassList(invalidUssClassName);
            schedule.Execute(() => RefreshPropertyValue(StyleDebug.GetComputedStyleValue(m_SelectedElement.computedStyle, m_PropertyInfo.id), m_specificity));
        }

        // List values are typed as USS text, so resolve them through the USS importer like a style sheet would.
        private bool TryParseListValue(string ussValue, out object list)
        {
            list = null;
            if (!StyleSheetUtility.ValidateProperty(m_PropertyName, ussValue).success)
                return false;

            var sheet = ScriptableObject.CreateInstance<StyleSheet>();
            sheet.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                var importer = new StyleSheetImporterImpl();
                importer.Import(sheet, $"* {{ {m_PropertyName}: {ussValue}; }}");
                if (importer.importErrors.hasErrors || importer.importErrors.hasWarning || sheet.rules.Length != 1)
                    return false;

                var rule = sheet.rules[0];
                if (!CanResolveVariables(sheet, rule))
                    return false;

                var element = new VisualElement();
                element.SetInlineRule(sheet, rule, m_SelectedElement.variableContext);
                list = StyleDebug.GetComputedStyleValue(element.computedStyle, m_PropertyInfo.id);
                return list != null;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(sheet);
            }
        }

        // The style reader silently falls back to unset when var() resolution fails, so check it up front.
        private bool CanResolveVariables(StyleSheet sheet, StyleRule rule)
        {
            var resolver = new StyleVariableResolver { variableContext = m_SelectedElement.variableContext };
            foreach (var property in rule.properties)
            {
                if (!property.requireVariableResolve)
                {
                    foreach (var handle in property.values)
                    {
                        if (handle.valueType == StyleValueType.Variable)
                            return false;
                    }
                    continue;
                }

                resolver.Init(property, sheet, property.values);
                for (int i = 0; i < property.values.Length; ++i)
                {
                    var handle = property.values[i];
                    if (!handle.IsVarFunction())
                        resolver.AddValue(handle);
                    else if (!resolver.ResolveVarFunction(ref i))
                        return false;
                }

                if (!resolver.ValidateResolvedValues())
                    return false;
            }

            return true;
        }

        sealed class AutoIntegerField : IntegerField
        {
            protected override string ValueToString(int v) =>
                v == int.MinValue ? "auto" : v.ToString(formatString, System.Globalization.CultureInfo.InvariantCulture.NumberFormat);

            protected override int StringToValue(string str) =>
                str.Trim() == "auto" ? int.MinValue : base.StringToValue(str);

            public override void ApplyInputDeviceDelta(Vector3 delta, DeltaSpeed speed, int startValue)
            {
                if (value == int.MinValue)
                {
                    SetValueWithoutNotify(0);
                    base.ApplyInputDeviceDelta(delta, speed, 0);
                    return;
                }
                base.ApplyInputDeviceDelta(delta, speed, startValue);
            }
        }
    }
}
