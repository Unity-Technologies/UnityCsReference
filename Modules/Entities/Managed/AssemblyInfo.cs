// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("Unity.Authoring")]
[assembly: InternalsVisibleTo("Unity.Burst.Tests")]
[assembly: InternalsVisibleTo("Unity.DataFlowGraph")]
[assembly: InternalsVisibleTo("Unity.DataFlowGraph.Tests")]
[assembly: InternalsVisibleTo("Unity.Entities.BurstCompatibilityTestCodeGen")]
[assembly: InternalsVisibleTo("Unity.Entities.CodeGen")]
[assembly: InternalsVisibleTo("Unity.Entities.Determinism")]
[assembly: InternalsVisibleTo("Unity.Entities.Editor")]
[assembly: InternalsVisibleTo("Unity.Entities.Editor.PerformanceTests")]
[assembly: InternalsVisibleTo("Unity.Entities.Editor.Properties")]
[assembly: InternalsVisibleTo("Unity.Entities.Editor.Tests")]
[assembly: InternalsVisibleTo("Unity.Entities.UI.Editor")]
[assembly: InternalsVisibleTo("Unity.Entities.Graphics")]
[assembly: InternalsVisibleTo("Unity.Entities.Graphics.CodeGen")]
[assembly: InternalsVisibleTo("Unity.Entities.Graphics.Tests")]
[assembly: InternalsVisibleTo("Unity.Entities.Graphics.Tests.CodeGen")]
[assembly: InternalsVisibleTo("Unity.Entities.Hybrid")]
[assembly: InternalsVisibleTo("Unity.Entities.Hybrid.CodeGen")]
[assembly: InternalsVisibleTo("Unity.Entities.Hybrid.CodeGen.Tests")]
[assembly: InternalsVisibleTo("Unity.Entities.Hybrid.EndToEnd.Tests")]
[assembly: InternalsVisibleTo("Unity.Entities.Hybrid.PerformanceTests")]
[assembly: InternalsVisibleTo("Unity.Entities.Hybrid.Tests")]
[assembly: InternalsVisibleTo("Unity.Entities.PerformanceTests")]
[assembly: InternalsVisibleTo("Unity.Entities.Tests")]
[assembly: InternalsVisibleTo("Unity.Transforms")]
[assembly: InternalsVisibleTo("Unity.Runtime.UnityInstance")]
[assembly: InternalsVisibleTo("Unity.Runtime.ILPP.Tests")]
[assembly: InternalsVisibleTo("Unity.Samples.Tests")]
[assembly: InternalsVisibleTo("Unity.Scenes")]
[assembly: InternalsVisibleTo("Unity.Scenes.Editor")]
[assembly: InternalsVisibleTo("Unity.Scenes.Editor.PerformanceTests")]
[assembly: InternalsVisibleTo("Unity.Scenes.Editor.Tests")]
[assembly: InternalsVisibleTo("Unity.Scenes.Hybrid.Tests")]
[assembly: InternalsVisibleTo("Unity.Scenes.Hybrid.Tests.Playmode")]
[assembly: InternalsVisibleTo("Unity.Scenes.Hybrid.Tests.Editmode.Content")]
[assembly: InternalsVisibleTo("Unity.Transforms.Hybrid")]
[assembly: InternalsVisibleTo("Unity.Transforms.Tests")]
[assembly: InternalsVisibleTo("Unity.Transforms.Tests.Jobs")]
[assembly: InternalsVisibleTo("Unity.Transforms.PerformanceTests")]
// TODO DOTS-XXXXX: Remove once GameObjectComponentStoreBridge.IsGameObject is public. The Transform perf tests
// need it to keep GameObject entities out of their pure-entity queries.
[assembly: InternalsVisibleTo("TransformPerformanceTest")]
[assembly: InternalsVisibleTo("Unity.Transform.Tests.Runtime")]
// TODO: Remove this once Galaxy is no longer using TransformRef.CalculateLocalToWorld in BuildSpatialDatabasesSystem
[assembly: InternalsVisibleTo("Galaxy.GOTransformRef")]
[assembly: InternalsVisibleTo("Unity.Entities.Baking.PerformanceTests")]
[assembly: InternalsVisibleTo("Unity.NetCode.EntitiesInternalAccess")]
// Animation's internal Motion package
[assembly: InternalsVisibleTo("Unity.Motion")]
// This adds internal access for UNSUPPORTED package that is currently in the Monorepo
[assembly: InternalsVisibleTo("Unity.StableID.Hybrid")]
