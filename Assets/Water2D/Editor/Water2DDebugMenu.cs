using UnityEditor;
using UnityEngine;

namespace Water2D.EditorTools
{
    public static class Water2DDebugMenu
    {
        [MenuItem("Tools/Water2D/Log Status")]
        private static void LogStatus()
        {
            var sb = new System.Text.StringBuilder("[Water2D] 状态\n");
            sb.AppendLine("Active = " + (WaterSurface2D.Active != null ? WaterSurface2D.Active.name + " / " + WaterSurface2D.Active.transform.parent?.name : "null"));
            sb.AppendLine("HasLight = " + Shader.GetGlobalFloat("_Water2DHasLight") + "  LightTex = " + Shader.GetGlobalTexture("_Water2DLightTex") + "  HasMask = " + Shader.GetGlobalFloat("_Water2DHasMask") + "  Time = " + Shader.GetGlobalFloat("_Water2DTime") + "  Sky = " + Shader.GetGlobalColor("_Water2DSkyColor"));
            foreach (var w in Object.FindObjectsOfType<WaterSurface2D>(true))
            {
                sb.Append("- ").Append(w.transform.parent != null ? w.transform.parent.name : w.name).Append(" enabled=").Append(w.isActiveAndEnabled).Append(" mask=").Append(w.waterMask != null ? w.waterMask.name : "null");
                foreach (var r in w.GetComponentsInChildren<MeshRenderer>(true))
                    sb.Append(" | ").Append(r.name).Append(" en=").Append(r.enabled).Append(" vis=").Append(r.isVisible).Append(" layer=").Append(r.sortingLayerName).Append(" order=").Append(r.sortingOrder).Append(" mat=").Append(r.sharedMaterial != null ? r.sharedMaterial.shader.name : "null");
                sb.AppendLine();
            }
            foreach (var mb in Object.FindObjectsOfType<MonoBehaviour>())
                if (mb.GetType().Name == "LumenWaterBridge" || mb.GetType().Name == "TideWater") sb.AppendLine("found " + mb.GetType().Name + " on " + mb.name);
            Debug.Log(sb.ToString());
        }
    }
}
