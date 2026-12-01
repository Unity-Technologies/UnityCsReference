// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using UnityEngine.Bindings;
using UnityEngine.TextCore.Text;

namespace UnityEngine.UIElements
{
    /// <summary>
    /// Describes a <see cref="VisualElement"/> font.
    /// </summary>
    [Serializable]
    public partial struct FontDefinition : IEquatable<FontDefinition>
    {
        [VisibleToOtherModules("UnityEditor.UIToolkitAuthoringModule", "UnityEngine.UIElementsControlsModule")]
        internal static FontDefinition From(in EntityId entityId)
        {
            var obj = Resources.EntityIdToObject(entityId);
            return FromObject(obj);
        }

        [VisibleToOtherModules("UnityEditor.UIToolkitAuthoringModule")]
        internal static void To(in FontDefinition fontDefinition, out EntityId entityId)
        {
            var obj = fontDefinition.GetSelectedFont();
            entityId = obj?.GetEntityId() ?? EntityId.None;
        }

        [SerializeField]
        private Font m_Font;
        /// <summary>
        /// Font to use to display text. You cannot set this and <see cref="FontDefinition.fontAsset"/> at the same time.
        /// </summary>
        public Font font
        {
            readonly get { return m_Font; }
            set
            {
                if (value != null && fontAsset != null)
                    throw new InvalidOperationException("Cannot set both Font and FontAsset on FontDefinition");
                m_Font = value;
            }
        }

        [SerializeField]
        private FontAsset m_FontAsset;
        /// <summary>
        /// SDF font to use to display text. You cannot set this and <see cref="FontDefinition.font"/> at the same time.
        /// </summary>
        public FontAsset fontAsset
        {
            readonly get { return m_FontAsset; }
            set
            {
                if (value != null && font != null)
                    throw new InvalidOperationException("Cannot set both Font and FontAsset on FontDefinition");
                m_FontAsset = value;
            }
        }

        [VisibleToOtherModules("UnityEditor.UIToolkitAuthoringModule")]
        internal readonly Object GetSelectedFont()
        {
            if (fontAsset != null)
                return fontAsset;
            if (font != null)
                return font;
            return null;
        }


        /// <summary>
        /// Create a FontDefinition from <see cref="Font"/>.
        /// </summary>
        /// <param name="f">The font to use to display text.</param>
        /// <returns>A new FontDefinition object.</returns>
        public static FontDefinition FromFont(Font f)
        {
            return new FontDefinition() { m_Font = f };
        }

        /// <summary>
        /// Create a FontDefinition from <see cref="FontAsset"/>.
        /// </summary>
        /// <param name="f">The SDF font to use to display text.</param>
        /// <returns>A new FontDefinition object.</returns>
        public static FontDefinition FromSDFFont(FontAsset f)
        {
            return new FontDefinition() { m_FontAsset = f };
        }

        internal static FontDefinition FromObject(object obj)
        {
            var font = obj as Font;
            if (font != null)
                return FromFont(font);

            var fontAsset = obj as FontAsset;
            if (fontAsset != null)
                return FromSDFFont(fontAsset);

            return default;
        }

        internal static IReadOnlyList<Type> allowedAssetTypes => [ typeof(Font), typeof(FontAsset) ];

        internal bool IsEmpty()
        {
            return m_Font == null && m_FontAsset == null;
        }

        public override string ToString()
        {
            if (font != null)
                return $"{font}";
            return $"{fontAsset}";
        }

        /// <undoc/>
        public bool Equals(FontDefinition other)
        {
            return Equals(m_Font, other.m_Font) && Equals(m_FontAsset, other.m_FontAsset);
        }

        /// <undoc/>
        public override bool Equals(object obj)
        {
            return obj is FontDefinition other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return ((m_Font != null ? m_Font.GetHashCode() : 0) * 397) ^ (m_FontAsset != null ? m_FontAsset.GetHashCode() : 0);
            }
        }

        /// <undoc/>
        public static bool operator==(FontDefinition left, FontDefinition right)
        {
            return left.Equals(right);
        }

        /// <undoc/>
        public static bool operator!=(FontDefinition left, FontDefinition right)
        {
            return !left.Equals(right);
        }
    }
}
