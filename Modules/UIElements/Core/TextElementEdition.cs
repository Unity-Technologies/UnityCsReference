// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Text;
using Unity.Properties;
using UnityEngine.Bindings;
using UnityEngine.TextCore;
using UnityEngine.TextCore.Text;

namespace UnityEngine.UIElements
{
    /// <summary>
    /// Interface to access a TextElement edition capabilities
    /// This interface is not meant to be implemented explicitly
    /// as its declaration might change in the future.
    /// </summary>
    public interface ITextEdition
    {
        // A text element can`t really be multiline by itself, this needs to stay internal
        [VisibleToOtherModules("UnityEngine.UIElementsControlsModule")]
        internal bool multiline { get; set; }

        /// <summary>
        /// Returns true if the element is read only.
        /// </summary>
        bool isReadOnly { get; set; }

        /// <summary>
        /// Maximum number of characters for that element
        /// </summary>
        public int maxLength { get; set; }

        /// <summary>
        /// A short hint to help users understand what to enter in the field.
        /// </summary>
        public string placeholder { get; set; }

        /// <summary>
        /// If set to true, the value property isn't updated until either the user presses Enter or the element loses focus.
        /// </summary>
        public bool isDelayed { get; set; }

        /// <summary>
        /// Resets the text contained in the element.
        /// </summary>
        internal void ResetValueAndText();

        internal void SaveValueAndText();

        internal void RestoreValueAndText();

        [VisibleToOtherModules("UnityEngine.UIElementsControlsModule")]
        internal ITextInputField textInputField { get; set; }

        internal bool AcceptCharacter(char c);
        internal void UpdateScrollOffset(bool isBackspace);
        internal void UpdateValueFromText();
        internal void UpdateTextFromValue();
        internal void MoveFocusToCompositeRoot();

        [VisibleToOtherModules("UnityEngine.UIElementsControlsModule")]
        internal void UpdateText(string value);

        internal string CullString(string s);

        /// <summary>
        /// The character used for masking when in password mode.
        /// </summary>
        public char maskChar { get; set; }

        /// <summary>
        /// Returns true if the field is used to edit a password.
        /// </summary>
        public bool isPassword { get; set; }

        /// <summary>
        /// Hides the placeholder on focus.
        /// </summary>
        public bool hidePlaceholderOnFocus { get; set; }

        /// <summary>
        /// Determines if the soft keyboard auto correction is turned on or off.
        /// </summary>
        public bool autoCorrection
        {
            get
            {
                Debug.Log($"Type {GetType().Name} implementing interface {nameof(ITextEdition)} is missing the implementation for {nameof(autoCorrection)}. Calling {nameof(ITextEdition)}.{nameof(autoCorrection)} of this type will always return false.");
                return false;
            }
            set => Debug.Log($"Type {GetType().Name} implementing interface {nameof(ITextEdition)} is missing the implementation for {nameof(autoCorrection)}. Assigning a value to {nameof(ITextEdition)}.{nameof(autoCorrection)} will not update its value.");
        }

        /// <summary>
        /// Should hide soft / virtual keyboard.
        /// </summary>
        public bool hideSoftKeyboard
        {
            get
            {
                Debug.Log($"Type {GetType().Name} implementing interface {nameof(ITextEdition)} is missing the implementation for {nameof(hideSoftKeyboard)}. Calling {nameof(ITextEdition)}.{nameof(hideSoftKeyboard)} of this type will always return false.");
                return false;
            }
            set => Debug.Log($"Type {GetType().Name} implementing interface {nameof(ITextEdition)} is missing the implementation for {nameof(hideSoftKeyboard)}. Assigning a value to {nameof(ITextEdition)}.{nameof(hideSoftKeyboard)} will not update its value.");
        }

        /// <summary>
        /// Hides or shows the mobile input field.
        /// </summary>
        public bool hideMobileInput
        {
            get
            {
                Debug.Log($"Type {GetType().Name} implementing interface {nameof(ITextEdition)} is missing the implementation for {nameof(hideMobileInput)}. Calling {nameof(ITextEdition)}.{nameof(hideMobileInput)} of this type will always return false.");
                return false;
            }
            set => Debug.Log($"Type {GetType().Name} implementing interface {nameof(ITextEdition)} is missing the implementation for {nameof(hideMobileInput)}. Assigning a value to {nameof(ITextEdition)}.{nameof(hideMobileInput)} will not update its value.");
        }

        /// <summary>
        /// The TouchScreenKeyboard being used to edit the Input Field.
        /// </summary>
        public TouchScreenKeyboard touchScreenKeyboard
        {
            get
            {
                Debug.Log($"Type {GetType().Name} implementing interface {nameof(ITextEdition)} is missing the implementation for {nameof(touchScreenKeyboard)}. Calling {nameof(ITextEdition)}.{nameof(touchScreenKeyboard)} of this type will always return null.");
                return null;
            }
        }

        /// <summary>
        /// The type of mobile keyboard that will be used.
        /// </summary>
        public TouchScreenKeyboardType keyboardType
        {
            get
            {
                Debug.Log($"Type {GetType().Name} implementing interface {nameof(ITextEdition)} is missing the implementation for {nameof(keyboardType)}. Calling {nameof(ITextEdition)}.{nameof(keyboardType)} of this type will always return {nameof(TouchScreenKeyboardType.Default)}.");
                return TouchScreenKeyboardType.Default;
            }
            set => Debug.Log($"Type {GetType().Name} implementing interface {nameof(ITextEdition)} is missing the implementation for {nameof(keyboardType)}. Assigning a value to {nameof(ITextEdition)}.{nameof(keyboardType)} will not update its value.");
        }
    }

    [VisibleToOtherModules("UnityEngine.UIElementsControlsModule")]
    internal interface ITextInputField
    {
        bool AcceptCharacter(char c);
        void UpdateScrollOffset(bool isBackspace);
        void UpdateValueFromText();
        void UpdateTextFromValue();
        void MoveFocusToCompositeRoot();
        string GetDefaultValueType();
        void OnPlaceholderChanged();
        void OnIsReadOnlyChanged(bool isReadOnly);
    }

    // Text editing and selection management implementation
    public partial class TextElement : ITextEdition
    {
        internal static readonly BindingId autoCorrectionProperty = nameof(autoCorrection);
        internal static readonly BindingId hideSoftKeyboardProperty = nameof(hideSoftKeyboard);
        internal static readonly BindingId hideMobileInputProperty = nameof(hideMobileInput);
        internal static readonly BindingId keyboardTypeProperty = nameof(keyboardType);
        internal static readonly BindingId isReadOnlyProperty = nameof(isReadOnly);
        internal static readonly BindingId isPasswordProperty = nameof(isPassword);
        internal static readonly BindingId maxLengthProperty = nameof(maxLength);
        internal static readonly BindingId maskCharProperty = nameof(maskChar);

        /// <summary>
        /// Retrieves this TextElement's ITextEdition
        /// </summary>
        internal ITextEdition edition
        {
            [VisibleToOtherModules("UnityEngine.UIElementsControlsModule")]
            get => this;
        }

        TextEditingManipulator m_EditingManipulator;

        // Created on first use or when attached to a panel, since a detached element receives no input.
        internal TextEditingManipulator editingManipulator
        {
            [VisibleToOtherModules("UnityEngine.UIElementsControlsModule")]
            get
            {
                EnsureEditingManipulator();
                return m_EditingManipulator;
            }
        }

        void EnsureEditingManipulator()
        {
            if (m_IsReadOnly || m_EditingManipulator != null)
                return;
            m_EditingManipulator = new TextEditingManipulator(this);
            m_EditingManipulator.editingUtilities.multiline = m_Multiline;
        }

        ITextInputField m_TextInputField;

        internal bool isInputField => m_TextInputField != null;

        bool m_Multiline;

        bool ITextEdition.multiline
        {
            get => m_Multiline;
            set
            {
                if (value != m_Multiline)
                {
                    if (!edition.isReadOnly && m_EditingManipulator != null)
                        m_EditingManipulator.editingUtilities.multiline = value;
                    m_Multiline = value;
                }
            }
        }

        internal TouchScreenKeyboard m_TouchScreenKeyboard;
        internal bool m_SkipTouchScreenKeyboardSync;
        TouchScreenKeyboard ITextEdition.touchScreenKeyboard
        {
            get => m_TouchScreenKeyboard;
        }

        internal TouchScreenKeyboardType m_KeyboardType = TouchScreenKeyboardType.Default;

        TouchScreenKeyboardType ITextEdition.keyboardType
        {
            get => m_KeyboardType;
            set
            {
                if (m_KeyboardType == value)
                    return;
                m_KeyboardType = value;
                NotifyPropertyChanged(keyboardTypeProperty);
            }
        }

        [CreateProperty]
        private TouchScreenKeyboardType keyboardType
        {
            get => edition.keyboardType;
            set => edition.keyboardType = value;
        }

        bool m_HideSoftKeyboard;

        bool ITextEdition.hideSoftKeyboard
        {
            get => m_HideSoftKeyboard;
            set
            {
                if (m_HideSoftKeyboard == value)
                    return;
                m_HideSoftKeyboard = value;
                NotifyPropertyChanged(hideSoftKeyboardProperty);
            }
        }

        [CreateProperty]
        private bool hideSoftKeyboard
        {
            get => edition.hideSoftKeyboard;
            set => edition.hideSoftKeyboard = value;
        }

        bool m_HideMobileInput;

        bool ITextEdition.hideMobileInput
        {
            get
            {
                return TouchScreenKeyboard.inputFieldAppearance switch
                {
                    TouchScreenKeyboard.InputFieldAppearance.AlwaysHidden => true,
                    TouchScreenKeyboard.InputFieldAppearance.AlwaysVisible => false,
                    _ => m_HideMobileInput,
                };
            }
            set
            {
                if (TouchScreenKeyboard.inputFieldAppearance != TouchScreenKeyboard.InputFieldAppearance.Customizable)
                    return;

                if (m_HideMobileInput == value)
                    return;

                m_HideMobileInput = value;
                NotifyPropertyChanged(hideMobileInputProperty);
            }
        }

        [CreateProperty]
        private bool hideMobileInput
        {
            get => edition.hideMobileInput;
            set => edition.hideMobileInput = value;
        }

        bool m_IsReadOnly = true;

        bool ITextEdition.isReadOnly
        {
            get => (m_IsReadOnly || !enabledInHierarchy);
            set
            {
                if (value == m_IsReadOnly)
                    return;

                m_EditingManipulator?.Reset();
                m_EditingManipulator = null;
                m_SelectingManipulator?.UseElementAsTextSource();
                m_IsReadOnly = value;
                if (panel != null)
                    EnsureEditingManipulator();
                m_TextInputField?.OnIsReadOnlyChanged(value);
                NotifyPropertyChanged(isReadOnlyProperty);
            }
        }

        [CreateProperty]
        private bool isReadOnly
        {
            get => edition.isReadOnly;
            set => edition.isReadOnly = value;
        }

        void ProcessMenuCommand(string command)
        {
            Focus();
            using (ExecuteCommandEvent evt = ExecuteCommandEvent.GetPooled(command))
            {
                evt.elementTarget = this;
                SendEvent(evt);
            }
        }

        void Cut(DropdownMenuAction a)
        {
            ProcessMenuCommand(EventCommandNames.Cut);
        }

        void Copy(DropdownMenuAction a)
        {
            ProcessMenuCommand(EventCommandNames.Copy);
        }

        void Paste(DropdownMenuAction a)
        {
            ProcessMenuCommand(EventCommandNames.Paste);
        }

        /// <summary>
        /// Called to construct a menu to show different options.
        /// </summary>
        void BuildContextualMenu(ContextualMenuPopulateEvent evt)
        {
            if (evt?.target is TextElement)
            {
                if (!edition.isReadOnly)
                {
                    evt.menu.AppendAction("Cut", Cut, CutActionStatus);
                    evt.menu.AppendAction("Copy", Copy, CopyActionStatus);
                    evt.menu.AppendAction("Paste", Paste, PasteActionStatus);
                }
                else
                    evt.menu.AppendAction("Copy", Copy, CopyActionStatus);
            }
        }

        DropdownMenuAction.Status CutActionStatus(DropdownMenuAction a)
        {
            return enabledInHierarchy && selection.HasSelection() && !edition.isPassword
                ? DropdownMenuAction.Status.Normal
                : DropdownMenuAction.Status.Disabled;
        }

        DropdownMenuAction.Status CopyActionStatus(DropdownMenuAction a)
        {
            return (!enabledInHierarchy || selection.HasSelection()) && !edition.isPassword
                ? DropdownMenuAction.Status.Normal
                : DropdownMenuAction.Status.Disabled;
        }

        DropdownMenuAction.Status PasteActionStatus(DropdownMenuAction a)
        {
            var canPaste = editingManipulator.editingUtilities.CanPaste();
            return enabledInHierarchy
                ? canPaste ? DropdownMenuAction.Status.Normal : DropdownMenuAction.Status.Disabled
                : DropdownMenuAction.Status.Hidden;
        }

        void EditionHandleEvent(EventBase evt)
        {
            var useTouchScreenKeyboard = editingManipulator != null && TextEditingUtilities.TouchScreenKeyboardCanBeUsed();

            if (!useTouchScreenKeyboard || edition.hideMobileInput || edition.hideSoftKeyboard)
                selectingManipulator?.HandleEventBubbleUp(evt);
            if (!edition.isReadOnly)
                editingManipulator?.HandleEventBubbleUp(evt);

            if (elementPanel?.contextualMenuManager?.CheckIfEventMatches(evt) == true)
            {
                // UUM-102230: On PointerDown, Display menu after the target has been focused
                if (evt.eventTypeId == PointerDownEvent.TypeId() && !focusController.IsFocused(this))
                {
                    var evtTimestamp = evt.timestamp;
                    RegisterCallbackOnce<FocusEvent>(_ =>
                    {
                        // Don't react after event was disposed and we didn't get focus for any reason.
                        if (evt.timestamp != evtTimestamp)
                            return;

                        // Repaint the panel now because they won't get another chance when the menu is up
                        var menu = new DropdownMenu { repaintPanelBeforeDisplay = true };
                        elementPanel?.contextualMenuManager?.DisplayMenu(evt, this, menu);
                    });
                }
                else
                {
                    elementPanel.contextualMenuManager.DisplayMenu(evt, this);
                }
                evt.StopPropagation();
            }

            if (evt.eventTypeId == ContextualMenuPopulateEvent.TypeId())
            {
                ContextualMenuPopulateEvent e = evt as ContextualMenuPopulateEvent;
                int count = e.menu.MenuItems().Count;
                BuildContextualMenu(e);

                if (count > 0 && e.menu.MenuItems().Count > count)
                {
                    e.menu.InsertSeparator(null, count);
                }
            }
        }


        int m_MaxLength = -1;
        int ITextEdition.maxLength
        {
            get => m_MaxLength;
            set
            {
                if (m_MaxLength == value)
                    return;
                m_MaxLength = value;
                text = edition.CullString(text);
                NotifyPropertyChanged(maxLengthProperty);
            }
        }

        [CreateProperty]
        private int maxLength
        {
            get => edition.maxLength;
            set => edition.maxLength = value;
        }

        string m_PlaceholderText = "";
        string ITextEdition.placeholder
        {
            get => m_PlaceholderText;
            set
            {
                if (value == m_PlaceholderText)
                    return;

                //this approach results not showing leading 0s when input fields are updated from the UI Builder if there is a placeholder text
                //however since this does not occur at run-time and inputfields are generally empty when placeholder text is set this should be ok
                //if we want to fix this down the line then defaultValue needs to return null so we could differentiate an empty field vs. one with "0"
                if (!string.IsNullOrEmpty(value) && (text == null || text.Equals(m_TextInputField?.GetDefaultValueType() ?? string.Empty)))
                    text = "";

                m_PlaceholderText = value;
                m_TextInputField?.OnPlaceholderChanged();
                MarkDirtyRepaint();
            }
        }

        bool ITextEdition.isDelayed { get; set; }

        /// <summary>
        /// Resets the text contained in the field.
        /// </summary>
        void ITextEdition.ResetValueAndText()
        {
            m_OriginalText = text = default(string);
        }

        void ITextEdition.SaveValueAndText()
        {
            // When getting the FocusIn, we must keep the value in case of Escape...
            m_OriginalText = text;
        }

        void ITextEdition.RestoreValueAndText()
        {
            text = m_OriginalText;
        }

        ITextInputField ITextEdition.textInputField
        {
            get => m_TextInputField;
            set => m_TextInputField = value;
        }

        bool ITextEdition.AcceptCharacter(char c) => m_TextInputField?.AcceptCharacter(c) ?? false;

        void ITextEdition.UpdateScrollOffset(bool isBackspace) => m_TextInputField?.UpdateScrollOffset(isBackspace);
        void ITextEdition.UpdateValueFromText() => m_TextInputField?.UpdateValueFromText();
        void ITextEdition.UpdateTextFromValue() => m_TextInputField?.UpdateTextFromValue();
        void ITextEdition.MoveFocusToCompositeRoot() => m_TextInputField?.MoveFocusToCompositeRoot();

        void ITextEdition.UpdateText(string value)
        {
            if (m_TouchScreenKeyboard != null && m_TouchScreenKeyboard.text != value)
                m_TouchScreenKeyboard.text = value;

            if (text != value)
            {
                // Setting the VisualElement text here cause a repaint since it dirty the layout flag.
                using (InputEvent evt = InputEvent.GetPooled(text, value))
                {
                    evt.elementTarget = parent;
                    ((INotifyValueChanged<string>)this).SetValueWithoutNotify(value);
                    parent?.SendEvent(evt);
                }
            }
        }
        string ITextEdition.CullString(string s)
        {
            var mLength = edition.maxLength;
            if (mLength >= 0 && s != null && s.Length > mLength)
                return s.Substring(0, AvoidSurrogateSplit(s, mLength));
            return s;
        }

        char ITextEdition.maskChar
        {
            get => m_MaskChar;
            set
            {
                if (m_MaskChar != value)
                {
                    m_MaskChar = value;

                    if (edition.isPassword)
                    {
                        IncrementVersion(VersionChangeType.Repaint);
                    }
                    NotifyPropertyChanged(maskCharProperty);
                }
            }
        }

        [CreateProperty]
        private char maskChar
        {
            get => edition.maskChar;
            set => edition.maskChar = value;
        }

        char effectiveMaskChar
        {
            get => edition.isPassword ? m_MaskChar : Char.MinValue;
        }

        bool ITextEdition.isPassword
        {
            get => m_IsPassword;
            set
            {
                if (m_IsPassword != value)
                {
                    m_IsPassword = value;
                    IncrementVersion(VersionChangeType.Repaint);
                    NotifyPropertyChanged(isPasswordProperty);
                }
            }
        }

        [CreateProperty]
        private bool isPassword
        {
            get => edition.isPassword;
            set => edition.isPassword = value;
        }

        bool ITextEdition.hidePlaceholderOnFocus
        {
            get => m_HidePlaceholderTextOnFocus;
            set => m_HidePlaceholderTextOnFocus = value;
        }

        internal bool needsPlaceholderIfTextIsEmpty
        {
            [VisibleToOtherModules("UnityEngine.UIElementsControlsModule")]
            get
            {
                var isPlaceholderVisible = m_PlaceholderText.Length > 0;
                var shouldHideOnFocus = edition.hidePlaceholderOnFocus && hasFocus;
                return isPlaceholderVisible && !shouldHideOnFocus;
            }
        }

        internal bool showPlaceholderText
        {
            [VisibleToOtherModules("UnityEngine.UIElementsControlsModule")]
            get
            {
                if (!needsPlaceholderIfTextIsEmpty)
                    return false;

                return isTextEmpty;
            }
        }

        bool ITextEdition.autoCorrection
        {
            get => m_AutoCorrection;
            set
            {
                if (m_AutoCorrection == value)
                    return;
                m_AutoCorrection = value;
                NotifyPropertyChanged(autoCorrectionProperty);
            }
        }

        [CreateProperty]
        private bool autoCorrection
        {
            get => edition.autoCorrection;
            set => edition.autoCorrection = value;
        }

        internal const string ZeroWidthSpace = "\u200B";
        private string m_RenderedText;

        internal RenderedText renderedText
        {
            get
            {
                if (TextUtilities.IsAdvancedTextEnabledForElement(this))
                {
                    Debug.LogError("renderedText shouldn't be called while using Advanced Text");
                    return new RenderedText(m_RenderedText);
                }
                    
                if (showPlaceholderText)
                {
                    return new RenderedText(m_PlaceholderText, ZeroWidthSpace);
                }

                if (effectiveMaskChar != char.MinValue) // Password
                {
                    return new RenderedText(effectiveMaskChar, textBuffer.length, ZeroWidthSpace);
                }

                if (m_IsTextBufferDirty)
                {
                    m_Text = textBuffer.Materialize();
                    m_RenderedText = m_Text;
                    m_IsTextBufferDirty = false;
                }

                if (!isReadOnly || ((pseudoStates & PseudoStates.Disabled) != 0 && isSelectable)) // TextField
                {
                    return new RenderedText(m_RenderedText, ZeroWidthSpace);
                }
                else
                {
                    return new RenderedText(m_RenderedText);
                }
            }
        }

        internal string renderedTextString
        {
            get
            {
                if (showPlaceholderText)
                    return m_PlaceholderText;

                if (effectiveMaskChar != char.MinValue)
                    return "".PadLeft(textBuffer.length, effectiveMaskChar);

                if (m_IsTextBufferDirty)
                {
                    m_Text = textBuffer.Materialize();
                    m_RenderedText = m_Text;
                    m_IsTextBufferDirty = false;
                }
                return m_RenderedText;
            }
        }


        private void SetRenderedText(string value)
        {
            m_RenderedText = value;
        }

        internal bool isTextEmpty => m_IsTextBufferDirty ? textBuffer.length == 0 : string.IsNullOrEmpty(m_Text);

        internal bool TryGetProcessedRenderedText(ref NativeTextBuffer dest)
        {
            if (showPlaceholderText)
            {
                dest.CopyFrom(m_PlaceholderText);
                return true;
            }

            char mask = effectiveMaskChar;
            if (mask != char.MinValue)
            {
                int length = textBuffer.length;
                dest.EnsureCapacity(length);
                for (int i = 0; i < length; i++)
                    dest[i] = mask;
                dest.length = length;
                return true;
            }

            return false;
        }

        string m_OriginalText;
        internal string originalText
        {
            [VisibleToOtherModules("UnityEngine.UIElementsControlsModule")]
            get => m_OriginalText;
        }

        private char m_MaskChar;
        private bool m_IsPassword;
        private bool m_HidePlaceholderTextOnFocus;
        private bool m_AutoCorrection;
    }
}
