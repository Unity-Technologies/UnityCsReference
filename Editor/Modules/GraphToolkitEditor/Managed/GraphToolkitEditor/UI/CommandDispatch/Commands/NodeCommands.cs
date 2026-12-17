// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System.Collections.Generic;
using System.Linq;
using JetBrains.Annotations;
using Unity.Collections;
using Unity.CSO;
using UnityEditor;

namespace Unity.GraphToolkit.Editor
{
    /// <summary>
    /// Command to collapse and expand nodes.
    /// </summary>
    [UnityRestricted]
    internal class CollapseNodeCommand : ModelCommand<AbstractNodeModel, bool>
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="CollapseNodeCommand"/> class.
        /// </summary>
        public CollapseNodeCommand()
            : base(L10n.Tr("Collapse Or Expand Node", null)) { }

        /// <summary>
        /// Initializes a new instance of the <see cref="CollapseNodeCommand"/> class.
        /// </summary>
        /// <param name="value">True if the nodes should be collapsed, false otherwise.</param>
        /// <param name="nodes">The nodes to expand or collapse.</param>
        public CollapseNodeCommand(bool value, IReadOnlyList<AbstractNodeModel> nodes)
            : base(value ? L10n.Tr("Collapse Node", null) : L10n.Tr("Expand Node", null),
                   value ? L10n.Tr("Collapse Nodes", null) : L10n.Tr("Expand Nodes", null), value, nodes)
        { }

        /// <summary>
        /// Initializes a new instance of the <see cref="CollapseNodeCommand"/> class.
        /// </summary>
        /// <param name="value">True if the nodes should be collapsed, false otherwise.</param>
        /// <param name="nodes">The nodes to expand or collapse.</param>
        public CollapseNodeCommand(bool value, params AbstractNodeModel[] nodes)
            : this(value, (IReadOnlyList<AbstractNodeModel>)nodes)
        { }

        /// <summary>
        /// Default command handler.
        /// </summary>
        /// <param name="undoState">The undo state component.</param>
        /// <param name="graphModelState">The graph model state component.</param>
        /// <param name="command">The command.</param>
        [UsedImplicitly]
        public static void DefaultCommandHandler(UndoStateComponent undoState, GraphModelStateComponent graphModelState, CollapseNodeCommand command)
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
                #pragma warning disable UAC2001 // Avoid Linq
                foreach (var model in command.Models.OfType<ICollapsible>())
#pragma warning restore UAC2001
                {
                    model.Collapsed = command.Value;
                }
                graphUpdater.MarkUpdated(changeScope.ChangeDescription);
            }
        }
    }

    /// <summary>
    /// Command to hide and show node previews.
    /// </summary>
    [UnityRestricted]
    internal class ShowNodePreviewCommand : ModelCommand<AbstractNodeModel, bool>
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="ShowNodePreviewCommand"/> class.
        /// </summary>
        public ShowNodePreviewCommand()
            : base(L10n.Tr("Show or Hide Node Preview", null)) { }

        /// <summary>
        /// Initializes a new instance of the <see cref="ShowNodePreviewCommand"/> class.
        /// </summary>
        /// <param name="value">True if the node previews should be hidden, false otherwise.</param>
        /// <param name="nodes">The nodes which node previews are to be hidden or shown.</param>
        public ShowNodePreviewCommand(bool value, IReadOnlyList<AbstractNodeModel> nodes)
            : base(value ? L10n.Tr("Show Node Preview", null) : L10n.Tr("Hide Node Preview", null),
                   value ? L10n.Tr("Show Node Previews", null) : L10n.Tr("Hide Node Previews", null), value, nodes)
        { }

        /// <summary>
        /// Initializes a new instance of the <see cref="ShowNodePreviewCommand"/> class.
        /// </summary>
        /// <param name="value">True if the node previews should be hidden, false otherwise.</param>
        /// <param name="nodes">The nodes which node previews are to be hidden or shown.</param>
        public ShowNodePreviewCommand(bool value, params AbstractNodeModel[] nodes)
            : this(value, (IReadOnlyList<AbstractNodeModel>)nodes)
        { }

        /// <summary>
        /// Default command handler.
        /// </summary>
        /// <param name="undoState">The undo state component.</param>
        /// <param name="graphModelState">The graph model state component.</param>
        /// <param name="command">The command.</param>
        [UsedImplicitly]
        public static void DefaultCommandHandler(UndoStateComponent undoState, GraphModelStateComponent graphModelState, ShowNodePreviewCommand command)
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
                    if (model.NodePreviewModel != null)
                        model.NodePreviewModel.ShowNodePreview = command.Value;
                }
                graphUpdater.MarkUpdated(changeScope.ChangeDescription);
            }
        }
    }

    /// <summary>
    /// Command to change the name of graph elements.
    /// </summary>
    [UnityRestricted]
    internal class RenameElementsCommand : UndoableCommand
    {
        /// <summary>
        /// The graph elements to rename.
        /// </summary>
        public IReadOnlyList<IRenamable> Models;

        /// <summary>
        /// The new name.
        /// </summary>
        public string ElementName;

        /// <summary>
        /// Initializes a new instance of the <see cref="RenameElementsCommand"/> class.
        /// </summary>
        public RenameElementsCommand()
        {
            UndoString = L10n.Tr("Rename Element", null);
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="RenameElementsCommand"/> class.
        /// </summary>
        /// <param name="model">The graph element to rename.</param>
        /// <param name="name">The new name.</param>
        public RenameElementsCommand(IRenamable model, string name) : this(new[] { model }, name)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="RenameElementsCommand"/> class.
        /// </summary>
        /// <param name="models">The graph elements to rename.</param>
        /// <param name="name">The new name.</param>
        public RenameElementsCommand(IReadOnlyList<IRenamable> models, string name)
        {
            Models = models;
            if (models?.Count == 1)
                UndoString = L10n.Tr("Rename Element", null);
            else
                UndoString = L10n.Tr("Rename Elements", null);

            ElementName = name;
        }

        /// <summary>
        /// Default command handler.
        /// </summary>
        /// <param name="undoState">The undo state component.</param>
        /// <param name="graphModelState">The graph model state component.</param>
        /// <param name="command">The command.</param>
        [UsedImplicitly]
        public static void DefaultCommandHandler(UndoStateComponent undoState, GraphModelStateComponent graphModelState, RenameElementsCommand command)
        {
            using (var undoStateUpdater = undoState.UpdateScope)
            {
                undoStateUpdater.SaveState(graphModelState);
            }

            using (var graphUpdater = graphModelState.UpdateScope)
            using (var changeScope = graphModelState.GraphModel.ChangeDescriptionScope)
            {
                foreach (var model in command.Models)
                {
                    model.Rename(command.ElementName);
                    if (model is Model m && m is not GraphElementModel)
                        graphUpdater.MarkChanged(m.Guid, ChangeHint.Data);
                }
                graphUpdater.MarkUpdated(changeScope.ChangeDescription);
            }
        }
    }

    /// <summary>
    /// Command to update the value of a constant.
    /// </summary>
    [UnityRestricted]
    internal class UpdateConstantValueCommand : UndoableCommand
    {
        /// <summary>
        /// The constant to update.
        /// </summary>
        public Constant Constant;
        /// <summary>
        /// The new value.
        /// </summary>
        public object Value;
        /// <summary>
        /// The node model that owns the constant, if any.
        /// </summary>
        public GraphElementModel OwnerModel;

        /// <summary>
        /// Initializes a new instance of the <see cref="UpdateConstantValueCommand"/> class.
        /// </summary>
        public UpdateConstantValueCommand()
        {
            UndoString = L10n.Tr("Update Value", null);
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="UpdateConstantValueCommand"/> class.
        /// </summary>
        /// <param name="constant">The constant to update.</param>
        /// <param name="value">The new value.</param>
        /// <param name="owner">The model that owns the constant, if any.</param>
        public UpdateConstantValueCommand(Constant constant, object value, GraphElementModel owner) : this()
        {
            Constant = constant;
            Value = value;
            OwnerModel = owner;
        }

        /// <summary>
        /// Default command handler.
        /// </summary>
        /// <param name="undoState">The undo state component.</param>
        /// <param name="graphModelState">The graph model state component.</param>
        /// <param name="command">The command.</param>
        [UsedImplicitly]
        public static void DefaultCommandHandler(UndoStateComponent undoState, GraphModelStateComponent graphModelState, UpdateConstantValueCommand command)
        {
            using (var undoStateUpdater = undoState.UpdateScope)
            {
                undoStateUpdater.SaveState(graphModelState);
            }

            using (var graphUpdater = graphModelState.UpdateScope)
            using (var changeScope = graphModelState.GraphModel.ChangeDescriptionScope)
            {
                SetConstantValue(command.Constant, command.Value);
                graphUpdater.MarkUpdated(changeScope.ChangeDescription);
            }
        }

        /// <summary>
        /// Sets the value of a constant and updates the models that depend on it.
        /// </summary>
        /// <param name="constant">The constant to update.</param>
        /// <param name="value">The new value.</param>
        internal static void SetConstantValue(Constant constant, object value)
        {
            constant.ObjectValue = value;
            constant.SetterMethod?.Invoke(constant.ObjectValue);
            (constant.OwnerModel as VariableDeclarationModelBase)?.UpdateSetVariableNodeValues();
        }
    }

    /// <summary>
    /// Command to update the values of some constants.
    /// </summary>
    [UnityRestricted]
    internal class UpdateConstantsValueCommand : UndoableCommand
    {
        /// <summary>
        /// The constants to update.
        /// </summary>
        public IReadOnlyList<Constant> Constants;

        /// <summary>
        /// The new value.
        /// </summary>
        public object Value;

        /// <summary>
        /// Initializes a new instance of the <see cref="UpdateConstantsValueCommand"/> class.
        /// </summary>
        public UpdateConstantsValueCommand()
        {
            UndoString = L10n.Tr("Update Values", null);
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="UpdateConstantsValueCommand"/> class.
        /// </summary>
        /// <param name="constants">The constants to update.</param>
        /// <param name="value">The new value.</param>
        public UpdateConstantsValueCommand(IEnumerable<Constant> constants, object value) : this()
        {
            #pragma warning disable UAC2001 // Avoid Linq
            Constants = constants?.ToList() ?? new List<Constant>();
#pragma warning restore UAC2001
            Value = value;
        }

        /// <summary>
        /// Default command handler.
        /// </summary>
        /// <param name="undoState">The undo state component.</param>
        /// <param name="graphModelState">The graph model state component.</param>
        /// <param name="command">The command.</param>
        [UsedImplicitly]
        public static void DefaultCommandHandler(UndoStateComponent undoState, GraphModelStateComponent graphModelState, UpdateConstantsValueCommand command)
        {
            if (command.Constants.Count > 0)
            {
                using (var undoStateUpdater = undoState.UpdateScope)
                {
                    undoStateUpdater.SaveState(graphModelState);
                }

                using (var graphUpdater = graphModelState.UpdateScope)
                using (var changeScope = graphModelState.GraphModel.ChangeDescriptionScope)
                {
                    foreach (var constant in command.Constants)
                    {
                        UpdateConstantValueCommand.SetConstantValue(constant, command.Value);
                    }
                    graphUpdater.MarkUpdated(changeScope.ChangeDescription);
                }
            }
        }
    }

    /// <summary>
    /// Command to remove all wires on nodes.
    /// </summary>
    [UnityRestricted]
    internal class DisconnectWiresCommand : ModelCommand<AbstractNodeModel>
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="DisconnectWiresCommand"/> class.
        /// </summary>
        public DisconnectWiresCommand()
            : base(L10n.Tr("Disconnect Wires", null)) { }

        /// <summary>
        /// Initializes a new instance of the <see cref="DisconnectWiresCommand"/> class.
        /// </summary>
        /// <param name="nodeModels">The nodes to disconnect.</param>
        public DisconnectWiresCommand(IReadOnlyList<AbstractNodeModel> nodeModels)
            : base(L10n.Tr("Disconnect Wires", null), L10n.Tr("Disconnect Wires", null), nodeModels)
        {
            // States and regular nodes never live in the same graph, so the first model decides the wording.
            if (nodeModels is { Count: > 0 } && nodeModels[0] is StateModel)
                UndoString = L10n.Tr("Disconnect All Transitions", null);
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="DisconnectWiresCommand"/> class.
        /// </summary>
        /// <param name="nodeModels">The nodes to disconnect.</param>
        public DisconnectWiresCommand(params AbstractNodeModel[] nodeModels)
            : this((IReadOnlyList<AbstractNodeModel>)nodeModels) { }

        /// <summary>
        /// Default command handler.
        /// </summary>
        /// <param name="undoState">The undo state component.</param>
        /// <param name="graphModelState">The graph model state component.</param>
        /// <param name="command">The command.</param>
        [UsedImplicitly]
        public static void DefaultCommandHandler(UndoStateComponent undoState, GraphModelStateComponent graphModelState, DisconnectWiresCommand command)
        {
            if (command.Models.Count == 0)
                return;

            using (var undoStateUpdater = undoState.UpdateScope)
            {
                undoStateUpdater.SaveState(graphModelState);
            }

            var graphModel = graphModelState.GraphModel;
            using (var graphUpdater = graphModelState.UpdateScope)
            using (var changeScope = graphModel.ChangeDescriptionScope)
            {
                foreach (var nodeModel in command.Models)
                {
                    #pragma warning disable UAC2001 // Avoid Linq
                    var connectedWires = nodeModel.GetConnectedWires().ToList();
#pragma warning restore UAC2001
                    graphModel.DeleteWires(connectedWires);
                }
                graphUpdater.MarkUpdated(changeScope.ChangeDescription);
            }
        }
    }

    /// <summary>
    /// Command to remove all wires connected to specific ports.
    /// </summary>
    [UnityRestricted]
    internal class DisconnectWiresOnPortCommand : ModelCommand<PortModel>
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="DisconnectWiresOnPortCommand"/> class.
        /// </summary>
        public DisconnectWiresOnPortCommand()
            : base(L10n.Tr("Disconnect Wire(s) on Port", null)) { }

        /// <summary>
        /// Initializes a new instance of the <see cref="DisconnectWiresOnPortCommand"/> class.
        /// </summary>
        /// <param name="portModels">The ports to disconnect.</param>
        public DisconnectWiresOnPortCommand(IReadOnlyList<PortModel> portModels)
            : base(L10n.Tr("Disconnect Wire(s) on Port", null), L10n.Tr("Disconnect Wire(s) on Port", null), portModels) { }

        /// <summary>
        /// Initializes a new instance of the <see cref="DisconnectWiresOnPortCommand"/> class.
        /// </summary>
        /// <param name="portModels">The ports to disconnect.</param>
        public DisconnectWiresOnPortCommand(params PortModel[] portModels)
            : this((IReadOnlyList<PortModel>)portModels) { }

        /// <summary>
        /// Default command handler.
        /// </summary>
        /// <param name="undoState">The undo state component.</param>
        /// <param name="graphModelState">The graph model state component.</param>
        /// <param name="command">The command.</param>
        [UsedImplicitly]
        public static void DefaultCommandHandler(UndoStateComponent undoState, GraphModelStateComponent graphModelState, DisconnectWiresOnPortCommand command)
        {
            if (command.Models.Count == 0)
                return;

            using (var undoStateUpdater = undoState.UpdateScope)
            {
                undoStateUpdater.SaveState(graphModelState);
            }

            var graphModel = graphModelState.GraphModel;
            using (var graphUpdater = graphModelState.UpdateScope)
            using (var changeScope = graphModel.ChangeDescriptionScope)
            {
                foreach (var port in command.Models)
                {
                    #pragma warning disable UAC2001 // Avoid Linq
                    var connectedWires = port.GetConnectedWires().ToList();
#pragma warning restore UAC2001
                    graphModel.DeleteWires(connectedWires);
                }
                graphUpdater.MarkUpdated(changeScope.ChangeDescription);
            }
        }
    }

    /// <summary>
    /// Command to delete the selection and try to reconnect the wires of the deleted nodes to the connected nodes.
    /// </summary>
    [UnityRestricted]
    internal class DeleteAndReconnectCommand : ModelCommand<GraphElementModel>
    {
        public readonly IReadOnlyList<(PortModel output, PortModel input)> WiresToReconnect;



        /// <summary>
        /// Initializes a new instance of the <see cref="DeleteAndReconnectCommand"/> class.
        /// </summary>
        public DeleteAndReconnectCommand()
            : base(L10n.Tr("Delete Element", null)) { }

        /// <summary>
        /// Initializes a new instance of the <see cref="DeleteAndReconnectCommand"/> class.
        /// </summary>
        /// <param name="wiresToReconnect">The nodes to bypass.</param>
        /// <param name="elementsToRemove">The nodes to delete.</param>
        public DeleteAndReconnectCommand(IReadOnlyList<(PortModel output, PortModel input)> wiresToReconnect, IReadOnlyList<GraphElementModel> elementsToRemove)
            : base(L10n.Tr("Delete Element", null), L10n.Tr("Delete Elements", null), elementsToRemove)
        {
            WiresToReconnect = wiresToReconnect;
        }

        /// <summary>
        /// Default command handler.
        /// </summary>
        /// <param name="undoState">The undo state component.</param>
        /// <param name="graphModelState">The graph model state component.</param>
        /// <param name="selectionState">The selection state of the graph view.</param>
        /// <param name="command">The command.</param>
        [UsedImplicitly]
        public static void DefaultCommandHandler(UndoStateComponent undoState, GraphModelStateComponent graphModelState, SelectionStateComponent selectionState, DeleteAndReconnectCommand command)
        {
            using (var undoStateUpdater = undoState.UpdateScope)
            {
                undoStateUpdater.SaveState(graphModelState);
                undoStateUpdater.SaveState(selectionState);
            }

            var graphModel = graphModelState.GraphModel;

            using (var selectionUpdater = selectionState.UpdateScope)
            using (var graphUpdater = graphModelState.UpdateScope)
            using (var changeScope = graphModel.ChangeDescriptionScope)
            {
                graphModel.DeleteElements(command.Models);
                for (int i = 0; i < command.WiresToReconnect.Count; ++i)
                {
                    var newWire = graphModel.CreateWire(command.WiresToReconnect[i].input, command.WiresToReconnect[i].output);
                    selectionUpdater.SelectElement(newWire, true);
                }

                graphUpdater.MarkUpdated(changeScope.ChangeDescription);

                selectionUpdater.SelectElements(changeScope.ChangeDescription.DeletedModels, false);
            }
        }
    }

    /// <summary>
    /// Command to change the state of nodes.
    /// </summary>
    [UnityRestricted]
    internal class ChangeNodeStateCommand : ModelCommand<AbstractNodeModel, ModelState>
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="ChangeNodeStateCommand"/> class.
        /// </summary>
        public ChangeNodeStateCommand()
            : base(L10n.Tr("Change Node State", null)) { }

        /// <summary>
        /// Initializes a new instance of the <see cref="ChangeNodeStateCommand"/> class.
        /// </summary>
        /// <param name="state">The new node state.</param>
        /// <param name="nodeModels">The nodes to modify.</param>
        public ChangeNodeStateCommand(ModelState state, IReadOnlyList<AbstractNodeModel> nodeModels)
            : base(L10n.Tr("Change Node State", null), L10n.Tr("Change Nodes State", null), state, nodeModels) { }

        /// <summary>
        /// Initializes a new instance of the <see cref="ChangeNodeStateCommand"/> class.
        /// </summary>
        /// <param name="state">The new node state.</param>
        /// <param name="nodeModels">The nodes to modify.</param>
        public ChangeNodeStateCommand(ModelState state, params AbstractNodeModel[] nodeModels)
            : this(state, (IReadOnlyList<AbstractNodeModel>)nodeModels) { }

        /// <summary>
        /// Default command handler.
        /// </summary>
        /// <param name="undoState">The undo state component.</param>
        /// <param name="graphModelState">The graph model state component.</param>
        /// <param name="command">The command.</param>
        [UsedImplicitly]
        public static void DefaultCommandHandler(UndoStateComponent undoState, GraphModelStateComponent graphModelState, ChangeNodeStateCommand command)
        {
            if (!command.Models.Exists(t => t.IsDisableable()))
                return;

            using (var undoStateUpdater = undoState.UpdateScope)
            {
                undoStateUpdater.SaveState(graphModelState);
            }

            using (var graphUpdater = graphModelState.UpdateScope)
            using (var changeScope = graphModelState.GraphModel.ChangeDescriptionScope)
            {
                foreach (var nodeModel in command.Models)
                {
                    nodeModel.State = command.Value;
                }
                graphUpdater.MarkUpdated(changeScope.ChangeDescription);
            }
        }
    }

    /// <summary>
    /// Command to change the mode of a node.
    /// </summary>
    [UnityRestricted]
    internal class ChangeNodeModeCommand : UndoableCommand
    {
        /// <summary>
        /// The node whose mode is changed.
        /// </summary>
        public NodeModel NodeModel;

        /// <summary>
        /// The new mode index.
        /// </summary>
        public int NewNodeModeIndex;

        /// <summary>
        /// Initializes a new instance of the <see cref="ChangeNodeModeCommand"/> class.
        /// </summary>
        public ChangeNodeModeCommand()
        {
            UndoString = L10n.Tr("Change Node Mode", null);
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="ChangeNodeModeCommand"/> class.
        /// </summary>
        /// <param name="nodeModel">The node model to change.</param>
        /// <param name="newNodeModeIndex">The node mode index to change to.</param>
        public ChangeNodeModeCommand(NodeModel nodeModel, int newNodeModeIndex) : this()
        {
            NodeModel = nodeModel;
            NewNodeModeIndex = newNodeModeIndex;
        }

        /// <summary>
        /// Default command handler.
        /// </summary>
        /// <param name="undoState">The undo state component.</param>
        /// <param name="graphModelState">The graph model state component.</param>
        /// <param name="command">The command.</param>
        [UsedImplicitly]
        public static void DefaultCommandHandler(UndoStateComponent undoState, GraphModelStateComponent graphModelState, ChangeNodeModeCommand command)
        {
            using (var undoStateUpdater = undoState.UpdateScope)
            {
                undoStateUpdater.SaveState(graphModelState);
            }

            using (var graphUpdater = graphModelState.UpdateScope)
            using (var changeScope = graphModelState.GraphModel.ChangeDescriptionScope)
            {
                command.NodeModel.ChangeMode(command.NewNodeModeIndex);
                graphUpdater.MarkUpdated(changeScope.ChangeDescription);
            }
        }
    }
}
