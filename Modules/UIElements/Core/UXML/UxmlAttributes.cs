// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using UnityEngine.Bindings;

namespace UnityEngine.UIElements
{
    /// <summary>
    /// Controls the visibility of the <seealso cref="UxmlElementAttribute">UxmlElement</seealso> in the UI Builder Library projects tab.
    /// </summary>
    public enum LibraryVisibility
    {
        /// <summary>
        /// The element's visibility is not specified and is determined by the UI Builder.
        /// Unity hides elements with namespaces that start with "Unity", "UnityEngine", and "UnityEditor".
        /// </summary>
        Default,

        /// <summary>
        /// The element is visible in the UI Builder Library.
        /// </summary>
        Visible,

        /// <summary>
        /// The element is not visible in the UI Builder Library.
        /// </summary>
        Hidden
    }

    /// <summary>
    /// Sets the default <see cref="LibraryVisibility"/> for all <see cref="UxmlElementAttribute">UxmlElement</see>-marked
    /// types in an assembly whose own visibility is <see cref="LibraryVisibility.Default"/>.
    /// </summary>
    /// <example>
    /// <code>
    /// // In AssemblyInfo.cs:
    /// [assembly: UILibraryVisibility(LibraryVisibility.Hidden)]
    ///
    /// // Opt a specific control back in:
    /// [UxmlElement(visibility = LibraryVisibility.Visible)]
    /// public partial class MyControl : VisualElement { }
    /// </code>
    /// </example>
    [AttributeUsage(AttributeTargets.Assembly)]
    [VisibleToOtherModules]
    internal class UILibraryVisibilityAttribute : Attribute
    {
        /// <summary>
        /// The default visibility for all controls in the assembly.
        /// </summary>
        public LibraryVisibility Visibility { get; }

        /// <param name="visibility">The default visibility to apply to controls in this assembly.</param>
        public UILibraryVisibilityAttribute(LibraryVisibility visibility)
        {
            Visibility = visibility;
        }
    }

    /// <summary>
    /// Declares a custom control.
    /// </summary>
    /// <remarks>
    /// To create a custom control, you must add the UxmlElement attribute to the custom control class definition.
    /// You must declare the custom control class as a partial class and inherit it from <see cref="VisualElement"/>
    /// or one of its derived classes.
    /// When an element is marked with the UxmlElement attribute, a corresponding <see cref="UxmlSerializedData"/>
    /// class is generated in the partial class.
    /// This data class contains a <see cref="SerializeField"/> for each field or property that was marked with the
    /// <see cref="UxmlAttributeAttribute"/> attribute.
    /// This serialized data allows for the element to be serialized from UXML and supports editing in the Attributes field of the
    /// Inspector window in  the UI Builder.
    /// The UxmlSerializedData includes a generated <see cref="UxmlSerializedData.CreateInstance"/> method that uses the default constructor. You can use the <see cref="UxmlCreateInstanceMethodAttribute"/> to replace the default behaviour and provide your own creation method.
    /// By default, the custom control appears in the Library tab in UI Builder.
    /// The @@visibility@@ field can be used to control the visibility of the custom control in the Library tab.
    ///
    /// For an example of migrating a custom control from `UxmlFactory` and `UxmlTraits` to the `UxmlElement` and `UxmlAttributes` system,
    /// refer to [[wiki:UpgradeGuideUnity6#enhanced-custom-controls-creation-with-uxml|Enhanced custom controls creation with UXML]].
    /// </remarks>
    /// <example>
    /// The following example creates a custom control with multiple attributes:
    /// <code source="../../../../Modules/UIElements/Tests/UIElementsExamples/Assets/Examples/UxmlElement_ExampleElement.cs"/>
    /// </example>
    /// <example>
    /// The following UXML document uses the custom control:
    /// <code source="../../../../Modules/UIElements/Tests/UIElementsExamples/Assets/Examples/UxmlElement_ExampleElement.uxml"/>
    /// </example>
    /// <example>
    /// When you create a custom control, the default name used in UXML and UI Builder is the element type name (C# class name).
    /// However, you can customize the name to make it easier to refer to the element.
    ///\\
    ///\\
    ///__Note__: You are still required to reference the classes' namespace in UXML.
    /// To create a custom name for an element, provide a value to the @@name@@ property.
    ///\\
    /// For example, if you create the following custom button:
    /// <code source="../../../../Modules/UIElements/Tests/UIElementsExamples/Assets/Examples/UxmlElement_CustomButtonElement.cs"/>
    /// </example>
    /// <example>
    /// You can then reference the custom button in UXML with the custom name or its type:
    /// <code source="../../../../Modules/UIElements/Tests/UIElementsExamples/Assets/Examples/UxmlElement_CustomButtonElement.uxml"/>
    /// </example>
    /// <example>
    /// Certain namespaces in Unity, specifically those starting with Unity, UnityEngine, and UnityEditor, are reserved.
    /// As a result, the elements within these namespaces are hidden from the UI Builder library by default.
    /// However, you can override this behavior by explicitly configuring the visibility of these elements:
    /// <code source="../../../../Modules/UIElements/Tests/UIElementsExamples/Assets/Examples/UxmlElement_LibraryVisibility.cs"/>
    /// </example>
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public class UxmlElementAttribute : Attribute
    {
        /// <summary>
        /// Provides a custom name for an element.
        /// </summary>
        public readonly string name;

        /// <summary>
        /// Controls the visibility of the element in the UI Builder Library.
        /// </summary>
        public LibraryVisibility visibility = LibraryVisibility.Default;

        /// <summary>
        /// Custom path to organize the element in UI Toolkit authoring tools (UI Builder Library, context menus, and UI Library).
        /// Sub-paths can be created by using a forward slash (/).
        /// If no value is provided, the element namespace will be used in the UI Builder Library and UI Library window.
        /// </summary>
        public string libraryPath;

        /// <summary>
        /// List of allowed children types for an element.
        /// </summary>
        internal readonly Type[] supportedChildTypes;

        /// <summary>
        /// Exposes a type of VisualElement to UXML and UI Builder
        /// </summary>
        public UxmlElementAttribute() : this(null)
        { }

        /// <summary>
        /// Declares a custom control with a custom element name.
        /// </summary>
        /// <param name="uxmlName">Provides a custom name for the element.</param>
        public UxmlElementAttribute(string uxmlName) : this(uxmlName, null)
        { }

        /// <summary>
        /// Declares a custom control with a custom element name and a list of supported child types.
        /// </summary>
        /// <param name="uxmlName">The name to use for the element in UXML, such as `my-custom-element`.</param>
        /// <param name="supportedTypes">An array of supported child element types. This can be passed as individual <c>Type</c> arguments.</param>
        public UxmlElementAttribute(string uxmlName, params Type[] supportedTypes)
        {
            name = uxmlName;
            supportedChildTypes = supportedTypes;
        }
    }

    // Limits the number of children authoring tools let an element have
    [AttributeUsage(AttributeTargets.Class)]
    [VisibleToOtherModules]
    internal sealed class UxmlMaxChildCountAttribute : Attribute
    {
        public int maxChildCount { get; }

        public UxmlMaxChildCountAttribute(int maxChildCount)
        {
            this.maxChildCount = maxChildCount;
        }
    }

    /// <summary>
    /// Marks the generated <see cref="UxmlSerializedData"/> class as a partial class, allowing you to extend it such as when using <see cref="IUxmlSerializedDataCustomAttributeHandler"/>.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class)]
    [VisibleToOtherModules("UnityEngine.UIElementsControlsModule")]
    internal sealed class UxmlPartialSerializedDataAttribute : Attribute
    {
    }

    /// <summary>
    /// Declares a method to create instances in place of the default constructor.
    /// </summary>
    /// <remarks>
    /// Use this to provide custom instance creation logic, such as object pooling, dependency
    /// injection, or default values for a component. Three callers use the method: UXML
    /// instantiation (element and component defaults), <c>GetOrAddComponent</c> when it creates a
    /// missing component, and a <see cref="RequiresComponentOfTypeAttribute"/> auto-add.
    /// The method must meet the following requirements:
    ///
    ///- Be a static method defined on the element type.
    ///- Have public or internal accessibility.
    ///- Accept no parameters.
    ///- Not be generic.
    ///- Return an instance of the element type (or null to fall back to the default constructor).
    ///
    /// If this attribute is not found on the element, the source generator uses the default constructor (`new T()`).
    /// If the method returns null, the source generator uses the default constructor as a fallback.
    /// </remarks>
    /// <example>
    /// The following example uses a custom creation method for object pooling:
    /// <code source="../../../../Modules/UIElements/Tests/UIElementsExamples/Assets/Examples/UxmlElement_CreateInstanceMethod.cs"/>
    /// </example>
    [AttributeUsage(AttributeTargets.Method)]
    public class UxmlCreateInstanceMethodAttribute : Attribute
    {
    }

    ///<summary>
    /// Indicates that the generated field should have internal access.
    /// </summary>
    [AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
    [VisibleToOtherModules("UnityEngine.UIElementsControlsModule")]
    internal sealed class UxmlInternalFieldAttribute : Attribute
    {
    }

    /// <summary>
    /// Declares that a field or property is associated with a UXML attribute.
    /// Convenience overload, shorthand for `Query&lt;T&gt;.Build().First().`
    /// </summary>
    /// <remarks>
    /// You can use the UxmlAttribute attribute to declare that a property or field is associated with a UXML attribute.
    /// When an element is marked with the UxmlElement attribute, a corresponding <see cref="UxmlSerializedData"/> class is
    /// generated in the partial class.
    /// This data class contains a <see cref="SerializeField"/> for each field or property that's marked with the UxmlAttribute attribute.
    /// When a field or property is associated with a UXML attribute, all of its attributes are transferred over to the serialized version.
    /// This allows for the support of custom property drawers and decorator attributes, such as <see cref="HeaderAttribute"/>, <see cref="TextAreaAttribute"/>,
    /// <see cref="RangeAttribute"/>, <see cref="TooltipAttribute"/>, and so on.
    /// </remarks>
    /// <example>
    /// The following example creates a custom control with custom attributes:
    /// <code source="../../../../Modules/UIElements/Tests/UIElementsExamples/Assets/Examples/UxmlAttribute_MyElement.cs"/>
    /// </example>
    /// <example>
    /// Unity objects can also be UxmlAttributes and will contain a reference to the asset file when serialized as UXML.
    /// The following example creates a custom control with custom attributes.
    /// The types of attributes are UXML template and texture:
    /// <code source="../../../../Modules/UIElements/Tests/UIElementsExamples/Assets/Examples/UxmlAttribute_CustomElement.cs"/>
    /// </example>
    /// <example>
    /// By default, when resolving the attribute name, the field or property name splits into lowercase words connected by hyphens.
    /// The original uppercase characters in the name are used to denote where the name should be split. For example, if the property name
    /// is @@myIntValue@@, the corresponding attribute name would be @@my-int-value@@.
    /// You can customize the attribute name through the UxmlAttribute name argument.
    /// The following example creates a custom control with customized attribute names:
    /// <code source="../../../../Modules/UIElements/Tests/UIElementsExamples/Assets/Examples/UxmlAttribute_CustomAttributeNameExample.cs"/>
    /// </example>
    /// <example>
    /// Example UXML:
    /// <code source="../../../../Modules/UIElements/Tests/UIElementsExamples/Assets/Examples/UxmlAttribute_CustomAttributeNameExample.uxml"/>
    /// </example>
    /// <example>
    /// If you've changed the name of an attribute and want to ensure that UXML files with the previous attribute name can still
    /// be loaded by UI Builder, use the @@obsoleteNames@@ argument.
    /// This argument matches attributes in the UXML to be applied to the attribute during serialization.
    /// UI Builder uses the new name when loading the UXML file.
    /// The following example creates a custom control with custom attributes that uses obsolete attribute names:
    /// <code source="../../../../Modules/UIElements/Tests/UIElementsExamples/Assets/Examples/UxmlAttribute_CharacterDetails.cs"/>
    /// </example>
    /// <example>
    /// The following example UXML uses the obsolete names:
    /// <code source="../../../../Modules/UIElements/Tests/UIElementsExamples/Assets/Examples/UxmlAttribute_CharacterDetails.uxml"/>
    /// </example>
    /// <example>
    /// When you create each SerializeField, all attributes are copied across.
    /// This allows you to use decorators and custom property drawers on fields in the UI Builder.
    /// The following example uses a custom control with decorators on its attribute fields:
    /// <code source="../../../../Modules/UIElements/Tests/UIElementsExamples/Assets/Examples/UxmlAttribute_ExampleText.cs"/>
    /// </example>
    /// <example>
    /// The UI Builder displays the attributes with the decorators:
    ///
    ///
    ///{img UIB-decorators.png}
    ///
    /// The following example creates a custom control with a custom property drawer:
    /// <code source="../../../../Modules/UIElements/Tests/UIElementsExamples/Assets/Examples/UxmlAttribute_MyDrawerExample.cs"/>
    /// </example>
    /// <example>
    /// <code source="../../../../Modules/UIElements/Tests/UIElementsExamples/Assets/Examples/UxmlAttribute_MyDrawerAttributePropertyDrawer.cs"/>
    /// </example>
    /// <example>
    ///{img UIB-propertydrawer.gif}
    ///
    /// You can use struct or class instances as attributes and even lists of struct or class instances in UXML.
    /// However, they must be convertible to and from a string and you must declare a [[UIElements.UxmlAttributeConverter_1]] to support this conversion.
    /// For an example of a field that supports more complex data, refer to [[UIElements.UxmlObjectReferenceAttribute]].
    /// The following example shows how a class instance can support a property and list:
    /// <code source="../../../../Modules/UIElements/Tests/UIElementsExamples/Assets/Examples/UxmlAttribute_MyClassWithData.cs"/>
    /// </example>
    /// <example>
    /// <code source="../../../../Modules/UIElements/Tests/UIElementsExamples/Assets/Examples/UxmlAttribute_MyClassWithDataConverter.cs"/>
    /// </example>
    /// <example>
    /// <code source="../../../../Modules/UIElements/Tests/UIElementsExamples/Assets/Examples/UxmlAttribute_MyClassWithDataConverter.uxml"/>
    /// </example>
    /// <example>
    /// Strings can contain commas, encoded as @@%2C@@ in the UXML.
    /// When you authoring UXML directly, use the encoded form @@%2C@@ to ensure commas are not mistaken for list separators.
    /// The following C# code defines a custom control, MyStringListElement, with a @@my-string@@ attribute which represents a List of strings.
    /// <code source="../../../../Modules/UIElements/Tests/UIElementsExamples/Assets/Examples/UxmlAttribute_StringList.cs"/>
    /// </example>
    /// <example>
    /// The following UXML example uses @@%2C@@ to separate words in the string list:
    /// <code source="../../../../Modules/UIElements/Tests/UIElementsExamples/Assets/Examples/UxmlAttribute_StringList.uxml"/>
    /// </example>
    /// <example>
    /// When an attribute shares the same UXML name as an attribute from a child class,
    /// it takes precedence and overrides that field, appearing in the inspector instead.
    /// With this feature, you can substitute a field with a different type or a custom property.
    /// The following example demonstrates how to replace the IntegerField value with a SliderField.
    /// <code source="../../../../Modules/UIElements/Tests/UIElementsExamples/Assets/Examples/UxmlAttribute_OverrideExample.cs"/>
    /// </example>
    /// <example>
    /// <code source="../../../../Modules/UIElements/Tests/UIElementsExamples/Assets/Examples/UxmlAttribute_OverrideExampleEditor.cs"/>
    /// </example>
    [AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
    public class UxmlAttributeAttribute : Attribute
    {
        /// <summary>
        /// Provides a custom UXML name to the attribute.
        /// </summary>
        public string name;

        /// <summary>
        /// Provides support for obsolete UXML attribute names.
        /// </summary>
        public string[] obsoleteNames;

        /// <summary>
        /// Declares that a field or property is associated with a UXML attribute.
        /// </summary>
        public UxmlAttributeAttribute() : this(null, null)
        { }

        /// <summary>
        /// Declares that a field or property is associated with a UXML attribute.
        /// </summary>
        /// <param name="name">The name of the UXML attribute.</param>
        public UxmlAttributeAttribute(string name) : this(name, null)
        { }

        /// <summary>
        /// Declares that a field or property is associated with a UXML attribute.
        /// </summary>
        /// <param name="name">The name of the UXML attribute.</param>
        /// <param name="obsoleteNames">The Obsolete UXML attribute names.</param>
        public UxmlAttributeAttribute(string name, params string[] obsoleteNames)
        {
            this.name = name;
            this.obsoleteNames = obsoleteNames;
        }
    }

    /// <summary>
    /// Used to indicate the data binding path for an attribute, used by UI Builder.
    /// </summary>
    [VisibleToOtherModules("UnityEngine.UIElementsControlsModule")]
    internal class UxmlAttributeBindingPathAttribute : Attribute
    {
        public string path { get; private set; }

        public UxmlAttributeBindingPathAttribute(string bindingPath)
        {
            path = bindingPath;
        }
    }

    /// <summary>
    /// Provides information about the expected type when applied to a Type field or property that has the <see cref="UxmlAttributeAttribute"/> attribute.
    /// </summary>
    /// <remarks>
    /// When defining a Type field or property with the <see cref="UxmlAttributeAttribute"/> in Unity, you can use the UxmlTypeReference
    /// attribute to specify the base type that the value should inherit from.
    /// This allows you to provide additional information about the expected type of the value and helps Unity ensure that the
    /// correct type is assigned to the attribute.
    /// </remarks>
    /// <example>
    /// The following example creates a custom control and restricts the attribute type to only accept values that are derived from [[VisualElement]]:
    /// <code source="../../../../Modules/UIElements/Tests/UIElementsExamples/Assets/Examples/UxmlTypeReferenceAttribute_TypeRestrictionExample.cs"/>
    /// </example>
    [AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
    public class UxmlTypeReferenceAttribute : PropertyAttribute
    {
        /// <summary>
        /// The base type that the value inherits from.
        /// </summary>
        public Type baseType;

        /// <summary>
        /// Provides information about the expected type when applied to a Type field or property that has the <see cref="UxmlAttributeAttribute"/> attribute.
        /// </summary>
        public UxmlTypeReferenceAttribute() : this(null)
        { }

        /// <summary>
        /// Provides information about the expected type when applied to a Type field or property that has the <see cref="UxmlAttributeAttribute"/> attribute.
        /// </summary>
        /// <param name="baseType">The base type that the value inherits from.</param>
        public UxmlTypeReferenceAttribute(Type baseType)
        {
            this.baseType = baseType;
        }
    }

    /// <summary>
    /// Used for fields that are serialized but do not come from UXML data, such as <see cref="UxmlSerializedData.uxmlAssetId"/>.
    /// </summary>
    [AttributeUsage(AttributeTargets.Field, Inherited = false)]
    public class UxmlIgnoreAttribute : Attribute
    {
    }

    /// <summary>
    /// Declares that a class can be instantiated from UXML and contain UXML attributes.
    /// The UxmlSerializedData includes a generated <see cref="UxmlSerializedData.CreateInstance"/> method that uses the default constructor. You can use the <see cref="UxmlCreateInstanceMethodAttribute"/> to replace the default behaviour and provide your own creation method.
    /// </summary>
    /// <remarks>
    /// A UXML object is a class that can be instantiated from UXML and contain UXML attributes.
    ///  By utilizing the <see cref="UxmlObjectReferenceAttribute"/> attribute, you can use a UXML object to associate complex data with a field, surpassing the capabilities of a single <see cref="UxmlAttributeAttribute"/>.
    /// </remarks>
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public class UxmlObjectAttribute : Attribute
    {
    }

    /// <summary>
    /// Declares that a field or property is associated with nested UXML objects.
    /// </summary>
    /// <remarks>
    /// You can utilize the UxmlObjectReferenceAttribute to indicate that a property or field is
    /// linked to one or multiple UXML objects.
    /// By adding the <see cref="UxmlObjectAttribute"/> attribute to a class, you can declare a UXML object.
    /// You can use these UXML objects to associate complex data with a field,
    /// surpassing the capabilities of a single <see cref="UxmlAttributeAttribute"/>.
    /// The field type must be a UXML object or an interface. When using an interface, only UXML Object types are valid for UXML serialization.
    /// </remarks>
    /// <example>
    /// The following example shows a common use case for the UxmlObjectReferenceAttribute. It uses the attribute to associate a list of UXML objects with a field or property:
    /// <code source="../../../../Modules/UIElements/Tests/UIElementsExamples/Assets/Examples/UxmlObject_MyColoredListField.cs"/>
    /// </example>
    /// <example>
    /// Example UXML:
    /// <code source="../../../../Modules/UIElements/Tests/UIElementsExamples/Assets/Examples/UxmlObject_MyColoredListField.uxml"/>
    /// </example>
    /// <example>
    /// You can employ a base type and incorporate derived types as UXML objects.
    /// The following example customizes a button to exhibit different behaviors when clicked,
    /// such as displaying a label or playing a sound effect.
    /// <code source="../../../../Modules/UIElements/Tests/UIElementsExamples/Assets/Examples/UxmlObject_InheritanceExample.cs"/>
    /// </example>
    /// <example>
    /// Example UXML:
    /// <code source="../../../../Modules/UIElements/Tests/UIElementsExamples/Assets/Examples/UxmlObject_InheritanceExample.uxml"/>
    /// </example>
    /// <example>
    /// You can also use an interface with UXML objects that implement it.
    /// <code source="../../../../Modules/UIElements/Tests/UIElementsExamples/Assets/Examples/UxmlObject_InterfaceExample.cs"/>
    /// </example>
    /// <example>
    /// The following example creates multiple UxmlObjects types with custom property drawers.
    /// It uses UxmlObjects to describe schools, teachers, and students:
    /// <code source="../../../../Modules/UIElements/Tests/UIElementsExamples/Assets/Examples/UxmlObject_SchoolDistrict.cs"/>
    /// </example>
    /// <example>
    /// You can use a custom property drawer to display the UXML objects in the Inspector.
    /// The property drawer must be for the UxmlObject's UxmlSerializedData type.
    /// For example, to create a property drawer for the UxmlObject Student, the drawer must be for the type Studen.UxmlSerializedData.
    /// <code source="../../../../Modules/UIElements/Tests/UIElementsExamples/Assets/Examples/UxmlObject_SchoolDistrictPropertyDrawers.cs"/>
    /// </example>
    /// <example>
    /// Example UXML:
    /// <code source="../../../../Modules/UIElements/Tests/UIElementsExamples/Assets/Examples/UxmlObject_SchoolDistrict.uxml"/>
    /// </example>
    [AttributeUsage(AttributeTargets.Field | AttributeTargets.Property, Inherited = false)]
    public class UxmlObjectReferenceAttribute : Attribute
    {
        /// <summary>
        /// The name of the nested UXML element that the UXML Objects are serialized to. __Note__: A null or empty value will result in the objects being serialized into the root.
        /// </summary>
        public string name;

        /// <summary>
        /// In UI Builder, when adding a UXML Object to a field that has multiple derived types,
        /// a dropdown list appears with a selection of available types that can be added to the field. By default,
        /// this list comprises all types that inherit from the UXML object type. You can use a parameter
        /// to specify a list of accepted types to be displayed, rather than showing all available types
        /// </summary>
        public Type[] types;

        /// <summary>
        /// Declares that a field or property is associated with nested UXML objects.
        /// </summary>
        public UxmlObjectReferenceAttribute() : this(null, null)
        {
        }

        /// <summary>
        /// Declares that a field or property is associated with nested UXML objects.
        /// </summary>
        /// <param name="uxmlName">The name of the nested UXML element that the UXML Objects are serialized to. __Note__: This field can not be null or empty.</param>
        public UxmlObjectReferenceAttribute(string uxmlName) : this(uxmlName, null)
        {
            if (uxmlName == "null")
                throw new ArgumentException("UxmlObjectReferenceAttribute name cannot be \"null\".");
        }

        /// <summary>
        /// Declares that a field or property is associated with nested UXML objects.
        /// </summary>
        /// <param name="uxmlName">The name of the nested UXML element that the UXML Objects are serialized to. __Note__: A null or empty value will result in the objects being serialized into the root.</param>
        /// <param name="acceptedTypes">In UI Builder, when adding a UXML Object to a field that has multiple derived types,
        /// a dropdown list appears with a selection of available types that can be added to the field. By default,
        /// this list comprises all types that inherit from the UXML object type. You can use a parameter
        /// to specify a list of accepted types to be displayed, rather than showing all available types.</param>
        public UxmlObjectReferenceAttribute(string uxmlName, params Type[] acceptedTypes)
        {
            name = uxmlName;
            types = acceptedTypes;
        }
    }

    /// <summary>
    /// Declares a struct as a UI Toolkit component: a reusable piece of data and behavior that you
    /// can attach to any <see cref="VisualElement"/>.
    /// </summary>
    /// <remarks>
    /// Components extend elements through composition instead of inheritance. Rather than writing a
    /// custom element subclass, declare a <c>partial struct</c> with this attribute and attach an
    /// instance to any element with <see cref="VisualElement.AddComponent{T}"/>. The same component
    /// type works on any element, whatever its type.
    ///
    /// This attribute targets structs. The struct must be declared <c>partial</c>: Unity's source
    /// generator completes it, implementing <see cref="IVisualElementComponent"/> and generating
    /// the registration code for you.
    ///
    /// An element holds at most one component of each type. Read or modify an attached component
    /// with <see cref="VisualElement.GetComponent{T}"/>; remove it with
    /// <see cref="VisualElement.RemoveComponent{T}"/>.
    ///
    /// Unity generates a <c>SetXxx(ref T self, VisualElement owner, ...)</c> setter for each field of a
    /// component that declares an <see cref="OnComponentChangedAttribute">[OnComponentChanged]</see> handler.
    /// <c>Xxx</c> is the field name with its first letter capitalized. For example, a field named
    /// <c>count</c> gets a <c>SetCount</c> setter.
    ///
    /// You can write component data in the following ways:
    ///
    /// - The generated <c>SetXxx</c> setter for the field. The setter writes the field, publishes the new
    ///   value to data bindings, and schedules the
    ///   <see cref="OnComponentChangedAttribute">[OnComponentChanged]</see> handler to run once in the next
    ///   update. If the new value equals the current one, the setter does nothing. Use the setter when it's
    ///   available.
    /// - A direct write through a <c>ref T</c> reference, such as the one
    ///   <see cref="VisualElement.GetComponent{T}"/> returns. A direct write changes the data in place, but
    ///   doesn't publish to data bindings or schedule the handler.
    /// - A data binding that targets a component field, for example <c>${component:Tooltip}.text</c>. The
    ///   binding writes the field and schedules the
    ///   <see cref="OnComponentChangedAttribute">[OnComponentChanged]</see> handler for you.
    ///
    /// After a direct write, call the methods for the effects you need:
    ///
    /// - <see cref="VisualElement.MarkComponentDirty{T}"/> schedules the
    ///   <see cref="OnComponentChangedAttribute">[OnComponentChanged]</see> handler to run once in the next
    ///   update. It doesn't publish to data bindings.
    /// - <see cref="VisualElement.NotifyComponentChanged"/> publishes the change to data bindings. It
    ///   doesn't run the handler.
    ///
    /// To get the same result as the generated setter, call both methods.
    ///
    /// Every hook a component declares receives the component data as a <c>ref T self</c> parameter:
    /// <see cref="OnComponentAddedAttribute">[OnComponentAdded]</see>,
    /// <see cref="OnComponentChangedAttribute">[OnComponentChanged]</see>,
    /// <see cref="OnComponentRemovedAttribute">[OnComponentRemoved]</see>,
    /// <see cref="GenerateVisualContentAttribute">[GenerateVisualContent]</see>,
    /// <see cref="RegisterCallbackAttribute">[RegisterCallback]</see>, and
    /// <see cref="ReleaseComponentResourcesAttribute">[ReleaseComponentResources]</see>. The generated
    /// <c>SetXxx(ref T self, ...)</c> setters take the same parameter, and the following rules apply to them too.
    ///
    /// The <c>self</c> parameter refers to the live component data on the element, so when a hook writes to
    /// <c>self</c>, it changes the component directly. The <c>self</c> parameter is temporary. It stays valid
    /// only until a component is added to or removed from the element.
    ///
    /// A hook that receives the owner element can add and remove components on it. As soon as it does,
    /// directly or through code it calls, the <c>self</c> parameter is no longer valid, and the hook must
    /// not read or write it again. If the hook still needs the component data, get it again with
    /// <see cref="VisualElement.GetComponent{T}"/>. Don't store <c>self</c> in a field. To keep access
    /// to a component, store the element and call <see cref="VisualElement.GetComponent{T}"/> when you
    /// need the data.
    ///
    /// An <see cref="OnComponentChangedAttribute">[OnComponentChanged]</see> handler can add or remove
    /// components while Unity runs the handlers for the element. Unity takes a snapshot of the element's
    /// components before it runs the handlers. If a handler removes a component, Unity skips that
    /// component's handler. If a handler adds a component, the new component's handler runs in the next
    /// update.
    ///
    /// Add <see cref="HideInInspector"/> to the struct to keep the component out of every editor
    /// surface: the VisualElement inspector, the UI Builder inspector, and the UI Toolkit Debugger.
    /// This is independent of <see cref="exposeToUxml"/>, which decides only UXML authoring.
    /// </remarks>
    /// <example nocheck="true">
    /// The following example attaches a click counter to a button without subclassing it.
    /// <code lang="cs"><![CDATA[
    /// using UnityEngine;
    /// using UnityEngine.UIElements;
    ///
    /// [VisualElementComponent]
    /// public partial struct ClickCounter
    /// {
    ///     public int count;
    /// }
    ///
    /// public static class ClickCounterExample
    /// {
    ///     public static void Attach(Button button)
    ///     {
    ///         // Attach the component with its starting value.
    ///         button.AddComponent(new ClickCounter { count = 0 });
    ///
    ///         button.RegisterCallback<ClickEvent>(evt =>
    ///         {
    ///             // GetComponent returns a reference: the increment is stored on the element.
    ///             ref var counter = ref button.GetComponent<ClickCounter>();
    ///             counter.count++;
    ///             Debug.Log($"Clicked {counter.count} times.");
    ///         });
    ///     }
    /// }
    /// ]]></code>
    /// </example>
    [AttributeUsage(AttributeTargets.Struct, Inherited = false)]
    public class VisualElementComponentAttribute : Attribute
    {
        /// <summary>
        /// The name that identifies this component in UXML. If not set, the struct's name is used.
        /// </summary>
        public string name;

        /// <summary>
        /// The number of storage slots Unity reserves up front for this component type. Set it to
        /// roughly how many elements you expect to carry this component at the same time.
        /// </summary>
        /// <remarks>
        /// You can leave this at its default value for most components; the storage grows on demand.
        /// Reserving a larger capacity avoids resizes when you know a component is used by many
        /// elements at once, for example one per row in a large list, at the cost of reserved memory
        /// if the estimate is too high. This setting only applies to components whose fields are all
        /// unmanaged value types; components with managed fields, such as strings or object
        /// references, are stored individually and ignore it.
        /// </remarks>
        public int initialCapacity;

        /// <summary>
        /// Whether the component can be authored in UXML. The fields marked
        /// <see cref="UxmlAttributeAttribute"/> define the component's authorable surface either way;
        /// this flag only decides whether UXML sees it. Pass <see langword="false"/> for a component
        /// that is attached from code only.
        /// </summary>
        public bool exposeToUxml { get; }

        /// <summary>
        /// Initializes a new instance of the <see cref="VisualElementComponentAttribute"/> class.
        /// </summary>
        /// <param name="exposeToUxml">Whether the component can be authored in UXML. Defaults to <see langword="true"/>.</param>
        public VisualElementComponentAttribute(bool exposeToUxml = true)
        {
            this.exposeToUxml = exposeToUxml;
        }
    }

    /// <summary>
    /// Declares a static method of a component struct as an event handler for the element the
    /// component is attached to.
    /// </summary>
    /// <remarks>
    /// Apply this attribute to a static method of a struct that has the
    /// <see cref="VisualElementComponentAttribute"/>. When the component is added to an element, the method
    /// is registered as a callback for <see cref="eventType"/> on that element; when the component
    /// is removed, the callback is unregistered.
    ///
    /// Apply the attribute several times to handle several event types with the same method.
    /// Unity's source generator validates the method signature and generates the registration code.
    ///
    /// The <c>ref T self</c> parameter is valid only until the element's components change. For the rules
    /// that apply to it, refer to <see cref="VisualElementComponentAttribute"/>.
    /// </remarks>
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = true, Inherited = false)]
    public class RegisterCallbackAttribute : Attribute
    {
        /// <summary>
        /// The type of event to handle, for example <c>typeof(PointerDownEvent)</c>.
        /// </summary>
        public Type eventType { get; }

        /// <summary>
        /// Options that control how the callback is registered, such as
        /// <see cref="CallbackOptions.TrickleDown"/>.
        /// </summary>
        public CallbackOptions callbackOptions { get; }

        /// <summary>
        /// Initializes a new instance of the <see cref="RegisterCallbackAttribute"/> class.
        /// </summary>
        /// <param name="eventType">Type of event to handle, for example <c>typeof(PointerDownEvent)</c>.</param>
        /// <param name="callbackOptions">Options that control how the callback is registered.</param>
        public RegisterCallbackAttribute(Type eventType, CallbackOptions callbackOptions = default)
        {
            this.eventType = eventType;
            this.callbackOptions = callbackOptions;
        }
    }

    /// <summary>
    /// Declares a static method of a <see cref="VisualElementComponentAttribute"/> struct as a painter that
    /// contributes to the owner element's <see cref="VisualElement.generateVisualContent"/>.
    /// </summary>
    /// <remarks>
    /// The method must be <c>static void M(ref T self, <see cref="MeshGenerationContext"/> mgc)</c>. The
    /// source generator hooks it into the owner's <c>generateVisualContent</c> when the component is added
    /// and unhooks it when the component is removed, and requests an initial repaint. Geometry changes
    /// re-run the painter through the engine, and <see cref="StylePropertyAttribute">[StyleProperty]</see>
    /// changes repaint via the generated style handler, so no extra callbacks are needed.
    ///
    /// The <c>ref T self</c> parameter is valid only until the element's components change. For the rules
    /// that apply to it, refer to <see cref="VisualElementComponentAttribute"/>.
    /// </remarks>
    [AttributeUsage(AttributeTargets.Method, Inherited = false)]
    public class GenerateVisualContentAttribute : Attribute
    {
    }

    /// <summary>
    /// Declares a static method of a <see cref="VisualElementComponentAttribute"/> struct as the handler that
    /// runs when one of the component's fields changes on an element.
    /// </summary>
    /// <remarks>
    /// The method must be <c>static void M(ref T self, <see cref="VisualElement"/> owner)</c>, and a
    /// component may declare at most one. The source
    /// generator emits notifying <c>SetXxx(ref T, VisualElement, value)</c> setters for the component's
    /// fields; each one flags the owner so this handler runs once in the next update, no matter how many
    /// fields changed. Use it to invalidate the owner — for example <c>owner.MarkDirtyRepaint()</c>, a
    /// layout request, or recomputing a cached value. The handler never runs from inside the setter, so a
    /// burst of writes in one frame coalesces into a single call.
    ///
    /// The first call happens after the component's data is in place, so use this handler to configure the
    /// owner element from the component's field values. Every add path marks the component as changed once its
    /// data is ready: <see cref="VisualElement.AddComponent{T}"/> marks it immediately, and for a component
    /// from UXML or a template, Unity marks it after it applies the authored values. As a result, one handler
    /// covers components added from code, from UXML, from a template instance, and as a
    /// <see cref="RequiresComponentOfTypeAttribute">[RequiresComponentOfType]</see> dependency.
    ///
    /// Unity doesn't call the handler from <c>CloneTree</c>. Unity runs pending handlers once per frame, when
    /// the panel processes component changes. If you clone a tree after the panel processes changes for the
    /// current frame, the handler runs in the next frame.
    ///
    /// The handler can't tell whether it runs for the first configuration or for a later field change, so
    /// make sure it gives the same result each time it runs with the same data.
    ///
    /// If you remove the component and add a new one of the same type before the next update, Unity drops
    /// the pending call for the removed instance. The new instance gets its own call, which Unity schedules
    /// when you add it.
    ///
    /// The <c>ref T self</c> parameter is valid only until the element's components change. For the rules
    /// that apply to it, refer to <see cref="VisualElementComponentAttribute"/>.
    /// </remarks>
    [AttributeUsage(AttributeTargets.Method, Inherited = false)]
    public class OnComponentChangedAttribute : Attribute
    {
    }

    /// <summary>
    /// Declares a static method of a <see cref="VisualElementComponentAttribute"/> struct that runs once,
    /// right after the component is added to an element.
    /// </summary>
    /// <remarks>
    /// The method must be <c>static void M(ref T self, <see cref="VisualElement"/> owner)</c>, and a
    /// component may declare at most one. It runs on every add path: <c>AddComponent</c>,
    /// <c>GetOrAddComponent</c>, a component authored in UXML, and a
    /// <see cref="RequiresComponentOfTypeAttribute">[RequiresComponentOfType]</see> auto-add. It runs
    /// after the component is stored and its <c>[RegisterCallback]</c> handlers are registered, so the
    /// method sees a fully wired component and may configure the owner element (for example set
    /// <c>owner.focusable</c>). On the UXML path it runs when the component is created, before the
    /// authored attribute values are applied, so authored values always win over values this method
    /// writes to the component. When the component is auto-added for a
    /// <see cref="RequiresComponentOfTypeAttribute">[RequiresComponentOfType]</see> requirement, the method
    /// must not add the component that requires it, because that component is already being added: in the
    /// Editor, the <c>AddComponent</c> or <c>GetOrAddComponent</c> call that started the add throws
    /// <see cref="InvalidOperationException"/>.
    ///
    /// When this method runs, the component exists on the element, but its data might not be final. On the
    /// UXML and template paths, Unity applies the authored values after this method runs. To configure the
    /// owner element from the component's field values, use
    /// <see cref="OnComponentChangedAttribute">[OnComponentChanged]</see> instead, which runs after the data
    /// is in place.
    ///
    /// The <c>ref T self</c> parameter is valid only until the element's components change. For the rules
    /// that apply to it, refer to <see cref="VisualElementComponentAttribute"/>.
    /// </remarks>
    [AttributeUsage(AttributeTargets.Method, Inherited = false)]
    public class OnComponentAddedAttribute : Attribute
    {
    }

    // static void M(ref T self, VisualElement owner); runs from the style pass after the [StyleProperty] field sync.
    [AttributeUsage(AttributeTargets.Method, Inherited = false)]
    internal class OnComponentStyleResolvedAttribute : Attribute
    {
    }

    /// <summary>
    /// Declares a static method of a <see cref="VisualElementComponentAttribute"/> struct that runs when
    /// <see cref="VisualElement.RemoveComponent{T}"/> removes the component from an element.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The method must be <c>static void M(ref T self, <see cref="VisualElement"/> owner)</c>, and a
    /// component may declare at most one. It runs before the component storage is freed and before
    /// its <c>[RegisterCallback]</c> handlers are unregistered, so the method can still read its own
    /// live data and clean up any owner state the component configured.
    /// </para>
    /// <para>
    /// It runs only on an explicit <see cref="VisualElement.RemoveComponent{T}"/> or
    /// <see cref="VisualElement.TryRemoveComponent{T}"/> call, immediately and inline, while the element
    /// is still alive. Does not run when the element is released, when its panel is torn down, or when it
    /// is garbage-collected. It is therefore not guaranteed to run for a given component instance.
    /// </para>
    /// <para>
    /// Because the method receives the owning element, it may read its own state, touch that element, and
    /// add or remove components. The component is still attached while the method runs, so removing it
    /// again, directly or from another component's <c>[OnComponentRemoved]</c> method, calls the method
    /// again. A method that always removes its own component recurses without end, and so do two
    /// components that remove each other from these methods.
    /// </para>
    /// <para>
    /// To free something the component allocated, use
    /// <see cref="ReleaseComponentResourcesAttribute">[ReleaseComponentResources]</see> instead. That hook
    /// is guaranteed to run exactly once per component instance, on every release path: explicit removal,
    /// <see cref="VisualElement.ReleaseResources"/>, panel teardown, a recursive clear with
    /// <see cref="VisualElementClearOptions.RecursiveReleaseResources"/>, and garbage collection. Its call
    /// is deferred to the next <c>Collect()</c> on the main thread, where the element may already have been
    /// collected, so it receives only its own data and no element, and may do nothing beyond freeing what
    /// the component allocated.
    /// </para>
    /// <para>
    /// Rule of thumb: if you allocated it, free it in
    /// <see cref="ReleaseComponentResourcesAttribute">[ReleaseComponentResources]</see>. If you want to
    /// react to a user removing your component, use <c>[OnComponentRemoved]</c>. Never rely on
    /// <c>[OnComponentRemoved]</c> to release anything.
    /// </para>
    /// <para>
    /// The <c>ref T self</c> parameter is valid only until the element's components change. For the rules
    /// that apply to it, refer to <see cref="VisualElementComponentAttribute"/>.
    /// </para>
    /// </remarks>
    [AttributeUsage(AttributeTargets.Method, Inherited = false)]
    public class OnComponentRemovedAttribute : Attribute
    {
    }

    /// <summary>
    /// Declares a static method of a <see cref="VisualElementComponentAttribute"/> struct that frees the
    /// resources the component allocated. It runs exactly once per component instance, on every path
    /// that releases the component, on the main thread.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The method must be <c>static void M(ref T self)</c>, and a component can declare at most one.
    /// Free what this component allocated, and nothing else. Unlike the other hooks, this method can't add
    /// or remove components, because it receives no element. Unity calls it at a deferred point, which can be
    /// in the middle of an unrelated <c>AddComponent</c> call or during a code reload.
    /// </para>
    /// <para>
    /// It runs on every path that releases the component: explicit removal with
    /// <see cref="VisualElement.RemoveComponent{T}"/> or <see cref="VisualElement.TryRemoveComponent{T}"/>,
    /// <see cref="VisualElement.ReleaseResources"/>, panel teardown, a recursive clear with
    /// <see cref="VisualElementClearOptions.RecursiveReleaseResources"/>, and garbage collection. Whichever
    /// path releases the component, the method is guaranteed to run, exactly once per component instance.
    /// The call is deferred to the next <c>Collect()</c> and always happens on the main thread.
    /// </para>
    /// <para>
    /// The method receives no <see cref="VisualElement"/>. The element is unavailable by design, not by
    /// omission: the call is deferred to a main-thread drain that can run after the owning element has
    /// already been garbage-collected, and the element unlinks its component storage before that drain,
    /// so no element can be resolved at that point.
    /// </para>
    /// <para>
    /// A component that holds a native container or an <see cref="IDisposable"/> field, directly or
    /// through a nested struct, must declare this method: releasing the component clears its storage
    /// with a raw memory copy, which drops the allocation without freeing it. The <c>UITKSG050</c>
    /// diagnostic reports the omission as an error.
    /// </para>
    /// <para>
    /// <see cref="OnComponentRemovedAttribute">[OnComponentRemoved]</see> is not an alternative. It runs
    /// only on an explicit <see cref="VisualElement.RemoveComponent{T}"/> or
    /// <see cref="VisualElement.TryRemoveComponent{T}"/> call, immediately and inline while the element is
    /// still alive, and it receives that element, so it may read its own state, touch the element, and add
    /// or remove components. It is skipped on element teardown and on garbage collection, so it is not
    /// guaranteed to run.
    /// </para>
    /// <para>
    /// A component that declares this method has a single owner and is created in place. Create it with the
    /// <see cref="UxmlCreateInstanceMethodAttribute">[UxmlCreateInstanceMethod]</see> factory, by passing a fresh
    /// value to <see cref="VisualElement.AddComponent{T}"/>, or by calling
    /// <see cref="VisualElement.GetOrAddComponent{T}"/> and setting its fields through the reference it
    /// returns. To replace it, remove it and add a new one:
    /// that frees the old resources first. Writing a whole new value over the stored component, or adding a
    /// copy of a component that is already in use, loses or double-frees the resources, and the
    /// <c>UITKSG054</c> diagnostic reports both as errors. In the wider ownership vocabulary — owned,
    /// borrowed, shared, transferred — Unity enforces only <em>owned</em>, because that is the case it can
    /// see in your source; the rest is naming and documentation guidance.
    /// </para>
    /// <para>
    /// Rule of thumb: if you allocated it, free it in <c>[ReleaseComponentResources]</c>. If you want to
    /// react to a user removing your component, use
    /// <see cref="OnComponentRemovedAttribute">[OnComponentRemoved]</see>. Never rely on
    /// <c>[OnComponentRemoved]</c> to release anything.
    /// </para>
    /// <para>
    /// The <c>ref T self</c> parameter is valid only for the duration of the call. Don't store it.
    /// </para>
    /// </remarks>
    [AttributeUsage(AttributeTargets.Method, Inherited = false)]
    public class ReleaseComponentResourcesAttribute : Attribute
    {
    }

    /// <summary>
    /// Binds a field or property of a component struct to a custom USS property.
    /// </summary>
    /// <remarks>
    /// Apply this attribute to a field or property of a struct that has the
    /// <see cref="VisualElementComponentAttribute"/>. The member receives the value of the custom USS
    /// property resolved on the element the component is attached to, so a style sheet can drive
    /// component data.
    /// </remarks>
    [AttributeUsage(AttributeTargets.Field | AttributeTargets.Property, Inherited = false)]
    public class StylePropertyAttribute : Attribute
    {
        /// <summary>
        /// The custom USS property name, for example <c>"--my-color"</c>.
        /// </summary>
        public string name;

        /// <summary>
        /// Initializes a new instance of the <see cref="StylePropertyAttribute"/> class.
        /// </summary>
        /// <param name="name">Custom USS property name, for example <c>"--my-color"</c>.</param>
        public StylePropertyAttribute(string name)
        {
            this.name = name;
        }
    }

    /// <summary>
    /// Engine-internal marker: a <see cref="VisualElementComponentAttribute"/> whose blittable layout is
    /// mirrored into a generated C++ header so native subsystems can read the component data.
    /// Not part of the user-facing API.
    /// </summary>
    [AttributeUsage(AttributeTargets.Struct, Inherited = false)]
    internal class NativeComponentAttribute : Attribute
    {
    }
}
