using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace TideEcho
{
    [System.Serializable]
    public class SaveData
    {
        public int version = 2;
        public GameState state;
        public List<string> itemIds = new List<string>();
        public List<string> notebookEntries = new List<string>();
    }

    public class SaveSystem : MonoBehaviour
    {
        private string SavePath => Path.Combine(Application.persistentDataPath, "tide_echo_save.json");

        public void Save(GameState state, InventorySystem inventory, RewindNotebook notebook)
        {
            var data = new SaveData
            {
                state = state,
                itemIds = inventory != null ? inventory.Snapshot() : new List<string>(),
                notebookEntries = notebook != null ? notebook.Snapshot() : new List<string>()
            };

            File.WriteAllText(SavePath, JsonUtility.ToJson(data, true));
            TideEchoGame.Instance?.HUD?.ShowToast("已保存");
            Debug.Log("[Tide Echo] 存档位置：" + SavePath);
        }

        /// <summary>没有存档或存档是 v0.2 旧格式时返回 null。</summary>
        public SaveData Load()
        {
            if (!File.Exists(SavePath)) return null;
            var data = JsonUtility.FromJson<SaveData>(File.ReadAllText(SavePath));
            if (data == null || data.version < 2 || data.state == null) return null;
            return data;
        }
    }
}
