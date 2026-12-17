// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Bindings;

namespace Unity.U2D.Physics
{
    [NativeHeader("Modules/PhysicsCore2D/Core/PhysicsDestructor2D.h")]
    [StaticAccessor("PhysicsDestructor2D", StaticAccessorType.DoubleColon)]
    static class PhysicsDestructorScripting2D
    {
        [NativeMethod(Name = "Fragment", IsThreadSafe = true)] extern internal static PhysicsDestructor.InternalFragmentResult PhysicsDestructor_Fragment(PhysicsDestructor.FragmentGeometry target, ReadOnlySpan<Vector2> fragmentPoints, Allocator allocator);
        [NativeMethod(Name = "FragmentMasked", IsThreadSafe = true)] extern internal static PhysicsDestructor.InternalFragmentResult PhysicsDestructor_FragmentMasked(PhysicsDestructor.FragmentGeometry target, PhysicsDestructor.FragmentGeometry mask, ReadOnlySpan<Vector2> fragmentPoints, Allocator allocator);
        [NativeMethod(Name = "Slice", IsThreadSafe = true)] extern internal static PhysicsDestructor.InternalSliceResult PhysicsDestructor_Slice(PhysicsDestructor.FragmentGeometry target, Vector2 origin, Vector2 translation, Allocator allocator);
    }
}
