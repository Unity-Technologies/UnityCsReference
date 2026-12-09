// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor.PackageManager.UI.Internal;
using Unity.Scripting.LifecycleManagement;

namespace UnityEditor.PackageManager.UI
{
    /// <summary>
    /// Class for Package Sample
    /// </summary>
    [Serializable]
    public partial struct Sample
    {
        /// <summary>
        /// Sample import options
        /// </summary>
        [Flags]
        public enum ImportOptions
        {
            ///<summary>None</summary>
            None = 0x0,
            ///<summary>Override previous imports of the sample</summary>
            OverridePreviousImports = 0x1,
            ///<summary>Hide the import window when importing a sample that is an asset package (a .unitypackage file)</summary>
            HideImportWindow = 0x2,
            /// <summary>Skip the refresh of the Asset Database</summary>
            SkipAssetDatabaseRefresh = 0x4
        }

        /// <value>
        /// The display name of the package sample
        /// </value>
        public string displayName { get; private set; }

        /// <value>
        /// The description of the package sample
        /// </value>
        public string description { get; private set; }

        /// <value>
        /// <para>The full path to where the sample is on disk, inside the package that contains the sample.</para>
        /// It is usually in the form of `Resolved Full Path to Package/Samples~/Sample Display Name/`
        /// </value>
        public string resolvedPath { get; private set; }

        /// <value>
        /// <para>The full path to where the sample will be imported, under the project assets folder.</para>
        /// <para>It is in the form of `Project Full Path/Assets/Samples/Package Display Name/Package Version/Sample Display Name/`.</para>
        /// If the sample is an asset package (a .unitypackage file), this value won't be taken into consideration during import
        /// </value>
        public string importPath { get; private set; }

        /// <value>
        /// Indicates whether to show the import window when importing a sample that is an asset package (a .unitypackage file)
        /// </value>
        public bool interactiveImport { get; private set; }

        /// <value>
        /// Indicates if the sample has already been imported
        /// </value>
        public bool isImported { get; private set; }

        /// <value>
        /// Indicates the relative paths to where images used in the sample's description are located within the package.
        /// </value>
        public string[] images { get; private set; }

        [SerializeField]
        private string[] m_PreviousImportPaths;
        internal IReadOnlyList<string> previousImportPaths => m_PreviousImportPaths;

        internal ulong sizeInBytes { get; private set; }

        internal string packageTechnicalName { get; private set; }

        internal string assetPackagePath { get; private set; }

        private Internal.IPackage m_Package;
        internal Internal.IPackage package => m_Package;

        internal string uniqueId => $"{packageTechnicalName}/{displayName}";

        internal Sample(SampleInfo sampleInfo, string packageTechnicalName, string resolvedPath, string importPath, bool isImported, ulong sizeInBytes, string[] previousImportPaths, string assetPackagePath, Internal.IPackage package)
        {
            displayName = sampleInfo.displayName;
            description = sampleInfo.description;
            interactiveImport = sampleInfo.interactiveImport;
            images = sampleInfo.images;
            this.packageTechnicalName = packageTechnicalName;
            this.resolvedPath = resolvedPath;
            this.importPath = importPath;
            this.isImported = isImported;
            this.sizeInBytes = sizeInBytes;
            m_PreviousImportPaths = previousImportPaths ?? Array.Empty<string>();
            m_Package = package;
            this.assetPackagePath = assetPackagePath;
        }

        internal bool IsEquivalent(Sample other)
        {
            return displayName == other.displayName &&
                   description == other.description &&
                   packageTechnicalName == other.packageTechnicalName &&
                   resolvedPath == other.resolvedPath &&
                   importPath == other.importPath &&
                   interactiveImport == other.interactiveImport &&
                   isImported == other.isImported &&
                   assetPackagePath == other.assetPackagePath &&
                   sizeInBytes == other.sizeInBytes &&
                   images.IsSequenceEqual(other.images) &&
                   m_PreviousImportPaths.IsSequenceEqual(other.m_PreviousImportPaths);
        }

        internal bool isDefault =>
            displayName == null &&
            description == null &&
            packageTechnicalName == null &&
            resolvedPath == null &&
            importPath == null &&
            !interactiveImport &&
            !isImported &&
            sizeInBytes == 0 &&
            images.IsSequenceEqual(null) &&
            m_PreviousImportPaths.IsSequenceEqual(null);

        internal static IReadOnlyCollection<Sample> FindByPackage(PackageInfo packageInfo)
        {
            return ServicesContainer.instance.Resolve<ISampleFactory>().ParseSamples(packageInfo);
        }

        internal bool MatchesSearchText(string searchText)
        {
            if (string.IsNullOrEmpty(searchText))
                return true;

            if ((displayName ?? string.Empty).Contains(searchText, StringComparison.CurrentCultureIgnoreCase)
                || (description ?? string.Empty).Contains(searchText, StringComparison.CurrentCultureIgnoreCase)
                || m_Package.versions.primary.MatchesSearchText(searchText, SearchTextParams.DisplayName | SearchTextParams.TechnicalName | SearchTextParams.Author | SearchTextParams.SignatureOrgName))
                return true;

            return false;
        }

        /// <summary>
        /// Given a package of a specific version, find a list of samples in that package.
        /// </summary>
        /// <param name="packageName">The name of the package</param>
        /// <param name="packageVersion">The version of the package</param>
        /// <returns>A list of samples in the given package</returns>
        public static IEnumerable<Sample> FindByPackage(string packageName, string packageVersion)
        {
            if (string.IsNullOrEmpty(packageName))
                return Array.Empty<Sample>();

            // We read the registered packages rather than UpmCache so that callers always get fresh data.
            // UpmCache can lag behind registration, which is fine for the UI as long as it matches what the UI shows.
            var packageInfo = ServicesContainer.instance.Resolve<IClientProxy>().GetRegisteredPackageInfo(packageName);
            if (packageInfo != null && (packageInfo.version == packageVersion || string.IsNullOrEmpty(packageVersion)))
                return FindByPackage(packageInfo);
            return Array.Empty<Sample>();
        }

        /// <summary>
        /// Raised after files are imported into the project, but before the Asset Database refreshes.
        /// </summary>
        /// <remarks>
        /// Subscribe to this event to react to imported samples — for example, by importing dependent
        /// samples or packages — before the Asset Database refresh picks up the new files. The event
        /// fires once per call to <see cref="Import"/> with a list of <see cref="SampleImportEventData"/>
        /// describing each imported sample, regardless of how many samples were imported in that call.
        ///
        /// Subscribers are responsible for unsubscribing when they are no longer needed.
        /// </remarks>
        /// <example>
        /// <code>
        /// using System.Collections.Generic;
        /// using UnityEditor;
        /// using UnityEditor.PackageManager.UI;
        /// using UnityEngine;
        ///
        /// public static class SampleImportLogger
        /// {
        ///     [InitializeOnLoadMethod]
        ///     static void Subscribe()
        ///     {
        ///         Sample.OnBeforeImportFinish += OnSamplesImported;
        ///     }
        ///
        ///     static void OnSamplesImported(IReadOnlyList&lt;SampleImportEventData&gt; events)
        ///     {
        ///         foreach (var data in events)
        ///             Debug.Log($"Imported {data.sampleDisplayName} from {data.packageTechnicalName} to {data.newImportPath}");
        ///     }
        /// }
        /// </code>
        /// </example>
        /// <seealso cref="SampleImportEventData"/>
        /// <seealso cref="Import"/>
        [AutoStaticsCleanupOnCodeReload]
        public static event Action<IReadOnlyList<SampleImportEventData>> OnBeforeImportFinish;

        internal static void RaiseOnBeforeImportFinish(IReadOnlyList<SampleImportEventData> eventData)
        {
            var handler = OnBeforeImportFinish;
            if (handler == null)
                return;

            foreach (var subscriber in handler.GetInvocationList())
            {
                try
                {
                    ((Action<IReadOnlyList<SampleImportEventData>>)subscriber).Invoke(eventData);
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                }
            }
        }

        /// <summary>
        /// Imports the package sample into the `Assets` folder.
        /// </summary>
        /// <param name="options">
        /// <para>Custom import options. See <see cref="UnityEditor.PackageManager.UI.Sample.ImportOptions"/> for more information.</para>
        /// Note that <see cref="UnityEditor.PackageManager.UI.Sample.ImportOptions"/> are flag attributes,
        /// therefore you can set multiple import options using the `|` operator
        /// </param>
        /// <returns>Returns whether the import is successful</returns>
        public bool Import(ImportOptions options = ImportOptions.None)
        {
            return ServicesContainer.instance.Resolve<ISampleImporter>().Import(this, options);
        }

        internal class SampleModifier
        {
            public Sample SetPackage(Sample sample, Internal.IPackage package)
            {
                sample.m_Package = package;
                return sample;
            }
        }
    }
}
