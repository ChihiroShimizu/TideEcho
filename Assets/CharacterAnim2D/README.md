# CharacterAnim2D

Frame-by-frame character animation for top-down games, in four directions. It does not depend on any game code. Copy the whole folder into another Unity project to use it.

## Contents

| Path | Description |
|---|---|
| `Runtime/` | Assembly `CharacterAnim2D.Runtime`, namespace `CharacterAnim2D` |
| `Runtime/Direction4.cs` | Four-direction enum and helpers: vector ↔ direction, parsing direction names |
| `Runtime/CompositeCharacterAnimator.cs` | Plays sprite frames by action and direction |
| `Integrations/DialogueStage/` | Optional adapter for the DialogueStage cinematic module. Delete this folder if you do not use DialogueStage |

## Frame layout

```
CharacterFolder/
  idle/down/xxx_01.png …
  idle/left/…
  walk/right/…
  camera_shot/up/…
```

The action name is the folder name (lowercase). A direction folder only needs to contain down / left / right / up in its name.

- **Set up in the Inspector:** fill the frames into `actionSets`.
- **Load automatically in the editor:** when `actionSets` is empty, the editor loads frames from `framesFolder`.
  - To avoid filling `framesFolder` on every object, set `CompositeCharacterAnimator.EditorFramesFolderResolver` in an editor script and work out the folder from the object name.
  - Before making a build, write the frames into `actionSets` with `CompositeCharacterAnimator.BuildFrameSetsFromFolder(folder)`.

## Usage

```csharp
var anim = GetComponent<CompositeCharacterAnimator>();
anim.SetAction("walk", Direction4.Left);            // looping action; calling it again with the same action and direction does not restart it
anim.PlayActionOnce("wave", Direction4.Down, 0.6f); // one-shot action; afterwards it returns to the last SetAction
anim.Face(Direction4.Up);                           // change direction only
bool ok = anim.HasAction("run");                    // whether this action has frames
```

- **Fallback when frames are missing:** the default action in the same direction → the same action facing down → the default action facing down → any frame set.
- **Playback:** actions listed in `pingPongActions` (idle by default) play back and forth; everything else loops. The speeds are `idleFps` and `fps`.

## Using it with DialogueStage

1. Put `ReusableCinematicActor`, `CompositeCharacterAnimator` and `CompositeAnimatorCinematicAdapter` on the same character.
2. When a cinematic moves the character, it walks in two straight segments (horizontal, then vertical), plays `walk` in the matching direction for each, and switches back to `idle` on arrival.
3. If your own player controller also sets animations every frame, skip that while a dialogue or cinematic is active. Otherwise it overwrites the cinematic's `walk` and the character slides without animating.
