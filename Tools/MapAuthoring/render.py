import sys, importlib
from PIL import Image, ImageDraw
img, mod, out = sys.argv[1], sys.argv[2], sys.argv[3]
m = importlib.import_module(mod)
base = Image.open(img).convert('RGB')
mask = Image.new('L', base.size, 0)
d = ImageDraw.Draw(mask)
for p in m.WALK: d.polygon(p, fill=255)
for p in m.BLOCK: d.polygon(p, fill=0)
mask.save(out.replace('.jpg','_mask.png'))
red = Image.new('RGB', base.size, (255,0,40)); grn = Image.new('RGB', base.size, (0,255,90))
blocked = Image.composite(Image.blend(base, red, 0.45), base, Image.eval(mask, lambda v: 255-v))
ov = Image.composite(Image.blend(blocked, grn, 0.18), blocked, mask)
dd = ImageDraw.Draw(ov)
for k,(x,y) in m.SPAWNS.items(): dd.ellipse((x-8,y-8,x+8,y+8), outline=(255,255,0), width=3)
ov.save(out, quality=85)
