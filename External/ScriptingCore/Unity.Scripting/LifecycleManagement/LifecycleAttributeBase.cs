using UnityEngine.Scripting;

namespace Unity.Scripting.LifecycleManagement
{
    public abstract class LifecycleAttributeBase : RequiredMemberAttribute
    {
        internal bool AllowsBindingsCalls { get; private protected set; }
    }
}
