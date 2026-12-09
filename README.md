# Tide Echo

An original time-loop mystery game set on a small Japanese island during a three-day tide festival.
Every time the festival bell rings, Sumito wakes up again on the 16:20 ferry. He has to work out what happened to Ruri's brother three years ago and change tonight before the tide takes her.

- **Engine:** Unity 2022.3.17f1, Built-in Render Pipeline, 2D top-down (four directions)
- **Status:** prototype. The prologue and Chapter 1 are playable from start to finish.

## Running the project

1. Add this folder in Unity Hub and open it with **2022.3.17f1**.
2. Open `Assets/_TideEcho/Scenes/Demo_TideEcho.unity`.
3. Press Play.

## Controls

| Key | Action |
|---|---|
| WASD / arrow keys | Move |
| Left Shift | Run |
| E / Space / Enter | Interact, advance dialogue |
| Q / left mouse button | Use the equipped tool |
| 1–4, 0 | Select a tool slot, unequip |
| I / Tab | Inventory |
| N | Rewind notebook: deduction board, "Tonight" timeline, word cards, death log |
| T | Wait (skip time) |
| F5 / F9 | Quick save / quick load |
| R | Manual rewind (editor and development builds only) |

## Project layout

| Path | Contents |
|---|---|
| `Assets/_TideEcho/` | The game: scenes, art, data (`Data/*.json`, `Resources/Story/*.json`), scripts, editor tools |
| `Assets/CharacterAnim2D/` | Reusable module: four-direction frame-by-frame character animation |
| `Assets/DialogueStage/` | Reusable module: data-driven dialogue and cinematic staging |
| `Assets/Lumen2D/` | Reusable module: 2D day/night lighting |
| `Assets/Water2D/` | Reusable module: animated water, light streaks and reflections |
| `Docs/` | Design documents and scripts (`Docs/Story/`), architecture notes (`Docs/Design/`) |
| `Tools/` | Offline tools: map collision authoring, water masks, portrait cutting |

The four modules do not depend on the game code. Each one has its own README and can be copied into another Unity project.

## Editor menus

- `Tide Echo/Setup/Chapter One Content`: rebuilds Chapter 1 NPCs, investigation points and areas from the data files.
- `Tide Echo/Validate Chapter One Flow`: checks dialogue links and whether every point can be reached on foot.
- `Tide Echo/Debug Ch1/…` (Play Mode): teleports, weather and time shortcuts, and **Autoplay**, which plays through Chapter 1 and estimates how long it takes.

## Copyright

Copyright © 2026 chihiro. All rights reserved. See [LICENSE](LICENSE).
