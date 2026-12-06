using System;
using System.Collections.Generic;
using UnityEngine;

namespace TideEcho
{
    /// <summary>
    /// 代码生成的 Sprite / Texture 统一缓存：同一个 key 全游戏只生成一次，所有使用者共享。
    /// 不允许在组件里各自 new Texture2D —— 一律通过这里取。
    /// </summary>
    public static class ProceduralSprites
    {
        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        public static int Count => Cache.Count;

        public static Sprite Get(string key, Func<Sprite> factory)
        {
            if (string.IsNullOrEmpty(key) || factory == null) return null;
            if (Cache.TryGetValue(key, out var sprite) && sprite != null) return sprite;

            sprite = factory();
            if (sprite != null)
            {
                sprite.name = "Procedural_" + key;
                if (sprite.texture != null) sprite.texture.name = sprite.name;
            }
            Cache[key] = sprite;
            return sprite;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Cache.Clear();
        }
    }
}
