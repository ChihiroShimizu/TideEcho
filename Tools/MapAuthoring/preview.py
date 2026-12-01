import json
from PIL import Image, ImageDraw, ImageFont
cfg=json.load(open('areas.json')); f=ImageFont.truetype('/usr/share/fonts/truetype/wqy/wqy-zenhei.ttc',16)
src={"harbor":"h_ov.jpg","shop":"s_ov.jpg"}
for a in cfg['areas']:
    im=Image.open(src[a['id']]).convert('RGB'); d=ImageDraw.Draw(im)
    for e in a['exits']: d.rectangle(e['rect'],outline=(0,160,255),width=4); d.text((e['rect'][0]+4,e['rect'][1]+4),'出口→'+e['targetArea'],font=f,fill=(255,255,255),stroke_width=2,stroke_fill=(0,0,0))
    for s in a['spawns']: x,y=s['px']; d.ellipse((x-9,y-9,x+9,y+9),outline=(255,255,0),width=3); d.text((x+10,y-8),'出生:'+s['id'],font=f,fill=(255,255,0),stroke_width=2,stroke_fill=(0,0,0))
    for n in a['npcs']: x,y=n['px']; d.rectangle((x-8,y-8,x+8,y+8),fill=(255,120,0)); d.text((x+10,y-8),n['characterId'],font=f,fill=(255,200,120),stroke_width=2,stroke_fill=(0,0,0))
    for n in a['interactions']: x,y=n['px']; d.ellipse((x-6,y-6,x+6,y+6),fill=(0,220,255)); d.text((x+8,y-8),n['dialogueNodeId'],font=f,fill=(190,240,255),stroke_width=2,stroke_fill=(0,0,0))
    im.save(f"preview_{a['id']}.jpg",quality=85)
a=Image.open('preview_harbor.jpg'); b=Image.open('preview_shop.jpg')
c=Image.new('RGB',(a.width+b.width+20,max(a.height,b.height)),'white'); c.paste(a,(0,0)); c.paste(b,(a.width+20,0)); c.save('area_preview.jpg',quality=82)
c.thumbnail((1400,1000)); c.save('area_preview_small.jpg')
