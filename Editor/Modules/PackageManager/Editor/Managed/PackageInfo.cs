// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.Bindings;
using UnityEditor.Compilation;
using UnityEditor.PackageManager.UnityLifecycle;
using Assembly = System.Reflection.Assembly;
using RequiredByNativeCodeAttribute = UnityEngine.Scripting.RequiredByNativeCodeAttribute;

namespace UnityEditor.PackageManager
{
    [Serializable]
    [StructLayout(LayoutKind.Sequential)]
    [RequiredByNativeCode]
    [NativeAsStruct]
    [NativeType(IntermediateScriptingStructName = "PackageManager_PackageInfo")]
    public sealed partial class PackageInfo
    {
        const string k_MsBuildPackageNameAssemblyMetadataKey = "Unity.PackageName";
        const string k_ProjectScriptAssembliesDirectory = "Library/ScriptAssemblies";
        [AutoStaticsCleanupOnCodeReload]
        static readonly ConditionalWeakTable<Assembly, string> s_PackageNameByAssembly = new ConditionalWeakTable<Assembly, string>();

        [SerializeField]
        [NativeName("packageId")]
        private string m_PackageId = "";

        [SerializeField]
        [NativeName("isDirectDependency")]
        private bool m_IsDirectDependency = false;

        [SerializeField]
        [NativeName("isInstalled")]
        private bool m_IsInstalled = false;

        [SerializeField]
        [NativeName("projectDependenciesEntry")]
        private string m_ProjectDependenciesEntry = "";

        [SerializeField]
        [NativeName("version")]
        private string m_Version = "";

        [SerializeField]
        [NativeName("source")]
        private PackageSource m_Source = PackageSource.Unknown;

        [SerializeField]
        [NativeName("resolvedPath")]
        private string m_ResolvedPath = "";

        [SerializeField]
        [NativeName("assetPath")]
        private string m_AssetPath = "";

        [SerializeField]
        [NativeName("name")]
        private string m_Name = "";

        [SerializeField]
        [NativeName("displayName")]
        private string m_DisplayName = "";

        [SerializeField]
        [NativeName("category")]
        private string m_Category = "";

        [SerializeField]
        [NativeName("type")]
        private string m_Type = "";

        [SerializeField]
        [NativeName("description")]
        private string m_Description = "";

        [SerializeField]
        [NativeName("errors")]
        private Error[] m_Errors = Array.Empty<Error>();

        [SerializeField]
        [NativeName("versions")]
        private VersionsInfo m_Versions = new VersionsInfo(null, null, null, null);

        [SerializeField]
        [NativeName("dependencies")]
        private DependencyInfo[] m_Dependencies = Array.Empty<DependencyInfo>();

        [SerializeField]
        [NativeName("resolvedDependencies")]
        private DependencyInfo[] m_ResolvedDependencies = Array.Empty<DependencyInfo>();

        [SerializeField]
        [NativeName("keywords")]
        private string[] m_Keywords = Array.Empty<string>();

        [SerializeField]
        [NativeName("author")]
        private AuthorInfo m_Author = new AuthorInfo();

        [SerializeField]
        [NativeName("registry")]
        private RegistryInfo m_Registry = new RegistryInfo();

        [SerializeField]
        [NativeName("hideInEditor")]
        private bool m_HideInEditor;

        [SerializeField]
        [NativeName("entitlements")]
        private EntitlementsInfo m_Entitlements = new EntitlementsInfo();

        [SerializeField]
        [NativeName("datePublishedTicks")]
        private long m_DatePublishedTicks;

        [SerializeField]
        [NativeName("git")]
        private GitInfo m_Git = new GitInfo();

        [SerializeField]
        [NativeName("documentationUrl")]
        private string m_DocumentationUrl = "";

        [SerializeField]
        [NativeName("changelogUrl")]
        private string m_ChangelogUrl = "";

        [SerializeField]
        [NativeName("licensesUrl")]
        private string m_LicensesUrl = "";

        [SerializeField]
        [NativeName("hasRepository")]
        private bool m_HasRepository;

        [SerializeField]
        [NativeName("repository")]
        private RepositoryInfo m_Repository = new RepositoryInfo();

        [SerializeField]
        [NativeName("unityLifecycle")]
        private UnityLifecycleInfo m_UnityLifecycle = new UnityLifecycleInfo();

        [SerializeField]
        [NativeName("upmReserved")]
        private string m_UpmReserved = "";

        [SerializeField]
        [NativeName("signature")]
        private SignatureInfo m_Signature = new SignatureInfo();

        [SerializeField]
        [NativeName("isDeprecated")]
        private bool m_IsDeprecated = false;

        [SerializeField]
        [NativeName("deprecationMessage")]
        private string m_DeprecationMessage = "";

        [SerializeField]
        [NativeName("assetStore")]
        private AssetStoreInfo m_AssetStore = new AssetStoreInfo();

        [SerializeField]
        [NativeName("editorCompatibility")]
        private EditorCompatibilityInfo m_EditorCompatibility = new EditorCompatibilityInfo();

        [SerializeField]
        [NativeName("trustLevel")]
        private TrustLevel m_TrustLevel = TrustLevel.OutOfTrust;

        [SerializeField]
        [NativeName("compliance")]
        private PackageCompliance m_Compliance = new PackageCompliance();

        internal PackageInfo() {}

        public string packageId { get { return m_PackageId;  } }
        public bool isDirectDependency { get { return m_IsDirectDependency;  } }
        internal bool isInstalled { get { return m_IsInstalled;  } }
        public string version { get { return m_Version;  } }
        public PackageSource source { get { return m_Source;  } }
        public string resolvedPath { get { return m_ResolvedPath;  } }
        public string assetPath { get { return m_AssetPath;  } }
        public string name { get { return m_Name;  } }
        public string displayName { get { return m_DisplayName;  } }
        public string category { get { return m_Category;  } }
        public string type { get { return m_Type; } }
        public string description { get { return m_Description;  } }
        public Error[] errors { get { return m_Errors;  } }
        public VersionsInfo versions { get { return m_Versions; } }
        public DependencyInfo[] dependencies { get { return m_Dependencies; } }
        public DependencyInfo[] resolvedDependencies { get { return m_ResolvedDependencies; } }
        public string[] keywords { get { return m_Keywords;  } }
        public AuthorInfo author { get { return m_Author;  } }
        internal bool hideInEditor { get { return m_HideInEditor;  } }
        internal EntitlementsInfo entitlements { get { return m_Entitlements; } }
        public string documentationUrl { get { return m_DocumentationUrl; } }
        public string changelogUrl { get { return m_ChangelogUrl; } }
        public string licensesUrl { get { return m_LicensesUrl; } }
        internal UnityLifecycleInfo unityLifecycle { get { return m_UnityLifecycle; } }
        internal string projectDependenciesEntry { get { return m_ProjectDependenciesEntry; } }
        internal string upmReserved { get { return m_UpmReserved; } }
        public RegistryInfo registry { get { return m_Registry; } }
        internal SignatureInfo signature { get { return m_Signature; } }
        public bool isDeprecated { get { return m_IsDeprecated; } }
        public string deprecationMessage { get { return m_DeprecationMessage; } }
        internal AssetStoreInfo assetStore { get { return m_Entitlements.licensingModel == EntitlementLicensingModel.AssetStore ? m_AssetStore : null; } }
        internal EditorCompatibilityInfo editorCompatibility { get { return m_EditorCompatibility; } }
        internal TrustLevel trustLevel { get { return m_TrustLevel; } }

        internal PackageCompliance compliance { get { return m_Compliance; } }

        public DateTime? datePublished
        {
            get
            {
                return m_DatePublishedTicks == 0 ? (DateTime?)null : new DateTime(m_DatePublishedTicks, DateTimeKind.Utc);
            }
        }

        public GitInfo git
        {
            get
            {
                return m_Source  == PackageSource.Git ? m_Git : null;
            }
        }

        public RepositoryInfo repository
        {
            get
            {
                return m_HasRepository ? m_Repository : null;
            }
        }

        public static PackageInfo FindForAssetPath(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath))
                throw new ArgumentException("Asset path cannot be null or empty.", "assetPath");

            var result = GetPackageByAssetPath(assetPath); // PackageInfo is marshalled as a struct, so use a private array to avoid marshalling anything when the query fails (returns an empty array)
            if (result != null && result.Length > 0)
                return result[0];

            return null;
        }

        public static PackageInfo FindForPackageName(string name)
        {
            if (string.IsNullOrEmpty(name))
                throw new ArgumentException("Package name cannot be null or empty.", "name");

            var result = GetPackageByName(name); // PackageInfo is marshalled as a struct, so use a private array to avoid marshalling anything when the query fails (returns an empty array)
            if (result != null && result.Length > 0)
                return result[0];

            return null;
        }

        public static PackageInfo FindForAssembly(Assembly assembly)
        {
            if (assembly == null)
                throw new ArgumentNullException("assembly");

            if (TryGetPackageNameFromAssemblyMetadata(assembly, out var packageName))
            {
                var packageFromAssemblyMetadata = FindForPackageName(packageName);
                if (packageFromAssemblyMetadata != null)
                    return packageFromAssemblyMetadata;
            }

            string fullPath = assembly.GetLoadedAssemblyPath();

            if (string.IsNullOrEmpty(fullPath))
                return null;

            // See if there is an asmdef file for this assembly - use it if so
            var asmdefPath = CompilationPipeline.FindAssemblyDefinitionFilePathFromAssemblyName(fullPath);
            if (!String.IsNullOrEmpty(asmdefPath))
                return FindForAssetPath(asmdefPath);

            // No asmdef - this is a precompiled DLL.
            return FindForAssetPath(fullPath);
        }

        static bool TryGetPackageNameFromAssemblyMetadata(Assembly assembly, out string packageName)
        {
            packageName = s_PackageNameByAssembly.GetValue(assembly, ReadPackageNameFromAssemblyMetadata);
            return packageName.Length > 0;
        }

        static string ReadPackageNameFromAssemblyMetadata(Assembly assembly)
        {
            if (!IsCompiledByProject(assembly))
                return string.Empty;

            foreach (var metadata in assembly.GetCustomAttributes<AssemblyMetadataAttribute>())
            {
                if (metadata.Key == k_MsBuildPackageNameAssemblyMetadataKey && !string.IsNullOrEmpty(metadata.Value))
                    return metadata.Value;
            }

            return string.Empty;
        }

        static bool IsCompiledByProject(Assembly assembly)
        {
            var assemblyPath = assembly.GetLoadedAssemblyPath();
            if (string.IsNullOrEmpty(assemblyPath))
                return false;

            var assemblyDirectory = Path.GetDirectoryName(Path.GetFullPath(assemblyPath));
            return string.Equals(assemblyDirectory, Path.GetFullPath(k_ProjectScriptAssembliesDirectory), StringComparison.OrdinalIgnoreCase);
        }

        internal static List<PackageInfo> GetForAssemblyFilePaths(List<string> assemblyPaths)
        {
            // We will first get all the relative asmdef paths from assembly paths
            var pathsToProcess = new HashSet<string>();
            foreach (string assemblyPath in assemblyPaths)
            {
                // See if there is an asmdef file for this assembly - use it if so
                var asmdefPath = CompilationPipeline.FindAssemblyDefinitionFilePathFromAssemblyName(assemblyPath);
                pathsToProcess.Add(String.IsNullOrEmpty(asmdefPath) ? assemblyPath : asmdefPath);
            }

            // We will loop through all the packages and see if they match the relative or absolute paths of asmdefs or assemblies
            List<PackageInfo> matchingPackages = new List<PackageInfo>();
            foreach (var package in GetAllRegisteredPackages())
            {
                foreach (var path in pathsToProcess)
                {
                    bool found;
                    if (Path.IsPathRooted(path))
                        found = path.StartsWith(package.resolvedPath + Path.DirectorySeparatorChar);
                    else
                        found = path.StartsWith(package.assetPath + '/');

                    if (found)
                    {
                        matchingPackages.Add(package);
                        pathsToProcess.Remove(path);
                        break;
                    }
                }
                if (pathsToProcess.Count == 0)
                    break;
            }
            return matchingPackages;
        }
    }
}
