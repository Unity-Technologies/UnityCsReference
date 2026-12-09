// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;

namespace Unity.Localization.Editor;

/// <summary>
/// Provides editor access to the active localization settings for the project.
/// </summary>
/// <remarks>
/// The active settings are stored as an <see cref="EditorBuildSettings"/> config object and included in
/// player builds. Use <see cref="ActiveSettings"/> to read or assign them, and <see cref="CollectionsChanged"/>
/// to react to the project's <see cref="ResourceTableCollection"/> assets and their contents changing.
/// </remarks>
public static partial class LocalizationEditorSettings
{
    /// <summary>
    /// Occurs when the project's table collections change.
    /// </summary>
    /// <remarks>
    /// Raised after a <see cref="ResourceTableCollection"/> is created, imported, or deleted, and after an edit that
    /// windows other than the one making it need to see, such as renaming a key or changing its metadata. Editor UI
    /// listens to this to refresh itself.
    /// </remarks>
    // Re-subscribed on every code load by AssetProviderEditors.Initialize(). Cleared only on code reload, not on
    // play mode transitions: otherwise entering or exiting play mode without a domain reload drops that subscription
    // (and those of open windows) without anything re-subscribing, leaving the collection scan cache stale.
    [AutoStaticsCleanupOnCodeReload] // holds subscriber delegates
    [IgnoreForUAL0015("Event re-subscribed on every code load by AssetProviderEditors.Initialize()")]
    public static event Action CollectionsChanged;

    /// <summary>
    /// Occurs when the set of available locales in the project changes.
    /// </summary>
    /// <remarks>
    /// Raised after a <see cref="Locale"/> is added to, removed from, enabled in, disabled in, or reordered in the
    /// active <see cref="LocalizationSettings"/> through the editor, so editor UI can refresh. Locales that code adds
    /// to the settings directly do not raise it.
    /// </remarks>
    [AutoStaticsCleanup] // holds subscriber delegates
    [IgnoreForUAL0015("Event whose subscribers re-register through their own lifecycle after a code reload")]
    public static event Action LocalesChanged;

    /// <summary>
    /// Raises the <see cref="CollectionsChanged"/> event.
    /// </summary>
    /// <remarks>
    /// Call this after creating or editing a <see cref="ResourceTableCollection"/> in code so open windows update.
    /// </remarks>
    internal static void RaiseCollectionsChanged() => CollectionsChanged?.Invoke();

    /// <summary>
    /// Raises the <see cref="LocalesChanged"/> event.
    /// </summary>
    internal static void RaiseLocalesChanged() => LocalesChanged?.Invoke();

    /// <summary>
    /// Creates a table collection with one table for each available locale.
    /// </summary>
    /// <remarks>
    /// Creates a folder named <paramref name="collectionName"/> inside <paramref name="parentFolder"/> that holds the
    /// <see cref="ResourceTableCollection"/> asset, its <see cref="SharedTableData"/> asset, and a
    /// <see cref="ResourceTable"/> asset for each locale in the <see cref="LocalizationSettings.AvailableLocales"/> of
    /// <see cref="ActiveSettings"/>. A numeric suffix is added to any name that is already taken, so read the name back
    /// from the returned collection. A collection inside a Resources folder uses the Resources content source;
    /// otherwise it uses the content source that the Project Settings choose. The collection is registered with that
    /// source and saved. The call does nothing and returns <see langword="null"/> when the project has no
    /// <see cref="ActiveSettings"/> or those settings have no locale.
    /// </remarks>
    /// <param name="parentFolder">The project-relative path of an existing folder, for example <c>Assets/Localization</c>.</param>
    /// <param name="collectionName">The name of the collection and of the folder that holds it.</param>
    /// <returns>
    /// The new <see cref="ResourceTableCollection"/>, or <see langword="null"/> when it could not be created.
    /// </returns>
    /// <example>
    /// Creates a collection in the Assets/Localization folder and adds a key to it.
    /// <code source="../../../../Modules/LocalizationRuntimeEditor/Tests/UTFTests/Editor/Localization.Samples/CreateCollectionExample.cs"/>
    /// </example>
    /// <seealso cref="ActiveSettings"/>
    /// <seealso cref="AddTable"/>
    /// <seealso cref="CreateStringEntry"/>
    public static ResourceTableCollection CreateCollection(string parentFolder, string collectionName)
        => LocalizationTableAuthoring.CreateCollection(parentFolder, collectionName);

    /// <summary>
    /// Adds a table for a locale to a collection, or returns the collection's existing table for that locale.
    /// </summary>
    /// <remarks>
    /// Creates the per-locale <see cref="ResourceTable"/> as a separate asset in the collection's folder, registers the
    /// collection with its content source, and saves. When the collection already has a table for the locale, that
    /// table is returned unchanged. The locale is normally one of the project's
    /// <see cref="LocalizationSettings.AvailableLocales"/>.
    /// </remarks>
    /// <param name="collection">The collection to add the table to.</param>
    /// <param name="locale">The locale the table targets.</param>
    /// <returns>
    /// The new or existing <see cref="ResourceTable"/>, or <see langword="null"/> when the collection or locale is
    /// <see langword="null"/>, or the collection has no shared data.
    /// </returns>
    /// <seealso cref="CreateStringEntry"/>
    /// <seealso cref="ResourceTableCollection"/>
    public static ResourceTable AddTable(ResourceTableCollection collection, Locale locale)
        => LocalizationTableAuthoring.EnsureLocaleTable(collection, locale);

    /// <summary>
    /// Adds a string key to a collection across every one of its locale tables.
    /// </summary>
    /// <remarks>
    /// Registers the key in the collection's <see cref="SharedTableData"/> and adds an empty <see cref="StringEntry"/>
    /// for it to each table, then saves. Checking the key text for empty or duplicate names is the caller's job; an
    /// empty key adds nothing and returns zero.
    /// </remarks>
    /// <param name="collection">The collection to add the key to.</param>
    /// <param name="key">The key text.</param>
    /// <returns>The new key's stable id, or zero when the collection has no shared data or the key is empty.</returns>
    /// <seealso cref="AddTable"/>
    /// <seealso cref="ResourceTableCollection"/>
    public static long CreateStringEntry(ResourceTableCollection collection, string key)
        => LocalizationTableAuthoring.CreateStringEntry(collection, key);

    /// <summary>
    /// Gets every table collection in the project.
    /// </summary>
    /// <remarks>
    /// Finds the <see cref="ResourceTableCollection"/> assets with the asset database. The list is a snapshot, so call
    /// this again after <see cref="CollectionsChanged"/> is raised.
    /// </remarks>
    /// <returns>A read-only list of the project's table collections. The list is empty when there are none.</returns>
    /// <example>
    /// Logs the name and table count of every collection.
    /// <code source="../Tests/UTFTests/Editor/Localization.Samples/GetCollectionsExample.cs"/>
    /// </example>
    /// <seealso cref="GetCollection"/>
    /// <seealso cref="ResourceTableCollection"/>
    public static IReadOnlyList<ResourceTableCollection> GetCollections()
    {
        var result = new List<ResourceTableCollection>();
        foreach (var collection in AssetProviderEditors.FindAllCollections())
        {
            if (collection != null)
                result.Add(collection);
        }
        return result.AsReadOnly();
    }

    /// <summary>
    /// Gets the table collection that a table reference points to.
    /// </summary>
    /// <remarks>
    /// A reference made from a name matches <see cref="ResourceTableCollection.TableCollectionName"/>. A reference made
    /// from a GUID matches <see cref="SharedTableData.TableCollectionNameGuid"/> of the collection's shared data.
    /// </remarks>
    /// <param name="tableReference">The name or GUID of the collection to find.</param>
    /// <returns>
    /// The matching collection, or <see langword="null"/> when the reference is empty or no collection matches.
    /// </returns>
    /// <example>
    /// Finds a collection by name and reads its French table.
    /// <code source="../Tests/UTFTests/Editor/Localization.Samples/GetCollectionExample.cs"/>
    /// </example>
    /// <seealso cref="GetCollections"/>
    /// <seealso cref="TableReference"/>
    public static ResourceTableCollection GetCollection(TableReference tableReference)
    {
        if (tableReference.IsEmpty)
            return null;

        var byGuid = tableReference.ReferenceType == TableReference.Type.Guid;
        foreach (var collection in AssetProviderEditors.FindAllCollections())
        {
            if (collection == null)
                continue;

            var matches = byGuid
                ? collection.SharedData != null
                    && collection.SharedData.TableCollectionNameGuid == tableReference.TableCollectionNameGuid
                : collection.TableCollectionName == tableReference.TableCollectionName;
            if (matches)
                return collection;
        }
        return null;
    }

    [InitializeOnLoadMethod]
    static void Initialize()
    {
        RegisterActiveSettings();
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        AssemblyReloadEvents.beforeAssemblyReload += FileTablePlaymodeGenerator.ClearAndRelease;
        // A collection or table added since the last scan is not in the edit mode source map yet.
        CollectionsChanged += OnCollectionsChanged;

        // The reload that enters Play Mode runs before isPlaying is set, and it dropped the providers' editor state.
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            FileTablePlaymodeGenerator.PrepareForPlayMode();
        else
            FileTablePlaymodeGenerator.PrepareForEditMode();
    }

    [AutoStaticsCleanup] // a queued delayCall does not survive the reload that would clear this
    static bool s_EditModeRefreshQueued;

    internal static bool IsEditModeRefreshQueued => s_EditModeRefreshQueued;

    static void OnCollectionsChanged() => QueueEditModeTableRefresh();

    internal static void QueueEditModeTableRefresh()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || s_EditModeRefreshQueued)
            return;
        // Deferred so the collection cache another listener drops on this same event is rebuilt first, and so a burst
        // of imports refreshes once.
        s_EditModeRefreshQueued = true;
        EditorApplication.delayCall += RefreshEditModeTables;
    }

    static void RefreshEditModeTables()
    {
        s_EditModeRefreshQueued = false;
        if (!EditorApplication.isPlayingOrWillChangePlaymode)
            FileTablePlaymodeGenerator.PrepareForEditMode();
    }

    // Carried from ExitingEditMode to EnteredPlayMode; a domain reload in between clears it.
    [NoAutoStaticsCleanup]
    static string s_LocaleCodeBeforePlayMode;

    static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            if (s_LocaleCodeBeforePlayMode != null)
                LocalizationSettings.RefreshSubscribers(s_LocaleCodeBeforePlayMode);
            s_LocaleCodeBeforePlayMode = null;
            return;
        }

        if (state != PlayModeStateChange.ExitingEditMode && state != PlayModeStateChange.EnteredEditMode)
            return;
        var previousCode = LocalizationSettings.SelectedLocale?.Code;
        LocalizationSettings.ResetStaticsForPlayMode();
        VariantResolver.ResetStatics();
        Providers.FileTables.TableDataConverter.ResetStatics();
        RegisterActiveSettings();

        if (state == PlayModeStateChange.ExitingEditMode)
        {
            s_LocaleCodeBeforePlayMode = previousCode;
            FileTablePlaymodeGenerator.PrepareForPlayMode();
        }
        else
        {
            FileTablePlaymodeGenerator.ClearAndRelease();
            FileTablePlaymodeGenerator.PrepareForEditMode();
            LocalizationSettings.RefreshSubscribers(previousCode);
        }
    }

    static void RegisterActiveSettings()
    {
        LocalizationSettings.Instance = ActiveSettings;
    }

    /// <summary>
    /// Gets or sets the active localization settings for the project.
    /// </summary>
    /// <remarks>
    /// The value is persisted as an <see cref="EditorBuildSettings"/> config object and included in player builds.
    /// Setting it to <see langword="null"/> removes the config object. The settings must be saved as an asset first,
    /// for example with <see cref="AssetDatabase.CreateAsset"/>. Getting the value returns <see langword="null"/> when
    /// the project has no active settings.
    /// </remarks>
    /// <example>
    /// Creates a settings asset with two locales and makes it the active settings.
    /// <code source="../../../../Modules/LocalizationRuntimeEditor/Tests/UTFTests/Editor/Localization.Samples/ActiveSettingsExample.cs"/>
    /// </example>
    /// <seealso cref="CreateCollection"/>
    /// <seealso cref="LocalizationSettings"/>
    public static LocalizationSettings ActiveSettings
    {
        get
        {
            EditorBuildSettings.TryGetConfigObject(LocalizationSettings.ConfigName, out LocalizationSettings settings);
            return settings;
        }
        set
        {
            if (value == null)
                EditorBuildSettings.RemoveConfigObject(LocalizationSettings.ConfigName);
            else
                EditorBuildSettings.AddConfigObject(LocalizationSettings.ConfigName, value, true);
            LocalizationSettings.Instance = value;
            LanguageToolbar.Refresh();
            if (!EditorApplication.isPlayingOrWillChangePlaymode)
            {
                FileTablePlaymodeGenerator.PrepareForEditMode();
                LocalizationSettings.RefreshSubscribers(null);
                RaiseLocalesChanged();
            }
        }
    }
}
