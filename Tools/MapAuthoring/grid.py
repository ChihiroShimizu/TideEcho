import sys
from PIL import Image, ImageDraw, ImageFont
src, out, x0,y0,x1,y1 = sys.argv[1], sys.argv[2], *map(int, sys.argv[3:7])
im = Image.open(src).convert('RGB').crop((x0,y0,x1,y1))
d = ImageDraw.Draw(im)
f = ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf', 13)
step=50
for x in range((x0//step)*step, x1+1, step):
    if x<x0: continue
    d.line([(x-x0,0),(x-x0,y1-y0)], fill=(255,0,255) if x%100==0 else (255,180,255), width=1)
    if x%100==0: d.text((x-x0+2,2), str(x), fill=(255,255,0), font=f, stroke_width=2, stroke_fill=(0,0,0))
for y in range((y0//step)*step, y1+1, step):
    if y<y0: continue
    d.line([(0,y-y0),(x1-x0,y-y0)], fill=(255,0,255) if y%100==0 else (255,180,255), width=1)
    if y%100==0: d.text((2,y-y0+2), str(y), fill=(255,255,0), font=f, stroke_width=2, stroke_fill=(0,0,0))
im.save(out, quality=88)
