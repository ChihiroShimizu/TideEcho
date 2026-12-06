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

## 碰撞（俯视角）

- 玩家只在**脚底**碰撞：`CapsuleCollider2D` 水平 0.5×0.26，偏移 (0, -0.34)。头和身体可以和箱子、墙在画面上重叠，脚不能踩进去。
- 障碍物在行走遮罩里按**整个物体**挖掉（不再只挡下半截）。来源：`Tools/MapAuthoring/<area>_walk.py` 的 `BLOCK`；
  `render.py` 生成遮罩，`reach.py`（已按脚底碰撞建模）检查所有点可达。FlowValidator 的寻路也用同样的脚底盒子。

## 装备

| 装备 | 获取 | 使用（Q / 左键） | 作用对象 |
|---|---|---|---|
| 旧相机 | 照相馆 `CAMERA_TUTORIAL` | 快门动画 → 全屏白闪 + 闪光特效 | `requiredTool = Camera` 的点（灯柱下的残影） |
| 撬棍 | 码头右侧平台 `GET_CROWBAR` | 挥击动画 → 火花 + 震屏 | `requiredTool = Melee` 的点（钉死的木箱） |
| 手电筒 | 码头候船亭 `GET_FLASHLIGHT` | 开 / 关；光锥在夜色里挖出亮区 | `hiddenUntilLit` 的点只有被照到才显形、可调查（木板缝里的蓝光） |
| 裂纹贝壳 | 码头 | 共鸣光环 | 记录异常 |

- 调查点数据新增 `requiredTool`、`hiddenUntilLit`；对着需要工具的点按 E 会提示“需要「X」/ 装备后按 Q”。
- 实现：`Player/ToolUseSystem`（动作 + 判定）、`Rendering/VfxPool` + `OneShotSprite`（一次性特效对象池）、
  `UI/ScreenFlash`、`World/NightLighting`（夜色遮罩，Visible Outside Mask）、玩家子物体 `FlashlightCone`（SpriteRenderer + SpriteMask）。
- 特效贴图在 `Art/VFX/Processed/`：由原始 VFX 图离线处理（亮度转透明、裁掉拼图边缘），光锥和白图也是离线烘焙的，运行时不生成贴图。

## 存档点、回溯断点与回溯演出

- **存档点**（`Resources/Story/checkpoints.json`，顺序 = 剧情时间顺序 = 序号）：
  `dock_arrival`（码头·抵岛，周目起点，无需快照）→ `photo_shop`（照相馆 S00_02 / S01_02）→ `darkroom`（暗房 S00_05 / S01_02 的选择）→ `night_deck`（与璃约定后到旧甲板）。
  对话效果 `{"op":"checkpoint","key":"photo_shop"}` 标记到达；**快照在对话结束、传送完成后的下一帧才拍**，所以同一节点里的 time / travel / item 都会包含在内。
- **快照**（`CheckpointSnapshot`）：本周目状态副本、背包、区域与坐标，存在 `PersistentState.checkpoints`（跨周目、随存档写盘）；同一存档点再次到达会覆盖。
  “本周目到达过哪些存档点”是本周目旗标 `cp:<id>`，回到早先的存档点后自然只剩当时已到达的那些。
- **回溯断点** = 存档点序号（持久变量 `breakpoint`）。回溯永远不早于断点。
- **可调规则**：`IRewindRule.Plan(RewindContext) → RewindPlan`。默认实现 `RewindSettings`（`Resources/Story/RewindSettings.asset`）：
  - `stepsBack`：每次退回几个存档点（从本周目最后到达的算起，最少到断点）；0 = 直接退到断点。
  - `breakpointAdvance`：每次回溯后断点后移几个存档点；0 = 断点不动。
  - `failWhenCaught`：关掉后被追上时改为回到最后到达的存档点（简单模式 / 调试）。
  需要完全不同的规则时实现 `IRewindRule` 赋给 `TimeLoopManager.Rule`，回溯流程不用改。
- **失败**：断点 > 本周目最后到达的存档点（断点追上了现在）→ 红色演出 + `BAD_END_BREAKPOINT` → 重新开始新游戏。
- 回到起点播放 `S01_00_LOOP_START`；回到其他存档点播放该存档点的 `rewindNodeId`，默认 `REWIND_TO_CHECKPOINT`。
  台词 token：`{time}`、`{checkpoint}`（本周目最后到达的存档点）、`{breakpoint}`、`{loop}`。
- 回溯演出（`RewindTransitionView`，独立 Canvas）：潮流裂隙 + 白闪 → 倒带时钟脉动、时间从“现在”滚回存档点时间、标题“第 N 周目 · 回到 <存档点>” → 淡出。演出期间锁定输入、背包与存档。

## 调试菜单（Play 模式）

`Tide Echo/Debug (Play Mode)`：给全部装备、切到夜里、立即潮钟回溯、让断点追上、跳到约定夜晚、强制关闭对话、到达下一个存档点、调 stepsBack / breakpointAdvance（直接改 RewindSettings 资源）、打印存档点与快照、打印状态（含工具目标点的位置 / 照亮状态）。
