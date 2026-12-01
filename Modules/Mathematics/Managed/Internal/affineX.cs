// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System.Runtime.CompilerServices;
using UnityEngine.Bindings;

namespace Unity.Mathematics
{
    // Mirrors math::affineX in Modules/Mathematics/Include/Mathematics/Simd/vec-affine-type.h. Native's float3 is a
    // 16-byte SIMD vector, so the rotation-scale columns and the translation are float4 here too: with float3, Burst
    // moves lanes in and out of vector registers at every step of a hierarchy traversal. The w lanes are undefined.
    [VisibleToOtherModules("UnityEngine.EntitiesModule")]
    internal struct affineX
    {
        internal float4 c0;
        internal float4 c1;
        internal float4 c2;
        internal float4 t;

        internal affineX(float4 t, float4 c0, float4 c1, float4 c2)
        {
            this.c0 = c0;
            this.c1 = c1;
            this.c2 = c2;
            this.t = t;
        }

        [VisibleToOtherModules("UnityEngine.EntitiesModule")]
        public static implicit operator float4x4(affineX a)
        {
            return new float4x4(
                new float4(a.c0.xyz, 0f),
                new float4(a.c1.xyz, 0f),
                new float4(a.c2.xyz, 0f),
                new float4(a.t.xyz, 1.0f));
        }
    }

    public static partial class math
    {
        // Mirrors math::quatToMatrix(const float4&, float3x3&) in
        // Modules/Mathematics/Include/Mathematics/Simd/vec-quat.h, term for term.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static void quatToMatrix(float4 q, out float4 c0, out float4 c1, out float4 c2)
        {
            float4 yxw = q.yxww;
            float4 zwx = q.zwxx;
            float4 wzy = q.wzyy;

            c0 = new float4(-2f, 2f, -2f, 0f) * q.y * yxw + new float4(-2f, 2f, 2f, 0f) * q.z * zwx +
                new float4(1f, 0f, 0f, 0f);
            c1 = new float4(-2f, -2f, 2f, 0f) * q.z * wzy + new float4(2f, -2f, 2f, 0f) * q.x * yxw +
                new float4(0f, 1f, 0f, 0f);
            c2 = new float4(2f, -2f, -2f, 0f) * q.x * zwx + new float4(2f, 2f, -2f, 0f) * q.y * wzy +
                new float4(0f, 0f, 1f, 0f);
        }

        // Mirrors math::mul(const float3x3&, const float3&) in
        // Modules/Mathematics/Include/Mathematics/Simd/vec-matrix.h, including its order of additions, which differs
        // from Unity.Mathematics' mul(float3x3, float3).
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static float4 mulRS(in affineX a, float4 v)
        {
            return a.c0 * v.x + (a.c1 * v.y + a.c2 * v.z);
        }

        // Mirrors math::convert(const trsX&, affineX&) in Modules/Mathematics/Include/Mathematics/Simd/vec-transform.h.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        [VisibleToOtherModules("UnityEngine.EntitiesModule")]
        internal static affineX convert(in trsX trs)
        {
            quatToMatrix(trs.q, out float4 c0, out float4 c1, out float4 c2);
            float4 s = trs.s4;
            return new affineX(trs.t4, c0 * s.x, c1 * s.y, c2 * s.z);
        }

        // Mirrors math::inverse(const trsX&, affineX&) in Modules/Mathematics/Include/Mathematics/Simd/vec-transform.h.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        [VisibleToOtherModules("UnityEngine.EntitiesModule")]
        internal static affineX inverse(in trsX trs)
        {
            // native quatConj is chgsign, which flips sign bits
            float4 conj = asfloat(asuint(trs.q) ^ new uint4(0x80000000u, 0x80000000u, 0x80000000u, 0u));
            quatToMatrix(conj, out float4 c0, out float4 c1, out float4 c2);
            float4 invS = inverseScale(trs.s4);
            var rs = new affineX(default, c0 * invS, c1 * invS, c2 * invS);
            rs.t = mulRS(rs, -trs.t4);
            return rs;
        }

        // Mirrors math::inverseScale(float3 const&, float) in
        // Modules/Mathematics/Include/Mathematics/Simd/vec-matrix.h, with epsilon_scale() == 1e-9f from
        // vec-const.h. Components too small to invert become 0 rather than infinity. Note native's rcp is only
        // bit-exact off ARM: on NEON it is vrecpeq plus two Newton-Raphson steps (vec-math.h:1180), so exact parity
        // with native was never platform-independent here anyway.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static float3 inverseScale(float3 s)
        {
            const float epsilonScale = 1e-9f;
            return select(rcp(s), new float3(0.0f), abs(s) < epsilonScale);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static float4 inverseScale(float4 s)
        {
            const float epsilonScale = 1e-9f;
            return select(rcp(s), new float4(0.0f), abs(s) < epsilonScale);
        }

        // Mirrors math::mul(const affineX&, const affineX&) in
        // Modules/Mathematics/Include/Mathematics/Simd/vec-affine.h.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        [VisibleToOtherModules("UnityEngine.EntitiesModule")]
        internal static affineX mul(in affineX a, in affineX b)
        {
            return new affineX(a.t + mulRS(a, b.t), mulRS(a, b.c0), mulRS(a, b.c1), mulRS(a, b.c2));
        }
    }
}
