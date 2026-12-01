// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Unity.ProjectAuditor.Editor.Core
{
    internal abstract class Exporter : IDisposable
    {
        protected StreamWriter m_StreamWriter;

        public void Export(string path, IssueCategory category, IEnumerable<ReportItem> issues, Func<ReportItem, bool> predicate = null)
        {
            var layout = IssueLayout.GetLayout(category);
            if (layout == null)
            {
                Debug.LogWarning($"Could not find issue layout for category {category}");
            }
            else
            {
                m_StreamWriter = new StreamWriter(path);

                WriteHeader(layout);
                foreach (var issue in issues)
                {
                    if (predicate == null || predicate(issue))
                        WriteIssue(layout, issue);
                }
                WriteFooter(layout);
            }
        }

        public void Dispose()
        {
            if (m_StreamWriter == null)
                return;

            m_StreamWriter.Flush();
            m_StreamWriter.Close();
        }

        public virtual void WriteFooter(IssueLayout layout) {}

        public abstract void WriteHeader(IssueLayout layout);

        protected abstract void WriteIssue(IssueLayout layout, ReportItem issue);
    }
}
