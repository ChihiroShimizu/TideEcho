# 运行时架构与约定

## 分层

| 层 | 内容 | 规则 |
|---|---|---|
| 数据 | `GameState`（周目/时间/变量/旗标）、`InventorySystem`、`RewindNotebook` | 只改数据并发事件，不引用任何 UI |
| 规则 | `StoryLogic`（条件 / 效果）、`TimeLoopManager`（时间、潮钟、回溯）、`DialogueManager` | 通过数据层改状态；不直接刷新界面 |
| 表现 | `HUDController`、`InventoryPanelController`、`ReusableDialogueView`、生成器（NPC / 调查点）、`ObjectiveSystem` | 订阅 `GameEvents`，收到事件只标 dirty，在 `LateUpdate` 里每帧最多刷新一次 |

## 事件（`Core/GameEvents.cs`）

| 事件 | 谁发 | 谁收 |
|---|---|---|
| `StateChanged` | `GameState.SetInt / SetFlag / SetClock / SetLocation / ResetLoop` | HUD、目标、NPC/调查点显示条件 |
| `InventoryChanged` | `InventorySystem` | HUD、背包界面、装备校验、显示条件、目标 |
| `NotebookChanged` | `RewindNotebook` | HUD、背包“线索”页 |
| `EquipmentChanged` | `PlayerToolController` | HUD、背包界面 |
| `ObjectiveChanged` | `ObjectiveSystem` | HUD |
| `LoopStarted` | `TimeLoopManager` | （预留：周目开场演出、统计） |
| `ToastRequested` | 任何系统调用 `GameEvents.Toast(...)` | HUD |

禁止：在系统里直接调用 `HUD.Refresh / HUD.ShowToast`、`FindObjectOfType<HUDController>`。

## 资源复用

- **程序生成的贴图**一律经 `Rendering/ProceduralSprites.Get(key, factory)`，同一个 key 全局只生成一次。
  - 交互光晕 / 光圈 / 闪光：3 张（`hint.*`）
  - 地图拾取图标：按类别 6 张（`PickupIconFactory`：贝壳、相机、照片、底片、纸张、碎片）
- **反复出现的 UI 元素**用 `Core/Pooling/ComponentPool<T>`：背包格子（`InventoryCellView`）、对话选项按钮。
- **交互点视觉层**在 prefab 里（`InteractionVisual / ItemIcon + InteractionAuraVfx / SoftRing + Sparkle_*`），
  由 `Tide Echo/Setup/Apply Structure Upgrade` 写入；运行时只赋贴图。prefab 缺失时才兜底生成并警告。
- NPC、调查点在启动时一次性生成；周目切换、日程变化只切换显示，不销毁重建。

## 数据驱动

| 数据 | 位置 | 说明 |
|---|---|---|
| 对话 / 剧情 | `Data/demo_dialogue.json` | 节点 `branches`、`effects`；效果新增 `travel`（对话结束后切换区域） |
| 目标 | `Resources/Story/objectives.json` | 从上到下取第一条条件满足的；最后一条无条件兜底 |
| NPC 与日程 | `Resources/NPC/ChapterOneNpcs.asset` | 同一角色多个时段 = 多条定义，`spawnId` 区分，`showWhen` 写条件 |
| 调查点 | `Resources/Interaction/ChapterOneInteractables.asset` | 也支持 `showWhen` |
| 区域与坐标 | `Data/areas.json` | NPC 按 `spawnId`（否则 `characterId`）匹配位置 |

条件可用的只读变量：`day`（日期）、`minute`（当天分钟，22:00 = 1320）。

## 第 0 周目简化闭环（当前实现）

1. 码头捡贝壳 → 照相馆见璃（`S00_02`）→ 暗房找到便条（旗标 `note_found`），璃约好 22:30 旧甲板。
2. 跟璃说“准备好了”→ 时间跳到 22:30，自动移动到码头 `west_deck`。白天的 NPC 隐藏，夜里的璃、航的回声出现。
3. 和航的回声对话 → `S00_BELL`：时间设为 8/14 23:17 → 潮钟第七响 → 回溯。
4. 第 1 周目开场 `S01_00_LOOP_START` → 去照相馆抢先说出璃的台词（`S01_02`）→ 带贝壳锚定 → 同样在夜里旧甲板结束本轮。

之后补地图（潮灯屋、西岸夜）时，只需要改对话数据、`areas.json` 和 NPC 日程，不需要改代码。
