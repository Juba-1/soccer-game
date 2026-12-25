# goalkeepers: the two masked bodies in their own colours (no twin of an outfield face)
import cv2,numpy as np
def hsv(im): return cv2.cvtColor(im.astype(np.float32)/255,cv2.COLOR_BGR2HSV)
def bgr(h): return np.clip(cv2.cvtColor(h.astype(np.float32),cv2.COLOR_HSV2BGR)*255,0,255).astype(np.uint8)
def soft(x,a,b): return np.clip((x-a)/(b-a),0,1)
def fire(im,boxes):
    h=hsv(im); H,S,V=h[...,0].copy(),h[...,1].copy(),h[...,2].copy(); hh=np.where(H>180,H-360,H)
    red=soft(hh,-32,-24)*(1-soft(hh,9.5,13))*soft(S,.42,.55)*soft(V,.13,.2)   # cloth and mask, not skin (hue 15+) or leather
    red=np.where((hh>4)&(V<.42)&(S<.72),0,red); red=cv2.GaussianBlur(cv2.medianBlur((red*255).astype(np.uint8),3).astype(np.float32)/255,(0,0),.7)
    v=np.clip(V*1.38+.10,0,1)
    a=bgr(np.stack([36+12*soft(v,.3,1),np.clip(S*.98+.06,0,1),v],-1)).astype(np.float32)
    return (im*(1-red[...,None])+a*red[...,None]).astype(np.uint8)
def number(im,boxes):
    # Rime's 4 becomes the 1 from Tundra's back (same jersey style)
    from masks import load
    src,_,_,sb=load('tundra')
    (sx,sy,sw,sh),(dx,dy,dw,dh)=N1,N4; sx+=sb[2][0]; sy+=sb[2][2]; dx+=boxes[2][0]; dy+=boxes[2][2]
    p=cv2.resize(src[sy:sy+sh,sx:sx+sw],(dw,dh),interpolation=cv2.INTER_CUBIC)
    mk=np.zeros((dh,dw),np.uint8); mk[2:-2,2:-2]=255
    return cv2.seamlessClone(p,im,mk,(dx+dw//2,dy+dh//2),cv2.NORMAL_CLONE)
N1=(138,138,64,101); N4=(126,168,74,104)
def ice(im,boxes):
    im=number(im.copy(),boxes)
    h=hsv(im); H,S,V=h[...,0],h[...,1],h[...,2]
    blue=soft(45-np.abs(H-205),0,12)*soft(S,.18,.32)
    a=bgr(np.stack([H*0+168+(H-205)*.3,np.clip(S*1.0,0,1),np.clip(V*1.03,0,1)],-1)).astype(np.float32)
    return (im*(1-blue[...,None])+a*blue[...,None]).astype(np.uint8)
VAR=dict(keeper_fire=('magmo',fire),keeper_ice=('rime',ice))
if __name__=='__main__':
    from masks import load
    o=[]
    for n,(c,fn) in VAR.items():
        im,m,lab,b=load(c); r=fn(im,b); y0=min(q[2] for q in b[:3]); y1=max(q[3] for q in b[:3]); x0,x1=b[0][0],b[2][1]
        o.append(cv2.resize(np.hstack([im[y0:y1,x0:x1],r[y0:y1,x0:x1]]),(1800,560)))
    cv2.imwrite('/tmp/keep.png',np.vstack(o))
