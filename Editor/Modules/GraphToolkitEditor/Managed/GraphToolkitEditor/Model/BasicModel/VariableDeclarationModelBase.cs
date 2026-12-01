// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Collections;
using Unity.GraphToolkit.Editor.ContextualMenuItems;
using Unity.GraphToolkit.Editor.Implementation;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.Pool;

namespace Unity.GraphToolkit.Editor
{
    /// <summary>
    /// Flags for determining whether a variable is read, write, or both.
    /// </summary>
    /// <remarks>
    /// 'ModifierFlags' defines access control options for a variable and specifies
    /// whether it can be <see cref="ModifierFlags.None"/>, <see cref="ModifierFlags.Read"/>,
    /// <see cref="ModifierFlags.Write"/>, or <see cref="ModifierFlags.ReadWrite"/>.
    /// </remarks>
    [Flags]
    [UnityRestricted]
    internal enum ModifierFlags
    {
        /// <summary>
        /// The variable is neither read nor write.
        /// </summary>
        None = 0,
        /// <summary>
        /// The variable is read-only.
        /// </summary>
        Read = 1 << 0,
        /// <summary>
        /// The variable is write-only.
        /// </summary>
        Write = 1 << 1,
        /// <summary>
        /// The variable is both read and write.
        /// </summary>
        ReadWrite = Read | Write,
    }

    /// <summary>
    /// Variable flags.
    /// </summary>
    [Flags]
    [UnityRestricted]
    internal enum VariableFlags
    {
        /// <summary>
        /// Empty flags.
        /// </summary>
        None = 0,

        /// <summary>
        /// The variable was automatically generated.
        /// </summary>
        Generated = 1,

        /// <summary>
        /// The variable is hidden.
        /// </summary>
        Hidden = 2,
    }

    /// <summary>
    /// The possible scopes of variables.
    /// </summary>
    [UnityRestricted]
    internal enum VariableScope
    {
        /// <summary>
        /// Local scope, used only within the graph.
        /// </summary>
        Local,

        /// <summary>
        /// Exposed scope, settable through the global inspector.
        /// </summary>
        Exposed,

        //Global // for the future
    }

    /// <summary>
    /// Base class for variable declarations.
    /// </summary>
    [Serializable]
    [UnityRestricted]
    internal abstract partial class VariableDeclarationModelBase : DeclarationModel, IGroupItemModel, IVariable
    {
        [SerializeField, InspectorUseProperty(nameof(UniqueId)), DisableInInspector, VariableAdvanced]
#pragma warning disable CS0169
        // ReSharper disable once NotAccessedField.Local
        string m_UniqueId;
#pragma warning restore CS0169

        /// <summary>
        /// The variable unique id.
        /// </summary>
        public string UniqueId => Guid.ToString();

        /// <summary>
        /// The variable flags.
        /// </summary>
        /// <remarks>Setter implementations should set the <see cref="ChangeHint.Data"/> change hint.</remarks>
        public abstract VariableFlags VariableFlags { get; set; }

        /// <summary>
        /// The read/write modifiers.
        /// </summary>
        /// <remarks>Setter implementations should set the <see cref="ChangeHint.Data"/> change hint.</remarks>
        public abstract ModifierFlags Modifiers { get; set; }

        /// <summary>
        /// When acting as an input or output for a subgraph, whether the variable should show up on the inspector only,
        /// or on both the subgraph node and the inspector.
        /// </summary>
        /// <remarks>Setter implementations should set the <see cref="ChangeHint.Data"/> change hint.</remarks>
        public abstract bool ShowOnInspectorOnly { get; set; }

        /// <summary>
        /// Gets the name of the variable with non-alphanumeric characters replaced by an underscore.
        /// </summary>
        /// <returns>The name of the variable with non-alphanumeric characters replaced by an underscore.</returns>
        public virtual string GetVariableName() => Title.CodifyString();

        /// <summary>
        /// The Subtitle of the variable declaration model.
        /// </summary>
        /// <remarks>Dynamic implementations should set the <see cref="ChangeHint.Data"/> change hint when the value changes.</remarks>
        public virtual string Subtitle => string.Empty;

        /// <inheritdoc />
        #pragma warning disable UAC2001 // Avoid Linq
        public virtual IEnumerable<GraphElementModel> ContainedModels => Enumerable.Repeat(this, 1);
#pragma warning restore UAC2001

        /// <summary>
        /// The type of the variable.
        /// </summary>
        /// <remarks>Setter implementations should set the <see cref="ChangeHint.Data"/> change hint.</remarks>
        public abstract TypeHandle DataType { get; set; }

        /// <summary>
        /// Check if the variable declaration model is an output.
        /// </summary>
        public bool IsOutput => Modifiers == ModifierFlags.Write;

        /// <summary>
        /// Check if the variable declaration model is an input.
        /// </summary>
        public bool IsInput => Modifiers == ModifierFlags.Read;

        /// <summary>
        /// Check if the variable declaration model is an input or output.
        /// </summary>
        public bool IsInputOrOutput => IsOutput || IsInput;

        /// <summary>
        /// Whether a set variable node can be created for this variable declaration model. By default, input and output cannot be created as they are meant to be used as subgraph inputs and outputs.
        /// </summary>
        public bool CanCreateSetVariableNode => !IsInputOrOutput;

        /// <summary>
        /// The scope of the variable.
        /// </summary>
        /// <remarks>Setter implementations should set the <see cref="ChangeHint.Data"/> change hint.</remarks>
        public abstract VariableScope Scope { get; set; }

        /// <inheritdoc />
        [field: NonSerialized]
        public virtual GroupModelBase ParentGroup { get; set; }

        /// <summary>
        /// A tooltip to show on nodes associated with this variable.
        /// </summary>
        public abstract string Tooltip { get; set; }

        /// <summary>
        /// The human-readable name of the data type of the variable declaration model.
        /// </summary>
        public virtual string DataTypeString => DataType.FriendlyName ?? string.Empty;

        /// <summary>
        /// The string used to describe this variable.
        /// </summary>
        public virtual string VariableString => "Variable";

        /// <summary>
        /// The default tooltip when <see cref="Tooltip"/> is not set.
        /// </summary>
        /// <remarks>The default tooltip consists of the <see cref="VariableString"/> and the <see cref="DataTypeString"/>.</remarks>
        public string DefaultTooltip => $"{VariableString}" + (string.IsNullOrEmpty(DataTypeString) ? "" : $" of type {DataTypeString}");

        /// <summary>
        /// The default value for this variable.
        /// </summary>
        public abstract Constant InitializationModel { get; set; }

        /// <summary>
        /// Whether this variable declaration model has at least one connected variable node in the graph.
        /// </summary>
        public bool IsConnected
        {
            get
            {
                if (GraphModel == null)
                    return false;

                foreach (var nodeModel in GraphModel.NodeModels)
                {
                    if (nodeModel is VariableNodeModel hasDeclarationModel && hasDeclarationModel.DeclarationModel == this && hasDeclarationModel.IsConnected)
                        return true;
                }

                return false;
            }
        }

        /// <summary>
        /// Indicates whether a <see cref="VariableDeclarationModelBase"/> requires initialization.
        /// </summary>
        /// <returns>True if the variable declaration model requires initialization, false otherwise.</returns>
        public virtual bool RequiresInitialization()
        {
            var dataType = DataType.Resolve();
            return dataType.IsValueType ||
                   dataType == typeof(string) ||
                   typeof(UnityEngine.Object).IsAssignableFrom(dataType) ||
                   TypeExtensions.IsListOrArray(dataType);
        }

        /// <summary>
        /// Sets the <see cref="InitializationModel"/> to a new value.
        /// </summary>
        public abstract void CreateInitializationValue();

        /// <summary>
        /// Updates the value of the set variable nodes that follow the default value of this variable.
        /// </summary>
        /// <remarks>Set variable nodes whose value was changed by the user keep their value.</remarks>
        internal void UpdateSetVariableNodeValues()
        {
            if (GraphModel == null)
                return;

            using var dispose = ListPool<VariableNodeModel>.Get(out var variableNodes);
            GraphModel.FindReferencesInGraph(this, variableNodes);
            foreach (var variableNode in variableNodes)
            {
                if (variableNode.Mode == VariableNodeMode.Set)
                    variableNode.UpdateValueFromDefault();
            }
        }

        /// <summary>
        /// Returns if this variable is used in the graph, it won't be selected when select unused is dispatched.
        /// </summary>
        /// <returns>If this variable is used in the graph, it won't be selected when select unused is dispatched.</returns>
        public virtual bool IsUsed()
        {
            foreach (var node in GraphModel.NodeModels)
            {
                if (node is VariableNodeModel nodeModel)
                {
                    if (ReferenceEquals(nodeModel.VariableDeclarationModel, this) && nodeModel.GetPorts().Exists(t => t.IsConnected()))
                        return true;
                }
            }

            return false;
        }

        /// <inheritdoc />
        public override void OnBeforeCopy()
        {
            base.OnBeforeCopy();

            // ReSharper disable once SuspiciousTypeConversion.Global
            (InitializationModel as ICopyPasteCallbackReceiver)?.OnBeforeCopy();
        }

        /// <inheritdoc />
        public override void OnAfterCopy()
        {
            base.OnAfterCopy();

            // ReSharper disable once SuspiciousTypeConversion.Global
            (InitializationModel as ICopyPasteCallbackReceiver)?.OnAfterCopy();
        }

        /// <inheritdoc />
        public override void OnAfterPaste()
        {
            base.OnAfterPaste();

            // ReSharper disable once SuspiciousTypeConversion.Global
            (InitializationModel as ICopyPasteCallbackReceiver)?.OnAfterPaste();
        }

        /// <inheritdoc />
        public IGroupItemModel GetGroupItemInTargetGraph(GraphModel targetGraphModel, Dictionary<VariableDeclarationModelBase, VariableDeclarationModelBase> variableTranslation)
        {
            return variableTranslation[this];
        }

        bool IVariable.TryGetDefaultValue<T>(out T value)
        {
            if (InitializationModel == null)
            {
                value = default;
                return false;
            }
            return InitializationModel.TryGetValue(out value);
        }

        bool IVariable.TrySetDefaultValue<T>(T value)
        {

            CheckModificationLock();

            if (InitializationModel == null)
                return false;

            if (!InitializationModel.TrySetValue(value))
                return false;

            UpdateSetVariableNodeValues();
            return true;
        }

        string IVariable.Name
        {
            get => Title;
            set
            {
                CheckModificationLock();
                Title = value;
            }
        }

        Type IVariable.DataType
        {
            get => DataType.Resolve();
            set
            {
                CheckModificationLock();
                DataType = value.GenerateTypeHandle();
            }
        }

        VariableKind IVariable.VariableKind
        {
            get
            {
                if (Modifiers == ModifierFlags.Write)
                    return VariableKind.Output;
                if (Modifiers == ModifierFlags.Read)
                    return VariableKind.Input;
                return VariableKind.Local;
            }
            set
            {
                CheckModificationLock();
                switch (value)
                {
                    case VariableKind.Input:
                        Modifiers = ModifierFlags.Read;
                        Scope = GraphModel.AllowExposedVariableCreation ? VariableScope.Exposed : VariableScope.Local;
                        break;
                    case VariableKind.Output:
                        Modifiers = ModifierFlags.Write;
                        Scope = GraphModel.AllowExposedVariableCreation? VariableScope.Exposed : VariableScope.Local;
                        break;
                    case VariableKind.Local:
                        Modifiers = ModifierFlags.None;
                        Scope = VariableScope.Local;
                        break;
                }
            }
        }

        void IVariable.RemoveFromGraph(bool forceRemove)
        {
            (GraphModel as GraphModelImp)?.RemoveVariable(this, forceRemove);
        }

        void IVariable.GetNodes(List<IVariableNode> nodes)
        {
            if (nodes == null)
                throw new ArgumentNullException(nameof(nodes), "The list provided to retrieve variable nodes cannot be null.");

            nodes.Clear();
            GraphModel?.FindReferencesInGraph(this, nodes);
        }

        int IVariable.NodeCount
        {
            get
            {
                if (GraphModel == null)
                    return 0;

                var count = 0;
                foreach (var nodeModel in GraphModel.NodeModels)
                {
                    if (nodeModel is VariableNodeModel hasDeclarationModel && hasDeclarationModel.DeclarationModel == this)
                        ++count;
                }

                return count;
            }
        }

        /// <inheritdoc />
        public override IReadOnlyList<ContextualMenuItem> ContextualMenuItems => k_ContextualMenuItems;

        [AutoStaticsCleanupOnCodeReload]
        static List<ContextualMenuItem> k_ContextualMenuItems = new() {
            ContextualMenuHelpers.createVariableItem,
            ContextualMenuHelpers.createGroupItem,
            ContextualMenuHelpers.cutItem,
            ContextualMenuHelpers.copyItem,
            ContextualMenuHelpers.pasteItem,
            ContextualMenuHelpers.renameItem,
            ContextualMenuHelpers.duplicateItem,
            ContextualMenuHelpers.deleteItem,
            ContextualMenuHelpers.selectAllItem,
            ContextualMenuHelpers.selectUnusedItem,
        };
    }
}
