using CharacterAnim2D;
using UnityEditor;
using UnityEngine;

namespace TideEcho.EditorTools
{
    /// <summary>
    /// 告诉通用动画模块：潮汐回声的角色帧放在 Assets/_TideEcho/Art/CharacterFullBody/角色id/。
    /// 角色的 framesFolder 没填时，按物体名推断角色 id。
    /// </summary>
    [InitializeOnLoad]
    public static class TideEchoCharacterFrameFolders
    {
        public const string Root = "Assets/_TideEcho/Art/CharacterFullBody/";

        static TideEchoCharacterFrameFolders()
        {
            CompositeCharacterAnimator.EditorFramesFolderResolver = Resolve;
        }

        private static string Resolve(CompositeCharacterAnimator animator)
        {
            string id = InferCharacterId(animator != null ? animator.gameObject : null);
            return string.IsNullOrEmpty(id) ? "" : Root + id;
        }

        public static string InferCharacterId(GameObject go)
        {
            if (go == null) return "";
            string name = go.name;
            if (name.Contains("Sumito") || name.Contains("澄人")) return "sumito_kaibara";
            if (name.Contains("七濑璃")) return "ruri_nanase";
            if (name.Contains("回声璃")) return "echo_ruri";
            if (name.Contains("七濑航")) return "wataru_nanase";
            if (name.Contains("久我")) return "renji_kuga";
            if (name.Contains("白石")) return "nagi_shiraishi";
            if (name.Contains("御堂")) return "masago_mido";
            return "";
        }
    }
}

