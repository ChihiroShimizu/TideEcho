"""按 Unity 的实际碰撞（8px 格子、格子中心采样 + 外圈）和玩家碰撞体（脚底碰撞 0.50×0.26 单位，偏移 -0.36）做可达性检测。"""
import json, sys
from collections import deque
from PIL import Image, ImageDraw
import numpy as np
cfg = json.load(open('areas.json'))
masks = {"harbor": "h_ov_mask.png", "shop": "s_ov_mask.png"}
bases = {"harbor": "harbor.jpg", "shop": "shop.png"}
CAP_W, CAP_H, CAP_OFF = 0.50, 0.26, -0.36   # 单位：脚底碰撞（俯视角只在脚下碰撞）
INTERACT_R = 1.1
report = {}
for a in cfg['areas']:
    m = np.array(Image.open(masks[a['id']]).convert('L')) > 127
    H, W = m.shape; cp = a['cellPixels']; ppu = a['pixelsPerUnit']
    cols, rows = -(-W // cp), -(-H // cp)
    walk = np.zeros((rows, cols), bool)
    for j in range(rows):
        for i in range(cols):
            walk[j, i] = m[min(j*cp+cp//2, H-1), min(i*cp+cp//2, W-1)]
    # 像素级阻挡图（含外圈）
    blk = np.ones((rows*cp + 2*cp, cols*cp + 2*cp), bool)
    for j in range(rows):
        for i in range(cols):
            if walk[j, i]: blk[cp + j*cp: cp+(j+1)*cp, cp + i*cp: cp+(i+1)*cp] = False
    # 玩家中心可站立：碰撞盒（中心向下偏移）不压到阻挡
    hw, hh, off = CAP_W*ppu/2, CAP_H*ppu/2, -CAP_OFF*ppu   # 屏幕 y 向下，偏移 -0.1 单位 = 往下 off px
    step = 4
    gw, gh = W//step, H//step
    ii = np.cumsum(np.cumsum(blk.astype(np.int32), 0), 1)
    def rect_blocked(x0, y0, x1, y1):
        x0, y0, x1, y1 = int(x0)+cp, int(y0)+cp, int(x1)+cp, int(y1)+cp
        x0=min(max(x0,0),blk.shape[1]-1); y0=min(max(y0,0),blk.shape[0]-1); x1=min(x1, blk.shape[1]-1); y1=min(y1, blk.shape[0]-1)
        s = ii[y1,x1] - (ii[y0-1,x1] if y0>0 else 0) - (ii[y1,x0-1] if x0>0 else 0) + (ii[y0-1,x0-1] if x0>0 and y0>0 else 0)
        return s > 0
    free = np.zeros((gh, gw), bool)
    for gy in range(gh):
        for gx in range(gw):
            x, y = gx*step, gy*step
            cy = y + off
            # 脚底碰撞盒（水平胶囊近似为矩形，四角略收）
            a1 = rect_blocked(x-hw, cy-hh*0.6, x+hw, cy+hh*0.6)
            a2 = rect_blocked(x-hw+hh*0.4, cy-hh, x+hw-hh*0.4, cy+hh)
            free[gy, gx] = not (a1 or a2)
    spawn = a['spawns'][0]['px']
    sx, sy = int(spawn[0]//step), int(spawn[1]//step)
    seen = np.zeros_like(free); q = deque()
    if free[sy, sx]: seen[sy, sx] = True; q.append((sx, sy))
    while q:
        x, y = q.popleft()
        for dx, dy in ((1,0),(-1,0),(0,1),(0,-1)):
            nx, ny = x+dx, y+dy
            if 0<=nx<gw and 0<=ny<gh and free[ny,nx] and not seen[ny,nx]:
                seen[ny,nx]=True; q.append((nx,ny))
    def reach_near(px, py, radius_px):
        x0, x1 = max(0,int((px-radius_px)//step)), min(gw-1,int((px+radius_px)//step))
        y0, y1 = max(0,int((py-radius_px)//step)), min(gh-1,int((py+radius_px)//step))
        best=None
        for y in range(y0,y1+1):
            for x in range(x0,x1+1):
                if seen[y,x]:
                    d=((x*step-px)**2+(y*step-py)**2)**0.5
                    if d<=radius_px and (best is None or d<best): best=d
        return best
    res = {"spawns":{}, "exits":{}, "npcs":{}, "interactions":{}}
    for s in a['spawns']:
        x,y=s['px']; res['spawns'][s['id']] = bool(seen[int(y//step), int(x//step)])
    for e in a['exits']:
        x0,y0,x1,y1=e['rect']; ok=False
        ex=hw; ey=hh
        for y in range(int((y0-ey)//step), int((y1+ey)//step)+1):
            for x in range(int((x0-ex)//step), int((x1+ex)//step)+1):
                if 0<=x<gw and 0<=y<gh and seen[y,x]: ok=True
        res['exits'][e['id']] = ok
    for n in a['npcs']:
        d = reach_near(*n['px'], INTERACT_R*ppu); res['npcs'][n.get('spawnId') or n['characterId']] = None if d is None else round(d/ppu,2)
    for n in a['interactions']:
        d = reach_near(*n['px'], INTERACT_R*ppu); res['interactions'][n['dialogueNodeId']] = None if d is None else round(d/ppu,2)
    # 孤立区域：遮罩可走但玩家到不了
    walk_px = m[::step, ::step][:gh,:gw]
    orphan = walk_px & ~seen
    report[a['id']] = res
    base = Image.open(bases[a['id']]).convert('RGB')
    ov = np.array(base).astype(float)
    sm = np.zeros((H,W),bool); sm[:gh*step,:gw*step] = np.kron(seen, np.ones((step,step))).astype(bool)
    om = np.zeros((H,W),bool); om[:gh*step,:gw*step] = np.kron(orphan, np.ones((step,step))).astype(bool)
    bm = ~m
    ov[bm] = ov[bm]*0.55 + np.array([255,0,40])*0.45
    ov[sm] = ov[sm]*0.75 + np.array([0,255,90])*0.25
    ov[om] = ov[om]*0.4 + np.array([255,200,0])*0.6
    img = Image.fromarray(ov.astype('uint8')); d = ImageDraw.Draw(img)
    for n in a['npcs']+a['interactions']:
        x,y=n['px']; key=n.get('characterId') or n.get('dialogueNodeId')
        key = n.get('spawnId') or key
        ok = (res['npcs'].get(key) if 'characterId' in n else res['interactions'].get(key)) is not None
        d.ellipse((x-7,y-7,x+7,y+7), fill=(0,200,255) if ok else (255,0,255))
    img.save(f"reach_{a['id']}.jpg", quality=85)
    print(a['id'], "orphan px area:", int(om.sum()))
print(json.dumps(report, ensure_ascii=False, indent=1))
