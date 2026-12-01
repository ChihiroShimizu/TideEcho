# Full-Body Character Art Pipeline

## Goal

Replace the current incomplete character slices with consistent full-body animation assets.

The expression sheets in `Assets/_TideEcho/Art/char_express` are the visual style reference only. They are portrait bust art, not directly usable as walking sprites.

## Required Sprite Contract

Each gameplay character sprite frame must be `128x128`, transparent PNG, `Sprite` import type, `128` pixels per unit.

All full-body frames must use the same anchor convention:

- Feet/base anchor is centered horizontally.
- Avoid baking empty offsets into the artwork; keep the feet/base position stable across all frames.
- Each frame contains the whole character: head, torso, arms, legs, feet, clothing, and any held equipment/VFX.
- File names follow `character_id_full_action_direction_01.png`.

## Main Player Actions

Movement actions:

- `idle`
- `walk`
- `run`

Action/interaction frames:

- `neutral`: no held item equipped
- `interact`: context interaction
- `flashlight`: holding or using flashlight
- `camera_aim`: old camera equipped
- `camera_shot_flash`: old camera use animation
- `melee_attack`: crowbar/close tool use animation
- `relic_cast`: cracked shell / rewind anchor use animation
- `hurt`: damage or reaction

Every action needs four directions:

- `down`
- `left`
- `right`
- `up`

Every direction should have four frames named like:

`sumito_kaibara_full_camera_aim_down_01.png`

## Equipment Rules

Tools are no longer free-floating animation states. The equipped tool must exist in `InventorySystem` first.

Current item-to-tool mapping:

- `crowbar` -> `Melee` -> `melee_attack`
- `flashlight` -> `Flashlight` -> `flashlight`
- `old_camera` -> `Camera` -> `camera_aim` / `camera_shot_flash`
- `anchor_shell` -> `Relic` -> `relic_cast`

If no tool is equipped, the upper-body action is `neutral`.

## Systems Still Needed

- Equipment UI: show quick slots, owned/unowned state, equipped marker, and hotkey labels.
- Item pickup UI: show obtained item name and whether it unlocked a tool.
- Asset completeness validator: assert every required full-body character/action/direction has the expected frame count.
- Sprite sheet generator/importer: generate a full sheet from AI or art tools, then slice deterministically into the full-body directory structure above.
- Animation preview scene: inspect full-body pose, held-item pose, and direction transitions without entering full gameplay.
- Save data integration: persist inventory and equipped tool across scene reloads/time-loop state as needed.
