// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections;

namespace Unity.GraphToolkit.Editor
{
    /// <summary>
    /// Base class for constants.
    /// </summary>
    [Serializable]
    [UnityRestricted]
    internal abstract class Constant
    {
        GraphElementModel m_OwnerModel;

        /// <summary>
        /// The <see cref="GraphElementModel"/> that owns this constant.
        /// </summary>
        public virtual GraphElementModel OwnerModel
        {
            get => m_OwnerModel;
            set => m_OwnerModel = value;
        }

        /// <summary>
        /// The method to be called after a constant value has been set.
        /// </summary>
        public Action<object> SetterMethod { get; set; }

        /// <summary>
        /// The current value.
        /// </summary>
        public abstract object ObjectValue { get; set; }

        /// <summary>
        /// The default value.
        /// </summary>
        public abstract object DefaultValue { get; }

        /// <summary>
        /// The type of the value.
        /// </summary>
        public abstract Type Type { get; }

        /// <summary>
        /// Initializes the constant after creation.
        /// </summary>
        /// <param name="constantTypeHandle">The type of value held by this constant.</param>
        public virtual void Initialize(TypeHandle constantTypeHandle)
        {
            if (Type.IsListOrArray())
            {
                if (Type.IsArray)
                    ObjectValue = Array.CreateInstance(Type.GetElementType(), 0);
                else
                    ObjectValue = Activator.CreateInstance(Type);
            }
            else
            {
                // We ignore constantTypeHandle. Our type is solely determined by T.
                ObjectValue = DefaultValue;
            }
        }

        /// <summary>
        /// Clones the constant.
        /// </summary>
        /// <returns>The cloned constant.</returns>
        public abstract Constant Clone();

        /// <summary>
        /// Gets the <see cref="TypeHandle"/> of the value.
        /// </summary>
        /// <returns>The <see cref="TypeHandle"/> of the value.</returns>
        public virtual TypeHandle GetTypeHandle()
        {
            return Type.GenerateTypeHandle();
        }

        /// <summary>
        /// Tells whether this constant can accept values to type <paramref name="t"/>.
        /// </summary>
        /// <param name="t">The type of value.</param>
        /// <returns>True if this constant can accept values to type <paramref name="t"/>, false otherwise.</returns>
        public virtual bool IsAssignableFrom(Type t)
        {
            return Type.IsAssignableFrom(t);
        }

        /// <summary>
        /// Try to get the value stored in this constant as a <typeparamref name="T"/>.
        /// </summary>
        /// <param name="value"> The value that will be filled with the constant value if possible, or default otherwise.</param>
        /// <typeparam name="T"> The type of value wanted.</typeparam>
        /// <returns>True if the constant contained a compatible value. False otherwise.</returns>
        public bool TryGetValue<T>(out T value)
        {
            var defaultValue = ObjectValue;
            if (defaultValue is EnumValueReference evr)
            {
                defaultValue = evr.ValueAsEnum();
            }
            var constantType = Type;

            if (defaultValue == null && constantType.IsClass && typeof(T).IsAssignableFrom(constantType)) //for classes null is a valid value, provided the type matches
            {
                value = default;
                return true;
            }
            if (defaultValue is T t)
            {
                value = t;
                return true;
            }

            value = default;
            return false;
        }

        /// <summary>
        /// Sets the value of this constant to a <typeparamref name="T"/>.
        /// </summary>
        /// <param name="value"> The value that is set.</param>
        /// <typeparam name="T"> The type of value given.</typeparam>
        /// <returns>True if the constant was compatible and the value was set. False otherwise.</returns>
        public bool TrySetValue<T>(T value)
        {
            var defaultValue = ObjectValue;
            var constantType = Type;

            if (typeof(T) != constantType)
            {
                // Symmetric with TryGetValue<T>, which unwraps EnumValueReference into the underlying enum.
                // EnumConstant.FromObject wraps the enum back into an EnumValueReference, but only if we
                // let the assignment through instead of failing the strict type check.
                if (constantType == typeof(EnumValueReference) && value is Enum
                    && GetTypeHandle().Resolve() == value.GetType())
                {
                    ObjectValue = value;
                    return true;
                }
                return false;
            }

            // Disallow non-serializable types as the data would then be lost.
            if (!typeof(T).IsSerializable && !typeof(UnityEngine.Object).IsAssignableFrom(typeof(T)))
                return false;

            // Allow null value for classes. Nullable isn't supported.
            if (value == null && !constantType.IsClass)
                return false;

            ObjectValue = value;

            // If this constant belongs to a collection node, its subports
            // must be redefined to reflect the new collection size.
            if (constantType.IsListOrArray() && OwnerModel is ConstantNodeModel constantNode)
            {
                constantNode.DefineNode();
                constantNode.GraphModel?.CurrentGraphChangeDescription.AddChangedModel(constantNode, ChangeHint.Data);
            }

            return true;
        }

        /// <summary>
        /// Try to set the value of this constant at the given index.
        /// Use <see cref="ResizeCollection(int)"/> to change the size of the collection beforehand.
        /// </summary>
        /// <param name="index">Index in the collection</param>
        /// <param name="value">The value that is set.</param>
        /// <returns>True if the value was successfully set at a valid index. False otherwise.</returns>
        public bool TrySetValueAt(int index, object value)
        {
            var count = Type.IsListOrArray() ? ((IList)ObjectValue).Count : 1;
            if (index < 0 || index >= count)
                return false;

            if (Type.IsArray)
            {
                Array array = (Array)ObjectValue;
                array.SetValue(value, index);
            }
            else if (ObjectValue is IList list)
                list[index] = value;

            return true;
        }

        /// <summary>
        /// Resize the collection to the new size.
        /// </summary>
        /// <param name="newSize">New size of the collection.</param>
        public void ResizeCollection(int newSize)
        {
            if (Type.IsListOrArray())
            {
                var elementType = Type.IsArray ? Type.GetElementType() : Type.GetGenericArguments()[0];
                var defaultValue = elementType.IsValueType ? Activator.CreateInstance(elementType) : null;

                if (Type.IsArray)
                {
                    Array oldArray = (Array)ObjectValue;
                    Array newArray = Array.CreateInstance(elementType, newSize);
                    int lengthToCopy = Math.Min(oldArray.Length, newSize);
                    Array.Copy(oldArray, newArray, lengthToCopy);

                    for (int i = lengthToCopy; i < newSize; i++)
                        newArray.SetValue(defaultValue, i);

                    ObjectValue = newArray;
                }
                else if (ObjectValue is IList list)
                {
                    if (list.Count < newSize)
                    {
                        while (list.Count < newSize)
                            list.Add(defaultValue);
                    }
                    else if (list.Count > newSize)
                    {
                        while (list.Count > newSize)
                            list.RemoveAt(list.Count - 1);
                    }
                }
                
            }
        }

        /// <summary>
        /// Copies a value if it is an array, a list or a dictionary, so that the copy can be modified without affecting the original.
        /// </summary>
        /// <param name="value">The value to copy.</param>
        /// <returns>A copy of the collection, or <paramref name="value"/> itself if it is not a collection.</returns>
        internal static object CopyIfCollection(object value)
        {
            switch (value)
            {
                case Array array:
                    return array.Clone();
                case IDictionary dictionary:
                    return CopyDictionary(dictionary);
                case IList list:
                    return CopyList(list);
                default:
                    return value;
            }
        }

        static IDictionary CopyDictionary(IDictionary dictionary)
        {
            // Keep the source comparer (e.g. StringComparer.OrdinalIgnoreCase) so key lookups behave the same.
            var dictionaryType = dictionary.GetType();
            var comparerProperty = dictionaryType.GetProperty("Comparer");
            var comparerConstructor = comparerProperty != null ? dictionaryType.GetConstructor(new[] { comparerProperty.PropertyType }) : null;
            var copy = comparerConstructor != null
                ? (IDictionary)comparerConstructor.Invoke(new[] { comparerProperty.GetValue(dictionary) })
                : (IDictionary)Activator.CreateInstance(dictionaryType);
            foreach (DictionaryEntry entry in dictionary)
            {
                copy.Add(entry.Key, entry.Value);
            }
            return copy;
        }

        static IList CopyList(IList list)
        {
            var copy = (IList)Activator.CreateInstance(list.GetType());
            foreach (var item in list)
            {
                copy.Add(item);
            }
            return copy;
        }
    }
}
