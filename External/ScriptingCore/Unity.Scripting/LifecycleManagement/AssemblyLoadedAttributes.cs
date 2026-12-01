using System;
using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("DomainReload-editor")]
namespace Unity.Scripting.LifecycleManagement
{
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
    public sealed class OnAssemblyLoadedAttribute : LifecycleAttributeBase
    {
        public OnAssemblyLoadedAttribute() { }
        internal OnAssemblyLoadedAttribute(bool allowsBindingsCalls) { AllowsBindingsCalls = allowsBindingsCalls; }
    }

    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
    public sealed class OnAssemblyUnloadingAttribute : LifecycleAttributeBase
    {
        public OnAssemblyUnloadingAttribute() { }
        internal OnAssemblyUnloadingAttribute(bool allowsBindingsCalls) { AllowsBindingsCalls = allowsBindingsCalls; }
    }
}
