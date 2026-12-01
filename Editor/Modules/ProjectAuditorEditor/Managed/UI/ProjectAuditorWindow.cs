// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Unity.ProjectAuditor.Editor.UI.Framework;
using Unity.ProjectAuditor.Editor.Modules;
using Unity.ProjectAuditor.Editor.AssemblyUtils;
using Unity.ProjectAuditor.Editor.Core;
using Unity.ProjectAuditor.Editor.Utils;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;

using TreeViewState = UnityEditor.IMGUI.Controls.TreeViewState<int>;

namespace Unity.ProjectAuditor.Editor.UI
{
    internal partial class ProjectAuditorWindow : EditorWindow, IHasCustomMenu, IIssueFilter
    {
        internal enum AnalysisState
        {
            Initializing,
            Initialized,
            InProgress,
            Completed,
            Valid
        }

        static string[] NicifiedAreaNames
        {
            get
            {
                if (s_NicifiedAreaNames == null)
                    s_NicifiedAreaNames = Array.ConvertAll(AreasExtensions.AlphabeticalAreas, (a) => a.ToFrontendString());
                return s_NicifiedAreaNames;
            }
        }

        [NoAutoStaticsCleanup]
        static string[] s_NicifiedAreaNames;

        [AutoStaticsCleanupOnCodeReload]
        static ProjectAuditorWindow s_Instance;

        public static ProjectAuditorWindow Instance
        {
            get
            {
                if (s_Instance == null)
                    s_Instance = ShowWindow();
                return s_Instance;
            }
        }

        internal ProjectAuditor m_ProjectAuditor;
        IProgress m_Progress;
        bool m_ShouldRefresh;
        AnalyticsReporter.Analytic m_AnalyzeButtonAnalytic;
        AnalyticsReporter.Analytic m_LoadButtonAnalytic;

        // UI
        TreeViewSelection m_AreaSelection;
        TreeViewSelection m_AssemblySelection;

        Draw2D m_Draw2D;

        internal Draw2D Draw2D => m_Draw2D ??= new Draw2D(ProjectAuditor.s_DataPath + "/Shaders/ProjectAuditor.shader");

        Areas m_SelectedAreas;

        // Serialized fields
        [SerializeField] string m_AreaSelectionSummary;
        [SerializeField] string[] m_AssemblyNames;
        [SerializeField] internal string m_AssemblySelectionSummary;
        [SerializeField] internal Report m_Report;
        [SerializeField] internal AnalysisState m_AnalysisState = AnalysisState.Initializing;
        [SerializeField] ViewStates m_ViewStates = new ViewStates();
        [SerializeField] internal ViewManager m_ViewManager;

        const string k_ReportAutoSaveFilename = "projectauditor-report-autosave.projectauditor";

        // The navigation tree shown in the view selection tree view.
        // Rebuilt from code in OnEnable, so it doesn't need to be serialized.
        private Page[] m_Pages = GetDefaultPages();

        AnalysisView activeView => m_ViewManager.GetActiveView();

        [SerializeField] TreeViewState m_ViewSelectionTreeState;
        ViewSelectionTreeView m_ViewSelectionTreeView;

        [SerializeField] bool m_IsNonAnalyzedViewSelected;
        [SerializeField] bool m_IsPendingAnalysisViewSelected;
        [SerializeField] PageId m_SelectedNonAnalyzedPageId;

        // True when the Home page (preferences / Start Analysis) is shown; otherwise the normal
        // analysis panels are shown. Defaults to Home on open.
        [SerializeField] internal bool m_ShowHomePage = true;
        [SerializeField] HomePage m_HomePage = new HomePage();

        // The page currently shown, and the extra issue filter it applies to the active view. Both are
        // derived from the page tree (built in code), so they're not serialized.
        internal Page m_CurrentPage;
        Func<ReportItem, bool> m_CurrentPageIssueFilter;

        Vector2 m_ContentScrollPos;
        Rect m_ContentViewport;

        internal static Page[] GetDefaultPages()
        {
            // A category-backed leaf page. Its display name matches the registered view's DisplayName.
            Page Leaf(string name, IssueCategory category) =>
                new Page { name = name, category = category };

            Page[] pages =
            [
                new Page
                {
                    id = PageId.Home,
                    name = "Home",
                    isHome = true
                },
                new Page
                {
                    id = PageId.Optimization,
                    name = "Optimization",
                    category = IssueCategory.OptimizationSummary,
                    children =
                    [
                        new Page
                        {
                            id = PageId.Code,
                            name = "Code",
                            category = IssueCategory.Code,
                            children =
                            [
                                Leaf("Assemblies", IssueCategory.Assembly),
                                Leaf("Precompiled Assemblies", IssueCategory.PrecompiledAssembly),
                                Leaf("Compiler Messages", IssueCategory.CodeCompilerMessage),
                                Leaf("Obsolete API", IssueCategory.ObsoleteAPI),
                            ]
                        },
                        new Page
                        {
                            id = PageId.Assets,
                            name = "Assets",
                            category = IssueCategory.AssetIssue,
                            children =
                            [
                                Leaf("Textures", IssueCategory.Texture),
                                Leaf("Sprite Atlases", IssueCategory.SpriteAtlas),
                                Leaf("Meshes", IssueCategory.Mesh),
                                Leaf("Audio Clips", IssueCategory.AudioClip),
                                Leaf("Animator Controllers", IssueCategory.AnimatorController),
                                Leaf("Animation Clips", IssueCategory.AnimationClip),
                                Leaf("Avatars", IssueCategory.Avatar),
                                Leaf("Avatar Masks", IssueCategory.AvatarMask),
                            ]
                        },
                        new Page
                        {
                            id = PageId.Shaders,
                            name = "Shaders",
                            category = IssueCategory.Shader,
                            children =
                            [
                                Leaf("Shader Variants", IssueCategory.ShaderVariant),
                                /*Leaf("Compute Shader Variants", IssueCategory.ComputeShaderVariant),*/
                                Leaf("Compiler Messages", IssueCategory.ShaderCompilerMessage),
                                Leaf("Materials", IssueCategory.Material),
                            ]
                        },
                        new Page
                        {
                            id = PageId.GameObjects,
                            name = "Game Objects",
                            category = IssueCategory.GameObject,
                            children =
                            [
                                Leaf("Mesh Colliders", IssueCategory.MeshCollider),
                            ]
                        },
                        new Page
                        {
                            id = PageId.ProjectSettings,
                            name = "Project Settings",
                            category = IssueCategory.ProjectSetting,
                            children = [Leaf("Packages", IssueCategory.Package)]
                        },
                        new Page
                        {
                            id = PageId.Build,
                            name = "Build",
                            category = IssueCategory.BuildSummary,
                        },
                    ]
                },
                new Page
                {
                    id = PageId.Upgrade,
                    name = "Upgrade",
                    category = IssueCategory.UpgradeSummary,
                    children =
                    [
                        new Page
                        {
                            id = PageId.Code,
                            name = "Code",
                            category = IssueCategory.Code
                        },
                        new Page
                        {
                            id = PageId.Assets,
                            name = "Assets",
                            category = IssueCategory.AssetIssue
                        },
                        new Page
                        {
                            id = PageId.GameObjects,
                            name = "Game Objects",
                            category = IssueCategory.GameObject
                        },
                        new Page
                        {
                            id = PageId.ProjectSettings,
                            name = "Project Settings",
                            category = IssueCategory.ProjectSetting
                        },
                    ]
                },
                new Page
                {
                    id = PageId.MigrationToURP,
                    name = "Migrate to URP",
                    category = IssueCategory.MigrateToURPSummary,
                    children =
                    [
                        new Page
                        {
                            id = PageId.Code,
                            name = "Code",
                            category = IssueCategory.Code
                        },
                        new Page
                        {
                            id = PageId.Assets,
                            name = "Assets",
                            category = IssueCategory.AssetIssue
                        },
                        new Page
                        {
                            id = PageId.GameObjects,
                            name = "Game Objects",
                            category = IssueCategory.GameObject
                        },
                        new Page
                        {
                            id = PageId.ProjectSettings,
                            name = "Project Settings",
                            category = IssueCategory.ProjectSetting
                        },
                    ]
                },
                new Page
                {
                    id = PageId.MigrationToCoreCLR,
                    name = "Migrate to CoreCLR",
                    category = IssueCategory.MigrateToCoreCLRSummary,
                    children =
                    [
                        new Page
                        {
                            id = PageId.Code,
                            name = "Code",
                            category = IssueCategory.Code
                        }
                    ]
                },
            ];

            // Apply page filters.
            ApplyGroupFilter(pages, PageId.Optimization, issue => !issue.IsIssue() || issue.Id.GetDescriptor().HasAnyAreas(~AreasExtensions.AllUpgradeAreas));
            ApplyGroupFilter(pages, PageId.Upgrade, issue => issue.HasAnyAreas(Areas.Upgrade));
            ApplyGroupFilter(pages, PageId.MigrationToURP, issue => issue.HasAnyAreas(Areas.MigrationToURP));
            ApplyGroupFilter(pages, PageId.MigrationToCoreCLR, issue => issue.HasAnyAreas(Areas.MigrationToCoreCLR));

            // Upgrade pages additionally offer a target-version selector in the Filters panel.
            ApplyGroupDrawFilters(pages, PageId.Upgrade, DiagnosticView.DrawUpgradeTargetVersionFilter);

            return pages;
        }

        // Sets issueFilter on the page with the given id and all of its descendants.
        static void ApplyGroupFilter(Page[] pages, PageId groupId, Func<ReportItem, bool> filter)
        {
            var group = FindPage(pages, p => p.id == groupId);
            if (group != null)
                ForEachInSubtree(group, page => page.issueFilter = filter);
        }

        // Sets drawFilters on the page with the given id and all of its descendants.
        static void ApplyGroupDrawFilters(Page[] pages, PageId groupId, Action<ViewStates> drawFilters)
        {
            var group = FindPage(pages, p => p.id == groupId);
            if (group != null)
                ForEachInSubtree(group, page => page.drawFilters = drawFilters);
        }

        static void ForEachInSubtree(Page page, Action<Page> action)
        {
            action(page);

            if (page.children != null)
            {
                foreach (var child in page.children)
                    ForEachInSubtree(child, action);
            }
        }

        public bool Match(ReportItem issue)
        {
            // return false if the issue does not match one of these criteria:
            // - the current page's filter (e.g. the Optimization/Upgrade area split)
            // - assembly name, if applicable
            // - area
            // - is not muted, if enabled
            // - critical context, if enabled/applicable

            // The selected page can restrict which of its category's issues are shown, letting the same
            // view appear under more than one page with a different subset each.
            if (!MatchesPage(issue))
                return false;

            if (issue.Severity == Severity.Hidden)
                return false;

            var viewDesc = activeView.Desc;
            var matchAssembly = !viewDesc.ShowAssemblySelection ||
                m_AssemblySelection != null &&
                (m_AssemblySelection.Contains(viewDesc.GetAssemblyName(issue)) ||
                    m_AssemblySelection.ContainsGroup("All:All"));
            if (!matchAssembly)
                return false;

            var isDiagnostic = issue.IsIssue();
            if (!isDiagnostic)
                return true;

            // TODO: the rest of this logic is common to all diagnostic views. It should be moved to the AnalysisView
            if (activeView.IsDiagnostic()) // Only checking matching areas on views that support Area filtering
            {
                var matchArea = issue.Id.IsValid() && issue.Id.GetDescriptor().MatchesAnyAreas(m_SelectedAreas);
                if (!matchArea)
                    return false;
            }

            if (activeView.OnlyCriticalIssues() && !issue.IsMajorOrCritical())
                return false;
            if (activeView.OnlyPerfCriticalIssues() && !issue.IsPerformanceCritical())
                return false;
            if (activeView.OnlyFixableIssues() && issue.Id.GetDescriptor().Fixer == null)
                return false;
            if (!activeView.IncludeGeneratedSource() && issue.IsGeneratedSource())
                return false;

            return true;
        }

        internal bool MatchesPage(ReportItem issue)
        {
            return m_CurrentPageIssueFilter == null || m_CurrentPageIssueFilter(issue);
        }

        bool m_tryingFallback = false;

        void OnEnable()
        {
            ProjectAuditorSettings.instance.DiagnosticParams.RegisterParameters();
            ProjectAuditorSettings.instance.Save();

            SubscribeToNavigator();

            if (m_ProjectAuditor == null)
                m_ProjectAuditor = new ProjectAuditor();

            // The window's serialized state (including m_ShowHomePage) survives a full Editor restart
            // via the window layout, so on the first OnEnable of a new Editor session, force the Home
            // page rather than restoring whatever page was showing when the Editor was last closed.
            if (!SessionState.GetBool("ProjectAuditor.WindowSessionActive", false))
            {
                SessionState.SetBool("ProjectAuditor.WindowSessionActive", true);
                m_ShowHomePage = true;
            }

            // Throw away old version, if restored from serialized window state (these code paths skip the version checking we get during Report.Load)
            // e.g. after a code reload, or from a previous editor session via the window layout.
            if (m_Report != null && m_Report.ReportVersion != Report.k_CurrentVersion)
                m_Report = null;

            var currentState = m_AnalysisState;
            m_AnalysisState = AnalysisState.Initializing;
            m_Pages = GetDefaultPages();

            AnalyticsReporter.EnableAnalytics();

            UpdateAreaSelection();
            UpdateAssemblySelection();

            InitializeViews(ProjectAuditorSettings.instance.Rules, true);

            // are we reloading from a valid state?
            if (currentState == AnalysisState.Valid &&
                m_Report != null &&
                m_Report.IsValid())
            {
                m_ViewManager.OnAnalysisRestored(m_Report);
                m_AnalysisState = currentState;
            }
            else
            {
                if (m_tryingFallback == false)
                {
                    m_tryingFallback = true;
                    m_AnalysisState = AnalysisState.Initialized;

                    TryLoadAutosavedReport();
                }

                m_tryingFallback = false;
            }

            RefreshWindow();

            wantsMouseMove = true;
        }

        void InitializeViews(SeverityRules rules, bool reload)
        {
            var initialize = m_ViewManager == null || !reload;

            if (initialize)
            {
                // Every category that has a page in the navigation tree needs a view. Collected in
                // page-tree (display) order; the ViewManager keeps that order, so the first category
                // (the Optimization summary) is the default active view. A category can appear under
                // more than one page (e.g. Code under both Optimization and Upgrade), so deduplicate
                // to avoid creating redundant view instances for the same category.
                var supportedCategories = new List<IssueCategory>();
                var seenCategories = new HashSet<IssueCategory>();
                foreach (var page in m_Pages)
                {
                    foreach (var category in page.AllCategories)
                    {
                        if (seenCategories.Add(category))
                            supportedCategories.Add(category);
                    }
                }

                // The new views load their settings from EditorPrefs, so save the current ones first. UUM-156587
                m_ViewManager?.OnDisable();
                m_ViewManager = new ViewManager(supportedCategories);
            }

            m_ViewManager.OnActiveViewChanged += i =>
            {
                var viewDesc = m_ViewManager.GetView(i).Desc;
                AnalyticsReporter.SendEvent(
                    (AnalyticsReporter.UIButton)viewDesc.AnalyticsEventId,
                    AnalyticsReporter.BeginAnalytic());

                // Selecting any real analysis view means we are showing the normal panels, not the
                // Home page.
                m_ShowHomePage = false;
                m_IsNonAnalyzedViewSelected = false;
                m_IsPendingAnalysisViewSelected = false;

                m_ViewSelectionTreeView?.SelectItemByCategory(viewDesc.Category);
                m_ViewManager.GetView(i)?.MarkDirty();

                if (m_ViewManager.GetView(i) is SummaryView summaryView)
                    summaryView.ClearSelection();

                Repaint();
            };

            m_ViewManager.OnIgnoredIssuesVisibilityChanged += showIgnoredIssues =>
            {
                var analytic = AnalyticsReporter.BeginAnalytic();
                var payload = new Dictionary<string, string>
                {
                    ["selected"] = showIgnoredIssues ? "true" : "false"
                };
                AnalyticsReporter.SendEventWithKeyValues(
                    AnalyticsReporter.UIButton.ShowMuted,
                    analytic, payload);
            };

            m_ViewManager.OnSelectedIssuesIgnoreRequested = issues =>
            {
                var analytic = AnalyticsReporter.BeginAnalytic();

                AnalyticsReporter.SendEventWithSelectionSummary(AnalyticsReporter.UIButton.Mute,
                    analytic, issues);

                MarkSummaryViewsDirty();
                m_Report.NeedsSaving = true;
            };

            m_ViewManager.OnSelectedIssuesDisplayRequested = issues =>
            {
                var analytic = AnalyticsReporter.BeginAnalytic();

                AnalyticsReporter.SendEventWithSelectionSummary(
                    AnalyticsReporter.UIButton.Unmute, analytic, issues);

                MarkSummaryViewsDirty();
                m_Report.NeedsSaving = true;
            };

            m_ViewManager.OnSelectedIssuesQuickFixRequested = issues =>
            {
                MarkSummaryViewsDirty();
                m_Report.NeedsSaving = true;
            };

            m_ViewManager.OnAnalysisRequested += category =>
            {
                AuditCategories(GetAnalysisCategoriesFor(category));
                var page = FindPageForCategory(category);
                if (page != null)
                    OnSelectedNonAnalyzedPage(page);
                GUIUtility.ExitGUI();
            };

            m_ViewManager.OnViewExportCompleted += () =>
            {
                AnalyticsReporter.SendEvent(AnalyticsReporter.UIButton.Export,
                    AnalyticsReporter.BeginAnalytic());
            };

            m_ViewManager.Create(rules, m_ViewStates, null, this);

            InitializeViewSelection(!initialize);
        }

        // Finds the page with the given stable id anywhere in the navigation tree.
        Page FindPage(PageId id)
        {
            return FindPage(m_Pages, p => p.id == id);
        }

        // Finds the "tab" page (a direct child of a top-level page) whose subtree contains the category.
        Page FindPageForCategory(IssueCategory category)
        {
            foreach (var topLevel in m_Pages)
            {
                if (topLevel.children == null)
                    continue;
                foreach (var tab in topLevel.children)
                {
                    foreach (var cat in tab.AllCategories)
                    {
                        if (cat == category)
                            return tab;
                    }
                }
            }

            return null;
        }

        static Page FindPage(Page[] pages, Func<Page, bool> predicate)
        {
            foreach (var page in pages)
            {
                if (predicate(page))
                    return page;

                if (page.children != null)
                {
                    var found = FindPage(page.children, predicate);
                    if (found != null)
                        return found;
                }
            }

            return null;
        }

        // Marks every summary page's view dirty so its stats refresh (e.g. after muting/fixing issues).
        internal void MarkSummaryViewsDirty()
        {
            for (int i = 0; i < m_ViewManager.NumViews; i++)
            {
                if (m_ViewManager.GetView(i) is SummaryView summaryView)
                    summaryView.MarkDirty();
            }
        }

        void RefreshViewsAfterIssuesRemoved(Report report, IReadOnlyList<ReportItem> removedIssues)
        {
            m_ViewManager.ReloadIssues(report, removedIssues);
        }

        // Invoked whenever a module finishes during analysis. Updates the set of pending
        // modules/categories and refreshes the summary views. Crucially, if the user is currently
        // looking at a page whose data has just arrived (its module finished mid-analysis), it
        // re-evaluates that page so the populated view replaces the "analysis running" prompt
        // immediately, instead of only refreshing once the whole analysis completes. (UUM-144826)
        void HandleModuleCompleted(string moduleName)
        {
            m_ViewManager.PendingModuleNames.Remove(moduleName);

#pragma warning disable UAC2001 // Avoid Linq
            var remainingModules = m_ProjectAuditor.GetModules().Where(m => m_ViewManager.PendingModuleNames.Contains(m.Name));
            var remainingCategories = remainingModules.SelectMany(m => m.Categories).ToHashSet();
#pragma warning restore UAC2001
            m_ViewManager.PendingCategories = remainingCategories;

            MarkSummaryViewsDirty();

            // If a page is currently showing the "analysis running" prompt, re-check whether its
            // data has now arrived so it can switch to the populated view without waiting for the
            // entire analysis to finish.
            if (m_IsNonAnalyzedViewSelected)
            {
                var selectedPage = FindPage(m_SelectedNonAnalyzedPageId);
                if (selectedPage != null)
                {
                    OnSelectedNonAnalyzedPage(selectedPage);
                    Repaint();
                }
            }
        }

        // Navigate to the page for a category, preferring one in the same top-level group as the
        // currently shown page (so e.g. the Upgrade summary's "Go to Code" lands on Upgrade > Code).
        internal void GotoCategory(IssueCategory category)
        {
            var page = FindCategoryPageInCurrentGroup(category)
                ?? FindPage(m_Pages, p => !p.isHome && p.category == category);
            if (page == null)
                return;

            ShowPage(page);

            EvaluateAnalyzePrompt(page);

            m_ViewSelectionTreeView?.SelectPage(page);
        }

        Page FindCategoryPageInCurrentGroup(IssueCategory category)
        {
            var top = GetTopLevelPage(m_CurrentPage);
            if (top == null)
                return null;

            return FindPage(new[] { top }, p => !p.isHome && p.category == category);
        }

        // The top-level page (Home / Optimization / Upgrade) whose subtree contains the given page.
        Page GetTopLevelPage(Page page)
        {
            if (page == null)
                return null;

            foreach (var top in m_Pages)
            {
                if (FindPage(new[] { top }, p => ReferenceEquals(p, page)) != null)
                    return top;
            }

            return null;
        }

        // Shows the analyze prompt for a page when the category being viewed has no results yet.
        void OnSelectedNonAnalyzedPage(Page selectedPage)
        {
            
            var activeCategory = m_ViewManager.GetActiveView().Desc.Category;
            bool activePending = m_ViewManager.HasPendingCategory(activeCategory);

            bool activeHasData = (m_ViewManager.Report?.HasCategory(activeCategory) ?? false)
                || (activeCategory.IsPopulatedByPlayerBuild() && !activePending);

            if (activeHasData)
            {
                m_IsNonAnalyzedViewSelected = false;
                m_IsPendingAnalysisViewSelected = false;
                
            }
            else
            {
                m_IsNonAnalyzedViewSelected = true;
                m_IsPendingAnalysisViewSelected = activePending;
                m_SelectedNonAnalyzedPageId = selectedPage.id;
            }
        }

        // Called when the user selects a page node in the view selection tree.
        void OnSelectedPage(Page page)
        {
            if (page.isHome)
            {
                m_ShowHomePage = true;
                m_CurrentPage = page;
                return;
            }

            ShowPage(page);

            EvaluateAnalyzePrompt(page);
        }

        // Only "tab" pages map to a project area, so a leaf page (e.g. Shaders > Materials) drives
        // its prompt from the tab that contains it - that area is what the Analyze button re-runs.
        void EvaluateAnalyzePrompt(Page page)
        {
            var promptPage = GetPageProjectArea(page.id) != ProjectAreaFlags.None
                ? page
                : FindPageForCategory(page.category);
            if (promptPage != null)
                OnSelectedNonAnalyzedPage(promptPage);
        }

        // Activates a page's view, applying that page's issue filter. The view instance is shared
        // between pages of the same category, so it is marked dirty to re-filter for this page even
        // when the category didn't change.
        void ShowPage(Page page)
        {
            m_ShowHomePage = false;
            m_CurrentPage = page;
            m_CurrentPageIssueFilter = page.issueFilter;

            m_ViewManager.ChangeView(page.category);
            m_ViewManager.GetView(page.category)?.MarkDirty();
        }

        void OnDisable()
        {
            ProjectAuditorNavigator.OnNavigationRequested -= OnNavigationRequested;

            CancelAnalysis();
            AutosaveReport(m_Report);

            // Make sure 'dirty' scriptable objects are saved to their corresponding assets
            AssetDatabase.SaveAssets();

            m_ViewManager?.OnDisable();
        }

        // Called when the EditorWindow is closed
        void OnDestroy()
        {
            CancelAnalysis();
        }

        void CancelAnalysis()
        {
            if (m_AnalysisState == AnalysisState.InProgress)
                m_Progress.Cancel();
        }

            void OnGUI()
        {
            using (new EditorGUILayout.VerticalScope())
            {
                DrawToolbar();

                // See DrawViewSelection for why the tree needs the window's own remaining height
                // rather than GUILayout.ExpandHeight (UUM-147228).
                var availableHeight = Mathf.Max(0f, position.height - EditorStyles.toolbar.fixedHeight);

                using (new EditorGUILayout.HorizontalScope())
                {
                    DrawViewSelection(availableHeight);

                    if (m_ShowHomePage || !IsAnalysisValid())
                    {
                        m_HomePage.OnGUI();
                    }
                    // Ahead of the analyze prompt too: re-running analysis would not bring these
                    // pages back, so offering it would be misleading.
                    // The group's own view decides, not the active one: child pages share their views with other groups.
                    else if (GetTopLevelPage(m_CurrentPage) is { } topLevelPage
                             && m_ViewManager.GetView(topLevelPage.category) is { } groupView
                             && groupView.IsPageOutOfScope())
                    {
                        using (new EditorGUILayout.VerticalScope())
                        {
                            groupView.DrawOutOfScopePage();
                        }
                    }
                    else
                    {
                        if (!m_IsNonAnalyzedViewSelected)
                        {
                            using (new EditorGUILayout.VerticalScope())
                            {
                                DrawReport();

                                // Summary pages (Optimization, Upgrade) have no table, so skip the
                                // selection/status bar.
                                if (!(m_ViewManager.GetActiveView() is SummaryView))
                                    DrawStatusBar();
                            }
                        }
                        else
                        {
                            DrawAnalysisPanel(m_IsPendingAnalysisViewSelected);
                        }
                    }
                }
            }
        }

        internal void GoToHomePage()
        {
            m_ShowHomePage = true;
            m_ViewSelectionTreeView?.SelectPage(FindPage(PageId.Home), true);
        }

        // Draw the panel that appears when you select a page that has not yet been analyzed.
        void DrawAnalysisPanel(bool analysisPending)
        {
            var selectedPage = FindPage(m_SelectedNonAnalyzedPageId);

            using (new EditorGUILayout.VerticalScope(SharedStyles.ContentPane, GUILayout.ExpandHeight(true)))
            {
                var tabName = selectedPage.name;
                var info = string.Format(analysisPending ? Contents.PendingAnalyzeInfoText : Contents.AnalyzeInfoText, tabName);

                GUILayout.FlexibleSpace();

                EditorGUILayout.BeginHorizontal();
                GUILayout.FlexibleSpace();

                if (analysisPending)
                {
                    Utility.DrawHelpBoxWithButton(info, Contents.OpenBackgroundTasks, MessageType.Info, () => Progress.ShowDetails(false));
                }
                else
                {
                    const int k_ContentWidth = 350;
                    const int k_MaxHelpBoxWidth = 650;
                    const int k_SpacingHeight = 12;

                    var infoContent = new GUIContent(info, EditorGUIUtility.IconContent("console.infoicon").image);
                    var availableWidth = EditorGUIUtility.currentViewWidth - LayoutSize.kTreeViewWidth - 2 * SharedStyles.PanePadding;
                    var helpBoxWidth = Mathf.Min(EditorStyles.helpBox.CalcSize(infoContent).x, k_MaxHelpBoxWidth);
                    var boxWidth = Mathf.Min(helpBoxWidth + SharedStyles.PanePadding, availableWidth);

                    var summaryBox = Utility.BeginSummaryBox(GUILayout.Width(boxWidth));

                    EditorGUILayout.HelpBox(info, MessageType.Info);

                    if (!analysisPending)
                    {
                        if (selectedPage.id == PageId.Code)
                        {
                            EditorGUILayout.BeginHorizontal();

                            GUILayout.FlexibleSpace();
                            using (new EditorGUILayout.VerticalScope(GUILayout.MaxWidth(k_ContentWidth)))
                            {
                                GUILayout.Space(k_SpacingHeight);
                                UserPreferences.CodeAnalysisGUI();
                                UserPreferences.OwnersGUI(ProjectAreaFlags.Code);
                                GUILayout.Space(k_SpacingHeight);
                            }
                            GUILayout.FlexibleSpace();

                            EditorGUILayout.EndHorizontal();
                        }

                        EditorGUILayout.BeginHorizontal();

                        GUILayout.FlexibleSpace();
                        GUI.enabled = !m_ViewManager.HasPendingCategories();

                        if (GUILayout.Button(string.Format(Contents.AnalyzeButtonText, tabName), GUILayout.Width(200)))
                        {
                            bool validPreferences = true;
                            if (selectedPage.id == PageId.Code)
                                validPreferences = ValidateCodeAnalysisWithPopup();

                            if (validPreferences)
                            {
                                AuditCategories(selectedPage.AllCategories);
                                OnSelectedNonAnalyzedPage(selectedPage);
                            }
                        }

                        GUI.enabled = true;
                        GUILayout.FlexibleSpace();

                        EditorGUILayout.EndHorizontal();
                    }

                    Utility.EndSummaryBox(summaryBox);
                }

                GUILayout.FlexibleSpace();
                EditorGUILayout.EndHorizontal();

                GUILayout.FlexibleSpace();
                GUILayout.FlexibleSpace();
            }
        }

        void InitializeViewSelection(bool reload)
        {
            if (!reload)
                m_ViewSelectionTreeState = null;

            m_ViewSelectionTreeView = null;
            m_IsNonAnalyzedViewSelected = false;
            m_IsPendingAnalysisViewSelected = false;
        }

        // Selects the tree node that matches the current page state, so the highlight stays
        // consistent with the panel being shown (e.g. after the tree is rebuilt).
        void SyncTreeSelection()
        {
            if (m_ViewSelectionTreeView == null)
                return;

            if (m_ShowHomePage)
            {
                m_ViewSelectionTreeView.SelectPage(FindPage(PageId.Home));
                return;
            }

            // Restore the exact page that was selected and re-show it, so the active view's per-page issue filter is reapplied.
            if (m_CurrentPage != null)
            {
                m_ViewSelectionTreeView.SelectPage(m_CurrentPage);
                return;
            }

            // After a code reload m_CurrentPage is lost (not serialized) but the selected tree node
            // id survives in m_ViewSelectionTreeState. Restore the exact page that was selected and
            // re-show it, so the active view's per-page issue filter is reapplied.
            var restored = ResolveSelectedPage();
            if (restored != null)
            {
                OnSelectedPage(restored);
                m_ViewSelectionTreeView.SelectPage(restored);
                return;
            }

            // Fallback: sync to the tree node mapped to the active view's category.
            m_ViewSelectionTreeView.SelectItemByCategory(m_ViewManager.GetActiveView().Desc.Category);
        }

        // Resolves the page referenced by the serialized tree selection, or null if none.
        Page ResolveSelectedPage()
        {
            var selectedIds = m_ViewSelectionTreeState?.selectedIDs;
            if (selectedIds == null)
                return null;

            foreach (var id in selectedIds)
            {
                if (m_ViewSelectionTreeView.TryGetPage(id, out var page))
                    return page;
            }

            return null;
        }

        void DrawViewSelection(float availableHeight)
        {
            using (new EditorGUI.DisabledScope(m_AnalysisState == AnalysisState.Initializing))
            {
                using (new EditorGUILayout.VerticalScope())
                {
                    if (m_ViewSelectionTreeState == null)
                    {
                        m_ViewSelectionTreeState = new TreeViewState();
                    }

                    if (m_ViewSelectionTreeView == null)
                    {
                        m_ViewSelectionTreeView = new ViewSelectionTreeView(m_ViewSelectionTreeState, m_Pages, m_ViewManager);
                        m_ViewSelectionTreeView.OnSelectedPage += OnSelectedPage;

                        // Keep the tree highlight in sync with the current page/view after a rebuild.
                        SyncTreeSelection();

                        ProcessNavigationRequest();
                    }

                    var rect = GUILayoutUtility.GetRect(
                        0, 0, GUIStyle.none, GUILayout.Width(LayoutSize.kTreeViewWidth), GUILayout.Height(availableHeight));
                    if (Event.current.type == EventType.Repaint)
                        EditorGUI.DrawRect(rect, SharedStyles.SidebarBackgroundColor);

                    m_ViewSelectionTreeView.OnGUI(rect);
                    Utility.DrawVerticalDivider(rect, true);
                }
            }
        }

        [InitializeOnLoadMethod]
        static void OnLoad()
        {
            // UUM-139591: Force ProjectAuditorSettings to load now, during InitializeOnLoad (which runs
            // before the editor restores its window layout). Otherwise the ScriptableSingleton's backing
            // asset is loaded for the first time from inside ProjectAuditorWindow.OnEnable() while the
            // layout is still being deserialized. That nested LoadSerializedFileAndForget call results in
            // a FallbackEditorWindow that later fails to save.
            _ = ProjectAuditorSettings.instance;

            ViewDescriptor.Register(new ViewDescriptor
            {
                Category = IssueCategory.OptimizationSummary,
                DisplayName = "Optimization",
                Type = typeof(OptimizationSummaryView),
                ShowDetails = true,
                AnalyticsEventId = (int)AnalyticsReporter.UIButton.Summary
            });
            ViewDescriptor.Register(new ViewDescriptor
            {
                Category = IssueCategory.UpgradeSummary,
                DisplayName = "Upgrade",
                Type = typeof(UpgradeSummaryView),
                ShowDetails = true,
            });
            ViewDescriptor.Register(new ViewDescriptor
            {
                Category = IssueCategory.MigrateToURPSummary,
                DisplayName = "Migrate to URP",
                Type = typeof(MigrateToURPSummaryView),
                ShowDetails = true,
            });
            ViewDescriptor.Register(new ViewDescriptor
            {
                Category = IssueCategory.MigrateToCoreCLRSummary,
                DisplayName = "Migrate to CoreCLR",
                Type = typeof(MigrateToCoreCLRSummaryView),
                ShowDetails = true,
            });
            ViewDescriptor.Register(new ViewDescriptor
            {
                Category = IssueCategory.AssetIssue,
                DisplayName = "Asset Issues",
                DescriptionWithIcon = true,
                ShowDependencyView = true,
                ShowFilters = true,
                ShowDetails = true,
                DependencyViewGuiContent = new GUIContent("Asset Dependencies"),
                OnOpenIssue = EditorInterop.FocusOnAssetInProjectWindow,
                AnalyticsEventId = (int)AnalyticsReporter.UIButton.Assets,
                Type = typeof(DiagnosticView),
            });
            ViewDescriptor.Register(new ViewDescriptor
            {
                Category = IssueCategory.Shader,
                DisplayName = "Shaders",
                DescriptionWithIcon = true,
                ShowDependencyView = true,
                ShowFilters = true,
                OnContextMenu = (menu, viewManager, issue) =>
                {
                    menu.AddItem(Contents.ShaderVariants, false, () =>
                    {
                        viewManager.ChangeView(IssueCategory.ShaderVariant);
                        viewManager.GetActiveView().SetSearch(issue.Description);
                    });
                },
                OnOpenIssue = EditorInterop.FocusOnAssetInProjectWindow,
                AnalyticsEventId = (int)AnalyticsReporter.UIButton.Shaders
            });

            ViewDescriptor.Register(new ViewDescriptor
            {
                Category = IssueCategory.Material,
                DisplayName = "Materials",
                ShowFilters = true,
                OnOpenIssue = EditorInterop.FocusOnAssetInProjectWindow,
                AnalyticsEventId = (int)AnalyticsReporter.UIButton.Materials
            });

            ViewDescriptor.Register(new ViewDescriptor
            {
                Category = IssueCategory.ShaderCompilerMessage,
                DisplayName = "Compiler Messages",
                DescriptionWithIcon = true,
                ShowDetails = true,
                OnOpenIssue = EditorInterop.OpenTextFile<Shader>,
                Type = typeof(ShaderCompilerMessagesView),
                AnalyticsEventId = (int)AnalyticsReporter.UIButton.ShaderCompilerMessages
            });

            ViewDescriptor.Register(new ViewDescriptor
            {
                Category = IssueCategory.ShaderVariant,
                DisplayName = "Shader Variants",
                ShowFilters = true,
                ShowDetails = true,
                OnOpenIssue = EditorInterop.FocusOnAssetInProjectWindow,
                OnDrawToolbar = (viewManager) =>
                {
                    GUILayout.FlexibleSpace();

                    using (new EditorGUI.DisabledScope(Instance.IsAnalysisInProgress()))
                    {
                        AnalysisView.DrawToolbarButton(Contents.Refresh, () => Instance.AnalyzeShaderVariants());
                        AnalysisView.DrawToolbarButton(Contents.Clear, () => Instance.ClearShaderVariants());
                    }

                    GUILayout.FlexibleSpace();
                },
                Type = typeof(ShaderVariantsView),
                AnalyticsEventId = (int)AnalyticsReporter.UIButton.ShaderVariants
            });

            /*ViewDescriptor.Register(new ViewDescriptor
            {
                Category = IssueCategory.ComputeShaderVariant,
                DisplayName = "Compute Shader Variants",
                ShowFilters = true,
                ShowDetails = true,
                OnOpenIssue = EditorInterop.FocusOnAssetInProjectWindow,
                OnDrawToolbar = (viewManager) =>
                {
                    GUILayout.FlexibleSpace();

                    AnalysisView.DrawToolbarButton(Contents.Refresh, () => Instance.AnalyzeShaderVariants());
                    AnalysisView.DrawToolbarButton(Contents.Clear, () => Instance.ClearShaderVariants());

                    GUILayout.FlexibleSpace();
                },
                Type = typeof(ShaderVariantsView),
                AnalyticsEventId = (int)AnalyticsReporter.UIButton.ComputeShaderVariants
            });*/

            ViewDescriptor.Register(new ViewDescriptor
            {
                Category = IssueCategory.Package,
                DisplayName = "Packages",
                OnOpenIssue = EditorInterop.OpenPackage,
                ShowDependencyView = true,
                DependencyViewGuiContent = new GUIContent("Package Dependencies"),
                AnalyticsEventId = (int)AnalyticsReporter.UIButton.Packages
            });

            ViewDescriptor.Register(new ViewDescriptor
            {
                Category = IssueCategory.AudioClip,
                DisplayName = "Audio Clips",
                DescriptionWithIcon = true,
                ShowFilters = true,
                OnOpenIssue = EditorInterop.FocusOnAssetInProjectWindow,
                AnalyticsEventId = (int)AnalyticsReporter.UIButton.AudioClip
            });

            ViewDescriptor.Register(new ViewDescriptor
            {
                Category = IssueCategory.Mesh,
                DisplayName = "Meshes",
                DescriptionWithIcon = true,
                ShowFilters = true,
                OnOpenIssue = EditorInterop.FocusOnAssetInProjectWindow,
                AnalyticsEventId = (int)AnalyticsReporter.UIButton.Meshes
            });

            ViewDescriptor.Register(new ViewDescriptor
            {
                Category = IssueCategory.Texture,
                DisplayName = "Textures",
                DescriptionWithIcon = true,
                ShowDependencyView = true,
                ShowFilters = true,
                OnOpenIssue = EditorInterop.FocusOnAssetInProjectWindow,
                AnalyticsEventId = (int)AnalyticsReporter.UIButton.Textures
            });

            ViewDescriptor.Register(new ViewDescriptor
            {
                Category = IssueCategory.SpriteAtlas,
                DisplayName = "Sprite Atlases",
                DescriptionWithIcon = true,
                ShowFilters = true,
                OnOpenIssue = EditorInterop.FocusOnAssetInProjectWindow,
                AnalyticsEventId = (int)AnalyticsReporter.UIButton.SpriteAtlases
            });

            ViewDescriptor.Register(new ViewDescriptor
            {
                Category = IssueCategory.AnimatorController,
                DisplayName = "Animator Controllers",
                DescriptionWithIcon = true,
                ShowFilters = true,
                OnOpenIssue = EditorInterop.FocusOnAssetInProjectWindow,
                AnalyticsEventId = (int)AnalyticsReporter.UIButton.AnimatorControllers
            });

            ViewDescriptor.Register(new ViewDescriptor
            {
                Category = IssueCategory.AnimationClip,
                DisplayName = "Animation Clips",
                DescriptionWithIcon = true,
                ShowFilters = true,
                OnOpenIssue = EditorInterop.FocusOnAssetInProjectWindow,
                AnalyticsEventId = (int)AnalyticsReporter.UIButton.AnimationClips
            });

            ViewDescriptor.Register(new ViewDescriptor
            {
                Category = IssueCategory.Avatar,
                DisplayName = "Avatars",
                DescriptionWithIcon = true,
                ShowFilters = true,
                OnOpenIssue = EditorInterop.FocusOnAssetInProjectWindow,
                AnalyticsEventId = (int)AnalyticsReporter.UIButton.Avatars
            });

            ViewDescriptor.Register(new ViewDescriptor
            {
                Category = IssueCategory.AvatarMask,
                DisplayName = "Avatar Masks",
                DescriptionWithIcon = true,
                ShowFilters = true,
                OnOpenIssue = EditorInterop.FocusOnAssetInProjectWindow,
                AnalyticsEventId = (int)AnalyticsReporter.UIButton.AvatarMasks
            });

            ViewDescriptor.Register(new ViewDescriptor
            {
                Category = IssueCategory.PrecompiledAssembly,
                DisplayName = "Precompiled Assemblies",
                ShowFilters = true,
                OnOpenIssue = EditorInterop.FocusOnAssetInProjectWindow,
                AnalyticsEventId = (int)AnalyticsReporter.UIButton.PrecompiledAssemblies
            });

            ViewDescriptor.Register(new ViewDescriptor
            {
                Category = IssueCategory.Assembly,
                DisplayName = "Assemblies",
                ShowFilters = true,
                ShowDependencyView = true,
                OnOpenIssue = EditorInterop.FocusOnAssetInProjectWindow,
                AnalyticsEventId = (int)AnalyticsReporter.UIButton.Assemblies
            });
            ViewDescriptor.Register(new ViewDescriptor
            {
                Category = IssueCategory.Code,
                DisplayName = "Code Issues",
                ShowAssemblySelection = true,
                ShowDependencyView = true,
                ShowFilters = true,
                ShowDetails = true,
                ShowQuickFixes = false, // Remove this if we add support for quick-fixing code issues
                ShowPerformanceCritical = true,
                ShowGeneratedSource = true,
                DependencyViewGuiContent = new GUIContent("Inverted Call Hierarchy", "Expand the tree to see all of the methods which lead to the call site of a selected issue."),
                GetAssemblyName = issue => issue.GetCustomProperty(CodeProperty.Assembly),
                OnOpenIssue = EditorInterop.OpenTextFile<TextAsset>,
                OnOpenManual = EditorInterop.OpenCodeDescriptor,
                Type = typeof(CodeDiagnosticView),
                AnalyticsEventId = (int)AnalyticsReporter.UIButton.ApiCalls
            });
            ViewDescriptor.Register(new ViewDescriptor
            {
                Category = IssueCategory.CodeCompilerMessage,
                DisplayName = "Compiler Messages",
                ShowFilters = true,
                ShowDetails = true,
                OnOpenIssue = EditorInterop.OpenTextFile<TextAsset>,
                OnOpenManual = EditorInterop.OpenCompilerMessageDescriptor,
                Type = typeof(CompilerMessagesView),
                AnalyticsEventId = (int)AnalyticsReporter.UIButton.CodeCompilerMessages
            });
            ViewDescriptor.Register(new ViewDescriptor
            {
                Category = IssueCategory.ProjectSetting,
                DisplayName = "Project Settings Issues",
                ShowFilters = true,
                ShowDetails = true,
                OnOpenIssue = (location) =>
                {
                    if (location.Path.StartsWith("Packages/"))
                    {
                        EditorInterop.OpenPackage(location);
                        return;
                    }

                    var guid = AssetDatabase.AssetPathToGUID(location.Path);
                    if (string.IsNullOrEmpty(guid))
                    {
                        EditorInterop.OpenProjectSettings(location);
                        return;
                    }

                    EditorInterop.FocusOnAssetInProjectWindow(location);
                },
                Type = typeof(DiagnosticView),
                AnalyticsEventId = (int)AnalyticsReporter.UIButton.ProjectSettings
            });
            ViewDescriptor.Register(new ViewDescriptor
            {
                Category = IssueCategory.BuildSummary,
                DisplayName = "Build",
                ShowFilters = false,
                Type = typeof(BuildView),
                AnalyticsEventId = (int)AnalyticsReporter.UIButton.BuildFiles
            });
            ViewDescriptor.Register(new ViewDescriptor
            {
                Category = IssueCategory.ObsoleteAPI,
                DisplayName = "Obsolete API Database",
                ShowFilters = true,
                ShowDetails = true,
                Type = typeof(ObsoleteApiView)
            });
            ViewDescriptor.Register(new ViewDescriptor
            {
                Category = IssueCategory.GameObject,
                DisplayName = "Game Object Issues",
                ShowFilters = true,
                ShowDetails = true,
                OnOpenIssue = EditorInterop.FocusOnAssetInHierarchyWindow,
                //AnalyticsEventId = (int)AnalyticsReporter.UIButton.ApiCalls,
                Type = typeof(DiagnosticView)
            });
            ViewDescriptor.Register(new ViewDescriptor
            {
                Category = IssueCategory.MeshCollider,
                DisplayName = "Mesh Colliders",
                DescriptionWithIcon = true,
                ShowFilters = true,
                OnOpenIssue = EditorInterop.FocusOnAssetInProjectWindow,
                //AnalyticsEventId = (int)AnalyticsReporter.UIButton.MeshColliders
            });
        }

        bool IsAnalysisValid()
        {
            return m_AnalysisState != AnalysisState.Initializing && m_AnalysisState != AnalysisState.Initialized;
        }

        bool IsAnalysisInProgress()
        {
            return m_AnalysisState == AnalysisState.InProgress;
        }

        // A cancelled analysis invalidates its report, but the pending state the views wait on still has to end here.
        internal void OnAnalysisAborted()
        {
            m_ViewManager.OnAnalysisCompleted();
            m_AnalysisState = AnalysisState.Initialized;
            Repaint();
        }

        internal void Analyze(ProjectAreaFlags areasToAnalyze, CodeAnalysisFlags codeAnalysisFlags, PageId targetSummaryPage, string migrationTargetPipeline = null)
        {
            m_AnalyzeButtonAnalytic = AnalyticsReporter.BeginAnalytic();

            m_ShouldRefresh = true;
            m_AnalysisState = AnalysisState.InProgress;
            m_Report = null;

            var reportDisplayName = Application.productName + "_" + DateTime.Now.ToString("yyyy-MM-dd-HH-mm-ss");

            if (m_ProjectAuditor == null)
                m_ProjectAuditor = new ProjectAuditor();

            var analysisParams = new AnalysisParams
            {
                Categories = GetSelectedCategories(areasToAnalyze).ToSerializableArray(),
                Platform = GetSelectedAnalysisPlatform(),
                CodeAnalysisFlags = codeAnalysisFlags,
                OwnerFlags = GetSelectedOwnerFlags(),
                MigrationTargetPipeline = migrationTargetPipeline,

                OnIncomingIssues = issues =>
                {
                    // add batch of issues
                    m_ViewManager.AddIssues(issues);
                },
                OnStarted = (report, moduleNames, categories) =>
                {
                    m_ViewManager.OnAnalysisStarted(report, moduleNames, categories);
                    m_ViewManager.ClearSearch();
                },
                OnIssuesRemoved = RefreshViewsAfterIssuesRemoved,
                OnModuleCompleted = (moduleName, analysisResult, extraAnalysisTimeMs) =>
                {
                    HandleModuleCompleted(moduleName);
                },
                OnCompleted = report =>
                {
                    if (!report.IsValid())
                    {
                        OnAnalysisAborted();
                        return;
                    }
                    m_ViewManager.OnAnalysisCompleted();

                    m_ShouldRefresh = true;
                    m_AnalysisState = AnalysisState.Completed;
                    m_Progress = null;

                    m_Report = report;
                    m_Report.DisplayName = reportDisplayName;
                    m_Report.NeedsSaving = true;

                    EditorApplication.delayCall += () => AutosaveReport(m_Report);

                    InitializeViewSelection(true);
                }
            };

            InitializeViews(analysisParams.Rules, false);

            // Show the specified summary page while analysis runs, or stay on the Home page that started it.
            if (targetSummaryPage != PageId.None)
            {
                ShowPage(FindPage(targetSummaryPage));
            }
            else
            {
                m_ShowHomePage = true;
                m_CurrentPage = FindPage(PageId.Home);
            }

            m_Progress = new ProgressBar();
            m_ProjectAuditor.AuditAsync(analysisParams, m_Progress);
        }

        void Update()
        {
            if (m_AnalysisState == AnalysisState.Completed)
                RefreshWindow();

            if (m_ShouldRefresh)
                Repaint();
            if (m_AnalysisState == AnalysisState.InProgress)
                Repaint();
        }

        internal void AuditCategories(IReadOnlyList<IssueCategory> categories)
        {
            if (m_ProjectAuditor == null)
                m_ProjectAuditor = new ProjectAuditor();

            // a module might report more categories than requested so we need to make sure we clean up the views accordingly
            #pragma warning disable UAC2001 // Avoid Linq
            var modules = categories.SelectMany(m_ProjectAuditor.GetModules).ToArray();
            var actualCategories = modules.SelectMany(m => m.Categories).Distinct().ToArray();

            var views = actualCategories
                .Select(c => m_ViewManager.GetView(c))
                .Where(v => v != null)
                .ToArray();
#pragma warning restore UAC2001

            foreach (var view in views)
            {
                view.Clear();
            }

            m_AnalysisState = AnalysisState.InProgress;

            var analysisParams = new AnalysisParams
            {
                Categories = actualCategories.ToSerializableArray(),
                Platform = m_Report.SessionInfo.Platform,
                CodeAnalysisFlags = (CodeAnalysisFlags)UserPreferences.CodeAnalysisFlags,
                OwnerFlags = GetSelectedOwnerFlags(),
                MigrationTargetPipeline = m_Report.SessionInfo.MigrationTargetPipeline,
                ExistingReport = m_Report,
                OnIncomingIssues = issues =>
                {
                    foreach (var view in views)
                    {
                        view.AddIssues(issues);
                    }
                },
                OnStarted = (report, moduleNames, categories) =>
                {
                    m_ViewManager.OnAnalysisStarted(report, moduleNames, categories);
                },
                OnIssuesRemoved = RefreshViewsAfterIssuesRemoved,
                OnModuleCompleted = (moduleName, analysisResult, extraAnalysisTimeMs) =>
                {
                    HandleModuleCompleted(moduleName);
                },
                OnCompleted = report =>
                {
                    if (!report.IsValid())
                    {
                        OnAnalysisAborted();
                        return;
                    }
                    m_ViewManager.OnAnalysisCompleted();

                    m_ShouldRefresh = true;
                    m_AnalysisState = AnalysisState.Completed;
                    m_Progress = null;

                    m_Report.NeedsSaving = true;

                    EditorApplication.delayCall += () => AutosaveReport(m_Report);

                    InitializeViewSelection(true);
                }
            };

            m_Progress = new ProgressBar();
            m_ProjectAuditor.AuditAsync(analysisParams, m_Progress);
        }

        public void AnalyzeShaderVariants()
        {
            var shadersPage = FindPage(PageId.Shaders);
            AuditCategories(shadersPage.AllCategories);
            OnSelectedNonAnalyzedPage(shadersPage);
            GUIUtility.ExitGUI();
        }

        public void ClearShaderVariants()
        {
            m_Report.RemoveCategory(IssueCategory.ShaderVariant);

            m_ViewManager.ClearView(IssueCategory.ShaderVariant);

            ShadersModule.ClearBuildData();
        }

        internal void RefreshWindow()
        {
            if (!IsAnalysisValid())
                return;

            m_ViewManager.MarkViewsAsDirty();

            if (m_AnalysisState == AnalysisState.Completed)
            {
                UpdateAssemblyNames();
                UpdateAssemblySelection(forceRefresh: true);

                m_AnalysisState = AnalysisState.Valid;

                if (m_LoadButtonAnalytic != null)
                    AnalyticsReporter.SendEvent(AnalyticsReporter.UIButton.Load, m_LoadButtonAnalytic);
                if (m_AnalyzeButtonAnalytic != null)
                    AnalyticsReporter.SendEventWithAnalyzeSummary(AnalyticsReporter.UIButton.Analyze, m_AnalyzeButtonAnalytic, m_Report);

                // repaint once more to make status wheel disappear
                Repaint();
            }
        }

        internal string GetSelectedAssembliesSummary()
        {
            if (m_AssemblyNames != null && m_AssemblyNames.Length > 0)
                return Utility.GetTreeViewSelectedSummary(m_AssemblySelection, m_AssemblyNames);
            return string.Empty;
        }

        internal string GetSelectedAreasSummary()
        {
            if (m_SelectedAreas == AreasExtensions.All)
                return "All";
            return m_SelectedAreas.ToString();
        }

        BuildTarget GetSelectedAnalysisPlatform()
        {
            BuildTarget platform = UserPreferences.AnalysisTargetPlatform;

            // if platform is not selected or supported, fallback to active build target
            if (platform == BuildTarget.NoTarget ||
                !BuildPipeline.IsBuildTargetSupported(BuildPipeline.GetBuildTargetGroup(platform), platform))
                platform = EditorUserBuildSettings.activeBuildTarget;

            return platform;
        }

        OwnerFlags GetSelectedOwnerFlags()
        {
            if (Unsupported.IsDeveloperMode())
                return UserPreferences.OwnerFlags;
            return OwnerFlags.User;
        }

        internal IssueCategory[] GetSelectedCategories(ProjectAreaFlags categories)
        {
            var requestedCategories = new List<IssueCategory>();

            if (categories.HasFlag(ProjectAreaFlags.Code))
                requestedCategories.AddRange(FindPage(PageId.Code).AllCategories);
            if (categories.HasFlag(ProjectAreaFlags.ProjectSettings))
                requestedCategories.AddRange(FindPage(PageId.ProjectSettings).AllCategories);
            if (categories.HasFlag(ProjectAreaFlags.Assets))
                requestedCategories.AddRange(FindPage(PageId.Assets).AllCategories);
            if (categories.HasFlag(ProjectAreaFlags.GameObjects))
                requestedCategories.AddRange(FindPage(PageId.GameObjects).AllCategories);
            if (categories.HasFlag(ProjectAreaFlags.Shaders))
                requestedCategories.AddRange(FindPage(PageId.Shaders).AllCategories);

            return requestedCategories.ToArray();
        }

        internal static IReadOnlyList<IssueCategory> GetAnalysisCategoriesFor(IssueCategory category)
        {
            if (category == IssueCategory.MigrateToURPSummary)
            {
                return new[]
                {
                    IssueCategory.ProjectSetting,
                    IssueCategory.Code,
                    IssueCategory.AssetIssue,
                    IssueCategory.GameObject,
                };
            }

            return new[] { category };
        }

        ProjectAreaFlags GetPageProjectArea(PageId id)
        {
            switch (id)
            {
                case PageId.Code: return ProjectAreaFlags.Code;
                case PageId.Assets: return ProjectAreaFlags.Assets;
                case PageId.Shaders: return ProjectAreaFlags.Shaders;
                case PageId.GameObjects: return ProjectAreaFlags.GameObjects;
                case PageId.ProjectSettings: return ProjectAreaFlags.ProjectSettings;
                default:
                    return ProjectAreaFlags.None;
            }
        }

        void DrawAssemblyFilter()
        {
            if (!activeView.Desc.ShowAssemblySelection)
                return;

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(Contents.AssemblyFilter, LayoutSize.FilterOptionsLabelWidth);

                using (new EditorGUI.DisabledScope(!IsAnalysisValid() || SelectionWindow.IsOpen<AssemblySelectionWindow>()))
                {
                    if (GUILayout.Button(Contents.AssemblyFilterSelect, EditorStyles.miniButton,
                        GUILayout.Width(LayoutSize.FilterOptionsEnumWidth)))
                    {
                        if (m_AssemblyNames != null && m_AssemblyNames.Length > 0)
                        {
                            var analytic = AnalyticsReporter.BeginAnalytic();

                            // Note: Window auto closes as it loses focus so this isn't strictly required
                            if (SelectionWindow.IsOpen<AssemblySelectionWindow>())
                            {
                                SelectionWindow.CloseAll<AssemblySelectionWindow>();
                            }
                            else
                            {
                                var windowPosition =
                                    new Vector2(Event.current.mousePosition.x + LayoutSize.FilterOptionsEnumWidth,
                                        Event.current.mousePosition.y + GUI.skin.label.lineHeight);
                                var screenPosition = GUIUtility.GUIToScreenPoint(windowPosition);

                                SelectionWindow.Open<AssemblySelectionWindow>("Assemblies", screenPosition.x, screenPosition.y, m_AssemblySelection,
                                    m_AssemblyNames, selection =>
                                    {
                                        var selectEvent = AnalyticsReporter.BeginAnalytic();
                                        SetAssemblySelection(selection);

                                        var payload = new Dictionary<string, string>();
                                        var selectedAsmNames = selection.selection;

                                        payload["numSelected"] = selectedAsmNames.Count.ToString();
                                        #pragma warning disable UAC2001 // Avoid Linq
                                        payload["numUnityAssemblies"] = selectedAsmNames.Count(assemblyName => assemblyName.Contains("Unity")).ToString();
#pragma warning restore UAC2001

                                        AnalyticsReporter.SendEventWithKeyValues(AnalyticsReporter.UIButton.AssemblySelectApply, selectEvent, payload);
                                    });
                            }

                            AnalyticsReporter.SendEvent(AnalyticsReporter.UIButton.AssemblySelect,
                                analytic);
                        }
                    }
                }

                m_AssemblySelectionSummary = GetSelectedAssembliesSummary();
                Utility.DrawSelectedText(m_AssemblySelectionSummary);

                GUILayout.FlexibleSpace();
            }
        }

        // stephenm TODO - if AssemblySelectionWindow and AreaSelectionWindow end up sharing a common base class then
        // DrawAssemblyFilter() and DrawAreaFilter() can be made to call a common method and just pass the selection, names
        // and the type of window we want.
        void DrawAreaFilter()
        {
            if (!activeView.IsDiagnostic())
                return;

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(Contents.AreaFilter, LayoutSize.FilterOptionsLabelWidth);

                if (NicifiedAreaNames.Length > 0)
                {
                    using (new EditorGUI.DisabledScope(!IsAnalysisValid() || SelectionWindow.IsOpen<AreaSelectionWindow>()))
                    {
                        if (GUILayout.Button(Contents.AreaFilterSelect, EditorStyles.miniButton,
                            GUILayout.Width(LayoutSize.FilterOptionsEnumWidth)))
                        {
                            var analytic = AnalyticsReporter.BeginAnalytic();

                            // Note: Window auto closes as it loses focus so this isn't strictly required
                            if (SelectionWindow.IsOpen<AreaSelectionWindow>())
                            {
                                SelectionWindow.CloseAll<AreaSelectionWindow>();
                            }
                            else
                            {
                                var windowPosition =
                                    new Vector2(Event.current.mousePosition.x + LayoutSize.FilterOptionsEnumWidth,
                                        Event.current.mousePosition.y + GUI.skin.label.lineHeight);
                                var screenPosition = GUIUtility.GUIToScreenPoint(windowPosition);

                                SelectionWindow.Open<AreaSelectionWindow>("Areas", screenPosition.x, screenPosition.y, m_AreaSelection,
                                    NicifiedAreaNames, selection =>
                                    {
                                        var selectEvent = AnalyticsReporter.BeginAnalytic();
                                        SetAreaSelection(selection);

                                        var payload = new Dictionary<string, string>();
                                        payload["areas"] = GetSelectedAreasSummary();
                                        AnalyticsReporter.SendEventWithKeyValues(AnalyticsReporter.UIButton.AreaSelectApply, selectEvent, payload);
                                    });
                            }

                            AnalyticsReporter.SendEvent(AnalyticsReporter.UIButton.AreaSelect, analytic);
                        }
                    }

                    m_AreaSelectionSummary = GetSelectedAreasSummary();
                    Utility.DrawSelectedText(ObjectNames.NicifyVariableName(m_AreaSelectionSummary));

                    GUILayout.FlexibleSpace();
                }
            }
        }

        void DrawFilters()
        {
            if (!activeView.Desc.ShowFilters)
            {
                // Clear search, just in case: Older versions of Profile Auditor let users apply search filters via
                // context menu without giving an option to clear it. Ideally, we'd simply stop the filtering from
                // happening at all, but the class/method structure makes that a bit awkward.
                activeView.SetSearch("");
                return;
            }

            GUILayout.Space(SharedStyles.SectionSpacing);

            using (new EditorGUILayout.VerticalScope(GUILayout.ExpandWidth(true)))
            {
                DrawAssemblyFilter();
                DrawAreaFilter();

                activeView.DrawSearch();

                activeView.DrawFilters();

                // The selected page may contribute its own filter controls (e.g. the Upgrade
                // pages' target-version selector). Changing them re-filters the active view.
                if (m_CurrentPage?.drawFilters != null)
                {
                    EditorGUI.BeginChangeCheck();
                    m_CurrentPage.drawFilters(m_ViewStates);
                    if (EditorGUI.EndChangeCheck())
                    {
                        activeView.MarkDirty();
                        activeView.ClearSelection();
                    }
                }
            }

            GUILayout.Space(SharedStyles.SectionSpacing);
        }

        internal static bool ValidateCodeAnalysisWithPopup()
        {
            bool validPreferences = true;
            var codeAnalysisFlags = UserPreferences.CodeAnalysisFlags;
            var ownerFlags = UserPreferences.OwnerFlags;

            if (ownerFlags == OwnerFlags.None)
            {
                validPreferences = false;
                if (EditorUtility.DisplayDialog(k_EnableOwners, k_EnableOwnersQuestion, "Ok", "Cancel"))
                {
                    UserPreferences.OwnerFlags.Set(OwnerFlags.User);
                    ownerFlags.Set(OwnerFlags.User);
                    validPreferences = true;
                }
            }

            if (validPreferences && (codeAnalysisFlags & (CodeAnalysisFlags.Player | CodeAnalysisFlags.Editor)) == 0)
            {
                validPreferences = false;
                EditorUtility.DisplayDialog(k_NoCodeSelected, k_NoCodeSelectedMessage, "Ok");
            }

            return validPreferences;
        }

        void DrawStatusBar()
        {
            using (var statusBar = new EditorGUILayout.HorizontalScope(GUILayout.Height(20)))
            {
                if (Event.current.type == EventType.Repaint)
                {
                    var rect = statusBar.rect;
                    EditorGUI.DrawRect(new Rect(rect.x, rect.y - 2, rect.width, SharedStyles.DividerSize), SharedStyles.DividerColor);
                }

                GUILayout.Space(SharedStyles.StatusBarPadding);

                var selectedIssues = activeView.GetSelectionCount();
                int selectionSize = Math.Min(selectedIssues, activeView.NumFilteredIssues);
                var info = selectionSize + " / " + activeView.NumFilteredIssues + " Item(s) selected";
                EditorGUILayout.LabelField(info, GUILayout.ExpandWidth(true), GUILayout.Width(200));

                GUILayout.FlexibleSpace();
                EditorGUILayout.LabelField("Rules Version: " + ProjectAuditorRulesPackage.Version, EditorStyles.label, GUILayout.Width(120));

                GUILayout.Space(SharedStyles.StatusBarPadding);
            }
        }

        static bool ShouldDrawReportName(AnalysisView view, Report report)
        {
            return view is SummaryView && !(view is BuildView) && !string.IsNullOrEmpty(report?.DisplayName);
        }

        void DrawReport()
        {
            var isValid = activeView.IsValid();
            var isSummary = activeView is SummaryView;

            using (new GUILayout.HorizontalScope())
            {
                // Views scroll horizontally when the window is narrower than their content, so the
                // details panel stays on screen.
                var verticalScrollStyle = isSummary ? GUI.skin.verticalScrollbar : GUIStyle.none; // Summary pages offer vertical scrolling, but analysis pages scroll the issue table instead
                m_ContentScrollPos = EditorGUILayout.BeginScrollView(
                    m_ContentScrollPos, false, false, GUI.skin.horizontalScrollbar, verticalScrollStyle, GUIStyle.none);

                var isRepaint = Event.current.type == EventType.Repaint;
                var hasOuterClip = m_Draw2D != null && m_Draw2D.ClipRectEnabled;
                var outerClip = hasOuterClip ? m_Draw2D.GetClipRect() : default;
                if (isRepaint && m_ContentViewport.width > 0f)
                {
                    // Coordinates inside this scroll view are offset from the enclosing scroll view's,
                    // so the enclosing clip rect has to be translated before the two are intersected.
                    var clip = new Rect(m_ContentScrollPos, m_ContentViewport.size);
                    if (hasOuterClip)
                    {
                        var translatedOuterClip = outerClip;
                        translatedOuterClip.position += m_ContentScrollPos - m_ContentViewport.position;
                        clip = Draw2D.Intersect(clip, translatedOuterClip);
                    }

                    Draw2D.SetClipRect(clip);
                }

                var contentSize = Vector2.zero;
                using (new GUILayout.VerticalScope(SharedStyles.ContentPane, GUILayout.ExpandHeight(true)))
                {
                    DrawReportHeader();

                    if (isValid)
                    {
                        activeView.HandleDragEvents();

                        DrawFilters();

                        if (m_ShouldRefresh)
                        {
                            RefreshWindow();
                            m_ShouldRefresh = false;
                        }

                        activeView.DrawContent();
                    }
                }

                if (isRepaint)
                    contentSize = GUILayoutUtility.GetLastRect().size;

                EditorGUILayout.EndScrollView();

                if (isRepaint)
                {
                    m_ContentViewport = GUILayoutUtility.GetLastRect();

                    // Draw2D bypasses the GUI clip, so exclude any visible scrollbars from its clip rect
                    var viewSize = m_ContentViewport.size;
                    if (isSummary && contentSize.y > viewSize.y)
                        viewSize.x -= GUI.skin.verticalScrollbar.fixedWidth;
                    if (contentSize.x > viewSize.x)
                        viewSize.y -= GUI.skin.horizontalScrollbar.fixedHeight;
                    m_ContentViewport.size = viewSize;

                    if (hasOuterClip)
                        Draw2D.SetClipRect(outerClip);
                    else
                    {
                        Draw2D.ClearClipRect();
                    }
                }

                if (isValid)
                    activeView.DrawDetailsPanel();
            }
        }

        void DrawReportHeader()
        {
            using (new GUILayout.VerticalScope())
            {
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label(activeView.Desc.DisplayName, SharedStyles.MediumTitleLabel);

                    if (ShouldDrawReportName(activeView, m_Report))
                    {
                        GUILayout.Label(" | ", SharedStyles.MediumTitleLabel);

                        GUILayout.Label(m_Report.DisplayName, SharedStyles.MediumTitleLabel);

                        if (m_Report != null && m_Report.NeedsSaving)
                        {
                            GUILayout.Label("*", SharedStyles.MediumTitleLabel);
                        }
                    }

                    GUILayout.FlexibleSpace();
                }

                GUILayout.Space(8);

                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Space(4);

                    if (activeView is SummaryView ? m_ViewManager.HasPendingCategories() : m_ViewManager.HasPendingCategory(activeView.Desc.Category))
                    {
                        var text = Contents.AnalysisInProgressText;
                        GUILayout.Label(L10n.TextContent($"{text}|{Utility.GetStatusWheelFrame()}", text, string.Empty, Utility.GetIcon(Utility.IconType.StatusWheel).image, null));
                    }
                    else
                    {
                        GUILayout.Label(activeView.Description, GUILayout.MinWidth(360), GUILayout.ExpandWidth(true));
                    }

                    GUILayout.FlexibleSpace();
                }

                activeView.DrawDescriptionNotice();
            }
        }

        internal void SetAreaSelection(TreeViewSelection selection)
        {
            m_SelectedAreas = Areas.None;
            if (selection.selection != null)
            {
                foreach (var areaName in selection.selection)
                {
                    // Selection entries are nicified area names, e.g. "Build Size"
                    if (Enum.TryParse(areaName.Replace(" ", ""), out Areas area))
                        m_SelectedAreas |= area;
                }
            }

            m_AreaSelection = selection;
            RefreshWindow();
        }

        internal void SetAssemblySelection(TreeViewSelection selection)
        {
            m_AssemblySelection = selection;
            RefreshWindow();
        }

        void UpdateAreaSelection()
        {
            if (m_AreaSelection == null)
            {
                m_AreaSelection = new TreeViewSelection();
                if (!string.IsNullOrEmpty(m_AreaSelectionSummary))
                {
                    if (m_AreaSelectionSummary == "All")
                    {
                        m_AreaSelection.SetAll(NicifiedAreaNames);
                        m_SelectedAreas = AreasExtensions.All;
                    }
                    else if (m_AreaSelectionSummary != "None")
                    {
                        var areas = Formatting.SplitStrings(m_AreaSelectionSummary);
                        foreach (var area in areas)
                            m_AreaSelection.selection.Add(ObjectNames.NicifyVariableName(area));
                        m_SelectedAreas = (Areas)Enum.Parse(typeof(Areas), m_AreaSelectionSummary);
                    }
                }
                else
                {
                    m_AreaSelection.SetAll(NicifiedAreaNames);
                    m_SelectedAreas = AreasExtensions.All;
                }
            }
        }

        internal void UpdateAssemblyNames()
        {
            if (m_Report == null || m_ViewManager.HasPendingCategory(IssueCategory.Assembly))
                return;

#pragma warning disable UAC2001, UAC2010 // Avoid Linq
            var allAssemblies = m_Report.FindByCategory(IssueCategory.Assembly).Select(i => i.Description).Distinct().OrderBy(name => name).ToArray();
#pragma warning restore UAC2001, UAC2010

            var ownerFlags = m_Report.SessionInfo.OwnerFlags;
            bool allowPackages = (m_Report.SessionInfo.CodeAnalysisFlags & CodeAnalysisFlags.Packages) != 0;
            bool allowUnityCode = (ownerFlags & OwnerFlags.Unity) != 0;
            bool allowUserCode = (ownerFlags & OwnerFlags.User) != 0;

#pragma warning disable UAC2001 // Avoid Linq
            // update list of assembly names
            if (m_Report.IsForCurrentProject())
                allAssemblies = allAssemblies.Where(a => !AssemblyInfoProvider.FilterAssembly(a, allowPackages, allowUnityCode, allowUserCode)).ToArray();
#pragma warning restore UAC2001

            m_AssemblyNames = allAssemblies;
        }

        internal void UpdateAssemblySelection(bool forceRefresh = false)
        {
            if (m_AssemblyNames == null)
                return;

            if (m_AssemblySelection == null)
                m_AssemblySelection = new TreeViewSelection();

            m_AssemblySelection.selection.Clear();
            if (!forceRefresh && !string.IsNullOrEmpty(m_AssemblySelectionSummary))
            {
                if (m_AssemblySelectionSummary == "All")
                {
                    m_AssemblySelection.SetAll(m_AssemblyNames);
                }
                else if (m_AssemblySelectionSummary != "None")
                {
                    #pragma warning disable UAC2001 // Avoid Linq
                    var assemblies = Formatting.SplitStrings(m_AssemblySelectionSummary)
                        .Where(assemblyName => Array.IndexOf(m_AssemblyNames, assemblyName) != -1);
#pragma warning restore UAC2001
                    m_AssemblySelection.selection.AddRange(assemblies);
                }
            }

            if (forceRefresh || (m_AssemblySelection.selection.Count == 0 && m_AssemblySelectionSummary != "None"))
                m_AssemblySelection.SetAll(m_AssemblyNames);

            // update assembly selection summary
            m_AssemblySelectionSummary = GetSelectedAssembliesSummary();
        }

        void DrawToolbar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                var analysisTarget = BuildTarget.NoTarget;

                if (m_Report != null && m_Report.SessionInfo != null)
                {
                    analysisTarget = m_Report.SessionInfo.Platform;
                }

                if (analysisTarget == BuildTarget.NoTarget)
                {
                    analysisTarget = GetSelectedAnalysisPlatform();
                }

                GUILayout.Label("Platform: ", SharedStyles.Label, GUILayout.Width(55));
                GUILayout.Label(Utility.GetPlatformIconWithName(analysisTarget), SharedStyles.IconLabelLeft);

                if (m_AnalysisState == AnalysisState.InProgress)
                    GUILayout.Label(Utility.GetIcon(Utility.IconType.StatusWheel), SharedStyles.IconLabel, GUILayout.Width(AnalysisView.ToolbarIconSize));

                GUILayout.FlexibleSpace();

                // right-end buttons
                const int discardButtonWidth = 120;
                const int loadSaveButtonWidth = 40;

                using (new EditorGUI.DisabledScope(m_AnalysisState != AnalysisState.Valid && m_AnalysisState != AnalysisState.InProgress))
                {
                    if (m_AnalysisState == AnalysisState.InProgress)
                    {
                        if (GUILayout.Button(Contents.CancelButton, EditorStyles.toolbarButton, GUILayout.Width(discardButtonWidth)))
                            m_Progress.Cancel();
                    }
                    else
                    {
                        using (new EditorGUI.DisabledScope(m_ShowHomePage))
                        {
                            if (GUILayout.Button(Contents.NewAnalysisButton, EditorStyles.toolbarButton, GUILayout.Width(discardButtonWidth)))
                            {
                                m_ShowHomePage = true;
                                m_ViewSelectionTreeView?.SelectPage(FindPage(PageId.Home), true);
                                GUIUtility.ExitGUI();
                            }
                        }
                    }
                }

                using (new EditorGUI.DisabledScope(m_AnalysisState == AnalysisState.InProgress || !ProjectAuditorRulesPackage.IsInstalled))
                {
                    var loadContent = ProjectAuditorRulesPackage.IsInstalled ? Contents.LoadButton : Contents.LoadButtonDisabled;
                    if (GUILayout.Button(loadContent, EditorStyles.toolbarButton, GUILayout.Width(loadSaveButtonWidth)))
                    {
                        // Defer native dialogs past the current IMGUI frame: on macOS they drive the Cocoa event loop,
                        // causing a re-entrant IMGUI frame that corrupts the layout group stack (UUM-139712).
                        EditorApplication.delayCall += LoadReport;
                        GUIUtility.ExitGUI();
                    }
                }

                using (new EditorGUI.DisabledScope(m_AnalysisState != AnalysisState.Valid))
                {
                    if (GUILayout.Button(Contents.SaveButton, EditorStyles.toolbarButton,
                        GUILayout.Width(loadSaveButtonWidth)))
                    {
                        // See comment above on DiscardButton for why delayCall + ExitGUI are used here (UUM-139712).
                        EditorApplication.delayCall += SaveCurrentReport;
                        GUIUtility.ExitGUI();
                    }
                }

                if (GUILayout.Button(Contents.HelpButton, EditorStyles.toolbarButton, GUILayout.MaxWidth(loadSaveButtonWidth)))
                    Application.OpenURL(Utility.ManualUrl);
            }
        }

        internal static bool SaveReport(Report report, out string path)
        {
            // Avoid unsupported save name characters from the report's displayname (project name)
            var invalidChars = Path.GetInvalidFileNameChars();
            var reportDisplayName = new StringBuilder(report.DisplayName);
            foreach (var c in invalidChars)
            {
                reportDisplayName.Replace(c, '_');
            }

            path = EditorUtility.SaveFilePanel(k_SaveToFile, UserPreferences.LoadSavePath, reportDisplayName.ToString(), "projectauditor");
            if (path.Length != 0)
            {
                report.NeedsSaving = false;
                report.DisplayName = Path.GetFileNameWithoutExtension(path);

                report.Save(path);
                AutosaveReport(report);

                UserPreferences.LoadSavePath = Path.GetDirectoryName(path);

                return true;
            }

            return false;
        }

        void SaveCurrentReport()
        {
            if (SaveReport(m_Report, out var path))
            {
                EditorUtility.RevealInFinder(path);
                AnalyticsReporter.SendEvent(AnalyticsReporter.UIButton.Save, AnalyticsReporter.BeginAnalytic());
            }
        }

        void LoadReport()
        {
            var path = EditorUtility.OpenFilePanel(k_LoadFromFile, UserPreferences.LoadSavePath, "projectauditor");
            if (path.Length != 0)
            {
                if (LoadReportFromFile(path))
                {
                    m_ShowHomePage = false;
                    ShowPage(FindPage(PageId.Optimization));
                }
            }
        }

        bool LoadReportFromFile(string path)
        {
            Report newReport = Report.Load(path, out var errorMessage);
            var fileWasManuallySaved = path != GetAutosaveFilename();

            if (newReport == null)
            {
                if (fileWasManuallySaved)
                {
                    EditorUtility.DisplayDialog(k_LoadFromFile, k_LoadingFailedVersion + "\n" + errorMessage, "Ok");
                }
                else
                {
                    Debug.LogWarning(k_LoadingAutosaveFailedVersion + "\n" + errorMessage);
                    DeleteAutosave();
                }
                return false;
            }

            if (newReport.NumTotalIssues == 0)
            {
                if (fileWasManuallySaved)
                {
                    EditorUtility.DisplayDialog(k_LoadFromFile, k_LoadingFailed, "Ok");
                }
                else
                {
                    Debug.LogWarning(k_LoadingAutosaveFailed);
                    DeleteAutosave();
                }
                return false;
            }

            m_Report = newReport;
            if (fileWasManuallySaved)
                m_Report.DisplayName = Path.GetFileNameWithoutExtension(path);

            if (m_Report.IsForCurrentProject() == false)
            {
                if (fileWasManuallySaved || !String.IsNullOrEmpty(m_Report.SessionInfo.ProjectId))
                    EditorUtility.DisplayDialog(k_ReportMismatch, k_ReportMismatchDetail, "Ok");
            }

            if (m_ProjectAuditor == null)
                m_ProjectAuditor = new ProjectAuditor();

            m_LoadButtonAnalytic = AnalyticsReporter.BeginAnalytic();
            m_AnalysisState = AnalysisState.Valid;
            UserPreferences.LoadSavePath = Path.GetDirectoryName(path);
            m_ViewManager = null; // make sure ViewManager is reinitialized

            OnEnable();

            UpdateAssemblyNames();
            UpdateAssemblySelection();

            m_ViewManager.MarkViewColumnWidthsAsDirty();
            m_ViewManager.GetActiveView().SetSearch("");

            return true;
        }

        static string GetAutosaveFilename()
        {
            var projectPath = ProjectAuditor.ProjectPath;
            var libraryPath = Path.Combine(projectPath, "Library");

            return Path.Combine(libraryPath, k_ReportAutoSaveFilename);
        }

        internal static void AutosaveReport(Report report)
        {
            if (report?.IsValid() ?? false)
                report.Save(GetAutosaveFilename());
        }

        void TryLoadAutosavedReport()
        {
            var filename = GetAutosaveFilename();

            if (!File.Exists(filename))
            {
                return;
            }

            LoadReportFromFile(filename);
        }

        void DeleteAutosave()
        {
            var filename = GetAutosaveFilename();

            if (File.Exists(filename))
            {
                File.Delete(filename);
            }
        }

        public void AddItemsToMenu(GenericMenu menu)
        {
            menu.AddItem(Contents.PreferencesMenuItem, false, OpenPreferences);
            menu.AddItem(Contents.ProjectSettingsMenuItem, false, () => EditorInterop.OpenProjectAuditorProjectSettings());
        }

        static void OpenPreferences()
        {
            var preferencesWindow = SettingsService.OpenUserPreferences(UserPreferences.Path);
            if (preferencesWindow == null)
            {
                Debug.LogError($"Could not find Preferences for 'Analysis/{ProjectAuditor.DisplayName}'");
            }
        }

        [MenuItem("Window/Analysis/" + ProjectAuditor.DisplayName)]
        public static ProjectAuditorWindow ShowWindow()
        {
            var wnd = GetWindow(typeof(ProjectAuditorWindow)) as ProjectAuditorWindow;
            if (wnd != null)
            {
                wnd.minSize = new Vector2(LayoutSize.MinWindowWidth, LayoutSize.MinWindowHeight);
                wnd.titleContent = Contents.WindowTitle;
            }

            return wnd;
        }

        internal static void OnRulesPackageChanged()
        {
            foreach (var wnd in Resources.FindObjectsOfTypeAll<ProjectAuditorWindow>())
            {
                wnd.m_ProjectAuditor = new ProjectAuditor();
                wnd.Repaint();
            }
        }

        void SubscribeToNavigator()
        {
            ProjectAuditorNavigator.OnNavigationRequested -= OnNavigationRequested;
            ProjectAuditorNavigator.OnNavigationRequested += OnNavigationRequested;
        }

        void OnNavigationRequested()
        {
            ProcessNavigationRequest();
        }

        void ProcessNavigationRequest()
        {
            var requestedPage = ProjectAuditorNavigator.RequestedPage;
            if (requestedPage == PageId.None)
                return;

            if (m_ViewSelectionTreeView == null)
                return;

            var requestedTab = ProjectAuditorNavigator.RequestedHomeTab;
            ProjectAuditorNavigator.ClearRequest();

            if (requestedPage == PageId.Home && requestedTab.HasValue)
            {
                m_HomePage.SetSelectedTab(requestedTab.Value);
                GoToHomePage();
                return;
            }

            var page = FindPage(requestedPage);
            if (page != null)
            {
                OnSelectedPage(page);
                m_ViewSelectionTreeView.SelectPage(page);
            }
        }

        const string k_LoadFromFile = "Load from file";
        const string k_LoadingFailedVersion = "Report file is not compatible with this version of Project Auditor.  Please start a new analysis.";
        const string k_LoadingAutosaveFailedVersion = "Autosaved report file is not compatible with this version of Project Auditor.  Please start a new analysis.";
        const string k_LoadingFailed = "Loading report from file was unsuccessful.";
        const string k_LoadingAutosaveFailed = "Loading autosaved report from file was unsuccessful.";
        const string k_ReportMismatch = "Report is from another project";
        const string k_ReportMismatchDetail = "This report does not match the currently loaded project.  Some features may be unavailable.";
        const string k_SaveToFile = "Save report to projectauditor file";
        const string k_EnableOwners = "No Owners selected";
        const string k_EnableOwnersQuestion = "Enable analysis of user code and assets and continue?\n\nOwners can be individually toggled in the Project Auditor section of Preferences.";
        const string k_NoCodeSelected = "Invalid Code Analysis Areas";
        const string k_NoCodeSelectedMessage = "Please select either Editor, Player or both.";

        // UI styles and layout
        internal static class LayoutSize
        {
            const int kFilterContentsWidth = 320;

            public const int MinWindowWidth = 410;
            public const int MinWindowHeight = 640;
            public static readonly GUILayoutOption FilterOptionsLabelWidth = GUILayout.Width(104);
            public static readonly GUILayoutOption FilterOptionsContentsWidth = GUILayout.Width(kFilterContentsWidth);
            public static readonly GUILayoutOption FilterOptionsContentsHalfWidth = GUILayout.Width(kFilterContentsWidth / 2);
            public const int FilterOptionsEnumWidth = 50;
            public const float kTreeViewWidth = 204.0f;
        }

        static class Contents
        {
            public static readonly GUIContent WindowTitle = new GUIContent(ProjectAuditor.DisplayName);

            public static readonly GUIContent SaveButton = Utility.GetIcon(Utility.IconType.Save, "Save current report to projectauditor file");
            public static readonly GUIContent LoadButton = Utility.GetIcon(Utility.IconType.Load, "Load report from projectauditor file");
            public static readonly GUIContent LoadButtonDisabled = Utility.GetIcon(Utility.IconType.Load, $"Please install the rules package to load reports ({ProjectAuditorRulesPackage.Name}).");
            public static readonly GUIContent NewAnalysisButton = L10n.TextContentWithIcon("New Analysis", "Return to the Home page to start a new analysis. If you start a new analysis, the current report will be discarded.", "Refresh", null);
            public static readonly GUIContent CancelButton = L10n.TextContentWithIcon("Cancel Analysis", "Cancel the in-progress analysis", "Clear", null);

            public static readonly GUIContent HelpButton = Utility.GetIcon(Utility.IconType.Help, "Open Manual (in a web browser)");
            public static readonly GUIContent PreferencesMenuItem = L10n.TextContent("Preferences", $"Open User Preferences for {ProjectAuditor.DisplayName}", null, null);
            public static readonly GUIContent ProjectSettingsMenuItem = L10n.TextContent("Project Settings", $"Open Project Settings for {ProjectAuditor.DisplayName}", null, null);

            public static readonly GUIContent AssemblyFilter = L10n.TextContent("Assembly:", "Select assemblies to examine", null, null);
            public static readonly GUIContent AssemblyFilterSelect = L10n.TextContent("Select", "Select assemblies to examine", null, null);
            public static readonly GUIContent AreaFilter = L10n.TextContent("Areas:", "Select performance areas to display", null, null);
            public static readonly GUIContent AreaFilterSelect = L10n.TextContent("Select", "Select performance areas to display", null, null);

            public static readonly GUIContent Clear = new GUIContent("Clear");
            public static readonly GUIContent Refresh = new GUIContent("Refresh");

            public static readonly GUIContent ShaderVariants = new GUIContent("Variants", "Inspect Shader Variants");

            public static readonly string PendingAnalyzeInfoText = L10n.Tr("{0} analysis is still running in the background… (see more in Window > General > Progress)", null);
            public static readonly string AnalyzeInfoText = L10n.Tr("{0} analysis is not yet included in this report. Run analysis now?", null);
            public static readonly string AnalyzeButtonText = L10n.Tr("Start {0} Analysis", null);
            public static readonly string AnalysisInProgressText = L10n.Tr("Analysis is still running in the background (see more in Window > General > Progress)", null);

            public static readonly GUIContent OpenBackgroundTasks = L10n.TextContent("Open Background Tasks", null, null, null);
            public static readonly GUIContent ProjectAreaSelection = new GUIContent("Project Areas", "Select project areas to analyze.");
            public static readonly GUIContent PlatformSelection = new GUIContent("Platform", "Select the target platform.");
            public static readonly GUIContent CompilationModeSelection = new GUIContent("Compilation Mode", "Select the compilation mode.");
        }
    }
}
