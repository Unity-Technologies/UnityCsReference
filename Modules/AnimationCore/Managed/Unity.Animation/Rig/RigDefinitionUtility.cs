// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;
using UnityEngine.Jobs;

namespace Unity.Animations
{
    /// <summary>
    /// Utility methods for rig definitions.
    /// </summary>
    public static class RigDefinitionUtility
    {
        /// <summary>
        /// Matches each bone of a rig to a transform in a hierarchy, and outputs the transforms in a
        /// TransformAccessArray.
        /// </summary>
        /// <remarks>
        /// The method searches the hierarchy under <paramref name="rootTransform"/>, including
        /// <paramref name="rootTransform"/> itself. A transform matches a bone when the <see cref="StringHash"/> of its
        /// path relative to <paramref name="rootTransform"/> equals the identifier of the bone.
        /// <paramref name="rootTransform"/> has an empty path. If several transforms have the same path, the first one
        /// in depth-first order is used, and the method logs a warning and ignores the others and their child
        /// transforms. For a rig that you build from clips with <see cref="RigBuilder"/>, which follows the same
        /// rule, pass the same root transform. Transforms that aren't bones, such as the animated object above the
        /// skeleton root, aren't bound.
        ///
        /// <paramref name="transformAccessArray"/> has one entry for each bone, indexed by bone index. The entry of a
        /// bone that has no matching transform is invalid. In an <see cref="IJobParallelForTransform"/>, the index
        /// that the job receives is the bone index, so use it to read the pose of the bone from an
        /// <see cref="AnimationStream"/>. Check <see cref="TransformAccess.isValid"/> before you write to the
        /// transform.
        ///
        /// The method allocates memory, so call it once when you set up, not every frame. You must call
        /// <see cref="TransformAccessArray.Dispose"/> on <paramref name="transformAccessArray"/> when you no longer
        /// need it.
        ///
        /// Use this method when you write the pose in a job that runs while the main thread does other work. To write
        /// the pose on the main thread, use
        /// <see cref="BindTransforms(ref RigDefinition, Transform, Allocator, out NativeArray{TransformHandle})"/>
        /// instead, because scheduling a job and waiting for it at once costs more than it saves.
        ///
        /// The following example animates a character in jobs each frame, and completes them before the frame
        /// renders. The last code block is the job that writes the pose to the transforms. The job isn't part of the
        /// API, so copy it into your project.
        /// </remarks>
        /// <example nocheck="true">
        /// <code lang="cs"><![CDATA[{code Modules/AnimationCore/Tests/UTFTests/Playmode/DocumentationExamples/CharacterAnimationExample.cs#AnimateCharacterInJobs}]]></code>
        /// </example>
        /// <example nocheck="true">
        /// <code lang="cs"><![CDATA[{code Modules/AnimationCore/Tests/UTFTests/Playmode/DocumentationExamples/WriteTransformsJob.cs#WriteTransformsJob}]]></code>
        /// </example>
        /// <param name="rigDefinition">The rig definition that contains the bones to bind.</param>
        /// <param name="rootTransform">
        /// The transform that the bone paths are relative to. The method searches the hierarchy under it, including
        /// itself.
        /// </param>
        /// <param name="transformAccessArray">
        /// The transform of each bone, indexed by bone index. You must dispose it.
        /// </param>
        /// <exception cref="ArgumentNullException"><paramref name="rootTransform"/> is null.</exception>
        public static void BindTransforms(
            ref RigDefinition rigDefinition,
            Transform rootTransform,
            out TransformAccessArray transformAccessArray)
        {
            BindTransforms(ref rigDefinition, rootTransform, Allocator.Temp, out NativeArray<TransformHandle> transformHandles);
            transformAccessArray = new TransformAccessArray(transformHandles);
            transformHandles.Dispose();
        }

        /// <summary>
        /// Matches each bone of a rig to a transform in a hierarchy, and outputs the transform handle of each bone.
        /// </summary>
        /// <remarks>
        /// The method searches the hierarchy under <paramref name="rootTransform"/>, including
        /// <paramref name="rootTransform"/> itself. A transform matches a bone when the <see cref="StringHash"/> of its
        /// path relative to <paramref name="rootTransform"/> equals the identifier of the bone.
        /// <paramref name="rootTransform"/> has an empty path. If several transforms have the same path, the first one
        /// in depth-first order is used, and the method logs a warning and ignores the others and their child
        /// transforms. For a rig that you build from clips with <see cref="RigBuilder"/>, which follows the same
        /// rule, pass the same root transform. Transforms that aren't bones, such as the animated object above the
        /// skeleton root, aren't bound.
        ///
        /// <paramref name="transformHandles"/> has one entry for each bone, indexed by bone index. The entry of a bone
        /// that has no matching transform is <see cref="TransformHandle.None"/>.
        ///
        /// Use this method when you need the <see cref="TransformHandle"/> of each bone, for example to add the
        /// transforms of several rigs to one <see cref="TransformAccessArray"/>. To get a
        /// <see cref="TransformAccessArray"/> for one rig, use
        /// <see cref="BindTransforms(ref RigDefinition, Transform, out TransformAccessArray)"/> instead.
        ///
        /// The method allocates memory, so call it once when you set up, not every frame. If a job reads
        /// <paramref name="transformHandles"/>, don't use <see cref="Allocator.Temp"/>.
        ///
        /// Each of the following examples is a `MonoBehaviour` that plays a clip on the hierarchy under its GameObject.
        /// It gets a rig definition and binds the transforms once. Each frame, it samples the clip into an animation
        /// stream and writes the pose to the transforms with a Burst-compiled function on the main thread. The first
        /// example builds the rig definition from the clip. The second example uses the rig definition that an Avatar
        /// stores. The last code block is the function that both examples use. The function isn't part of the API, so
        /// copy it into your project.
        /// </remarks>
        /// <example nocheck="true">
        /// <code lang="cs"><![CDATA[{code Modules/AnimationCore/Tests/UTFTests/Playmode/DocumentationExamples/SampleClipToTransformsExample.cs#SampleClipToTransforms}]]></code>
        /// </example>
        /// <example nocheck="true">
        /// <code lang="cs"><![CDATA[{code Modules/AnimationCore/Tests/UTFTests/Playmode/DocumentationExamples/SampleClipWithAvatarExample.cs#SampleClipWithAvatar}]]></code>
        /// </example>
        /// <example nocheck="true">
        /// <code lang="cs"><![CDATA[{code Modules/AnimationCore/Tests/UTFTests/Playmode/DocumentationExamples/WriteTransformsUtility.cs#WriteTransforms}]]></code>
        /// </example>
        /// <param name="rigDefinition">The rig definition that contains the bones to bind.</param>
        /// <param name="rootTransform">
        /// The transform that the bone paths are relative to. The method searches the hierarchy under it, including
        /// itself.
        /// </param>
        /// <param name="allocator">
        /// The allocator for <paramref name="transformHandles"/>. Use <see cref="Allocator.Persistent"/> or
        /// <see cref="Allocator.TempJob"/> if a job reads the array.
        /// </param>
        /// <param name="transformHandles">
        /// The transform handle of each bone, indexed by bone index. You must dispose it.
        /// </param>
        /// <exception cref="ArgumentNullException"><paramref name="rootTransform"/> is null.</exception>
        public static void BindTransforms(
            ref RigDefinition rigDefinition,
            Transform rootTransform,
            Allocator allocator,
            out NativeArray<TransformHandle> transformHandles)
        {
            if (rootTransform == null)
                throw new ArgumentNullException(nameof(rootTransform));

            ref var skeleton = ref rigDefinition.Skeleton;
            transformHandles = new NativeArray<TransformHandle>(skeleton.BoneCount, allocator);
            BindTransformsRecursive(ref skeleton, rootTransform, 0, transformHandles);
        }

        static void BindTransformsRecursive(
            ref Skeleton skeleton,
            Transform transform,
            uint pathHash,
            NativeArray<TransformHandle> transformHandles)
        {
            var boneIndex = skeleton.FindBoneIndex(pathHash);
            if (boneIndex >= 0)
            {
                if (transformHandles[boneIndex] != TransformHandle.None)
                {
                    Debug.LogWarning(
                        $"The transform '{transform.name}' has the same path as another transform. " +
                        "It and its children aren't bound.",
                        transform);
                    return;
                }

                transformHandles[boneIndex] = transform.transformHandle;
            }

            for (int i = 0; i < transform.childCount; ++i)
            {
                var child = transform.GetChild(i);

                // Same as native AppendPathToHash: the root path is empty, so its children have no separator
                var childPathHash = pathHash != 0 ? Crc32Utility.Append(pathHash, "/") : 0;
                childPathHash = Crc32Utility.Append(childPathHash, child.name);

                BindTransformsRecursive(ref skeleton, child, childPathHash, transformHandles);
            }
        }
    }
}
