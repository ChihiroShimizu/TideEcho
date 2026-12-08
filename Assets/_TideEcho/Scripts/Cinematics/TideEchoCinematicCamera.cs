using DialogueStage;
using UnityEngine;

namespace TideEcho
{
    /// <summary>把 CameraFollow2D 包装成 DialogueStage 的演出镜头。</summary>
    public class TideEchoCinematicCamera : ICinematicCamera
    {
        private static CameraFollow2D Follow => Camera.main != null ? Camera.main.GetComponent<CameraFollow2D>() : null;

        public Transform Target
        {
            get => Follow != null ? Follow.target : null;
            set
            {
                var follow = Follow;
                if (follow != null && value != null) follow.target = value;
            }
        }

        public void RestoreDefaultTarget()
        {
            var follow = Follow;
            if (follow == null) return;
            var player = Object.FindObjectOfType<PlayerController2D>();
            if (player != null) follow.target = player.transform;
        }
    }
}

