using System.IO;
using UnityEngine;

namespace TideEcho
{
    public class SaveSystem : MonoBehaviour
    {
        private string SavePath => Path.Combine(Application.persistentDataPath, "tide_echo_save.json");

        public void Save(GameState state)
        {
            var json = JsonUtility.ToJson(state, true);
            File.WriteAllText(SavePath, json);
            TideEchoGame.Instance?.HUD?.ShowToast("已保存：" + SavePath);
        }

        public GameState Load()
        {
            if (!File.Exists(SavePath)) return new GameState();
            return JsonUtility.FromJson<GameState>(File.ReadAllText(SavePath));
        }
    }
}
