// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Formatters.Binary;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEditor.Macros.Utilities;
using Unity.Scripting.LifecycleManagement;

namespace UnityEditor.Search
{
    [Flags]
    public enum SearchColumnFlags
    {
        None = 0,
        Hidden = 1 << 0,
        Sorted = 1 << 1,
        Volatile = 1 << 2,
        IgnoreSettings = 1 << 3,

        SortedDescending = 1 << 10,

        TextAlignmentLeft = 1 << 15,
        TextAlignmentCenter = 1 << 16,
        TextAlignmentRight = 1 << 17,

        CanHide = 1 << 20,
        CanSort = 1 << 21,

        Default = CanHide | CanSort | TextAlignmentLeft,
        TextAligmentMask = TextAlignmentLeft | TextAlignmentCenter | TextAlignmentRight
    }

    static class SearchColumnFlagsExtensions
    {
        public static bool HasAny(this SearchColumnFlags flags, SearchColumnFlags f) => (flags & f) != 0;
        public static bool HasAll(this SearchColumnFlags flags, SearchColumnFlags all) => (flags & all) == all;
    }

    static class SearchColumnSettings
    {
        public static void Load(in SearchColumn column)
        {
            column.width = EditorPrefs.GetFloat(GetKey(column, nameof(column.width)), column.width);
            column.options = (SearchColumnFlags)EditorPrefs.GetInt(GetKey(column, nameof(column.options)), (int)column.options);
            column.provider = EditorPrefs.GetString(GetKey(column, nameof(column.provider)), column.provider);
        }

        public static void Save(in SearchColumn column)
        {
            EditorPrefs.SetFloat(GetKey(column, nameof(column.width)), column.width);
            EditorPrefs.SetInt(GetKey(column, nameof(column.options)), (int)column.options);
            EditorPrefs.SetString(GetKey(column, nameof(column.provider)), column.provider);
        }

        public static void Clear(IEnumerable<string> selectors)
        {
            foreach (var s in selectors)
                EditorPrefs.DeleteKey(GetKey(s, "provider"));
        }

        static string GetKey(in string selector, string type) => $"Search.Column.{type}.{selector}";
        static string GetKey(in SearchColumn column, string type) => GetKey(string.IsNullOrEmpty(column.path) ? column.selector : column.path, type);
    }

    [Serializable]
    class SearchFunctor<T> : ISerializationCallbackReceiver where T : Delegate
    {
        public string stream;
        public T handler { get; set; }

        public SearchFunctor()
        {
            stream = null;
            handler = null;
        }

        public SearchFunctor(T handler)
        {
            this.handler = handler;
        }

        public void OnAfterDeserialize()
        {
            if (string.IsNullOrEmpty(stream))
                return;

            using (var ms = new MemoryStream(Convert.FromBase64String(stream)))
            {
                var serializer = new DataContractSerializer(typeof(SerializableMethodInfo));
                try
                {
                    var data = (SerializableMethodInfo)serializer.ReadObject(ms)!;
                    var methodInfo = data.GetMethodInfo();
                    handler = (T)Delegate.CreateDelegate(typeof(T), methodInfo);
                }
                catch
                {
                    stream = null;
                    handler = null;
                }
            }
        }

        public void OnBeforeSerialize()
        {
            stream = null;
            if (handler == null)
                return;

            var methodInfo = handler.GetMethodInfo();
            if (!methodInfo.IsStatic)
            {
                //Debug.LogWarning($"Cannot serialize search column non static handler {methodInfo}");
                return;
            }

            using (var ms = new MemoryStream())
            {
                var serializable = SerializableMethodInfo.FromMethodInfo(methodInfo);
                var serializer = new DataContractSerializer(typeof(SerializableMethodInfo));
                serializer.WriteObject(ms, serializable);
                stream = Convert.ToBase64String(ms.ToArray());
            }
        }
    }

    [Serializable]
    public class SearchColumn : IEquatable<SearchColumn>, ISerializationCallbackReceiver
    {
        public delegate object GetterEntry(SearchColumnEventArgs args);
        public delegate void SetterEntry(SearchColumnEventArgs args);
        public delegate object DrawEntry(SearchColumnEventArgs args);
        public delegate VisualElement CreateCellVisualElement(SearchColumn column);
        public delegate void BindEntry(SearchColumnEventArgs args, VisualElement ve);
        public delegate int CompareEntry(SearchColumnCompareArgs args);
        /// <summary>
        /// Returns the objects that the column setter modifies for the search item in <c>args.item</c>.
        /// </summary>
        /// <param name="args">The search item being edited and the new value.</param>
        /// <returns>The objects to record for undo. Null, destroyed and duplicate objects are ignored.</returns>
        internal delegate UnityEngine.Object[] UndoTargetsEntry(SearchColumnEventArgs args);

        public string path;
        public string provider;
        public string selector;

        public float width = 50;
        public SearchColumnFlags options = SearchColumnFlags.Default;
        public GUIContent content;

        internal bool readOnly => setter == null;

        [SerializeField] private SearchFunctor<GetterEntry> m_Getter;
        [SerializeField] private SearchFunctor<SetterEntry> m_Setter;
        [SerializeField] private SearchFunctor<DrawEntry> m_Drawer;
        [SerializeField] private SearchFunctor<CreateCellVisualElement> m_CellCreator;
        [SerializeField] private SearchFunctor<BindEntry> m_Binder;
        [SerializeField] private SearchFunctor<CompareEntry> m_Comparer;
        [SerializeField] private SearchFunctor<UndoTargetsEntry> m_UndoTargets;
        [SerializeField] private string m_UndoName;

        public GetterEntry getter { get => m_Getter?.handler; set => m_Getter.handler = value; }
        public SetterEntry setter { get => m_Setter?.handler; set => m_Setter.handler = value; }
        public DrawEntry drawer { get => m_Drawer?.handler; set => m_Drawer.handler = value; }
        public CreateCellVisualElement cellCreator { get => m_CellCreator?.handler; set => m_CellCreator.handler = value; }
        public BindEntry binder { get => m_Binder?.handler; set => m_Binder.handler = value; }
        public CompareEntry comparer { get => m_Comparer?.handler; set => m_Comparer.handler = value; }

        /// <summary>
        /// If defined, the undoTargets delegate returns the objects that the setter modifies, so that edits made in the Search table view can be undone.
        /// </summary>
        /// <remarks>
        /// Define this delegate when the setter writes to objects directly instead of through a SerializedProperty.
        /// When you edit a cell, the Search table view records the returned objects with <see cref="Undo.RecordObjects"/> right before it calls the setter.
        /// All the changes of one edit become a single undo operation, named after <see cref="undoName"/>.
        ///
        /// The Search table view calls the delegate once for each edited search item, before the setter call for that item.
        /// When you edit a cell of a selected row, this includes every other selected row, with <c>args.multiple</c> set to true.
        /// A column can show search items from several search providers, so check <c>args.item.provider</c> when the objects to record depend on the provider.
        ///
        /// The objects are recorded as they are when the change event of the cell is received.
        /// The setter must be what modifies them. If the cell's visual element writes the new value to the object before that event, for example through data binding, the recorded state already contains the change and undo has no effect.
        ///
        /// Don't return objects for search items that the setter modifies through a SerializedProperty.
        /// <see cref="SerializedObject.ApplyModifiedProperties"/> already records these changes for undo.
        ///
        /// If the delegate throws an exception, the Search table view logs it and still calls the setter, but doesn't record that item for undo.
        ///
        /// Only edits made in the Search table view are recorded. Code that calls the setter directly must record undo itself.
        /// </remarks>
        internal UndoTargetsEntry undoTargets { get => m_UndoTargets?.handler; set => m_UndoTargets.handler = value; }

        /// <summary>
        /// The name of the undo operation recorded for the objects returned by <see cref="undoTargets"/>.
        /// </summary>
        /// <remarks>
        /// When the name is null or empty, the undo operation is named "Modify" followed by the column label.
        /// This property has no effect when <see cref="undoTargets"/> is null.
        /// </remarks>
        internal string undoName { get => m_UndoName; set => m_UndoName = value; }

        public string name => ParseName(path ?? string.Empty);

        public SearchColumn(string path, GUIContent content = null, SearchColumnFlags options = SearchColumnFlags.Default)
            : this(path, path, content, options)
        {
        }

        public SearchColumn(string path, string selector, GUIContent content = null, SearchColumnFlags options = SearchColumnFlags.Default)
            : this(path, selector, string.Empty, content, options)
        {
        }

        public SearchColumn(string path, string selector, string provider, GUIContent content = null, SearchColumnFlags options = SearchColumnFlags.Default)
        {
            this.path = path;
            this.selector = selector;
            this.provider = provider;
            this.options = options;
            this.content = content ?? new GUIContent(name);
            width = 145f;

            m_Getter = new SearchFunctor<GetterEntry>();
            m_Setter = new SearchFunctor<SetterEntry>();
            m_Drawer = new SearchFunctor<DrawEntry>();
            m_CellCreator = new SearchFunctor<CreateCellVisualElement>();
            m_Binder = new SearchFunctor<BindEntry>();
            m_Comparer = new SearchFunctor<CompareEntry>();
            m_UndoTargets = new SearchFunctor<UndoTargetsEntry>();

            if ((options & SearchColumnFlags.IgnoreSettings) == 0 && !Utils.IsRunningTests())
                SearchColumnSettings.Load(this);
            InitFunctors();
        }

        internal SearchColumn(SearchColumn src)
            : this(src.path, src.selector, src.provider, src.content ?? new GUIContent(), src.options)
        {
            width = src.width;
            getter = src.getter;
            setter = src.setter;
            drawer = src.drawer;
            cellCreator = src.cellCreator;
            binder = src.binder;
            comparer = src.comparer;
            undoTargets = src.undoTargets;
            undoName = src.undoName;
        }

        public override string ToString()
        {
            return $"{provider} ({path}  - {selector})";
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return (path ?? "").GetHashCode() ^ (selector ?? "").GetHashCode() ^ (provider ?? "").GetHashCode();
            }
        }

        public override bool Equals(object other)
        {
            return other is SearchColumn l && Equals(l);
        }

        public bool Equals(SearchColumn other)
        {
            return string.Equals(path, other.path, StringComparison.Ordinal) &&
                string.Equals(selector, other.selector, StringComparison.Ordinal) &&
                string.Equals(provider, other.provider, StringComparison.Ordinal);
        }

        internal static string ParseName(string path)
        {
            var pos = path.LastIndexOf('/');
            var name = pos == -1 ? path : path.Substring(pos + 1);
            return name;
        }

        internal Type GetMatchingType()
        {
            var pos = path.IndexOf('/');
            var typeName = pos == -1 ? path : path.Substring(0, pos);
            return Utils.GetTypeFromName(typeName);
        }

        public void InitFunctors()
        {
            getter = getter ?? DefaultSelect;
            if (!string.IsNullOrEmpty(provider))
                SearchColumnProvider.Initialize(this);
        }

        internal static object DefaultSelect(SearchColumnEventArgs args)
        {
            return args.column.SelectValue(args.item, args.context);
        }

        internal object ResolveValue(SearchItem item, SearchContext context)
        {
            if (getter == null)
                return null;
            return getter(new SearchColumnEventArgs(item, item.context ?? context, this));
        }

        internal object SelectValue(SearchItem item, SearchContext context)
        {
            return SelectorManager.SelectValue(item, context, selector);
        }

        public static List<SearchColumn> Enumerate(SearchContext context, IEnumerable<SearchItem> items)
        {
            var columns = new List<SearchColumn>(ItemSelectors.Enumerate(items));

            #pragma warning disable UAC2001 // Avoid Linq
            var providerTypes = new HashSet<string>(context.providers.Select(p => p.type));
#pragma warning restore UAC2001

            // In case there is a valid search group selected in the search view, lets use that instead.
            var currentGroup = context.searchView?.currentGroup;
            if (!string.IsNullOrEmpty(currentGroup) && !string.Equals(currentGroup, GroupedSearchList.allGroupId, StringComparison.Ordinal))
            {
                providerTypes.Clear();
                providerTypes.Add(currentGroup);
            }

            foreach (var s in SelectorManager.selectors)
            {
                if (!s.printable)
                    continue;

                if (!string.IsNullOrEmpty(s.provider) && !providerTypes.Contains(s.provider))
                    continue;

                columns.Add(new SearchColumn($"Selectors/{s.label}", s.label, new GUIContent(s.description ?? s.label)));
            }

            foreach (var p in context.providers)
            {
                if (p.fetchColumns == null)
                    continue;

                if (!providerTypes.Contains(p.type))
                    continue;

                #pragma warning disable UAC2001 // Avoid Linq
                columns.AddRange(p.fetchColumns(context, items.Take(50)));
#pragma warning restore UAC2001
            }

            return columns;
        }

        internal void SetProvider(string provider)
        {
            options &= ~SearchColumnFlags.Volatile;
            this.provider = provider;
            SearchAnalytics.SendEvent(null, SearchAnalytics.GenericEventType.QuickSearchTableChangeColumnFormat, name, provider, selector);
            InitFunctors();
        }

        [UnityEngine.Internal.ExcludeFromDocs]
        public void OnBeforeSerialize()
        {
        }

        [UnityEngine.Internal.ExcludeFromDocs]
        public void OnAfterDeserialize()
        {
            InitFunctors();
        }
    }

    public struct SearchColumnEventArgs
    {
        public SearchColumnEventArgs(SearchItem item, SearchContext context, SearchColumn column)
        {
            this.item = item;
            this.context = context;
            this.column = column;
            value = null;
            multiple = false;
            rect = Rect.zero;
            focused = false;
            selected = false;
        }

        // All
        public readonly SearchItem item;
        public readonly SearchContext context;
        public readonly SearchColumn column;

        // Set
        public object value;
        public bool multiple;

        // Draw
        public Rect rect;
        public bool focused;
        public bool selected;
    }

    public readonly struct SearchColumnCompareArgs
    {
        public SearchColumnCompareArgs(SearchColumnEventArgs lhs, SearchColumnEventArgs rhs, bool sortAscending)
        {
            this.lhs = lhs;
            this.rhs = rhs;
            this.sortAscending = sortAscending;
        }

        public readonly SearchColumnEventArgs lhs;
        public readonly SearchColumnEventArgs rhs;
        public readonly bool sortAscending;
    }

    delegate void SearchColumnProviderHandler(SearchColumn column);

    readonly partial struct SearchColumnProvider
    {
        public readonly string provider;
        public readonly SearchColumnProviderHandler handler;
        public bool isValid => !string.IsNullOrEmpty(provider) && handler != null;

        public SearchColumnProvider(string provider, SearchColumnProviderHandler handler)
        {
            this.provider = provider;
            this.handler = handler;
        }

        [AutoStaticsCleanupOnCodeReload]
        public static List<SearchColumnProvider> providers { get; private set; }

        [OnCodeLoaded]
        static void InitializeStatics()
        {
            RefreshProviders();
        }

        public static void RefreshProviders()
        {
            Func<MethodInfo, SearchColumnProviderAttribute, Delegate, SearchColumnProvider> generator = (mi, attribute, handler) =>
            {
                if (handler is SearchColumnProviderHandler handlerWithStruct)
                    return new SearchColumnProvider(attribute.provider, handlerWithStruct);
                throw new CustomAttributeFormatException($"Invalid search column provider handler {mi.DeclaringType.FullName}.{mi.Name}");
            };

            var supportedSignatures = new[] { MethodSignature.FromDelegate<SearchColumnProviderHandler>() };
            #pragma warning disable UAC2001 // Avoid Linq
            providers = ReflectionUtils.LoadAllMethodsWithAttribute(generator, supportedSignatures, ReflectionUtils.AttributeLoaderBehavior.DoNotThrowOnValidation).ToList();
#pragma warning restore UAC2001
        }

        public static void Initialize(SearchColumn column)
        {
            foreach (var p in providers)
            {
                if (!string.Equals(p.provider, column.provider, StringComparison.OrdinalIgnoreCase))
                    continue;

                column.setter = null;
                column.drawer = null;
                column.comparer = null;
                column.binder = null;
                column.cellCreator = null;
                column.undoTargets = null;
                column.undoName = null;

                p.handler(column);
                break;
            }
        }

        public override string ToString()
        {
            return provider;
        }
    }

    [AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
    public class SearchColumnProviderAttribute : Attribute
    {
        public SearchColumnProviderAttribute(string provider)
        {
            this.provider = provider;
        }

        public string provider { get; private set; }
    }

    class SearchColumnBindException : Exception
    {
        public readonly SearchColumn column;
        public SearchColumnBindException(SearchColumn column, string message)
            : base(message)
        {
            this.column = column;
        }
    }
}
