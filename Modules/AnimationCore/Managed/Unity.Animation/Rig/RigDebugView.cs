// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace Unity.Animations
{
    class RigDebugView
    {
        UnityObjectRef<Avatar> m_Rig;

        delegate T[] RigReader<T>(ref RigDefinition rig);

        // Holds a reference to the rig while it is read
        T[] Read<T>(RigReader<T> read)
        {
            using var rig = m_Rig.Value.ToRigReference();
            return rig.IsValid ? read(ref rig.Value) : Array.Empty<T>();
        }

        public RigDebugView(UnityObjectRef<Avatar> rig)
        {
            m_Rig = rig;
        }

        public StringHash[] SkeletonIds => Read((ref RigDefinition rig) => rig.Skeleton.Ids.ToArray());

        public int[] SkeletonParentIndices => Read((ref RigDefinition rig) => rig.Skeleton.ParentIndexes.ToArray());

        public StringHash[] TranslationBindings => Read((ref RigDefinition rig) => rig.Bindings.TranslationBindings.ToArray());

        public StringHash[] RotationBindings => Read((ref RigDefinition rig) => rig.Bindings.RotationBindings.ToArray());

        public StringHash[] ScaleBindings => Read((ref RigDefinition rig) => rig.Bindings.ScaleBindings.ToArray());

        public StringHash[] FloatBindings => Read((ref RigDefinition rig) => rig.Bindings.FloatBindings.ToArray());

        public StringHash[] IntBindings => Read((ref RigDefinition rig) => rig.Bindings.IntBindings.ToArray());

        public unsafe float3[] TranslationDefaultValues => Read((ref RigDefinition rig) =>
        {
            var count = rig.Bindings.TranslationCurveCount / BindingSet.TranslationKeyFloatCount;

            float* floatPtr = (float*)rig.DefaultValues.GetUnsafePtr();
            var data = new Ptr<float3>((float3*)(floatPtr + rig.Bindings.TranslationSamplesOffset));

            float3[] values = new float3[count];
            for (int i = 0; i < count; i++)
                values[i] = data.GetRO(i);

            return values;
        });

        public unsafe quaternion[] RotationDefaultValues => Read((ref RigDefinition rig) =>
        {
            var count = rig.Bindings.RotationCurveCount / BindingSet.RotationKeyFloatCount;

            float* floatPtr = (float*)rig.DefaultValues.GetUnsafePtr();
            var data = new Ptr<quaternion4>((quaternion4*)(floatPtr + rig.Bindings.RotationSamplesOffset));

            quaternion[] values = new quaternion[count];
            for (int i = 0; i < count; i++)
            {
                int idx = i & 0x3; // equivalent to % 4
                ref readonly quaternion4 q4 = ref data.GetRO(i >> 2);
                values[i] = math.quaternion(q4.x[idx], q4.y[idx], q4.z[idx], q4.w[idx]);
            }

            return values;
        });

        public unsafe float3[] ScaleDefaultValues => Read((ref RigDefinition rig) =>
        {
            var count = rig.Bindings.ScaleCurveCount / BindingSet.ScaleKeyFloatCount;

            float* floatPtr = (float*)rig.DefaultValues.GetUnsafePtr();
            var data = new Ptr<float3>((float3*)(floatPtr + rig.Bindings.ScaleSamplesOffset));

            float3[] values = new float3[count];
            for (int i = 0; i < count; i++)
                values[i] = data.GetRO(i);

            return values;
        });

        public unsafe float[] FloatDefaultValues => Read((ref RigDefinition rig) =>
        {
            var count = rig.Bindings.FloatCurveCount / BindingSet.FloatKeyFloatCount;

            float* floatPtr = (float*)rig.DefaultValues.GetUnsafePtr();
            var data = new Ptr<float>((float*)(floatPtr + rig.Bindings.FloatSamplesOffset));

            float[] values = new float[count];
            for (int i = 0; i < count; i++)
                values[i] = data.GetRO(i);

            return values;
        });

        public unsafe int[] IntDefaultValues => Read((ref RigDefinition rig) =>
        {
            var count = rig.Bindings.IntCurveCount / BindingSet.IntKeyFloatCount;

            float* floatPtr = (float*)rig.DefaultValues.GetUnsafePtr();
            var data = new Ptr<int>((int*)(floatPtr + rig.Bindings.IntSamplesOffset));

            int[] values = new int[count];
            for (int i = 0; i < count; i++)
                values[i] = data.GetRO(i);

            return values;
        });
    }
}
