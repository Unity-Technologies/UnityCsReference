// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Unity.Localization.Editor;

abstract class LocalizedReferenceElement : VisualElement
{
    const string k_Uxml = "LocalizationRuntime/UXML/LocalizedReferenceDrawer.uxml";
    const string k_RefButtonUxml = "LocalizationRuntime/UXML/LocalizedReferenceButton.uxml";
    const string k_DetailUxml = "LocalizationRuntime/UXML/LocalizedReferenceDetail.uxml";
    internal const string StyleSheet = "LocalizationRuntime/StyleSheets/LocalizedReferenceDrawer.uss";

    [NoAutoStaticsCleanup] // loaded asset; outlives a code reload
    static VisualTreeAsset s_Skeleton;
    [NoAutoStaticsCleanup] // loaded asset; outlives a code reload
    static VisualTreeAsset s_RefButton;
    [NoAutoStaticsCleanup] // loaded asset; outlives a code reload
    static VisualTreeAsset s_Detail;

    readonly SerializedProperty m_Property;
    readonly SerializedObject m_Object;
    readonly int m_Depth;

    readonly SerializedProperty m_TableRefProp;
    readonly SerializedProperty m_TableEntryRefProp;
    readonly SerializedProperty m_EnableFallback;

    Foldout m_Foldout;
    Button m_RefButton;
    Label m_RefNone;
    Label m_RefCollection;
    Label m_RefSeparator;
    Label m_RefKey;
    VisualElement m_WarningSlot;
    VisualElement m_CreateRow;
    VisualElement m_TogglesRow;
    VisualElement m_EntryNameRow;
    TextField m_EntryNameField;
    VisualElement m_EntryNameWarning;
    VisualElement m_ValuesSection;
    Label m_ValuesCount;
    VisualElement m_ValuesHeaderTrailing;
    ListView m_Rail;
    VisualElement m_DetailContainer;
    VisualElement m_ExtrasSlot;

    ResourceTableCollection m_Collection;
    SharedTableData.SharedTableEntry m_SharedEntry;
    TableReference m_ShownTable;
    TableEntryReference m_ShownEntry;
    string m_SelectedLocaleCode;
    bool m_RebuildPending;

    protected ResourceTableCollection Collection => m_Collection;
    protected SharedTableData.SharedTableEntry SharedEntry => m_SharedEntry;
    protected SerializedObject Serialized => m_Object;
    protected SerializedProperty Property => m_Property;
    protected int Depth => m_Depth;

    /// <summary>Label shown in the reference button when nothing is referenced.</summary>
    protected abstract string NoneLabel { get; }

    // The same values live under different names on a serialized LocalizedString and on the UxmlSerializedData the
    // binding generates, so the layout is a parameter rather than an assumption.
    internal readonly struct Layout
    {
        public readonly string Table;
        public readonly string Entry;
        public readonly string Fallback;
        public readonly string Variables;
        public readonly string VariableValue;
        // The UXML shape stores a UxmlSerializedData wherever the serialized shape stores the value itself.
        public readonly bool IsUxmlData;

        public Layout(string table, string entry, string fallback, string variables, string variableValue, bool isUxmlData)
        {
            Table = table;
            Entry = entry;
            Fallback = fallback;
            Variables = variables;
            VariableValue = variableValue;
            IsUxmlData = isUxmlData;
        }

        public static Layout Reference => new("m_TableReference", "m_TableEntryReference", "m_EnableFallback", "m_LocalVariables.m_Variables", "m_Value", false);
        public static Layout UxmlData => new("Table", "Entry", "Fallback", "Variables", "Value", true);

        // For a host that owns the fallback and local variables itself, such as an upgraded package reference.
        public static Layout WithoutFallbackAndVariables(string table, string entry) => new(table, entry, null, null, null, false);
    }

    private protected Layout Paths { get; }

    protected LocalizedReferenceElement(SerializedProperty property, string label, int depth)
        : this(property, label, depth, Layout.Reference)
    {
    }

    internal LocalizedReferenceElement(SerializedProperty property, string label, int depth, Layout paths)
    {
        m_Property = property.Copy();
        m_Object = property.serializedObject;
        m_Depth = depth;
        Paths = paths;

        m_TableRefProp = property.FindPropertyRelative(paths.Table);
        m_TableEntryRefProp = property.FindPropertyRelative(paths.Entry);
        m_EnableFallback = paths.Fallback != null ? property.FindPropertyRelative(paths.Fallback) : null;

        LoadSkeleton();
        LocStyles.Apply(this, StyleSheet);
        InjectReferenceButton(label);
        WireEntryName();
        BuildToggles();
        this.TrackPropertyValue(m_TableRefProp, _ => OnReferenceChanged());
        this.TrackPropertyValue(m_TableEntryRefProp, _ => OnReferenceChanged());

        // Custom-built content is not auto-bound, so rebuild it when the underlying data changes elsewhere.
        RegisterCallback<AttachToPanelEvent>(_ =>
        {
            Undo.undoRedoPerformed += OnUndoRedo;
            LocalizationEditorSettings.CollectionsChanged += RebuildOrDefer;
        });
        RegisterCallback<DetachFromPanelEvent>(_ =>
        {
            Undo.undoRedoPerformed -= OnUndoRedo;
            LocalizationEditorSettings.CollectionsChanged -= RebuildOrDefer;
        });
        // Deferred so focus has settled on its new target; moving between two fields in here is not a flush point.
        RegisterCallback<FocusOutEvent>(_ => { if (m_RebuildPending) schedule.Execute(RebuildOrDefer); });
        // Subclasses call RebuildBody() at the end of their constructor, once their own state is set.
    }

    bool SerializedDataAlive => m_Property.isValid && m_Object.targetObject != null;

    void OnReferenceChanged()
    {
        if (SerializedDataAlive && (!TableRef().Equals(m_ShownTable) || !EntryRef().Equals(m_ShownEntry)))
            RebuildBody();
    }

    void OnUndoRedo()
    {
        if (SerializedDataAlive)
            RebuildBody();
    }

    void RebuildOrDefer()
    {
        if (!SerializedDataAlive)
            return;
        // An asset import raises this too, so a rebuild here would drop whatever the user is part way through typing.
        if (TypingInside)
            m_RebuildPending = true;
        else
            RebuildBody();
    }

    // Text inputs delegate focus, so the holder may be the field, its input container or the text element itself.
    bool TypingInside
    {
        get
        {
            if (focusController?.focusedElement is not VisualElement focused || !Contains(focused))
                return false;
            if (focused is TextElement text)
                return text is ITextEdition { isReadOnly: false };
            return focused.Query<TextElement>().Where(static t => t is ITextEdition { isReadOnly: false }).First() != null;
        }
    }

    void LoadSkeleton()
    {
        s_Skeleton ??= EditorGUIUtility.LoadRequired(k_Uxml) as VisualTreeAsset;
        s_Skeleton?.CloneTree(this);

        m_Foldout = this.Q<Foldout>("root-foldout");
        m_WarningSlot = this.Q("warning-slot");
        m_CreateRow = this.Q("create-row");
        m_TogglesRow = this.Q("toggles-row");
        m_EntryNameRow = this.Q("entry-name-row");
        m_EntryNameField = this.Q<TextField>("entry-name-field");
        m_EntryNameWarning = this.Q("entry-name-warning");
        m_ValuesSection = this.Q("values-section");
        m_ValuesCount = this.Q<Label>("values-count");
        m_ValuesHeaderTrailing = this.Q("values-header-trailing");
        m_Rail = this.Q<ListView>("values-rail");
        m_DetailContainer = this.Q("values-detail");
        m_ExtrasSlot = this.Q("extras-slot");

        // Static text lives in UXML but must translate with the editor language, so set it through L10n.Tr here.
        m_EntryNameField.label = LocLabels.EntryName;
        this.Q<Label>("values-label").text = LocLabels.Values;
        m_EntryNameWarning.tooltip = L10n.Tr("Name is empty or already used; the key was not renamed.", null);

        ConfigureRail();
    }

    void ConfigureRail()
    {
        m_Rail.selectionType = SelectionType.Single;
        m_Rail.fixedItemHeight = 24;
        m_Rail.bindItem = (element, index) =>
        {
            var source = m_Rail.itemsSource;
            if (source == null || index < 0 || index >= source.Count || m_Collection == null || m_SharedEntry == null)
                return;
            var locale = source[index] as Locale;
            if (locale == null)
                return;
            var localeLabel = element.Q<Label>("rail-locale");
            localeLabel.text = string.IsNullOrEmpty(locale.LocaleName) ? locale.Code : locale.LocaleName;
            localeLabel.tooltip = LocaleTitle(locale);
            var preview = element.Q<Label>("rail-preview");
            var notable = element.Q<Label>("rail-notable");
            var table = m_Collection.GetTable(locale.Identifier);
            var hasTable = table != null;
            var value = hasTable ? LocalePreview(locale, table) : null;
            var empty = string.IsNullOrEmpty(value);
            preview.text = !hasTable ? L10n.Tr("No value", null) : (empty ? L10n.Tr("(empty)", null) : value);
            preview.EnableInClassList(LocClasses.LsPreviewEmpty, empty);
            notable.text = L10n.Tr("⚠ No table", null);
            notable.style.display = hasTable ? DisplayStyle.None : DisplayStyle.Flex;
        };
        m_Rail.selectionChanged += _ =>
        {
            if (m_Rail.selectedItem is Locale locale)
            {
                m_SelectedLocaleCode = locale.Code;
                RefreshDetail();
            }
        };
    }

    void InjectReferenceButton(string label)
    {
        s_RefButton ??= EditorGUIUtility.LoadRequired(k_RefButtonUxml) as VisualTreeAsset;
        if (s_RefButton == null)
        {
            if (m_Foldout != null)
            {
                m_Foldout.text = label;
                var headerText = m_Foldout.Q<Label>(className: Foldout.textUssClassName);
                if (headerText != null)
                    headerText.tooltip = m_Property.tooltip;
            }
            return;
        }
        m_RefButton = s_RefButton.Instantiate().Q<Button>("ref-button");
        m_RefButton.RemoveFromHierarchy();
        m_RefButton.clicked += OpenReferencePicker;
        m_RefNone = m_RefButton.Q<Label>("ref-none");
        m_RefCollection = m_RefButton.Q<Label>("ref-collection");
        m_RefSeparator = m_RefButton.Q<Label>("ref-separator");
        m_RefKey = m_RefButton.Q<Label>("ref-key");
        // The button lives in the foldout header, so keep its pointer events from toggling the foldout.
        m_RefButton.RegisterCallback<PointerDownEvent>(evt => evt.StopPropagation());

        var header = m_Foldout?.Q<Toggle>();
        if (header != null)
        {
            var headerField = new HeaderField(label, m_RefButton);
            headerField.AddToClassList(BaseField<string>.alignedFieldUssClassName);
            headerField.AddToClassList(LocClasses.LsHeaderField);
            // The reference button carries its own tooltip, so put the field's on the header label only.
            headerField.labelElement.tooltip = m_Property.tooltip;
            header.Add(headerField);
        }
        else
            Insert(0, m_RefButton);
    }

    sealed class HeaderField : BaseField<string>
    {
        public HeaderField(string label, VisualElement input) : base(label, input) { }
    }

    void WireEntryName()
    {
        m_EntryNameField.RegisterValueChangedCallback(evt =>
            m_EntryNameWarning.style.display = IsInvalidRename(evt.newValue) ? DisplayStyle.Flex : DisplayStyle.None);
        m_EntryNameField.RegisterCallback<KeyDownEvent>(evt =>
        {
            if (evt.keyCode is KeyCode.Return or KeyCode.KeypadEnter)
                m_EntryNameField.Blur();
        });
        m_EntryNameField.RegisterCallback<FocusOutEvent>(_ => CommitRename());
    }

    internal void RebuildBody()
    {
        m_RebuildPending = false;
        if (!SerializedDataAlive)
            return;
        m_Object.Update();
        if (!SerializedDataAlive)
            return;
        var reference = TableRef();
        m_ShownTable = reference;
        m_ShownEntry = EntryRef();
        m_Collection = ResolveCollection(reference);
        m_SharedEntry = ResolveSharedEntry(m_Collection);
        UpdateRefButton();

        m_WarningSlot.Clear();
        if (HasReference(reference) && (m_Collection == null || m_SharedEntry == null))
        {
            var message = m_Collection == null
                ? string.Format(L10n.Tr("Could not find Table Collection: {0}", null), ReferenceCollectionLabel(reference))
                : L10n.Tr("Could not find the referenced entry in this collection.", null);
            m_WarningSlot.Add(new HelpBox(message, HelpBoxMessageType.Warning));
        }

        BuildCreateRow();

        var resolved = m_Collection != null && m_SharedEntry != null;
        m_EntryNameRow.style.display = resolved ? DisplayStyle.Flex : DisplayStyle.None;
        m_ValuesSection.style.display = resolved ? DisplayStyle.Flex : DisplayStyle.None;
        m_ExtrasSlot.style.display = resolved ? DisplayStyle.Flex : DisplayStyle.None;
        if (!resolved)
        {
            m_Rail.itemsSource = null;
            m_ExtrasSlot.Clear();
            return;
        }

        m_EntryNameField.SetValueWithoutNotify(m_SharedEntry.Key);
        m_EntryNameWarning.style.display = DisplayStyle.None;
        BuildValues();

        m_ExtrasSlot.Clear();
        BuildExtras(m_ExtrasSlot);
    }

    void UpdateRefButton()
    {
        if (m_RefButton == null)
            return;
        var keyName = m_SharedEntry != null ? m_SharedEntry.Key : EntryRef().Key;
        var unset = m_Collection == null || string.IsNullOrEmpty(keyName);

        m_RefNone.text = NoneLabel;
        m_RefNone.style.display = unset ? DisplayStyle.Flex : DisplayStyle.None;
        var reference = unset ? DisplayStyle.None : DisplayStyle.Flex;
        m_RefCollection.style.display = reference;
        m_RefSeparator.style.display = reference;
        m_RefKey.style.display = reference;

        if (unset)
        {
            m_RefButton.tooltip = string.Empty;
            return;
        }
        m_RefCollection.text = m_Collection.TableCollectionName;
        m_RefKey.text = keyName;
        m_RefButton.tooltip = $"{m_Collection.TableCollectionName} / {keyName}";
    }

    void OpenReferencePicker()
        => Search.LocalizedReferencePicker.Show(NoneLabel, FilterEntryInterface, FilterAssetType, (collection, keyId) =>
        {
            if (!SerializedDataAlive)
                return;
            SetReference(collection, keyId);
            RebuildBody();
        });

    // Applied by the search provider rather than as query text, so the user cannot widen past what the field accepts.
    Type FilterEntryInterface
        => typeof(IStringEntry).IsAssignableFrom(EntryType) ? typeof(IStringEntry)
            : typeof(IAssetEntry).IsAssignableFrom(EntryType) ? typeof(IAssetEntry)
            : typeof(IResourceEntry);

    protected virtual Type FilterAssetType => null;

    // The three reference accessors are the seam for a host whose serialized shape is not the module's own.
    internal virtual void SetReference(ResourceTableCollection collection, long keyId)
    {
        m_Object.Update();
        if (!SerializedDataAlive)
            return;
        m_TableRefProp.boxedValue = collection != null ? AssetProviderEditors.CreateReference(collection) : default(TableReference);
        m_TableEntryRefProp.boxedValue = collection != null ? (TableEntryReference)keyId : default(TableEntryReference);
        m_Object.ApplyModifiedProperties();
    }

    internal virtual TableReference TableRef() => (TableReference)m_TableRefProp.boxedValue;

    internal virtual TableEntryReference EntryRef() => (TableEntryReference)m_TableEntryRefProp.boxedValue;

    ResourceTableCollection ResolveCollection(TableReference reference)
    {
        var guid = reference.TableCollectionNameGuid;
        var name = reference.TableCollectionName;
        if (guid.Empty() && string.IsNullOrEmpty(name))
            return null;
        foreach (var collection in AssetProviderEditors.GetKnownCollections())
        {
            if (collection == null || collection.SharedData == null)
                continue;
            if (!guid.Empty() && collection.SharedData.TableCollectionNameGuid == guid)
                return collection;
            if (!string.IsNullOrEmpty(name) && collection.TableCollectionName == name)
                return collection;
        }
        return null;
    }

    SharedTableData.SharedTableEntry ResolveSharedEntry(ResourceTableCollection collection)
    {
        var shared = collection != null ? collection.SharedData : null;
        if (shared == null)
            return null;
        var entry = EntryRef();
        if (entry.KeyId != 0)
            return shared.GetEntry(entry.KeyId);
        return !string.IsNullOrEmpty(entry.Key) ? shared.GetEntry(entry.Key) : null;
    }

    bool HasReference(TableReference reference)
        => !reference.IsEmpty || !EntryRef().IsEmpty;

    static string ReferenceCollectionLabel(TableReference reference)
        => !string.IsNullOrEmpty(reference.TableCollectionName) ? reference.TableCollectionName : reference.TableCollectionNameGuid.ToString();

    void BuildCreateRow()
    {
        m_CreateRow.Clear();

        var newEntry = new Button(OpenNewEntry) { name = "new-entry", text = L10n.Tr("New entry…", null) };
        newEntry.tooltip = L10n.Tr("Create a new key in a table collection and point this reference at it.", null);
        m_CreateRow.Add(newEntry);

        if (m_Collection != null)
        {
            var edit = new Button(() => ResourceTablesWindow.ShowWindow(m_Collection)) { text = LocLabels.Edit };
            edit.tooltip = L10n.Tr("Open the referenced collection in the Resource Tables window.", null);
            edit.AddToClassList(LocClasses.LsCreateRowTrailing);
            m_CreateRow.Add(edit);
        }
        else
        {
            var create = new Button(() => ResourceTablesWindow.ShowWindow(null)) { text = LocLabels.CreateTableCollection };
            create.AddToClassList(LocClasses.LsCreateRowTrailing);
            m_CreateRow.Add(create);
        }
    }

    void OpenNewEntry()
    {
        NewEntryPopup.Show(m_RefButton.worldBound, this, m_Collection, (collection, name) =>
        {
            if (!SerializedDataAlive)
                return;
            var id = LocalizationTableAuthoring.CreateEntry(collection, name, EntryType);
            if (id != 0)
                SetReference(collection, id);
            RebuildBody();
        });
    }

    /// <summary>The entry kind this drawer creates for a new key (for example <c>StringEntry</c> or <c>AssetEntry</c>).</summary>
    protected abstract Type EntryType { get; }

    void BuildToggles()
    {
        m_TogglesRow.Clear();
        if (m_EnableFallback == null)
            return;

        var fallback = new Toggle(LocLabels.EnableFallback) { tooltip = L10n.Tr("When the selected locale has no value, resolve through its fallback chain.", null) };
        fallback.AddToClassList(BaseField<bool>.alignedFieldUssClassName);
        fallback.AddToClassList(LocClasses.LsGrow);
        fallback.BindProperty(m_EnableFallback);
        m_TogglesRow.Add(fallback);
    }

    bool IsInvalidRename(string value)
    {
        if (m_SharedEntry == null || m_Collection == null)
            return false;
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
            return true;
        if (trimmed == m_SharedEntry.Key)
            return false;
        return m_Collection.SharedData.GetEntry(trimmed) != null;
    }

    void CommitRename()
    {
        if (m_SharedEntry == null || m_Collection == null)
            return;
        var trimmed = m_EntryNameField.value?.Trim();
        if (IsInvalidRename(m_EntryNameField.value) || trimmed == m_SharedEntry.Key)
        {
            m_EntryNameField.SetValueWithoutNotify(m_SharedEntry.Key);
            return;
        }
        var shared = m_Collection.SharedData;
        Undo.RegisterCompleteObjectUndo(shared, "Rename Entry");
        if (shared.RenameKey(m_SharedEntry.Id, trimmed))
        {
            EditorUtility.SetDirty(shared);
            LocalizationEditorSettings.RaiseCollectionsChanged();
        }
        RebuildBody();
    }

    void BuildValues()
    {
        var locales = ProjectLocales();
        var source = new List<Locale>(locales.Count);
        for (var i = 0; i < locales.Count; i++)
        {
            if (locales[i] != null)
                source.Add(locales[i]);
        }
        m_ValuesCount.text = $"({source.Count})";

        m_ValuesHeaderTrailing.Clear();
        BuildValuesHeaderTrailing(m_ValuesHeaderTrailing);

        m_DetailContainer.Clear();

        if (locales.Count == 0)
        {
            m_Rail.style.display = DisplayStyle.None;
            m_Rail.itemsSource = null;
            m_DetailContainer.Add(new HelpBox(L10n.Tr("No locales in the project. Add locales in Project Settings > Localization.", null), HelpBoxMessageType.Info));
            return;
        }

        if (source.Count == 0)
        {
            m_Rail.style.display = DisplayStyle.None;
            m_Rail.itemsSource = null;
            m_DetailContainer.Add(new HelpBox(L10n.Tr("No locales in the project resolve. Repair them in Project Settings > Localization.", null), HelpBoxMessageType.Warning));
            return;
        }

        if (string.IsNullOrEmpty(m_SelectedLocaleCode) || FindLocale(m_SelectedLocaleCode) == null)
            m_SelectedLocaleCode = DefaultLocaleCode(source);

        m_Rail.style.display = DisplayStyle.Flex;
        m_Rail.style.height = Mathf.Min(source.Count, 6) * m_Rail.fixedItemHeight;
        m_Rail.itemsSource = source;
        m_Rail.RefreshItems();
        m_Rail.SetSelectionWithoutNotify(new[] { source.FindIndex(l => l != null && l.Code == m_SelectedLocaleCode) });

        RefreshDetail();
    }

    protected void RefreshDetail()
    {
        if (m_DetailContainer == null)
            return;
        m_DetailContainer.Clear();

        if (string.IsNullOrEmpty(m_SelectedLocaleCode))
            return;
        var locale = FindLocale(m_SelectedLocaleCode);
        if (locale == null)
            return;

        s_Detail ??= EditorGUIUtility.LoadRequired(k_DetailUxml) as VisualTreeAsset;
        if (s_Detail == null)
            return;
        s_Detail.CloneTree(m_DetailContainer);
        var detail = m_DetailContainer.Q("detail");
        detail.Q<Label>("detail-title").text = LocaleTitle(locale);
        WireMetadataButton(detail.Q<Button>("detail-metadata"));

        var table = m_Collection.GetTable(locale.Identifier);
        if (table == null)
        {
            detail.Add(new HelpBox(string.Format(L10n.Tr("No {0} table exists in this collection yet.", null), locale.Code), HelpBoxMessageType.Warning));
            var createTable = new Button(() => { LocalizationTableAuthoring.EnsureLocaleTable(m_Collection, locale); RebuildBody(); }) { text = LocLabels.CreateTable };
            createTable.AddToClassList(LocClasses.LsDetailCreateTable);
            detail.Add(createTable);
            return;
        }

        if (m_Collection.SharedData.IsVariant(m_SharedEntry.Id))
        {
            detail.Add(new HelpBox(L10n.Tr("This entry uses variants. Edit its per-variant values in the Resource Tables window.", null), HelpBoxMessageType.Info));
            var open = new Button(() => ResourceTablesWindow.ShowWindow(m_Collection)) { text = LocLabels.OpenResourceTables };
            open.AddToClassList(LocClasses.LsDetailCreateTable);
            detail.Add(open);
            return;
        }

        BuildLocaleDetail(detail, locale, table);
    }

    protected void UpdateRailPreview(string localeCode)
    {
        var source = m_Rail?.itemsSource;
        if (source == null)
            return;
        for (var i = 0; i < source.Count; i++)
        {
            if (source[i] is Locale locale && locale.Code == localeCode)
            {
                m_Rail.RefreshItem(i);
                return;
            }
        }
    }

    void WireMetadataButton(Button button)
    {
        var hasData = m_SharedEntry.Metadata != null && m_SharedEntry.Metadata.HasData;
        LocIcons.Apply(button, hasData ? LocIcons.MetadataOn : LocIcons.Metadata);
        button.tooltip = L10n.Tr("Metadata", null);
        if (hasData)
            button.AddToClassList(LocClasses.LocIconBtnActive);
        button.clicked += () =>
        {
            var shared = m_Collection.SharedData;
            var index = SharedEntryIndex(shared, m_SharedEntry.Id);
            if (index < 0)
                return;
            string path;
            using (var so = new SerializedObject(shared))
                path = so.FindProperty("m_Entries").GetArrayElementAtIndex(index).FindPropertyRelative("m_Metadata").propertyPath;
            MetadataPopup.Show(button.worldBound, this, $"{L10n.Tr("Metadata", null)}: {m_SharedEntry.Key}", shared, path, MetadataType.SharedTableEntry,
                () => EditorUtility.SetDirty(shared));
        };
    }

    static int SharedEntryIndex(SharedTableData shared, long id)
    {
        for (var i = 0; i < shared.Entries.Count; i++)
        {
            if (shared.Entries[i] != null && shared.Entries[i].Id == id)
                return i;
        }
        return -1;
    }

    /// <summary>One-line preview for the rail row (empty for "(empty)").</summary>
    protected abstract string LocalePreview(Locale locale, ResourceTable table);

    /// <summary>Builds the editor for the selected locale (below the locale title and metadata row).</summary>
    protected abstract void BuildLocaleDetail(VisualElement detail, Locale locale, ResourceTable table);

    /// <summary>Fills the trailing slot in the Values header (the string drawer's Smart toggle).</summary>
    protected virtual void BuildValuesHeaderTrailing(VisualElement slot) { }

    /// <summary>Fills the extras slot below the values (the string drawer's Local Variables).</summary>
    protected virtual void BuildExtras(VisualElement slot) { }

    protected static VisualElement Row() => new VisualElement().WithClass(LocClasses.LsRow);

    /// <summary>Shows a single-select dropdown below <paramref name="anchor"/>; the item equal to <paramref name="current"/> is checked.</summary>
    protected static void ShowMenu<T>(Button anchor, IEnumerable<(T value, string label)> items, T current, Action<T> onPick)
    {
        var menu = new GenericDropdownMenu();
        foreach (var (value, label) in items)
        {
            var captured = value;
            menu.AddItem(L10n.Tr(label, null), EqualityComparer<T>.Default.Equals(captured, current), () => onPick(captured));
        }
        menu.DropDown(anchor.worldBound, anchor, DropdownMenuSizeMode.Auto);
    }

    protected IReadOnlyList<Locale> ProjectLocales()
    {
        var settings = LocalizationEditorSettings.ActiveSettings;
        if (settings == null)
            return Array.Empty<Locale>();
        // A pseudo locale transforms another locale's values, so it holds no values of its own to edit.
        var locales = new List<Locale>(settings.AvailableLocales.Count);
        foreach (var locale in settings.AvailableLocales)
        {
            if (locale != null && locale is not IPostProcessValueLocale)
                locales.Add(locale);
        }
        return locales;
    }

    string DefaultLocaleCode(List<Locale> source)
    {
        var settings = LocalizationEditorSettings.ActiveSettings;
        var project = settings != null ? settings.ProjectLocale : null;
        if (project != null)
        {
            foreach (var locale in source)
            {
                if (locale.Code == project.Code)
                    return locale.Code;
            }
        }
        return source[0].Code;
    }

    protected Locale FindLocale(string code)
    {
        foreach (var locale in ProjectLocales())
        {
            if (locale != null && locale.Code == code)
                return locale;
        }
        return null;
    }

    protected static string LocaleTitle(Locale locale)
        => string.IsNullOrEmpty(locale.LocaleName) ? locale.Code : $"{locale.LocaleName} ({locale.Code})";

    protected static string FirstLine(string value)
    {
        if (string.IsNullOrEmpty(value))
            return value;
        var newline = value.IndexOf('\n');
        return newline >= 0 ? value.Substring(0, newline) : value;
    }
}

static class LocalizedDrawerExtensions
{
    public static T WithClass<T>(this T element, UniqueStyleString className) where T : VisualElement
    {
        element.AddToClassList(className);
        return element;
    }
}
