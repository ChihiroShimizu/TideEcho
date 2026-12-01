#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TideEcho.EditorTools
{
    using TideEcho;

    /// <summary>
    /// 场景自动迁移：打开 Demo_TideEcho 时，如果它还在用旧的代码生成地图，
    /// 询问后自动换成美术地图区域（TideEchoAreaBuilder）并保存场景。
    /// 每次编辑器会话里选择"暂不"后不会再问；也可以随时用菜单手动执行。
    /// </summary>
    [InitializeOnLoad]
    public static class TideEchoSceneMigrations
    {
        private const string ScenePath = "Assets/_TideEcho/Scenes/Demo_TideEcho.unity";
        private const string SkipKey = "TideEcho.SceneMigrations.SkippedThisSession";

        static TideEchoSceneMigrations()
        {
            EditorApplication.delayCall += () => TryMigrate(SceneManager.GetActiveScene());
            EditorSceneManager.sceneOpened += (scene, mode) => EditorApplication.delayCall += () => TryMigrate(scene);
        }

        [MenuItem("Tide Echo/Map/Migrate Demo Scene To Painted Maps")]
        public static void MigrateNow()
        {
            SessionState.SetBool(SkipKey, false);
            var scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                EditorUtility.DisplayDialog("Tide Echo", "请先打开 " + ScenePath, "OK");
                return;
            }
            Migrate(scene);
        }

        private static void TryMigrate(Scene scene)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
            if (!scene.IsValid() || !scene.isLoaded || scene.path != ScenePath) return;
            if (SessionState.GetBool(SkipKey, false)) return;
            if (!NeedsAreaMigration()) return;

            bool ok = EditorUtility.DisplayDialog(
                "Tide Echo：更新地图",
                "Demo_TideEcho 还在使用旧的代码生成地图。\n\n" +
                "要换成美术地图（码头、照相馆外）并自动保存场景吗？\n" +
                "（旧地图物体会被删除；git 里可以随时找回。）",
                "更新并保存", "暂不");

            if (!ok)
            {
                SessionState.SetBool(SkipKey, true);
                Debug.Log("[Tide Echo][Migration] 已跳过地图迁移。之后可用菜单 Tide Echo/Map/Migrate Demo Scene To Painted Maps 执行。");
                return;
            }

            Migrate(scene);
        }

        private static bool NeedsAreaMigration()
        {
            if (GameObject.Find("Tilemap_ChapterOne_Harbor") != null) return true;
            return Object.FindObjectOfType<AreaManager>(true) == null;
        }

        private static void Migrate(Scene scene)
        {
            if (!TideEchoAreaBuilder.BuildAreas(false))
            {
                EditorUtility.DisplayDialog("Tide Echo", "地图迁移失败，详情见 Console。", "OK");
                return;
            }

            if (EditorSceneManager.SaveScene(scene))
            {
                Debug.Log("[Tide Echo][Migration] 已换成美术地图并保存：" + ScenePath);
                EditorUtility.DisplayDialog("Tide Echo", "已换成美术地图并保存场景。\n\n按 Play 试玩：从码头北侧道路可以走到照相馆。", "OK");
            }
            else
            {
                EditorUtility.DisplayDialog("Tide Echo", "地图已更新，但场景保存失败，请手动 Cmd+S。", "OK");
            }
        }
    }
}
#endif
