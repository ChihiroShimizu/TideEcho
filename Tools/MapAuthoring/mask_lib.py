"""Hand-authored walk masks: WALK polygons / LINES (polyline, width) minus BLOCK polygons/rects."""
from PIL import Image, ImageDraw
def build(size, walk=(), lines=(), block=(), rects=()):
    im = Image.new('L', size, 0); d = ImageDraw.Draw(im)
    for p in walk: d.polygon(p, fill=255)
    for pts, w in lines:
        d.line(pts, fill=255, width=w, joint='curve')
        for x, y in pts: d.ellipse([x - w/2, y - w/2, x + w/2, y + w/2], fill=255)
    for p in block: d.polygon(p, fill=0)
    for r in rects: d.rectangle(r, fill=0)
    return im
def preview(mask, mapimg, out, scale=0.66):
    base = Image.open(mapimg).convert('RGB')
    base.paste(Image.new('RGB', base.size, (0, 255, 80)), (0, 0), mask.point(lambda v: 90 if v > 127 else 0))
    d = ImageDraw.Draw(base)
    for x in range(0, base.width, 100): d.line([(x, 0), (x, base.height)], fill=(255, 255, 0))
    for y in range(0, base.height, 100): d.line([(0, y), (base.width, y)], fill=(255, 255, 0))
    base.resize((int(base.width*scale), int(base.height*scale))).save(out)
