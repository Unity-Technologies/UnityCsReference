// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using UnityEngine;
using UnityEngine.UIElements;

namespace UnityEditor.Search
{
    class SearchIndexingWarningWindow : SearchElement
    {
        public static readonly string k_IndexingInProgressLabel = L10n.Tr("Indexing is still in progress. Some results may not be available until indexing is complete.", null);
        public static readonly string k_IndexingCanceledLabel = L10n.Tr("Indexing was canceled. Some results may not be available until indexing is restarted.", null);
        static readonly string k_RestartIndexingLabel = L10n.Tr("Restart Indexing", null);
        static readonly string k_RestartIndexingTooltip = L10n.Tr("Index the project again.", null);

        private SearchProgressBinding m_SpinnerAnimation;
        private Button m_Spinner;
        private Label m_Label;
        private Button m_RestartBtn;
        private Button m_CloseBtn;
        private bool m_IsDismissed;
        private bool? m_IsDbReady;
        private bool? m_CanRestart;

        public SearchIndexingWarningWindow(ISearchView viewModel, bool isWarningWindowDismissed)
            : base("SearchIndexingWarningWindow", viewModel)
        {
            m_Spinner = CreateButton("SearchIndexingWarningSpinner", GUIContent.none, () => { }, baseIconLabelClassName, "search-warning-spinner");
            m_SpinnerAnimation = new SearchProgressBinding(m_ViewModel, m_Spinner, () => m_IsDbReady.HasValue && !m_IsDbReady.Value && m_CanRestart != true);
            Add(m_Spinner);

            m_IsDismissed = isWarningWindowDismissed;

            m_Label = new Label(k_IndexingInProgressLabel);
            Add(m_Label);

            m_RestartBtn = CreateButton("SearchIndexingWarningRestart", k_RestartIndexingLabel, k_RestartIndexingTooltip, RestartIndexing, "search-warning-restart-button");
            m_RestartBtn.style.display = DisplayStyle.None;
            Add(m_RestartBtn);

            m_CloseBtn = CreateButton("SearchIndexingWarningClose", GUIContent.none, Close, "search-warning-close-button");
            m_CloseBtn.style.backgroundImage = Icons.clear;
            Add(m_CloseBtn);

            style.display = DisplayStyle.None;
        }

        public static string GetIndexingWarningLabel()
        {
            return SearchIndexingService.CanRestartIndexing() ? k_IndexingCanceledLabel : k_IndexingInProgressLabel;
        }

        public bool CheckIndexing()
        {
            if (m_IsDismissed)
                return m_IsDismissed;

            var dbReady = SearchIndexingService.IsIndexReady();
            if (dbReady != m_IsDbReady)
            {
                m_IsDbReady = dbReady;
                style.display = dbReady ? DisplayStyle.None : DisplayStyle.Flex;
            }

            // A canceled indexing will not complete by itself, so offer to restart it instead of showing it as in progress.
            var canRestart = !dbReady && SearchIndexingService.CanRestartIndexing();
            if (canRestart != m_CanRestart)
            {
                m_CanRestart = canRestart;
                m_Label.text = canRestart ? k_IndexingCanceledLabel : k_IndexingInProgressLabel;
                m_RestartBtn.style.display = canRestart ? DisplayStyle.Flex : DisplayStyle.None;
            }

            if (m_IsDbReady.HasValue && !m_IsDbReady.Value)
            {
                m_SpinnerAnimation.Update();
            }
            return m_IsDismissed;
        }

        void RestartIndexing()
        {
            SearchIndexingService.RestartIndexing();
            CheckIndexing();
        }

        void Close()
        {
            m_IsDismissed = true;
            style.display = DisplayStyle.None;
        }
    }
}
