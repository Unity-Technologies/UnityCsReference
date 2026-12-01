using System.Reflection;
using System.Runtime.CompilerServices;
using PreserveAttribute = Unity.Private.Scripting.PreserveAttribute;

[assembly: InternalsVisibleTo("UnityEditor.BurstModule")]
namespace Unity.Scripting.LifecycleManagement
{
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
    internal sealed class BurstInitializeAttribute : LifecycleAttributeBase
    {
        public BurstInitializeAttribute() { }
        internal BurstInitializeAttribute(bool allowsBindingsCalls) { AllowsBindingsCalls = allowsBindingsCalls; }
    }

    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
    internal sealed class BurstCleanupAttribute : LifecycleAttributeBase
    {
        public BurstCleanupAttribute() { }
        internal BurstCleanupAttribute(bool allowsBindingsCalls) { AllowsBindingsCalls = allowsBindingsCalls; }
    }

    internal sealed class BurstScope : ImplicitLifecycleScope
    {
        // Scope singleton: part of the scope hierarchy itself, referenced from other scopes' outer-scope
        // lists, and must outlive every scope transition.
        [NoAutoStaticsCleanup]
        public static BurstScope Instance { get; } = new();

        private BurstScope() : base(nameof(BurstScope))
        {
        }
        protected override void Enter(ScopeTransitionHelper scopeTransitionHelper)
        {
            scopeTransitionHelper.ExecuteMethodsInOrder<BurstInitializeAttribute>();
        }

        protected override void Exit(ScopeTransitionHelper scopeTransitionHelper)
        {
            scopeTransitionHelper.ExecuteMethodsInReverseOrder<BurstCleanupAttribute>();
        }
    }
}
