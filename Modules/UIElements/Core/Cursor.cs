// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine.Bindings;

namespace UnityEngine.UIElements
{
    /// <summary>
    /// Script interface for <see cref="VisualElement"/> cursor style property <see cref="IStyle.cursor"/>.
    /// </summary>
    [Serializable, StructLayout(LayoutKind.Sequential, Size = 24)]
    public partial struct Cursor : IEquatable<Cursor>
    {
        [SerializeField]
        EntityId m_Texture;

        int m_DefaultCursorId;

        int __dummy; // increasing struct size to a multiple of 8

        [SerializeField]
        Vector2 m_Hotspot;

        /// <summary>
        /// The texture to use for the cursor style. To use a texture as a cursor, import the texture with "Read/Write enabled" in the texture importer (or using the "Cursor" defaults).
        /// </summary>
        public Texture2D texture
        {
            get => (Texture2D)Resources.EntityIdToObject(m_Texture);
            set => m_Texture = value != null ? value.GetEntityId() : EntityId.None;
        }

        /// <summary>
        /// The offset from the top left of the texture to use as the active point of the cursor. The offset must be within the bounds of the cursor.
        /// </summary>
        public Vector2 hotspot
        {
            get => m_Hotspot;
            set => m_Hotspot = value;
        }

        // Used to support default cursor in the editor (map to MouseCursor enum)
        [VisibleToOtherModules("UnityEditor.UIToolkitAuthoringModule", "UnityEngine.UIElementsControlsModule")]
        internal int defaultCursorId { get => m_DefaultCursorId; set => m_DefaultCursorId = value; }

        // Direct EntityId access to the cursor texture for the animation binder, which moves
        // PPtr channels as EntityIds and avoids resolving the texture object round-trip.
        internal EntityId textureId { get => m_Texture; set => m_Texture = value; }

        public override bool Equals(object obj)
        {
            return obj is Cursor && Equals((Cursor)obj);
        }

        /// <undoc/>
        public bool Equals(Cursor other)
        {
            return EqualityComparer<Texture2D>.Default.Equals(texture, other.texture) &&
                hotspot.Equals(other.hotspot) &&
                defaultCursorId == other.defaultCursorId;
        }

        public override int GetHashCode()
        {
            var hashCode = 1500536833;
            hashCode = hashCode * -1521134295 + EqualityComparer<Texture2D>.Default.GetHashCode(texture);
            hashCode = hashCode * -1521134295 + EqualityComparer<Vector2>.Default.GetHashCode(hotspot);
            hashCode = hashCode * -1521134295 + defaultCursorId.GetHashCode();
            return hashCode;
        }

        internal static IReadOnlyList<Type> allowedAssetTypes => [ typeof(Texture2D) ];

        /// <undoc/>
        public static bool operator==(Cursor style1, Cursor style2)
        {
            return style1.Equals(style2);
        }

        /// <undoc/>
        public static bool operator!=(Cursor style1, Cursor style2)
        {
            return !(style1 == style2);
        }

        public override string ToString()
        {
            return $"texture={texture}, hotspot={hotspot}";
        }
    }

    [VisibleToOtherModules("UnityEditor.UIToolkitAuthoringModule", "UnityEngine.UIElementsControlsModule")]
    internal interface ICursorManager
    {
        void SetCursor(Cursor cursor);
        void ResetCursor();
    }

    internal class CursorManager : ICursorManager
    {
        public bool isCursorOverriden { get; private set; }

        public void SetCursor(Cursor cursor)
        {
            if (cursor.texture != null)
            {
                UnityEngine.Cursor.SetCursor(cursor.texture, cursor.hotspot, CursorMode.Auto);
                isCursorOverriden = true;
            }
            else
            {
                if (cursor.defaultCursorId != 0)
                {
                    Debug.LogWarning(
                        "Runtime cursors other than the default cursor need to be defined using a texture.");
                }

                ResetCursor();
            }
        }

        public void ResetCursor()
        {
            if (isCursorOverriden)
                UnityEngine.Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
            isCursorOverriden = false;
        }
    }
}
