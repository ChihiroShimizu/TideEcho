# Map collision workflow (painted map + walkable mask)

Each area is one painted map plus a walkable mask of the same size (white = walkable, black = blocked).

## Changing or adding an area

1. Edit the polygons in `<area>_walk.py`, in pixel coordinates with the origin at the top left:
   - `WALK`: walkable areas
   - `BLOCK`: obstacles cut out of the walkable area (crates, railings, pole bases and so on)
   - `SPAWNS`: spawn points
2. Draw a coordinate grid over the map with `grid.py` to make coordinates easier to read:
   `python3 grid.py <map> out.jpg 0 0 1086 740`
3. Generate the mask and an overlay preview, and check that the green (walkable) area matches the painting:
   `python3 render.py <map> <area>_walk <preview>.jpg`
4. Set the PPU, camera size, exits, NPC and investigation point positions in `build_areas.py`. Run it to generate `areas.json`,
   and check that every point lies in a walkable area (the output should say `problems: []`).
5. Put the mask in `Assets/_TideEcho/Art/Maps/Collision/` and `areas.json` in `Assets/_TideEcho/Data/`.
6. Run `Tide Echo/Map/Build Areas From Painted Maps` in Unity, check the result and save the scene.

## Small fixes

Paint or erase cells directly on `World/Area_<id>/Collision/Collision_Blocked` with Unity's Tile Palette; you do not need to come back here.
Note that running Build Areas again rebuilds the collision from the mask and overwrites manual edits.
Make large changes in the mask; make small fixes in the scene and then do not rebuild.

## Collision and reachability

- The player only collides at the feet (0.5×0.26 units, offset −0.34). A `BLOCK` must cover the **whole** painted obstacle (crates, barrels, railings, winches, pillars),
  not just its lower half. It only needs to leave room for the feet to walk past.
- After editing, run `render.py` to generate the mask, then `reach.py` to check that every spawn point, exit, NPC and investigation point can be reached. Yellow (unreachable) areas are only acceptable as one or two cells at the edge.

## Choosing the PPU

A character sprite is about 0.93 units tall. PPU = the pixel height of a door (≈ one person) on the map ÷ 0.93.
- Harbor (02_harbor_day_map): door ≈ 37 px → PPU 40
- Photo shop exterior (04_camera_shop_exterior_map): door ≈ 70 px → PPU 75

This keeps characters in proportion to the buildings on maps drawn at different distances.
