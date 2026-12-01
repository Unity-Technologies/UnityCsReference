// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using Unity.Burst.CompilerServices;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine;

namespace Unity.Entities
{
    /// <summary>
    /// Gets the <see cref="Entity"/> behind an <see cref="EntityId"/>.
    /// </summary>
    [GenerateTestsForBurstCompatibility]
    public static unsafe class EntityIdExtensions
    {
        /// <summary>
        /// Gets the entity that an <see cref="EntityId"/> identifies.
        /// </summary>
        /// <remarks>
        /// The entity has the same index and version as the EntityId, so this costs nothing beyond the check that the
        /// entity exists, which only runs when collections checks are enabled. <see cref="EntityId.None"/> gives
        /// <see cref="Entity.Null"/>. Use <see cref="TryGetEntity"/> when the EntityId might identify an object that
        /// isn't an entity.
        /// </remarks>
        /// <param name="entityId">The EntityId.</param>
        /// <returns>The entity with the same index and version.</returns>
        /// <exception cref="ArgumentException">Thrown if the EntityId isn't <see cref="EntityId.None"/> and the entity
        /// doesn't exist. Only thrown when collections checks are enabled.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Entity GetEntity(this EntityId entityId)
        {
            var entity = UnsafeUtility.As<EntityId, Entity>(ref entityId);
            CheckExists(entity);
            return entity;
        }

        /// <summary>
        /// Gets the entity that an <see cref="EntityId"/> identifies, if that entity exists.
        /// </summary>
        /// <param name="entityId">The EntityId.</param>
        /// <param name="entity">The entity with the same index and version, or <see cref="Entity.Null"/> if it
        /// doesn't exist.</param>
        /// <returns>True if the entity exists in a <see cref="World"/>.</returns>
        public static bool TryGetEntity(this EntityId entityId, out Entity entity)
        {
            entity = UnsafeUtility.As<EntityId, Entity>(ref entityId);
            if (EntityComponentStore.GetArchetypeOrNull(entity) != null)
                return true;
            entity = Entity.Null;
            return false;
        }

        [Conditional("ENABLE_UNITY_COLLECTIONS_CHECKS"), Conditional("UNITY_DOTS_DEBUG")]
        static void CheckExists(Entity entity)
        {
            if (Hint.Unlikely(entity != Entity.Null && EntityComponentStore.GetArchetypeOrNull(entity) == null))
                ThrowDoesNotExist(entity);
        }

        static void ThrowDoesNotExist(Entity entity)
        {
            throw new ArgumentException($"{entity} doesn't exist in any World.");
        }
    }
}
