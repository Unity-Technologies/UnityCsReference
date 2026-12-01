// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System.Runtime.CompilerServices;
using Unity.Collections;
using Unity.Mathematics;

namespace Unity.Animations
{
    [GenerateTestsForBurstCompatibility]
    internal static partial class MathUtility
    {
        internal const float k_OneOverTwoPI = 0.159154943091895335768883763372514362f;
        internal const float k_InversePI = 0.318309886183790671537767526745028724068f; // 1 / PI

        // rsqrt normalisation perturbs the dot of two opposite directions by up to ~3e-7, so EPSILON cannot separate them from noise.
        internal const float k_OppositeDirectionsTolerance = 1e-6f;

        // FIXME: Added this temporarily because the math.AffineTransform.identity
        // is unstable in IL2CPP builds and returns default values rather than the identity.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static AffineTransform affineIdentity() =>
            math.AffineTransform(float3.zero, float3x3.identity);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static float3 one() => new float3(1f);

        /// <summary>
        /// Returns the sign of x.
        /// <remark>Contrary to <see cref="Unity.Mathematics.math.sign(float)"/> this function returns 1 for x >= 0 otherwise -1.</remark>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static float sgn(float x) => math.select(1f, -1f, x < 0f);

        /// <summary>
        /// Returns the sign of x.
        /// <remark>Contrary to <see cref="Unity.Mathematics.math.sign(double)"/> this function returns 1 for x >= 0 otherwise -1.</remark>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static double sgn(double x) => math.select(1.0, -1.0, x < 0.0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static quaternion scaleMulQuat(float3 scale, quaternion q)
        {
            float3 s = math.chgsign(one(), scale);
            return math.chgsign(q.value, new float4(s.yxx * s.zzy, 0f));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static quaternion add(quaternion p, quaternion q) =>
            p.value + (math.chgsign(q.value, math.dot(p.value, q.value)));

        // returns the weighted quaternion. This is very useful for additive blending.
        // var result = math.mul(basevalue, quaternionWeight(layerValue, 0.5F))
        // q must be normalized
        // returns a normalized quaternion
        // Not a slerp: scaling the vector part matches Mecanim's QuatWeight (vec-quat.h) bit for bit, which blending relies on for parity.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static quaternion quatWeight(quaternion q, float weight) =>
            math.normalizesafe(math.quaternion(math.float4(q.value.xyz * weight, q.value.w)));

        internal static RigidTransform rigidPow(RigidTransform x, uint pow)
        {
            var ret = RigidTransform.identity;

            while (pow > 0)
            {
                if ((pow & 1) == 1)
                    ret = math.mul(ret, x);

                x = math.mul(x, x);
                pow >>= 1;
            }

            return ret;
        }

        /// <summary>
        /// Creates a rotation which rotates from vectors A to B. Input vectors can be either normalized or not,
        /// function will return a normalized quaternion. Returns identity on null input vectors.
        /// An optional rotation hint axis will be used to compute a 180 rotation when input vectors are colinear but pointing in opposite directions.
        /// When not specified or null, identity will be returned.
        /// </summary>
        /// <param name="a">Vector A</param>
        /// <param name="b">Vector B</param>
        /// <param name="axisHint">Optional hint to specify which rotation axis to take when input vectors A and B are colinear but pointing in opposite directions.</param>
        /// <returns>The rotation which rotates vector A to vector B.</returns>
        internal static quaternion fromToSafe(float3 a, float3 b, float3 axisHint = default)
        {
            // If input vectors are opposite, return PI rotation using axisHint. When not specified identity rotation will be returned.
            // (quaternion.FromToRotationSafe would pick an arbitrary perpendicular axis instead.)
            var aLenSq = math.lengthsq(a);
            var bLenSq = math.lengthsq(b);
            if (aLenSq < math.FLT_MIN_NORMAL || bLenSq < math.FLT_MIN_NORMAL)
                return quaternion.identity;

            if (math.dot(math.rsqrt(aLenSq) * a, math.rsqrt(bLenSq) * b) < -1f + k_OppositeDirectionsTolerance)
            {
                var hintLenSq = math.lengthsq(axisHint);
                return math.select(quaternion.AxisAngle(math.rsqrt(hintLenSq) * axisHint, math.PI).value, quaternion.identity.value, hintLenSq < math.FLT_MIN_NORMAL);
            }

            return quaternion.FromToRotationSafe(a, b);
        }

        /// <summary>
        /// Returns the smallest signed angle between two input angles in degrees
        /// </summary>
        /// <param name="from">From angle in degrees</param>
        /// <param name="to">To angle in degrees</param>
        /// <returns>Signed angle in degrees</returns>
        internal static float deltaAngleDegrees(float from, float to)
        {
            // Normalize angles to [-360, 360] to avoid float imprecision and overflow
            to %= 360;
            from %= 360;
            var diff = (to - from + 180) % 360 - 180;
            return math.select(diff, diff + 360, diff < -180);
        }

        static float3 eulerReorder(float3 euler, math.RotationOrder order)
        {
            switch (order)
            {
                case math.RotationOrder.XZY:
                    return euler.xzy;
                case math.RotationOrder.YZX:
                    return euler.yzx;
                case math.RotationOrder.YXZ:
                    return euler.yxz;
                case math.RotationOrder.ZXY:
                    return euler.zxy;
                case math.RotationOrder.ZYX:
                    return euler.zyx;
                default:
                    return euler;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static float3 eulerReorderBack(float3 euler, math.RotationOrder order)
        {
            switch (order)
            {
                case math.RotationOrder.XZY:
                    return euler.xzy;
                case math.RotationOrder.YZX:
                    return euler.zxy;
                case math.RotationOrder.YXZ:
                    return euler.yxz;
                case math.RotationOrder.ZXY:
                    return euler.yzx;
                case math.RotationOrder.ZYX:
                    return euler.zyx;
                case math.RotationOrder.XYZ:
                default:
                    return euler;
            }
        }

        internal static float3 alternateEuler(float3 euler, math.RotationOrder order = math.RotationOrder.Default)
        {
            float3 eulerAlt = eulerReorder(euler, order);
            //avoid incorrect results when yaw gets close to a 90degree congruence
            if (math.abs(eulerAlt.y % math.PIHALF) < 1e-4)
                return euler;

            if(eulerAlt.y is < math.PIHALF and > -math.PIHALF)
            {
                eulerAlt = math.chgsign(eulerAlt, math.float3(1, -1, 1));
                eulerAlt += math.PI;
            }
            else
            {
                eulerAlt += math.PI;
                eulerAlt = math.chgsign(eulerAlt, math.float3(1, -1, 1));
            }
            return eulerReorderBack(eulerAlt, order);
        }

        static float3 syncEuler(float3 euler, float3 eulerHint)
        {
            return euler + math.round((eulerHint - euler) * k_OneOverTwoPI) * math.PI2;
        }

        /// <summary>
        /// Calculates the closest euler value to a given quaternion based on a euler hint value.
        /// If the euler hint value matches its quaternion counterpart, then the euler hint
        /// will be used. If not, the euler hint is discarded, and the quaternion is converted
        /// to euler.
        /// </summary>
        /// <param name="q">Quaternion input</param>
        /// <param name="eulerHint">Euler hint</param>
        /// <param name="order">Rotation order</param>
        /// <returns>Euler result</returns>
        internal static float3 closestEuler(quaternion q, float3 eulerHint, math.RotationOrder order = math.RotationOrder.Default)
        {
            float3 euler = math.Euler(q, order);

            var qHint = quaternion.Euler(eulerHint, order);
            var angleDiff = math.degrees(math.angle(q, qHint));

            return math.select(closestEuler(euler, eulerHint, order), eulerHint, angleDiff < 1e-3f);
        }

        /// <summary>
        /// Synchronizes the euler value with the specified euler hint. Either picks the
        /// current euler value or its alternate equivalent counterpart depending on the value
        /// closest to the euler hint.
        /// </summary>
        /// <param name="euler">Euler input</param>
        /// <param name="eulerHint">Euler hint</param>
        /// <param name="order">Rotation order</param>
        /// <returns>Euler result</returns>
        internal static float3 closestEuler(float3 euler, float3 eulerHint, math.RotationOrder order = math.RotationOrder.Default)
        {
            float3 eulerSynced = syncEuler(euler, eulerHint);
            float3 altEulerSynced = syncEuler(alternateEuler(euler, order), eulerHint);

            float3 diff = eulerSynced - eulerHint;
            float3 altDiff = altEulerSynced - eulerHint;

            return math.select(altEulerSynced, eulerSynced, math.dot(diff, diff) <= math.dot(altDiff, altDiff));
        }

        /// <summary>
        /// Extracts the scale from a matrix given its rotation.
        /// </summary>
        /// <param name="r">The rotation</param>
        /// <param name="rs">The matrix containing the rotation and scale.</param>
        /// <returns>The extracted scale.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static float3 extractScale(in quaternion r, in float3x3 rs)
        {
            float3x3 scaleMat = math.mul(math.float3x3(math.conjugate(r)), rs);
            return math.float3(scaleMat.c0.x, scaleMat.c1.y, scaleMat.c2.z);
        }

        /// <summary>Returns the rotation axis scaled by the rotation angle in radians, using the shortest arc.</summary>
        /// <remarks>Matches math::quatToAngularDisplacement in Mecanim, except that it always takes the shortest arc.</remarks>
        internal static float3 toAngularDisplacement(quaternion rotation)
        {
            var q = math.normalize(rotation).value;
            q = math.select(q, -q, q.w < 0f);
            var length = math.length(q.xyz);
            if (length == 0f)
                return float3.zero;
            return q.xyz * (2f * math.asin(math.min(length, 1f)) / length);
        }
    }
}
