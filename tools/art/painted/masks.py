import cv2,numpy as np
from scipy import ndimage as ni
IDS={'kindle':'fire_dreads_7','flint':'fire_headband_10','magmo':'fire_luchador','rime':'ice_beanie_4','tundra':'ice_brute_1','sleet':'ice_goggles_11'}
def load(cid):
    im=cv2.imread(IDS[cid]+'.jpg'); d=np.load(f'/tmp/d_{IDS[cid]}.npy')
    m=d>13
    # floor glow: soft, low gradient. below 90% of the height require stronger distance or edges
    H=im.shape[0]
    m[int(H*.86):]&=(d[int(H*.86):]>26)|(ni.maximum_filter(cv2.morphologyEx(cv2.cvtColor(im,cv2.COLOR_BGR2GRAY),cv2.MORPH_GRADIENT,np.ones((3,3)))[int(H*.86):],3)>40)&(d[int(H*.86):]>13)
    m=ni.binary_closing(m,iterations=2); m=ni.binary_fill_holes(m); m=ni.binary_opening(m,iterations=1)
    lab,n=ni.label(m); sz=ni.sum(m,lab,range(1,n+1)); 
    boxes=[]
    for i in np.argsort(-sz)[:6]:
        s=ni.find_objects((lab==i+1).astype(int))[0]; boxes.append((s[1].start,s[1].stop,s[0].start,s[0].stop,int(sz[i]),i+1))
    boxes=sorted([b for b in boxes if b[4]>3000])
    return im,m,lab,boxes
if __name__=='__main__':
    for c in IDS:
        im,m,lab,b=load(c); print(c,im.shape,b)
        x0,x1=b[0][0]-10,b[2][1]+10
        y0=min(q[2] for q in b[:3])-8; y1=max(q[3] for q in b[:3])+8
        x0=max(x0,0)
        ov=im.copy(); ed=m^ni.binary_erosion(m); ov[ed]=(0,255,0)
        S=2
        cr=cv2.resize(ov[y0:y1,x0:x1],None,fx=S,fy=S,interpolation=cv2.INTER_CUBIC)
        for x in range((x0//20+1)*20,x1,20):
            cv2.line(cr,((x-x0)*S,0),((x-x0)*S,cr.shape[0]),(255,255,255) if x%100==0 else (110,110,110),1)
            if x%40==0: cv2.putText(cr,str(x),((x-x0)*S+1,10),0,.38,(0,255,255),1)
        for y in range((y0//20+1)*20,y1,20):
            cv2.line(cr,(0,(y-y0)*S),(cr.shape[1],(y-y0)*S),(255,255,255) if y%100==0 else (110,110,110),1)
            for xx in (0,cr.shape[1]//3,2*cr.shape[1]//3): cv2.putText(cr,str(y),(xx,(y-y0)*S-1),0,.38,(0,255,255),1)
        cv2.imwrite(f'/tmp/lm_{c}.png',cr)
