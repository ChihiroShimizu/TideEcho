# DialogueStage

A data-driven dialogue and cinematic staging system. It does not depend on any game code. Copy the whole folder into another Unity project to use it. Requires uGUI (`com.unity.ugui`).

## Contents

| Path | Description |
|---|---|
| `Runtime/Data/DialogueData.cs` | Data types: nodes, lines, choices, branches, conditions, effects, cinematic beats |
| `Runtime/DialogueRunner.cs` | Dialogue flow: reading JSON, branching, paging, choices, keyboard input |
| `Runtime/DialogueInterfaces.cs` | Interfaces your project implements: `IDialogueHooks`, `IPortraitProvider`, `IDialogueView`, `ICinematicCamera`, `ICinematicActorAnimation` |
| `Runtime/UI/ReusableDialogueView.cs` | uGUI dialogue box (speaker, text, portrait, choices) |
| `Runtime/Cinematics/ReusableCinematicDirector.cs` | Cinematic director: letterbox, subtitles, flashes, moving characters and the camera beat by beat |
| `Runtime/Cinematics/ReusableCinematicActor.cs` | Cinematic actor: moving, turning, actions, events |

## Minimum setup

1. **Dialogue box:** add a Canvas to the scene, build a dialogue box, add `ReusableDialogueView` and drag in its Text / Image / Button references.
   Optionally set `portraitRoot` to the portrait frame; it is hidden for lines without a portrait (narration).
2. **Flow component:** add `DialogueRunner` and set `dialogueJson` and `view`.
3. **Game rules:** implement `IDialogueHooks` and assign it to `runner.Hooks`.
4. **Start a dialogue:** call `runner.StartNode("nodeId")`.

### Step 3. Game rules: IDialogueHooks

What conditions and effects mean is entirely up to your project. The dialogue system only calls them at the right moments:

```csharp
public class MyHooks : IDialogueHooks
{
    public bool CheckConditions(DialogueCondition[] cs) { /* how to evaluate key / op / value */ return true; }
    public void ApplyEffects(DialogueEffect[] es) { /* how to run op / key / value / text */ }
    public string ExpandText(string text) => text.Replace("{name}", playerName);
    public void OnNodeStarted(DialogueNode node) { }
    public void OnMissingNode(string id) => Debug.LogWarning(id);
}

runner.Hooks = new MyHooks();
```

When they are called:

- On entering a node, `branches` are checked in order and the first one that matches jumps straight to its target. Only if no branch jumps are the node's `effects` applied.
- When a choice is picked, its `effects` are applied.
- When a cinematic beat starts, its `effects` are applied.
- When a node's last line is done and it has no visible choices, the runner continues to `next` if it is set (useful for back-and-forth conversations split into one node per speaker); otherwise the dialogue ends.

## Portraits

- By default portraits are loaded from Resources: `Portraits/{characterId}/{characterId}_portrait_{emotion}`. Change the format in `DialogueRunner.portraits.pathFormat`.
- If an emotion is missing, the alias table is checked first (by default annoyed→angry, worried→sad), then it falls back to neutral.
- To load portraits another way (Addressables, sprite atlases), implement `IPortraitProvider` and assign it to `runner.PortraitProvider`.

## Cinematics

When a node has `useCinematic: true`, it is shown through `ReusableCinematicDirector`: letterbox bars and a following camera. `cinematicBeats[i]` plays before line i.

```json
{
  "id": "S01_ARRIVE",
  "useCinematic": true,
  "speaker": "Ruri",
  "characterId": "ruri_nanase",
  "lines": ["...Why did you come back."],
  "cinematicBeats": [
    { "actor": "ruri", "moveToPosition": true, "moveTo": {"x": 3, "y": -2, "z": 0},
      "moveSeconds": 1.2, "waitSeconds": 1.2 }
  ]
}
```

Beat fields:

| Category | Fields |
|---|---|
| Position | `setPosition`, `position` (teleport); `moveToPosition`, `moveTo`, `moveSeconds` (walk there) |
| Facing | `face` (down / left / right / up); `lookAtPosition`, `lookAt` |
| Actions | `action` (one-shot action); `cue` (fires a UnityEvent configured on the actor) |
| Camera and screen | `cameraTarget` (who the camera follows, the actor by default); `effect` (a short echo / dark / memory / tide / flash effect) |
| Visibility and timing | `showActor`, `hideActor`; `waitSeconds` (seconds to wait after the beat before the line appears; when walking, set it to the same value as `moveSeconds`) |
| Effects | `effects` (passed to the hooks) |

### Actors

- Characters carry `ReusableCinematicActor`. Its `actorId` is the beat's `actor`. Use `"player"` for the player.
- You can also set `ReusableCinematicDirector.ActorResolver` to look actors up yourself.
- Animation is played through an `ICinematicActorAnimation` on the same object. With CharacterAnim2D, add `CompositeAnimatorCinematicAdapter`.
- By default actors only move in two straight segments (`axisAlignedMoves`). Each segment plays `walk` in its direction, and `idle` plays on arrival.

### Camera

Implement `ICinematicCamera` (a readable and writable `Target`, plus `RestoreDefaultTarget` for when the cinematic ends) and assign it to `ReusableCinematicDirector.DefaultCameraRig`.

## Keyboard

- Next page: `continueKeys`, Space, Enter and E by default.
- Choices: number keys 1–9.
- To turn keyboard input off: `enableKeyboardInput = false`.

## Events and state

- `runner.NodeStarted` / `runner.DialogueEnded`: fired when a node starts and when a dialogue ends.
- `DialogueRunner.IsDialogueActive`: whether a dialogue is currently running.
- `DialogueRunner.LastClosedFrame`: the frame the last dialogue ended on. Use it to ignore a key press in that same frame so one key does not trigger two things.
- `runner.CurrentNode`, `CurrentLineIndex`, `IsAwaitingChoice`, `IsBeatPlaying`, `VisibleChoices`: read-only state for tools and automated tests.
