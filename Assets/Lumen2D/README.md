# Lumen2D: 2D day/night lighting (Built-in Render Pipeline)

It does not depend on any game code. Copy the whole folder into another project to use it.

## How it works

- **Sky light** (`LumenSky`): sky brightness and color come from the minute of the day. It starts getting darker at sunset (`duskStart`) and is fully dark by `duskEnd`; sunrise is the reverse. Weather affects it through `ILumenEnvironment.DaylightMultiplier` (daytime) and `NightSkyLevel` (moonlight at night).
- **Zones** (`LumenZone`): how much sky light an area gets (`skyExposure`: 1 outdoors, depends on the windows indoors, 0 deep in a cave) and its minimum brightness, `ambientFloor`. Places with no sky light and no lamps are almost invisible.
- **Lights** (`LumenLight`): circles or cones. `Always` is always on. `NightOnly` turns on when the sky gets dark (street lamps, lanterns). `SkyDriven` follows the sky (light through a window or a cave mouth). Lights can flicker.
- **Rendering:** a light camera draws the lights into a low-resolution light map, and a full-screen quad multiplies the frame by (ambient + light). Screen Space Overlay UI is not affected.
- **Gameplay:** `LumenManager.Instance.SampleVisibility(pos)` returns how visible a point is, from 0 to 1, using the same falloff as the rendering. Use it to decide whether something can be seen, or whether a guard can see the player.

## Usage

1. Add `LumenManager` to the main camera.
2. Implement `ILumenEnvironment` in your game (minute of the day, weather multiplier, night sky level) and assign it to `LumenManager.Instance.Environment`. Without one, a `LumenSimpleClock` in the scene is enough to run it.
3. Add a `LumenZone` to each area and call `LumenManager.Instance.SetZone(zone)` when the area changes (or fill in the zone's `bounds` so it is picked automatically from the camera position).
4. Use `LumenLight` for lamps, windows, flashlights and so on. For a flashlight: `shape = Cone`, set `direction` every frame, and switch it with `on`.
5. Other systems can read the light map through `LumenManager.Instance.LightTexture` (Water2D uses it for light reflections).

## Notes

- Lights are rendered on `lightLayer` (layer 31 by default). The main camera excludes this layer automatically.
- If the light map is upside down (on some graphics APIs), tick `flipY`.
- The shaders live in `Runtime/Resources/Lumen2D/` so they are included in builds.
