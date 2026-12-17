// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using UnityEngine.Rendering;

namespace UnityEditor
{
    internal static class SceneFXWindow
    {
        public static void Show(UnityEngine.Rect rect, SceneView sceneView)
        {
            var menu  = new EditorGUIDropdownMenu();
            var state = sceneView.sceneViewState;

            menu.CloseMenuOnClick = false;

            menu.AddItem("Skybox",           () => state.showSkybox,          null, () => { state.showSkybox          = !state.showSkybox;          sceneView.Repaint(); });

            if (SupportedRenderingFeatures.active.supportsClouds)
                menu.AddItem("Clouds",       () => state.showClouds,          null, () => { state.showClouds          = !state.showClouds;          sceneView.Repaint(); });

            menu.AddItem("Fog",              () => state.showFog,             null, () => { state.showFog             = !state.showFog;             sceneView.Repaint(); });
            menu.AddItem("Flares",           () => state.showFlares,          null, () => { state.showFlares          = !state.showFlares;          sceneView.Repaint(); });
            menu.AddItem("Always Refresh",   () => state.alwaysRefresh,       null, () => { state.alwaysRefresh       = !state.alwaysRefresh;       sceneView.Repaint(); });
            menu.AddItem("Post Processing",  () => state.showImageEffects,    null, () => { state.showImageEffects    = !state.showImageEffects;    sceneView.Repaint(); });
            menu.AddItem("Particle Systems", () => state.showParticleSystems, null, () => { state.showParticleSystems = !state.showParticleSystems; sceneView.Repaint(); });

            if (UnityEngine.VFX.VFXManager.activateVFX)
                menu.AddItem("Visual Effect Graphs", () => state.showVisualEffectGraphs, null, () => { state.showVisualEffectGraphs = !state.showVisualEffectGraphs; sceneView.Repaint(); });

            PopupWindow.Show(rect, menu);
        }
    }
}
