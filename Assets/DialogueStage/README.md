# DialogueStage

数据驱动的对话 + 演出系统。不依赖任何游戏代码，整个文件夹复制到别的 Unity 项目就能用。依赖 uGUI（`com.unity.ugui`）。

## 内容

| 路径 | 说明 |
|---|---|
| `Runtime/Data/DialogueData.cs` | 数据结构：节点、台词、选项、分支、条件、效果、演出节拍 |
| `Runtime/DialogueRunner.cs` | 对话流程：读 JSON、分支跳转、翻页、选项、键盘操作 |
| `Runtime/DialogueInterfaces.cs` | 和项目对接的接口：`IDialogueHooks`、`IPortraitProvider`、`IDialogueView`、`ICinematicCamera`、`ICinematicActorAnimation` |
| `Runtime/UI/ReusableDialogueView.cs` | uGUI 对话框（说话人、正文、立绘、选项） |
| `Runtime/Cinematics/ReusableCinematicDirector.cs` | 演出导演：遮幅、字幕、闪光、按节拍操作角色和镜头 |
| `Runtime/Cinematics/ReusableCinematicActor.cs` | 演出角色：走位、转向、动作、事件 |

## 最少接入步骤

1. **对话框：** 场景里放一个 Canvas，搭好对话框，挂 `ReusableDialogueView`，把 Text / Image / Button 拖进去。
2. **流程组件：** 挂 `DialogueRunner`，填 `dialogueJson` 和 `view`。
3. **游戏规则：** 实现 `IDialogueHooks`，赋给 `runner.Hooks`。
4. **开始对话：** 调 `runner.StartNode("节点id")`。

### 3. 游戏规则：IDialogueHooks

条件和效果的含义完全由项目决定，对话系统只负责在对的时机调用：

```csharp
public class MyHooks : IDialogueHooks
{
    public bool CheckConditions(DialogueCondition[] cs) { /* key / op / value 怎么判断 */ return true; }
    public void ApplyEffects(DialogueEffect[] es) { /* op / key / value / text 怎么执行 */ }
    public string ExpandText(string text) => text.Replace("{name}", playerName);
    public void OnNodeStarted(DialogueNode node) { }
    public void OnMissingNode(string id) => Debug.LogWarning(id);
}

runner.Hooks = new MyHooks();
```

调用时机：

- 进入节点时，先按顺序检查 `branches`，第一个满足的分支直接跳走；没有跳走才执行节点的 `effects`。
- 选中选项时，执行选项的 `effects`。
- 演出节拍开始时，执行节拍的 `effects`。

## 立绘

- 默认从 Resources 读：`Portraits/{角色id}/{角色id}_portrait_{表情}`。路径格式在 `DialogueRunner.portraits.pathFormat` 里改。
- 找不到表情时，先查别名表（默认 annoyed→angry、worried→sad），再退回 neutral。
- 想用别的方式取立绘（Addressables、图集），实现 `IPortraitProvider`，赋给 `runner.PortraitProvider`。

## 演出

节点的 `useCinematic` 为 true 时，用 `ReusableCinematicDirector` 显示：上下遮幅、镜头跟随。`cinematicBeats[i]` 在第 i 句台词之前播放。

```json
{
  "id": "S01_ARRIVE",
  "useCinematic": true,
  "speaker": "璃",
  "characterId": "ruri_nanase",
  "lines": ["……你回来干什么。"],
  "cinematicBeats": [
    { "actor": "ruri", "moveToPosition": true, "moveTo": {"x": 3, "y": -2, "z": 0},
      "moveSeconds": 1.2, "waitSeconds": 1.2 }
  ]
}
```

节拍字段：

| 类别 | 字段 |
|---|---|
| 位置 | `setPosition`、`position`（瞬移）；`moveToPosition`、`moveTo`、`moveSeconds`（走过去） |
| 朝向 | `face`（down / left / right / up）；`lookAtPosition`、`lookAt` |
| 动作 | `action`（一次性动作）；`cue`（触发角色上配置的 UnityEvent） |
| 镜头与画面 | `cameraTarget`（镜头跟谁，默认跟 actor）；`effect`（echo / dark / memory / tide / flash 闪一下） |
| 显隐与等待 | `showActor`、`hideActor`；`waitSeconds`（节拍后等几秒再出台词，走位时设成和 moveSeconds 一样） |
| 效果 | `effects`（交给 Hooks） |

### 角色

- 角色挂 `ReusableCinematicActor`，`actorId` 就是节拍里的 `actor`。玩家用 `"player"`。
- 也可以设置 `ReusableCinematicDirector.ActorResolver` 自定义查找。
- 动画通过同一物体上的 `ICinematicActorAnimation` 播放。用 CharacterAnim2D 的话，挂 `CompositeAnimatorCinematicAdapter` 就行。
- 走位默认只走横竖两段（`axisAlignedMoves`），每段播对应方向的 `walk`，到达后播 `idle`。

### 镜头

实现 `ICinematicCamera`（`Target` 的读写，以及演出结束时的 `RestoreDefaultTarget`），赋给 `ReusableCinematicDirector.DefaultCameraRig`。

## 键盘

- 翻页：`continueKeys`，默认空格、回车、E。
- 选项：数字键 1–9。
- 关掉：`enableKeyboardInput = false`。

## 事件与状态

- `runner.NodeStarted` / `runner.DialogueEnded`：节点开始、对话结束时触发。
- `DialogueRunner.IsDialogueActive`：当前有没有对话在进行。
- `DialogueRunner.LastClosedFrame`：对话结束的那一帧。同一帧里的按键可以据此忽略，避免一键两用。
