// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using Unity.Collections;
using Unity.Jobs;
using UnityEngine.UIElements;

namespace Unity.Profiling.Editor
{
    internal class LineChartWidget : ChartWidget
    {
        const float k_LineWidth = 1f;

        static readonly ProfilerMarker k_GeometryUpdate = new($"{nameof(LineChartWidget)}.UpdateGeometry");
        static readonly ProfilerMarker k_JobPrepare = new($"{nameof(LineChartWidget)}.Job.Prepare");

        public LineChartWidget(ChartModel model, VisualElement root) :
            base(model, root)
        {
        }

        protected override void UpdateGeometry(MeshGenerationContext mgc)
        {
            using var _ = k_GeometryUpdate.Auto();

            k_JobPrepare.Begin();
            var workArea = Root.contentRect;
            var model = Model;
            var total = 0;
            var seriesCount = 0;
            for (int s = 0; s < model.numSeries; s++)
            {
                if (!IsDrawable(model.series[s]))
                    continue;
                total += model.series[s].yValues.Length;
                seriesCount++;
            }

            if (total == 0)
            {
                k_JobPrepare.End();
                return;
            }

            var values = new NativeArray<float>(total, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
            var series = new NativeArray<LineChartSeries>(seriesCount, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
            var offset = 0;
            var next = 0;
            for (int s = 0; s < model.numSeries; s++)
            {
                var seriesValues = model.series[s];
                if (!IsDrawable(seriesValues))
                    continue;

                var length = seriesValues.yValues.Length;
                NativeArray<float>.Copy(seriesValues.yValues, 0, values, offset, length);
                series[next++] = new LineChartSeries
                {
                    offset = offset,
                    length = length,
                    rangeMin = seriesValues.rangeAxis.x,
                    rangeScale = seriesValues.rangeAxis.y,
                    color = seriesValues.color,
                };
                offset += length;
            }

            var job = new LineChartMeshJob
            {
                values = values,
                series = series,
                areaX = workArea.x,
                areaY = workArea.y,
                areaWidth = workArea.width,
                areaHeight = workArea.height,
                lineWidth = k_LineWidth,
            };
            mgc.GetTempMeshAllocator(out job.allocator);
            mgc.InsertMeshGenerationNode(out job.node);
            k_JobPrepare.End();

            var handle = job.Schedule();
            mgc.AddMeshGenerationJob(handle);
            values.Dispose(handle);
            series.Dispose(handle);
        }

        static bool IsDrawable(ChartSeriesViewData series)
        {
            return series.enabled && series.yValues.Length > 0;
        }
    }
}
