// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

namespace UnityEngine.UIElements
{
    // The placeholder shown in place of an element or template that failed to load.
    internal static class UxmlErrorElement
    {
        static readonly UniqueStyleString k_LabelUssClassName = new("unity-label");

        public static TextElement Create(string text)
        {
            var element = new TextElement { text = text };
            element.AddToClassList(k_LabelUssClassName);
            return element;
        }
    }
}
