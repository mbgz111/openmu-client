# Gold rim light for repainted armour textures (step 3 of the set repaint method, see memory ridipintura-set).
# usage: edit U (folder with the 2048 PNGs from the PC) and O (Assets/Remaster/Player) and the names list.
import sys, numpy as np
from PIL import Image, ImageFilter
U='/mnt/user-data/uploads/mu/ai/prove/legendary_tex/v2/'; O='/home/user/src/muonline/Client.Main/Assets/Remaster/Player/'
for n in ['head','upper','lower','gloves','boots']:
    im=Image.open(U+n+'_13m.png').convert('RGB'); a=np.asarray(im).astype(np.float32)
    hsv=np.asarray(im.convert('HSV')).astype(np.float32)
    h,s,v=hsv[...,0]*360/255,hsv[...,1]/255,hsv[...,2]/255
    gold=((h>18)&(h<55)&(s>0.35)&(v>0.35)).astype(np.uint8)*255
    g=Image.fromarray(gold)
    er=np.asarray(g.filter(ImageFilter.MinFilter(9))).astype(np.float32)/255
    edge=np.asarray(g.filter(ImageFilter.GaussianBlur(1.5))).astype(np.float32)/255-er
    edge=np.clip(edge,0,1)
    # light from the top: top edges of gold shapes brighter
    up=np.roll(np.asarray(g).astype(np.float32)/255,6,axis=0)
    topw=np.clip((np.asarray(g).astype(np.float32)/255)-up,0,1)
    k=np.clip(edge*0.55+topw*0.35,0,1)[...,None]
    out=a+(np.array([255,245,200])-a)*k*0.6
    out=Image.fromarray(np.clip(out,0,255).astype(np.uint8))
    out.save(O+n+'_13m.jpg.webp',quality=92); print(n,out.size, gold.mean()/255)
