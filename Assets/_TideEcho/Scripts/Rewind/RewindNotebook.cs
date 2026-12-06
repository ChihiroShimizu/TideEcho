using System.Collections.Generic;
using UnityEngine;

namespace TideEcho
{
    /// <summary>回溯笔记：澄人的记忆，跨周目保留，不随回溯清空。</summary>
    public class RewindNotebook : MonoBehaviour
    {
        [SerializeField] private List<string> entries = new List<string>();

        public IReadOnlyList<string> Entries => entries;

        public void AddEntry(string entry)
        {
            if (string.IsNullOrWhiteSpace(entry)) return;
            if (entries.Contains(entry)) return;
            entries.Add(entry);
            GameEvents.RaiseNotebookChanged();
        }

        public string GetLatest()
        {
            return entries.Count == 0 ? "暂无记录" : entries[entries.Count - 1];
        }

        public List<string> Snapshot()
        {
            return new List<string>(entries);
        }

        public void Restore(IEnumerable<string> saved)
        {
            entries.Clear();
            if (saved != null) entries.AddRange(saved);
            GameEvents.RaiseNotebookChanged();
        }
    }
}
