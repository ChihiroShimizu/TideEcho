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

## 回溯点、潮位与回溯演出

- **回溯点**（`Resources/Story/checkpoints.json`，顺序 = 剧情时间顺序）= 每次危机前的关键决策节点：
  `dock_arrival`（码头·汽笛，起点）→ `darkroom_choice`（S01_02 暗房·抉择）→ `night_plan`（NIGHT_PLAN 入夜·约定）→ `cave_gate`（CAVE_GATE_PLAN 礁洞·潮位门前）。
  决策节点的 effects 里写 `{"op":"checkpoint","key":"night_plan"}`（放在 time / location 之后、选项之前），**当场**拍快照；同节点排队的 travel 会按目的地记录位置。
  回到这个回溯点后重新打开 `rewindNodeId`（通常就是决策节点本身），玩家可以重新选择。
- **关键线索**：每个回溯点有 `clues`（`conditions` 全满足 + `anyOf` 任一满足 = 拿到），拿到 `need` 条算这一段做完。
- **快照**（`CheckpointSnapshot`）：本周目状态副本、背包、区域与坐标，存在 `PersistentState.checkpoints`（跨周目、随存档写盘）。
  “本周目到达过”是本周目旗标 `cp:<id>`，回到更早的回溯点后自然只剩当时已到达的那些。
- **回到哪里**：危机失败（`rewind` 效果，BadEnd / Interruption）或潮钟时，在本周目到达过的回溯点里找第一个“关键线索没拿到”的；都拿到了就回到最近的一个。
- **潮位**：潮痕 `tideMark` = 回溯海岸上的潮位。每次回溯 + `rewindCost`；剧情也能加（让同伴涉险等）。回溯后潮位到 `tideMax` = 浸透 → `BAD_END_E`（潮水浸透）→ 重新开始新游戏。
  剧情里把潮位加满不会立刻结束，只是下一次回溯必然浸透。
- **危机解决退潮**：对话效果 `crisisCleared`（key = 危机 id）→ `TimeLoopManager.MarkCrisisCleared` → `IRewindRule.TideAfterCrisisCleared(id, tide, firstClear)` 决定新潮位。
  默认（RewindSettings）：`resetTideOnCrisisCleared` 开、`tideAfterCrisisCleared` = 0（从头计算）、`resetOnlyOnFirstClear` 开（为补线索回到更早的回溯点、重解同一危机时不再退潮）。
  “解决过”记在跨周目旗标 `crisis_cleared:<id>`。目前的危机 id：`s00_west_stealth`（S00_04_ECHO）、`west_blockade`（CAVE_GATE_PLAN，所有过封锁的路线都汇到这里）、`reef_gate`（S01_05_RECORDING）。
- **周目**：`loopIndex` 每次回溯 +1（危机失败和剧情回溯都算），台词里用 `{loop}`，不要写死数字。
- **可调规则**：`IRewindRule.Plan(RewindContext) → RewindPlan{targetIndex, tideCost}`。默认实现 `RewindSettings`（`Resources/Story/RewindSettings.asset`）：
  `tideMax`（浸透线，默认 10）、`rewindCost`（每次回溯涨多少，默认 2）、`extraCostPerStepBack`（每多退一个回溯点额外涨多少，默认 0）、
  `prologueBellFree` / `storyRewindFree`（序章潮钟、剧情回溯 `rewind:Story` 不涨潮）、`rewindToFirstIncomplete`（关掉 = 总是回到最近的回溯点）。
  需要完全不同的规则时实现 `IRewindRule` 赋给 `TimeLoopManager.Rule`，回溯流程不用改。
- **演出**：`RewindTransitionView`（潮流裂隙 + 白闪）→ 白光退去露出 `TideShoreView`（夜里的海岸，澄人背对镜头，潮线从上一次的潮位涨到新潮位，字幕“回到「回溯点」/ 还缺：…”）
  → 白光盖住、恢复快照 → 倒带时钟、时间滚回回溯点 → 淡出。浸透时潮线越过脚面、画面变暗。两个视图都是 `Tide Echo/Setup/Setup Screen Effects UI` 生成的场景 UI，海岸贴图在 `Art/UI/rewind_shore/`。
- 台词 token：`{time}`、`{checkpoint}`（本周目最后到达的回溯点）、`{tide}`（潮位）、`{loop}`。

## 序章用到的系统

- **潜行**（`Scripts/Stealth/`）：`StealthDirector`（场景里一个，结构工具生成）读 `Resources/Story/stealth_west.json`。坐标全部是地图像素坐标，由 `MapArea.PixelToWorld` 换算。
  本周目旗标 `activeFlag` 为真且玩家在 `areaId` 区域时生效：巡查（复用 NPC prefab，去掉交互，复制玩家的手电光锥当视野）沿 `guardPath` 巡逻；
  视野锥 / 跑步声 / 渔船甲板声 / 礁石滩打滑声让怀疑值上升（头顶 ? / !），满了 = 被抓 → 播放该路线的 `caughtNodeId` → 赶回 `startSpawn`，路线旗标 `stealth_blocked_<id>` + 黄黑封锁线（带碰撞）；全部封锁后再被抓 → `forcedNodeId`。走到 `goal` → `goalNodeId`。
- **手电电量**：`ToolUseSystem.Battery`（开着耗、关掉恢复，耗尽自动关），HUD 上 `FlashlightBatteryView`（持有手电时显示）。对话效果 `refillBattery`。
- **凝视**：调查点定义里 `gazeSeconds / gazeNodeId / gazeWhen` → 运行时加 `GazeTrigger`：站在旁边不动、无对话持续 N 秒触发一次（旗标 `gazed_<节点>`）。
- **CG / 闪回**：`CgView`（对话框下面一层），对话效果 `{"op":"cg","key":"cg_05_tide_mother_core","text":"blue"}`；`key` 为 `black` 是黑幕、`off` 关闭。回溯和新游戏时自动清掉。对话效果 `screenFlash`（text=white/blue/red/black，value=毫秒）。
- **区域夜色**：`areas.json` 的 `nightDarkness`（0–1）乘到夜色遮罩上：本身画成夜景的地图（西岸夜 0.6、祭典 0.25）和室内（潮灯屋 0.35）调低。
- 区域搭建菜单不再在对话框里放完整报告：macOS 原生对话框遇到很长的中文文本会让编辑器崩溃（NSInvalidArgumentException），报告只打到 Console。

## 调试菜单（Play 模式）

`Tide Echo/Debug (Play Mode)`：给全部装备、切到夜里、立即潮钟回溯、模拟危机失败、潮位设到浸透前一格 / 清零、调回溯代价与浸透线（直接改 RewindSettings 资源）、跳到约定夜晚、强制关闭对话、到达下一个回溯点、打印回溯点 / 线索 / 快照与“失败会回到哪”；序章跳转（潮灯屋、西岸潜行、送潮夜）与潜行状态、打印状态（含工具目标点的位置 / 照亮状态）。

## 第一章场景与剧情系统（2026-12-07）

- **区域**（Data/areas.json，碰撞遮罩在 Art/Maps/Collision/）：码头 harbor → 照相馆外 shop →（店门）暗房 darkroom /（左边小路顶）诊所 clinic →（左侧小间）长期病房 ward /（马路右边）潮灯屋外 inn_exterior → 潮灯屋一楼 inn；西岸防波堤 west_night（序章潜行 + 第一章封锁线）；西岸礁洞 reef_cave。
  新图的碰撞以美术给的草稿遮罩为底，按可达性检查补宽了窄处（西岸三条潜行路线、礁洞左阀门、潮灯屋外广场、大厅相框）。
- **配置工具**：`Tide Echo/Setup/Chapter One Content` 可重复运行——登记第一章 NPC / 调查点（位置仍由 areas.json 决定）、刷新 CG 库、回溯海岸美术、相机背景色，最后重建区域。
- **剧情道具** `StoryPropDirector`：Resources/Story/story_props.json，按条件出现的实体（例：西岸封锁带，`west_pass` 后消失）。坐标用地图像素，Build Areas 重建不会丢。
- **暗房底片谜题** `NegativeSortPanel`：对话效果 `negatives`（key = 排对后的节点）。背景是 cg_12 看片台，四张底片按钟上时间 16:20 → 16:47 → 17:14 → 17:41 排；鼠标或 1–4 / 退格 / 回车 / Esc。
- **潮位门计时** `TideGateTimer`：对话效果 `tideTimer`（value = 秒，key = 超时节点；value 0 停止）。对话、转场、回溯、谜题界面打开时暂停；新周目自动停止。
- **章节标题卡** `ChapterCardView`：对话效果 `chapterCard`（key = Resources/UI/chapter_cards 图名，text = "第一章|同一天的码头"，key off 隐藏）。
- **道具图标**：items.json 的 `icon` → Resources/Icons/<icon>（锚定后优先 <icon>_anchored）。
- **测试菜单** `Tide Echo/Debug Ch1`：传送到各区域、发夜间道具、直接到礁洞口。
