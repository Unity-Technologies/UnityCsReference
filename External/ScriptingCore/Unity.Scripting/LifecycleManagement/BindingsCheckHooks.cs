namespace Unity.Scripting.LifecycleManagement
{
    // Auto-cleanups are Unity's own reset machinery, so the bindings check is lifted around them.
    internal static unsafe class BindingsCheckHooks
    {
        [NoAutoStaticsCleanup]
        private static delegate*<int> s_Suspend;
        [NoAutoStaticsCleanup]
        private static delegate*<int, void> s_Restore;

        internal static void Set(delegate*<int> suspend, delegate*<int, void> restore)
        {
            s_Suspend = suspend;
            s_Restore = restore;
        }

        internal static int Suspend() => s_Suspend != null ? s_Suspend() : 0;

        internal static void Restore(int suspended)
        {
            if (s_Restore != null)
                s_Restore(suspended);
        }
    }
}
