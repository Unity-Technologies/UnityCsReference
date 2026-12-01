// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.UIElements.StyleSheets;

namespace Unity.UIToolkit.Editor;

internal static class FieldAffordanceController
{
    public static void UpdateFieldAffordanceData<TInline, TComputedValue>(in FieldAffordanceData fieldAffordanceData, VisualElement element, StyleDiff.ContextType contextType, StylePropertyData<TInline, TComputedValue> value, StyleSheet owningSheet = null, int rowIndex = -1, bool definesRowCount = false)
    {
        fieldAffordanceData.Reset();
        fieldAffordanceData.type = FieldAffordanceDataType.USSProperty;

        // Animation takes precedence over binding/variable/inline/selector when active.
        if (TryProbeAnimationDriven(element, value.id, out var animationSubState))
        {
            fieldAffordanceData.sourceTypeInfo = animationSubState;
            fieldAffordanceData.targetElement = element;
            return;
        }

        if (value.binding != null)
        {
            if (element.TryGetLastBindingToUIResult(value.binding.property, out var bindingResult))
            {
                fieldAffordanceData.sourceTypeInfo = bindingResult.status switch
                {
                    BindingStatus.Success => FieldAffordanceSourceInfoType.ResolvedBinding,
                    BindingStatus.Pending => FieldAffordanceSourceInfoType.UnhandledBinding,
                    _ => FieldAffordanceSourceInfoType.UnresolvedBinding
                };
                fieldAffordanceData.targetElement = element;
                fieldAffordanceData.binding = value.binding;
            }
            else
            {
                fieldAffordanceData.sourceTypeInfo = FieldAffordanceSourceInfoType.UnresolvedBinding;
            }
        }
        else if (value.uxmlValue.requireVariableResolve && TryGetVariableName(value, owningSheet, rowIndex, definesRowCount, out var variableName))
        {
            fieldAffordanceData.sourceTypeInfo = FieldAffordanceSourceInfoType.USSVariable;

            if (contextType == StyleDiff.ContextType.VisualElement && element.visualTreeAssetSource == null)
                return;

            // If a variable needs resolution when selecting a visual element, the style comes from the inline sheet.
            // We use the inline sheet to resolve the variable reference, but keep the variable sheet as the selector stylesheet.
            if (owningSheet != null && variableName != null)
            {
                var varInfo = StyleVariableUtility.FindVariable(element, variableName,
                    EditorExtensionAuthoring.IsEnabledFor(element));
                if (varInfo.IsValid())
                {
                    fieldAffordanceData.inlineValue = variableName;
                    fieldAffordanceData.variableSheet = varInfo.Sheet;
                }
            }
        }
        else if (value.uxmlValue.isInlined && contextType == StyleDiff.ContextType.VisualElement)
        {
            fieldAffordanceData.sourceTypeInfo = FieldAffordanceSourceInfoType.Inline;
        }
        else if (value.uxmlValue.isInlined && contextType == StyleDiff.ContextType.StyleSheet)
        {
            fieldAffordanceData.sourceTypeInfo = FieldAffordanceSourceInfoType.LocalUSSSelector;
        }
        else if (value.selector.complexSelector is { rule: not null })
        {
            fieldAffordanceData.sourceTypeInfo = FieldAffordanceSourceInfoType.MatchingUSSSelector;
            fieldAffordanceData.selector = value.selector;
        }
        else
        {
            fieldAffordanceData.sourceTypeInfo = FieldAffordanceSourceInfoType.Default;
        }
    }

    static bool TryGetVariableName<TInline, TComputedValue>(StylePropertyData<TInline, TComputedValue> value, StyleSheet owningSheet, int rowIndex, bool definesRowCount, out string variableName)
    {
        variableName = null;
        if (rowIndex < 0)
        {
            if (owningSheet != null)
                value.uxmlValue.inlineProperty.TryGetVariableReference(owningSheet, out variableName);
            return true;
        }

        if (owningSheet == null || value.uxmlValue.inlineProperty == null || value.uxmlValue.inlineProperty.id != value.id)
            return false;

        var manipulator = value.uxmlValue.inlineProperty.GetManipulator(owningSheet);
        var count = manipulator.GetValueCount();
        if (count == 0 || definesRowCount && rowIndex >= count)
            return false;

        return manipulator.TryGetVariableReference(rowIndex % count, out variableName);
    }

    // True when the property is currently driven
    internal static bool TryProbeAnimationDriven(VisualElement element, StylePropertyId stylePropertyId, out FieldAffordanceSourceInfoType subState)
    {
        subState = default;
        if (element == null || stylePropertyId == StylePropertyId.Unknown)
            return false;
        if (!AnimationRecordingStyleBridge.TryGetBindingPropertyName(stylePropertyId, out var propName))
            return false;

        // Per-element UIAnimationClip:
        if (PerElementAnimationContext.TryResolveForElementForProbe(element, out var uiClip, out var perElementBinder, out var perElementPath)
            && uiClip != null)
        {
            if (TryClassify(uiClip, perElementPath, propName, stylePropertyId, perElementBinder, out subState))
                return true;
        }

        // Panel-wide animation:
        var panelRoot = element.GetFirstAncestorOfType<IPanelComponentRootElement>();
        var panelComponent = panelRoot?.panelComponent;
        var panelGo = panelComponent?.gameObject;
        if (panelGo == null)
            return false;
        var panelRenderer = panelGo.GetComponent<UnityEngine.UIElements.PanelRenderer>();
        if (panelRenderer == null)
            return false;
        var recordability = VisualElementRecordability.ProbeElement(element);
        if (!recordability.CanRecord)
            return false;
        var panelPath = recordability.Path ?? string.Empty;

        var panelBinder = panelRenderer.GetAnimationBinder();
        if (panelBinder != null)
            panelBinder.UpdateElementNamesIfNeeded();
        return TryClassify(panelRenderer, panelPath, propName, stylePropertyId, panelBinder, out subState);
    }

    static bool TryClassify(UnityEngine.Object target, string elementPath, string propName, StylePropertyId stylePropertyId, UIAnimationBinder binder, out FieldAffordanceSourceInfoType subState)
    {
        subState = default;

        // Driven props register one entry per suffixed channel, so probe every channel key rather than
        // the bare base name (which would only match Opacity/Rotate). One pass, stopping once both known.
        bool animated = false, candidate = false;
        foreach (var key in AnimationRecordingStyleBridge.EnumerateChannelKeys(stylePropertyId, elementPath, propName))
        {
            if (!animated) animated = AnimationMode.IsPropertyAnimated(target, key);
            if (!candidate) candidate = AnimationMode.IsPropertyCandidate(target, key);
            if (animated && candidate)
                break;
        }

        bool runtimeBound = binder != null && elementPath != null && binder.IsBound(elementPath, (int)stylePropertyId);

        if (!animated && !candidate && !runtimeBound)
            return false;

        // (Recording > Candidate > Animated).
        // unkeyed edit during record only registers on the candidate driver,
        // so IsPropertyAnimated is false until the edit becomes a key.
        if (AnimationMode.InAnimationRecording())
            subState = FieldAffordanceSourceInfoType.AnimationRecording;
        else if (candidate)
            subState = FieldAffordanceSourceInfoType.AnimationCandidate;
        else
            subState = FieldAffordanceSourceInfoType.AnimationAnimated;
        return true;
    }
    public static void UpdateFieldAffordanceData(in FieldAffordanceData fieldAffordanceData, VisualElement element, Binding binding, bool isInline)
    {
        fieldAffordanceData.type = FieldAffordanceDataType.UXMLAttribute;

        if (binding != null)
        {
            if (element.TryGetLastBindingToUIResult(binding.property, out var bindingResult))
            {
                fieldAffordanceData.sourceTypeInfo = bindingResult.status switch
                {
                    BindingStatus.Success => FieldAffordanceSourceInfoType.ResolvedBinding,
                    BindingStatus.Pending => FieldAffordanceSourceInfoType.UnhandledBinding,
                    _ => FieldAffordanceSourceInfoType.UnresolvedBinding
                };
                fieldAffordanceData.targetElement = element;
                fieldAffordanceData.binding = binding;
            }
            else
            {
                fieldAffordanceData.sourceTypeInfo = FieldAffordanceSourceInfoType.UnresolvedBinding;
            }
        }
        else if (isInline)
        {
            fieldAffordanceData.sourceTypeInfo = FieldAffordanceSourceInfoType.Inline;
        }
        else
        {
            fieldAffordanceData.sourceTypeInfo = FieldAffordanceSourceInfoType.Default;
        }
    }
}
