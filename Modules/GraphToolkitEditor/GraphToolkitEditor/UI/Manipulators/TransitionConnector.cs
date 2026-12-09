// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using UnityEditor.ShortcutManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace Unity.GraphToolkit.Editor
{
    /// <summary>
    /// A manipulator to create transitions between states.
    /// </summary>
    [UnityRestricted]
    internal class TransitionConnector : MouseManipulator
    {
        const float k_WireCreationDistanceThreshold = WireUtilities.WireCreationDistanceThreshold;

        StateModel m_AnchorStateModel;
        GraphElement m_ConnectionTargetState;
        AbstractTransition m_TransitionCandidate;
        AbstractTransition m_ManipulatedTransition;

        bool m_Active;
        bool m_IsMovingFromConnector;
        MouseButton m_ActiveButton = MouseButton.LeftMouse;
        bool m_ClickToFinish;
        bool m_ArmOnRelease;
        Vector2 m_MouseDownPosition;

        /// <summary>
        /// Whether a transition is currently being created or manipulated by this manipulator.
        /// </summary>
        public bool IsActive => m_Active;

        /// <summary>
        /// The element that owns this manipulator.
        /// </summary>
        protected GraphElement OwnerElement => target as GraphElement;

        /// <summary>
        /// The model of the element that owns this manipulator.
        /// </summary>
        protected StateModel OwnerModel => OwnerElement?.Model as StateModel;

        /// <summary>
        /// The graph view that contains the element that owns this manipulator.
        /// </summary>
        protected GraphView GraphView => OwnerElement?.GraphView;

        /// <summary>
        /// The transition candidate model.
        /// </summary>
        protected AbstractGhostTransitionSupportModel TransitionCandidateModel => m_TransitionCandidate?.TransitionModel as AbstractGhostTransitionSupportModel;

        /// <summary>
        /// A function used to create the ghost transition model. If null, a default <see cref="GhostTransitionSupportModel"/> will be created.
        /// </summary>
        public Func<GraphModel, GhostTransitionSupportModel> GhostTransitionModelCreator { get; set; } = null;

        /// <summary>
        /// Initializes a new instance of the <see cref="TransitionConnector"/> class.
        /// </summary>
        public TransitionConnector()
        {
            m_Active = false;
            activators.Add(new ManipulatorActivationFilter { button = MouseButton.LeftMouse });
        }

        /// <inheritdoc />
        protected override void RegisterCallbacksOnTarget()
        {
            target.RegisterCallback<MouseDownEvent>(OnMouseDown);
            target.RegisterCallback<MouseMoveEvent>(OnMouseMove);
            target.RegisterCallback<MouseUpEvent>(OnMouseUp);
            target.RegisterCallback<KeyDownEvent>(OnKeyDown);
            target.RegisterCallback<MouseCaptureOutEvent>(OnCaptureOut);
        }

        /// <inheritdoc />
        protected override void UnregisterCallbacksFromTarget()
        {
            target.UnregisterCallback<MouseDownEvent>(OnMouseDown);
            target.UnregisterCallback<MouseMoveEvent>(OnMouseMove);
            target.UnregisterCallback<MouseUpEvent>(OnMouseUp);
            target.UnregisterCallback<KeyDownEvent>(OnKeyDown);
            target.UnregisterCallback<MouseCaptureOutEvent>(OnCaptureOut);
        }

        void OnMouseDown(MouseDownEvent e)
        {
            if (m_Active)
            {
                e.StopImmediatePropagation();
                return;
            }

            // The create transition binding is checked first: it can be rebound to a button or modifiers
            // no activator covers, and it takes precedence over starting from the state's edge.
            var matchesBinding = MatchesCreateTransitionBinding(e, GraphView?.GraphTool);
            if (!matchesBinding && !CanStartManipulation(e))
            {
                return;
            }

            m_ActiveButton = (MouseButton)e.button;
            m_MouseDownPosition = e.localMousePosition;

            if (HandleMouseDown(e, matchesBinding))
            {
                m_Active = true;
                target.CaptureMouse();
                e.StopImmediatePropagation();
            }
        }

        /// <summary>
        /// Handles a mouse down event.
        /// </summary>
        /// <param name="evt">The mouse down event.</param>
        /// <param name="matchesCreateTransitionBinding">Whether the event matches the binding that starts
        /// a transition from anywhere on the state, rather than only from its edge.</param>
        protected bool HandleMouseDown(MouseDownEvent evt, bool matchesCreateTransitionBinding)
        {
            if (PlaceholderModelHelper.IsMissingTypeModel(OwnerModel))
                return false;

            if (matchesCreateTransitionBinding)
                return StartFromAnywhereOnOwner(evt);

            var border = OwnerElement?.Border;

            if (border == null || !border.ContainsPoint(border.WorldToLocal(evt.mousePosition)))
                return false;

            CreateTransitionCandidate();
            PickTransitionFromState(OwnerModel, evt.mousePosition, true, out m_ManipulatedTransition, out m_IsMovingFromConnector);

            GraphElement anchorStateUI;

            if (m_ManipulatedTransition == null)
            {
                var snappedPoint = Vector2.zero;
                var anchorStateSide = AnchorSide.None;
                var anchorStateOffset = 0f;

                if (border is StateBorder stateBorder)
                {
                    var borderPoint = stateBorder.WorldToLocal(evt.mousePosition);
                    (snappedPoint, anchorStateSide, anchorStateOffset) = stateBorder.SnapPointToBorder(borderPoint, true);
                    snappedPoint = stateBorder.LocalToWorld(snappedPoint);
                }

                if (anchorStateSide == AnchorSide.None)
                {
                    Reset();
                    return false;
                }

                anchorStateUI = OwnerElement;
                InitOutgoingCandidateFromOwner(snappedPoint, anchorStateSide, anchorStateOffset, evt.mousePosition);
            }
            else
            {
                if (m_IsMovingFromConnector)
                {
                    m_AnchorStateModel = m_ManipulatedTransition.TransitionModel.ToPort.NodeModel as StateModel;
                }
                else
                {
                    m_AnchorStateModel = m_ManipulatedTransition.TransitionModel.FromPort.NodeModel as StateModel;
                }

                if (m_AnchorStateModel == null)
                {
                    Reset();
                    return false;
                }

                anchorStateUI = m_AnchorStateModel.GetView<GraphElement>(GraphView);

                // Hide manipulated transition.
                m_ManipulatedTransition.style.display = DisplayStyle.None;

                // Update candidate model using manipulated transition model.
                var (snappedPoint, _, anchorSide, anchorOffset) = SnapPoint(evt.mousePosition);
                if (m_IsMovingFromConnector)
                {
                    TransitionCandidateModel.FromWorldPoint = snappedPoint;
                    TransitionCandidateModel.FromNodeAnchorSide = anchorSide;
                    TransitionCandidateModel.FromNodeAnchorOffset = anchorOffset;

                    TransitionCandidateModel.ToNodeAnchorSide = m_ManipulatedTransition.TransitionModel.ToNodeAnchorSide;
                    TransitionCandidateModel.ToNodeAnchorOffset = m_ManipulatedTransition.TransitionModel.ToNodeAnchorOffset;

                    TransitionCandidateModel.FromPort = null;
                    TransitionCandidateModel.ToPort = m_ManipulatedTransition.TransitionModel.ToPort;
                }
                else
                {
                    TransitionCandidateModel.ToWorldPoint = snappedPoint;
                    TransitionCandidateModel.ToNodeAnchorSide = anchorSide;
                    TransitionCandidateModel.ToNodeAnchorOffset = anchorOffset;

                    TransitionCandidateModel.FromNodeAnchorSide = m_ManipulatedTransition.TransitionModel.FromNodeAnchorSide;
                    TransitionCandidateModel.FromNodeAnchorOffset = m_ManipulatedTransition.TransitionModel.FromNodeAnchorOffset;

                    TransitionCandidateModel.FromPort = m_ManipulatedTransition.TransitionModel.FromPort;
                    TransitionCandidateModel.ToPort = null;
                }

                m_ConnectionTargetState = OwnerElement;
            }

            ShowNodeConnector(m_ConnectionTargetState);

            // When moving an existing transition, only the end being dragged shows its connector.
            if (m_ManipulatedTransition == m_TransitionCandidate)
                ShowNodeConnector(anchorStateUI);
            else
                HideNodeConnector(anchorStateUI);

            m_TransitionCandidate.DoCompleteUpdate();

            return true;
        }

        /// <summary>
        /// Whether a mouse event matches the binding that starts a transition from anywhere on a state.
        /// </summary>
        /// <param name="evt">The mouse event.</param>
        /// <param name="tool">The tool whose bindings to check.</param>
        /// <returns>True if the event matches the binding.</returns>
        public static bool MatchesCreateTransitionBinding(IMouseEvent evt, GraphTool tool)
        {
            if (evt == null || tool == null)
                return false;

            // Built through the shortcut system's own conversion so that the platform's mapping of the
            // action modifier is applied the same way here as it is when a binding is matched.
            var pressed = KeyCombination.FromKeyboardInput((KeyCode)((int)KeyCode.Mouse0 + evt.button), evt.modifiers);

            foreach (var combination in GetCreateTransitionBinding(tool).keyCombinationSequence)
            {
                if (combination.Equals(pressed))
                    return true;
            }

            return false;
        }

        static ShortcutBinding GetCreateTransitionBinding(GraphTool tool)
        {
            try
            {
                return ShortcutCreateTransitionEvent.GetCurrentBinding(tool);
            }
            catch (ArgumentException)
            {
                // ShortcutManager throws for a tool that has not registered the shortcut, which is that
                // tool declining it, and is honoured like a cleared binding: nothing matches.
                return ShortcutBinding.empty;
            }
        }

        /// <summary>
        /// Starts a transition from a press anywhere on the owner state, anchored at the point of its
        /// border nearest the mouse.
        /// </summary>
        /// <remarks>
        /// Dragging from here finishes the transition on release, exactly like dragging from the state's
        /// edge. Releasing without dragging instead arms the same click-to-finish flow the "Create
        /// Transition" menu item uses, so the target can be picked with a second click.
        /// </remarks>
        /// <param name="evt">The mouse down event that started the transition.</param>
        bool StartFromAnywhereOnOwner(MouseDownEvent evt)
        {
            if (OwnerElement == null || GraphView == null)
                return false;

            CreateTransitionCandidate();
            if (m_TransitionCandidate == null)
                return false;

            var (anchorPoint, anchorSide, anchorOffset) = SnapToOwnerBorder(evt.mousePosition);

            InitOutgoingCandidateFromOwner(anchorPoint, anchorSide, anchorOffset, evt.mousePosition);
            ShowNodeConnector(OwnerElement);
            m_TransitionCandidate.DoCompleteUpdate();

            m_ArmOnRelease = true;
            return true;
        }

        /// <summary>
        /// Starts a transition from the "Create Transition" menu item. Like dragging from a
        /// state's edge, anchored where the menu was opened (snapped to the border) and finalized
        /// by a click.
        /// </summary>
        /// <param name="worldPosition">The world position where the menu was opened on the state.</param>
        internal void CreateFromMenu(Vector2 worldPosition)
        {
            if (m_Active || OwnerElement == null || OwnerModel == null)
                return;

            CreateTransitionCandidate();
            if (m_TransitionCandidate == null)
                return;

            var (anchorPoint, anchorSide, anchorOffset) = SnapToOwnerBorder(worldPosition);

            InitOutgoingCandidateFromOwner(anchorPoint, anchorSide, anchorOffset, anchorPoint);
            ShowNodeConnector(OwnerElement);
            m_TransitionCandidate.DoCompleteUpdate();

            m_ClickToFinish = true;
            m_Active = true;
            m_ActiveButton = MouseButton.LeftMouse;
            target.CaptureMouse();
        }

        // Snaps a world position to the owner state's border, falling back to the bottom-center.
        (Vector2 point, AnchorSide side, float offset) SnapToOwnerBorder(Vector2 worldPosition)
        {
            if (OwnerElement.Border is StateBorder stateBorder)
            {
                var (snapped, side, offset) = stateBorder.SnapPointToBorder(stateBorder.WorldToLocal(worldPosition), false);
                if (side != AnchorSide.None)
                    return (stateBorder.LocalToWorld(snapped), side, offset);
            }

            const float centerRatio = 0.5f;
            var bottomOffset = OwnerElement.localBound.width * centerRatio;
            return (OwnerElement.GetPositionFromAnchorAndOffset(AnchorSide.Bottom, bottomOffset, GraphView.Zoom), AnchorSide.Bottom, bottomOffset);
        }

        void OnMouseMove(MouseMoveEvent e)
        {
            if (!m_Active) return;
            HandleMouseMove(e);
            e.StopPropagation();
        }

        /// <summary>
        /// Handles a mouse move event.
        /// </summary>
        /// <param name="evt">The mouse move event.</param>
        protected virtual void HandleMouseMove(MouseMoveEvent evt)
        {
            var (snappedPoint, snappedElement, anchorSide, anchorOffset) = SnapPoint(evt.mousePosition);

            if (m_IsMovingFromConnector)
            {
                TransitionCandidateModel.FromWorldPoint = snappedPoint;
                TransitionCandidateModel.FromNodeAnchorSide = anchorSide; // for proper drawing
                TransitionCandidateModel.FromNodeAnchorOffset = anchorOffset;
            }
            else
            {
                TransitionCandidateModel.ToWorldPoint = snappedPoint;
                TransitionCandidateModel.ToNodeAnchorSide = anchorSide; // for proper drawing
                TransitionCandidateModel.ToNodeAnchorOffset = anchorOffset;
            }

            if (m_ConnectionTargetState != snappedElement)
            {
                HideNodeConnector(m_ConnectionTargetState);
                m_ConnectionTargetState = snappedElement;
            }

            if (anchorSide != AnchorSide.None)
            {
                ShowNodeConnector(m_ConnectionTargetState);
            }
            else
            {
                HideNodeConnector(m_ConnectionTargetState);
            }

            m_TransitionCandidate.DoCompleteUpdate();
        }

        void OnMouseUp(MouseUpEvent e)
        {
            if (!m_Active || (MouseButton)e.button != m_ActiveButton)
                return;

            var dragged = Vector2.Distance(m_MouseDownPosition, e.localMousePosition) > k_WireCreationDistanceThreshold;

            // A modifier-initiated press that never turned into a drag is a request to enter transition
            // creation mode, not to cancel: stay active, keep the mouse captured, and let the next click
            // pick the target.
            if (m_ArmOnRelease && !dragged)
            {
                m_ArmOnRelease = false;
                m_ClickToFinish = true;
                e.StopPropagation();
                return;
            }

            try
            {
                // The menu and click-to-finish flows have no initial press, so the click always finalizes.
                if (m_ClickToFinish || dragged)
                    HandleMouseUp(e);
                else
                    Reset();
            }
            finally
            {
                m_ClickToFinish = false;
                m_ArmOnRelease = false;
                m_Active = false;
                target.ReleaseMouse();
                e.StopPropagation();
            }
        }

        /// <summary>
        /// Handles a mouse up event.
        /// </summary>
        /// <param name="evt">The mouse up event.</param>
        protected virtual void HandleMouseUp(MouseUpEvent evt)
        {
            var (_, snappedElement, targetStateSide, targetStateOffset) = SnapPoint(evt.mousePosition);

            var anchorStateUI = m_AnchorStateModel.GetView<GraphElement>(GraphView);

            HideNodeConnector(anchorStateUI);
            HideNodeConnector(m_ConnectionTargetState);

            if (snappedElement == null)
            {
                var anchorSide = m_IsMovingFromConnector ? TransitionCandidateModel.ToNodeAnchorSide : TransitionCandidateModel.FromNodeAnchorSide;
                var anchorOffset = m_IsMovingFromConnector ? TransitionCandidateModel.ToNodeAnchorOffset : TransitionCandidateModel.FromNodeAnchorOffset;
                var draggedTransition = (m_ManipulatedTransition == m_TransitionCandidate) ? TransitionCandidateModel : m_ManipulatedTransition.TransitionModel;
                var localPosition = GraphView.ContentViewContainer.WorldToLocal(evt.mousePosition);
                var anchorStateModel = m_AnchorStateModel;

                var fromStateLocalBounds = anchorStateUI?.localBound ?? default;
                float newStateAnchorOffset;
                AnchorSide newStateAnchorSide;
                switch (anchorSide)
                {
                    case AnchorSide.Right:
                        newStateAnchorSide = AnchorSide.Left;
                        newStateAnchorOffset = fromStateLocalBounds.height * 0.5f;
                        break;
                    case AnchorSide.Left:
                        newStateAnchorSide = AnchorSide.Right;
                        newStateAnchorOffset = fromStateLocalBounds.height * 0.5f;
                        break;
                    case AnchorSide.Top:
                        newStateAnchorSide = AnchorSide.Bottom;
                        newStateAnchorOffset = fromStateLocalBounds.width * 0.5f;
                        break;
                    case AnchorSide.None:
                    case AnchorSide.Bottom:
                    default:
                        newStateAnchorSide = AnchorSide.Top;
                        newStateAnchorOffset = fromStateLocalBounds.width * 0.5f;
                        break;
                }

                // The library's callback can fire asynchronously (e.g. cancelling on focus loss is
                // deferred by a scheduled task), so a new interaction may already have replaced
                // m_TransitionCandidate by the time it runs. Only reset if this callback's candidate
                // is still the current one, otherwise it would tear down an unrelated, in-flight drag.
                var pendingCandidate = m_TransitionCandidate;
                ItemLibraryService.ShowGraphNodes(GraphView, evt.mousePosition, item =>
                {
                    if (item is GraphNodeModelLibraryItem nodeItem)
                    {
                        GraphView.Dispatch(new CreateStateFromTransitionCommand(
                            nodeItem, draggedTransition, anchorStateModel, localPosition,
                            anchorSide, anchorOffset,
                            newStateAnchorSide, newStateAnchorOffset));
                    }

                    if (m_TransitionCandidate == pendingCandidate)
                        Reset();
                });
            }
            else if (targetStateSide != AnchorSide.None && snappedElement.Model is StateModel targetStateModel)
            {
                if (m_ManipulatedTransition == m_TransitionCandidate)
                {
                    GraphView.Dispatch(new CreateTransitionSupportCommand(
                        m_AnchorStateModel, TransitionCandidateModel.FromNodeAnchorSide, TransitionCandidateModel.FromNodeAnchorOffset,
                        targetStateModel, targetStateSide, targetStateOffset));
                }
                else
                {
                    GraphView.Dispatch(new MoveTransitionSupportCommand(
                        m_ManipulatedTransition.TransitionModel, targetStateSide, targetStateOffset,
                        m_IsMovingFromConnector ? MoveTransitionSupportCommand.FromTo.FromState : MoveTransitionSupportCommand.FromTo.ToState, targetStateModel));
                }

                Reset();

                // The transition only gets a mouse enter on the next mouse move, so keep the connector
                // under the mouse until then.
                (snappedElement.Border as StateBorder)?.ResumeConnectorUnderMouse(evt.mousePosition);
            }
        }

        /// <summary>
        /// Handles a key down event.
        /// </summary>
        /// <param name="e">The key down event.</param>
        protected virtual void OnKeyDown(KeyDownEvent e)
        {
            if (e.keyCode != KeyCode.Escape || !m_Active)
                return;

            Reset();

            m_Active = false;
            target.ReleaseMouse();
            e.StopPropagation();
        }

        /// <summary>
        /// Handles a capture out event.
        /// </summary>
        /// <param name="e">The capture out event.</param>
        protected virtual void OnCaptureOut(MouseCaptureOutEvent e)
        {
            m_Active = false;
            if (TransitionCandidateModel != null)
                Reset(false);
        }

        // Sets up the candidate as an outgoing transition anchored on the owner state.
        void InitOutgoingCandidateFromOwner(Vector2 fromWorldPoint, AnchorSide fromSide, float fromOffset, Vector2 toWorldPoint)
        {
            m_IsMovingFromConnector = false;
            m_AnchorStateModel = OwnerModel;
            m_ManipulatedTransition = m_TransitionCandidate;

            TransitionCandidateModel.FromWorldPoint = fromWorldPoint;
            TransitionCandidateModel.FromPort = OwnerModel.GetOutPort();
            TransitionCandidateModel.FromNodeAnchorSide = fromSide;
            TransitionCandidateModel.FromNodeAnchorOffset = fromOffset;

            TransitionCandidateModel.ToWorldPoint = toWorldPoint;
            TransitionCandidateModel.ToPort = null;
            TransitionCandidateModel.ToNodeAnchorSide = AnchorSide.None;
            TransitionCandidateModel.ToNodeAnchorOffset = 0;

            m_ConnectionTargetState = null;
        }

        void CreateTransitionCandidate()
        {
            if (m_TransitionCandidate != null)
                Reset();

            var model = GhostTransitionModelCreator != null ? GhostTransitionModelCreator.Invoke(GraphView.GraphModel) : new GhostTransitionSupportModel { GraphModel = GraphView.GraphModel };
            m_TransitionCandidate = ModelViewFactory.CreateUI<AbstractTransition>(GraphView, model);

            if (m_TransitionCandidate == null)
                return;

            m_TransitionCandidate.Layer = int.MaxValue;
            GraphView.AddElement(m_TransitionCandidate);
        }

        void Reset(bool removeCandidate = true)
        {
            if (removeCandidate)
            {
                if (m_ManipulatedTransition != null && m_ManipulatedTransition != m_TransitionCandidate)
                {
                    // Revert display value to non-overridden.
                    m_ManipulatedTransition.style.display = StyleKeyword.Null;
                }

                if (m_TransitionCandidate != null)
                {
                    GraphView.RemoveElement(m_TransitionCandidate);
                    m_TransitionCandidate.ResetLayer();
                }

                m_TransitionCandidate = null;
                m_ManipulatedTransition = null;
            }

            m_ConnectionTargetState = null;
            m_AnchorStateModel = null;
            m_ClickToFinish = false;
            m_ArmOnRelease = false;
        }

        void ShowNodeConnector(GraphElement node)
        {
            if (node is INodeWithConnector nodeWithConnector)
            {
                nodeWithConnector.ShowConnector(m_TransitionCandidate);
            }
        }

        void HideNodeConnector(GraphElement node)
        {
            if (node is INodeWithConnector nodeWithConnector)
            {
                nodeWithConnector.HideConnector(m_TransitionCandidate);
            }
        }

        (Vector2 SnappedPosition, GraphElement SnappedElement, AnchorSide SnappedSide, float Offset) SnapPoint(Vector2 globalPoint)
        {
            GraphElement snappedElement = null;
            StateModel snappedStateModel = null;
            var snappedDistance = float.MaxValue;

            foreach (var nodeModel in GraphView.GraphModel.NodeModels)
            {
                if (nodeModel is not StateModel stateModel || stateModel == m_AnchorStateModel)
                    continue;

                var stateUI = stateModel.GetView<GraphElement>(GraphView);
                if (stateUI != null)
                {
                    var bounds = stateUI.worldBound;

                    var interactionBorder = stateUI.Border;
                    if (interactionBorder != null)
                        bounds = interactionBorder.worldBound;
                    if (bounds.Contains(globalPoint))
                    {
                        // The interaction borders of neighbouring states overlap, so pick the closest state
                        // rather than the first one found.
                        var distance = RectUtils.SqrDistanceToPoint(stateUI.worldBound, globalPoint);
                        if (distance < snappedDistance)
                        {
                            snappedElement = stateUI;
                            snappedStateModel = stateModel;
                            snappedDistance = distance;
                        }
                    }
                }
            }

            return SnapPointToState(globalPoint, snappedElement, snappedStateModel);
        }

        (Vector2 SnappedPosition, GraphElement SnappedElement, AnchorSide SnappedSide, float Offset) SnapPointToState(Vector2 globalPoint, GraphElement targetState, StateModel targetStateModel)
        {
            var isHoveringTransition = PickTransitionFromState(targetStateModel, globalPoint, false, out var transition, out var isOutgoing);

            if (isHoveringTransition)
            {
                return (transition.LocalToWorld(isOutgoing ? transition.GetFrom() : transition.GetTo()),
                    targetState,
                    isOutgoing ? transition.TransitionModel.FromNodeAnchorSide : transition.TransitionModel.ToNodeAnchorSide,
                    isOutgoing ? transition.TransitionModel.FromNodeAnchorOffset : transition.TransitionModel.ToNodeAnchorOffset);
            }

            if (targetState?.Border is StateBorder stateBorder)
            {
                var borderPoint = stateBorder.WorldToLocal(globalPoint);
                var (snappedPoint, anchorSide, offset) = stateBorder.SnapPointToBorder(borderPoint, false);
                return (stateBorder.LocalToWorld(snappedPoint), targetState, anchorSide, offset);
            }

            return (globalPoint, null, AnchorSide.None, 0f);
        }

        bool PickTransitionFromState(StateModel stateModel, Vector2 mousePosition, bool onlySelected, out AbstractTransition transition, out bool isOutgoing)
        {
            transition = null;
            isOutgoing = false;

            if (stateModel == null)
                return false;

            foreach (var wireModel in stateModel.GetConnectedWires())
            {
                if (wireModel == m_ManipulatedTransition?.WireModel)
                    continue;

                if (wireModel == m_TransitionCandidate?.WireModel)
                    continue;

                if (wireModel is TransitionSupportModel { IsSelfTransition: true })
                    continue;

                if (onlySelected && !GraphView.GraphViewModel.SelectionState.IsSelected(wireModel))
                    continue;

                var transitionUI = wireModel.GetView<AbstractTransition>(GraphView);
                if (transitionUI == null)
                    continue;

                if (transitionUI.ContainsPoint(transitionUI.WorldToLocal(mousePosition)))
                {
                    transition = transitionUI;
                    isOutgoing = wireModel.FromPort == stateModel.GetOutPort();
                    return true;
                }
            }

            return false;
        }
    }
}
