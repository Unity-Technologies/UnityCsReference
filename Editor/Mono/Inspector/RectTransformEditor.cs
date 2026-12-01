// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Unity.Collections;
using UnityEditor.AnimatedValues;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.Pool;
using Unity.Scripting.LifecycleManagement;

namespace UnityEditor
{
    static partial class RectTransformEditorUtility
    {
        const string k_RectTransformWirePrefix = "Scene/RectTransform Wire";
        internal static readonly PrefColor rectTransformWire = new PrefColor(k_RectTransformWirePrefix, 1f, 1f, 1f, 1);

        [NoAutoStaticsCleanup] // Color value-type; recomputed by UpdateColors() in [OnCodeLoaded] Initialize on every code reload.
        internal static Color rectInParentSpaceColor { get; private set; }
        [NoAutoStaticsCleanup] // Color value-type; recomputed by UpdateColors() in [OnCodeLoaded] Initialize on every code reload.
        internal static Color parentColor { get; private set; }
        [NoAutoStaticsCleanup] // Color value-type; recomputed by UpdateColors() in [OnCodeLoaded] Initialize on every code reload.
        internal static Color siblingColor { get; private set; }
        [NoAutoStaticsCleanup] // Color value-type; recomputed by UpdateColors() in [OnCodeLoaded] Initialize on every code reload.
        internal static Color anchorColor { get; private set; }
        [NoAutoStaticsCleanup] // Color value-type; recomputed by UpdateColors() in [OnCodeLoaded] Initialize on every code reload.
        internal static Color anchorLineColor { get; private set; }

        [OnCodeLoaded]
        static void Initialize()
        {
            UpdateColors();
            // [OnCodeLoaded] re-runs on every code reload and PrefSettings.settingChanged
            // (a plain static Action in another area) persists across reload, so unsubscribe
            // first to avoid accumulating duplicate handlers.
            PrefSettings.settingChanged -= OnSettingChanged;
            PrefSettings.settingChanged += OnSettingChanged;
        }

        static void OnSettingChanged(string name, Type type)
        {
            if(name.Equals(k_RectTransformWirePrefix))
                UpdateColors();
        }

        static void UpdateColors()
        {
            rectInParentSpaceColor = new Color(rectTransformWire.Color.r, rectTransformWire.Color.g, rectTransformWire.Color.b, 0.4f);
            parentColor = new Color(rectTransformWire.Color.r, rectTransformWire.Color.g, rectTransformWire.Color.b, 0.6f);
            siblingColor = new Color(rectTransformWire.Color.r, rectTransformWire.Color.g, rectTransformWire.Color.b, 0.2f);
            anchorColor = new Color(rectTransformWire.Color.r, rectTransformWire.Color.g, rectTransformWire.Color.b, 1);
            anchorLineColor = new Color(rectTransformWire.Color.r, rectTransformWire.Color.g, rectTransformWire.Color.b, 0.6f);
        }
    }

    [CustomEditor(typeof(RectTransform))]
    [CanEditMultipleObjects]
    internal class RectTransformEditor : Editor
    {
        // Consts
        // (Some are technically statics, but still have k prefix because they're not meant to be changed.)

        private const string kShowAnchorPropsPrefName = "RectTransformEditor.showAnchorProperties";
        private const string kLockRectPrefName = "RectTransformEditor.lockRect";
        private const float kMaxCameraDistance = 200000f;

        private static readonly Vector2 kShadowOffset = new Vector2(1, -1);
        private static readonly Color kShadowColor = new Color(0, 0, 0, 0.5f);
        private const float kDottedLineSize = 5f;
        private const float kDropdownSize = 49;

        private static readonly Vector3[] s_Corners = new Vector3[4];


        // Statics

        class Styles
        {
            public GUIStyle measuringLabelStyle = "PreOverlayLabel";

            public GUIContent anchorsContent = L10n.TextContent("Anchors", null, null, null);
            public GUIContent anchorMinContent = L10n.TextContent("Min", "The normalized position in the parent rectangle that the lower left corner is anchored to.", null, null);
            public GUIContent anchorMaxContent = L10n.TextContent("Max", "The normalized position in the parent rectangle that the upper right corner is anchored to.", null, null);
            public GUIContent pivotContent = L10n.TextContent("Pivot", "The pivot point specified in normalized values between 0 and 1. The pivot point is the origin of this rectangle. Rotation and scaling are around this point.", null, null);
            public GUIContent transformScaleContent = L10n.TextContent("Scale", "The local scaling of this Game Object relative to the parent. This scales everything including image borders and text.", null, null);
            public GUIContent rawEditContent;
            public GUIContent blueprintContent;

            public Styles()
            {
                rawEditContent = EditorGUIUtility.IconContent(@"RectTransformRaw", "|Raw edit mode. When enabled, editing pivot and anchor values will not counter-adjust the position and size of the rectangle in order to make it stay in place.");
                blueprintContent = EditorGUIUtility.IconContent(@"RectTransformBlueprint", "|Blueprint mode. Edit RectTransforms as if they were not rotated and scaled. This enables snapping too.");
            }
        }
        [NoAutoStaticsCleanup] // Lazy GUIStyle/GUIContent holder; survives reload, re-created on first access if null.
        static Styles s_Styles;
        static Styles styles { get { if (s_Styles == null) { s_Styles = new Styles(); } return s_Styles; } }

        private static readonly int s_FoldoutHash = "Foldout".GetHashCode();
        private static readonly int s_FloatFieldHash = "EditorTextField".GetHashCode();
        private static readonly int s_ParentRectPreviewHandlesHash = "ParentRectPreviewDragHandles".GetHashCode();
        private static readonly GUIContent[] s_XYLabels = {new GUIContent("X"), new GUIContent("Y")};
        private static readonly GUIContent[] s_XYZLabels = {new GUIContent("X"), new GUIContent("Y"), new GUIContent("Z")};
        private static readonly bool[] s_ScaleDisabledMask = new bool[3];

        [NoAutoStaticsCleanup] // Transient drag-interaction state; written at drag start, value-type, safe to persist.
        private static bool s_DragAnchorsTogether;
        [NoAutoStaticsCleanup] // Transient drag-interaction state; written at drag start, value-type, safe to persist.
        private static Vector2 s_StartDragAnchorMin;
        [NoAutoStaticsCleanup] // Transient drag-interaction state; written at drag start, value-type, safe to persist.
        private static Vector2 s_StartDragAnchorMax;

        enum AnchorFusedState { None, All, Horizontal, Vertical }
        [NoAutoStaticsCleanup] // Transient drag-interaction state; enum value-type, safe to persist.
        private static AnchorFusedState s_AnchorFusedState = AnchorFusedState.None;

        // Instance members

        private SerializedProperty m_AnchorMin;
        private SerializedProperty m_AnchorMax;
        private SerializedProperty m_AnchoredPosition;
        private SerializedProperty m_SizeDelta;
        private SerializedProperty m_Pivot;

        private SerializedProperty m_LocalPositionZ;
        private SerializedProperty m_LocalScale;
        private TransformRotationGUI m_RotationGUI;

        private bool m_ShowLayoutOptions = false;
        private bool m_RawEditMode = false;
        private int m_TargetCount = 0;
        private int m_ParentRectsDrawnThisRepaint;

        // The parent rects that share one fade during a single repaint, drawn as a shadow pass and a line pass.
        // It holds only positions and colours, never scene objects, and is reused by later repaints of the same selection.
        class ParentRectGroup
        {
            // Both colours carry the same fade: the line keeps the parent rect tint and the shadow keeps the default shadow colour.
            public Color lineColor;
            public Color shadowColor;
            public readonly List<Vector3> linePoints = new List<Vector3>();
            // Handles.DrawDottedLines draws a whole array, so these match linePoints in length.
            // They are only reallocated when the group's targets change: on a selection change, or when two fades merge or one ends.
            public Vector3[] lineSegments = Array.Empty<Vector3>();
            public Vector3[] shadowSegments = Array.Empty<Vector3>();

            public void Reset(Color color)
            {
                lineColor = color;
                shadowColor = kShadowColor;
                shadowColor.a *= color.a;
                linePoints.Clear();
            }

            public void FillLineSegments()
            {
                lineSegments = GetBufferOfLength(lineSegments, linePoints.Count);
                linePoints.CopyTo(lineSegments);
            }

            public void FillShadowSegments(in HandleUtility.ScreenOffsetProjection shadowOffset)
            {
                shadowSegments = GetBufferOfLength(shadowSegments, linePoints.Count);
                for (int i = 0; i < linePoints.Count; i++)
                    shadowSegments[i] = shadowOffset.Apply(linePoints[i]);
            }

            static Vector3[] GetBufferOfLength(Vector3[] buffer, int length)
            {
                return buffer.Length == length ? buffer : new Vector3[length];
            }
        }

        // With several targets, their parent rects are grouped by fade and drawn together after the last target.
        // The first m_ActiveParentRectGroupCount groups hold this repaint's rects; the rest wait to be reused.
        private readonly List<ParentRectGroup> m_ParentRectGroups = new List<ParentRectGroup>();
        private int m_ActiveParentRectGroupCount;
        ConstrainProportionsTransformScale m_ConstrainProportionsScale;
        private bool isScaleDirty;

        private Dictionary<int, AnimBool> m_KeyboardControlIDs = new Dictionary<int, AnimBool>();
        private AnimatedValues.AnimBool m_ChangingAnchors = new AnimatedValues.AnimBool();
        private AnimatedValues.AnimBool m_ChangingPivot = new AnimatedValues.AnimBool();
        private AnimatedValues.AnimBool m_ChangingWidth = new AnimatedValues.AnimBool();
        private AnimatedValues.AnimBool m_ChangingHeight = new AnimatedValues.AnimBool();
        private AnimatedValues.AnimBool m_ChangingPosX = new AnimatedValues.AnimBool();
        private AnimatedValues.AnimBool m_ChangingPosY = new AnimatedValues.AnimBool();
        private AnimatedValues.AnimBool m_ChangingLeft = new AnimatedValues.AnimBool();
        private AnimatedValues.AnimBool m_ChangingRight = new AnimatedValues.AnimBool();
        private AnimatedValues.AnimBool m_ChangingTop = new AnimatedValues.AnimBool();
        private AnimatedValues.AnimBool m_ChangingBottom = new AnimatedValues.AnimBool();

        private delegate float FloatGetter(RectTransform rectTransform);
        private delegate void FloatSetter(RectTransform rectTransform, float f);

        void OnEnable()
        {
            m_AnchorMin = serializedObject.FindProperty("m_AnchorMin");
            m_AnchorMax = serializedObject.FindProperty("m_AnchorMax");
            m_AnchoredPosition = serializedObject.FindProperty("m_AnchoredPosition");
            m_SizeDelta = serializedObject.FindProperty("m_SizeDelta");
            m_Pivot = serializedObject.FindProperty("m_Pivot");

            m_TargetCount = targets.Length;
            m_LocalPositionZ = serializedObject.FindProperty("m_LocalPosition.z");
            m_LocalScale = serializedObject.FindProperty("m_LocalScale");
            if (m_RotationGUI == null)
                m_RotationGUI = new TransformRotationGUI();
            m_RotationGUI.OnEnable(serializedObject.FindProperty("m_LocalRotation"), L10n.TextContent("Rotation", null, null, null));

            m_ConstrainProportionsScale = new ConstrainProportionsTransformScale(m_LocalScale.vector3Value);

            m_ShowLayoutOptions = EditorPrefs.GetBool(kShowAnchorPropsPrefName, false);
            m_RawEditMode = EditorPrefs.GetBool(kLockRectPrefName, false);

            m_ChangingAnchors.valueChanged.AddListener(RepaintScene);
            m_ChangingPivot.valueChanged.AddListener(RepaintScene);
            m_ChangingWidth.valueChanged.AddListener(RepaintScene);
            m_ChangingHeight.valueChanged.AddListener(RepaintScene);
            m_ChangingPosX.valueChanged.AddListener(RepaintScene);
            m_ChangingPosY.valueChanged.AddListener(RepaintScene);
            m_ChangingLeft.valueChanged.AddListener(RepaintScene);
            m_ChangingRight.valueChanged.AddListener(RepaintScene);
            m_ChangingTop.valueChanged.AddListener(RepaintScene);
            m_ChangingBottom.valueChanged.AddListener(RepaintScene);

            ManipulationToolUtility.handleDragChange += HandleDragChange;
            SceneView.duringSceneGui += DrawAnchorsOnSceneView;
        }

        internal override bool IsEnabled()
        {
            foreach (var rectTransform in targets)
            {
                if (rectTransform != null && PrefabUtility.IsPartOfPrefabAsset(rectTransform))
                    return false;
            }

            return base.IsEnabled();
        }

        void OnDisable()
        {
            ReleaseParentRectGroups();

            m_ChangingAnchors.valueChanged.RemoveListener(RepaintScene);
            m_ChangingPivot.valueChanged.RemoveListener(RepaintScene);
            m_ChangingWidth.valueChanged.RemoveListener(RepaintScene);
            m_ChangingHeight.valueChanged.RemoveListener(RepaintScene);
            m_ChangingPosX.valueChanged.RemoveListener(RepaintScene);
            m_ChangingPosY.valueChanged.RemoveListener(RepaintScene);
            m_ChangingLeft.valueChanged.RemoveListener(RepaintScene);
            m_ChangingRight.valueChanged.RemoveListener(RepaintScene);
            m_ChangingTop.valueChanged.RemoveListener(RepaintScene);
            m_ChangingBottom.valueChanged.RemoveListener(RepaintScene);

            ManipulationToolUtility.handleDragChange -= HandleDragChange;
            SceneView.duringSceneGui -= DrawAnchorsOnSceneView;

            if (m_DropdownWindow != null && m_DropdownWindow.editorWindow != null)
                m_DropdownWindow.editorWindow.Close();
        }

        void HandleDragChange(string handleName, bool dragging)
        {
            AnimatedValues.AnimBool animBool;
            switch (handleName)
            {
                case RectTool.kChangingLeft: animBool = m_ChangingLeft; break;
                case RectTool.kChangingRight: animBool = m_ChangingRight; break;
                case RectTool.kChangingPosY: animBool = m_ChangingPosY; break;
                case RectTool.kChangingWidth: animBool = m_ChangingWidth; break;
                case RectTool.kChangingBottom: animBool = m_ChangingBottom; break;
                case RectTool.kChangingTop: animBool = m_ChangingTop; break;
                case RectTool.kChangingPosX: animBool = m_ChangingPosX; break;
                case RectTool.kChangingHeight: animBool = m_ChangingHeight; break;
                case RectTool.kChangingPivot: animBool = m_ChangingPivot; break;
                default: animBool = null; break;
            }
            if (animBool != null)
                animBool.target = dragging;
        }

        void DrawAnchorsOnSceneView(SceneView sceneView)
        {
            if (!target)
                return;

            if (!sceneView.drawGizmos || !EditorGUIUtility.IsGizmosAllowedForObject(target))
                return;

            if (SceneView.activeEditors.Contains(this) || SceneView.activeEditors.Contains(target))
                return;

            RectTransform rectTransform = target as RectTransform;
            Transform ownSpace = rectTransform.transform;
            Transform parentSpace = ownSpace;
            RectTransform rectTransformParent = null;

            if (ownSpace.parent != null)
            {
                parentSpace = ownSpace.parent;
                rectTransformParent = parentSpace.GetComponent<RectTransform>();
            }

            if (m_TargetCount == 1)
                if (rectTransformParent != null)
                    AllAnchorsSceneGUI(rectTransform, rectTransformParent, parentSpace, ownSpace);
        }

        void SetFadingBasedOnMouseDownUp(ref AnimatedValues.AnimBool animBool, Event eventBefore)
        {
            if (eventBefore.type == EventType.MouseDrag && Event.current.type != EventType.MouseDrag)
                animBool.value = true;
            else if (eventBefore.type == EventType.MouseUp && Event.current.type != EventType.MouseUp)
                animBool.target = false;
        }

        void SetFadingBasedOnControlID(ref AnimatedValues.AnimBool animBool, int id)
        {
            GUIView focusedView = (EditorWindow.focusedWindow == null ? null : EditorWindow.focusedWindow.m_Parent);
            if (GUIUtility.keyboardControl == id && GUIView.current == focusedView)
            {
                animBool.value = true;
                m_KeyboardControlIDs[id] = animBool;
            }
            else if ((GUIUtility.keyboardControl != id || GUIView.current != focusedView) && m_KeyboardControlIDs.ContainsKey(id))
            {
                m_KeyboardControlIDs.Remove(id);
                if (!m_KeyboardControlIDs.ContainsValue(animBool))
                    animBool.target = false;
            }
        }

        void RepaintScene()
        {
            SceneView.RepaintAll();
        }

        private static bool ShouldDoIntSnapping(RectTransform rectTransform)
        {
            Canvas canvas = rectTransform.gameObject.GetComponentInParent<Canvas>();
            return (canvas != null && canvas.renderMode != RenderMode.WorldSpace);
        }

        public override void OnInspectorGUI()
        {
            if (!EditorGUIUtility.wideMode)
            {
                EditorGUIUtility.wideMode = true;
                EditorGUIUtility.labelWidth = EditorGUIUtility.currentViewWidth - 212;
            }

            serializedObject.Update();
            using var axisColors = new EditorGUI.AxisSubLabelColorsScope();

            bool anyDriven = false;
            bool anyDrivenXPositionOrSize = false;
            bool anyDrivenYPositionOrSize = false;
            bool anyWithoutParent = false;
            foreach (RectTransform rectTransform in targets)
            {
                if (rectTransform.drivenByObject != null)
                {
                    anyDriven = true;
                    if ((rectTransform.drivenProperties & (DrivenTransformProperties.AnchoredPositionX | DrivenTransformProperties.SizeDeltaX)) != 0)
                        anyDrivenXPositionOrSize = true;
                    if ((rectTransform.drivenProperties & (DrivenTransformProperties.AnchoredPositionY | DrivenTransformProperties.SizeDeltaY)) != 0)
                        anyDrivenYPositionOrSize = true;
                }

                if ((rectTransform.transform.parent == null || rectTransform.transform.parent.GetComponent<RectTransform>() == null)
                    && (!PrefabUtility.IsPartOfPrefabAsset(rectTransform.gameObject)))
                    anyWithoutParent = true;
            }

            if (anyDriven)
            {
                if (targets.Length == 1)
                    EditorGUILayout.HelpBox("Some values driven by " + (target as RectTransform).drivenByObject.GetType().Name + ".", MessageType.None);
                else
                    EditorGUILayout.HelpBox("Some values in some or all objects are driven.", MessageType.None);
            }

            LayoutDropdownButton(anyWithoutParent);

            // Position and Size Delta
            SmartPositionAndSizeFields(anyWithoutParent, anyDrivenXPositionOrSize, anyDrivenYPositionOrSize);

            // Anchor and pivot fields
            SmartAnchorFields();
            SmartPivotField();

            EditorGUILayout.Space();

            // Rotation
            m_RotationGUI.RotationField(System.Array.Exists(targets, x => ((x as RectTransform).drivenProperties & DrivenTransformProperties.Rotation) != 0));

            // Scale
            s_ScaleDisabledMask[0] = System.Array.Exists(targets, x => ((x as RectTransform).drivenProperties & DrivenTransformProperties.ScaleX) != 0);
            s_ScaleDisabledMask[1] = System.Array.Exists(targets, x => ((x as RectTransform).drivenProperties & DrivenTransformProperties.ScaleY) != 0);
            s_ScaleDisabledMask[2] = System.Array.Exists(targets, x => ((x as RectTransform).drivenProperties & DrivenTransformProperties.ScaleZ) != 0);

            Transform t = target as Transform;
            if (t != null)
            {
                if (m_ConstrainProportionsScale.Initialize(serializedObject.targetObjects) && !Array.TrueForAll(s_ScaleDisabledMask, x => x))
                {
                    //AxisModified values [-1;2] : [none, x, y, z]
                    int axisModified = -1;
                    var mixedFields = ConstrainProportionsTransformScale.GetMixedValueFields(m_LocalScale);
                    Vector3 scale = m_ConstrainProportionsScale.DoGUI(EditorGUILayout.GetControlRect(), styles.transformScaleContent, m_LocalScale.vector3Value, serializedObject.targetObjects, ref axisModified, m_LocalScale);
                    var mixedFieldsAfterGUI = ConstrainProportionsTransformScale.GetMixedValueFields(m_LocalScale);

                    if (scale != m_LocalScale.vector3Value || mixedFields != mixedFieldsAfterGUI)
                    {
                        if (serializedObject.targetObjectsCount > 1)
                        {
                            if (mixedFields != mixedFieldsAfterGUI)
                            {
                                axisModified = -1;
                                for (int i = 0; i < 3; i++)
                                {
                                    if (ConstrainProportionsTransformScale.IsBit(mixedFields, i) && !ConstrainProportionsTransformScale.IsBit(mixedFieldsAfterGUI, i))
                                    {
                                        axisModified = i;
                                        break;
                                    }
                                }
                            }

                            if (axisModified != -1)
                            {
                                isScaleDirty = ConstrainProportionsTransformScale.HandleMultiSelectionScaleChanges(
                                    m_LocalScale.vector3Value, scale,
                                    m_ConstrainProportionsScale.constrainProportionsScale,
                                    serializedObject.targetObjects, ref axisModified);
                            }
                        }

                        if (scale != m_LocalScale.vector3Value)
                            m_LocalScale.vector3Value = scale;
                    }
                }
                else
                {
                    Vector3FieldWithDisabledMash(EditorGUILayout.GetControlRect(), m_LocalScale, styles.transformScaleContent, s_ScaleDisabledMask);
                }
            }

            if (isScaleDirty)
                serializedObject.Update();

            serializedObject.ApplyModifiedProperties();

            if (isScaleDirty)
            {
                isScaleDirty = false;
                OnForceReloadInspector();
            }
        }

        // A Vector3 field where each of the x, y and z elements can be disabled.
        static void Vector3FieldWithDisabledMash(Rect position, SerializedProperty property, GUIContent label, bool[] disabledMask)
        {
            EditorGUI.BeginProperty(position, label, property);

            int id = GUIUtility.GetControlID(s_FoldoutHash, FocusType.Keyboard, position);
            position = EditorGUI.MultiFieldPrefixLabel(position, id, label, 3);
            position.height = EditorGUIUtility.singleLineHeight;
            SerializedProperty cur = property.Copy();
            cur.NextVisible(true);
            EditorGUI.MultiPropertyFieldInternal(position, s_XYZLabels, cur, EditorGUI.PropertyVisibility.OnlyVisible, disabledMask);

            EditorGUI.EndProperty();
        }

        private LayoutDropdownWindow m_DropdownWindow;
        void LayoutDropdownButton(bool anyWithoutParent)
        {
            Rect dropdownPosition = GUILayoutUtility.GetRect(0, 0);
            dropdownPosition.x += 2;
            dropdownPosition.y += 17;
            dropdownPosition.height = kDropdownSize;
            dropdownPosition.width = kDropdownSize;

            using (new EditorGUI.DisabledScope(anyWithoutParent))
            {
                if (EditorGUI.DropdownButton(dropdownPosition, GUIContent.none, FocusType.Passive, "label"))
                {
                    GUIUtility.keyboardControl = 0;
                    m_DropdownWindow = new LayoutDropdownWindow(serializedObject);
                    PopupWindow.Show(dropdownPosition, m_DropdownWindow);
                }
            }

            if (!anyWithoutParent)
            {
                LayoutDropdownWindow.DrawLayoutMode(new RectOffset(7, 7, 7, 7).Remove(dropdownPosition), m_AnchorMin, m_AnchorMax, m_AnchoredPosition, m_SizeDelta);
                LayoutDropdownWindow.DrawLayoutModeHeadersOutsideRect(dropdownPosition, m_AnchorMin, m_AnchorMax, m_AnchoredPosition, m_SizeDelta);
            }
        }

        void SmartPositionAndSizeFields(bool anyWithoutParent, bool anyDrivenX, bool anyDrivenY)
        {
            Rect rect = EditorGUILayout.GetControlRect(true, EditorGUIUtility.singleLineHeight * 4);

            rect.height = EditorGUIUtility.singleLineHeight * 2;
            Rect rect2;

            bool anyStretchX = System.Array.Exists(targets, x => (x as RectTransform).anchorMin.x != (x as RectTransform).anchorMax.x);
            bool anyStretchY = System.Array.Exists(targets, x => (x as RectTransform).anchorMin.y != (x as RectTransform).anchorMax.y);
            bool anyNonStretchX = System.Array.Exists(targets, x => (x as RectTransform).anchorMin.x == (x as RectTransform).anchorMax.x);
            bool anyNonStretchY = System.Array.Exists(targets, x => (x as RectTransform).anchorMin.y == (x as RectTransform).anchorMax.y);

            rect2 = GetColumnRect(rect, 0);
            if (anyNonStretchX || anyWithoutParent || anyDrivenX)
            {
                EditorGUI.BeginProperty(rect2, null, m_AnchoredPosition.FindPropertyRelative("x"));
                FloatFieldLabelAbove(rect2,
                    rectTransform => rectTransform.anchoredPosition.x,
                    (rectTransform, val) => rectTransform.anchoredPosition = new Vector2(val, rectTransform.anchoredPosition.y),
                    DrivenTransformProperties.AnchoredPositionX,
                    L10n.TextContent("Pos X", null, null, null));
                SetFadingBasedOnControlID(ref m_ChangingPosX, EditorGUIUtility.s_LastControlID);
                EditorGUI.EndProperty();
            }
            else
            {
                // Affected by both anchored position and size delta so do property handling for both. (E.g. showing animated value, prefab override etc.)
                EditorGUI.BeginProperty(rect2, null, m_AnchoredPosition.FindPropertyRelative("x"));
                EditorGUI.BeginProperty(rect2, null, m_SizeDelta.FindPropertyRelative("x"));
                FloatFieldLabelAbove(rect2,
                    rectTransform => rectTransform.offsetMin.x,
                    (rectTransform, val) => rectTransform.offsetMin = new Vector2(val, rectTransform.offsetMin.y),
                    DrivenTransformProperties.None,
                    L10n.TextContent("Left", null, null, null));
                SetFadingBasedOnControlID(ref m_ChangingLeft, EditorGUIUtility.s_LastControlID);
                EditorGUI.EndProperty();
                EditorGUI.EndProperty();
            }

            rect2 = GetColumnRect(rect, 1);
            if (anyNonStretchY || anyWithoutParent || anyDrivenY)
            {
                EditorGUI.BeginProperty(rect2, null, m_AnchoredPosition.FindPropertyRelative("y"));
                FloatFieldLabelAbove(rect2,
                    rectTransform => rectTransform.anchoredPosition.y,
                    (rectTransform, val) => rectTransform.anchoredPosition = new Vector2(rectTransform.anchoredPosition.x, val),
                    DrivenTransformProperties.AnchoredPositionY,
                    L10n.TextContent("Pos Y", null, null, null));
                SetFadingBasedOnControlID(ref m_ChangingPosY, EditorGUIUtility.s_LastControlID);
                EditorGUI.EndProperty();
            }
            else
            {
                // Affected by both anchored position and size delta so do property handling for both. (E.g. showing animated value, prefab override etc.)
                EditorGUI.BeginProperty(rect2, null, m_AnchoredPosition.FindPropertyRelative("y"));
                EditorGUI.BeginProperty(rect2, null, m_SizeDelta.FindPropertyRelative("y"));
                FloatFieldLabelAbove(rect2,
                    rectTransform => - rectTransform.offsetMax.y,
                    (rectTransform, val) => rectTransform.offsetMax = new Vector2(rectTransform.offsetMax.x, -val),
                    DrivenTransformProperties.None,
                    L10n.TextContent("Top", null, null, null));
                SetFadingBasedOnControlID(ref m_ChangingTop, EditorGUIUtility.s_LastControlID);
                EditorGUI.EndProperty();
                EditorGUI.EndProperty();
            }

            rect2 = GetColumnRect(rect, 2);
            EditorGUI.BeginProperty(rect2, null, m_LocalPositionZ);
            FloatFieldLabelAbove(rect2,
                rectTransform => rectTransform.transform.localPosition.z,
                (rectTransform, val) => rectTransform.transform.localPosition = new Vector3(rectTransform.transform.localPosition.x, rectTransform.transform.localPosition.y, val),
                DrivenTransformProperties.AnchoredPositionZ,
                L10n.TextContent("Pos Z", null, null, null));
            EditorGUI.EndProperty();

            rect.y += EditorGUIUtility.singleLineHeight * 2;

            rect2 = GetColumnRect(rect, 0);
            if (anyNonStretchX || anyWithoutParent || anyDrivenX)
            {
                EditorGUI.BeginProperty(rect2, null, m_SizeDelta.FindPropertyRelative("x"));
                FloatFieldLabelAbove(rect2,
                    rectTransform => rectTransform.sizeDelta.x,
                    (rectTransform, val) => rectTransform.sizeDelta = new Vector2(val, rectTransform.sizeDelta.y),
                    DrivenTransformProperties.SizeDeltaX,
                    anyStretchX ? L10n.TextContent("W Delta", null, null, null) : L10n.TextContent("Width", null, null, null));
                SetFadingBasedOnControlID(ref m_ChangingWidth, EditorGUIUtility.s_LastControlID);
                EditorGUI.EndProperty();
            }
            else
            {
                // Affected by both anchored position and size delta so do property handling for both. (E.g. showing animated value, prefab override etc.)
                EditorGUI.BeginProperty(rect2, null, m_AnchoredPosition.FindPropertyRelative("x"));
                EditorGUI.BeginProperty(rect2, null, m_SizeDelta.FindPropertyRelative("x"));
                FloatFieldLabelAbove(rect2,
                    rectTransform => - rectTransform.offsetMax.x,
                    (rectTransform, val) => rectTransform.offsetMax = new Vector2(-val, rectTransform.offsetMax.y),
                    DrivenTransformProperties.None,
                    L10n.TextContent("Right", null, null, null));
                SetFadingBasedOnControlID(ref m_ChangingRight, EditorGUIUtility.s_LastControlID);
                EditorGUI.EndProperty();
                EditorGUI.EndProperty();
            }

            rect2 = GetColumnRect(rect, 1);
            if (anyNonStretchY || anyWithoutParent || anyDrivenY)
            {
                EditorGUI.BeginProperty(rect2, null, m_SizeDelta.FindPropertyRelative("y"));
                FloatFieldLabelAbove(rect2,
                    rectTransform => rectTransform.sizeDelta.y,
                    (rectTransform, val) => rectTransform.sizeDelta = new Vector2(rectTransform.sizeDelta.x, val),
                    DrivenTransformProperties.SizeDeltaY,
                    anyStretchY ? L10n.TextContent("H Delta", null, null, null) : L10n.TextContent("Height", null, null, null));
                SetFadingBasedOnControlID(ref m_ChangingHeight, EditorGUIUtility.s_LastControlID);
                EditorGUI.EndProperty();
            }
            else
            {
                // Affected by both anchored position and size delta so do property handling for both. (E.g. showing animated value, prefab override etc.)
                EditorGUI.BeginProperty(rect2, null, m_AnchoredPosition.FindPropertyRelative("y"));
                EditorGUI.BeginProperty(rect2, null, m_SizeDelta.FindPropertyRelative("y"));
                FloatFieldLabelAbove(rect2,
                    rectTransform => rectTransform.offsetMin.y,
                    (rectTransform, val) => rectTransform.offsetMin = new Vector2(rectTransform.offsetMin.x, val),
                    DrivenTransformProperties.None,
                    L10n.TextContent("Bottom", null, null, null));
                SetFadingBasedOnControlID(ref m_ChangingBottom, EditorGUIUtility.s_LastControlID);
                EditorGUI.EndProperty();
                EditorGUI.EndProperty();
            }

            rect2 = rect;
            rect2.height = EditorGUIUtility.singleLineHeight;
            rect2.y += EditorGUIUtility.singleLineHeight;
            rect2.yMin -= 2;
            rect2.xMin = rect2.xMax - 26;
            rect2.x -= rect2.width;
            BlueprintButton(rect2);

            rect2.x += rect2.width;
            RawButton(rect2);
        }

        void SmartAnchorFields()
        {
            Rect anchorRect = EditorGUILayout.GetControlRect(true, EditorGUIUtility.singleLineHeight * (m_ShowLayoutOptions ? 3 : 1));
            anchorRect.height = EditorGUIUtility.singleLineHeight;

            EditorGUI.BeginChangeCheck();
            EditorGUI.BeginProperty(anchorRect, null, m_AnchorMin);
            EditorGUI.BeginProperty(anchorRect, null, m_AnchorMax);
            m_ShowLayoutOptions = EditorGUI.Foldout(anchorRect, m_ShowLayoutOptions, styles.anchorsContent, true);
            EditorGUI.EndProperty();
            EditorGUI.EndProperty();
            if (EditorGUI.EndChangeCheck())
                EditorPrefs.SetBool(kShowAnchorPropsPrefName, m_ShowLayoutOptions);

            if (!m_ShowLayoutOptions)
                return;

            EditorGUI.indentLevel++;

            anchorRect.y += EditorGUIUtility.singleLineHeight;
            Vector2Field(anchorRect,
                rectTransform => rectTransform.anchorMin.x,
                (rectTransform, val) => SetAnchorSmart(rectTransform, val, 0, false, !m_RawEditMode, true),
                rectTransform => rectTransform.anchorMin.y,
                (rectTransform, val) => SetAnchorSmart(rectTransform, val, 1, false, !m_RawEditMode, true),
                DrivenTransformProperties.AnchorMinX,
                DrivenTransformProperties.AnchorMinY,
                m_AnchorMin,
                styles.anchorMinContent);

            EditorGUILayout.Space(EditorGUI.kVerticalSpacingMultiField);

            anchorRect.y += EditorGUIUtility.singleLineHeight + EditorGUI.kVerticalSpacingMultiField;
            Vector2Field(anchorRect,
                rectTransform => rectTransform.anchorMax.x,
                (rectTransform, val) => SetAnchorSmart(rectTransform, val, 0, true, !m_RawEditMode, true),
                rectTransform => rectTransform.anchorMax.y,
                (rectTransform, val) => SetAnchorSmart(rectTransform, val, 1, true, !m_RawEditMode, true),
                DrivenTransformProperties.AnchorMaxX,
                DrivenTransformProperties.AnchorMaxY,
                m_AnchorMax,
                styles.anchorMaxContent);

            EditorGUI.indentLevel--;
        }

        void SmartPivotField()
        {
            Vector2Field(EditorGUILayout.GetControlRect(),
                rectTransform => rectTransform.pivot.x,
                (rectTransform, val) => SetPivotForAxis(rectTransform, val, 0, !m_RawEditMode, false, "Set Pivot X"),
                rectTransform => rectTransform.pivot.y,
                (rectTransform, val) => SetPivotForAxis(rectTransform, val, 1, !m_RawEditMode, false, "Set Pivot Y"),
                DrivenTransformProperties.PivotX,
                DrivenTransformProperties.PivotY,
                m_Pivot,
                styles.pivotContent);
        }

        void RawButton(Rect position)
        {
            EditorGUI.BeginChangeCheck();
            m_RawEditMode = GUI.Toggle(position, m_RawEditMode, styles.rawEditContent, "ButtonRight");
            if (EditorGUI.EndChangeCheck())
                EditorPrefs.SetBool(kLockRectPrefName, m_RawEditMode);
        }

        void BlueprintButton(Rect position)
        {
            EditorGUI.BeginChangeCheck();
            bool newValue = GUI.Toggle(position, Tools.rectBlueprintMode, styles.blueprintContent, "ButtonLeft");
            if (EditorGUI.EndChangeCheck())
            {
                Tools.rectBlueprintMode = newValue;
                Tools.RepaintAllToolViews();
            }
        }

        void FloatFieldLabelAbove(Rect position, FloatGetter getter, FloatSetter setter, DrivenTransformProperties driven, GUIContent label)
        {
            using (new EditorGUI.DisabledScope(System.Array.Exists(targets, x => ((x as RectTransform).drivenProperties & driven) != 0)))
            {
                float value = getter(target as RectTransform);
#pragma warning disable UAC2001 // Avoid Linq
                EditorGUI.showMixedValue = targets.Select(x => getter(x as RectTransform)).DistinctCountGreaterThan(1);
#pragma warning restore UAC2001

                EditorGUI.BeginChangeCheck();

                int id = GUIUtility.GetControlID(s_FloatFieldHash, FocusType.Keyboard, position);
                Rect positionLabel = new Rect(position.x, position.y, position.width, EditorGUIUtility.singleLineHeight);
                Rect positionField = new Rect(position.x, position.y + EditorGUIUtility.singleLineHeight, position.width, EditorGUIUtility.singleLineHeight);
                EditorGUI.HandlePrefixLabel(position, positionLabel, label, id);
                float newValue = EditorGUI.DoFloatField(EditorGUI.s_DelayedTextEditor, positionField, positionLabel, id, value, EditorGUI.kFloatFieldFormatString, EditorStyles.textField, true);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObjects(targets, "Modified RectTransform Values");
                    foreach (RectTransform tr in targets)
                        setter(tr, newValue);
                }
            }
        }

        void Vector2Field(Rect position,
            FloatGetter xGetter, FloatSetter xSetter,
            FloatGetter yGetter, FloatSetter ySetter,
            DrivenTransformProperties xDriven, DrivenTransformProperties yDriven,
            SerializedProperty vec2Property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, vec2Property);

            SerializedProperty xProperty = vec2Property.FindPropertyRelative("x");
            SerializedProperty yProperty = vec2Property.FindPropertyRelative("y");

            int id = GUIUtility.GetControlID(label.GetHashCode(), FocusType.Keyboard, position);
            EditorGUI.PrefixLabel(position, id, label);
            float t = EditorGUIUtility.labelWidth;
            int l = EditorGUI.indentLevel;
            Rect r0 = GetColumnRect(position, 0);
            Rect r1 = GetColumnRect(position, 1);
            EditorGUIUtility.labelWidth = EditorGUI.CalcPrefixLabelWidth(s_XYLabels[0]);
            EditorGUI.indentLevel = 0;

            EditorGUI.BeginProperty(r0, s_XYLabels[0], xProperty);
            FloatField(r0, xGetter, xSetter, xDriven, s_XYLabels[0]);
            EditorGUI.EndProperty();

            EditorGUI.BeginProperty(r0, s_XYLabels[1], yProperty);
            FloatField(r1, yGetter, ySetter, yDriven, s_XYLabels[1]);
            EditorGUI.EndProperty();

            EditorGUIUtility.labelWidth = t;
            EditorGUI.indentLevel = l;

            EditorGUI.EndProperty();
        }

        void FloatField(Rect position, FloatGetter getter, FloatSetter setter, DrivenTransformProperties driven, GUIContent label)
        {
            using (new EditorGUI.DisabledScope(System.Array.Exists(targets, x => ((x as RectTransform).drivenProperties & driven) != 0)))
            {
                float value = getter(target as RectTransform);
#pragma warning disable UAC2001 // Avoid Linq
                EditorGUI.showMixedValue = targets.Select(x => getter(x as RectTransform)).DistinctCountGreaterThan(1);
#pragma warning restore UAC2001

                EditorGUI.BeginChangeCheck();
                float newValue = EditorGUI.FloatField(position, label, value);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObjects(targets, "Modified RectTransform Values");
                    foreach (RectTransform tr in targets)
                        setter(tr, newValue);
                }
            }
        }

        Rect GetColumnRect(Rect totalRect, int column)
        {
            totalRect.xMin += EditorGUIUtility.labelWidth - 1;
            Rect rect = totalRect;
            rect.xMin += (totalRect.width - 4) * (column / 3f) + column * 2;
            rect.width = (totalRect.width - 4) / 3f;
            return rect;
        }

        static void GetRectCorners(Rect rect, Transform space, out Vector3 p0, out Vector3 p1, out Vector3 p2, out Vector3 p3)
        {
            p0 = space.TransformPoint(new Vector2(rect.x, rect.y));
            p1 = space.TransformPoint(new Vector2(rect.x, rect.yMax));
            p2 = space.TransformPoint(new Vector2(rect.xMax, rect.yMax));
            p3 = space.TransformPoint(new Vector2(rect.xMax, rect.y));
        }

        void DrawRect(Rect rect, Transform space, bool dotted)
        {
            GetRectCorners(rect, space, out Vector3 p0, out Vector3 p1, out Vector3 p2, out Vector3 p3);
            if (!dotted)
            {
                Handles.DrawLine(p0, p1);
                Handles.DrawLine(p1, p2);
                Handles.DrawLine(p2, p3);
                Handles.DrawLine(p3, p0);
            }
            else
            {
                RectHandles.DrawDottedLineWithShadow(kShadowColor, kShadowOffset, p0, p1, kDottedLineSize);
                RectHandles.DrawDottedLineWithShadow(kShadowColor, kShadowOffset, p1, p2, kDottedLineSize);
                RectHandles.DrawDottedLineWithShadow(kShadowColor, kShadowOffset, p2, p3, kDottedLineSize);
                RectHandles.DrawDottedLineWithShadow(kShadowColor, kShadowOffset, p3, p0, kDottedLineSize);
            }
        }

        // Parent rects drawn for this editor's targets during the most recent Scene view repaint.
        internal int parentRectsDrawnInLastRepaint { get; private set; }

        // The Scene view calls this once per target, so per-repaint work starts at the first target and ends at the last.
        // m_TargetCount is the number of targets the Scene view iterates; it is set in OnEnable, which runs whenever the selection changes.
        void OnSceneGUI()
        {
            bool isRepaint = Event.current.type == EventType.Repaint;
            if (isRepaint && referenceTargetIndex == 0)
                BeginParentRectRepaint();

            TargetSceneGUI();

            if (isRepaint && referenceTargetIndex == m_TargetCount - 1)
                EndParentRectRepaint();
        }

        void BeginParentRectRepaint()
        {
            m_ParentRectsDrawnThisRepaint = 0;
            m_ActiveParentRectGroupCount = 0;
        }

        void EndParentRectRepaint()
        {
            DrawParentRectGroups();
            m_ActiveParentRectGroupCount = 0;
            parentRectsDrawnInLastRepaint = m_ParentRectsDrawnThisRepaint;
        }

        // The rect in parent space fades in while anchors or the pivot change, and while position or size change when anchors stretch.
        float GetParentRectAlpha(RectTransform rectTransform)
        {
            float alpha = Mathf.Max(m_ChangingAnchors.faded, m_ChangingPivot.faded);
            if (rectTransform.anchorMin != rectTransform.anchorMax)
            {
                // Two values at a time, because Mathf.Max with more allocates an array for every target on every repaint.
                alpha = Mathf.Max(alpha, Mathf.Max(m_ChangingPosX.faded, m_ChangingPosY.faded));
                alpha = Mathf.Max(alpha, Mathf.Max(m_ChangingLeft.faded, m_ChangingRight.faded));
                alpha = Mathf.Max(alpha, Mathf.Max(m_ChangingTop.faded, m_ChangingBottom.faded));
            }
            return alpha;
        }

        // A single target draws its rect straight away; several targets group theirs for the last target to draw.
        void DrawOrGroupParentRect(Rect rectInParentSpace, Transform parentSpace, Color color)
        {
            if (!(color.a > 0f))
                return;

            bool isRepaint = Event.current.type == EventType.Repaint;
            if (m_TargetCount == 1)
            {
                DrawRect(rectInParentSpace, parentSpace, true);
                if (isRepaint && Camera.current != null)
                    m_ParentRectsDrawnThisRepaint++;
            }
            else if (isRepaint)
            {
                GetRectCorners(rectInParentSpace, parentSpace, out Vector3 p0, out Vector3 p1, out Vector3 p2, out Vector3 p3);
                AppendRectEdges(FindOrAddParentRectGroup(color).linePoints, p0, p1, p2, p3);
            }
        }

        // The fade changes the colour every repaint, so groups are reused by position rather than matched by colour.
        ParentRectGroup FindOrAddParentRectGroup(Color color)
        {
            for (int i = 0; i < m_ActiveParentRectGroupCount; i++)
            {
                if (m_ParentRectGroups[i].lineColor == color)
                    return m_ParentRectGroups[i];
            }

            if (m_ActiveParentRectGroupCount == m_ParentRectGroups.Count)
                m_ParentRectGroups.Add(new ParentRectGroup());

            var group = m_ParentRectGroups[m_ActiveParentRectGroupCount++];
            group.Reset(color);
            return group;
        }

        static void AppendRectEdges(List<Vector3> linePoints, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3)
        {
            linePoints.Add(p0);
            linePoints.Add(p1);
            linePoints.Add(p1);
            linePoints.Add(p2);
            linePoints.Add(p2);
            linePoints.Add(p3);
            linePoints.Add(p3);
            linePoints.Add(p0);
        }

        // Draws each group with one dotted line call for its shadows and one for its lines.
        void DrawParentRectGroups()
        {
            Camera camera = Camera.current;
            if (camera == null || m_ActiveParentRectGroupCount == 0)
                return;

            Color previousColor = Handles.color;
            var shadowOffset = new HandleUtility.ScreenOffsetProjection(camera, kShadowOffset);

            // Shadows go first so that no rect's line is covered by another rect's shadow.
            for (int i = 0; i < m_ActiveParentRectGroupCount; i++)
            {
                var group = m_ParentRectGroups[i];
                group.FillShadowSegments(shadowOffset);
                Handles.color = group.shadowColor;
                Handles.DrawDottedLines(group.shadowSegments, kDottedLineSize);
            }

            for (int i = 0; i < m_ActiveParentRectGroupCount; i++)
            {
                var group = m_ParentRectGroups[i];
                group.FillLineSegments();
                Handles.color = group.lineColor;
                Handles.DrawDottedLines(group.lineSegments, kDottedLineSize);
                m_ParentRectsDrawnThisRepaint += group.linePoints.Count / 8;
            }

            Handles.color = previousColor;
        }

        // Frees the groups and their buffers; called when the selection changes, after which their lengths no longer fit.
        void ReleaseParentRectGroups()
        {
            m_ParentRectGroups.Clear();
            m_ActiveParentRectGroupCount = 0;
        }

        void TargetSceneGUI()
        {
            if (!target)
                return;
            RectTransform rectTransform = target as RectTransform;

            // UUM-132309 - Avoid drawing labels and dotted lines with shadows when the camera is too far
            if (SceneView.currentDrawingSceneView.cameraDistance > kMaxCameraDistance)
                return;

            Rect rectInOwnSpace = rectTransform.rect;
            Rect rectInUserSpace = rectInOwnSpace;
            Rect rectInParentSpace = rectInOwnSpace;
            Transform ownSpace = rectTransform.transform;
            Transform userSpace = ownSpace;
            Transform parentSpace = ownSpace;
            RectTransform rectTransformParent = null;
            if (ownSpace.parent != null)
            {
                parentSpace = ownSpace.parent;
                rectInParentSpace.x += ownSpace.localPosition.x;
                rectInParentSpace.y += ownSpace.localPosition.y;

                rectTransformParent = parentSpace.GetComponent<RectTransform>();
            }

            if (Tools.rectBlueprintMode)
            {
                userSpace = parentSpace;
                rectInUserSpace = rectInParentSpace;
            }

            // Show unrotated/unscaled rect if moving anchor/pivot, or moving or resizing with stretched anchors
            Color rectInParentSpaceColor = RectTransformEditorUtility.rectInParentSpaceColor;
            rectInParentSpaceColor.a *= GetParentRectAlpha(rectTransform);
            Handles.color = rectInParentSpaceColor;
            DrawOrGroupParentRect(rectInParentSpace, parentSpace, rectInParentSpaceColor);

            if (m_TargetCount == 1)
            {
                RectTransformSnapping.OnGUI();

                if (rectTransformParent != null)
                    AllAnchorsSceneGUI(rectTransform, rectTransformParent, parentSpace, ownSpace);

                DrawSizes(rectInUserSpace, userSpace, rectInParentSpace, parentSpace, rectTransform, rectTransformParent);

                RectTransformSnapping.DrawGuides();

                if (Tools.current == Tool.Rect)
                    ParentRectPreviewDragHandles(rectTransformParent, parentSpace);
            }
        }

        void ParentRectPreviewDragHandles(RectTransform rectTransform, Transform space)
        {
            if (rectTransform == null)
                return;

            float size = 0.05f * HandleUtility.GetHandleSize(space.position);
            Rect rect = rectTransform.rect;
            for (int xHandle = 0; xHandle <= 2; xHandle++)
            {
                for (int yHandle = 0; yHandle <= 2; yHandle++)
                {
                    // Exactly one of the axes should be 1
                    if ((xHandle == 1) == (yHandle == 1))
                        continue;

                    Vector3 curPos = Vector2.zero;
                    for (int axis = 0; axis < 2; axis++)
                        curPos[axis] = Mathf.Lerp(rect.min[axis], rect.max[axis], (axis == 0 ? xHandle : yHandle) * 0.5f);
                    curPos = space.TransformPoint(curPos);

                    int id = GUIUtility.GetControlID(s_ParentRectPreviewHandlesHash, FocusType.Passive);

                    Vector3 sideDir = (xHandle == 1 ? space.right * rect.width : space.up * rect.height);
                    Vector3 slideDir = (xHandle == 1 ? space.up : space.right);

                    // could happen if rectTransform.rect.{width,height} == 0
                    if (sideDir == Vector3.zero)
                        continue;

                    EditorGUI.BeginChangeCheck();
                    Vector3 newPos = RectHandles.SideSlider(id, curPos, sideDir, slideDir, size, null, Vector2.zero, -3);
                    if (EditorGUI.EndChangeCheck())
                    {
                        Vector2 curPosInSpace = space.InverseTransformPoint(curPos);
                        Vector2 newPosInSpace = space.InverseTransformPoint(newPos);
                        Rect newRect = rect;
                        Vector2 offset = newPosInSpace - curPosInSpace;
                        if (xHandle == 0)
                            newRect.min = new Vector2(newRect.min.x + offset.x, newRect.min.y);
                        if (xHandle == 2)
                            newRect.max = new Vector2(newRect.max.x + offset.x, newRect.max.y);
                        if (yHandle == 0)
                            newRect.min = new Vector2(newRect.min.x, newRect.min.y + offset.y);
                        if (yHandle == 2)
                            newRect.max = new Vector2(newRect.max.x, newRect.max.y + offset.y);
                        SetTemporaryRect(rectTransform, newRect, id);
                    }

                    if (EditorGUIUtility.hotControl == id)
                    {
                        Handles.BeginGUI();
                        EditorGUI.DropShadowLabel(new Rect(Event.current.mousePosition.x, Event.current.mousePosition.y, 60, 16), "Preview");
                        Handles.EndGUI();
                    }
                }
            }
        }

        [NoAutoStaticsCleanup] // Transient parent-drag preview state; value-type, reset when the drag ends.
        private static float s_ParentDragTime = 0;
        [NoAutoStaticsCleanup] // Transient parent-drag preview state; value-type, reset when the drag ends.
        private static float s_ParentDragId = 0;
        [NoAutoStaticsCleanup] // Transient parent-drag preview state; value-type, reset when the drag ends.
        private static Rect s_ParentDragOrigRect = new Rect();
        [NoAutoStaticsCleanup] // Transient parent-drag preview state; value-type, reset when the drag ends.
        private static Rect s_ParentDragPreviewRect = new Rect();
        [NoAutoStaticsCleanup] // Transient parent-drag preview state; nulled when the drag ends, built-in RectTransform (not user code).
        private static RectTransform s_ParentDragRectTransform = null;
        void SetTemporaryRect(RectTransform rectTransform, Rect rect, int id)
        {
            if (s_ParentDragRectTransform == null)
            {
                s_ParentDragRectTransform = rectTransform;
                s_ParentDragOrigRect = rectTransform.rect;
                s_ParentDragId = id;
            }
            else if (s_ParentDragRectTransform != rectTransform)
            {
                return;
            }

            s_ParentDragPreviewRect = rect;
            s_ParentDragTime = Time.realtimeSinceStartup;

            InternalEditorUtility.SetRectTransformTemporaryRect(rectTransform, rect);

            // Remove if it was already added so it's not added more than once.
            EditorApplication.update -= UpdateTemporaryRect;
            EditorApplication.update += UpdateTemporaryRect;
        }

        void UpdateTemporaryRect()
        {
            if (s_ParentDragRectTransform == null)
                return;

            if (EditorGUIUtility.hotControl == s_ParentDragId)
            {
                s_ParentDragTime = Time.realtimeSinceStartup;
                Canvas.ForceUpdateCanvases();
                PlayModeView.RepaintAll();
                return;
            }

            float elapsed = Time.realtimeSinceStartup - s_ParentDragTime;
            float lerp = Mathf.Clamp01(1 - elapsed * 8);
            if (lerp > 0)
            {
                Rect r = new Rect();
                r.position = Vector2.Lerp(s_ParentDragOrigRect.position, s_ParentDragPreviewRect.position, lerp);
                r.size = Vector2.Lerp(s_ParentDragOrigRect.size, s_ParentDragPreviewRect.size, lerp);
                InternalEditorUtility.SetRectTransformTemporaryRect(s_ParentDragRectTransform, r);
            }
            else
            {
                InternalEditorUtility.SetRectTransformTemporaryRect(s_ParentDragRectTransform, new Rect());
                EditorApplication.update -= UpdateTemporaryRect;
                s_ParentDragRectTransform = null;
            }
            Canvas.ForceUpdateCanvases();
            SceneView.RepaintAll();
            PlayModeView.RepaintAll();
        }

        void AllAnchorsSceneGUI(RectTransform rectTransform, RectTransform rectTransformParent, Transform parentSpace, Transform transform)
        {
            Handles.color = RectTransformEditorUtility.parentColor;
            // Draw parent rect
            DrawRect(rectTransformParent.rect, parentSpace, false);

            // Draw sibling rects and anchors
            Handles.color = RectTransformEditorUtility.siblingColor;
            foreach (Transform tr in parentSpace)
            {
                if (!tr.gameObject.activeInHierarchy)
                    continue;
                RectTransform sibling = tr.GetComponent<RectTransform>();
                if (sibling)
                {
                    Rect siblingRect = sibling.rect;
                    siblingRect.x += sibling.transform.localPosition.x;
                    siblingRect.y += sibling.transform.localPosition.y;
                    DrawRect(sibling.rect, sibling, false);
                    if (sibling != transform)
                        AnchorsSceneGUI(sibling, rectTransformParent, parentSpace, false);
                }
            }

            // Draw anchors for RectTransform itself
            Handles.color = RectTransformEditorUtility.anchorColor;
            AnchorsSceneGUI(rectTransform, rectTransformParent, parentSpace, true);
        }

        Vector3 GetAnchorLocal(RectTransform rectTransformParent, Vector2 anchor)
        {
            return NormalizedToPointUnclamped(rectTransformParent.rect, anchor);
        }

        static Vector2 NormalizedToPointUnclamped(Rect rectangle, Vector2 normalizedRectCoordinates)
        {
            return new Vector2(
                Mathf.LerpUnclamped(rectangle.x, rectangle.xMax, normalizedRectCoordinates.x),
                Mathf.LerpUnclamped(rectangle.y, rectangle.yMax, normalizedRectCoordinates.y)
            );
        }

        static bool AnchorAllowedOutsideParent(int axis, int minmax)
        {
            // Allow dragging outside if action key is held down (same key that disables snapping).
            // Also allow when not dragging at all - for e.g. typing values into the Inspector.
            if (EditorGUI.actionKey || EditorGUIUtility.hotControl == 0)
                return true;
            // Also allow if drag started outside of range to begin with.
            float value = (minmax == 0 ? s_StartDragAnchorMin[axis] : s_StartDragAnchorMax[axis]);
            return (value < -0.001f || value > 1.001f);
        }

        void AnchorsSceneGUI(RectTransform rectTransform, RectTransform rectTransformParent, Transform parentSpace, bool interactive)
        {
            if (Event.current.type == EventType.MouseDown)
            {
                s_AnchorFusedState = AnchorFusedState.None;
                if (rectTransform.anchorMin == rectTransform.anchorMax)
                    s_AnchorFusedState = AnchorFusedState.All;
                else if (rectTransform.anchorMin.x == rectTransform.anchorMax.x)
                    s_AnchorFusedState = AnchorFusedState.Horizontal;
                else if (rectTransform.anchorMin.y == rectTransform.anchorMax.y)
                    s_AnchorFusedState = AnchorFusedState.Vertical;
            }

            // Handles for the four corners
            AnchorSceneGUI(rectTransform, rectTransformParent, parentSpace, interactive, 0, 0, GUIUtility.GetControlID(FocusType.Passive));
            AnchorSceneGUI(rectTransform, rectTransformParent, parentSpace, interactive, 0, 1, GUIUtility.GetControlID(FocusType.Passive));
            AnchorSceneGUI(rectTransform, rectTransformParent, parentSpace, interactive, 1, 0, GUIUtility.GetControlID(FocusType.Passive));
            AnchorSceneGUI(rectTransform, rectTransformParent, parentSpace, interactive, 1, 1, GUIUtility.GetControlID(FocusType.Passive));

            if (!interactive)
                return;

            // Aditional handles for dragging multiple of the corners simultaneously.
            // These are not drawn, so don't need to be done for non-interactive handles.

            // Get all ids always, regardless of whether the handles are done or not,
            // to prevent id mismatch issues.
            int idAll = GUIUtility.GetControlID(FocusType.Passive);
            int idH1 = GUIUtility.GetControlID(FocusType.Passive);
            int idH2 = GUIUtility.GetControlID(FocusType.Passive);
            int idV1 = GUIUtility.GetControlID(FocusType.Passive);
            int idV2 = GUIUtility.GetControlID(FocusType.Passive);

            if (s_AnchorFusedState == AnchorFusedState.All)
            {
                AnchorSceneGUI(rectTransform, rectTransformParent, parentSpace, interactive, 2, 2, idAll);
            }
            if (s_AnchorFusedState == AnchorFusedState.Horizontal)
            {
                AnchorSceneGUI(rectTransform, rectTransformParent, parentSpace, interactive, 2, 0, idH1);
                AnchorSceneGUI(rectTransform, rectTransformParent, parentSpace, interactive, 2, 1, idH2);
            }
            if (s_AnchorFusedState == AnchorFusedState.Vertical)
            {
                AnchorSceneGUI(rectTransform, rectTransformParent, parentSpace, interactive, 0, 2, idV1);
                AnchorSceneGUI(rectTransform, rectTransformParent, parentSpace, interactive, 1, 2, idV2);
            }
        }

        // Minmax here means: 0 = min, 1 = max, 2 = both at once
        void AnchorSceneGUI(RectTransform rectTransform, RectTransform rectTransformParent, Transform parentSpace, bool interactive, int minmaxX, int minmaxY, int id)
        {
            Vector3 curPos = new Vector2();
            curPos.x = (minmaxX == 0 ? rectTransform.anchorMin.x : rectTransform.anchorMax.x);
            curPos.y = (minmaxY == 0 ? rectTransform.anchorMin.y : rectTransform.anchorMax.y);
            curPos = GetAnchorLocal(rectTransformParent, curPos);
            curPos = parentSpace.TransformPoint(curPos);

            float size = 0.05f * HandleUtility.GetHandleSize(curPos);

            if (minmaxX < 2)
                curPos += parentSpace.right * size * (minmaxX * 2 - 1);
            if (minmaxY < 2)
                curPos += parentSpace.up * size * (minmaxY * 2 - 1);

            if (minmaxX < 2 && minmaxY < 2)
                DrawAnchor(curPos, parentSpace.right * size * 2 * (minmaxX * 2 - 1), parentSpace.up * size * 2 * (minmaxY * 2 - 1));

            if (!interactive)
                return;

            Event evtCopy = new Event(Event.current);

            EditorGUI.BeginChangeCheck();
            Vector3 newPos = Handles.Slider2D(id, curPos, parentSpace.forward, parentSpace.right, parentSpace.up, size, (Handles.CapFunction)null, Vector2.zero);

            if (evtCopy.type == EventType.MouseDown && GUIUtility.hotControl == id)
            {
                s_DragAnchorsTogether = EditorGUI.actionKey;
                s_StartDragAnchorMin = rectTransform.anchorMin;
                s_StartDragAnchorMax = rectTransform.anchorMax;
                RectTransformSnapping.CalculateAnchorSnapValues(parentSpace, rectTransform.transform, rectTransform, minmaxX, minmaxY);
            }

            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(rectTransform, "Move Rectangle Anchors");
                Vector2 offset = parentSpace.InverseTransformVector(newPos - curPos);
                for (int axis = 0; axis <= 1; axis++)
                {
                    offset[axis] /= rectTransformParent.rect.size[axis];

                    int minmaxForAxis = (axis == 0 ? minmaxX : minmaxY);
                    bool isMax = (minmaxForAxis == 1);
                    float old = isMax ? rectTransform.anchorMax[axis] : rectTransform.anchorMin[axis];
                    float newValue = old + offset[axis];

                    // Constraint to valid values
                    float snappedValue = newValue;
                    if (!AnchorAllowedOutsideParent(axis, minmaxForAxis))
                        snappedValue = Mathf.Clamp01(snappedValue);
                    if (minmaxForAxis == 0)
                        snappedValue = Mathf.Min(snappedValue, rectTransform.anchorMax[axis]);
                    if (minmaxForAxis == 1)
                        snappedValue = Mathf.Max(snappedValue, rectTransform.anchorMin[axis]);

                    // Snap to sibling anchors
                    float snapSize = HandleUtility.GetHandleSize(newPos) * RectTransformSnapping.kSnapThreshold / rectTransformParent.rect.size[axis];
                    snapSize *= parentSpace.InverseTransformVector(axis == 0 ? Vector3.right : Vector3.up)[axis];
                    snappedValue = RectTransformSnapping.SnapToGuides(snappedValue, snapSize, axis);

                    bool snap = snappedValue != newValue;
                    newValue = snappedValue;

                    if (minmaxForAxis == 2)
                    {
                        SetAnchorSmart(rectTransform, newValue, axis, false, !evtCopy.shift, snap, false, s_DragAnchorsTogether);
                        SetAnchorSmart(rectTransform, newValue, axis, true, !evtCopy.shift, snap, false, s_DragAnchorsTogether);
                    }
                    else
                    {
                        SetAnchorSmart(rectTransform, newValue, axis, isMax, !evtCopy.shift, snap, true, s_DragAnchorsTogether);
                    }
                    EditorUtility.SetDirty(rectTransform);
                    if (rectTransform.drivenByObject != null)
                        RectTransform.SendReapplyDrivenProperties(rectTransform);
                }
            }

            SetFadingBasedOnMouseDownUp(ref m_ChangingAnchors, evtCopy);
        }

        static float Round(float value) { return Mathf.Floor(0.5f + value); }
        static int RoundToInt(float value) { return Mathf.FloorToInt(0.5f + value); }

        void DrawSizes(Rect rectInUserSpace, Transform userSpace, Rect rectInParentSpace, Transform parentSpace, RectTransform rectTransform, RectTransform rectTransformParent)
        {
            float size = 0.05f * HandleUtility.GetHandleSize(parentSpace.position);
            float alpha;

            bool stretchW = (rectTransform.anchorMin.x != rectTransform.anchorMax.x);
            bool stretchH = (rectTransform.anchorMin.y != rectTransform.anchorMax.y);

            alpha = Mathf.Max(
                m_ChangingPosX.faded,
                m_ChangingLeft.faded,
                m_ChangingRight.faded,
                m_ChangingAnchors.faded);
            DrawAnchorRect(parentSpace, rectTransform, rectTransformParent, 0, alpha);

            alpha = Mathf.Max(
                m_ChangingPosY.faded,
                m_ChangingTop.faded,
                m_ChangingBottom.faded,
                m_ChangingAnchors.faded);
            DrawAnchorRect(parentSpace, rectTransform, rectTransformParent, 1, alpha);

            DrawAnchorDistances(parentSpace, rectTransform, rectTransformParent, size, m_ChangingAnchors.faded);

            if (stretchW)
            {
                DrawPositionDistances(userSpace, rectInParentSpace, parentSpace, rectTransform, rectTransformParent, size, 0, 1, m_ChangingLeft.faded);
                DrawPositionDistances(userSpace, rectInParentSpace, parentSpace, rectTransform, rectTransformParent, size, 0, 2, m_ChangingRight.faded);
            }
            else
            {
                DrawPositionDistances(userSpace, rectInParentSpace, parentSpace, rectTransform, rectTransformParent, size, 0, 0, m_ChangingPosX.faded);
                DrawSizeDistances(userSpace, rectInParentSpace, parentSpace, rectTransform, rectTransformParent, size, 0, m_ChangingWidth.faded);
            }

            if (stretchH)
            {
                DrawPositionDistances(userSpace, rectInParentSpace, parentSpace, rectTransform, rectTransformParent, size, 1, 1, m_ChangingBottom.faded);
                DrawPositionDistances(userSpace, rectInParentSpace, parentSpace, rectTransform, rectTransformParent, size, 1, 2, m_ChangingTop.faded);
            }
            else
            {
                DrawPositionDistances(userSpace, rectInParentSpace, parentSpace, rectTransform, rectTransformParent, size, 1, 0, m_ChangingPosY.faded);
                DrawSizeDistances(userSpace, rectInParentSpace, parentSpace, rectTransform, rectTransformParent, size, 1, m_ChangingHeight.faded);
            }
        }

        void DrawSizeDistances(Transform userSpace, Rect rectInParentSpace, Transform parentSpace, RectTransform rectTransform, RectTransform rectTransformParent, float size, int axis, float alpha)
        {
            if (alpha <= 0)
                return;

            Color col = RectTransformEditorUtility.anchorColor;
            col.a *= alpha;
            GUI.color = col;

            if (userSpace == rectTransform.transform)
            {
                rectTransform.GetWorldCorners(s_Corners);
            }
            else
            {
                rectTransform.GetLocalCorners(s_Corners);
                for (int i = 0; i < 4; i++)
                {
                    s_Corners[i] += rectTransform.transform.localPosition;
                    s_Corners[i] = userSpace.TransformPoint(s_Corners[i]);
                }
            }

            string str = rectTransform.sizeDelta[axis].ToString(CultureInfo.InvariantCulture.NumberFormat);
            GUIContent label = new GUIContent(str);
            Vector3 dir = (axis == 0 ? userSpace.up : userSpace.right) * size * 2;
            DrawLabelBetweenPoints(s_Corners[0] + dir, s_Corners[axis == 0 ? 3 : 1] + dir, label);
        }

        void DrawPositionDistances(Transform userSpace, Rect rectInParentSpace, Transform parentSpace, RectTransform rectTransform, RectTransform rectTransformParent, float size, int axis, int side, float alpha)
        {
            if (rectTransformParent == null || alpha <= 0)
                return;

            Color col = RectTransformEditorUtility.anchorLineColor;
            col.a *= alpha;
            Handles.color = col;
            col = RectTransformEditorUtility.anchorColor;
            col.a *= alpha;
            GUI.color = col;

            Vector3 posA;
            Vector3 posB;
            float value;
            if (side == 0)
            {
                Vector2 pivot = Rect.NormalizedToPoint(rectInParentSpace, rectTransform.pivot);
                posA = pivot;
                posB = pivot;
                posA[axis] = Mathf.LerpUnclamped(rectTransformParent.rect.min[axis], rectTransformParent.rect.max[axis], rectTransform.anchorMin[axis]);
                value = rectTransform.anchoredPosition[axis];
            }
            else
            {
                Vector2 center = rectInParentSpace.center;
                posA = center;
                posB = center;
                if (side == 1)
                {
                    posA[axis] = Mathf.LerpUnclamped(rectTransformParent.rect.min[axis], rectTransformParent.rect.max[axis], rectTransform.anchorMin[axis]);
                    posB[axis] = rectInParentSpace.min[axis];
                    value = rectTransform.offsetMin[axis];
                }
                else
                {
                    posA[axis] = Mathf.LerpUnclamped(rectTransformParent.rect.min[axis], rectTransformParent.rect.max[axis], rectTransform.anchorMax[axis]);
                    posB[axis] = rectInParentSpace.max[axis];
                    value = -rectTransform.offsetMax[axis];
                }
            }

            posA = parentSpace.TransformPoint(posA);
            posB = parentSpace.TransformPoint(posB);

            RectHandles.DrawDottedLineWithShadow(kShadowColor, kShadowOffset, posA, posB, kDottedLineSize);
            GUIContent label = new GUIContent(value.ToString(CultureInfo.InvariantCulture.NumberFormat));
            DrawLabelBetweenPoints(posA, posB, label);
        }

        void DrawAnchorDistances(Transform parentSpace, RectTransform rectTransform, RectTransform rectTransformParent, float size, float alpha)
        {
            if (rectTransformParent == null || alpha <= 0)
                return;

            Color col = RectTransformEditorUtility.anchorColor;
            col.a *= alpha;
            GUI.color = col;

            // Show percentages in Scene View while dragging anchors.
            Vector3[,] points = new Vector3[2, 4];
            for (int axis = 0; axis < 2; axis++)
            {
                for (int i = 0; i < 4; i++)
                {
                    Vector3 p = Vector3.zero;
                    switch (i)
                    {
                        case 0: p = Vector3.zero; break;
                        case 1: p = rectTransform.anchorMin; break;
                        case 2: p = rectTransform.anchorMax; break;
                        case 3: p = Vector3.one; break;
                    }
                    p[axis] = rectTransform.anchorMin[axis];
                    p = parentSpace.TransformPoint(GetAnchorLocal(rectTransformParent, p));
                    points[axis, i] = p;
                }
            }

            for (int axis = 0; axis < 2; axis++)
            {
                Vector3 dir = (axis == 0 ? parentSpace.right : parentSpace.up) * size * 2;
                int startValue = RoundToInt((rectTransform.anchorMin[1 - axis]) * 100);
                int midValue   = RoundToInt((rectTransform.anchorMax[1 - axis] - rectTransform.anchorMin[1 - axis]) * 100);
                int endValue   = RoundToInt((1 - rectTransform.anchorMax[1 - axis]) * 100);
                if (startValue > 0)
                    DrawLabelBetweenPoints(points[axis, 0] - dir, points[axis, 1] - dir, GUIContent.Temp(startValue + "%"));
                if (midValue > 0)
                    DrawLabelBetweenPoints(points[axis, 1] - dir, points[axis, 2] - dir, GUIContent.Temp(midValue + "%"));
                if (endValue > 0)
                    DrawLabelBetweenPoints(points[axis, 2] - dir, points[axis, 3] - dir, GUIContent.Temp(endValue + "%"));
            }
        }

        void DrawAnchorRect(Transform parentSpace, RectTransform rectTransform, RectTransform rectTransformParent, int axis, float alpha)
        {
            if (rectTransformParent == null || alpha <= 0)
                return;

            Color col = RectTransformEditorUtility.anchorLineColor;
            col.a *= alpha;
            Handles.color = col;

            Vector3[,] points = new Vector3[2, 2];
            for (int side = 0; side < 2; side++)
            {
                if (side == 1 && rectTransform.anchorMin[axis] == rectTransform.anchorMax[axis])
                    continue;

                points[side, 0][1 - axis] = Mathf.Min(0, rectTransform.anchorMin[1 - axis]);
                points[side, 1][1 - axis] = Mathf.Max(1, rectTransform.anchorMax[1 - axis]);
                for (int endpoint = 0; endpoint < 2; endpoint++)
                {
                    points[side, endpoint][axis] = (side == 0 ? rectTransform.anchorMin[axis] : rectTransform.anchorMax[axis]);
                    points[side, endpoint] = parentSpace.TransformPoint(GetAnchorLocal(rectTransformParent, points[side, endpoint]));
                }
                RectHandles.DrawDottedLineWithShadow(kShadowColor, kShadowOffset, points[side, 0], points[side, 1], kDottedLineSize);
            }
        }

        void DrawLabelBetweenPoints(Vector3 pA, Vector3 pB, GUIContent label)
        {
            if (pA == pB)
                return;

            Vector2 vA = HandleUtility.WorldToGUIPoint(pA);
            Vector2 vB = HandleUtility.WorldToGUIPoint(pB);
            Vector2 center = (vA + vB) * 0.5f;
            center.x = Round(center.x);
            center.y = Round(center.y);
            float angle = Mathf.Atan2(vB.y - vA.y, vB.x - vA.x) * Mathf.Rad2Deg;
            angle = Mathf.Repeat(angle + 89f, 180f) - 89f;

            Handles.BeginGUI();
            Matrix4x4 oldMatrix = GUI.matrix;

            GUIStyle style = styles.measuringLabelStyle;
            style.alignment = TextAnchor.MiddleCenter;

            GUIUtility.RotateAroundPivot(angle, center);
            EditorGUI.DropShadowLabel(new Rect(center.x - 50, center.y - 9, 100, 16), label, style);

            GUI.matrix = oldMatrix;
            Handles.EndGUI();
        }

        static Vector3 GetRectReferenceCorner(RectTransform rectTransform)
        {
            rectTransform.GetWorldCorners(s_Corners);
            return s_Corners[0];
        }

        void DrawAnchor(Vector3 pos, Vector3 right, Vector3 up)
        {
            pos -= up * 0.5f;
            pos -= right * 0.5f;
            up *= 1.4f;
            right *= 1.4f;
            RectHandles.DrawPolyLineWithShadow(kShadowColor, kShadowOffset,
                pos,
                pos + up + right * 0.5f,
                pos + right + up * 0.5f,
                pos);
        }

        public static void SetPivotForAxis(RectTransform rectTransform, float value, int axis, bool counterAdjust, bool recordUndoForTargetRectTransform, string undoName)
        {
            var newPivot = rectTransform.pivot;
            newPivot[axis] = value;
            if (counterAdjust)
            {
                SetPivotWithCounterAdjust(rectTransform, newPivot, recordUndoForTargetRectTransform, undoName);
            }
            else
            {
                rectTransform.pivot = newPivot;
            }
        }

        public static void SetPivotWithCounterAdjust(RectTransform rectTransform, Vector2 newPivot, bool recordUndoForTargetRectTransform, string undoName)
        {
            using (ListPool<UnityEngine.Object>.Get(out var objectsToUndo))
            {
                if (recordUndoForTargetRectTransform)
                {
                    objectsToUndo.Add(rectTransform);
                }

                int childCount = rectTransform.childCount;
                for (int i = 0; i < childCount; i++)
                {
                    var childTransform = rectTransform.GetChild(i);
                    if (childTransform is not RectTransform)
                    {
                        objectsToUndo.Add(childTransform);
                    }
                }

                if (objectsToUndo.Count > 1)
                {
                    Undo.RecordObjects(objectsToUndo.ToArray(), undoName);
                }
                else if (objectsToUndo.Count > 0)
                {
                    Undo.RecordObject(objectsToUndo[0], undoName);
                }

                rectTransform.SetPivotWithCounterAdjust(newPivot);
            }
        }

        public static void SetAnchorSmart(RectTransform rectTransform, float value, int axis, bool isMax, bool smart)
        {
            SetAnchorSmart(rectTransform, value, axis, isMax, smart, false, false, false);
        }

        public static void SetAnchorSmart(RectTransform rectTransform, float value, int axis, bool isMax, bool smart, bool enforceExactValue)
        {
            SetAnchorSmart(rectTransform, value, axis, isMax, smart, enforceExactValue, false, false);
        }

        public static void SetAnchorSmart(RectTransform rectTransform, float value, int axis, bool isMax, bool smart, bool enforceExactValue, bool enforceMinNoLargerThanMax, bool moveTogether)
        {
            RectTransform parent = null;
            if (rectTransform.transform.parent == null)
            {
                smart = false;
            }
            else
            {
                parent = rectTransform.transform.parent.GetComponent<RectTransform>();
                if (parent == null)
                    smart = false;
            }

            bool clampToParent = !AnchorAllowedOutsideParent(axis, isMax ? 1 : 0);
            if (clampToParent)
                value = Mathf.Clamp01(value);
            if (enforceMinNoLargerThanMax)
            {
                if (isMax)
                    value = Mathf.Max(value, rectTransform.anchorMin[axis]);
                else
                    value = Mathf.Min(value, rectTransform.anchorMax[axis]);
            }

            float offsetSizePixels = 0;
            float offsetPositionPixels = 0;
            if (smart)
            {
                float oldValue = isMax ? rectTransform.anchorMax[axis] : rectTransform.anchorMin[axis];

                offsetSizePixels = (value - oldValue) * parent.rect.size[axis];

                // Ensure offset is in whole pixels.
                // Note: In this particular instance we want to use Mathf.Round (which rounds towards nearest even number)
                // instead of Round from this class which always rounds down.
                // This makes the position of rect more stable when their anchors are changed.
                float roundingDelta = 0;
                if (ShouldDoIntSnapping(rectTransform))
                    roundingDelta = Mathf.Round(offsetSizePixels) - offsetSizePixels;
                offsetSizePixels += roundingDelta;

                if (!enforceExactValue)
                {
                    value += roundingDelta / parent.rect.size[axis];

                    // Snap value to whole percent if close
                    if (Mathf.Abs(Round(value * 1000) - value * 1000) < 0.1f)
                        value = Round(value * 1000) * 0.001f;

                    if (clampToParent)
                        value = Mathf.Clamp01(value);
                    if (enforceMinNoLargerThanMax)
                    {
                        if (isMax)
                            value = Mathf.Max(value, rectTransform.anchorMin[axis]);
                        else
                            value = Mathf.Min(value, rectTransform.anchorMax[axis]);
                    }
                }

                if (moveTogether)
                    offsetPositionPixels = offsetSizePixels;
                else
                    offsetPositionPixels = (isMax ? offsetSizePixels * rectTransform.pivot[axis] : (offsetSizePixels * (1 - rectTransform.pivot[axis])));
            }

            if (isMax)
            {
                Vector2 rectAnchorMax = rectTransform.anchorMax;
                rectAnchorMax[axis] = value;
                rectTransform.anchorMax = rectAnchorMax;

                Vector2 other = rectTransform.anchorMin;
                if (moveTogether)
                    other[axis] = s_StartDragAnchorMin[axis] + rectAnchorMax[axis] - s_StartDragAnchorMax[axis];
                rectTransform.anchorMin = other;
            }
            else
            {
                Vector2 rectAnchorMin = rectTransform.anchorMin;
                rectAnchorMin[axis] = value;
                rectTransform.anchorMin = rectAnchorMin;

                Vector2 other = rectTransform.anchorMax;
                if (moveTogether)
                    other[axis] = s_StartDragAnchorMax[axis] + rectAnchorMin[axis] - s_StartDragAnchorMin[axis];
                rectTransform.anchorMax = other;
            }

            if (smart)
            {
                Vector2 rectPosition = rectTransform.anchoredPosition;
                rectPosition[axis] -= offsetPositionPixels;
                rectTransform.anchoredPosition = rectPosition;

                if (!moveTogether)
                {
                    Vector2 rectSizeDelta = rectTransform.sizeDelta;
                    rectSizeDelta[axis] += offsetSizePixels * (isMax ? -1 : 1);
                    rectTransform.sizeDelta = rectSizeDelta;
                }
            }
        }
    }
}
