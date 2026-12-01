// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace UnityEditor.Build.Analysis
{
    internal static class SortSelectionUtility
    {
        /// <summary>
        /// Re-sorts a list view's rows in place and keeps the selection on the same item.
        /// </summary>
        /// <remarks>
        /// A ListView keeps its selection by row index, so sorting the rows in place would leave the
        /// highlight on whatever item lands in that row. The selection is moved without notification
        /// because the selected item does not change, and scrolled into view only if the sort moved it out.
        /// </remarks>
        /// <param name="listView">A single-selection list view whose items source is <paramref name="rows"/>.</param>
        /// <param name="rows">The rows the list view shows, each a distinct item.</param>
        /// <param name="sort">Sorts <paramref name="rows"/> in place.</param>
        public static void SortKeepingSelection(MultiColumnListView listView, List<int> rows, Action sort)
        {
            var selectedRow = listView.selectedIndex;
            var hasSelection = selectedRow >= 0 && selectedRow < rows.Count;
            var selectedItem = hasSelection ? rows[selectedRow] : -1;

            sort();

            if (hasSelection)
            {
                selectedRow = rows.IndexOf(selectedItem);
                listView.SetSelectionWithoutNotify(new[] { selectedRow });
            }

            listView.RefreshItems();

            if (hasSelection)
                listView.ScrollToItem(selectedRow);
        }
    }
}
