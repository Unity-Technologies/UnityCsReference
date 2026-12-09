// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Unity.Properties;
using UnityEngine.Bindings;

namespace UnityEngine.UIElements
{
    /// <summary>
    /// The filter parameter declaration for a <see cref="FilterFunctionDefinition"/>.
    /// </summary>
    [Serializable, StructLayout(LayoutKind.Sequential)]
    public struct FilterParameterDeclaration
    {
        [SerializeField, DontCreateProperty]
        private string m_Name;

        /// <summary>
        /// The parameter name, used for display in the UI Builder.
        /// </summary>
        [CreateProperty]
        public string name
        {
            get => m_Name;
            set => m_Name = value;
        }

        [SerializeField, DontCreateProperty]
        private FilterParameter m_InterpolationDefaultValue;

        /// <summary>
        /// Default value when interpolating between two filters with missing declarations.
        /// </summary>
        /// <remarks>
        /// Example: Transition from source filter "blur(2px)" to destination "blur(2px) invert(80%)" would
        /// insert a default "invert(0%)" filter in the source declaration.
        /// </remarks>
        [CreateProperty]
        public FilterParameter interpolationDefaultValue {
            get => m_InterpolationDefaultValue;
            set => m_InterpolationDefaultValue = value;
        }

        [VisibleToOtherModules("UnityEditor.UIBuilderModule", "UnityEditor.UIToolkitAuthoringModule")]

        internal FilterParameter defaultValue;

        // Code-only (not serialized): default(struct) must mean "no clamp" so declarations without
        // an explicit range (e.g. deserialized custom definitions) stay unclamped.
        [VisibleToOtherModules("UnityEditor.UIBuilderModule", "UnityEditor.UIToolkitAuthoringModule")]
        internal bool hasFloatRange;

        [VisibleToOtherModules("UnityEditor.UIBuilderModule", "UnityEditor.UIToolkitAuthoringModule")]
        internal float minFloatValue;

        [VisibleToOtherModules("UnityEditor.UIBuilderModule", "UnityEditor.UIToolkitAuthoringModule")]
        internal float maxFloatValue;

        [VisibleToOtherModules("UnityEditor.UIBuilderModule", "UnityEditor.UIToolkitAuthoringModule")]
        internal float ClampFloat(float value)
        {
            if (!hasFloatRange)
                return value;

            // Mathf.Clamp compares, so NaN passes through both tests unchanged and would reach the
            // shader; 0 is the neutral value for every ranged parameter. Infinities clamp normally.
            if (float.IsNaN(value))
                value = 0.0f;

            return Mathf.Clamp(value, minFloatValue, maxFloatValue);
        }
    }

    /// <summary>
    /// Represents a filter function definition that holds the parameters and effects of a filter.
    /// </summary>
    [HelpURL("ui-systems/custom-filters")]
    [Serializable]
    public sealed class FilterFunctionDefinition : ScriptableObject
    {
        [SerializeField, DontCreateProperty]
        private string m_FilterName;

        /// <summary>The name of the filter function used for display.</summary>
        [CreateProperty]
        public string filterName {
            get => m_FilterName;
            set => m_FilterName = value;
        }

        [SerializeField, DontCreateProperty]
        private FilterParameterDeclaration[] m_Parameters = Array.Empty<FilterParameterDeclaration>();

        /// <summary>The description of the function parameters.</summary>
        /// <remarks>A maximum of 4 parameters is supported. Extra parameters will be ignored.</remarks>
        [CreateProperty]
        public FilterParameterDeclaration[] parameters {
            get => m_Parameters;
            set => m_Parameters = value;
        }

        [SerializeField, DontCreateProperty]
        private PostProcessingPass[] m_Passes = Array.Empty<PostProcessingPass>();

        /// <summary>The post-processing effects applied by the filter function.</summary>
        [CreateProperty]
        public PostProcessingPass[] passes {
            get => m_Passes;
            set => m_Passes = value;
        }
    }

    /// <summary>
    /// Represents a binding of a parameter index to a post-processing material property.
    /// </summary>
    [Serializable]
    public struct ParameterBinding
    {
        [SerializeField, DontCreateProperty]
        private int m_Index;

        /// <summary>The index of the parameter in the filter function.</summary>
        [CreateProperty]
        public int index {
            get => m_Index;
            set => m_Index = value;
        }

        [SerializeField, DontCreateProperty]
        private string m_Name;

        /// <summary>The name of the material property.</summary>
        [CreateProperty]
        public string name {
            get => m_Name;
            set => m_Name = value;
        }
    }

    /// <summary>
    /// Represents a post-processing effect that can be applied to a visual element.
    /// This is used as part of a <see cref="FilterFunctionDefinition"/>.
    /// </summary>
    [Serializable]
    public struct PostProcessingPass
    {
        [SerializeField, DontCreateProperty]
        private Material m_Material;

        /// <summary>The material to use for the effect.</summary>
        [CreateProperty]
        public Material material {
            get => m_Material;
            set => m_Material = value;
        }

        [SerializeField, DontCreateProperty]
        private int m_PassIndex;

        /// <summary>The pass index to use in the material.</summary>
        [CreateProperty]
        public int passIndex {
            get => m_PassIndex;
            set => m_PassIndex = value;
        }

        [SerializeField, DontCreateProperty]
        private ParameterBinding[] m_ParameterBindings;

        /// <summary>The parameter bindings for the effect.</summary>
        [CreateProperty]
        public ParameterBinding[] parameterBindings {
            get => m_ParameterBindings;
            set => m_ParameterBindings = value;
        }

        [SerializeField]
        private PostProcessingMargins m_ReadMargins;

        /// <summary>The extra margins, in points, required for the effect to read from the source texture.</summary>
        /// <remarks>If the <see cref="computeRequiredReadMarginsCallback"/> callback is defined, this value is ignored.</remarks>
        internal PostProcessingMargins readMargins {
            get => m_ReadMargins;
            set => m_ReadMargins = value;
        }

        [SerializeField, DontCreateProperty]
        private PostProcessingMargins m_WriteMargins;

        /// <summary>The extra margins, in points, required for the effect to write to destination texture.</summary>
        /// <remarks>If the <see cref="computeRequiredWriteMarginsCallback"/> callback is defined, this value is ignored.</remarks>
        [CreateProperty]
        public PostProcessingMargins writeMargins {
            get => m_WriteMargins;
            set => m_WriteMargins = value;
        }

        /// <summary>The optional callback to prepare the material property block for the effect.</summary>
        /// <param name="mpb">The property block to fill from the callback.</param>
        /// <param name="context">The context of the filter pass for which the function is being called.</param>
        public delegate void ApplyFilterPassSettingsDelegate(MaterialPropertyBlock mpb, FilterPassContext context);

        /// <summary>The optional callback to apply the pass settings to the material property block.</summary>
        /// <remarks>
        /// Before it runs, the block holds the properties of <see cref="parameterBindings"/> and of
        /// <see cref="writeParametersCallback"/>. The callback can override them. A pass with this callback draws one
        /// element at a time. Use it only for values that differ between elements and that
        /// <see cref="writeParametersCallback"/> can't write, such as a texture for each element. Assign a texture that
        /// is the same for every element to the material instead.
        /// </remarks>
        public ApplyFilterPassSettingsDelegate applySettingsCallback { get; set; }

        /// <summary>The optional callback to compute the required read and write margins for the effect.</summary>
        /// <param name="func">The filter function value.</param>
        /// <returns>The required margins for that effect for that <see cref="FilterFunction"/>.</returns>
        public delegate PostProcessingMargins ComputeRequiredMarginsDelegate(FilterFunction func);

        /// <summary>The optional callback to compute the required read margins for the effect.</summary>
        public ComputeRequiredMarginsDelegate computeRequiredReadMarginsCallback { get; set; }

        /// <summary>The optional callback to compute the required write margins for the effect.</summary>
        public ComputeRequiredMarginsDelegate computeRequiredWriteMarginsCallback { get; set; }

        // Backdrop captures inflate by this pass's read margins only when set: translation passes
        // (drop-shadow offsets) need real neighborhood content, while kernel passes must clamp at
        // the element edge like browsers clamp the backdrop, or surrounding colors bleed in.
        internal bool expandsBackdropCapture { get; set; }

        /// <summary>The optional callback that writes the per-element parameters of the pass.</summary>
        /// <param name="writer">The writer for the properties of the pass.</param>
        /// <param name="context">The context of the filter pass for which the function is being called.</param>
        public delegate void WriteParametersDelegate(FilterParameterWriter writer, FilterPassContext context);

        /// <summary>
        /// The optional callback that writes the per-element parameters of the pass.
        /// </summary>
        /// <remarks>
        /// UI Toolkit calls it once per frame and filtered element, before rendering. Before it runs, each property of
        /// <see cref="parameterBindings"/> receives its filter parameter. The writer is not valid after the call.
        ///
        /// When the material has GPU instancing enabled and the shader declares the properties with Unity's instancing
        /// macros, UI Toolkit draws the pass of many filtered elements together, each element with its own values.
        /// Otherwise, it draws one element at a time with the same values.
        /// </remarks>
        public WriteParametersDelegate writeParametersCallback { get; set; }

        [SerializeField]
        private string m_OutputTextureName;

        // Optional name for the texture this pass writes, a later pass in the same filter can set its requiredTextureInput to this
        internal string outputTextureName {
            get => m_OutputTextureName;
            set => m_OutputTextureName = value;
        }

        [SerializeField]
        private string m_RequiredInputTextureName;

        // Name of a texture this pass needs bound: the outputTextureName of an earlier pass, or the
        // reserved "Source" (FilterHelper.k_SourceInputName) for the texture that fed the filter's first pass.
        internal string requiredInputTextureName {
            get => m_RequiredInputTextureName;
            set => m_RequiredInputTextureName = value;
        }
    }

    /// <summary>The context of the filter.</summary>
    public struct FilterPassContext
    {
        /// <summary>The filter function for which the specified pass is being executed.</summary>
        public FilterFunction filterFunction { get; internal set; }

        /// <summary>The filter pass that is being executed.</summary>
        public PostProcessingPass postProcessingPass => filterFunction.GetDefinition().passes[filterPassIndex];

        /// <summary>The index of the pass.</summary>
        public int filterPassIndex { get; internal set; }

        /// <summary>Indicates if sampling the source texture yields a color in the gamma color space.</summary>
        public bool readsGamma { get; internal set; }

        /// <summary>Indicates if the shader must return a color in the gamma color space.</summary>
        public bool writesGamma { get; internal set; }

        /// <summary>The number of pixels per point in the texture being filtered. Multiply point-based parameter values by this factor to convert them to pixels.</summary>
        public float scaledPixelsPerPoint { get; internal set; }

        // Per-axis variant (geometric mean = scaledPixelsPerPoint): the backdrop path can carry a
        // non-uniform content scale, and axis-bound parameters (drop-shadow offsets, per-pass blur
        // sigmas) must not route through the scalar approximation.
        internal Vector2 perAxisScaledPixelsPerPoint { get; set; }
    }

    /// <summary>
    /// The post-processing margins required by a <see cref="FilterFunction"/>.
    /// </summary>
    [Serializable]
    public struct PostProcessingMargins
    {
        [SerializeField, DontCreateProperty]
        private float m_Left;

        /// <summary>The left margin value.</summary>
        [CreateProperty]
        public float left {
            get => m_Left;
            set => m_Left = value;
        }

        [SerializeField, DontCreateProperty]
        private float m_Top;

        /// <summary>The top margin value.</summary>
        [CreateProperty]
        public float top {
            get => m_Top;
            set => m_Top = value;
        }

        [SerializeField, DontCreateProperty]
        private float m_Right;

        /// <summary>The right margin value.</summary>
        [CreateProperty]
        public float right {
            get => m_Right;
            set => m_Right = value;
        }

        [SerializeField, DontCreateProperty]
        private float m_Bottom;

        /// <summary>The bottom margin value.</summary>
        [CreateProperty]
        public float bottom {
            get => m_Bottom;
            set => m_Bottom = value;
        }
    }
}
