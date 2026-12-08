using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using CharacterAnim2D;

namespace TideEcho.EditorTools
{
    /// <summary>
    /// 换了 Art/CharacterFullBody 下的帧之后，重新收集场景里和 NPC 预制体上的动画帧列表。
    /// 只重建帧列表，不动位置、对话、出现条件等其他配置。
    /// </summary>
    public static class TideEchoCharacterFrameRebuild
    {
        private const string NpcPrefabRoot = "Assets/_TideEcho/Resources/Prefabs/NPC";

        [MenuItem("Tide Echo/Art/Rebuild Character Frames (Scene + NPC Prefabs)")]
        public static void Rebuild()
        {
            int scene = 0, prefabs = 0;
            foreach (var animator in Object.FindObjectsOfType<CompositeCharacterAnimator>(true))
            {
                string id = TideEchoDemoSceneBuilder.InferCharacterId(animator.gameObject);
                if (string.IsNullOrEmpty(id)) continue;
                TideEchoDemoSceneBuilder.BuildCharacterFrameSets(animator, id);
                EditorUtility.SetDirty(animator);
                scene++;
            }
            if (scene > 0) EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());

            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { NpcPrefabRoot }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var root = PrefabUtility.LoadPrefabContents(path);
                bool changed = false;
                foreach (var animator in root.GetComponentsInChildren<CompositeCharacterAnimator>(true))
                {
                    string id = System.IO.Path.GetFileNameWithoutExtension(path);
                    TideEchoDemoSceneBuilder.BuildCharacterFrameSets(animator, id);
                    changed = true;
                }
                if (changed) { PrefabUtility.SaveAsPrefabAsset(root, path); prefabs++; }
                PrefabUtility.UnloadPrefabContents(root);
            }
            EditorSceneManager.SaveOpenScenes();
            AssetDatabase.SaveAssets();
            Debug.Log("[Tide Echo] Character frames rebuilt: " + scene + " scene animators, " + prefabs + " NPC prefabs.");
        }
    }
}
