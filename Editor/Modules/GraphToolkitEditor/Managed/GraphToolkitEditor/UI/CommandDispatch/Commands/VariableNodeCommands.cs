// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using System.Linq;
using JetBrains.Annotations;
using Unity.CSO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Pool;

namespace Unity.GraphToolkit.Editor
{
    /// <summary>
    /// A command to convert variables to constants and vice versa.
    /// </summary>
    [UnityRestricted]
    internal class ConvertConstantNodesAndVariableNodesCommand : UndoableCommand
    {
        /// <summary>
        /// The constant nodes to convert to variable nodes.
        /// </summary>
        public IReadOnlyList<ConstantNodeModel> ConstantNodeModels;
        /// <summary>
        /// The variable nodes to convert to constant nodes.
        /// </summary>
        public IReadOnlyList<VariableNodeModel> VariableNodeModels;

        /// <summary>
        /// Initializes a new instance of the <see cref="ConvertConstantNodesAndVariableNodesCommand" /> class.
        /// </summary>
        public ConvertConstantNodesAndVariableNodesCommand()
        {
            UndoString = L10n.Tr("Convert Constants And Variables", null);
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="ConvertConstantNodesAndVariableNodesCommand" /> class.
        /// </summary>
        /// <param name="constantNodeModels">The constants to convert to variables.</param>
        /// <param name="variableNodeModels">The variables to convert to constants.</param>
        public ConvertConstantNodesAndVariableNodesCommand(
            IReadOnlyList<ConstantNodeModel> constantNodeModels,
            IReadOnlyList<VariableNodeModel> variableNodeModels)
        {
            ConstantNodeModels = constantNodeModels;
            VariableNodeModels = variableNodeModels;

            var constantCount = ConstantNodeModels?.Count ?? 0;
            var variableCount = VariableNodeModels?.Count ?? 0;

            if (constantCount == 0)
            {
                if (variableCount == 1)
                {
                    UndoString = L10n.Tr("Convert Variable To Constant", null);
                }
                else
                {
                    UndoString = L10n.Tr("Convert Variables To Constants", null);
                }
            }
            else if (variableCount == 0)
            {
                if (constantCount == 1)
                {
                    UndoString = L10n.Tr("Convert Constant To Variable", null);
                }
                else
                {
                    UndoString = L10n.Tr("Convert Constants To Variables", null);
                }
            }
            else
            {
                UndoString = L10n.Tr("Convert Constants And Variables", null);
            }
        }

        /// <summary>
        /// Default command handler.
        /// </summary>
        /// <param name="undoState">The undo state component.</param>
        /// <param name="graphModelState">The graph model state component.</param>
        /// <param name="selectionState">The selection state component.</param>
        /// <param name="command">The command to apply to the state.</param>
        [UsedImplicitly]
        public static void DefaultCommandHandler(UndoStateComponent undoState, GraphModelStateComponent graphModelState, SelectionStateComponent selectionState, ConvertConstantNodesAndVariableNodesCommand command)
        {
            if ((command.ConstantNodeModels?.Count ?? 0) == 0 && (command.VariableNodeModels?.Count ?? 0) == 0)
                return;

            using (var undoStateUpdater = undoState.UpdateScope)
            {
                undoStateUpdater.SaveState(graphModelState);
                undoStateUpdater.SaveState(selectionState);
            }

            var graphModel = graphModelState.GraphModel;
            using (var graphUpdater = graphModelState.UpdateScope)
            using (var selectionUpdater = selectionState.UpdateScope)
            using (var changeScope = graphModel.ChangeDescriptionScope)
            {
                #pragma warning disable UAC2001 // Avoid Linq
                foreach (var constantModel in command.ConstantNodeModels ?? Array.Empty<ConstantNodeModel>())
#pragma warning restore UAC2001
                {
                    var valueTypeHandle = constantModel.Value.GetTypeHandle();
                    var declarationModel = graphModel.CreateGraphVariableDeclaration(
                        valueTypeHandle,
                        TypeHelpers.GetFriendlyName(valueTypeHandle.Resolve()).CodifyString(), ModifierFlags.None,
                        VariableScope.Local, null, -1, constantModel.Value.Clone());

                    var variableModel = graphModel.CreateVariableNode(declarationModel, constantModel.Position);
                    if (variableModel != null)
                    {
                        selectionUpdater.SelectElement(variableModel, true);

                        variableModel.State = constantModel.State;

                        if (constantModel.ElementColor.HasUserColor)
                            variableModel.SetColor(constantModel.ElementColor.Color);

                        #pragma warning disable UAC2001 // Avoid Linq
                        foreach (var wireModel in graphModel.GetWiresForPort(constantModel.OutputPort).ToList())
#pragma warning restore UAC2001
                        {
                            graphModel.CreateWire(wireModel.ToPort, variableModel.OutputPort);
                            graphModel.DeleteWire(wireModel);
                        }
                    }

                    graphModel.DeleteNode(constantModel, deleteConnections: false);
                }

                #pragma warning disable UAC2001 // Avoid Linq
                foreach (var variableModel in command.VariableNodeModels ?? Array.Empty<VariableNodeModel>())
#pragma warning restore UAC2001
                {
                    if (graphModel.GetConstantType(variableModel.DataType) == null)
                        continue;
                    var initialValue = Constant.CopyIfCollection(variableModel.VariableDeclarationModel?.InitializationModel?.ObjectValue);

                    // The value must be set before the node is defined, since collection subports are built from it.
                    var constantModel = graphModel.CreateConstantNode(variableModel.DataType, variableModel.Title, variableModel.Position,
                        initializationCallback: c => c.Value.ObjectValue = initialValue);
                    constantModel.State = variableModel.State;
                    if (variableModel.ElementColor.HasUserColor)
                        constantModel.SetColor(variableModel.ElementColor.Color);
                    selectionUpdater.SelectElement(constantModel, true);

                    #pragma warning disable UAC2001 // Avoid Linq
                    var wireModels = graphModel.GetWiresForPort(variableModel.OutputPort).ToList();
#pragma warning restore UAC2001
                    foreach (var wireModel in wireModels)
                    {
                        graphModel.CreateWire(wireModel.ToPort, constantModel.OutputPort);
                        graphModel.DeleteWire(wireModel);
                    }

                    graphModel.DeleteNode(variableModel, deleteConnections: true);
                }

                graphUpdater.MarkUpdated(changeScope.ChangeDescription);
                selectionUpdater.SelectElements(changeScope.ChangeDescription.DeletedModels, false);
            }
        }
    }

    /// <summary>
    /// Command to itemize a node.
    /// </summary>
    [UnityRestricted]
    internal class ItemizeNodeCommand : ModelCommand<ISingleOutputPortNodeModel>
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="ItemizeNodeCommand"/> class.
        /// </summary>
        public ItemizeNodeCommand()
            : base(L10n.Tr("Itemize Node", null)) { }

        /// <summary>
        /// Initializes a new instance of the <see cref="ItemizeNodeCommand"/> class.
        /// </summary>
        /// <param name="models">The nodes to itemize.</param>
        public ItemizeNodeCommand(IReadOnlyList<ISingleOutputPortNodeModel> models)
            : base(L10n.Tr("Itemize Node", null), L10n.Tr("Itemize Nodes", null), models) { }

        /// <summary>
        /// Initializes a new instance of the <see cref="ItemizeNodeCommand"/> class.
        /// </summary>
        /// <param name="models">The nodes to itemize.</param>
        public ItemizeNodeCommand(params ISingleOutputPortNodeModel[] models)
            : this((IReadOnlyList<ISingleOutputPortNodeModel>)models) { }

        /// <summary>
        /// Default command handler.
        /// </summary>
        /// <param name="undoState">The undo state component.</param>
        /// <param name="graphModelState">The graph model state component.</param>
        /// <param name="selectionState">The selection state.</param>
        /// <param name="command">The command.</param>
        [UsedImplicitly]
        public static void DefaultCommandHandler(UndoStateComponent undoState, GraphModelStateComponent graphModelState, SelectionStateComponent selectionState, ItemizeNodeCommand command)
        {
            bool undoPushed = false;

            var createdElements = new List<GraphElementModel>();
            var graphModel = graphModelState.GraphModel;
            using (var graphUpdater = graphModelState.UpdateScope)
            using (var changeScope = graphModel.ChangeDescriptionScope)
            {
                foreach (var model in command.Models)
                {
                    if (model is not (VariableNodeModel { Mode: VariableNodeMode.Get } or ConstantNodeModel))
                        continue;

                    using var dispose = ListPool<WireModel>.Get(out var wireModels);
                    wireModels.AddRange(graphModel.GetWiresForPort(model.OutputPort));

                    for (var i = 1; i < wireModels.Count; i++)
                    {
                        if (!undoPushed)
                        {
                            undoPushed = true;
                            using (var undoStateUpdater = undoState.UpdateScope)
                            {
                                undoStateUpdater.SaveState(graphModelState);
                            }
                        }

                        var newModel = graphModel.DuplicateNode(model as AbstractNodeModel, i * 50 * Vector2.up);
                        createdElements.Add(newModel);
                        var wireModel = wireModels[i];
                        graphModel.CreateWire(wireModel.ToPort, ((ISingleOutputPortNodeModel)newModel).OutputPort);
                        graphModel.DeleteWire(wireModel);
                    }
                }
                graphUpdater.MarkUpdated(changeScope.ChangeDescription);
            }

            if (createdElements.Count > 0)
            {
                var selectionHelper = new GlobalSelectionCommandHelper(selectionState);
                using (var selectionUpdaters = selectionHelper.UpdateScopes)
                {
                    foreach (var updater in selectionUpdaters)
                        updater.ClearSelection();
                    selectionUpdaters.MainUpdateScope.SelectElements(createdElements, true);
                }
            }
        }
    }

    /// <summary>
    /// Command to change the variable declaration of variable nodes.
    /// </summary>
    [UnityRestricted]
    internal class ChangeVariableDeclarationCommand : ModelCommand<VariableNodeModel>
    {
        /// <summary>
        /// The new variable declaration for the nodes.
        /// </summary>
        public readonly VariableDeclarationModelBase Variable;

        /// <summary>
        /// Initializes a new instance of the <see cref="ChangeVariableDeclarationCommand"/> class.
        /// </summary>
        public ChangeVariableDeclarationCommand()
            : base(L10n.Tr("Change Variable", null)) { }

        /// <summary>
        /// Initializes a new instance of the <see cref="ChangeVariableDeclarationCommand"/> class.
        /// </summary>
        /// <param name="models">The variable node for which to change the variable declaration.</param>
        /// <param name="variable">The new variable declaration.</param>
        public ChangeVariableDeclarationCommand(IReadOnlyList<VariableNodeModel> models, VariableDeclarationModelBase variable)
            : base(L10n.Tr("Change Variable", null), L10n.Tr("Change Variable", null), models)
        {
            Variable = variable;
        }

        /// <summary>
        /// Default command handler.
        /// </summary>
        /// <param name="undoState">The undo state component.</param>
        /// <param name="graphModelState">The graph model state component.</param>
        /// <param name="command">The command.</param>
        [UsedImplicitly]
        public static void DefaultCommandHandler(UndoStateComponent undoState, GraphModelStateComponent graphModelState, ChangeVariableDeclarationCommand command)
        {
            if (command.Models.Count == 0)
                return;

            using (var undoStateUpdater = undoState.UpdateScope)
            {
                undoStateUpdater.SaveState(graphModelState);
            }

            using (var graphUpdater = graphModelState.UpdateScope)
            using (var changeScope = graphModelState.GraphModel.ChangeDescriptionScope)
            {
                foreach (var model in command.Models)
                {
                    model.SetDeclarationModel(command.Variable);
                }
                graphUpdater.MarkUpdated(changeScope.ChangeDescription);
            }
        }
    }

    /// <summary>
    /// Command to toggle whether variables are SetVariableNode or not.
    /// </summary>
    [UnityRestricted]
    internal class ToggleSetVariableNodeCommand : UndoableCommand
    {
        /// <summary>
        /// The variables to update.
        /// </summary>
        public IReadOnlyList<VariableNodeModel> VariableNodeModels;
        /// <summary>
        /// The mode to set on the variable nodes.
        /// </summary>
        public VariableNodeMode Mode;

        /// <summary>
        /// Initializes a new instance of the <see cref="ToggleSetVariableNodeCommand"/> class.
        /// </summary>
        public ToggleSetVariableNodeCommand()
        {
            UndoString = L10n.Tr("Toggle Set Variable Node", null);
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="ToggleSetVariableNodeCommand"/> class.
        /// </summary>
        /// <param name="mode">The mode to set on the variable nodes.</param>
        /// <param name="variableNodeModels">The variables to update.</param>
        public ToggleSetVariableNodeCommand(VariableNodeMode mode, IReadOnlyList<VariableNodeModel> variableNodeModels) : this()
        {
            VariableNodeModels = variableNodeModels;
            Mode = mode;
        }

        /// <summary>
        /// Default command handler.
        /// </summary>
        /// <param name="undoState">The undo state component.</param>
        /// <param name="graphModelState">The graph model state component.</param>
        /// <param name="command">The command.</param>
        [UsedImplicitly]
        public static void DefaultCommandHandler(UndoStateComponent undoState, GraphModelStateComponent graphModelState, ToggleSetVariableNodeCommand command)
        {
            if ((command.VariableNodeModels?.Count ?? 0) == 0)
                return;

            using (var undoStateUpdater = undoState.UpdateScope)
            {
                undoStateUpdater.SaveState(graphModelState);
            }

            using (var graphUpdater = graphModelState.UpdateScope)
            using (var changeScope = graphModelState.GraphModel.ChangeDescriptionScope)
            {
                foreach (var variable in command.VariableNodeModels)
                    variable.Mode = command.Mode;

                graphUpdater.MarkUpdated(changeScope.ChangeDescription);
            }
        }
    }
}
