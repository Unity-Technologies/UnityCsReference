// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;
using Unity.Transforms;

namespace Unity.Entities
{
    // Transform set dependencies, one per query bit: each deduplicated EntityQueryData in a World that requires
    // TransformRef gets a query bit, and the bit's TransformSet type stands in for the query in the component
    // dependency manager. No entity has these components. Queries past the last bit share it.
    internal struct TransformSet00 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet01 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet02 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet03 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet04 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet05 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet06 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet07 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet08 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet09 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet10 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet11 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet12 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet13 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet14 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet15 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet16 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet17 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet18 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet19 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet20 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet21 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet22 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet23 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet24 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet25 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet26 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet27 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet28 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet29 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet30 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet31 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet32 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet33 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet34 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet35 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet36 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet37 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet38 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet39 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet40 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet41 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet42 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet43 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet44 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet45 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet46 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet47 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet48 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet49 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet50 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet51 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet52 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet53 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet54 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet55 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet56 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet57 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet58 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet59 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet60 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet61 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet62 : IComponentData
    {
        internal byte m_Unused;
    }

    internal struct TransformSet63 : IComponentData
    {
        internal byte m_Unused;
    }

    [BurstCompile]
    internal static unsafe class TransformQuerySets
    {
        internal const int QueryBitCount = 64;
        internal const byte NoQueryBit = 0xFF;

        struct TransformSetTypeTable
        {
            internal fixed int TypeIndexValues[QueryBitCount];

            // Indexed by TypeIndex.Index: the query bit for the TransformSet types, NoQueryBit for every other type.
            // Inline rather than allocated, so the SharedStatic owns it and nothing has to free it.
            internal fixed byte QueryBitByTypeIndex[TypeManager.MaximumTypesCount];
        }

        struct TransformSetTypeTableKey
        {
        }

        static readonly SharedStatic<TransformSetTypeTable> s_TransformSetTypeTable = SharedStatic<TransformSetTypeTable>.GetOrCreate<TransformSetTypeTableKey>();

        struct RescanMarkerKey
        {
        }

        // Shared, so that Burst callers of Rescan record it too: Burst can't create the marker itself.
        static readonly SharedStatic<EntitiesProfilerMarker> s_RescanMarker = SharedStatic<EntitiesProfilerMarker>.GetOrCreate<RescanMarkerKey>();

        internal static TypeIndex GetTransformSetTypeIndex(int queryBit)
        {
            return new TypeIndex { Value = s_TransformSetTypeTable.Data.TypeIndexValues[queryBit] };
        }

        internal static bool IsTransformSetType(TypeIndex typeIndex)
        {
            return s_TransformSetTypeTable.Data.QueryBitByTypeIndex[typeIndex.Index] != NoQueryBit;
        }

        // Returns the query bit of a TransformSet pseudocomponent, or -1 if typeIndex is not one of them.
        // For example TransformSet17 => 17
        internal static int GetQueryBit(TypeIndex typeIndex)
        {
            byte queryBit = s_TransformSetTypeTable.Data.QueryBitByTypeIndex[typeIndex.Index];
            return queryBit == NoQueryBit ? -1 : queryBit;
        }

        internal static void Initialize()
        {
            s_RescanMarker.Data = new EntitiesProfilerMarker("TransformQuerySets.Rescan");
            ref var table = ref s_TransformSetTypeTable.Data;
            table.TypeIndexValues[0] = TypeManager.GetTypeIndex<TransformSet00>().Value;
            table.TypeIndexValues[1] = TypeManager.GetTypeIndex<TransformSet01>().Value;
            table.TypeIndexValues[2] = TypeManager.GetTypeIndex<TransformSet02>().Value;
            table.TypeIndexValues[3] = TypeManager.GetTypeIndex<TransformSet03>().Value;
            table.TypeIndexValues[4] = TypeManager.GetTypeIndex<TransformSet04>().Value;
            table.TypeIndexValues[5] = TypeManager.GetTypeIndex<TransformSet05>().Value;
            table.TypeIndexValues[6] = TypeManager.GetTypeIndex<TransformSet06>().Value;
            table.TypeIndexValues[7] = TypeManager.GetTypeIndex<TransformSet07>().Value;
            table.TypeIndexValues[8] = TypeManager.GetTypeIndex<TransformSet08>().Value;
            table.TypeIndexValues[9] = TypeManager.GetTypeIndex<TransformSet09>().Value;
            table.TypeIndexValues[10] = TypeManager.GetTypeIndex<TransformSet10>().Value;
            table.TypeIndexValues[11] = TypeManager.GetTypeIndex<TransformSet11>().Value;
            table.TypeIndexValues[12] = TypeManager.GetTypeIndex<TransformSet12>().Value;
            table.TypeIndexValues[13] = TypeManager.GetTypeIndex<TransformSet13>().Value;
            table.TypeIndexValues[14] = TypeManager.GetTypeIndex<TransformSet14>().Value;
            table.TypeIndexValues[15] = TypeManager.GetTypeIndex<TransformSet15>().Value;
            table.TypeIndexValues[16] = TypeManager.GetTypeIndex<TransformSet16>().Value;
            table.TypeIndexValues[17] = TypeManager.GetTypeIndex<TransformSet17>().Value;
            table.TypeIndexValues[18] = TypeManager.GetTypeIndex<TransformSet18>().Value;
            table.TypeIndexValues[19] = TypeManager.GetTypeIndex<TransformSet19>().Value;
            table.TypeIndexValues[20] = TypeManager.GetTypeIndex<TransformSet20>().Value;
            table.TypeIndexValues[21] = TypeManager.GetTypeIndex<TransformSet21>().Value;
            table.TypeIndexValues[22] = TypeManager.GetTypeIndex<TransformSet22>().Value;
            table.TypeIndexValues[23] = TypeManager.GetTypeIndex<TransformSet23>().Value;
            table.TypeIndexValues[24] = TypeManager.GetTypeIndex<TransformSet24>().Value;
            table.TypeIndexValues[25] = TypeManager.GetTypeIndex<TransformSet25>().Value;
            table.TypeIndexValues[26] = TypeManager.GetTypeIndex<TransformSet26>().Value;
            table.TypeIndexValues[27] = TypeManager.GetTypeIndex<TransformSet27>().Value;
            table.TypeIndexValues[28] = TypeManager.GetTypeIndex<TransformSet28>().Value;
            table.TypeIndexValues[29] = TypeManager.GetTypeIndex<TransformSet29>().Value;
            table.TypeIndexValues[30] = TypeManager.GetTypeIndex<TransformSet30>().Value;
            table.TypeIndexValues[31] = TypeManager.GetTypeIndex<TransformSet31>().Value;
            table.TypeIndexValues[32] = TypeManager.GetTypeIndex<TransformSet32>().Value;
            table.TypeIndexValues[33] = TypeManager.GetTypeIndex<TransformSet33>().Value;
            table.TypeIndexValues[34] = TypeManager.GetTypeIndex<TransformSet34>().Value;
            table.TypeIndexValues[35] = TypeManager.GetTypeIndex<TransformSet35>().Value;
            table.TypeIndexValues[36] = TypeManager.GetTypeIndex<TransformSet36>().Value;
            table.TypeIndexValues[37] = TypeManager.GetTypeIndex<TransformSet37>().Value;
            table.TypeIndexValues[38] = TypeManager.GetTypeIndex<TransformSet38>().Value;
            table.TypeIndexValues[39] = TypeManager.GetTypeIndex<TransformSet39>().Value;
            table.TypeIndexValues[40] = TypeManager.GetTypeIndex<TransformSet40>().Value;
            table.TypeIndexValues[41] = TypeManager.GetTypeIndex<TransformSet41>().Value;
            table.TypeIndexValues[42] = TypeManager.GetTypeIndex<TransformSet42>().Value;
            table.TypeIndexValues[43] = TypeManager.GetTypeIndex<TransformSet43>().Value;
            table.TypeIndexValues[44] = TypeManager.GetTypeIndex<TransformSet44>().Value;
            table.TypeIndexValues[45] = TypeManager.GetTypeIndex<TransformSet45>().Value;
            table.TypeIndexValues[46] = TypeManager.GetTypeIndex<TransformSet46>().Value;
            table.TypeIndexValues[47] = TypeManager.GetTypeIndex<TransformSet47>().Value;
            table.TypeIndexValues[48] = TypeManager.GetTypeIndex<TransformSet48>().Value;
            table.TypeIndexValues[49] = TypeManager.GetTypeIndex<TransformSet49>().Value;
            table.TypeIndexValues[50] = TypeManager.GetTypeIndex<TransformSet50>().Value;
            table.TypeIndexValues[51] = TypeManager.GetTypeIndex<TransformSet51>().Value;
            table.TypeIndexValues[52] = TypeManager.GetTypeIndex<TransformSet52>().Value;
            table.TypeIndexValues[53] = TypeManager.GetTypeIndex<TransformSet53>().Value;
            table.TypeIndexValues[54] = TypeManager.GetTypeIndex<TransformSet54>().Value;
            table.TypeIndexValues[55] = TypeManager.GetTypeIndex<TransformSet55>().Value;
            table.TypeIndexValues[56] = TypeManager.GetTypeIndex<TransformSet56>().Value;
            table.TypeIndexValues[57] = TypeManager.GetTypeIndex<TransformSet57>().Value;
            table.TypeIndexValues[58] = TypeManager.GetTypeIndex<TransformSet58>().Value;
            table.TypeIndexValues[59] = TypeManager.GetTypeIndex<TransformSet59>().Value;
            table.TypeIndexValues[60] = TypeManager.GetTypeIndex<TransformSet60>().Value;
            table.TypeIndexValues[61] = TypeManager.GetTypeIndex<TransformSet61>().Value;
            table.TypeIndexValues[62] = TypeManager.GetTypeIndex<TransformSet62>().Value;
            table.TypeIndexValues[63] = TypeManager.GetTypeIndex<TransformSet63>().Value;

            fixed (byte* queryBitByTypeIndex = table.QueryBitByTypeIndex)
            {
                UnsafeUtility.MemSet(queryBitByTypeIndex, NoQueryBit, TypeManager.MaximumTypesCount);
            }
            for (int i = 0; i < QueryBitCount; i++)
            {
                var typeIndex = new TypeIndex { Value = table.TypeIndexValues[i] };
                table.QueryBitByTypeIndex[typeIndex.Index] = (byte)i;
            }
            fixed (int* typeIndexValues = table.TypeIndexValues)
            {
                EntitiesTransformDependencyBindings.SetTransformSetTypeIndices(typeIndexValues, QueryBitCount);
            }
        }

        internal const int MaxInputDependencyTypes = QueryBitCount + 2;

        // Fill inputTypes with the type indices that this query must wait on, besides its own transform set:
        // - any intersecting query's transform set
        // - the component-wide TransformRef dependency
        // - the NativeJobsOnGameObjectTransforms pseudocomponent, if the query can match GameObjects
        // Returns how many it wrote. inputTypes needs MaxInputDependencyTypes entries.
        internal static int GetInputDependencyTypes(EntityComponentStore* store, int queryBit, TypeIndex* inputTypes)
        {
            int count = 0;
            ulong neighbors = store->m_QueryIntersectionGraph.Neighbors[queryBit] & ~(1ul << queryBit);
            for (ulong bits = neighbors; bits != 0; bits &= bits - 1)
                inputTypes[count++] = GetTransformSetTypeIndex(math.tzcnt(bits));
            inputTypes[count++] = TypeManager.GetTypeIndex<TransformRef>();
            if ((store->m_QueryIntersectionGraph.GameObjectQueries & (1ul << queryBit)) != 0)
                inputTypes[count++] = TypeManager.GetTypeIndex<NativeJobsOnGameObjectTransforms>();
            return count;
        }

        internal static void AddToHierarchy(EntityComponentStore* store, TransformHierarchy* hierarchy, ulong queries)
        {
            store->m_QueryIntersectionGraph.AddQueries(hierarchy->transformQueryMask, queries);
            hierarchy->transformQueryMask |= queries;
        }

        // Recomputes the queries of every hierarchy that has entities with TransformRef, and the neighbor graph,
        // from the archetypes that have entities now. Masks only grow between passes, and a pass is what shrinks
        // them again after entities leave archetypes or hierarchies. It runs after structural changes of TransformRef
        // entities, which complete every job, so no job is in flight under a mask that loses bits.
        internal static void Rescan(EntityComponentStore* store)
        {
            QueryIntersectionGraph* graph = &store->m_QueryIntersectionGraph;
            int orderVersion = store->GetComponentTypeOrderVersion(TypeManager.GetTypeIndex<TransformRef>());
            if (graph->NeedsFullRescan == 0 && orderVersion == graph->RescannedTransformRefOrderVersion)
                return;
            using (s_RescanMarker.Data.Auto())
                RecomputeTransformQueryReach(store);
            graph->NeedsFullRescan = 0;
            graph->RescannedTransformRefOrderVersion = orderVersion;
        }

        // Three passes over the TransformRef entities, so no map from hierarchy to mask is needed: clear the masks of
        // their hierarchies, OR in their archetype masks, then add each hierarchy's mask to the graph.
        [BurstCompile]
        static void RecomputeTransformQueryReach(EntityComponentStore* store)
        {
            QueryIntersectionGraph* graph = &store->m_QueryIntersectionGraph;
            var transformRefType = TypeManager.GetTypeIndex<TransformRef>();
            var neighbors = stackalloc ulong[QueryBitCount];
            UnsafeUtility.MemClear(neighbors, sizeof(ulong) * QueryBitCount);
            for (int pass = 0; pass < 3; pass++)
            {
                for (int a = 0; a < store->m_Archetypes.Length; a++)
                {
                    var archetype = store->m_Archetypes.Ptr[a];
                    ulong mask = archetype->TransformQueryMask;
                    if (mask == 0 || archetype->EntityCount == 0)
                        continue;
                    if (pass == 0)
                        AddClique(neighbors, mask);
                    int indexInTypeArray = ChunkDataUtility.GetIndexInTypeArray(archetype, transformRefType);
                    if (indexInTypeArray == -1)
                        continue;
                    for (int c = 0; c < archetype->Chunks.Count; c++)
                    {
                        var unions = (TransformUnion*)ChunkDataUtility.GetComponentDataRO(archetype->Chunks[c], archetype, 0,
                            indexInTypeArray);
                        int count = archetype->Chunks.GetChunkEntityCount(c);
                        for (int i = 0; i < count; i++)
                        {
                            if (unions[i]._HasHierarchy == 0)
                                continue;
                            var hierarchy = unions[i]._UnsafeTransformHierarchyPointer;
                            if (pass == 0)
                                hierarchy->transformQueryMask = 0;
                            else if (pass == 1)
                                hierarchy->transformQueryMask |= mask;
                            else
                                AddClique(neighbors, hierarchy->transformQueryMask);
                        }
                    }
                }
            }

            bool changed = false;
            for (int i = 0; i < QueryBitCount; i++)
            {
                changed |= graph->Neighbors[i] != neighbors[i];
                graph->Neighbors[i] = neighbors[i];
            }
            if (changed)
                graph->Version++;
        }

        static void AddClique(ulong* neighbors, ulong queries)
        {
            for (ulong bits = queries; bits != 0; bits &= bits - 1)
                neighbors[math.tzcnt(bits)] |= queries;
        }
    }

    // Which queries' jobs can reach the same transforms, per World. A job on query q must wait for the jobs of
    // every query in Neighbors[q]: those that match an archetype q matches, or reach a hierarchy q reaches.
    // Bits are added as masks grow, and TransformQuerySets.Rescan recomputes it.
    internal unsafe struct QueryIntersectionGraph
    {
        internal fixed ulong Neighbors[TransformQuerySets.QueryBitCount];

        // Bumped whenever Neighbors or Allocated gains a bit, so systems can tell when what they wait on is out of
        // date.
        internal uint Version;

        // The query bits that queries of this World have.
        internal ulong Allocated;

        // The queries that can match GameObject entities, so wait for native jobs on GameObject transforms.
        internal ulong GameObjectQueries;

        internal byte NeedsFullRescan;
        internal int RescannedTransformRefOrderVersion;

        // Records that the queries in added now share transforms with each other and with those in existing.
        internal void AddQueries(ulong existing, ulong added)
        {
            ulong newBits = added & ~existing;
            if (newBits == 0)
                return;
            ulong all = existing | newBits;
            bool changed = false;
            for (ulong bits = newBits; bits != 0; bits &= bits - 1)
            {
                int x = math.tzcnt(bits);
                changed |= (Neighbors[x] | all) != Neighbors[x];
                Neighbors[x] |= all;
            }
            for (ulong bits = existing; bits != 0; bits &= bits - 1)
            {
                int y = math.tzcnt(bits);
                changed |= (Neighbors[y] | newBits) != Neighbors[y];
                Neighbors[y] |= newBits;
            }
            if (changed)
                Version++;
        }
    }
}
