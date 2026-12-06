using System;
using System.Collections.Generic;
using UnityEngine;

namespace TideEcho
{
    /// <summary>
    /// 通用组件对象池：用于会被反复生成/回收的同类对象（背包格子、对话选项按钮等）。
    /// Get 取出一个激活的实例；ReleaseAll 把本轮用过的全部隐藏并放回池中，下次复用。
    /// 模板本身不会被修改，也不会被放进池里。
    /// </summary>
    public sealed class ComponentPool<T> where T : Component
    {
        private readonly T _template;
        private readonly Transform _parent;
        private readonly Stack<T> _free = new Stack<T>();
        private readonly List<T> _active = new List<T>();

        public ComponentPool(T template, Transform parent)
        {
            _template = template;
            _parent = parent;
        }

        public IReadOnlyList<T> Active => _active;
        public int ActiveCount => _active.Count;
        public bool IsValid => _template != null && _parent != null;

        public T Get()
        {
            if (!IsValid) return null;

            T item = null;
            while (_free.Count > 0 && item == null) item = _free.Pop(); // 跳过已被外部销毁的实例
            if (item == null) item = UnityEngine.Object.Instantiate(_template, _parent);

            item.gameObject.SetActive(true);
            item.transform.SetAsLastSibling();
            _active.Add(item);
            return item;
        }

        public void ReleaseAll(Action<T> onRelease = null)
        {
            foreach (var item in _active)
            {
                if (item == null) continue;
                onRelease?.Invoke(item);
                item.gameObject.SetActive(false);
                _free.Push(item);
            }
            _active.Clear();
        }

        /// <summary>单独归还若干实例（例如各自播放结束的特效）。</summary>
        public void Release(IReadOnlyList<T> items)
        {
            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                if (item == null || !_active.Remove(item)) continue;
                item.gameObject.SetActive(false);
                _free.Push(item);
            }
        }

        /// <summary>销毁池里所有实例（场景切换、编辑器清理时用）。</summary>
        public void DestroyAll()
        {
            ReleaseAll();
            while (_free.Count > 0)
            {
                var item = _free.Pop();
                if (item == null) continue;
                if (Application.isPlaying) UnityEngine.Object.Destroy(item.gameObject);
                else UnityEngine.Object.DestroyImmediate(item.gameObject);
            }
        }
    }
}
