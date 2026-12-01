using UnityEngine;

namespace TideEcho
{
    public class TimeLoopManager : MonoBehaviour
    {
        public Vector3 dockSpawnPosition = Vector3.zero;
        public Transform player;

        public void TriggerRewind(string reason)
        {
            var game = TideEchoGame.Instance;
            if (game == null) return;

            game.State.loopIndex++;
            game.State.tideMark++;
            game.State.currentTimeLabel = "8月12日 16:20";
            game.State.currentLocationLabel = "星见岛码头";
            game.Notebook.AddEntry("第 " + game.State.loopIndex + " 次回溯：" + reason);

            if (player != null) player.position = dockSpawnPosition;
            game.Dialogue?.StartNode("REWIND_TEST");
            game.HUD?.Refresh(game.State, game.Inventory, game.Notebook);
        }
    }
}
