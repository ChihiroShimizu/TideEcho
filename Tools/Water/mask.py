import numpy as np, sys, os
from PIL import Image, ImageFilter
from scipy import ndimage
U='/mnt/user-data/uploads/TideEcho/Assets/_TideEcho/Art/Maps/'
MAPS={'harbor':('02_harbor_day_map.png','harbor_walkable.png'),
 'west_night':('14_west_breakwater_night_map.png','west_breakwater_walkable.png'),
 'reef_cave':('15_reef_cave_map.png','reef_cave_walkable.png'),
 'shop':('04_camera_shop_exterior_map.png','shop_walkable.png'),
 'inn_exterior':('31_inn_exterior_map.png','inn_exterior_walkable.png')}
def hsv(a):
    a=a.astype(float)/255; r,g,b=a[...,0],a[...,1],a[...,2]
    mx=a.max(-1); mn=a.min(-1); d=mx-mn+1e-6
    h=np.where(mx==r,((g-b)/d)%6,np.where(mx==g,(b-r)/d+2,(r-g)/d+4))*60
    s=d/(mx+1e-6); return h,s,mx
def make(key,hmin=165,hmax=225,smin=0.25,vmin=0.08,minarea=4000):
    m,w=MAPS[key]
    im=np.array(Image.open(U+m).convert('RGB'))
    H,W=im.shape[:2]
    walk=np.array(Image.open(U+'Collision/'+w).convert('L').resize((W,H)))>127
    h,s,v=hsv(im)
    c=(h>=hmin)&(h<=hmax)&(s>=smin)&(v>=vmin)&~walk
    c=ndimage.binary_opening(c,iterations=2); c=ndimage.binary_closing(c,iterations=3)
    lab,n=ndimage.label(c); sizes=ndimage.sum(c,lab,range(1,n+1))
    keep=np.zeros(n+1,bool); keep[1:]=sizes>=minarea; c=keep[lab]
    c=ndimage.binary_fill_holes(c) if False else c
    return im,c
if __name__=='__main__':
    for k in MAPS:
        im,c=make(k)
        prev=im.copy(); prev[c]=(prev[c]*0.4+np.array([255,0,255])*0.6).astype(np.uint8)
        Image.fromarray(prev).resize((362,483)).save(f'prev_{k}.jpg')
        print(k,c.mean())
