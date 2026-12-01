# 潮汐回声 Unity 2022.3.17f1 Prototype v0.2

这是基于《潮汐回声》剧情剧本与已有美术素材整理出的 Unity 2D 开发基线工程。

## 当前版本目标

v0.1 不是完整游戏，而是“可扩展开发骨架”：

- 2D 竖版地图探索基础
- 主角上下半身复合动画框架
- 道具驱动动作系统：近战 / 手电 / 相机 / 回溯道具
- 交互点系统
- JSON 剧情节点与对话选择
- 璃信任、潮痕、锚点数量等核心变量
- 回溯笔记系统
- 手动回溯测试
- HUD / Dialogue UI
- Editor 一键生成 Demo Scene

## 使用方法

1. 用 Unity Hub 添加本文件夹，Unity 版本选择 **2022.3.17f1**。
2. 打开工程后，等待 Unity 导入资源。
3. 点击菜单：
   - `Tide Echo > 1. Configure Imported Art As Sprites`
   - `Tide Echo > 2. Build Demo Scene`
4. 打开生成的场景：
   - `Assets/_TideEcho/Scenes/Demo_TideEcho.unity`
5. Press Play。

## Demo 操作

- WASD / 方向键：移动
- Left Shift：奔跑
- E：调查 / 对话
- Q 或鼠标左键：使用当前道具
- 1：近战道具
- 2：手电筒
- 3：旧相机
- 4：裂纹贝壳 / 回溯道具
- R：手动测试回溯

## 目录结构

```text
Assets/_TideEcho/
  Art/
    Characters/       主角复合动画帧
    Maps/             2D 竖版地图
    Props/            道具
    VFX/              特效
    UI/               UI 元素
  Data/
    demo_dialogue.json
    items.json
  Scripts/
    Core/
    Player/
    Animation/
    Interaction/
    Dialogue/
    Inventory/
    Rewind/
    UI/
    Save/
  Editor/
    TideEchoDemoSceneBuilder.cs
  Scenes/
  Documentation/
```

## 下一步开发建议

1. 把完整剧情拆成 SceneData / DialogueNode / ChoiceData。
2. 为每章建立地图 Scene 或 Addressables 场景。
3. 将所有角色的复合动画帧生成 Animator Profile。
4. 增加 EvidenceBoard、PuzzleGraph、ScheduleManager。
5. 把 BAD END / TRUE END 条件写成 EndingCondition 规则表。
6. 对 AI 生成素材做人工二次校对，尤其是左右朝向、透明背景、pivot 和动作连贯性。


## v0.2 修复内容

- 修复地图整体 Collider 导致人物卡住的问题。
- 地图不再添加整体碰撞体，只按地图边界创建四个 invisible air walls。
- 补齐所有主要角色的复合动画帧目录。
- 增加 7 个角色 × 6 种情绪的对话立绘占位图。
- 对话 UI 左侧现在支持角色头像/情绪。
- 新增 NPC 生成：璃、凪、莲司、航、回声璃、真砂。
- 新增自动场景生成：首次打开工程时，如果没有 Demo_TideEcho.unity，会自动生成场景。


## v0.2.1 对话系统修正

- 对话 UI 不显示“情绪栏目”。
- 角色情绪只作为内部 key 使用，例如 `ruri_nanase + serious` 会加载：
  `Resources/Portraits/ruri_nanase/ruri_nanase_portrait_serious.png`
- UI 表现保持普通视觉小说形式：
  角色立绘 + 角色名 + 正文。
- 情绪变化通过替换立绘图片实现，不通过文字标签显示。
