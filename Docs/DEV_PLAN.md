# 《潮汐回声》开发计划与规范

最后更新：2026-12-01　｜　Unity 2022.3.17f1　｜　视角：2D 俯视四方向

---

## 1. 开发流程

### 分支
| 分支 | 用途 |
|---|---|
| `main` | 稳定版本。只接受从 `develop` 合并、且通过验收的内容。 |
| `develop` | 日常集成分支。每个里程碑完成并验证后合并到 `main`。 |
| `feature/<名称>` | 单个功能（例如 `feature/cutscene-timeline`），完成后合并回 `develop`。 |

### 每个里程碑的步骤
1. **设计**：在本文件写清目标、方案、验收标准。
2. **实现**：在 feature 分支上提交，提交信息用 Conventional Commits（`feat:` `fix:` `chore:` `refactor:` `docs:` `test:`）。
3. **验证**：在 Unity 中打开 → 无编译错误 → 按验收清单实际游玩 → 跑 `Tide Echo/Validate Chapter One Flow`。
4. **提交 .meta**：新建脚本/资源后，Unity 会生成 `.meta`，必须一起提交（否则引用会丢）。
5. **合并**：验收通过后合并到 `develop`，里程碑结束时合并到 `main` 并打 tag（例如 `v0.4.0`）。

### 规则
- **场景和 Prefab 是唯一的数据来源。** 运行时不再用代码生成 UI、NPC、调查点、演出黑幕；编辑器脚本只用于一次性迁移或批量工具，不能每次覆盖场景。
- 运行时代码不得使用 `UnityEditor` / `AssetDatabase`（否则打包后资源丢失）。
- 剧情数据（对话、演出、道具）放 `Data/` 或 ScriptableObject，不写死在代码里。
- 文档放仓库根目录 `Docs/`，工具脚本放 `Tools/`，不放进 `Assets/`。

---

## 2. 里程碑

| 编号 | 内容 | 状态 |
|---|---|---|
| M0 | 流程搭建：git 分支、文档与工具移出 Assets、剧本 v2（俯视） | ✅ 已完成（待你验证） |
| v0.3 | 循环系统按剧本 v2 重做（跨周目/本周目变量、锚定、封存进度、对话条件与效果） | ✅ 已完成（待你验证） |
| M1 | 地图碰撞：不再走进海里 | ⚠ 已被 M1.5 取代 |
| M1.5 | 改用美术地图：区域系统（码头、照相馆外）+ 可行走遮罩碰撞 + 区域切换 | ✅ 已完成（待你验证） |
| M2 | 关键剧情演出：Timeline + Cinemachine；一般对话与演出分离 | ⏳ 设计完成，待开工 |
| M3 | Prefab 化：UI、角色、调查点、特效全部做成 Prefab 并摆进场景 | ⏳ 设计完成 |
| M4 | 技术债清理（见第 5 节） | 待排期 |
| M5 | 序章 + 第一章内容按剧本 v2 制作（Demo 范围：S00-01 ～ S01-03） | 待排期 |

---

## 3. M1 地图碰撞（已实现）

**原因**
1. 碰撞层 `Collision_Air_Walls` 的 CompositeCollider2D 是 **Outlines（空心边线）**。角色只要被放进碰撞区域内部（演出里直接改坐标、回溯传送、重新生成地图时角色已在里面），边线就挡不住，可以在水面上随便走。
2. 另有 12 个手写坐标的 `NoWalk_*` 方块，和画面上的海岸线不一致；地形、碰撞、方块三份数据互相矛盾。

**修改**
- 拆成两层 Tilemap：`Collision_Water`（水面）和 `Collision_Obstacles`（建筑/树林/封锁线），都用 **Polygons（实心）**，挂 `WorldBlocker`。
- 删除 `NoWalk_*` 方块。以后改地图只需要用 Tile Palette 在这两层上画或擦。
- 玩家挂 `WalkableGuard`：如果角色中心落进 WorldBlocker（演出/传送导致），送回上一个可行走位置。回溯传送走 `WalkableGuard.Teleport`。

**验收清单**
- [ ] 打开 `Demo_TideEcho.unity` → 菜单 `Tide Echo/Map/Split Collision Layers (Water + Obstacles)` → 保存场景。
- [ ] Scene 视图选中 `Collision_Water`，绿色碰撞轮廓贴合海岸线。
- [ ] Play：沿海岸、码头、栈桥边缘来回跑，任何方向都进不了水面。
- [ ] 在 Play 中把玩家坐标手动拖进水里 → 下一帧回到岸上。
- [ ] 按 R 回溯，玩家出现在码头且能正常移动。

---

## 3.5 M1.5 美术地图与区域系统（已实现）

**为什么换方案**：代码生成的纯色 Tile 地图又空又假，而项目里已经有 12 张完成度很高的美术地图没有用上。
M1 的碰撞拆分也没有在场景里执行（场景里仍是旧的 `Collision_Air_Walls`），所以碰撞没有变化。

**做法**（2D 手绘背景游戏的常见做法）
- 每个区域 = 一张美术底图 + 一张同尺寸的可行走遮罩。遮罩由 `Tools/MapAuthoring` 按画面逐块描出，并用叠加图核对（`Docs/Maps/area_preview.jpg`）。
- 编辑器菜单 `Tide Echo/Map/Build Areas From Painted Maps` 读取 `Data/areas.json`，在场景里生成 `World/Area_*`：底图、碰撞格子（实心、挂 WorldBlocker）、出生点、出口。
- 每张地图的 PPU 按"门高 ≈ 角色身高"设定，远景和近景地图里角色大小都和建筑匹配；每个区域有自己的镜头大小。
- `AreaManager` 负责区域切换（淡出 → 传送 → 切换镜头范围 → 淡入）；回溯时回到码头出生点。
- 现在有两个区域：**码头**（02_harbor_day_map）和**照相馆外**（04_camera_shop_exterior_map），从码头北侧道路走到照相馆。
- 诊所、神社、暗房的调查点暂时放在照相馆外（小巷 = 诊所方向，右侧马路 = 神社方向），等 05/06/07 地图做成区域后再移过去。

**验收清单**
- [ ] 菜单 `Tide Echo/Map/Build Areas From Painted Maps` → 保存场景。
- [ ] Play：码头栈道、广场、街道都能走；水面、船、建筑、木箱进不去。
- [ ] 从码头北侧道路往上走 → 黑屏切换到照相馆外；从照相馆外左侧马路往左走 → 回到码头。
- [ ] 两张地图里角色大小和门、栏杆比例正常。
- [ ] 按 R 回溯：回到码头出生点。
- [ ] NPC 和调查点都在可走区域里，能交互。

**之后可以加强的真实感**（M4）：水面波光动画、海鸥/落叶等环境特效、URP 2D 灯光（夜间码头、灯笼）、屋顶和电线杆的前景遮挡层（角色走到后面时被挡住）、环境音。

## 4. M2 关键剧情演出（设计）

### 4.1 三种游戏状态
| 状态 | 玩家操作 | 画面 | 镜头 |
|---|---|---|---|
| 探索 Explore | 自由移动、调查 | HUD 显示 | 跟随玩家 |
| 一般对话 Dialogue | 只能翻页/选择 | 对话框，**无黑幕**，HUD 保留 | 继续跟随玩家 |
| 关键剧情 Cutscene | **完全锁定**（只能翻页/选择/跳过） | **黑幕落下**，HUD 隐藏，演出专用对话框 | 由 Timeline + Cinemachine 控制 |

由 `GameModeController` 统一管理状态，`PlayerController2D` 只问它"现在能不能动"，不再各自判断。

### 4.2 结构
- **CutscenePlayer**：包一层 `PlayableDirector`。`Play(cutsceneId)` → 进入 Cutscene 状态 → 黑幕落下 → 按 actorId 绑定场景里的角色 → 播放 → 结束后黑幕收起、恢复镜头和状态。
- **CutsceneLibrary**（ScriptableObject）：cutsceneId → TimelineAsset。
- **对话节点**：用新字段 `cutsceneId` 取代旧的 `useCinematic` + `cinematicBeats`。一般节点走普通对话框；带 `cutsceneId` 的节点交给 CutscenePlayer。
- **自定义 Timeline 轨道**
  - `DialogueTrack`：台词片段（说话人、立绘情绪、正文）。进入片段时显示台词并**暂停 Timeline**，玩家确认后继续。
  - `CharacterActionTrack`：绑定 `CompositeCharacterAnimator`，片段 = 动作名 + 朝向。
  - `ActorMoveTrack`：片段 = 起点/终点，按片段时长移动（走路动画自动切换）。
  - `StoryEffectSignal`：在 Timeline 上打点，执行剧情效果（锚定、旗标、封存进度等，复用 StoryLogic）。
- **原生轨道直接用**：Cinemachine 轨道（镜头切换/推拉/平移）、Activation / Control 轨道（场景特效 Prefab、粒子）、Audio 轨道（音效/BGM）、Animation 轨道（需要手 K 的复杂动作）。
- **镜头**：Main Camera 挂 `CinemachineBrain`；`VCam_Gameplay` 跟随玩家并用 `CinemachineConfiner2D` 限制在地图内，替换现有 `CameraFollow2D`。演出时 Timeline 切到演出用虚拟相机，结束自动混回。
- **迁移**：编辑器工具把现有 9 个演出节点的 `cinematicBeats` 自动转成 Timeline（台词、动作、移动、镜头目标），之后在 Timeline 窗口里精修。

### 4.3 前置条件
- 你在 Package Manager 安装 **Cinemachine 2.9.x**（`com.unity.cinemachine`）。
- M1 编译、验收通过。

### 4.4 验收清单
- [ ] 普通 NPC 对话：没有黑幕，HUD 在，镜头不动。
- [ ] 关键剧情（序章开场、照相馆重逢等）：黑幕落下、玩家无法移动、HUD 隐藏，镜头/动作/特效按 Timeline 播放。
- [ ] 台词片段处 Timeline 停住，确认后继续；选项可正常选择并执行效果。
- [ ] 演出结束：黑幕收起、镜头平滑回到玩家、可以移动。
- [ ] 可跳过演出（按住 Esc），跳过后剧情效果照常生效。

---

## 5. M3 Prefab 化（设计）

**现状问题**
- NPC、调查点在运行时由 `NpcSpawnManager` / `InteractionSpawnManager` 生成，Scene 视图里看不到、摆不了。
- 对话框、背包、HUD、演出黑幕、字幕、屏幕特效由代码 `new GameObject` / `AddComponent` / `EnsureExists` / `EnsureRig` / `BuildRuntimeUi` 拼出来。
- NPC Prefab 已存在，但实例化后又被代码改组件、改参数，Prefab 改了也会被覆盖。
- 调查点图标、提示特效在运行时用 `AssetDatabase` 读取（编辑器专用），**打包后会全部丢失**。

**目标**
| Prefab | 内容 |
|---|---|
| `Prefabs/UI/UIRoot` | Canvas：HUD、普通对话框、演出对话框、黑幕、淡入淡出、背包面板、提示 Toast |
| `Prefabs/Characters/Player_Sumito` | 刚体、碰撞、动画帧、工具、WalkableGuard、演出绑定 |
| `Prefabs/Characters/NPC_<角色>` | 全部组件预先挂好；场景里只改位置和对话节点 |
| `Prefabs/Interaction/InvestigationPoint` + 变体 | 图标、提示特效、碰撞在 Prefab 上配好；每种调查物一个 Prefab Variant |
| `Prefabs/VFX/*` | 潮光、闪白、回声残影等演出特效 |

- NPC、调查点作为 Prefab 实例**摆进场景**（`Level/NPCs`、`Level/Interactables`），删除两个 SpawnManager 和所有运行时拼装代码。
- 我这边打不开 Unity 编辑器，所以先写一个一次性迁移菜单：用现有构造逻辑生成 Prefab（`PrefabUtility.SaveAsPrefabAsset`）并摆进场景；你运行一次、检查、保存后，就把旧的运行时生成代码和场景生成器删掉。之后 Prefab 和场景就是唯一来源，可以直接手改。

**验收清单**
- [ ] Hierarchy 里能看到所有 NPC 和调查点，并能直接拖动、改参数。
- [ ] 运行时 Hierarchy 不再出现 `RuntimeNpcs` 等动态生成的物体。
- [ ] 搜索运行时代码：没有 `new GameObject`（特效对象池除外）、`EnsureExists`、`BuildRuntimeUi`、`AssetDatabase`。
- [ ] 打一个 macOS 包，图标、立绘、角色动画都正常显示。

---

## 6. 问题清单（审查结果）

| # | 问题 | 影响 | 计划 |
|---|---|---|---|
| 1 | 碰撞空心 + 手写方块 | 走进海里 | ✅ M1 |
| 2 | 演出与对话耦合，每句台词只能绑一个动作 | 无法按剧本演出 | M2 |
| 3 | UI / NPC / 调查点 / 演出黑幕在运行时生成 | 无法在编辑器里调整 | M3 |
| 4 | 运行时用 `AssetDatabase` 读图标和动画帧 | 打包后资源丢失 | M3 |
| 5 | 1900 行场景生成器是关卡的实际来源，重新生成会覆盖手改 | 关卡无法手工编辑 | M3 后退役 |
| 6 | 看得到的地图是代码生成的纯色 Tile；12 张美术地图没有用上 | 画面效果差 | M4：决定用 Tileset 还是"美术底图 + 碰撞 Tilemap" |
| 7 | 文字用旧版 UGUI Text + 内置字体 | 打包后中文可能显示为方块 | M4：改 TextMeshPro + 中文字体 SDF |
| 8 | 键位写死在多个脚本里（WASD、E、Q、R、1–4、F5/F9） | 难以改键/接手柄 | M4：统一 InputReader |
| 9 | 没有 Assembly Definition | 编译慢、依赖混乱 | M4：Runtime / Editor / Tests 三个 asmdef |
| 10 | 没有自动测试 | 规则改动容易回归 | M4：安装 Test Framework，为 StoryLogic / GameState / 回溯规则写 EditMode 测试 |
| 11 | `HUDController.Refresh` 每次调用 `FindObjectOfType`；多处单例 + Find | 性能与耦合 | M4 |
| 12 | 立绘加载代码重复（DialogueManager / DialogueView），靠 Resources 路径字符串 | 易错 | M4：PortraitLibrary（ScriptableObject） |
| 13 | `ReusableCinematicDirector` 等类没有命名空间 | 命名冲突风险 | M2 中替换 |
| 14 | 约 2100 张 PNG（约 142 MB）直接进 git，远端在 GitHub | 仓库膨胀、推送慢 | M4：启用 Git LFS |
| 15 | 项目有撬棍近战和角色攻击动画，剧本里没有战斗 | 设计不一致 | 待你决定：保留为"破坏障碍"还是删除 |
| 16 | Demo 对话内容是按旧剧本写的，节点与剧本场景编号不一致 | 内容需要重做 | M5 |

---

## 7. 版本记录
- **v0.3**（develop）：循环系统按剧本 v2 重做。详见 `Docs/DevNotes/PATCH_NOTES_v0_3.txt`。
- **M0**（develop）：文档/工具移出 Assets；剧本 v2 改为俯视。
- **M1**（develop）：地图碰撞修复（已被 M1.5 取代）。
- **M1.5**（develop）：美术地图区域系统。
