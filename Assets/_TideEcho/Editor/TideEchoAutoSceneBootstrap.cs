#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace TideEcho.EditorTools
{
    [InitializeOnLoad]
    public static class TideEchoAutoSceneBootstrap
    {
        private const string ScenePath = "Assets/_TideEcho/Scenes/Demo_TideEcho.unity";
        private const string SessionKey = "TideEcho.AutoSceneBootstrap.GeneratedThisSession";

        static TideEchoAutoSceneBootstrap()
        {
            EditorApplication.delayCall += TryGenerateSceneOnce;
        }

        private static void TryGenerateSceneOnce()
        {
            if (SessionState.GetBool(SessionKey, false)) return;
            SessionState.SetBool(SessionKey, true);

            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
            {
                Debug.Log("[Tide Echo] Demo scene already exists: " + ScenePath);
                return;
            }

            Debug.Log("[Tide Echo] Demo scene not found. Auto-generating scene, map, NPCs, and boundary walls...");
            TideEchoDemoSceneBuilder.BuildDemoSceneInternal(false);
        }
    }
}
#endif
