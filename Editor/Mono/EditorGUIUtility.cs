// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Unity.Scripting.LifecycleManagement;
using UnityEditor.Experimental;
using UnityEditor.SceneManagement;
using UnityEditor.StyleSheets;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.Bindings;
using UnityEngine.Events;
using UnityEngine.Internal;
using UnityEngine.Pool;
using UnityEngine.Scripting;
using UnityEngine.UIElements;
using UnityEngineInternal;
using UnityObject = UnityEngine.Object;

namespace UnityEditor
{
    public sealed partial class EditorGUIUtility : GUIUtility
    {
        [NoAutoStaticsCleanup] // drained by DestroyResourcesRegisteredForCleanup on code unload
        static readonly List<UnityObject> s_ResourcesRegisteredForCleanup = new List<UnityObject>();

        [VisibleToOtherModules("UnityEditor.VectorGraphicsModule")]
        internal static void RegisterResourceForCleanupOnDomainReload(UnityObject obj)
        {
            s_ResourcesRegisteredForCleanup.Add(obj);
        }

        [OnCodeUnloading]
        static void DestroyResourcesRegisteredForCleanup()
        {
            foreach (var obj in s_ResourcesRegisteredForCleanup)
            {
                if (obj)
                    UnityObject.DestroyImmediate(obj);
            }
            s_ResourcesRegisteredForCleanup.Clear();
        }

        public class PropertyCallbackScope : IDisposable
        {
            Action<Rect, SerializedProperty> m_Callback;

            public PropertyCallbackScope(Action<Rect, SerializedProperty> callback)
            {
                m_Callback = callback;

                if (m_Callback != null)
                    #pragma warning disable UAL0015 // rebuilt/resubscribed wholesale on the next reload via this object's own lifecycle; a stale value in the interim is never observed
                    EditorGUIUtility.beginProperty += callback;
                    #pragma warning restore UAL0015
            }

            public void Dispose()
            {
                if (m_Callback != null)
                    EditorGUIUtility.beginProperty -= m_Callback;
            }
        }

        public class IconSizeScope : GUI.Scope
        {
            private readonly Vector2 m_OriginalIconSize;

            public IconSizeScope(Vector2 iconSizeWithinScope)
            {
                m_OriginalIconSize = GetIconSize();
                SetIconSize(iconSizeWithinScope);
            }

            protected override void CloseScope()
            {
                SetIconSize(m_OriginalIconSize);
            }
        }

        [NoAutoStaticsCleanup] // destroyed on code unload by RegisterResourceForCleanupOnDomainReload
        internal static Material s_GUITextureBlit2SRGBMaterial;
        [NoAutoStaticsCleanup] // color space last applied to s_GUITextureBlit2SRGBMaterial; reset whenever the material is recreated
        static ColorSpace s_GUITextureBlit2SRGBColorSpace;
        internal static Material GUITextureBlit2SRGBMaterial
        {
            get
            {
                bool forceUpdate = false;
                if (!s_GUITextureBlit2SRGBMaterial)
                {
                    Shader shader = LoadRequired("SceneView/GUITextureBlit2SRGB.shader") as Shader;
                    s_GUITextureBlit2SRGBMaterial = new Material(shader);
                    s_GUITextureBlit2SRGBMaterial.hideFlags |= HideFlags.DontSaveInEditor;
                    RegisterResourceForCleanupOnDomainReload(s_GUITextureBlit2SRGBMaterial);
                    forceUpdate = true;
                }

                // _ManualTex2SRGB isn't declared in the shader properties, so SetFloat always dirties the material.
                // A dirty material triggers an edit-mode player loop update, so only set it when it changes.
                ColorSpace colorSpace = QualitySettings.activeColorSpace;
                if (forceUpdate || colorSpace != s_GUITextureBlit2SRGBColorSpace)
                {
                    s_GUITextureBlit2SRGBMaterial.SetFloat("_ManualTex2SRGB", colorSpace == ColorSpace.Linear ? 1.0f : 0.0f);
                    s_GUITextureBlit2SRGBColorSpace = colorSpace;
                }
                return s_GUITextureBlit2SRGBMaterial;
            }
        }

        [NoAutoStaticsCleanup] // destroyed on code unload by RegisterResourceForCleanupOnDomainReload
        internal static Material s_GUITextureBlitSceneGUI;
        internal static Material GUITextureBlitSceneGUIMaterial
        {
            get
            {
                if (!s_GUITextureBlitSceneGUI)
                {
                    Shader shader = LoadRequired("SceneView/GUITextureBlitSceneGUI.shader") as Shader;
                    s_GUITextureBlitSceneGUI = new Material(shader);
                    s_GUITextureBlitSceneGUI.hideFlags |= HideFlags.DontSaveInEditor;
                    RegisterResourceForCleanupOnDomainReload(s_GUITextureBlitSceneGUI);
                }
                return s_GUITextureBlitSceneGUI;
            }
        }

        [NoAutoStaticsCleanup] // per-draw-pass font state; -1 default (unset) is correct after reload
        internal static int s_FontIsBold = -1;
        [NoAutoStaticsCleanup] // transient last-seen control ID; 0 default is correct after reload
        internal static int s_LastControlID = 0;
        [NoAutoStaticsCleanup] // per-layout label width override; 0 means use default
        private static float s_LabelWidth = 0f;

        [NoAutoStaticsCleanup] // lazy-loaded icon; null after reload is fine, re-loaded on next access
        private static ScalableGUIContent s_InfoIcon;
        [NoAutoStaticsCleanup] // lazy-loaded icon; null after reload is fine, re-loaded on next access
        private static ScalableGUIContent s_WarningIcon;
        [NoAutoStaticsCleanup] // lazy-loaded icon; null after reload is fine, re-loaded on next access
        private static ScalableGUIContent s_ErrorIcon;

        [NoAutoStaticsCleanup] // lazy-loaded icon; null after reload is fine, re-loaded on next access
        private static ScalableGUIContent s_InfoSmallIcon;
        [NoAutoStaticsCleanup] // lazy-loaded icon; null after reload is fine, re-loaded on next access
        private static ScalableGUIContent s_WarningSmallIcon;
        [NoAutoStaticsCleanup] // lazy-loaded icon; null after reload is fine, re-loaded on next access
        private static ScalableGUIContent s_ErrorSmallIcon;

        [NoAutoStaticsCleanup] // lazy-loaded GUIStyle; null after reload is fine, re-loaded on next access
        private static GUIStyle s_WhiteTextureStyle;
        [NoAutoStaticsCleanup] // lazy-loaded GUIStyle; null after reload is fine, re-loaded on next access
        private static GUIStyle s_BasicTextureStyle;

        [NoAutoStaticsCleanup] // GUIContent cache; re-populated on demand after reload
        static Hashtable s_TextGUIContents = new Hashtable();
        [NoAutoStaticsCleanup] // GUIContent icon cache; re-populated on demand after reload
        static Hashtable s_IconGUIContents = new Hashtable();
        [NoAutoStaticsCleanup] // skinned icon cache; re-populated on demand after reload
        static Hashtable s_SkinnedIcons = new Hashtable();

        private static readonly GUIContent s_ObjectContent = new GUIContent();
        private static readonly GUIContent s_Text = new GUIContent();
        private static readonly GUIContent s_Image = new GUIContent();
        private static readonly GUIContent s_TextImage = new GUIContent();

        private static readonly GUIContent s_SceneMismatch = TrTextContent("Scene mismatch (cross scene references not supported)");
        private static readonly GUIContent s_TypeMismatch = TrTextContent("Type mismatch");

        [NoAutoStaticsCleanup] // theme-defined style value; SVC is self-managing and safe to keep
        internal static readonly SVC<Color> kViewBackgroundColor = new SVC<Color>("view", StyleCatalogKeyword.backgroundColor, GetDefaultBackgroundColor);
        
        [NoAutoStaticsCleanup] // theme-defined style value; SVC is self-managing and safe to keep
        private static readonly SVC<Color> kSplitDraglineAnchorBackgroundColor = new SVC<Color>("--unity-colors-splitter_dragline_anchor-background");
        [NoAutoStaticsCleanup] // theme-defined style value; SVC is self-managing and safe to keep
        private static readonly SVC<Color> kSplitDraglineAnchorBackgroundHoverColor = new SVC<Color>("--unity-colors-splitter_dragline_anchor-background-hover");

        [NoAutoStaticsCleanup] // theme-defined style value; SVC is self-managing and safe to keep
        static readonly SVC<Color> k_HyperlinkColorDarkTheme = new SVC<Color>("--color-indigo-80", new Color(0.490f, 0.627f, 1.000f, 1f));
        [NoAutoStaticsCleanup] // theme-defined style value; SVC is self-managing and safe to keep
        static readonly SVC<Color> k_HyperlinkColorLightTheme = new SVC<Color>("--color-indigo-00", new Color(0.235f, 0.157f, 0.824f, 1f));

        /// The current UI scaling factor for high-DPI displays. For instance, 2.0 on a retina display

        public new static float pixelsPerPoint => GUIUtility.pixelsPerPoint;

        [OnCodeLoaded]
        static void Initialize()
        {
            GUISkin.m_SkinChanged += SkinChanged;
            s_HasCurrentWindowKeyFocusFunc = HasCurrentWindowKeyFocus;
        }

        // this method gets called on right clicking a property regardless of GUI.enable value.
        [AutoStaticsCleanupOnCodeReload]
        internal static event Action<GenericMenu, SerializedProperty> contextualPropertyMenu;
        [AutoStaticsCleanupOnCodeReload]
        // Subscribers re-register on their own: PropertyCallbackScope subscribes in its constructor and
        // unsubscribes on dispose, the trail renderer and preset editors subscribe per enable/preview,
        // and the localization package subscribes from an [InitializeOnLoad] cctor that re-runs when its
        // assembly reloads, so the cleared invocation list refills itself.
        [IgnoreForUAL0015("Event whose subscribers re-register from short-lived scopes or [InitializeOnLoad]")]
        internal static event Action<Rect, SerializedProperty> beginProperty;

        internal static void BeginPropertyCallback(Rect totalRect, SerializedProperty property)
        {
            beginProperty?.Invoke(totalRect, property);
        }

        internal static void ContextualPropertyMenuCallback(GenericMenu gm, SerializedProperty prop)
        {
            if (contextualPropertyMenu != null)
            {
                if (gm.GetItemCount() > 0)
                    gm.AddSeparator("");
                contextualPropertyMenu(gm, prop);
            }
        }

        // returns position and size of the main Unity Editor window
        public static Rect GetMainWindowPosition()
        {
            foreach (var win in ContainerWindow.windows)
            {
                if (win.IsMainWindow())
                    return win.position;
            }
            return new Rect(0, 0, 1000, 600);
        }

        // sets position and size of the main Unity Editor window
        public static void SetMainWindowPosition(Rect position)
        {
            foreach (var win in ContainerWindow.windows)
            {
                if (win.IsMainWindow())
                {
                    win.position = position;
                    break;
                }
            }
        }

        internal static Rect GetCenteredWindowPosition(Rect parentWindowPosition, Vector2 size)
        {
            var pos = new Rect
            {
                x = 0,
                y = 0,
                width = Mathf.Min(size.x, parentWindowPosition.width * 0.90f),
                height = Mathf.Min(size.y, parentWindowPosition.height * 0.90f)
            };
            var w = (parentWindowPosition.width - pos.width) * 0.5f;
            var h = (parentWindowPosition.height - pos.height) * 0.5f;
            pos.x = parentWindowPosition.x + w;
            pos.y = parentWindowPosition.y + h;
            return pos;
        }

        internal static void RepaintCurrentWindow()
        {
            CheckOnGUI();
            GUIView.current.Repaint();
        }

        internal static bool HasCurrentWindowKeyFocus()
        {
            CheckOnGUI();
            return GUIView.current != null && GUIView.current.hasFocus;
        }

        public static Rect PointsToPixels(Rect rect)
        {
            GUIUtility.WarnOnGUI();
            var cachedPixelsPerPoint = pixelsPerPoint;
            rect.x *= cachedPixelsPerPoint;
            rect.y *= cachedPixelsPerPoint;
            rect.width *= cachedPixelsPerPoint;
            rect.height *= cachedPixelsPerPoint;
            return rect;
        }

        public static Rect PixelsToPoints(Rect rect)
        {
            return PixelsToPoints(rect, pixelsPerPoint);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static Rect PixelsToPoints(Rect rect, float pixelScale)
        {
            var cachedInvPixelsPerPoint = 1f / pixelScale; // 4 multiplication and a division is faster than 4 division.
            rect.x *= cachedInvPixelsPerPoint;
            rect.y *= cachedInvPixelsPerPoint;
            rect.width *= cachedInvPixelsPerPoint;
            rect.height *= cachedInvPixelsPerPoint;
            return rect;
        }

        public static Vector2 PointsToPixels(Vector2 position)
        {
            GUIUtility.WarnOnGUI();
            var cachedPixelsPerPoint = pixelsPerPoint;
            position.x *= cachedPixelsPerPoint;
            position.y *= cachedPixelsPerPoint;
            return position;
        }

        public static Vector2 PixelsToPoints(Vector2 position)
        {
            return PixelsToPoints(position, pixelsPerPoint);
        }

        public static Vector2 PixelsToPoints(Vector2 position, float scaling)
        {
            var cachedInvPixelsPerPoint = 1f / scaling;
            position.x *= cachedInvPixelsPerPoint;
            position.y *= cachedInvPixelsPerPoint;
            return position;
        }

        // Given a rectangle, GUI style and a list of items, lay them out sequentially;
        // left to right, top to bottom.
        public static List<Rect> GetFlowLayoutedRects(Rect rect, GUIStyle style, float horizontalSpacing, float verticalSpacing, List<string> items)
        {
            var result = new List<Rect>(items.Count);
            var curPos = rect.position;
            foreach (string item in items)
            {
                var gc = TempContent(item);
                var itemSize = style.CalcSize(gc);
                var itemRect = new Rect(curPos, itemSize);

                // Reached right side, go to next row
                if (curPos.x + itemSize.x + horizontalSpacing >= rect.xMax)
                {
                    curPos.x = rect.x;
                    curPos.y += itemSize.y + verticalSpacing;
                    itemRect.position = curPos;
                }
                result.Add(itemRect);

                // Move next item to the left
                curPos.x += itemSize.x + horizontalSpacing;
            }

            return result;
        }

        internal class SkinnedColor
        {
            Color normalColor;
            Color proColor;

            public SkinnedColor(Color color, Color proColor)
            {
                normalColor = color;
                this.proColor = proColor;
            }

            public SkinnedColor(Color color)
            {
                normalColor = color;
                proColor = color;
            }

            public Color color
            {
                get { return isProSkin ? proColor : normalColor; }

                set
                {
                    if (isProSkin)
                        proColor = value;
                    else
                        normalColor = value;
                }
            }

            public static implicit operator Color(SkinnedColor colorSkin)
            {
                return colorSkin.color;
            }
        }

        delegate bool HeaderItemDelegate(Rect rectangle, Type targetType, UnityObject[] targets);
        delegate bool ObjectHeaderItemDelegate(Rect rectangle, UnityObject[] targets);

        [AutoStaticsCleanupOnCodeReload]
        static Dictionary<Type, List<HeaderItemDelegate>> s_EditorHeaderItemsByTargetType = new Dictionary<Type, List<HeaderItemDelegate>>();

        internal static Rect DrawEditorHeaderItems(Rect rectangle, UnityObject[] targetObjs, float spacing = 0)
        {
            if (targetObjs.Length == 0)
                return rectangle;

            return DrawEditorHeaderItems(rectangle, targetObjs[0].GetType(), targetObjs, spacing);
        }

        // targetObjs is empty when targetType has no Object instances, such as data components
        internal static Rect DrawEditorHeaderItems(Rect rectangle, Type targetType, UnityObject[] targetObjs, float spacing = 0)
        {
            if (targetType == null)
                return rectangle;

            if (comparisonViewMode != ComparisonViewMode.None)
                return rectangle;

            float spacingToRemove = 0;
            foreach (HeaderItemDelegate @delegate in GetEditorHeaderItems(targetType))
            {
                if (@delegate(rectangle, targetType, targetObjs))
                {
                    rectangle.x -= rectangle.width + spacing;
                    spacingToRemove = rectangle.width + spacing;
                }
            }
            rectangle.x += spacingToRemove; // the spacing after a delegate is used to position the next element to draw but the last one is not used so we must remove it before exiting the method

            return rectangle;
        }

        static List<HeaderItemDelegate> GetEditorHeaderItems(Type targetType)
        {
            if (s_EditorHeaderItemsByTargetType.TryGetValue(targetType, out var items))
                return items;

            AttributeHelper.MethodInfoSorter methods = AttributeHelper.GetMethodsWithAttribute<EditorHeaderItemAttribute>(BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly);
            Func<EditorHeaderItemAttribute, bool> filter = (a) => a.TargetType != null && a.TargetType.IsAssignableFrom(targetType);
            items = new List<HeaderItemDelegate>();
            foreach (MethodInfo methodInfo in methods.FilterAndSortOnAttribute(filter, (a) => a.callbackOrder))
            {
                items.Add(CreateHeaderItemDelegate(methodInfo));
            }
            s_EditorHeaderItemsByTargetType[targetType] = items;
            return items;
        }

        static HeaderItemDelegate CreateHeaderItemDelegate(MethodInfo method)
        {
            if (method.GetParameters()[1].ParameterType == typeof(Type))
                return (HeaderItemDelegate)Delegate.CreateDelegate(typeof(HeaderItemDelegate), method);

            var objectItem = (ObjectHeaderItemDelegate)Delegate.CreateDelegate(typeof(ObjectHeaderItemDelegate), method);
            return (rectangle, targetType, targets) => targets.Length > 0 && objectItem(rectangle, targets);
        }

        /// <summary>
        /// Use this container and helper class when implementing lock behaviour on a window when also using an <see cref="ActiveEditorTracker"/>.
        /// </summary>
        [Serializable]
        internal class EditorLockTrackerWithActiveEditorTracker : EditorLockTracker
        {
            internal override bool isLocked
            {
                get
                {
                    if (m_Tracker != null)
                    {
                        base.isLocked = m_Tracker.isLocked;
                        return m_Tracker.isLocked;
                    }
                    return base.isLocked;
                }
                set
                {
                    if (m_Tracker != null)
                    {
                        m_Tracker.isLocked = value;
                    }
                    base.isLocked = value;
                }
            }

            [SerializeField, HideInInspector]
            ActiveEditorTracker m_Tracker;

            internal ActiveEditorTracker tracker
            {
                get { return m_Tracker; }
                set
                {
                    m_Tracker = value;
                    if (m_Tracker != null)
                    {
                        isLocked = m_Tracker.isLocked;
                    }
                }
            }
        }

        /// <summary>
        /// Use this container and helper class when implementing lock behaviour on a window.
        /// </summary>
        [Serializable]
        [VisibleToOtherModules("UnityEditor.UIToolkitAuthoringModule")]
        internal class EditorLockTracker
        {
            [Serializable] public class LockStateEvent : UnityEvent<bool> {}
            [HideInInspector]
            internal LockStateEvent lockStateChanged = new LockStateEvent();

            const string k_LockMenuText = "Lock";
            static readonly GUIContent k_LockMenuGUIContent =  TextContent(k_LockMenuText);

            /// <summary>
            /// don't set or get this directly unless from within the <see cref="isLocked"/> property,
            /// as that property also keeps track of the potentially existing tracker in <see cref="EditorLockTrackerWithActiveEditorTracker"/>
            /// </summary>
            [SerializeField, HideInInspector]
            bool m_IsLocked;
            PingData m_Ping = new PingData();

            internal virtual bool isLocked
            {
                get
                {
                    return m_IsLocked;
                }
                set
                {
                    bool wasLocked = m_IsLocked;
                    m_IsLocked = value;

                    if (wasLocked != m_IsLocked)
                    {
                        lockStateChanged.Invoke(m_IsLocked);
                    }
                }
            }

            internal virtual void AddItemsToMenu(GenericMenu menu, bool disabled = false)
            {
                if (disabled)
                {
                    menu.AddDisabledItem(k_LockMenuGUIContent);
                }
                else
                {
                    menu.AddItem(k_LockMenuGUIContent, isLocked, FlipLocked);
                }
            }

            internal virtual void PingIcon()
            {
                m_Ping.isPinging = true;

                if (m_Ping.m_PingStyle == null)
                {
                    m_Ping.m_PingStyle = new GUIStyle("TV Ping");

                    // The default padding is too high for such a small icon and causes the animation to become offset to the left.
                    m_Ping.m_PingStyle.padding = new RectOffset(8, 0, 0, 0);
                }
            }

            internal virtual void StopPingIcon()
            {
                m_Ping.isPinging = false;
            }

            internal bool ShowButton(Rect position, GUIStyle lockButtonStyle, bool disabled = false)
            {
                using (new EditorGUI.DisabledScope(disabled))
                {
                    EditorGUI.BeginChangeCheck();
                    bool newLock = GUI.Toggle(position, isLocked, GUIContent.none, lockButtonStyle);

                    if (m_Ping.isPinging && Event.current.type == EventType.Layout)
                    {
                        m_Ping.m_ContentRect = position;
                        m_Ping.m_ContentRect.width *= 2f;
                        m_Ping.m_AvailableWidth = GUIView.current.position.width;

                        m_Ping.m_ContentDraw = r =>
                        {
                            GUI.Toggle(r, newLock, GUIContent.none, lockButtonStyle);
                        };
                    }

                    m_Ping.HandlePing();

                    if (EditorGUI.EndChangeCheck())
                    {
                        if (newLock != isLocked)
                        {
                            FlipLocked();
                            m_Ping.isPinging = false;
                        }
                    }
                }
                return m_Ping.isPinging;
            }

            void FlipLocked()
            {
                isLocked = !isLocked;
            }
        }

        // Get a texture from its source filename
        public static Texture2D FindTexture(string name)
        {
            return FindTextureByName(name);
        }

        // Get texture from managed type
        internal static Texture2D FindTexture(Type type)
        {
            return FindTextureByType(type);
        }

        public static GUIContent TrTextContent(string key, string text, string tooltip, Texture icon)
        {
            return TrTextContent(key, text, tooltip, icon, null);
        }

        // L10n owns the content cache, so everything here hands over to it. The key taking overload is
        // the exception: it is public, and its caller chose the key, so that key has to be honoured.
        public static GUIContent TrTextContent(string key, string text, string tooltip, Texture icon, string groupName)
        {
            return L10n.CachedTextContent(groupName, key, text, tooltip, icon);
        }

        public static GUIContent TrTextContent(string text, string tooltip = null, Texture icon = null)
        {
            return L10n.TextContentCore(null, text, tooltip, icon);
        }

        public static GUIContent TrTextContent(string text, string tooltip, string iconName)
        {
            return L10n.TextContent(text, tooltip, iconName, null);
        }

        public static GUIContent TrTextContent(string text, Texture icon)
        {
            return L10n.TextContent(text, icon, null);
        }

        public static GUIContent TrTextContent(string text, Texture icon, string groupName)
        {
            return L10n.TextContent(text, icon, groupName);
        }

        public static GUIContent TrTextContentWithIcon(string text, Texture icon)
        {
            return TrTextContent(text, null, icon);
        }

        public static GUIContent TrTextContentWithIcon(string text, Texture icon, string groupName)
        {
            return TrTextContent(text, icon, groupName);
        }

        public static GUIContent TrTextContentWithIcon(string text, string iconName)
        {
            return TrTextContentWithIcon(text, null, iconName, null);
        }

        public static GUIContent TrTextContentWithIcon(string text, string tooltip, string iconName)
        {
            return TrTextContentWithIcon(text, tooltip, iconName, null);
        }

        public static GUIContent TrTextContentWithIcon(string text, string tooltip, string iconName, string groupName)
        {
            return L10n.TextContentWithIcon(text, tooltip, iconName, groupName);
        }

        public static GUIContent TrTextContentWithIcon(string text, string tooltip, Texture icon)
        {
            return TrTextContent(text, tooltip, icon);
        }

        public static GUIContent TrTextContentWithIcon(string text, string tooltip, Texture icon, string groupName)
        {
            return L10n.TextContentWithIcon(text, tooltip, icon, groupName);
        }

        public static GUIContent TrTextContentWithIcon(string text, string tooltip, MessageType messageType)
        {
            return TrTextContent(text, tooltip, GetHelpIcon(messageType));
        }

        public static GUIContent TrTextContentWithIcon(string text, string tooltip, MessageType messageType, string groupName)
        {
            return TrTextContentWithIcon(text, tooltip, GetHelpIcon(messageType), groupName);
        }

        public static GUIContent TrTextContentWithIcon(string text, MessageType messageType)
        {
            return TrTextContentWithIcon(text, null, messageType);
        }

        public static GUIContent TrTextContentWithIcon(string text, MessageType messageType, string groupName)
        {
            return TrTextContentWithIcon(text, null, messageType, groupName);
        }

        internal static Texture2D LightenTexture(Texture2D texture)
        {
            if (!texture)
                return texture;
            Texture2D outTexture = new Texture2D(texture.width, texture.height);
            var outColorArray = outTexture.GetPixels();

            var colorArray = texture.GetPixels();
            for (var i = 0; i < colorArray.Length; ++i)
                outColorArray[i] = LightenColor(colorArray[i]);

            outTexture.hideFlags = HideFlags.HideAndDontSave;
            outTexture.SetPixels(outColorArray);
            outTexture.Apply();

            return outTexture;
        }

        internal static Color LightenColor(Color color)
        {
            Color.RGBToHSV(color, out var h, out _, out _);
            var outColor = Color.HSVToRGB((h + 0.5f) % 1, 0f, 0.8f);
            outColor.a = color.a;
            return outColor;
        }

        public static GUIContent TrIconContent(string iconName, string tooltip = null)
        {
            return TrIconContent(iconName, tooltip, false);
        }

        public static GUIContent TrIconContent(string iconName, string tooltip, string groupName)
        {
            return TrIconContent(iconName, tooltip, false, groupName);
        }

        internal static GUIContent TrIconContent(string iconName, string tooltip, bool lightenTexture)
        {
            return TrIconContent(iconName, tooltip, lightenTexture, null);
        }

        internal static GUIContent TrIconContent(string iconName, string tooltip, bool lightenTexture, string groupName)
        {
            return L10n.IconContentNamed(groupName, iconName, tooltip, lightenTexture);
        }

        public static GUIContent TrIconContent(Texture icon, string tooltip = null)
        {
            return TrIconContent(icon, tooltip, null);
        }

        public static GUIContent TrIconContent(Texture icon, string tooltip, string groupName)
        {
            return L10n.IconContent(icon, tooltip, groupName);
        }

        [ExcludeFromDocs]
        public static GUIContent TrTempContent(string t)
        {
            return TrTempContent(t, null);
        }

        [ExcludeFromDocs]
        public static GUIContent TrTempContent(string t, string groupName)
        {
            return TempContent(L10n.Tr(t, groupName));
        }

        [ExcludeFromDocs]
        public static GUIContent[] TrTempContent(string[] texts)
        {
            return TrTempContent(texts, (string)null);
        }

        [ExcludeFromDocs]
        public static GUIContent[] TrTempContent(string[] texts, string groupName)
        {
            GUIContent[] retval = new GUIContent[texts.Length];
            for (int i = 0; i < texts.Length; i++)
                retval[i] = new GUIContent(L10n.Tr(texts[i], groupName));
            return retval;
        }

        [ExcludeFromDocs]
        public static GUIContent[] TrTempContent(string[] texts, string[] tooltips)
        {
            return TrTempContent(texts, tooltips, null);
        }

        [ExcludeFromDocs]
        public static GUIContent[] TrTempContent(string[] texts, string[] tooltips, string groupName)
        {
            GUIContent[] retval = new GUIContent[texts.Length];
            for (int i = 0; i < texts.Length; i++)
                retval[i] = new GUIContent(L10n.Tr(texts[i], groupName), L10n.Tr(tooltips[i], groupName));
            return retval;
        }

        internal static GUIContent TrIconContent<T>(string tooltip = null) where T : UnityObject
        {
            return TrIconContent(FindTexture(typeof(T)), tooltip);
        }

        public static float singleLineHeight => EditorGUI.kSingleLineHeight;
        public static float standardVerticalSpacing => EditorGUI.kControlVerticalSpacing;

        [NoAutoStaticsCleanup] // per-draw-pass slider label state; re-initialized before each use
        internal static SliderLabels sliderLabels = new SliderLabels();

        internal static GUIContent TextContent(string textAndTooltip)
        {
            if (textAndTooltip == null)
                textAndTooltip = "";

            string key = textAndTooltip;

            GUIContent gc = (GUIContent)s_TextGUIContents[key];
            if (gc == null)
            {
                string[] strings = GetNameAndTooltipString(textAndTooltip);
                gc = new GUIContent(strings[1]);

                if (strings[2] != null)
                {
                    gc.tooltip = strings[2];
                }
                s_TextGUIContents[key] = gc;
            }
            return gc;
        }

        internal static GUIContent TextContentWithIcon(string textAndTooltip, string icon)
        {
            if (textAndTooltip == null)
                textAndTooltip = "";

            if (icon == null)
                icon = "";

            string key = string.Format("{0}|{1}|{2}", textAndTooltip, icon, pixelsPerPoint);

            GUIContent gc = (GUIContent)s_TextGUIContents[key];
            if (gc == null)
            {
                string[] strings = GetNameAndTooltipString(textAndTooltip);
                gc = new GUIContent(strings[1]) { image = LoadIconRequired(icon) };

                // We want to catch missing icons so we can fix them (therefore using LoadIconRequired)

                if (strings[2] != null)
                {
                    gc.tooltip = strings[2];
                }
                s_TextGUIContents[key] = gc;
            }
            return gc;
        }

        private static Color GetDefaultBackgroundColor()
        {
            float kViewBackgroundIntensity = isProSkin ? 0.22f : 0.76f;
            return new Color(kViewBackgroundIntensity, kViewBackgroundIntensity, kViewBackgroundIntensity, 1f);
        }

        // [0] original name, [1] localized name, [2] localized tooltip
        internal static string[] GetNameAndTooltipString(string nameAndTooltip)
        {
            string[] retval = new string[3];

            string[] s1 = nameAndTooltip.Split('|');

            switch (s1.Length)
            {
                case 0:
                    retval[0] = "";
                    retval[1] = "";
                    break;
                case 1:
                    retval[0] = s1[0].Trim();
                    retval[1] = retval[0];
                    break;
                case 2:
                    retval[0] = s1[0].Trim();
                    retval[1] = retval[0];
                    retval[2] = s1[1].Trim();
                    break;
                default:
                    Debug.LogError("Error in Tooltips: Too many strings in line beginning with '" + s1[0] + "'");
                    break;
            }
            return retval;
        }

        internal static Texture2D LoadIconRequired(string name)
        {
            Texture2D tex = LoadIcon(name);

            if (!tex)
                Debug.LogErrorFormat("Unable to load the icon: '{0}'.\nNote that either full project path should be used (with extension) " +
                    "or just the icon name if the icon is located in the following location: '{1}' (without extension, since png is assumed)",
                    name, EditorResources.editorDefaultResourcesPath + EditorResources.iconsPath);

            return tex;
        }

        // Automatically loads version of icon that matches current skin.
        // Equivalent to Texture2DNamed in ObjectImages.cpp
        [VisibleToOtherModules("UnityEditor.GraphToolkitModule", "UnityEditor.ProjectAuditorModule", "UnityEditor.PlayModeModule", "UnityEditor.NetworkProfilerModule")]
        internal static Texture2D LoadIcon(string name)
        {
            return LoadIconForSkin(name, skinIndex);
        }

        [NoAutoStaticsCleanup] // constant list; content is fixed and never changes
        static readonly List<string> k_UserSideSupportedImageExtensions = new List<string> {".png"};

        // Attempts to load a higher resolution icon if needed
        internal static Texture2D LoadGeneratedIconOrNormalIcon(string name)
        {
            Texture2D icon = null;
            if (GUIUtility.pixelsPerPoint > 1.0f)
            {
                var imageExtension = Path.GetExtension(name);
                if (k_UserSideSupportedImageExtensions.Contains(imageExtension))
                {
                    var newName = $"{Path.GetFileNameWithoutExtension(name)}@2x{imageExtension}";
                    var dirName = Path.GetDirectoryName(name);
                    if (!string.IsNullOrEmpty(dirName))
                        newName = $"{dirName}/{newName}";

                    icon = InnerLoadGeneratedIconOrNormalIcon(newName);
                }
                else
                {
                    icon = InnerLoadGeneratedIconOrNormalIcon(name + "@2x");
                }

                if (icon != null)
                    icon.pixelsPerPoint = 2.0f;
            }

            if (icon == null)
            {
                icon = InnerLoadGeneratedIconOrNormalIcon(name);
            }

            if (icon != null &&
                !Mathf.Approximately(icon.pixelsPerPoint, GUIUtility.pixelsPerPoint) && //scaling are different
                !Mathf.Approximately(GUIUtility.pixelsPerPoint % 1, 0)) //screen scaling is non-integer
            {
                icon.filterMode = FilterMode.Bilinear;
            }

            return icon;
        }

        // Takes a name that already includes d_ if dark skin version is desired.
        // Equivalent to Texture2DSkinNamed in ObjectImages.cpp
        static Texture2D InnerLoadGeneratedIconOrNormalIcon(string name)
        {
            Texture2D tex = Load(EditorResources.generatedIconsPath + name + ".asset") as Texture2D;

            if (!tex)
            {
                tex = Load(EditorResources.iconsPath + name + ".png") as Texture2D;
            }
            if (!tex)
            {
                tex = Load(name) as Texture2D; // Allow users to specify their own project path to an icon (e.g see EditorWindowTitleAttribute)
            }

            return tex;
        }

        [Unity.Scripting.LifecycleManagement.AutoStaticsCleanupOnCodeReload]
        // Memo of derived icon names: GetIconNameForSkin re-derives and re-adds any missing entry on the
        // next lookup, so the cache emptied on reload refills on demand.
        [IgnoreForUAL0015("Derived icon-name memo, re-derived on the next miss by GetIconNameForSkin")]
        private static readonly Dictionary<(string, int), string> s_IconNamePerSkinCache = new(32);

        internal static string GetIconNameForSkin(string name, int in_SkinIndex)
        {
            var key = (name, in_SkinIndex);
            if (s_IconNamePerSkinCache.TryGetValue(key, out var cachedName))
                return cachedName;

            if (in_SkinIndex == 0)
            {
                s_IconNamePerSkinCache.Add(key, name);
                return name;
            }

            var newName = "d_" + Path.GetFileName(name);
            var dirName = Path.GetDirectoryName(name);
            if (!string.IsNullOrEmpty(dirName))
                newName = $"{dirName}/{newName}";
            s_IconNamePerSkinCache.Add(key, newName);
            return newName;
        }

        internal static Texture2D LoadIconForSkin(string name, int in_SkinIndex)
        {
            if (string.IsNullOrEmpty(name))
                return null;

            var tex = LoadGeneratedIconOrNormalIcon(GetIconNameForSkin(name, in_SkinIndex));
            if (!tex)
                tex = LoadGeneratedIconOrNormalIcon(name);
            return tex;
        }

        // Cache for icon paths from IconAttribute - avoids repeated reflection
        // Key is (Type, inherit) to handle both inherit=true and inherit=false cases correctly
        [Unity.Scripting.LifecycleManagement.AutoStaticsCleanupOnCodeReload]
        // Reflection memo for IconAttribute paths: GetIconPathFromAttribute re-reads the attribute and
        // re-adds a missing entry, so the cache emptied on reload refills on demand.
        [IgnoreForUAL0015("IconAttribute reflection memo, re-read on the next miss")]
        private static Dictionary<(Type, bool), string> s_IconPathCache = new Dictionary<(Type, bool), string>();

        [UsedByNativeCode]
        [VisibleToOtherModules("UnityEditor.UIToolkitAuthoringModule")]
        internal static string GetIconPathFromAttribute(Type type, bool inherit = true)
        {
            var key = (type, inherit);

            // Check cache first
            if (s_IconPathCache.TryGetValue(key, out string cachedPath))
                return cachedPath;

            string path = GetIconPathFromAttributeWithState(type, false, inherit);

            // Cache the result (including null to avoid repeated lookups for types without the attribute)
            s_IconPathCache[key] = path;

            return path;
        }

        internal static string GetIconPathFromAttributeWithState(Type type, bool on, bool inherit = true)
        {
            // Use optimized generic GetCustomAttribute (single reflection call, no array allocation)
            var attribute = type.GetCustomAttribute<IconAttribute>(inherit);
            if (attribute == null)
                return null;
            var path = attribute.path;
            if (on)
            {
                var file = Path.GetFileNameWithoutExtension(path);
                path = path.Replace(file, file + " On", StringComparison.InvariantCulture);
            }
            return path;
        }

        internal static GUIContent IconContent<T>(string text = null) where T : UnityObject
        {
            return IconContent(FindTexture(typeof(T)), text);
        }

        [ExcludeFromDocs]
        public static GUIContent IconContent(string name)
        {
            return IconContent(name, null, true);
        }

        internal static GUIContent IconContent(string name, bool logError)
        {
            return IconContent(name, null, logError);
        }

        public static GUIContent IconContent(string name, [DefaultValue("null")] string text)
        {
            return IconContent(name, text, true);
        }

        internal static GUIContent IconContent(string name, [DefaultValue("null")] string text, bool logError)
        {
            GUIContent gc = (GUIContent)s_IconGUIContents[name];
            if (gc != null)
            {
                return gc;
            }

            gc = new GUIContent();

            if (text != null)
            {
                string[] strings = GetNameAndTooltipString(text);
                if (strings[2] != null)
                {
                    gc.tooltip = strings[2];
                }
            }
            gc.image = logError ? LoadIconRequired(name) : LoadIcon(name);

            s_IconGUIContents[name] = gc;
            return gc;
        }

        static GUIContent IconContent(Texture icon, string text)
        {
            GUIContent gc = text != null ? (GUIContent)s_IconGUIContents[text] : null;
            if (gc != null)
            {
                return gc;
            }
            gc = new GUIContent { image = icon };

            if (text != null)
            {
                string[] strings = GetNameAndTooltipString(text);
                if (strings[2] != null)
                {
                    gc.tooltip = strings[2];
                }
                s_IconGUIContents[text] = gc;
            }
            return gc;
        }

        // Is the user currently using the pro skin? (RO)
        public static bool isProSkin => skinIndex == 1;

        internal static void Internal_SwitchSkin()
        {
            skinIndex = 1 - skinIndex;

            // Force EditorPrefs to flush to disk immediately so other processes can see the change
            EditorPrefs.Sync();
        }

        // Return a GUIContent object with the name and icon of an Object.
        public static GUIContent ObjectContent(UnityObject obj, Type type)
        {
            return ObjectContent(obj, type, ReferenceEquals(obj, null) ? EntityId.None : obj.GetEntityId());
        }

        internal static GUIContent ObjectContent(UnityObject obj, Type type, bool showNullIcon)
        {
            return ObjectContent(obj, type, ReferenceEquals(obj, null) ? EntityId.None : obj.GetEntityId(), showNullIcon);
        }

        internal static GUIContent ObjectContent(UnityObject obj, Type type, EntityId instanceID, bool showNullIcon = true)
        {
            if (obj)
            {
                s_ObjectContent.text = GetObjectNameWithInfo(obj);
                // for normal maps, share the decoded, cached icon the Project view uses
                Texture icon = null;
                if (obj is Texture tex && TextureUtil.IsNormalMapUsageMode(TextureUtil.GetUsageMode(tex)))
                    icon = AssetDatabase.GetCachedIcon(AssetDatabase.GetAssetPath(obj));
                s_ObjectContent.image = icon != null ? icon : AssetPreview.GetMiniThumbnail(obj);
            }
            else if (type != null)
            {
                s_ObjectContent.text = GetTypeNameWithInfo(type.Name, instanceID);
                s_ObjectContent.image = showNullIcon ? AssetPreview.GetMiniTypeThumbnail(type) : null;
            }
            else
            {
                s_ObjectContent.text = "<no type>";
                s_ObjectContent.image = null;
            }
            return s_ObjectContent;
        }

        internal static GUIContent ObjectContent(UnityObject obj, Type type, SerializedProperty property, EditorGUI.ObjectFieldValidator validator = null)
        {
            if (validator == null)
                validator = EditorGUI.ValidateObjectFieldAssignment;

            GUIContent temp;

            // If obj or objType are both null, we have to rely on
            // property.objectReferenceStringValue to display None/Missing and the
            // correct type. But if not, EditorGUIUtility.ObjectContent is more reliable.
            // It can take a more specific object type specified as argument into account,
            // and it gets the icon at the same time.
            if (obj == null && type == null && property != null && property.isValid)
            {
                temp = TempContent(property.objectReferenceStringValue);
            }
            else
            {
                // In order for ObjectContext to be able to distinguish between None/Missing,
                // we need to supply an instanceID. For some reason, getting the instanceID
                // from property.objectReferenceValue is not reliable, so we have to
                // explicitly check property.objectReferenceInstanceIDValue if a property exists.
                if (property != null && property.isValid)
                    temp = ObjectContent(obj, type, property.objectReferenceEntityIdValue, false);
                else
                    temp = ObjectContent(obj, type, false);
            }

            if (property != null && property.isValid)
            {
                if (obj != null)
                {
                    UnityObject[] references = { obj };
                    if (EditorSceneManager.preventCrossSceneReferences && EditorGUI.CheckForCrossSceneReferencing(obj, property.serializedObject.targetObject))
                    {
                        if (!EditorApplication.isPlaying)
                            temp = s_SceneMismatch;
                        else
                            temp.text = temp.text + string.Format(" ({0})", EditorGUI.GetGameObjectFromObject(obj).scene.name);
                    }
                    else if (validator(references, type, property, EditorGUI.ObjectFieldValidatorOptions.ExactObjectTypeValidation) == null)
                        temp = s_TypeMismatch;
                }
            }

            return temp;
        }

        internal static GUIContent TempContent(string t)
        {
            s_Text.image = null;
            s_Text.text = t;
            s_Text.tooltip = null;
            return s_Text;
        }

        internal static GUIContent TempContent(string text, string tip)
        {
            s_Text.image = null;
            s_Text.text = text;
            s_Text.tooltip = tip;
            return s_Text;
        }

        internal static GUIContent TempContent(Texture i)
        {
            s_Image.image = i;
            s_Image.text = null;
            s_Image.tooltip = null;
            return s_Image;
        }

        internal static GUIContent TempContent(string t, Texture i)
        {
            s_TextImage.image = i;
            s_TextImage.text = t;
            s_TextImage.tooltip = null;
            return s_TextImage;
        }

        internal static GUIContent[] TempContent(string[] texts)
        {
            GUIContent[] retval = new GUIContent[texts.Length];
            for (int i = 0; i < texts.Length; i++)
                retval[i] = new GUIContent(texts[i]);
            return retval;
        }

        internal static GUIContent[] TempContent(string[] texts, string[] tooltips)
        {
            GUIContent[] retval = new GUIContent[texts.Length];
            for (int i = 0; i < texts.Length; i++)
                retval[i] = new GUIContent(texts[i], tooltips[i]);
            return retval;
        }

        internal static bool HasHolddownKeyModifiers(Event evt)
        {
            return evt.shift | evt.control | evt.alt | evt.command;
        }

        // Gets the key code for the primary keyboard shortcut to trigger a "Rename" command for the current OS
        internal static KeyCode GetDefaultRenameShortcutKeyCode()
        {
            switch (Application.platform)
            {
                case RuntimePlatform.OSXEditor:
                    return KeyCode.Return; // Note: NumpadEnter is also valid, but this method's job is only to return a usable key code
                case RuntimePlatform.WindowsEditor:
                case RuntimePlatform.LinuxEditor:
                    return KeyCode.F2;
                default:
                    return KeyCode.None;
            }
        }

        // Utility to figure out if the user has pressed the default "Rename" shortcut for their OS
        internal static bool IsDefaultRenameEvent(Event evt)
        {
            if (evt.type != EventType.KeyDown)
                return false;

            switch (Application.platform)
            {
                case RuntimePlatform.OSXEditor:
                    return evt.keyCode is KeyCode.KeypadEnter or KeyCode.Return && !HasHolddownKeyModifiers(evt);
                case RuntimePlatform.WindowsEditor:
                case RuntimePlatform.LinuxEditor:
                    return evt.keyCode is KeyCode.F2 && !HasHolddownKeyModifiers(evt);
                default:
                    return false;
            }
        }

        // Utility to generate a Rename command if the user has pressed the default "Rename" shortcut for their OS
        internal static bool HandleDefaultRenameEvent(Event evt, EditorWindow context)
        {
            if (!IsDefaultRenameEvent(evt))
                return false;

            var renameCommandEvent = CommandEvent(EventCommandNames.Rename);
            context.SendEvent(renameCommandEvent);

            return true;
        }

        // Does a given class have per-object thumbnails?
        public static bool HasObjectThumbnail(Type objType)
        {
            return objType != null && (objType.IsSubclassOf(typeof(Texture)) || objType == typeof(Texture) || objType == typeof(Sprite));
        }

        // Get the size that has been set using ::ref::SetIconSize.
        public static Vector2 GetIconSize()
        {
            //FIXME: this is how it really should be, but right now it seems to fail badly (unrelated null ref exceptions and then crash)
            return Internal_GetIconSize();
        }

        internal static Texture2D infoIcon
        {
            get
            {
                if (s_InfoIcon == null)
                    s_InfoIcon = new ScalableGUIContent("console.infoicon.sml");
                return s_InfoIcon.image as Texture2D;
            }
        }
        internal static Texture2D warningIcon
        {
            get
            {
                if (s_WarningIcon == null)
                    s_WarningIcon = new ScalableGUIContent("console.warnicon.sml");
                return s_WarningIcon.image as Texture2D;
            }
        }

        internal static Texture2D errorIcon
        {
            get
            {
                if (s_ErrorIcon == null)
                    s_ErrorIcon = new ScalableGUIContent("console.erroricon.sml");
                return s_ErrorIcon.image as Texture2D;
            }
        }

        internal static Texture2D infoSmallIcon
        {
            get
            {
                if (s_InfoSmallIcon == null)
                    s_InfoSmallIcon = new ScalableGUIContent("console.infoicon.sml");
                return s_InfoSmallIcon.image as Texture2D;
            }
        }
        internal static Texture2D warningSmallIcon
        {
            get
            {
                if (s_WarningSmallIcon == null)
                    s_WarningSmallIcon = new ScalableGUIContent("console.warnicon.sml");
                return s_WarningSmallIcon.image as Texture2D;
            }
        }

        internal static Texture2D errorSmallIcon
        {
            get
            {
                if (s_ErrorSmallIcon == null)
                    s_ErrorSmallIcon = new ScalableGUIContent("console.erroricon.sml");
                return s_ErrorSmallIcon.image as Texture2D;
            }
        }

        [VisibleToOtherModules("UnityEditor.ProjectAuditorModule")]
        internal static Texture2D GetHelpIcon(MessageType type)
        {
            switch (type)
            {
                case MessageType.Info:
                    return infoSmallIcon;
                case MessageType.Warning:
                    return warningSmallIcon;
                case MessageType.Error:
                    return errorSmallIcon;
            }
            return null;
        }

        // An invisible GUIContent that is not the same as GUIContent.none
        internal static GUIContent blankContent { get; } = new GUIContent(" ");

        internal static GUIStyle whiteTextureStyle => s_WhiteTextureStyle ??
        (s_WhiteTextureStyle = new GUIStyle {normal = {background = whiteTexture}});

        internal static GUIStyle GetBasicTextureStyle(Texture2D tex)
        {
            if (s_BasicTextureStyle == null)
                s_BasicTextureStyle = new GUIStyle();

            s_BasicTextureStyle.normal.background = tex;

            return s_BasicTextureStyle;
        }

        internal static void NotifyLanguageChanged(SystemLanguage newLanguage)
        {
            s_TextGUIContents = new Hashtable();
            s_IconGUIContents = new Hashtable();
            L10n.ClearCache();
            EditorUtility.Internal_UpdateMenuTitleForLanguage(newLanguage);
            LocalizationDatabase.currentEditorLanguage = newLanguage;
            EditorTextSettings.UpdateLocalizationFontAsset();
            EditorApplication.RequestRepaintAllViews();
        }

        // Get one of the built-in GUI skins, which can be the game view, inspector or scene view skin as chosen by the parameter.
        public static GUISkin GetBuiltinSkin(EditorSkin skin)
        {
            if (skin < EditorSkin.Game || skin > EditorSkin.Scene)
                throw new ArgumentOutOfRangeException(nameof(skin), skin, null);

            return GUIUtility.GetBuiltinSkin((int)skin);
        }

        // Load a built-in resource that has to be there.
        public static UnityObject LoadRequired(string path)
        {
            var o = Load(path, typeof(UnityObject));
            if (!o)
                Debug.LogError("Unable to find required resource at " + path);
            return o;
        }

        // Load a built-in resource
        public static UnityObject Load(string path)
        {
            return Load(path, typeof(UnityObject));
        }

        [TypeInferenceRule(TypeInferenceRules.TypeReferencedBySecondArgument)]
        private static UnityObject Load(string filename, Type type)
        {
            var asset = EditorResources.Load(filename, type);
            if (asset != null)
                return asset;

            AssetBundle bundle = GetEditorAssetBundle();
            if (bundle == null)
            {
                // If in batch mode, loading any Editor UI items shouldn't be needed
                if (Application.isBatchMode)
                    return null;
                throw new NullReferenceException("Failure to load editor resource asset bundle.");
            }

            asset = bundle.LoadAsset(filename, type);
            if (asset != null)
            {
                asset.hideFlags |= HideFlags.HideAndDontSave;
                return asset;
            }

            return AssetDatabase.LoadAssetAtPath(filename, type);
        }

        public static void PingObject(UnityObject obj)
        {
            if (obj != null)
                PingObject(obj.GetEntityId());
        }

        // Ping an object in a window like clicking it in an inspector
        [Obsolete("PingObject(int) is obsolete. Use PingObject(EntityId) instead.", true)]
        public static void PingObject(int targetInstanceID) => PingObject(EntityId.FromULong((ulong)targetInstanceID));
        public static void PingObject(EntityId targetEntityId)
        {
            if (IsBuiltinResource(AssetDatabase.GetAssetPath(targetEntityId)))
                return;

            var windows = Resources.FindObjectsOfTypeAll<EditorWindow>();
            foreach (var win in windows)
            {
                if (win is IFramableContainer container)
                {
                    container.FrameObject(targetEntityId, true);
                }
            }
        }

        // Same as PingObject, but renamed to avoid ambiguity when calling from native code
        [RequiredByNativeCode]
        private static void PingObjectFromCPP(EntityId targetEntityId)
        {
            PingObject(targetEntityId);
        }

        internal static void MoveFocusAndScroll(bool forward)
        {
            int prev = keyboardControl;
            Internal_MoveKeyboardFocus(forward);
            if (prev != keyboardControl)
                RefreshScrollPosition();
        }

        internal static void RefreshScrollPosition()
        {
            Rect r;

            if (Internal_GetKeyboardRect(keyboardControl, out r))
            {
                GUI.ScrollTo(r);
            }
        }

        internal static void ScrollForTabbing(bool forward)
        {
            Rect r;

            if (Internal_GetKeyboardRect(Internal_GetNextKeyboardControlID(forward), out r))
            {
                GUI.ScrollTo(r);
            }
        }

        internal static void ResetGUIState()
        {
            GUI.skin = null;
            GUI.backgroundColor = GUI.contentColor = Color.white;
            GUI.color = EditorUtility.activePlayModeTint;
            GUI.enabled = true;
            GUI.changed = false;
            ResetPerPassState();
        }

        // The per-pass state not covered by the native GUIState; SavedEditorGUIState snapshots exactly this set.
        internal static void ResetPerPassState()
        {
            EditorGUI.indentLevel = 0;
            EditorGUI.ClearStacks();
            fieldWidth = 0;
            labelWidth = 0;
            currentViewWidth = -1f;

            SetBoldDefaultFont(false);
            UnlockContextWidth();
            EditorGUI.s_AxisSubLabelColorsEnabled = false;
            hierarchyMode = false;
            wideMode = false;
            comparisonViewMode = ComparisonViewMode.None;
            leftMarginCoord = 0;

            //Clear the cache, so it uses the global one
            ScriptAttributeUtility.propertyHandlerCache = null;
        }

        [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
        [Obsolete("RenderGameViewCameras is no longer supported.Consider rendering cameras manually.", true)]
        public static void RenderGameViewCameras(Rect cameraRect, bool gizmos, bool gui) {}

        [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
        [Obsolete("RenderGameViewCameras is no longer supported.Consider rendering cameras manually.", true)]
        public static void RenderGameViewCameras(Rect cameraRect, Rect statsRect, bool gizmos, bool gui) {}

        // Called from C++ GetControlID method when run from the Editor.
        // Editor GUI needs some additional things to happen when calling GetControlID.
        // While this will also be called for runtime code running in Play mode in the Editor,
        // it won't have any effect. EditorGUIUtility.s_LastControlID will be set to the id,
        // but this is only used inside the handling of a single control
        // (see DoPropertyFieldKeyboardHandling).
        // EditorGUI.s_PrefixLabel.text will only be not null when EditorGUI.PrefixLabel
        // has been called without a specified controlID. The control following the PrefixLabel clears this.
        [RequiredByNativeCode]
        internal static void HandleControlID(int id)
        {
            s_LastControlID = id;
            EditorGUI.PrepareCurrentPrefixLabel(s_LastControlID);
        }

        public static bool editingTextField
        {
            get { return EditorGUI.RecycledTextEditor.s_ActuallyEditing; }
            set { EditorGUI.RecycledTextEditor.s_ActuallyEditing = value; }
        }

        internal static bool renameWasCompleted
        {
            get { return EditorGUI.RecycledTextEditor.s_EditingWasCompleted; }
            set { EditorGUI.RecycledTextEditor.s_EditingWasCompleted = value; }
        }

        public static bool textFieldHasSelection
        {
            get { return EditorGUI.s_RecycledEditor.hasSelection || EditorGUI.s_DelayedTextEditor.hasSelection; }
        }

        // hierarchyMode changes how foldouts are drawn so the foldout triangle is drawn to the left,
        // outside the rect of the control, rather than inside the rect.
        // This way the text of the foldout lines up with the labels of other controls.
        // hierarchyMode is primarily enabled for editors in the Inspector.
        [NoAutoStaticsCleanup] // inspector layout mode; reset by Inspector before each editor draw
        public static bool hierarchyMode { get; set; } = false;

        // wideMode is used when the Inspector is wide and uses a more tidy and vertically compact layout for certain controls.
        [NoAutoStaticsCleanup] // inspector layout mode; reset by Inspector before each editor draw
        public static bool wideMode { get; set; } = false;

        internal enum ComparisonViewMode
        {
            None, Original, Modified
        }

        // ComparisonViewMode is used when editors are drawn in the context of showing differences between different objects.
        // Controls that must not be used in this context can be hidden or disabled.
        [NoAutoStaticsCleanup] // per-draw-pass comparison context; reset before each comparison view draw
        private static ComparisonViewMode s_ComparisonViewMode = ComparisonViewMode.None;
        internal static ComparisonViewMode comparisonViewMode
        {
            get { return s_ComparisonViewMode; }
            set { s_ComparisonViewMode = value; }
        }

        [NoAutoStaticsCleanup] // per-draw-pass margin coordinate; set before each draw pass
        private static float s_LeftMarginCoord;
        internal static float leftMarginCoord
        {
            get { return s_LeftMarginCoord; }
            set { s_LeftMarginCoord = value; }
        }

        // Context width is used for calculating the label width for various editor controls.
        // In most cases the top level clip rect is a perfect context width.
        [NoAutoStaticsCleanup] // per-draw-pass layout context stack; LockContextWidth/UnlockContextWidth manage lifetime
        private static Stack<float> s_ContextWidthStack = new Stack<float>(10);

        private static float CalcContextWidth()
        {
            float output = GUIClip.GetTopRect().width;
            // If there's no top clip rect, fallback to using screen width.
            if (output < 1f || output >= 40000)
                output = currentViewWidth;

            return output;
        }

        internal static void LockContextWidth()
        {
            s_ContextWidthStack.Push(CalcContextWidth());
        }

        internal static void UnlockContextWidth()
        {
            if (s_ContextWidthStack.Count > 0)
            {
                s_ContextWidthStack.Pop();
            }
        }

        internal static float contextWidth
        {
            get
            {
                if (s_ContextWidthStack.Count > 0 && s_ContextWidthStack.Peek() > 0f)
                    return s_ContextWidthStack.Peek();

                return CalcContextWidth();
            }
        }

        [NoAutoStaticsCleanup] // per-draw-pass width override; -1 means no override (use default)
        private static float s_OverriddenViewWidth = -1f;
        public static float currentViewWidth
        {
            get
            {
                if (s_OverriddenViewWidth > 0f)
                    return s_OverriddenViewWidth;
                CheckOnGUI();
                return GUIView.current ? GUIView.current.position.width : 0;
            }
            internal set
            {
                s_OverriddenViewWidth = value;
            }
        }

        public static float labelWidth
        {
            get
            {
                if (s_LabelWidth > 0)
                    return s_LabelWidth;

                if (hierarchyMode)
                    return Mathf.Max(Mathf.Ceil(contextWidth * EditorGUI.kLabelWidthRatio) - EditorGUI.kLabelWidthMargin, EditorGUI.kMinLabelWidth);
                return 150;
            }
            set { s_LabelWidth = value; }
        }

        [NoAutoStaticsCleanup] // per-layout field width override; 0 means use default
        private static float s_FieldWidth = 0f;
        public static float fieldWidth
        {
            get
            {
                if (s_FieldWidth > 0)
                    return s_FieldWidth;

                return 50;
            }
            set { s_FieldWidth = value; }
        }

        // Make all ref::EditorGUI look like regular controls.
        private const string k_LookLikeControlsObsoleteMessage = "LookLikeControls and LookLikeInspector modes are deprecated.Use EditorGUIUtility.labelWidth and EditorGUIUtility.fieldWidth to control label and field widths.";
        [Obsolete(k_LookLikeControlsObsoleteMessage, false)]
        public static void LookLikeControls(float _labelWidth, float _fieldWidth)
        {
            fieldWidth = _fieldWidth;
            labelWidth = _labelWidth;
        }

        [ExcludeFromDocs, Obsolete(k_LookLikeControlsObsoleteMessage, false)] public static void LookLikeControls(float _labelWidth) { LookLikeControls(_labelWidth, 0); }
        [ExcludeFromDocs, Obsolete(k_LookLikeControlsObsoleteMessage, false)] public static void LookLikeControls() { LookLikeControls(0, 0); }

        // Make all ::ref::EditorGUI look like simplified outline view controls.
        [Obsolete("LookLikeControls and LookLikeInspector modes are deprecated.", false)]
        public static void LookLikeInspector()
        {
            fieldWidth = 0;
            labelWidth = 0;
        }

        [Obsolete("This field is no longer used by any builtin controls. If passing this field to GetControlID, explicitly use the FocusType enum instead.", false)]
        [NoAutoStaticsCleanup] // obsolete public field; persists its legacy constant value across reload
        public static FocusType native = FocusType.Keyboard;

        internal static void SkinChanged()
        {
            EditorStyles.UpdateSkinCache();
        }

        internal static Rect DragZoneRect(Rect position, bool hasLabel = true)
        {
            return new Rect(position.x, position.y, hasLabel ? labelWidth : 0, position.height);
        }

        internal static void MoveArrayExpandedState(SerializedProperty elements, int oldActiveElement, int newActiveElement)
        {
            SerializedProperty prop1 = elements.GetArrayElementAtIndex(oldActiveElement);
            SerializedProperty prop2;
            int depth;
            List<bool> tempIsExpanded = ListPool<bool>.Get();
            var tempProp = prop1;
            tempIsExpanded.Add(prop1.isExpanded);
            bool clearGradientCache = false;
            int next = (oldActiveElement < newActiveElement) ? 1 : -1;

            for (int i = oldActiveElement + next;
                 (oldActiveElement < newActiveElement) ? i <= newActiveElement : i >= newActiveElement;
                 i += next)
            {
                prop2 = elements.GetArrayElementAtIndex(i);

                var cprop1 = prop1.Copy();
                var cprop2 = prop2.Copy();
                depth = Math.Min(cprop1.depth, cprop2.depth);
                while (cprop1.NextVisible(true) && cprop1.depth > depth && cprop2.NextVisible(true) && cprop2.depth > depth)
                {
                    if (cprop1.hasVisibleChildren && cprop2.hasVisibleChildren)
                    {
                        tempIsExpanded.Add(cprop1.isExpanded);
                        cprop1.isExpanded = cprop2.isExpanded;
                    }
                }

                prop1.isExpanded = prop2.isExpanded;
                if (prop1.propertyType == SerializedPropertyType.Gradient)
                    clearGradientCache = true;
                prop1 = prop2;
            }

            prop1.isExpanded = tempIsExpanded[0];
            depth = Math.Min(prop1.depth, tempProp.depth);
            int k = 1;
            while (prop1.NextVisible(true) && prop1.depth > depth && tempProp.NextVisible(true) && tempProp.depth > depth)
            {
                if (prop1.hasVisibleChildren && tempProp.hasVisibleChildren && tempIsExpanded.Count > k)
                {
                    prop1.isExpanded = tempIsExpanded[k];
                    k++;
                }
            }
            ListPool<bool>.Release(tempIsExpanded);

            if (clearGradientCache)
                GradientPreviewCache.ClearCache();
        }

        internal static void SetBoldDefaultFont(bool isBold)
        {
            int wantsBold = isBold ? 1 : 0;
            if (wantsBold != s_FontIsBold)
            {
                SetDefaultFont(isBold ? EditorStyles.boldFont : EditorStyles.standardFont);
                s_FontIsBold = wantsBold;
            }
        }

        internal static bool GetBoldDefaultFont() { return s_FontIsBold == 1; }

        // Creates an event
        public static Event CommandEvent(string commandName)
        {
            Event e = new Event();
            Internal_SetupEventValues(e);
            e.type = EventType.ExecuteCommand;
            e.commandName = commandName;
            return e;
        }

        // Draw a color swatch.
        public static void DrawColorSwatch(Rect position, Color color)
        {
            DrawColorSwatch(position, color, true);
        }

        internal static void DrawColorSwatch(Rect position, Color color, bool showAlpha)
        {
            DrawColorSwatch(position, -1, color, showAlpha, false);
        }

        internal static void DrawColorSwatch(Rect position, Color color, bool showAlpha, bool hdr)
        {
            DrawColorSwatch(position, -1, color, showAlpha, hdr);
        }

        internal static void DrawColorSwatch(Rect position, int id, Color color, bool showAlpha, bool hdr)
        {
            if (Event.current.type != EventType.Repaint)
                return;

            Event evt = Event.current;
            Color oldColor = GUI.color;
            Color oldBackgroundColor = GUI.backgroundColor;

            float a = GUI.enabled ? 1 : 2;

            Color computedColor = EditorGUI.showMixedValue ? new Color(0.82f, 0.82f, 0.82f, a) * oldColor : new Color(color.r, color.g, color.b, a);
            if (hdr)
                computedColor = computedColor.gamma;

            // Draw background color of the color field
            GUI.backgroundColor = computedColor;
            EditorStyles.colorFieldColorBar.Draw(position, GUIContent.none, id, false, false);

            // Render LDR -> HDR gradients on the sides when having HDR values (to let the user see what the normalized color looks like)
            if (hdr)
            {
                Color32 baseColor;
                float exposure;
                ColorMutator.DecomposeHdrColor(computedColor.linear, out baseColor, out exposure);

                if (!Mathf.Approximately(exposure, 0f))
                {
                    float gradientWidth = position.width / 3f;
                    Rect leftRect = new Rect(position.x, position.y, gradientWidth, position.height);
                    Rect rightRect = new Rect(position.xMax - gradientWidth, position.y, gradientWidth,
                        position.height);

                    Color orgColor = computedColor;
                    GUI.backgroundColor = ((Color)baseColor).gamma;
                    GUIStyle basicStyle = GetBasicTextureStyle(whiteTexture);
                    basicStyle.Draw(leftRect, false, false, false, false);
                    basicStyle.Draw(rightRect, false, false, false, false);
                    GUI.backgroundColor = computedColor;
                    GUI.color = orgColor;

                    basicStyle = GetBasicTextureStyle(ColorPicker.GetGradientTextureWithAlpha0To1());
                    basicStyle.Draw(leftRect, false, false, false, false);
                    basicStyle = GetBasicTextureStyle(ColorPicker.GetGradientTextureWithAlpha1To0());
                    basicStyle.Draw(rightRect, false, false, false, false);
                    GUI.color = oldColor;
                }
            }

            if (!EditorGUI.showMixedValue)
            {
                if (showAlpha)
                {
                    GUI.backgroundColor = new Color(0, 0, 0, a);
                    float alphaHeight = Mathf.Clamp(position.height * (1f/4f), 2, 20);
                    Rect alphaBarRect = new Rect(position.x, position.yMax - alphaHeight, position.width, alphaHeight);
                    EditorStyles.colorFieldFullAlphaBar.Draw(alphaBarRect, false, false, false, false);

                    GUI.backgroundColor = new Color(1, 1, 1, a);
                    alphaBarRect.width *= Mathf.Clamp01(color.a);

                    // Right border radius of the alpha bar is drawn with a different style if alpha is full.
                    if (Mathf.Approximately(color.a, 1f))
                    {
                        EditorStyles.colorFieldFullAlphaBar.Draw(alphaBarRect, false, false, false, false);
                    }
                    else
                    {
                        EditorStyles.colorFieldAlphaBar.Draw(alphaBarRect, false, false, false, false);
                    }
                }
            }
            else
            {
                EditorGUI.BeginHandleMixedValueContentColor();
                EditorStyles.colorFieldAlphaBar.Draw(position, EditorGUI.mixedValueContent, false, false, false, false);
                EditorGUI.EndHandleMixedValueContentColor();
            }

            // Draw outline for ColorField
            GUI.backgroundColor = Color.clear;
            EditorStyles.colorFieldColorBar.Draw(position, GUIContent.none, id, false, position.Contains(evt.mousePosition));

            GUI.color = oldColor;
            GUI.backgroundColor = oldBackgroundColor;

            // HDR label overlay
            if (hdr)
            {
                GUI.Label(new Rect(position.x, position.y, position.width - 3, position.height), "HDR", EditorStyles.centeredGreyMiniLabel);
            }
        }

        internal static void DrawRegionSwatch(Rect position, SerializedProperty property, SerializedProperty property2, Color color, Color bgColor)
        {
            DrawCurveSwatchInternal(position, null, null, property, property2, color, bgColor, false, new Rect(), Color.clear, Color.clear);
        }

        public static void DrawCurveSwatch(Rect position, AnimationCurve curve, SerializedProperty property, Color color, Color bgColor)
        {
            DrawCurveSwatchInternal(position, curve, null, property, null, color, bgColor, false, new Rect(), Color.clear, Color.clear);
        }

        public static void DrawCurveSwatch(Rect position, AnimationCurve curve, SerializedProperty property, Color color, Color bgColor, Color topFillColor, Color bottomFillColor)
        {
            DrawCurveSwatchInternal(position, curve, null, property, null, color, bgColor, false, new Rect(), topFillColor, bottomFillColor);
        }

        // Draw a curve swatch.
        public static void DrawCurveSwatch(Rect position, AnimationCurve curve, SerializedProperty property, Color color, Color bgColor, Color topFillColor, Color bottomFillColor, Rect curveRanges)
        {
            DrawCurveSwatchInternal(position, curve, null, property, null, color, bgColor, true, curveRanges, topFillColor, bottomFillColor);
        }

        public static void DrawCurveSwatch(Rect position, AnimationCurve curve, SerializedProperty property, Color color, Color bgColor, Rect curveRanges)
        {
            DrawCurveSwatchInternal(position, curve, null, property, null, color, bgColor, true, curveRanges, Color.clear, Color.clear);
        }

        // Draw swatch with a filled region between two SerializedProperty curves.
        public static void DrawRegionSwatch(Rect position, SerializedProperty property, SerializedProperty property2, Color color, Color bgColor, Rect curveRanges)
        {
            DrawCurveSwatchInternal(position, null, null, property, property2, color, bgColor, true, curveRanges, Color.clear, Color.clear);
        }

        // Draw swatch with a filled region between two curves.
        public static void DrawRegionSwatch(Rect position, AnimationCurve curve, AnimationCurve curve2, Color color, Color bgColor, Rect curveRanges)
        {
            DrawCurveSwatchInternal(position, curve, curve2, null, null, color, bgColor, true, curveRanges, Color.clear, Color.clear);
        }

        private static void DrawCurveSwatchInternal(Rect position, AnimationCurve curve, AnimationCurve curve2, SerializedProperty property, SerializedProperty property2, Color color, Color bgColor, bool useCurveRanges, Rect curveRanges, Color topFillColor, Color bottomFillColor)
        {
            if (Event.current.type != EventType.Repaint)
                return;

            int previewWidth = (int)position.width;
            int previewHeight = (int)position.height * 2; // Double the texture height for better quality
            if (previewWidth <= 0 || previewHeight <= 0)
                return;
            int maxTextureDim = SystemInfo.maxTextureSize;

            bool stretchX = previewWidth > maxTextureDim;
            bool stretchY = previewHeight > maxTextureDim;
            if (stretchX)
                previewWidth = Mathf.Min(previewWidth, maxTextureDim);
            if (stretchY)
                previewHeight = Mathf.Min(previewHeight, maxTextureDim);

            // Draw background color
            Color oldColor = GUI.color;
            GUI.color = bgColor * EditorUtility.activePlayModeTint;
            GUIStyle gs = whiteTextureStyle;
            gs.Draw(position, false, false, false, false);
            GUI.color = oldColor;

            if (property != null && property.hasMultipleDifferentValues)
            {
                // No obvious way to show that curve field has mixed values so we just draw
                // the same content as for text fields since the user at least know what that means.
                EditorGUI.BeginHandleMixedValueContentColor();
                GUI.Label(position, EditorGUI.mixedValueContent, "PreOverlayLabel");
                EditorGUI.EndHandleMixedValueContentColor();
            }
            else
            {
                Texture2D preview = null;
                if (property != null)
                {
                    if (property2 == null)
                        preview = useCurveRanges ? AnimationCurvePreviewCache.GetPreview(previewWidth, previewHeight, property, color, topFillColor, bottomFillColor, curveRanges) : AnimationCurvePreviewCache.GetPreview(previewWidth, previewHeight, property, color, topFillColor, bottomFillColor);
                    else
                        preview = useCurveRanges ? AnimationCurvePreviewCache.GetPreview(previewWidth, previewHeight, property, property2, color, topFillColor, bottomFillColor, curveRanges) : AnimationCurvePreviewCache.GetPreview(previewWidth, previewHeight, property, property2, color, topFillColor, bottomFillColor);
                }
                else if (curve != null)
                {
                    if (curve2 == null)
                        preview = useCurveRanges ? AnimationCurvePreviewCache.GetPreview(previewWidth, previewHeight, curve, color, topFillColor, bottomFillColor, curveRanges) : AnimationCurvePreviewCache.GetPreview(previewWidth, previewHeight, curve, color, topFillColor, bottomFillColor);
                    else
                        preview = useCurveRanges ? AnimationCurvePreviewCache.GetPreview(previewWidth, previewHeight, curve, curve2, color, topFillColor, bottomFillColor, curveRanges) : AnimationCurvePreviewCache.GetPreview(previewWidth, previewHeight, curve, curve2, color, topFillColor, bottomFillColor);
                }
                gs = GetBasicTextureStyle(preview);

                if (!stretchX && preview)
                    position.width = preview.width;
                if (!stretchY && preview)
                    position.height = preview.height * 0.5f; // Scale down the texture resolution to match the control size

                gs.Draw(position, false, false, false, false);
            }
        }

        // Convert a color from RGB to HSV color space.
        [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
        [Obsolete("EditorGUIUtility.RGBToHSV is obsolete. Use Color.RGBToHSV instead (UnityUpgradable) -> [UnityEngine] UnityEngine.Color.RGBToHSV(*)", true)]
        public static void RGBToHSV(Color rgbColor, out float H, out float S, out float V)
        {
            Color.RGBToHSV(rgbColor, out H, out S, out V);
        }

        [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
        [Obsolete("EditorGUIUtility.HSVToRGB is obsolete. Use Color.HSVToRGB instead (UnityUpgradable) -> [UnityEngine] UnityEngine.Color.HSVToRGB(*)", true)]
        public static Color HSVToRGB(float H, float S, float V)
        {
            return Color.HSVToRGB(H, S, V);
        }

        // Convert a set of HSV values to an RGB Color.
        [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
        [Obsolete("EditorGUIUtility.HSVToRGB is obsolete. Use Color.HSVToRGB instead (UnityUpgradable) -> [UnityEngine] UnityEngine.Color.HSVToRGB(*)", true)]
        public static Color HSVToRGB(float H, float S, float V, bool hdr)
        {
            return Color.HSVToRGB(H, S, V, hdr);
        }

        // Add a custom mouse pointer to a control
        public static void AddCursorRect(Rect position, MouseCursor mouse)
        {
            AddCursorRect(position, mouse, 0);
        }

        public static void AddCursorRect(Rect position, MouseCursor mouse, int controlID)
        {
            if (Event.current.type == EventType.Repaint)
            {
                Rect r = GUIClip.Unclip(position);
                Rect clip = GUIClip.topmostRect;
                Rect clipped = Rect.MinMaxRect(Mathf.Max(r.x, clip.x), Mathf.Max(r.y, clip.y), Mathf.Min(r.xMax, clip.xMax), Mathf.Min(r.yMax, clip.yMax));

                if (clipped.width <= 0 || clipped.height <= 0)
                    return;
                Internal_AddCursorRect(clipped, mouse, controlID);
            }
        }

        internal static Rect HandleHorizontalSplitter(Rect dragRect, float width, float minLeftSide, float minRightSide)
        {
            // Add a cursor rect indicating we can drag this area
            if (Event.current.type == EventType.Repaint)
                AddCursorRect(dragRect, MouseCursor.SplitResizeLeftRight);

            // Drag splitter
            float deltaX = EditorGUI.MouseDeltaReader(dragRect, true).x;
            if (deltaX != 0f)
                dragRect.x += deltaX;
            float newX = Mathf.Clamp(dragRect.x, minLeftSide, width - minRightSide);

            // We might need to move the splitter position if our area/window size has changed
            if (dragRect.x > width - minRightSide)
                newX = width - minRightSide;

            dragRect.x = Mathf.Clamp(newX, minLeftSide, width - minRightSide);
            return dragRect;
        }

        internal static void DrawHorizontalSplitter(Rect dragRect) =>
            DrawHorizontalSplitter(dragRect, dragRect);

        internal static void DrawHorizontalSplitter(Rect dragRect, Rect hoverRect)
        {
            GUIView.current?.MarkHotRegion(GUIClip.UnclipToWindow(hoverRect));

            if (Event.current.type != EventType.Repaint)
                return;
            bool hovered = hoverRect.Contains(Event.current.mousePosition);
            Color tint = hovered ? kSplitDraglineAnchorBackgroundHoverColor : kSplitDraglineAnchorBackgroundColor;
            Color orgColor = GUI.color;
            GUI.color = GUI.color * tint;
            Rect splitterRect = new Rect(dragRect.x - 1, dragRect.y, 1, dragRect.height);
            GUI.DrawTexture(splitterRect, whiteTexture);
            GUI.color = orgColor;
        }

        internal static EventType magnifyGestureEventType => (EventType)1000;
        internal static EventType swipeGestureEventType => (EventType)1001;
        internal static EventType rotateGestureEventType => (EventType)1002;

        public static void ShowObjectPicker<T>(UnityObject obj, bool allowSceneObjects, string searchFilter, int controlID) where T : UnityObject
        {
            Type objType = typeof(T);
            //case 1113046: Delay the show method when it is called while other object picker is closing
            if (Event.current?.commandName == "ObjectSelectorClosed")
                EditorApplication.delayCall += () => SetupObjectSelector(obj, objType, allowSceneObjects, searchFilter, controlID);
            else
                SetupObjectSelector(obj, objType, allowSceneObjects, searchFilter, controlID);
        }

        private static void SetupObjectSelector(UnityObject obj, Type objType, bool allowSceneObjects, string searchFilter, int controlID)
        {
            ObjectSelector.get.Show(obj, objType, null, allowSceneObjects);
            ObjectSelector.get.objectSelectorID = controlID;
            ObjectSelector.get.searchFilter = searchFilter;
        }

        public static UnityObject GetObjectPickerObject()
        {
            return ObjectSelector.GetCurrentObject();
        }

        public static int GetObjectPickerControlID()
        {
            // To avoid creating an `ObjectSelector` instance just to get the control ID,
            // we return 0 directly if `ObjectSelector` is not visible.
            return !ObjectSelector.isVisible ? 0 : ObjectSelector.get.objectSelectorID;
        }

        // Enum for tracking what styles the editor uses
        internal enum EditorLook
        {
            // Hasn't been set
            Uninitialized = 0,
            // Looks like regular controls
            LikeControls = 1,
            // Looks like inspector
            LikeInspector = 2
        }

        static bool IsBuiltinResource(string resPath)
        {
            return string.Equals(resPath, "Library/unity default resources", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(resPath, "Resources/unity_builtin_extra", StringComparison.OrdinalIgnoreCase);
        }
    }

    [NativeHeader("Editor/Src/Utility/EditorGUIUtility.h")]
    [NativeAsStruct]
    [StructLayout(LayoutKind.Sequential)]
    internal class BuiltinResource
    {
        public string m_Name;
        public EntityId m_EntityId;
    }

    internal struct SliderLabels
    {
        public void SetLabels(GUIContent _leftLabel, GUIContent _rightLabel)
        {
            if (Event.current.type == EventType.Repaint)
            {
                leftLabel = _leftLabel;
                rightLabel = _rightLabel;
            }
        }

        public bool HasLabels()
        {
            if (Event.current.type == EventType.Repaint)
            {
                return leftLabel != null && rightLabel != null;
            }
            return false;
        }

        public GUIContent leftLabel;
        public GUIContent rightLabel;
    }

    internal class GUILayoutFadeGroup : GUILayoutGroup
    {
        public float fadeValue;
        public bool wasGUIEnabled;
        public Color guiColor;

        public override void CalcHeight()
        {
            base.CalcHeight();
            minHeight *= fadeValue;
            maxHeight *= fadeValue;
        }
    }
}
