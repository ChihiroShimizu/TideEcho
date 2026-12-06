using System;
using UnityEngine;

namespace TideEcho
{
    /// <summary>
    /// 全局事件中心：数据层（GameState / 背包 / 笔记 / 时间）只负责发事件，
    /// 表现层（HUD、背包界面、世界里按条件出现的 NPC 与调查点、目标）各自订阅。
    /// 事件可能在一帧内触发多次，订阅方应只标记 dirty，在 LateUpdate 里统一刷新一次。
    /// </summary>
    public static class GameEvents
    {
        /// <summary>剧情变量、旗标、时间、地点、周目变化。</summary>
        public static event Action StateChanged;
        public static event Action InventoryChanged;
        public static event Action NotebookChanged;
        public static event Action EquipmentChanged;
        public static event Action ObjectiveChanged;
        /// <summary>新周目开始（回溯完成后），参数为周目序号。</summary>
        public static event Action<int> LoopStarted;
        public static event Action<string> ToastRequested;

        public static void RaiseStateChanged() => StateChanged?.Invoke();
        public static void RaiseInventoryChanged() => InventoryChanged?.Invoke();
        public static void RaiseNotebookChanged() => NotebookChanged?.Invoke();
        public static void RaiseEquipmentChanged() => EquipmentChanged?.Invoke();
        public static void RaiseObjectiveChanged() => ObjectiveChanged?.Invoke();
        public static void RaiseLoopStarted(int loopIndex) => LoopStarted?.Invoke(loopIndex);

        /// <summary>请求在 HUD 上显示一条提示。</summary>
        public static void Toast(string message)
        {
            if (!string.IsNullOrEmpty(message)) ToastRequested?.Invoke(message);
        }

        /// <summary>读档等批量变化后，通知所有表现层整体刷新。</summary>
        public static void RaiseAll()
        {
            RaiseStateChanged();
            RaiseInventoryChanged();
            RaiseNotebookChanged();
            RaiseEquipmentChanged();
        }

        // 关闭 Domain Reload 进入 Play 时静态事件不会自动清空，这里手动清理，避免重复订阅。
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            StateChanged = null;
            InventoryChanged = null;
            NotebookChanged = null;
            EquipmentChanged = null;
            ObjectiveChanged = null;
            LoopStarted = null;
            ToastRequested = null;
        }
    }
}
