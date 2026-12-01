using System.Collections.Generic;
using UnityEngine;

namespace TideEcho
{
    public class RewindNotebook : MonoBehaviour
    {
        [SerializeField] private List<string> entries = new List<string>();

        public IReadOnlyList<string> Entries => entries;

        public void AddEntry(string entry)
        {
            if (string.IsNullOrWhiteSpace(entry)) return;
            if (!entries.Contains(entry)) entries.Add(entry);
            TideEchoGame.Instance?.HUD?.Refresh(TideEchoGame.Instance.State, TideEchoGame.Instance.Inventory, this);
        }

        public string GetLatest()
        {
            return entries.Count == 0 ? "暂无记录" : entries[entries.Count - 1];
        }
    }
}
