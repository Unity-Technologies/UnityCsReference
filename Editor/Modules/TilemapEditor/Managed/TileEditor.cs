// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using UnityEngine;
using UnityEngine.Tilemaps;

namespace UnityEditor
{
    [CustomEditor(typeof(Tile))]
    [CanEditMultipleObjects]
    public class TileEditor : TileBaseEditor
    {
        private const float k_PreviewWidth = 32;
        private const float k_PreviewHeight = 32;

        private SerializedProperty m_Color;
        private SerializedProperty m_ColliderType;
        private SerializedProperty m_Sprite;
        private SerializedProperty m_InstancedGameObject;
        private SerializedProperty m_Flags;
        private SerializedProperty m_Transform;

        private Tile tile
        {
            get { return (target as Tile); }
        }

        private static class Styles
        {
            public static readonly GUIContent invalidMatrixLabel = L10n.TextContent("Invalid Matrix", "No valid Position / Rotation / Scale components available for this matrix", null, null);
            public static readonly GUIContent resetMatrixLabel = L10n.TextContent("Reset Matrix", null, null, null);
            public static readonly GUIContent previewLabel = L10n.TextContent("Preview", "Preview of tile with attributes set", null, null);

            public static readonly GUIContent gameObjectToInstantiateLabel = L10n.TextContent("GameObject to Instantiate", "GameObject to instantiate when placed on Tilemap", null, null);

            public static readonly GUIContent spriteEditorLabel = L10n.TextContent("Sprite Editor", null, null, null);
            public static readonly GUIContent offsetLabel = L10n.TextContent("Offset", null, null, null);
            public static readonly GUIContent rotationLabel = L10n.TextContent("Rotation", null, null, null);
            public static readonly GUIContent scaleLabel = L10n.TextContent("Scale", null, null, null);
        }

        internal void OnEnable()
        {
            m_Color = serializedObject.FindProperty("m_Color");
            m_ColliderType = serializedObject.FindProperty("m_ColliderType");
            m_Sprite = serializedObject.FindProperty("m_Sprite");
            m_InstancedGameObject = serializedObject.FindProperty("m_InstancedGameObject");
            m_Flags = serializedObject.FindProperty("m_Flags");
            m_Transform = serializedObject.FindProperty("m_Transform");
        }

        public override void OnInspectorGUI()
        {
            DoTilePreview(tile.sprite, tile.color, tile.transform);

            serializedObject.Update();

            EditorGUILayout.PropertyField(m_Sprite);

            using (new EditorGUI.DisabledGroupScope(m_Sprite.objectReferenceValue == null))
            {
                GUILayout.BeginHorizontal();
                GUILayout.FlexibleSpace();
                if (GUILayout.Button(Styles.spriteEditorLabel))
                {
                    Selection.activeObject = m_Sprite.objectReferenceValue;
                    SpriteUtilityWindow.ShowSpriteEditorWindow();
                }
                GUILayout.EndHorizontal();
            }

            EditorGUILayout.PropertyField(m_Color);
            EditorGUILayout.PropertyField(m_ColliderType);
            EditorGUILayout.PropertyField(m_InstancedGameObject, Styles.gameObjectToInstantiateLabel);
            EditorGUILayout.PropertyField(m_Flags);

            using (new EditorGUI.DisabledGroupScope(((int) TileFlags.LockTransform & m_Flags.enumValueFlag) == 0))
            {
                EditorGUI.BeginChangeCheck();
                tile.transform = TransformMatrixOnGUI(tile.transform);
                if (EditorGUI.EndChangeCheck())
                {
                    EditorUtility.SetDirty(tile);
                }
            }
            serializedObject.ApplyModifiedProperties();
        }

        internal static void DoTilePreview(Sprite sprite, Color color, Matrix4x4 transform)
        {
            if (sprite == null)
                return;

            Rect guiRect = EditorGUILayout.GetControlRect(false, k_PreviewHeight);
            guiRect = EditorGUI.PrefixLabel(guiRect, new GUIContent(Styles.previewLabel));
            Rect previewRect = new Rect(guiRect.xMin, guiRect.yMin, k_PreviewWidth, k_PreviewHeight);
            Rect borderRect = new Rect(guiRect.xMin - 1, guiRect.yMin - 1, k_PreviewWidth + 2, k_PreviewHeight + 2);

            if (Event.current.type == EventType.Repaint)
                EditorStyles.textField.Draw(borderRect, false, false, false, false);

            Texture2D texture = SpriteUtility.RenderStaticPreview(sprite, color, 32, 32, transform);
            EditorGUI.DrawTextureTransparent(previewRect, texture, ScaleMode.StretchToFill);
        }

        internal static Matrix4x4 TransformMatrixOnGUI(Matrix4x4 matrix)
        {
            Matrix4x4 val = matrix;
            if (matrix.ValidTRS())
            {
                EditorGUI.BeginChangeCheck();

                Vector3 pos = Round(matrix.GetColumn(3), 3);
                Vector3 euler = Round(matrix.rotation.eulerAngles, 3);
                Vector3 scale = Round(matrix.lossyScale, 3);
                pos = EditorGUILayout.Vector3Field(Styles.offsetLabel, pos);
                euler = EditorGUILayout.Vector3Field(Styles.rotationLabel, euler);
                scale = EditorGUILayout.Vector3Field(Styles.scaleLabel, scale);

                if (EditorGUI.EndChangeCheck() && scale.x != 0f && scale.y != 0f && scale.z != 0f)
                {
                    val = Matrix4x4.TRS(pos, Quaternion.Euler(euler), scale);
                }
            }
            else
            {
                GUILayout.BeginVertical();
                GUILayout.Label(Styles.invalidMatrixLabel);
                if (GUILayout.Button(Styles.resetMatrixLabel))
                {
                    val = Matrix4x4.identity;
                }
                GUILayout.EndVertical();
            }
            return val;
        }

        internal static Vector3 Round(Vector3 value, int digits)
        {
            float mult = Mathf.Pow(10.0f, (float)digits);
            return new Vector3(
                RoundComponent(value.x, mult),
                RoundComponent(value.y, mult),
                RoundComponent(value.z, mult)
            );
        }

        private static float RoundComponent(float value, float mult)
        {
            float rounded = Mathf.Round(value * mult) / mult;
            // Number fields display negative zero as "-0"
            return rounded == 0f ? 0f : rounded;
        }

        public override Texture2D RenderStaticPreview(string assetPath, Object[] subAssets, int width, int height)
        {
            return SpriteUtility.RenderStaticPreview(tile.sprite, tile.color, width, height, tile.transform);
        }
    }
}
