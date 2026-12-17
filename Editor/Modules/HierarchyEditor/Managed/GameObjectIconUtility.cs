// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Unity.Hierarchy.Editor
{
    /// <summary>
    /// Gameobject icon utility class.
    /// </summary>
    static partial class GameObjectIconUtility
    {
        [NoAutoStaticsCleanup] // pre-allocated marshal buffer; cleared after each use so it does not retain user components
        static readonly List<Component> s_ComponentBuffer = new List<Component>(16);

        // Maps legacy sv_icon names to their Hv2 resource paths.
        // Dots 0–7 are circle variants; dots 8–15 are diamond variants.
        [NoAutoStaticsCleanup] // constant compile-time icon name mapping table
        static readonly Dictionary<string, string> s_Hv2GizmoIconPaths = new()
        {
            { "sv_icon_dot0_pix16_gizmo",  "Hv2/Circles/CircleGray"      },
            { "sv_icon_dot1_pix16_gizmo",  "Hv2/Circles/CircleBlue"      },
            { "sv_icon_dot2_pix16_gizmo",  "Hv2/Circles/CircleTeal"      },
            { "sv_icon_dot3_pix16_gizmo",  "Hv2/Circles/CircleGreen"     },
            { "sv_icon_dot4_pix16_gizmo",  "Hv2/Circles/CircleYellow"    },
            { "sv_icon_dot5_pix16_gizmo",  "Hv2/Circles/CircleOrange"    },
            { "sv_icon_dot6_pix16_gizmo",  "Hv2/Circles/CircleRed"       },
            { "sv_icon_dot7_pix16_gizmo",  "Hv2/Circles/CirclePurple"    },
            { "sv_icon_dot8_pix16_gizmo",  "Hv2/Diamonds/DiamondGray"    },
            { "sv_icon_dot9_pix16_gizmo",  "Hv2/Diamonds/DiamondBlue"    },
            { "sv_icon_dot10_pix16_gizmo", "Hv2/Diamonds/DiamondTeal"    },
            { "sv_icon_dot11_pix16_gizmo", "Hv2/Diamonds/DiamondGreen"   },
            { "sv_icon_dot12_pix16_gizmo", "Hv2/Diamonds/DiamondYellow"  },
            { "sv_icon_dot13_pix16_gizmo", "Hv2/Diamonds/DiamondOrange"  },
            { "sv_icon_dot14_pix16_gizmo", "Hv2/Diamonds/DiamondRed"     },
            { "sv_icon_dot15_pix16_gizmo", "Hv2/Diamonds/DiamondPurple"  },
            { "sv_label_0", "Hv2/Pills/PillGray"   },
            { "sv_label_1", "Hv2/Pills/PillBlue"   },
            { "sv_label_2", "Hv2/Pills/PillTeal"   },
            { "sv_label_3", "Hv2/Pills/PillGreen"  },
            { "sv_label_4", "Hv2/Pills/PillYellow" },
            { "sv_label_5", "Hv2/Pills/PillOrange" },
            { "sv_label_6", "Hv2/Pills/PillRed"    },
            { "sv_label_7", "Hv2/Pills/PillPurple" },
        };

        static readonly UniqueStyleString s_MissingReferenceIconStyle = new("hierarchy-item__missing-component-reference");

        [AutoStaticsCleanupOnCodeReload] // Texture references could become stale, let's not hold on to them forever
        static readonly Dictionary<EntityId, Texture2D> s_Hv2IconByIconId = new(s_Hv2GizmoIconPaths.Count);

        static Texture2D GetHierarchyIcon(HierarchyViewItem item, Texture2D icon)
        {
            var iconId = icon.GetEntityId();
            if (!s_Hv2IconByIconId.TryGetValue(iconId, out var hv2Icon))
            {
                hv2Icon = s_Hv2GizmoIconPaths.TryGetValue(icon.name, out var hv2Path) ? EditorGUIUtility.LoadIcon(hv2Path) : null;
                s_Hv2IconByIconId[iconId] = hv2Icon;
            }

            return hv2Icon != null ? hv2Icon : icon;
        }

        static HierarchyPreferences.IconMode CurrentIconMode => (HierarchyPreferences.IconMode)HierarchyPreferences.GameObjectIconMode.value;

        static bool ShouldShowUserDefinedIcons => CurrentIconMode == HierarchyPreferences.IconMode.ComponentsAndGizmos;

        static bool ShouldShowComponentIcons => CurrentIconMode != HierarchyPreferences.IconMode.GameObjectOnly;

        public static void SetNodeIconForObject(HierarchyViewItem item, GameObject gameObject)
        {
            var isPrefabRoot = PrefabUtility.IsAnyPrefabInstanceRoot(gameObject);

            // Skip SetNodePrefabGenericStyle and SetNodePrefabRootStyle for broken prefabs
            if (isPrefabRoot && (PrefabUtility.GetPrefabAssetType(gameObject) == PrefabAssetType.MissingAsset || PrefabUtility.GetPrefabInstanceStatus(gameObject) != PrefabInstanceStatus.Connected))
            {
                HierarchyViewPrefabStyleUtility.SetBrokenPrefabStyle(item);
                item.Icon.style.backgroundImage = StyleKeyword.Null;
                item.EnableInClassList(s_MissingReferenceIconStyle, false);
                return;
            }

            StyleBackground icon = StyleKeyword.Null;
            bool isMissingComponentReference = false;
            HierarchyViewPrefabStyleUtility.SetNodePrefabGenericStyle(gameObject, item);

            // User Defined
            var gameObjectIcon = ShouldShowUserDefinedIcons ? EditorGUIUtility.GetIconForObject(gameObject) : null;
            if (gameObjectIcon != null)
            {
                icon = GetHierarchyIcon(item, gameObjectIcon);
                HierarchyViewPrefabStyleUtility.ClearPrefabRootStyle(item);
            }

            // Prefab/Asset Root
            else if (isPrefabRoot)
            {
                HierarchyViewPrefabStyleUtility.SetNodePrefabRootStyle(gameObject, item);
            }

            // Component Icon
            else
            {
                HierarchyViewPrefabStyleUtility.ClearPrefabRootStyle(item);

                if (ShouldShowComponentIcons)
                {
                    gameObject.GetComponents(s_ComponentBuffer);

                    // Use topmost component shown in the Inspector, if none use transform
                    var targetComponent = s_ComponentBuffer[0];
                    for (var i = 1; i < s_ComponentBuffer.Count; ++i)
                    {
                        // Hidden components (e.g. MultiplayerRolesData) have no icon and would show as a blank file
                        var component = s_ComponentBuffer[i];
                        if (component != null && (component.hideFlags & HideFlags.HideInInspector) != 0)
                            continue;

                        targetComponent = component;
                        break;
                    }
                    s_ComponentBuffer.Clear();

                    // Missing Component
                    if (targetComponent == null)
                    {
                        isMissingComponentReference = true;
                    }
                    else
                    {
                        // GetMiniThumbnail needs a native object and a data component has none, so its icon comes from its struct type, as in the Inspector header
                        var thumbnail = targetComponent.isDataComponent
                            ? AssetPreview.GetMiniTypeThumbnail(PrefabUtility.GetDataComponentType(targetComponent.GetEntityId()))
                            : AssetPreview.GetMiniThumbnail(targetComponent);
                        if (thumbnail != null)
                            icon = GetHierarchyIcon(item, thumbnail);
                    }
                }
            }

            item.EnableInClassList(s_MissingReferenceIconStyle, isMissingComponentReference);
            item.Icon.style.backgroundImage = icon;
        }
    }
}
