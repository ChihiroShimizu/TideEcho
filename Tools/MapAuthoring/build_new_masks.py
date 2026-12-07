"""Build hand-authored masks for the new maps → Assets/_TideEcho/Art/Maps/Collision/<name>_walkable.png"""
import importlib, sys
from PIL import ImageDraw
sys.path.insert(0, '.')
from mask_lib import build, preview
MAPS = '../../Assets/_TideEcho/Art/Maps/'
JOBS = {  # module: (map file, output mask)
  'west_breakwater_walk': ('14_west_breakwater_night_map.png', 'west_breakwater_walkable.png'),
  'inn1f_walk': ('12_inn_1f_map.png', 'inn1f_walkable.png'),
  'darkroom_walk': ('13_darkroom_map.png', 'darkroom_walkable.png'),
  'ward_walk': ('16_clinic_ward_map.png', 'ward_walkable.png'),
  'reef_cave_walk': ('15_reef_cave_map.png', 'reef_cave_walkable.png'),
  'inn_exterior_walk': ('31_inn_exterior_map.png', 'inn_exterior_walkable.png'),
}
for mod, (mp, out) in JOBS.items():
    if len(sys.argv) > 1 and mod not in sys.argv[1:]: continue
    w = importlib.import_module(mod)
    m = build((1086, 1448), w.WALK, getattr(w, 'LINES', ()), getattr(w, 'BLOCK', ()), [r for r in getattr(w, 'RECTS', ()) if r[0] < r[2]])
    d = ImageDraw.Draw(m)
    for p in getattr(w, 'WALK_AFTER', ()): d.polygon(p, fill=255)
    m.save(MAPS + 'Collision/' + out)
    preview(m, MAPS + mp, '../../Temp/audit/' + mod + '.png')
    print('built', out)
