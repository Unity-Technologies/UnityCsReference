// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Globalization;
using System.Runtime.InteropServices;
using UnityEngine.Bindings;

namespace UnityEngine.UIElements
{
    /// <summary>
    /// Provides rotation information for visual elements that rotates around the <see cref="TransformOrigin"/>. Positive values represent clockwise rotation.
    /// </summary>
    [Serializable, StructLayout(LayoutKind.Sequential)]
    public partial struct Rotate : IEquatable<Rotate>
    {
        /// <summary>
        /// Create a Rotate struct that corresponds to a rotation around the specified axis by the provided <see cref="Angle"/>.
        /// </summary>
        /// <remarks>3D rotations are only expected to work on world space panels and will cause masking issues on overlay panels.</remarks>
        public Rotate(Angle angle, Vector3 axis)
        {
            m_Angle = angle;
            m_Axis = axis;
            m_IsNone = false;
        }

        /// <summary>
        /// Create a Rotate struct that correspond to a rotation around the z axis by the provided <see cref="Angle"/>.
        /// </summary>
        public Rotate(Angle angle)
        {
            m_Angle = angle;
            m_Axis = Vector3.forward;
            m_IsNone = false;
        }

        /// <summary>
        /// Create a Rotate struct that corresponds to a rotation specified by the provided <see cref="Quaternion"/>.
        /// </summary>
        /// <remarks>3D rotations are only expected to work on world space panels and will cause masking issues on overlay panels.</remarks>
        public Rotate(Quaternion quaternion)
        {

            quaternion.ToAngleAxis(out float angle, out Vector3 axis);
            m_Angle = angle;
            m_Axis = axis;
            m_IsNone = false;
        }


        [VisibleToOtherModules("UnityEngine.UIElementsControlsModule")]
        internal static Rotate Initial()
        {
            return new Rotate(0);
        }

        /// <summary>
        /// Return a value of <see cref="Rotate"/> that applies no rotation
        /// </summary>
        public static Rotate None()
        {
            Rotate none = Initial();
            none.m_IsNone = true;
            return none;
        }

        /// <summary>
        /// The angle applied by the rotation. Positive values represent clockwise rotation and negative values represent counterclockwise rotation.
        /// </summary>
        public Angle angle
        {
            get => m_Angle;
            set => m_Angle = value;
        }

        [VisibleToOtherModules("UnityEditor.UIToolkitAuthoringModule", "UnityEngine.UIElementsControlsModule")]
        internal Vector3 axis
        {
            get => m_Axis;
            set => m_Axis = value;
        }

        [SerializeField]
        private Angle m_Angle;
        [SerializeField]
        private Vector3 m_Axis;
        [SerializeField]
        private bool m_IsNone;

        internal bool IsNone() => m_IsNone;

        /// <undoc/>
        public static bool operator==(Rotate lhs, Rotate rhs)
        {
            return lhs.m_Angle == rhs.m_Angle && lhs.m_Axis == rhs.m_Axis && lhs.m_IsNone == rhs.m_IsNone;
        }

        /// <undoc/>
        public static bool operator!=(Rotate lhs, Rotate rhs)
        {
            return !(lhs == rhs);
        }

        /// <undoc/>
        public bool Equals(Rotate other)
        {
            return m_Angle.Equals(other.m_Angle) && m_Axis.Equals(other.m_Axis) && m_IsNone == other.m_IsNone;
        }

        /// <undoc/>
        public override bool Equals(object obj)
        {
            return obj is Rotate other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return (m_Angle.GetHashCode() * 793) ^ (m_Axis.GetHashCode() * 791) ^ (m_IsNone.GetHashCode() * 197);
            }
        }

        public override string ToString()
        {
            return $"{m_Angle.ToString()} {m_Axis.ToString()}";
        }

        internal Quaternion ToQuaternion()
        {
            return Quaternion.AngleAxis(m_Angle.ToDegrees(), m_Axis);
        }

        /// <undoc/>
        public static implicit operator Rotate(Quaternion v)
        {
            return new Rotate(v);
        }

        /// <undoc/>
        public static implicit operator Rotate(Angle a)
        {
            return new Rotate(a);
        }
    }
}
