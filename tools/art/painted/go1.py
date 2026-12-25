import sys,numpy as np,time
from build import *
from skimage import measure
import trimesh
for cid in sys.argv[1:]:
    t0=time.time()
    c,im,F,L,xs,Y,legc,fm,sm,lab,boxes=volume(cid)
    z1=int(c['floor']+6); G=np.clip(F[:z1]/3,-1,1); G[-1]=-1
    a=ni.gaussian_filter(G,1.6); b=ni.gaussian_filter(G,.9); hz=c['chin']
    w=sstep(hz+16,hz-2,np.arange(z1))[:,None,None].astype(np.float32); G=a*(1-w)+b*w
    v,f,n,_=measure.marching_cubes(G,0.0,step_size=1)
    np.savez_compressed(f'/tmp/raw_{cid}.npz',v=v.astype(np.float32),f=f)
    v2=v+0; fn=n/(np.linalg.norm(n,axis=1,keepdims=True)+1e-9); q=F[:z1]
    vv=v+fn*2.0; v3=v-fn*2.0
    ga=q[tuple(np.clip(np.round(vv).astype(int),0,np.array(q.shape)-1).T)]; gb=q[tuple(np.clip(np.round(v3).astype(int),0,np.array(q.shape)-1).T)]
    inn=np.where((ga>gb)[:,None],vv,v3)
    iv=np.clip(np.round(inn).astype(int),0,np.array(G.shape)-1)
    # label = part with the largest field near the vertex
    np.save(f'/tmp/lab_{cid}.npy',ni.grey_dilation(L[:z1],size=3)[tuple(iv.T)] if False else L[tuple(iv.T)])
    np.save(f'/tmp/legc_{cid}.npy',np.array([legc(z) for z in range(im.shape[0])]))
    print(cid,len(v),len(f),round(time.time()-t0,1),flush=True)
