using System;
using System.Collections.Generic;
using UnityEngine;
using DialogueStage;

namespace TideEcho
{
    /// <summary>
    /// 剧情道具：按条件出现 / 消失的封锁线、障碍物等（Resources/Story/story_props.json）。
    /// 坐标是地图像素（左上角为原点），和 areas.json 一致；不随 Build Areas 重建而丢失。
    /// </summary>
    public class StoryPropDirector : MonoBehaviour
    {
        public const string ConfigPath = "Story/story_props";

        [Serializable] private class PropFile { public PropDef[] props; }

        [Serializable]
        private class PropDef
        {
            public string id;
            public string area;
            public float[] rect;           // x0, y0, x1, y1（像素）
            public string sprite;          // Resources 路径，可留空（只有碰撞）
            public bool solid = true;
            public bool tile = true;       // 精灵沿宽度平铺
            public int sortingOrder = 4;
            public float lightRadius;      // > 0：在这里放一个小光源（世界单位）
            public float lightIntensity = 1.6f;
            public string lightColor = "#cfe0ff";
            public DialogueCondition[] showWhen;
        }

        private readonly List<(GameObject go, DialogueCondition[] when)> _props = new List<(GameObject, DialogueCondition[])>();
        private bool _built;
        private bool _dirty = true;

        private void OnEnable()
        {
            GameEvents.StateChanged += MarkDirty;
            GameEvents.InventoryChanged += MarkDirty;
            GameEvents.LoopStarted += OnLoop;
        }

        private void OnDisable()
        {
            GameEvents.StateChanged -= MarkDirty;
            GameEvents.InventoryChanged -= MarkDirty;
            GameEvents.LoopStarted -= OnLoop;
        }

        private void MarkDirty() => _dirty = true;
        private void OnLoop(int _) => _dirty = true;

        private void Update()
        {
            if (!_built) Build();
            if (!_dirty || TideEchoGame.Instance == null) return;
            _dirty = false;
            foreach (var p in _props)
                if (p.go != null) p.go.SetActive(StoryLogic.Check(p.when));
        }

        private void Build()
        {
            _built = true;
            var asset = Resources.Load<TextAsset>(ConfigPath);
            if (asset == null || AreaManager.Instance == null) return;
            var file = JsonUtility.FromJson<PropFile>(asset.text);
            if (file?.props == null) return;

            foreach (var def in file.props)
            {
                var area = AreaManager.Instance.GetArea(def.area);
                if (area == null || def.rect == null || def.rect.Length < 4)
                {
                    Debug.LogWarning("[Tide Echo] 剧情道具配置有误：" + def.id);
                    continue;
                }
                Vector2 a = area.PixelToWorld(def.rect[0], def.rect[1]);
                Vector2 b = area.PixelToWorld(def.rect[2], def.rect[3]);
                Vector2 center = (a + b) * 0.5f;
                Vector2 size = new Vector2(Mathf.Abs(b.x - a.x), Mathf.Abs(b.y - a.y));

                var go = new GameObject("StoryProp_" + def.id);
                go.transform.SetParent(area.transform, false);
                go.transform.position = new Vector3(center.x, center.y, 0f);

                if (def.solid)
                {
                    var box = go.AddComponent<BoxCollider2D>();
                    box.size = size;
                }

                var sprite = string.IsNullOrEmpty(def.sprite) ? null : Resources.Load<Sprite>(def.sprite);
                if (sprite != null)
                {
                    var sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = sprite;
                    sr.sortingOrder = def.sortingOrder;
                    if (def.tile)
                    {
                        // 沿宽度平铺，高度用精灵原高的两倍（封锁带之类的细长条）
                        sr.drawMode = SpriteDrawMode.Tiled;
                        sr.tileMode = SpriteTileMode.Continuous;
                        sr.size = new Vector2(size.x, sprite.bounds.size.y * 2f);
                    }
                    else
                    {
                        var s = sprite.bounds.size;
                        go.transform.localScale = new Vector3(size.x / Mathf.Max(0.01f, s.x), size.y / Mathf.Max(0.01f, s.y), 1f);
                    }
                }
                if (def.lightRadius > 0f)
                {
                    // 挂在独立子物体上，避免被道具矩形的缩放拉伸
                    var lgo = new GameObject("Light");
                    lgo.transform.SetParent(go.transform, false);
                    var light = lgo.AddComponent<Lumen2D.LumenLight>();
                    light.mode = Lumen2D.LumenLightMode.Always;
                    light.radius = def.lightRadius;
                    light.intensity = def.lightIntensity;
                    light.inner = 0.2f;
                    light.color = ColorUtility.TryParseHtmlString(def.lightColor, out var lc) ? lc : new Color(0.8f, 0.88f, 1f);
                }
                _props.Add((go, def.showWhen));
            }
            _dirty = true;
        }
    }
}
