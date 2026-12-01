// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using UnityEngine;
using UnityEngine.UIElements;

namespace Unity.Profiling.Editor
{
    struct LineChartSeries
    {
        public int offset;
        public int length;
        public float rangeMin;
        public float rangeScale;
        public Color32 color;
    }

    unsafe struct LineChartMeshJob : IJob
    {
        const int k_MaxColumns = 4000;
        const int k_VerticesPerPoint = 4;
        const int k_IndicesPerSegment = 18;
        const float k_FringeHalfWidth = 0.5f;
        const int k_PointsPerColumn = 2;
        const float k_MinSegmentLength = 1e-5f;
        const float k_MinBisectorLength = 1e-4f;
        const float k_MinMiterDot = 0.5f;

        [ReadOnly] public NativeArray<float> values;
        [ReadOnly] public NativeArray<LineChartSeries> series;
        [ReadOnly] public TempMeshAllocator allocator;
        public MeshGenerationNode node;
        public float areaX;
        public float areaY;
        public float areaWidth;
        public float areaHeight;
        public float lineWidth;

        public void Execute()
        {
            var columns = Math.Min(k_MaxColumns, Math.Max(1, (int)Math.Ceiling(areaWidth)));
            var maxPoints = 0;
            for (int s = 0; s < series.Length; s++)
                maxPoints = Math.Max(maxPoints, Math.Min(series[s].length, columns * k_PointsPerColumn));

            var valuePtr = (float*)values.GetUnsafeReadOnlyPtr();
            var pointPtr = (Vector2*)UnsafeUtility.Malloc(
                (long)maxPoints * sizeof(Vector2), UnsafeUtility.AlignOf<Vector2>(), Allocator.Temp);
            var normalPtr = (Vector2*)UnsafeUtility.Malloc(
                (long)maxPoints * sizeof(Vector2), UnsafeUtility.AlignOf<Vector2>(), Allocator.Temp);
            var arrivalPtr = (Vector2*)UnsafeUtility.Malloc(
                (long)maxPoints * sizeof(Vector2), UnsafeUtility.AlignOf<Vector2>(), Allocator.Temp);
            var sharpPtr = (bool*)UnsafeUtility.Malloc(maxPoints, UnsafeUtility.AlignOf<bool>(), Allocator.Temp);
            var half = lineWidth * 0.5f;
            var nearZ = Vertex.nearZ;

            for (int s = 0; s < series.Length; s++)
            {
                var info = series[s];
                var pointCount = CollectPoints(info, valuePtr + info.offset, pointPtr, columns);
                if (pointCount < 2)
                    continue;

                var sharpJoins = ComputeJoins(pointPtr, pointCount, normalPtr, arrivalPtr, sharpPtr);
                var vertexCount = (pointCount + sharpJoins) * k_VerticesPerPoint;
                allocator.AllocateTempMesh(vertexCount, (pointCount - 1) * k_IndicesPerSegment,
                    out NativeSlice<Vertex> vertexSlice, out NativeSlice<ushort> indexSlice);
                var vertexPtr = (Vertex*)vertexSlice.GetUnsafePtr();
                var indexPtr = (ushort*)indexSlice.GetUnsafePtr();
                UnsafeUtility.MemClear(vertexPtr, (long)vertexCount * sizeof(Vertex));

                var vertex = 0;
                var segmentStart = 0;
                WriteCrossSection(vertexPtr, vertex, pointPtr[0], normalPtr[0], half, info.color, nearZ);
                vertex += k_VerticesPerPoint;

                for (int k = 1; k < pointCount; k++)
                {
                    var isLast = k == pointCount - 1;
                    var arrival = isLast ? normalPtr[k - 1] : arrivalPtr[k];
                    var arrivalVertex = vertex;
                    WriteCrossSection(vertexPtr, vertex, pointPtr[k], arrival, half, info.color, nearZ);
                    vertex += k_VerticesPerPoint;

                    WriteSegmentIndices(indexPtr + (k - 1) * k_IndicesPerSegment, segmentStart, arrivalVertex);

                    segmentStart = arrivalVertex;
                    if (!isLast && sharpPtr[k])
                    {
                        segmentStart = vertex;
                        WriteCrossSection(vertexPtr, vertex, pointPtr[k], normalPtr[k], half, info.color, nearZ);
                        vertex += k_VerticesPerPoint;
                    }
                }

                node.DrawMesh(vertexSlice, indexSlice);
            }
        }

        static int ComputeJoins(Vector2* points, int pointCount, Vector2* normals, Vector2* arrivals, bool* sharp)
        {
            for (int k = 0; k < pointCount - 1; k++)
                normals[k] = SegmentNormal(points[k], points[k + 1]);

            var count = 0;
            for (int k = 1; k < pointCount - 1; k++)
            {
                var isSharp = !TryMiter(normals[k - 1], normals[k], out arrivals[k]);
                sharp[k] = isSharp;
                if (isSharp)
                    count++;
            }
            return count;
        }

        static Vector2 SegmentNormal(Vector2 p0, Vector2 p1)
        {
            var dx = p1.x - p0.x;
            var dy = p1.y - p0.y;
            var length = (float)Math.Sqrt(dx * dx + dy * dy);
            if (length < k_MinSegmentLength)
                return new Vector2(0, 1);
            return new Vector2(-dy / length, dx / length);
        }

        static bool TryMiter(Vector2 previous, Vector2 next, out Vector2 offset)
        {
            offset = previous;
            var mx = previous.x + next.x;
            var my = previous.y + next.y;
            var length = (float)Math.Sqrt(mx * mx + my * my);
            if (length < k_MinBisectorLength)
                return false;

            mx /= length;
            my /= length;
            var dot = mx * previous.x + my * previous.y;
            if (dot < k_MinMiterDot)
                return false;

            var scale = 1f / dot;
            offset = new Vector2(mx * scale, my * scale);
            return true;
        }

        static void WriteCrossSection(Vertex* vertices, int index, Vector2 point, Vector2 normal, float half, Color32 color, float z)
        {
            var inner = Math.Max(half - k_FringeHalfWidth, 0f);
            var outer = half + k_FringeHalfWidth;
            var clear = new Color32(color.r, color.g, color.b, 0);
            var v = vertices + index;
            v[0].position = new Vector3(point.x - normal.x * outer, point.y - normal.y * outer, z);
            v[0].tint = clear;
            v[1].position = new Vector3(point.x - normal.x * inner, point.y - normal.y * inner, z);
            v[1].tint = color;
            v[2].position = new Vector3(point.x + normal.x * inner, point.y + normal.y * inner, z);
            v[2].tint = color;
            v[3].position = new Vector3(point.x + normal.x * outer, point.y + normal.y * outer, z);
            v[3].tint = clear;
        }

        static void WriteSegmentIndices(ushort* indices, int start, int arrival)
        {
            for (int strip = 0; strip < 3; strip++)
            {
                var s = start + strip;
                var a = arrival + strip;
                var i = strip * 6;
                indices[i + 0] = (ushort)s;
                indices[i + 1] = (ushort)a;
                indices[i + 2] = (ushort)(s + 1);
                indices[i + 3] = (ushort)(s + 1);
                indices[i + 4] = (ushort)a;
                indices[i + 5] = (ushort)(a + 1);
            }
        }

        Vector2 MakePoint(in LineChartSeries info, int index, float value)
        {
            var unitX = ((float)index) / info.length;
            var unitY = info.rangeScale > 0 ? (value - info.rangeMin) / info.rangeScale : 0;
            return new Vector2(unitX * areaWidth + areaX, (1 - unitY) * areaHeight + areaY);
        }

        int CollectPoints(in LineChartSeries info, float* data, Vector2* points, int columns)
        {
            var count = 0;

            if (info.length <= columns * k_PointsPerColumn)
            {
                for (int i = 1; i < info.length; i++)
                {
                    if (data[i] != -1)
                        points[count++] = MakePoint(info, i, data[i]);
                }
                return count;
            }

            var bucket = -1;
            int minIndex = 0, maxIndex = 0;
            float minValue = 0, maxValue = 0;

            for (int i = 1; i < info.length; i++)
            {
                var value = data[i];
                if (value == -1)
                    continue;

                var column = (int)((long)i * columns / info.length);
                if (column != bucket)
                {
                    if (bucket >= 0)
                        count = AddBucket(info, minIndex, minValue, maxIndex, maxValue, points, count);
                    bucket = column;
                    minIndex = maxIndex = i;
                    minValue = maxValue = value;
                    continue;
                }

                if (value < minValue)
                {
                    minValue = value;
                    minIndex = i;
                }
                else if (value > maxValue)
                {
                    maxValue = value;
                    maxIndex = i;
                }
            }

            if (bucket >= 0)
                count = AddBucket(info, minIndex, minValue, maxIndex, maxValue, points, count);
            return count;
        }

        int AddBucket(in LineChartSeries info, int minIndex, float minValue, int maxIndex, float maxValue,
            Vector2* points, int count)
        {
            if (minIndex == maxIndex)
            {
                points[count++] = MakePoint(info, minIndex, minValue);
            }
            else if (minIndex < maxIndex)
            {
                points[count++] = MakePoint(info, minIndex, minValue);
                points[count++] = MakePoint(info, maxIndex, maxValue);
            }
            else
            {
                points[count++] = MakePoint(info, maxIndex, maxValue);
                points[count++] = MakePoint(info, minIndex, minValue);
            }
            return count;
        }
    }
}
