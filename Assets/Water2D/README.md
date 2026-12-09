# Water2D

Animated water for hand-painted 2D maps (top-down or three-quarter view). It does not depend on any game code. Copy the whole folder into another Unity project to use it (Built-in Render Pipeline).

**The water surface:**
- **Refraction:** the painted ripples sway with the waves.
- **Caustics:** fine patterns of light under the water.
- **Sky reflection:** follows the color of the sky.
- **Sun glints:** sparse patches of sparkle that get stronger as the sky gets brighter.
- **Shore foam:** on the soft edge of the mask, rising and falling with the waves.
- **Rain ripples:** small rings that spread and fade, only on open water.

**Reflections:**
- **Light reflections:** a lamp draws a vertical streak on the water, broken up by small waves, with sparkle near the lamp. Needs a light map, for example Lumen2D's.
- **Character reflections:** when a character walks to the water's edge, an upside-down reflection appears in the water, swaying with the waves and fading with distance.

## Files

| Path | Description |
|---|---|
| `Runtime/WaterSurface2D.cs` | Put it on the map's SpriteRenderer together with a water mask |
| `Runtime/WaterReflection2D.cs` | Put it on a character or object to create its reflection in the water |
| `Runtime/Water2DGlobals.cs` | Global settings: sky color, rain, light map |
| `Runtime/WaterNoise.cs` | Procedurally generated noise texture |
| `Runtime/Resources/Water2D/*.shader` | Three shaders: water surface, light reflections, character reflections |
| `Editor/WaterMaskBaker.cs` | Generates a water mask from the painting by color |
| `Editor/Water2DDebugMenu.cs` | `Tools/Water2D/Log Status`: prints what is active (Play Mode) |
| `Integrations/Lumen2D/` | Optional: connects Lumen2D's light map and sky color. Delete this folder if you do not use Lumen2D |

## Usage

1. **Prepare a mask:** a grayscale image aligned with the map, where white is water. Keep the edge soft (blur it by 8–12 pixels); the shore foam is drawn on that gradient.
   - **Tools / Water2D / Water Mask Baker** can generate one by color. On night scenes, or maps with blue roofs, limit it with the "include rectangle" and then touch it up in a paint program.
   - Mask import settings: sRGB off, no mipmaps, Clamp. The baker sets these for you.
2. **Add the water:** add `WaterSurface2D` to the map's SpriteRenderer, set `waterMask`, and tune the look with `ApplyPreset` or the Inspector.
   - Presets: `SeaDay`, `SeaNight`, `CavePool`, `Pond`.
3. **Add reflections:** add `WaterReflection2D` to characters.
4. **(Optional) global settings:** set these once per frame.

```csharp
Water2DGlobals.SetSky(skyColor, brightness01);   // strength of sky reflection and glints
Water2DGlobals.SetRain(isRaining ? 1f : 0f);      // rain ripples
Water2DGlobals.SetLightTexture(lightRT, flipY);   // screen-space light map → light reflections
```

With Lumen2D, add `LumenWaterBridge` to the main camera and all three are set for you.

## Sorting

| Layer | Order | Notes |
|---|---|---|
| Water surface | map order + `surfaceOrderOffset` (+1 by default) | Drawn under characters |
| Light reflections | `overlaySortingLayer` / `overlayOrder` (Default / 30001 by default) | Additive. It must come after the full-screen lighting composite (Lumen2D's is at 30000) so lamp reflections still show in unlit areas at night |
| Character reflections | source sprite order + `orderOffset` (−1 by default) | Only visible inside the current water mask |

## Tips

- **Water doesn't move, is black, or shows up as a rectangle:** check the Console for "shader not found". The shaders must be under `Resources/Water2D/` to be included in builds.
- **Foam too wide or too narrow:** adjust `foamWidth`, or regenerate the mask with a different blur radius.
- **Reflection in the wrong place:** the mirror line is the lowest point of the source sprite. If a character has a shadow or empty space under the feet, adjust it with `mirrorOffset`.
