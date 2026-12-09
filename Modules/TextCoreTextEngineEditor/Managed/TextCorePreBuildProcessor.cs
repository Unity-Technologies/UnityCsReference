// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using UnityEngine.TextCore.Text;
using UnityEditor.Build;

namespace UnityEditor.TextCore.Text
{
    internal class TextCorePreBuildProcessor : IPreprocessBuildWithContext
    {
        public int callbackOrder { get { return 0; } }

        public void OnPreprocessBuild(BuildCallbackContext ctx)
        {
            // Find all font assets in the project
            string searchPattern = "t:FontAsset";
            string[] fontAssetGUIDs = AssetDatabase.FindAssets(searchPattern);
            bool clearedAny = false;

            for (int i = 0; i < fontAssetGUIDs.Length; i++)
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(fontAssetGUIDs[i]);

                FontAsset fontAsset = AssetDatabase.LoadAssetAtPath<FontAsset>(assetPath);

                if (fontAsset == null)
                    continue;

                // Undo, or a mode change that was never saved, can leave the atlas pages set up for the other mode.
                TextEditorResourceManager.ConfigureAtlasTexturePersistence(fontAsset);

                if (!fontAsset.hasSessionOnlyDynamicData)
                {
                    TextEditorResourceManager.PersistAtlasTextures(fontAsset);
                    continue;
                }

                if (fontAsset.atlasTexture != null && fontAsset.atlasTexture.width != 0)
                {
                    fontAsset.ClearFontFeaturesTables();
                    fontAsset.ClearCharacterAndGlyphTablesInternal();
                    clearedAny = true;
                }

                fontAsset.m_ClearedForBuild = true;
            }

            if (clearedAny)
                FontAsset.ClearAllFallbackCharacterTables();
        }
    }
}
