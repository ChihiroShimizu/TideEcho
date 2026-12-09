from mask import *
from PIL import ImageDraw
CFG={
 'harbor':dict(smin=0.25,exclude=[[(800,60),(1086,60),(1086,240),(800,240)],[(855,390),(1005,390),(1005,615),(855,615)]]),
 'west_night':dict(hmin=195,hmax=235,smin=0.5,vmin=0.12),
 'reef_cave':dict(hmin=160,hmax=215,smin=0.3,vmin=0.12,walk=False,include=[
     [(250,560),(420,545),(560,555),(640,600),(700,640),(690,700),(620,760),(560,795),(450,805),(360,785),(290,745),(240,680)],
     [(0,1300),(1086,1300),(1086,1448),(0,1448)],
     [(820,1150),(920,1150),(920,1310),(820,1310)]]),
 'shop':dict(smin=0.3,include=[[(400,950),(850,950),(850,1300),(400,1300)]]),
 'inn_exterior':dict(smin=0.3,include=[[(0,82),(1086,82),(1086,270),(0,270)]],exclude=[[(0,190),(340,190),(340,300),(0,300)]]),  # left-side roofs were leaking in
}
def poly(shape,polys):
    m=Image.new('L',(shape[1],shape[0]),0); d=ImageDraw.Draw(m)
    for p in polys: d.polygon(p,fill=255)
    return np.array(m)>127
def build(k):
    cfg=CFG[k]; kw={x:cfg[x] for x in ('hmin','hmax','smin','vmin') if x in cfg}
    m,w=MAPS[k]
    im=np.array(Image.open(U+m).convert('RGB')); H,W=im.shape[:2]
    h,s,v=hsv(im)
    c=(h>=kw.get('hmin',165))&(h<=kw.get('hmax',225))&(s>=kw.get('smin',.25))&(v>=kw.get('vmin',.08))
    if cfg.get('walk',True):
        walk=np.array(Image.open(U+'Collision/'+w).convert('L').resize((W,H)))>127; c&=~walk
    c=ndimage.binary_opening(c,iterations=2); c=ndimage.binary_closing(c,iterations=3)
    if 'include' in cfg: c&=poly(c.shape,cfg['include'])
    if 'exclude' in cfg: c&=~poly(c.shape,cfg['exclude'])
    lab,n=ndimage.label(c); sizes=ndimage.sum(c,lab,range(1,n+1))
    keep=np.zeros(n+1,bool); keep[1:]=sizes>=1200; c=keep[lab]
    c=ndimage.binary_closing(c,iterations=4)
    holes=ndimage.binary_fill_holes(c)&~c
    hl,hn=ndimage.label(holes); hs=ndimage.sum(holes,hl,range(1,hn+1))
    small=np.zeros(hn+1,bool); small[1:]=hs<1500; c|=small[hl]
    return im,c
def soft(c,blur=10):
    return Image.fromarray((c*255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(blur))
if __name__=='__main__':
    out=Image.new('RGB',(362*5,483))
    os.makedirs('masks',exist_ok=True)
    for i,k in enumerate(CFG):
        im,c=build(k)
        soft(c).save(f'masks/{k}_water.png')
        prev=im.copy(); prev[c]=(prev[c]*0.4+np.array([255,0,255])*0.6).astype(np.uint8)
        out.paste(Image.fromarray(prev).resize((362,483)),(i*362,0))
    out.save('prev.jpg')
