// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Unity.ProjectAuditor.Editor.Core;
using Unity.Scripting.LifecycleManagement;
using UnityEditor.Scripting.ScriptCompilation;
using UnityEngine;
using UnityEngine.Networking;

namespace Unity.ProjectAuditor.Editor.Modules
{
    /// <summary>
    /// Holds the relevant contents of the "combined manifest" JSON files (one per Major.Minor editor line, e.g. "6000.1").
    /// </summary>
    public class PackageManifestDatabase
    {
        // Metadata package with one "<Major.Minor>.json" file per editor line, downloaded from the Unity registry.
        const string k_CombinedManifestsPackage = "com.unity.editor-manifests.combined";
        const string k_RegistryUrl = "https://packages.unity.com/";
        const string k_TarballUrl = "https://download.packages.unity.com/";
        const string k_CacheFolder = "Library/ProjectAuditor/EditorManifests";
        const string k_VersionFileName = "version.txt";
        const int k_RequestTimeoutSeconds = 15;
        // The tarball redirects once, to a CDN.
        const int k_RedirectLimit = 4;
        const int k_TarBlockSize = 512;
        static readonly Regex k_ManifestFilename = new Regex(@"^[0-9]+\.[0-9]+\.json$");

        internal struct PackageVersionInfo
        {
            public string Version;
            public string MinimumVersion;
            public string DeprecatedMessage;
            public bool RemovedOnProjectUpgrade;

            // Presence of a "deprecated" message marks the package as deprecated.
            public bool Deprecated => !string.IsNullOrEmpty(DeprecatedMessage);
        }

        internal class EditorVersionManifest
        {
            // Package name -> version info, taken from the latest patch (last entry in "versions").
            public Dictionary<string, PackageVersionInfo> Packages;

            // Union of every package name that appears in any patch's "removed" list.
            public List<string> RemovedPackages;
        }

        /// <summary>
        /// Package status at a given version.
        /// </summary>
        public enum PackageManifestStatus
        {
            /// <summary>
            /// The package is active.
            /// </summary>
            Active,
            /// <summary>
            /// The package has been deprecated.
            /// </summary>
            Deprecated,
            /// <summary>
            /// The package has been removed.
            /// </summary>
            Removed
        }

        /// <summary>
        /// Package info at a given version.
        /// </summary>
        public class PackageManifestInfo
        {
            /// <summary>
            /// Package status.
            /// </summary>
            public PackageManifestStatus Status { get; internal set; }

            /// <summary>
            /// Package version.
            /// </summary>
            public string Version { get; internal set; }

            /// <summary>
            /// Package minimum version.
            /// </summary>
            public string MinimumVersion { get; internal set; }

            /// <summary>
            /// The deprecation message, if the package is deprecated. Null otherwise.
            /// </summary>
            public string DeprecatedMessage { get; internal set; }

            /// <summary>
            /// True if the package will be removed from the project automatically when the project is upgraded to this editor version.
            /// </summary>
            public bool RemovedOnProjectUpgrade { get; internal set; }
        }

#pragma warning disable CS0649
        [Serializable]
        private sealed class SerializedPackage
        {
            public string name;
            public string version;
            public string minimumVersion;
            public string deprecated;
            public bool removeOnProjectUpgrade;
        }

        [Serializable]
        private sealed class SerializedManifest
        {
            public string version;
            public SerializedPackage[] packages;
            public string[] removed;
        }

        // Overrides apply to the whole editor version line (not to a specific patch), and can name
        // packages that never appear in any patch's "packages" list.
        [Serializable]
        private sealed class SerializedOverride
        {
            public string name;
            public string deprecated;
        }

        [Serializable]
        private sealed class SerializedFile
        {
            public string editorVersionPrefix;
            public SerializedManifest[] manifests;
            public SerializedOverride[] overrides;
        }
#pragma warning restore CS0649

        // keyed by Major.Minor ("6000.1"), matching ObsoleteLibrary.UnityVersions
        readonly Dictionary<string, EditorVersionManifest> m_Manifests = new Dictionary<string, EditorVersionManifest>();

        [NoAutoStaticsCleanup] // Lazy cache; the parsed data doesn't change during script-only reloads, so keep it across audits and code reloads.
        static PackageManifestDatabase s_Instance;

        /// <summary>
        /// Loads on first use, yielding while the manifests are downloaded.
        /// </summary>
        internal static IEnumerator LoadInstance(Action<PackageManifestDatabase> onComplete)
        {
            if (s_Instance != null)
            {
                onComplete.Invoke(s_Instance);
                yield break;
            }

            var database = new PackageManifestDatabase();
            var load = database.Load();
            while (load.MoveNext())
                yield return load.Current;

            // An empty database (e.g. offline with no cache) isn't kept, so the next audit tries again.
            if (database.m_Manifests.Count > 0)
                s_Instance = database;

            onComplete.Invoke(database);
        }

        internal PackageManifestDatabase()
        {
        }

        internal IEnumerator Load()
        {
            var manifestsFolder = k_CacheFolder;

            var refresh = RefreshCache(manifestsFolder);
            while (refresh.MoveNext())
                yield return refresh.Current;

            if (!Directory.Exists(manifestsFolder))
                yield break;

            // Only load manifests for versions we might report upgrade issues for; there's no need to
            // parse data for versions ObsoleteLibrary has already filtered out.
            foreach (var editorVersionPrefix in ObsoleteLibrary.UnityVersions)
            {
                var filename = Path.Combine(manifestsFolder, editorVersionPrefix + ".json");
                if (!File.Exists(filename))
                    continue;

                try
                {
                    Parse(File.ReadAllText(filename));
                }
                catch (Exception e)
                {
                    Debug.LogWarning("Project Auditor: could not read the package manifest '" + filename + "': " + e.Message);
                }
            }
        }

        // Downloads the latest package when the cached copy is out of date. Offline or on failure the cached copy is used.
        static IEnumerator RefreshCache(string folder)
        {
            // No network calls in CI
            if (Application.isTestRun)
                yield break;

            byte[] metadata = null;
            var fetchMetadata = Download(k_RegistryUrl + k_CombinedManifestsPackage, data => metadata = data);
            while (fetchMetadata.MoveNext())
                yield return fetchMetadata.Current;

            if (!TryParseLatest(metadata, out var latestVersion, out var shasum))
                yield break;

            if (IsCached(folder, latestVersion))
                yield break;

            byte[] tarball = null;
            var fetchTarball = Download(
                k_TarballUrl + k_CombinedManifestsPackage + "/-/" + k_CombinedManifestsPackage + "-" + latestVersion + ".tgz",
                data => tarball = data);
            while (fetchTarball.MoveNext())
                yield return fetchTarball.Current;

            if (tarball == null)
                yield break;

            if (!string.Equals(ComputeSha1(tarball), shasum, StringComparison.OrdinalIgnoreCase))
            {
                Debug.LogWarning("Project Auditor: the downloaded editor package manifests do not match the registry checksum and were ignored.");
                yield break;
            }

            UpdateCache(folder, latestVersion, tarball);
        }

        // Reads the latest version and the SHA-1 of its tarball from the registry metadata.
        static bool TryParseLatest(byte[] metadata, out string version, out string shasum)
        {
            version = null;
            shasum = null;
            if (metadata == null)
                return false;

            var text = Encoding.UTF8.GetString(metadata);
            var versionMatch = Regex.Match(text, "\"dist-tags\"\\s*:\\s*\\{[^}]*\"latest\"\\s*:\\s*\"([0-9A-Za-z.+-]+)\"");
            if (!versionMatch.Success)
                return false;

            version = versionMatch.Groups[1].Value;

            var escapedVersion = Regex.Escape(version);
            var shasumMatch = Regex.Match(
                text,
                $"\"shasum\"\\s*:\\s*\"([0-9A-Fa-f]{{40}})\"[^}}]*\"tarball\"\\s*:\\s*\"[^\"]*-{escapedVersion}\\.tgz\"|" +
                $"\"tarball\"\\s*:\\s*\"[^\"]*-{escapedVersion}\\.tgz\"[^}}]*\"shasum\"\\s*:\\s*\"([0-9A-Fa-f]{{40}})\"");
            if (!shasumMatch.Success)
            {
                Debug.LogWarning("Project Auditor: the registry metadata for the editor package manifests has no checksum, so the update was skipped.");
                return false;
            }

            shasum = shasumMatch.Groups[1].Success ? shasumMatch.Groups[1].Value : shasumMatch.Groups[2].Value;
            return true;
        }

        static string ComputeSha1(byte[] data)
        {
            using (var sha1 = SHA1.Create())
                return BitConverter.ToString(sha1.ComputeHash(data)).Replace("-", string.Empty);
        }

        static bool IsCached(string folder, string version)
        {
            var versionFile = Path.Combine(folder, k_VersionFileName);
            return File.Exists(versionFile) && File.ReadAllText(versionFile) == version;
        }

        static void UpdateCache(string folder, string version, byte[] tarball)
        {
            var tempFolder = folder + ".tmp";
            var backupFolder = folder + ".old";

            try
            {
                if (Directory.Exists(tempFolder))
                    Directory.Delete(tempFolder, true);
                Directory.CreateDirectory(tempFolder);

                if (ExtractJsonFiles(tarball, tempFolder) == 0)
                    throw new InvalidDataException("the archive contains no manifests");
                File.WriteAllText(Path.Combine(tempFolder, k_VersionFileName), version);

                // The old cache is only replaced once the new one is complete.
                if (Directory.Exists(backupFolder))
                    Directory.Delete(backupFolder, true);
                if (Directory.Exists(folder))
                    Directory.Move(folder, backupFolder);
                Directory.Move(tempFolder, folder);
            }
            catch (Exception e)
            {
                Debug.LogWarning("Project Auditor: could not update the editor package manifests: " + e.Message);
            }
            finally
            {
                // A failed swap leaves the cache folder missing, so the backup becomes the cache again.
                if (!Directory.Exists(folder) && Directory.Exists(backupFolder))
                    Directory.Move(backupFolder, folder);
                if (Directory.Exists(backupFolder))
                    Directory.Delete(backupFolder, true);
                if (Directory.Exists(tempFolder))
                    Directory.Delete(tempFolder, true);
            }
        }

        // Reports null when the request fails.
        static IEnumerator Download(string url, Action<byte[]> onCompleted)
        {
            using (var request = UnityWebRequest.Get(url))
            {
                request.timeout = k_RequestTimeoutSeconds;
                request.redirectLimit = k_RedirectLimit;
                var operation = request.SendWebRequest();
                while (!operation.isDone)
                    yield return new WaitForEndOfFrame();

                onCompleted(request.result == UnityWebRequest.Result.Success ? request.downloadHandler.data : null);
            }
        }

        // Writes the top-level "package/<name>.json" entries of a .tgz into the folder. Other entries are ignored.
        // Throws if the archive is malformed or contains a manifest that can't be parsed.
        static int ExtractJsonFiles(byte[] tarball, string folder)
        {
            using (var gzip = new GZipStream(new MemoryStream(tarball), CompressionMode.Decompress))
            using (var tar = new MemoryStream())
            {
                gzip.CopyTo(tar);
                var data = tar.GetBuffer();
                long length = tar.Length;
                var count = 0;

                long header = 0;
                while (header + k_TarBlockSize <= length && data[header] != 0)
                {
                    var name = Encoding.ASCII.GetString(data, (int)header, 100).TrimEnd('\0');
                    var size = Convert.ToInt64(Encoding.ASCII.GetString(data, (int)header + 124, 11).Trim('\0', ' '), 8);
                    var isFile = data[header + 156] == '0' || data[header + 156] == 0;
                    var contents = header + k_TarBlockSize;
                    if (size < 0 || size > length - contents)
                        throw new InvalidDataException("the archive is truncated");

                    if (isFile && name.StartsWith("package/"))
                    {
                        // Only the "<Major.Minor>.json" manifests; package.json and other files are skipped.
                        var filename = name.Substring("package/".Length);
                        if (k_ManifestFilename.IsMatch(filename))
                        {
                            var json = Encoding.UTF8.GetString(data, (int)contents, (int)size);
                            if (!IsValidManifest(json))
                                throw new InvalidDataException("'" + filename + "' is not a valid manifest");

                            File.WriteAllText(Path.Combine(folder, filename), json);
                            ++count;
                        }
                    }

                    header = contents + (size + k_TarBlockSize - 1) / k_TarBlockSize * k_TarBlockSize;
                }

                return count;
            }
        }

        static bool IsValidManifest(string json)
        {
            try
            {
                var file = JsonUtility.FromJson<SerializedFile>(json);
                return file != null && !string.IsNullOrEmpty(file.editorVersionPrefix) && file.manifests != null;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        internal void Parse(string json)
        {
            if (string.IsNullOrEmpty(json))
                return;

            var file = JsonUtility.FromJson<SerializedFile>(json);
            if (file == null || string.IsNullOrEmpty(file.editorVersionPrefix) || file.manifests == null)
                return;

            // Only store data for versions in ObsoleteLibrary.UnityVersions (already filtered to
            // versions newer than the running editor).
            if (Array.IndexOf(ObsoleteLibrary.UnityVersions, file.editorVersionPrefix) < 0)
                return;

            var manifest = new EditorVersionManifest
            {
                Packages = new Dictionary<string, PackageVersionInfo>(),
                RemovedPackages = new List<string>()
            };

            // Each patch manifest is a delta: the base patch lists the full package set and every later
            // patch lists only the packages that changed. Replay them in ascending patch order (later
            // patch wins) to reconstruct the effective latest state.
            var orderedManifests = new List<SerializedManifest>(file.manifests);
            orderedManifests.Sort((a, b) => CompareEditorVersions(a?.version, b?.version));

            foreach (var patchManifest in orderedManifests)
            {
                if (patchManifest == null)
                    continue;

                if (patchManifest.packages != null)
                {
                    foreach (var package in patchManifest.packages)
                    {
                        if (package == null || string.IsNullOrEmpty(package.name))
                            continue;

                        // Delta entries can be partial (only the changed field is present), so merge into the accumulated record.
                        manifest.Packages.TryGetValue(package.name, out var info);

                        if (!string.IsNullOrEmpty(package.version))
                            info.Version = package.version;
                        if (!string.IsNullOrEmpty(package.minimumVersion))
                            info.MinimumVersion = package.minimumVersion;
                        if (!string.IsNullOrEmpty(package.deprecated))
                            info.DeprecatedMessage = package.deprecated;
                        if (package.removeOnProjectUpgrade)
                            info.RemovedOnProjectUpgrade = true;

                        manifest.Packages[package.name] = info;
                    }
                }

                // "removed" entries appear only in the exact patch a package was removed in. Drop the
                // package from the effective set and record it in the per-version removed list.
                if (patchManifest.removed != null)
                {
                    foreach (var removedName in patchManifest.removed)
                    {
                        if (string.IsNullOrEmpty(removedName))
                            continue;

                        manifest.Packages.Remove(removedName);

                        if (!manifest.RemovedPackages.Contains(removedName))
                            manifest.RemovedPackages.Add(removedName);
                    }
                }
            }

            // Overrides apply on top of the merged patch data, and can deprecate packages that never
            // appear in any patch's "packages" list (e.g. packages removed from discovery entirely).
            if (file.overrides != null)
            {
                foreach (var over in file.overrides)
                {
                    if (over == null || string.IsNullOrEmpty(over.name) || string.IsNullOrEmpty(over.deprecated))
                        continue;

                    if (manifest.RemovedPackages.Contains(over.name))
                        continue;

                    manifest.Packages.TryGetValue(over.name, out var info);
                    info.DeprecatedMessage = over.deprecated;
                    manifest.Packages[over.name] = info;
                }
            }

            m_Manifests[file.editorVersionPrefix] = manifest;
        }

        // Compares Unity editor version strings, e.g. "6000.1.17f1" vs "6000.1.8f1".
        // Utility.CompareVersions targets package SemVer and doesn't understand the "17f1" patch suffix.
        static int CompareEditorVersions(string lhs, string rhs)
        {
            UnityVersion.TryParse(lhs, out var left);
            UnityVersion.TryParse(rhs, out var right);
            return (left ?? default).CompareTo(right ?? default);
        }

        /// <summary>
        /// Queries the package version database.
        /// </summary>
        /// <param name="editorVersionPrefix">The Unity version to query. Usually a future version, to detect what will change during an upgrade.</param>
        /// <param name="packageName">The package to query.</param>
        /// <param name="manifest">The information about the package in the desired version.</param>
        /// <returns>Returns true if the database contains information about the supplied package.</returns>
        public bool TryGetManifestInfo(string editorVersionPrefix, string packageName, out PackageManifestInfo manifest)
        {
            if (!m_Manifests.TryGetValue(editorVersionPrefix, out var versionManifest))
            {
                manifest = null;
                return false;
            }

            if (versionManifest.RemovedPackages.Contains(packageName))
            {
                manifest = new PackageManifestInfo { Status = PackageManifestStatus.Removed };
                return true;
            }
            else if (versionManifest.Packages.TryGetValue(packageName, out var info))
            {
                manifest = new PackageManifestInfo();

                if (info.Deprecated)
                    manifest.Status = PackageManifestStatus.Deprecated;
                else
                    manifest.Status = PackageManifestStatus.Active;

                manifest.Version = info.Version;
                manifest.MinimumVersion = info.MinimumVersion;
                manifest.DeprecatedMessage = info.DeprecatedMessage;
                manifest.RemovedOnProjectUpgrade = info.RemovedOnProjectUpgrade;
                return true;
            }
            else
            {
                manifest = null;
                return false;
            }
        }
    }
}
