# 把 Art/char_express 下的表情大图（3x2，棋盘格背景）切成 512x512 透明立绘。
# 用法：python3 cut_expression_sheets.py <输出目录> <char_express 目录>   需要 numpy、Pillow、scipy
# 表情顺序：neutral happy surprised / serious sad angry
import sys,glob,os
import numpy as np
from PIL import Image, ImageFilter
from scipy import ndimage
EMO=['neutral','happy','surprised','serious','sad','angry']
def tones(a):
    v=a[0:100,0:100].astype(int); n=np.abs(v[...,0]-v[...,2])<=4
    vals=v[...,0][n]; h=np.bincount(vals,minlength=256)
    L=int(np.argmax(h[248:])+248); hd=h.copy(); hd[L-4:]=0; D=int(np.argmax(hd))
    return L,D
def matte(a,L,D):
    r,g,b=[a[...,i].astype(int) for i in range(3)]
    neutral=np.maximum(np.maximum(abs(r-g),abs(g-b)),abs(r-b))<=4
    cand=neutral&(r>=min(D,L)-8)
    lab,n=ndimage.label(cand)
    H,W=cand.shape
    content=(~cand).sum(1)>W*0.03
    rows=np.where(content)[0]
    runs=np.split(rows,np.where(np.diff(rows)>3)[0]+1); run=max(runs,key=len)
    top,bot=run[0],run[-1]
    guard=int(top+(bot-top)*0.7)
    seeds=set(np.unique(np.concatenate([lab[0,:],lab[:guard,0],lab[:guard,-1]])))-{0}
    bg=np.isin(lab,list(seeds))
    bg[bot+1:,:]=True; bg[:top,:]=True
    # pockets
    pure=neutral&((abs(r-L)<=3)|(abs(r-D)<=3))
    rest=cand&~bg
    lab2,n2=ndimage.label(rest)
    if n2:
        idx=np.arange(1,n2+1)
        size=ndimage.sum(rest,lab2,idx); purefrac=ndimage.mean(pure,lab2,idx)
        dfrac=ndimage.mean(neutral&(abs(r-D)<=3),lab2,idx)
        cy=ndimage.mean(np.indices(rest.shape)[0],lab2,idx)
        ok=(size>=80)&(purefrac>=0.93)&(dfrac>=0.15)&(dfrac<=0.85)&(cy<guard)
        def rect_blocks(m):
            lb,k=ndimage.label(m); cnt=0
            for j,sl in enumerate(ndimage.find_objects(lb)):
                if sl is None: continue
                area=(lb[sl]==j+1).sum(); box=(sl[0].stop-sl[0].start)*(sl[1].stop-sl[1].start)
                if area>=30 and area/box>=0.7: cnt+=1
            return cnt
        Lc=neutral&(abs(r-L)<=3); Dc=neutral&(abs(r-D)<=3)&~Lc
        for i in np.where(ok)[0]:
            comp=lab2==(i+1)
            if rect_blocks(comp&Lc)>=1 and rect_blocks(comp&Dc)>=1: bg|=comp
    for y in range(guard,bot+1):
        xs=np.where(~cand[y])[0]
        if len(xs)>=2: bg[y,xs[0]:xs[-1]+1]=False
    alpha=Image.fromarray(((~bg)*255).astype(np.uint8)).filter(ImageFilter.MinFilter(3)).filter(ImageFilter.GaussianBlur(0.7))
    return alpha
out=sys.argv[1]
for f in sorted(glob.glob(sys.argv[2]+'/*/*_expression_sheet_spaced.png')):
    cid=os.path.basename(f).replace('_expression_sheet_spaced.png','')
    im=Image.open(f).convert('RGB');W,H=im.size;A=np.array(im)
    L,D=tones(A)
    cells=[]
    for k in range(6):
        cx,cy=k%3,k//3
        box=(cx*W//3,cy*H//2,(cx+1)*W//3,(cy+1)*H//2)
        c=im.crop(box);a=matte(np.array(c),L,D)
        rgba=c.copy();rgba.putalpha(a);cells.append(rgba.crop(rgba.getbbox()))
    side=max(max(c.size) for c in cells)
    for k,c in enumerate(cells):
        canvas=Image.new('RGBA',(side,side),(0,0,0,0))
        canvas.paste(c,((side-c.size[0])//2,side-c.size[1]),c)
        canvas=canvas.resize((512,512),Image.LANCZOS)
        d=os.path.join(out,cid);os.makedirs(d,exist_ok=True)
        canvas.save(os.path.join(d,f'{cid}_portrait_{EMO[k]}.png'))
    print(cid,L,D,[c.size for c in cells])
