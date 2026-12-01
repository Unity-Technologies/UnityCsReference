// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Bindings;
using UnityEngine.Scripting;
using UnityEngine.Scripting.APIUpdating;
using Unity.Scripting.LifecycleManagement;

namespace UnityEditor.MPE
{
    [MovedFrom("Unity.MPE")]
    public enum ProcessEvent // Keep in sync with ProcessService.h
    {
        [Obsolete("... (UnityUpgradable) -> Undefined")]
        UMP_EVENT_UNDEFINED = 0,
        Undefined = 0,

        [Obsolete("... (UnityUpgradable) -> Create")]
        UMP_EVENT_CREATE = 1,
        Create = 1,

        [Obsolete("... (UnityUpgradable) -> Initialize")]
        UMP_EVENT_INITIALIZE = 2,
        Initialize = 2,

        [Obsolete("... (UnityUpgradable) -> AfterDomainReload")]
        UMP_EVENT_AFTER_DOMAIN_RELOAD = 3,
        AfterDomainReload = 3,

        [Obsolete("... (UnityUpgradable) -> Shutdown")]
        UMP_EVENT_SHUTDOWN = 4,
        Shutdown = 4
    }

    [MovedFrom("Unity.MPE")]
    public enum ProcessLevel // Keep in sync with ProcessService.h
    {
        [Obsolete("... (UnityUpgradable) -> Undefined")]
        UMP_UNDEFINED = 0,
        Undefined = 0,

        [Obsolete("... (UnityUpgradable) -> Main")]
        UMP_MASTER = 1,
        Main = 1,

        [Obsolete("... (UnityUpgradable) -> Secondary")]
        UMP_SLAVE = 2,
        [Obsolete("... (UnityUpgradable) -> Secondary")]
        Slave = 2,
        Secondary = 2
    }

    [MovedFrom("Unity.MPE")]
    public enum ProcessState // Keep in sync with ProcessService.h
    {
        [Obsolete("... (UnityUpgradable) -> UnknownProcess")]
        UMP_UNKNOWN_PROCESS = 0,
        UnknownProcess = 0,
        [Obsolete("... (UnityUpgradable) -> FinishedSuccessfully")]
        UMP_FINISHED_SUCCESSFULLY = 1,
        FinishedSuccessfully = 1,
        [Obsolete("... (UnityUpgradable) -> FinishedWithError")]
        UMP_FINISHED_WITH_ERROR = 2,
        FinishedWithError = 2,
        [Obsolete("... (UnityUpgradable) -> Running")]
        UMP_RUNNING = 3,
        Running = 3
    }

    [MovedFrom("Unity.MPE")]
    [Flags]
    internal enum RoleCapability
    {
        None = 0,
        Main = 1,
        Secondary = 2
    }

    [MovedFrom("Unity.MPE")]
    [NativeHeader("Editor/Modules/UMPE/ChannelService.h")]
    [Serializable]
    [StructLayout(LayoutKind.Sequential)]
    public struct ChannelInfo : IEquatable<ChannelInfo>
    {
        [NoAutoStaticsCleanup] // value-type "invalid" sentinel, no user references, safe to persist across code reload
        public static ChannelInfo invalidChannel = new ChannelInfo()
        {
            m_ChannelId = -1
        };

        [NativeName("channelName")]
        string m_ChannelName;

        [NativeName("channelId")]
        int m_ChannelId;

        public string name => m_ChannelName;

        public int id => m_ChannelId;

        public bool Equals(ChannelInfo obj)
        {
            return this == obj;
        }

        public override bool Equals(System.Object obj)
        {
            return obj is ChannelInfo info && this == info;
        }

        public override int GetHashCode()
        {
            return name.GetHashCode() ^ id.GetHashCode();
        }

        public static bool operator==(ChannelInfo x, ChannelInfo y)
        {
            return x.id == y.id && x.name == y.name;
        }

        public static bool operator!=(ChannelInfo x, ChannelInfo y)
        {
            return !(x == y);
        }
    }

    [MovedFrom("Unity.MPE")]
    [NativeHeader("Editor/Modules/UMPE/ChannelService.h")]
    [Serializable]
    [StructLayout(LayoutKind.Sequential)]
    public struct ChannelClientInfo : IEquatable<ChannelClientInfo>
    {
        [NoAutoStaticsCleanup] // value-type "invalid" sentinel, no user references, safe to persist across code reload
        public static ChannelClientInfo invalidClient = new ChannelClientInfo()
        {
            m_ChannelClientId = -1,
            m_ConnectionId = -1
        };

        [NativeName("channelName")]
        string m_ChannelName;

        [NativeName("channelClientId")]
        int m_ChannelClientId;

        [NativeName("connectionId")]
        int m_ConnectionId;

        public string name => m_ChannelName;

        public int clientId => m_ChannelClientId;

        public int connectionId => m_ConnectionId;

        public bool Equals(ChannelClientInfo obj)
        {
            return this == obj;
        }

        public override bool Equals(System.Object obj)
        {
            return obj is ChannelClientInfo info && Equals(info);
        }

        public override int GetHashCode()
        {
            return name.GetHashCode() ^ clientId.GetHashCode() ^ connectionId.GetHashCode();
        }

        public static bool operator==(ChannelClientInfo x, ChannelClientInfo y)
        {
            return x.name == y.name && x.clientId == y.clientId && x.connectionId == y.connectionId;
        }

        public static bool operator!=(ChannelClientInfo x, ChannelClientInfo y)
        {
            return !(x == y);
        }
    }

    [NativeHeader("Editor/Modules/UMPE/ChannelService.h"),
     StaticAccessor("Unity::MPE::ChannelService", StaticAccessorType.DoubleColon)]
    public static partial class ChannelService
    {
        public static extern string GetAddress();
        public static extern int GetPort();
        public static extern void DispatchMessages();
        public static extern void Start();
        public static extern void Stop();
        public static extern bool IsRunning();
        public static extern ChannelInfo[] GetChannelList();
        public static extern ChannelClientInfo[] GetChannelClientList();
        public static extern void Broadcast(int channelId, string data);
        public static extern void BroadcastBinary(int channelId, byte[] data);
        public static extern void Send(int connectionId, string data);
        internal static extern void SendBinary(int connectionId, byte[] data);
        public static extern int ChannelNameToId(string channelName);
        internal static extern int Internal_GetOrCreateChannel(string channelName);
        internal static extern void Internal_CloseChannel(string channelName);
    }

    [NativeHeader("Editor/Modules/UMPE/ChannelService.h"),
     StaticAccessor("Unity::MPE::ChannelClient", StaticAccessorType.DoubleColon)]
    public partial class ChannelClient
    {
        internal static extern void Internal_Shutdown();
        internal static extern void Start(int clientId, bool autoTick);
        internal static extern void Stop(int clientId);
        internal static extern void Tick(int clientId);
        internal static extern bool IsConnected(int clientId);
        internal static extern void Send(int clientId, string data);
        internal static extern void SendBinary(int clientId, byte[] data);
        internal static extern int Internal_GetOrCreateClient(string channelName);
        internal static extern void Internal_CloseClient(string channelName);
        public static extern int NewRequestId(int clientId);
        public static extern ChannelClientInfo GetChannelClientInfo(int clientId);
        public static extern ChannelClientInfo[] GetChannelClientList();
    }

    [MovedFrom("Unity.MPE")]
    [NativeHeader("Editor/Modules/UMPE/ProcessService.h"),
     StaticAccessor("Unity::MPE::ProcessService", StaticAccessorType.DoubleColon)]
    public partial class ProcessService
    {
        public static extern ProcessLevel level { get; }
        public static extern string roleName { get; }
        public static extern bool IsChannelServiceStarted();
        public static extern string ReadParameter(string paramName);

        [Obsolete("Function LaunchSlave was renamed. Use Launch. (UnityUpgradable) -> Launch(*)")]
        public static int LaunchSlave(string roleName, params string[] keyValuePairs)
        {
            return Launch(roleName, keyValuePairs);
        }

        public static extern int Launch(string roleName, params string[] keyValuePairs);
        [Obsolete("Function TerminateSlave was renamed. Use Terminate. (UnityUpgradable) -> Terminate(*)")]
        public static void TerminateSlave(int pid)
        {
            Terminate(pid);
        }

        public static extern void Terminate(int pid);
        [Obsolete("Function GetSlaveProcessState was renamed. Use GetProcessState. (UnityUpgradable) -> GetProcessState(*)")]
        public static ProcessState GetSlaveProcessState(int pid)
        {
            return GetProcessState(pid);
        }

        public static extern ProcessState GetProcessState(int pid);
        public static extern bool HasCapability(string capName);
        public static extern void ApplyPropertyModifications(PropertyModification[] modifications);

        public static extern byte[] SerializeObject(UnityEngine.EntityId entityId);

        [Obsolete("SerializeObject(int) is obsolete. Use SerializeObject(EntityId) instead.", true)]
        public static byte[] SerializeObject(int instanceId) => SerializeObject((UnityEngine.EntityId)instanceId);

        public static extern UnityEngine.Object DeserializeObject(byte[] bytes);
        public static extern int EnableProfileConnection(string dataPath);
        public static extern void DisableProfileConnection();

        #pragma warning disable CS0067
        [Obsolete("Event SlaveProcessExitedEvent was renamed. Use ProcessExitedEvent. (UnityUpgradable) -> ProcessExitedEvent")]
        [AutoStaticsCleanupOnCodeReload]
        public static event Action<int, ProcessState> SlaveProcessExitedEvent;
        #pragma warning restore CS0067

        [AutoStaticsCleanupOnCodeReload]
        public static event Action<int, ProcessState> ProcessExitedEvent;

        [RequiredByNativeCode]
        private static void OnProcessExited(int pid, ProcessState newState)
        {
            ProcessExitedEvent?.Invoke(pid, newState);
        }

        [RequiredByNativeCode]
        static void RefreshRoleProviders()
        {
            s_RoleProviders = new List<RoleProvider>();

            var methods = TypeCache.GetMethodsWithAttribute(typeof(RoleProviderAttribute));
            foreach (var method in methods)
            {
                var attributeInfo = method.GetCustomAttribute<RoleProviderAttribute>();
                s_RoleProviders.Add(new RoleProvider() { name = attributeInfo.name, eventType = attributeInfo.eventType, level = attributeInfo.level, execute = method });
            }
        }

        [RequiredByNativeCode]
        static void InvokeProcessRoleProviderEvent(ProcessLevel level, string roleName, ProcessEvent eventType)
        {
            var providers = s_RoleProviders;
            if (providers == null)
                return;

            foreach (var provider in providers)
            {
                if (provider.eventType == eventType && (provider.level == level || (roleName != "" && provider.name == roleName)))
                    provider.execute?.Invoke(null, null);
            }
        }
    }

    [NativeHeader("Editor/Modules/UMPE/TestClient.h"),
     StaticAccessor("Unity::MPE::TestClient", StaticAccessorType.DoubleColon)]
    internal partial class TestClient
    {
        public static extern void Start();
        public static extern void Stop();
        public static extern void Emit(string eventType, string payload);
        public static extern void Request(string eventType, string payload);
        public static extern int ConnectionId { get; }
        public static bool IsConnected => ConnectionId != -1;
    }
}
