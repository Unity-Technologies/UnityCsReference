using UnityEngine.Scripting;
using PreserveAttribute = Unity.Private.Scripting.PreserveAttribute;

namespace Unity.Scripting.LifecycleManagement
{
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
    internal sealed class UDMInitializeAttribute : LifecycleAttributeBase
    {
        public UDMInitializeAttribute() { }
        internal UDMInitializeAttribute(bool allowsBindingsCalls) { AllowsBindingsCalls = allowsBindingsCalls; }
    }

    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
    internal sealed class UDMCleanupAttribute : LifecycleAttributeBase
    {
        public UDMCleanupAttribute() { }
        internal UDMCleanupAttribute(bool allowsBindingsCalls) { AllowsBindingsCalls = allowsBindingsCalls; }
    }

    internal sealed class UDMScope : ImplicitLifecycleScope
    {
        // Scope singleton: part of the scope hierarchy itself, referenced from other scopes' outer-scope
        // lists, and must outlive every scope transition.
        [NoAutoStaticsCleanup]
        public static UDMScope Instance { get; } = new UDMScope();

        private UDMScope() : base(nameof(UDMScope))
        {
        }

        protected override void Enter(ScopeTransitionHelper scopeTransitionHelper)
        {
            scopeTransitionHelper.ExecuteMethodsInOrder<UDMInitializeAttribute>();
        }

        protected override void Exit(ScopeTransitionHelper scopeTransitionHelper)
        {
            scopeTransitionHelper.ExecuteMethodsInReverseOrder<UDMCleanupAttribute>();
        }
    }
}
