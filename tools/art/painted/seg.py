import cv2,numpy as np,sys,glob
# background = smooth gradient: estimate per image from border/low-gradient, then grabcut
for f in sorted(glob.glob('*.jpg')):
    im=cv2.imread(f); h,w=im.shape[:2]
    lab=cv2.cvtColor(im,cv2.COLOR_BGR2LAB).astype(np.float32)
    # iterative polynomial fit of the background
    yy,xx=np.mgrid[0:h,0:w]; X=xx/w-.5; Y=yy/h-.5
    A=np.stack([np.ones_like(X),X,Y,X*Y,X*X,Y*Y,Y**3,X*X*Y,X*Y*Y,X**3,Y**4,X**4],-1).reshape(-1,12)
    M=np.ones(h*w,bool); L=lab.reshape(-1,3)
    g=cv2.morphologyEx(cv2.cvtColor(im,cv2.COLOR_BGR2GRAY),cv2.MORPH_GRADIENT,np.ones((5,5))).reshape(-1)
    M=g<10
    idx0=np.arange(h*w)
    for it in range(8):
        idx=np.flatnonzero(M)[::7]
        C,_,_,_=np.linalg.lstsq(A[idx],L[idx],rcond=None)
        d=np.linalg.norm(L-A@C,axis=1)
        M=(g<10)&(d<(18-1.5*it))
    d=d.reshape(h,w)
    gc=np.full((h,w),cv2.GC_PR_BGD,np.uint8)
    gc[d<4]=cv2.GC_BGD
    gc[d>14]=cv2.GC_PR_FGD
    gc[d>30]=cv2.GC_FGD
    cv2.imwrite(f'/tmp/d_{f[:-4]}.png',np.clip(d*6,0,255).astype(np.uint8))
    np.save(f'/tmp/d_{f[:-4]}.npy',d)
