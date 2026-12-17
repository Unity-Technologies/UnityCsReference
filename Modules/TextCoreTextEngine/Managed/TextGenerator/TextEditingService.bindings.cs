// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Runtime.InteropServices;
using UnityEngine.Bindings;

namespace UnityEngine.TextCore.Text
{
    // Layout must match the C++ TextEditingStateData
    [StructLayout(LayoutKind.Sequential)]
    [NativeHeader("Modules/TextCoreTextEngine/Native/TextEditingService.h")]
    [VisibleToOtherModules("UnityEngine.UIElementsModule", "UnityEngine.IMGUIModule")]
    internal struct TextEditingStateData
    {
        public int cursorIndex;
        public int selectIndex;
        public int iAltCursorPos;
        public int dblClickInitPosStart;
        public int dblClickInitPosEnd;
        public int dblClickSnap;
        public int cursorIndexSavedState;
        public int previewCompositionLength;
        public bool revealCursor;
        public bool hasHorizontalCursorPos;
        public bool justSelected;
        public bool mouseDragSelectsWholeWords;
    }

    [NativeHeader("Modules/TextCoreTextEngine/Native/TextEditingService.h")]
    [VisibleToOtherModules("UnityEngine.UIElementsModule", "UnityEngine.IMGUIModule")]
    internal class TextEditingService
    {
        [NativeMethod(Name = "TextEditingService::GetState")]
        internal static extern void GetState(IntPtr textGenerationInfo, ref TextEditingStateData state);

        [NativeMethod(Name = "TextEditingService::SetState")]
        internal static extern void SetState(IntPtr textGenerationInfo, TextEditingStateData state);

        [NativeMethod(Name = "TextEditingService::GetText")]
        internal static extern string GetText(IntPtr textGenerationInfo);

        [VisibleToOtherModules("UnityEngine.UIElementsModule")]
        [NativeMethod(Name = "TextEditingService::SetText")]
        internal static extern bool SetText(IntPtr textGenerationInfo, ReadOnlySpan<char> text);

        [NativeMethod(Name = "TextEditingService::DeleteSelection")]
        internal static extern int DeleteSelection(IntPtr textGenerationInfo);

        [NativeMethod(Name = "TextEditingService::Delete")]
        internal static extern int Delete(IntPtr textGenerationInfo);

        [NativeMethod(Name = "TextEditingService::Backspace")]
        internal static extern int Backspace(IntPtr textGenerationInfo);

        [NativeMethod(Name = "TextEditingService::DeleteWordBack")]
        internal static extern int DeleteWordBack(IntPtr textGenerationInfo);

        [NativeMethod(Name = "TextEditingService::DeleteWordForward")]
        internal static extern int DeleteWordForward(IntPtr textGenerationInfo);

        [NativeMethod(Name = "TextEditingService::DeleteLineBack")]
        internal static extern int DeleteLineBack(IntPtr textGenerationInfo);

        [NativeMethod(Name = "TextEditingService::ReplaceSelection")]
        internal static extern int ReplaceSelection(IntPtr textGenerationInfo, ReadOnlySpan<char> replace);

        [NativeMethod(Name = "TextEditingService::RestoreCursorState")]
        internal static extern void RestoreCursorState(IntPtr textGenerationInfo);

        [NativeMethod(Name = "TextEditingService::EnableCursorPreviewState")]
        internal static extern void EnableCursorPreviewState(IntPtr textGenerationInfo, int compositionStringLength);

        [NativeMethod(Name = "TextEditingService::MoveSelectionToAltCursor")]
        internal static extern int MoveSelectionToAltCursor(IntPtr textGenerationInfo);

        [NativeMethod(Name = "TextEditingService::Cut")]
        internal static extern int Cut(IntPtr textGenerationInfo);

        [NativeMethod(Name = "TextEditingService::OnBlur")]
        internal static extern int OnBlur(IntPtr textGenerationInfo);
    }
}
