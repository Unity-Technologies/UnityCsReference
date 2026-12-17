// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using UnityEngine.Bindings;

namespace UnityEngine.UIElements
{
    /// <summary>
    /// Shape of a radial gradient.
    /// </summary>
    public enum BackgroundGradientShape
    {
        /// <summary>An axis-aligned ellipse stretched to the gradient size.</summary>
        Ellipse,
        /// <summary>A circle whose radius is taken from the gradient size.</summary>
        Circle
    }

    /// <summary>
    /// Sizing rule of a radial gradient, mirroring the CSS radial-gradient extent keywords.
    /// </summary>
    public enum BackgroundGradientSize
    {
        /// <summary>Reach the corner of the element farthest from the gradient center (CSS default).</summary>
        FarthestCorner,
        /// <summary>Reach the side of the element farthest from the gradient center.</summary>
        FarthestSide,
        /// <summary>Reach the corner of the element closest to the gradient center.</summary>
        ClosestCorner,
        /// <summary>Reach the side of the element closest to the gradient center.</summary>
        ClosestSide,
    }

    /// <summary>
    /// A single color stop in a <see cref="BackgroundGradient"/>.
    /// </summary>
    [Serializable]
    public struct BackgroundGradientStop : IEquatable<BackgroundGradientStop>
    {
        /// <summary>Color of the stop.</summary>
        public Color color;

        /// <summary>
        /// Position of the stop along the gradient axis. Interpretation depends on <see cref="positionIsPercent"/>:
        /// when true, expressed as a fraction in [0,1]; when false, expressed as a length in element-local pixels.
        /// </summary>
        public float position;

        /// <summary>True when <see cref="position"/> is a percentage (fraction of the gradient extent).</summary>
        public bool positionIsPercent;

        [SerializeField] bool m_PositionIsAuto;
        // Set by the USS parser on a stop without a position between a pixel and a percentage stop. position
        // then holds the previous stop's; the baker spreads the stop once the element's size is known.
        // Not serialized: a serialized copy keeps the previous stop's position instead.
        internal bool positionIsAuto
        {
            [VisibleToOtherModules("UnityEditor.UIToolkitAuthoringModule")]
            get => m_PositionIsAuto;
            [VisibleToOtherModules("UnityEditor.UIToolkitAuthoringModule")]
            set => m_PositionIsAuto = value;
        }

        /// <summary>Construct a stop expressed as a percentage of the gradient extent.</summary>
        public static BackgroundGradientStop Percent(Color color, float fraction)
        {
            return new BackgroundGradientStop { color = color, position = fraction, positionIsPercent = true };
        }

        /// <summary>Construct a stop expressed as a pixel length along the gradient axis.</summary>
        public static BackgroundGradientStop Pixels(Color color, float pixels)
        {
            return new BackgroundGradientStop { color = color, position = pixels, positionIsPercent = false };
        }

        /// <undoc/>
        public bool Equals(BackgroundGradientStop other)
        {
            return color == other.color
                && position.Equals(other.position)
                && positionIsPercent == other.positionIsPercent
                && m_PositionIsAuto == other.m_PositionIsAuto;
        }

        /// <undoc/>
        public override bool Equals(object obj)
        {
            return obj is BackgroundGradientStop other && Equals(other);
        }

        /// <undoc/>
        public override int GetHashCode()
        {
            var h = color.GetHashCode();
            h = (h * -1521134295) + position.GetHashCode();
            h = (h * -1521134295) + positionIsPercent.GetHashCode();
            h = (h * -1521134295) + m_PositionIsAuto.GetHashCode();
            return h;
        }

        /// <undoc/>
        public static bool operator ==(BackgroundGradientStop a, BackgroundGradientStop b) => a.Equals(b);

        /// <undoc/>
        public static bool operator !=(BackgroundGradientStop a, BackgroundGradientStop b) => !a.Equals(b);

        /// <undoc/>
        public override string ToString()
        {
            int r = Mathf.RoundToInt(Mathf.Clamp01(color.r) * 255f);
            int g = Mathf.RoundToInt(Mathf.Clamp01(color.g) * 255f);
            int b = Mathf.RoundToInt(Mathf.Clamp01(color.b) * 255f);
            float a = Mathf.Clamp01(color.a);
            string colorStr = Mathf.Approximately(a, 1f)
                ? $"rgb({r},{g},{b})"
                : FormattableString.Invariant($"rgba({r},{g},{b},{a:0.###})");
            if (m_PositionIsAuto)
                return colorStr;
            return positionIsPercent
                ? FormattableString.Invariant($"{colorStr} {position * 100f:0.##}%")
                : FormattableString.Invariant($"{colorStr} {position:0.##}px");
        }
    }

    /// <summary>
    /// Color gradient that can be used as a <see cref="Background"/>, mirroring the CSS
    /// linear-gradient() / radial-gradient() functions.
    /// </summary>
    /// <remarks>
    /// A default-constructed <see cref="BackgroundGradient"/> has no color stops and is treated
    /// as "no gradient" — see <see cref="IsEmpty"/>.
    /// </remarks>
    [Serializable]
    public struct BackgroundGradient : IEquatable<BackgroundGradient>
    {
        [SerializeField]
        GradientType m_Type;
        /// <summary>Whether the gradient transitions linearly or radiates from a center point.</summary>
        public GradientType type { get => m_Type; set => m_Type = value; }

        [SerializeField]
        float m_Angle;
        /// <summary>
        /// Angle of a linear gradient, in radians, measured clockwise from "to top" (CSS convention,
        /// matching `linear-gradient(0deg, ...)`). The angle applies in the element's pixel space, so the
        /// gradient keeps its angle whatever the element's aspect ratio. Setting the angle replaces a
        /// corner direction such as `to top right`. Ignored for radial gradients.
        /// </summary>
        public float angle
        {
            get => m_Angle;
            set
            {
                m_Angle = value;
                m_AngleIsToCorner = false;
            }
        }

        [SerializeField]
        bool m_AngleIsToCorner;
        // Set by the USS parser for `to <vertical> <horizontal>`. angle then holds the diagonal of a square
        // (45, 135, 225 or 315 degrees) and the renderer applies it in the element's [0,1] box, so the
        // gradient line ends on the named corner and its mid line joins the two other corners, as in CSS.
        // Assign after angle: the angle setter clears it.
        internal bool angleIsToCorner
        {
            [VisibleToOtherModules("UnityEditor.UIBuilderModule", "UnityEditor.UIToolkitAuthoringModule")]
            get => m_AngleIsToCorner;
            [VisibleToOtherModules("UnityEditor.UIBuilderModule", "UnityEditor.UIToolkitAuthoringModule")]
            set => m_AngleIsToCorner = value;
        }

        // The angle, in [0, 2π) for a corner, that draws the same gradient on an element of rectSize.
        internal float GetExplicitAngle(Vector2 rectSize)
        {
            if (!m_AngleIsToCorner)
                return m_Angle;

            // The [0,1] box direction (sin a, -cos a) points along (H sin a, -W cos a) in pixels.
            float angle = Mathf.Atan2(rectSize.y * Mathf.Sin(m_Angle), rectSize.x * Mathf.Cos(m_Angle));
            return angle < 0f ? angle + 2f * Mathf.PI : angle;
        }

        // The `to` keywords of the corner that angle points to, when angleIsToCorner is set.
        internal static void GetCornerKeywords(float angle, out string vertical, out string horizontal)
        {
            vertical = Mathf.Cos(angle) > 0f ? "top" : "bottom";
            horizontal = Mathf.Sin(angle) > 0f ? "right" : "left";
        }

        [SerializeField]
        AngleUnit m_AngleUnit;
        // The unit the angle was authored in, so the USS writer and the editors keep it.
        internal AngleUnit angleUnit
        {
            [VisibleToOtherModules("UnityEditor.UIBuilderModule", "UnityEditor.UIToolkitAuthoringModule")]
            get => m_AngleUnit;
            [VisibleToOtherModules("UnityEditor.UIBuilderModule", "UnityEditor.UIToolkitAuthoringModule")]
            set => m_AngleUnit = value;
        }

        [SerializeField]
        BackgroundGradientStop[] m_Stops;
        /// <summary>Ordered list of color stops along the gradient axis.</summary>
        public BackgroundGradientStop[] stops { get => m_Stops; set => m_Stops = value; }

        [SerializeField]
        BackgroundGradientShape m_Shape;
        /// <summary>Shape used to interpret <see cref="size"/> for radial gradients. Ignored for linear gradients.</summary>
        public BackgroundGradientShape shape { get => m_Shape; set => m_Shape = value; }

        [SerializeField]
        BackgroundGradientSize m_Size;
        /// <summary>Extent of a radial gradient. Ignored for linear gradients.</summary>
        public BackgroundGradientSize size { get => m_Size; set => m_Size = value; }

        [SerializeField]
        Vector2 m_Position;
        /// <summary>
        /// Center of a radial gradient, expressed as a fraction in [0,1] of the element box
        /// (0 = top-left, 1 = bottom-right). Default (0.5, 0.5) places the gradient at the
        /// element center. Ignored for linear gradients.
        /// </summary>
        public Vector2 position { get => m_Position; set => m_Position = value; }

        /// <summary>True when this gradient has no color stops, meaning it represents "no gradient".</summary>
        public bool IsEmpty()
        {
            return m_Stops == null || m_Stops.Length == 0;
        }

        /// <summary>Construct a linear gradient from an angle (radians) and a stop list.</summary>
        public static BackgroundGradient Linear(float angle, params BackgroundGradientStop[] stops)
        {
            return new BackgroundGradient
            {
                m_Type = GradientType.Linear,
                m_Angle = angle,
                m_Stops = stops,
                m_Position = new Vector2(0.5f, 0.5f),
                m_Shape = BackgroundGradientShape.Ellipse,
                m_Size = BackgroundGradientSize.FarthestCorner,
            };
        }

        /// <summary>Construct a radial gradient at the element center with default extent / shape.</summary>
        public static BackgroundGradient Radial(params BackgroundGradientStop[] stops)
        {
            return new BackgroundGradient
            {
                m_Type = GradientType.Radial,
                m_Angle = 0f,
                m_Stops = stops,
                m_Position = new Vector2(0.5f, 0.5f),
                m_Shape = BackgroundGradientShape.Ellipse,
                m_Size = BackgroundGradientSize.FarthestCorner,
            };
        }

        internal BackgroundGradient CopyWithOwnStops()
        {
            var copy = this;
            copy.m_Stops = (BackgroundGradientStop[])m_Stops?.Clone();
            return copy;
        }

        /// <undoc/>
        public bool Equals(BackgroundGradient other)
        {
            if (m_Type != other.m_Type) return false;
            if (!m_Angle.Equals(other.m_Angle)) return false;
            if (m_AngleIsToCorner != other.m_AngleIsToCorner) return false;
            if (m_Shape != other.m_Shape) return false;
            if (m_Size != other.m_Size) return false;
            if (!m_Position.Equals(other.m_Position)) return false;
            if (m_Stops == null) return other.m_Stops == null || other.m_Stops.Length == 0;
            if (other.m_Stops == null) return m_Stops.Length == 0;
            if (m_Stops.Length != other.m_Stops.Length) return false;
            for (int i = 0; i < m_Stops.Length; ++i)
            {
                if (!m_Stops[i].Equals(other.m_Stops[i])) return false;
            }
            return true;
        }

        // Unlike equality, also compares the authored angle unit, so that 90deg and 0.25turn differ.
        [VisibleToOtherModules("UnityEditor.UIBuilderModule")]
        internal bool IdenticalTo(BackgroundGradient other)
        {
            return Equals(other) && m_AngleUnit == other.m_AngleUnit;
        }

        /// <undoc/>
        public override bool Equals(object obj)
        {
            return obj is BackgroundGradient other && Equals(other);
        }

        /// <undoc/>
        public override int GetHashCode()
        {
            var h = m_Type.GetHashCode();
            h = (h * -1521134295) + m_Angle.GetHashCode();
            h = (h * -1521134295) + m_AngleIsToCorner.GetHashCode();
            h = (h * -1521134295) + m_Shape.GetHashCode();
            h = (h * -1521134295) + m_Size.GetHashCode();
            h = (h * -1521134295) + m_Position.GetHashCode();
            if (m_Stops != null)
            {
                for (int i = 0; i < m_Stops.Length; ++i)
                    h = (h * -1521134295) + m_Stops[i].GetHashCode();
            }
            return h;
        }

        /// <undoc/>
        public static bool operator ==(BackgroundGradient a, BackgroundGradient b) => a.Equals(b);

        /// <undoc/>
        public static bool operator !=(BackgroundGradient a, BackgroundGradient b) => !a.Equals(b);

        /// <undoc/>
        public override string ToString()
        {
            if (IsEmpty())
                return "";

            if (m_Type == GradientType.Linear && m_AngleIsToCorner)
            {
                GetCornerKeywords(m_Angle, out var vertical, out var horizontal);
                return $"linear-gradient(to {vertical} {horizontal}, {StopsToString()})";
            }

            if (m_Type == GradientType.Linear)
                return FormattableString.Invariant($"linear-gradient({m_Angle * Mathf.Rad2Deg:0.##}deg, {StopsToString()})");

            // Match the USS writer's elision rules so a round-trip is stable.
            string sizeKw = m_Size switch
            {
                BackgroundGradientSize.ClosestSide => "closest-side",
                BackgroundGradientSize.ClosestCorner => "closest-corner",
                BackgroundGradientSize.FarthestSide => "farthest-side",
                _ => "farthest-corner",
            };
            bool sizeIsDefault = m_Size == BackgroundGradientSize.FarthestCorner;
            bool positionIsDefault = Mathf.Approximately(m_Position.x, 0.5f)
                                  && Mathf.Approximately(m_Position.y, 0.5f);

            bool isCircle = m_Shape == BackgroundGradientShape.Circle;

            var prefix = new System.Text.StringBuilder();
            if (isCircle)
                prefix.Append("circle");
            if (!sizeIsDefault)
                prefix.Append(isCircle ? " " : "ellipse ").Append(sizeKw);
            if (!positionIsDefault)
            {
                if (prefix.Length > 0) prefix.Append(' ');
                prefix.Append(FormattableString.Invariant($"at {m_Position.x * 100f:0.##}% {m_Position.y * 100f:0.##}%"));
            }

            return prefix.Length > 0
                ? $"radial-gradient({prefix}, {StopsToString()})"
                : $"radial-gradient({StopsToString()})";
        }

        string StopsToString()
        {
            if (m_Stops == null || m_Stops.Length == 0)
                return "";
            var s = new System.Text.StringBuilder();
            for (int i = 0; i < m_Stops.Length; ++i)
            {
                if (i > 0) s.Append(", ");
                s.Append(m_Stops[i]);
            }
            return s.ToString();
        }
    }
}
