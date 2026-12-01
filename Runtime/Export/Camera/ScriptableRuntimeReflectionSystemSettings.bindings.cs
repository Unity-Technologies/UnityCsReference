// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using Unity.Scripting.LifecycleManagement;
using UnityEngine.Bindings;
using UnityEngine.Scripting;

namespace UnityEngine.Experimental.Rendering
{
    [RequiredByNativeCode]
    [NativeHeader("Runtime/Camera/ScriptableRuntimeReflectionSystem.h")]
    public static class ScriptableRuntimeReflectionSystemSettings
    {
        public static IScriptableRuntimeReflectionSystem system
        {
            get { return Internal_ScriptableRuntimeReflectionSystemSettings_system; }
            set
            {
                if (value == null || value.Equals(null))
                {
                    Debug.LogError("'null' cannot be assigned to ScriptableRuntimeReflectionSystemSettings.system");
                    return;
                }
                // We always allow the BuiltinRuntimeReflectionSystem, it is set by Unity on code reload
                // However, we issue a warning when multiple different IScriptableRuntimeReflectionSystem have been assigned.
                else if (!(system is BuiltinRuntimeReflectionSystem)
                         && !(value is BuiltinRuntimeReflectionSystem)
                         && system != value
                )
                    Debug.LogWarningFormat("ScriptableRuntimeReflectionSystemSettings.system is assigned more than once. Only a the last instance will be used. (Last instance {0}, New instance {1})", system, value);

                Internal_ScriptableRuntimeReflectionSystemSettings_system = value;
            }
        }

        static IScriptableRuntimeReflectionSystem Internal_ScriptableRuntimeReflectionSystemSettings_system
        {
            get { return s_Instance.implementation; }
            [RequiredByNativeCode]
            set
            {
                if (s_Instance.implementation != value)
                {
                    if (s_Instance.implementation != null)
                        s_Instance.implementation.Dispose();
                }
                s_Instance.implementation = value;
            }
        }

        [NoAutoStaticsCleanup] // reflection system is reset from native code
        static ScriptableRuntimeReflectionSystemWrapper s_Instance = new ScriptableRuntimeReflectionSystemWrapper();

        static ScriptableRuntimeReflectionSystemWrapper Internal_ScriptableRuntimeReflectionSystemSettings_instance
        {
            [RequiredByNativeCode]
            get { return s_Instance; }
        }

#pragma warning disable RS0030 // This [RuntimeInitializeOnLoadMethod] is in the CoreModule and has existed for a very long time.  It also doesn't have much in the way of dependencies since it's an extern.  Not worth the effort to remove this one.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        [StaticAccessor("ScriptableRuntimeReflectionSystem", StaticAccessorType.DoubleColon)]
        static extern void ScriptingDirtyReflectionSystemInstance();
#pragma warning restore RS0030
    }
}
