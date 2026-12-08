# CharacterAnim2D

俯视角四方向逐帧角色动画。不依赖任何游戏代码，整个文件夹复制到别的 Unity 项目就能用。

## 内容

| 路径 | 说明 |
|---|---|
| `Runtime/` | 程序集 `CharacterAnim2D.Runtime`，命名空间 `CharacterAnim2D` |
| `Runtime/Direction4.cs` | 四方向枚举和工具：向量↔方向、方向名解析 |
| `Runtime/CompositeCharacterAnimator.cs` | 按「动作 + 方向」播放 Sprite 帧 |
| `Integrations/DialogueStage/` | 可选。和 DialogueStage 对话演出模块对接的适配器。没有 DialogueStage 时删掉这个文件夹 |

## 帧的组织方式

```
角色文件夹/
  idle/down/xxx_01.png …
  idle/left/…
  walk/right/…
  camera_shot/up/…
```

动作名就是文件夹名（小写），方向文件夹名里包含 down / left / right / up 即可。

- **Inspector 配置：** 把帧填进 `actionSets`。
- **编辑器自动读取：** `actionSets` 为空时，在编辑器里从 `framesFolder` 读取。
  - 不想逐个填 `framesFolder`，可以在编辑器脚本里设置 `CompositeCharacterAnimator.EditorFramesFolderResolver`，按物体名推断。
  - 打包前要把帧写进 `actionSets`，可以用 `CompositeCharacterAnimator.BuildFrameSetsFromFolder(folder)`。

## 用法

```csharp
var anim = GetComponent<CompositeCharacterAnimator>();
anim.SetAction("walk", Direction4.Left);          // 循环动作；同动作同方向重复调用不会重置
anim.PlayActionOnce("wave", Direction4.Down, 0.6f); // 一次性动作，播完回到最后一次 SetAction 的动作
anim.Face(Direction4.Up);                          // 只换朝向
bool ok = anim.HasAction("run");                   // 有没有这个动作的帧
```

- **缺帧时的退回顺序：** 同方向的默认动作 → 同动作的 down → 默认动作的 down → 任意一组帧。
- **播放方式：** `pingPongActions` 里的动作来回播放（默认 idle），其余循环播放。速度分别是 `idleFps` 和 `fps`。

## 和 DialogueStage 一起用

1. 在演出角色上同时挂 `ReusableCinematicActor`、`CompositeCharacterAnimator`、`CompositeAnimatorCinematicAdapter`。
2. 演出走位时，角色先横后竖分两段走，每段播对应方向的 `walk`，到了切回 `idle`。
