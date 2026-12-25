# raw volume mesh -> light mesh + painted atlas + bone weights + rest pose of our rig
import sys,cv2,numpy as np,time,json
from scipy import ndimage as ni
from scipy.spatial import cKDTree
import fast_simplification,xatlas
from masks import load
from data import C
from build import interp,sstep,P,XH,YF
S=.0028
TARGET=int(sys.argv[2]) if len(sys.argv)>2 else 11000
SIZE=1024
def vnormals(v,f):
    n=np.cross(v[f[:,1]]-v[f[:,0]],v[f[:,2]]-v[f[:,0]]); r=np.zeros_like(v)
    for k in range(3): np.add.at(r,f[:,k],n)
    return r/(np.linalg.norm(r,axis=1,keepdims=True)+1e-12)
def extend(img,mask,er):
    m=ni.binary_erosion(mask,iterations=er) if er else mask
    idx=ni.distance_transform_edt(~m,return_distances=False,return_indices=True)
    return img[tuple(idx)]
def samp(img,x,y): return np.stack([ni.map_coordinates(img[...,k],[y,x],order=1,mode="nearest") for k in range(3)],-1)
def main(cid):
    t0=time.time(); c=C[cid]; im,m,lab,boxes=load(cid); H=im.shape[0]; name=cid
    if len(sys.argv)>3:   # a recoloured variant (goalkeepers, later skins): same body, other paint
        import keeper; name=sys.argv[3]; im=keeper.VAR[name][1](im,boxes)
    d=np.load(f'/tmp/raw_{cid}.npz'); v=d['v']; f=d['f']; l=np.load(f'/tmp/lab_{cid}.npy')
    if name=="keeper_fire": f=f[~(l[f]==P['cape']).any(1)]   # no cape between the posts
    v=np.stack([v[:,1]-XH,v[:,2]-YF,v[:,0]],1).astype(np.float32)   # X (image right), Y (back), Z (image down)
    # drop crumbs
    import scipy.sparse as sp
    n=len(v); g=sp.coo_matrix((np.ones(len(f)*2),(np.r_[f[:,0],f[:,1]],np.r_[f[:,1],f[:,2]])),(n,n)); k,cl=sp.csgraph.connected_components(g,False)
    sz=np.bincount(cl); keep=sz[cl]>2500; f=f[keep[f[:,0]]]
    # the head keeps more triangles: simplify in a space where it is larger
    hk=1+1.1*sstep(c['neckb']+25,c['neckb']-15,v[:,2]); vs=v.copy(); vs[:,:2]*=hk[:,None]; vs[:,2]=np.where(True,v[:,2]-(1.1)*np.maximum(0,c['neckb']-v[:,2]),0)
    used=np.unique(f); re=-np.ones(n,int); re[used]=np.arange(len(used)); f=re[f]; v=v[used]; vs=vs[used]; l=l[used]
    a,b=fast_simplification.simplify(vs.astype(np.float32),f.astype(np.int32),target_count=TARGET,agg=7,lossless=False)
    _,ii=cKDTree(vs).query(a); 
    vv=a.copy(); z=a[:,2]; zz=np.where(z<c['neckb'],c['neckb']-(c['neckb']-z)/2.1,z); hh=1+1.1*sstep(c['neckb']+25,c['neckb']-15,zz); vv=np.stack([a[:,0]/hh,a[:,1]/hh,zz],1)
    lb=l[ii]
    # outward faces
    no=vnormals(vv,b); 
    top=np.argmin(vv[:,2]); 
    if no[top,2]>0: b=b[:,::-1]; no=-no
    # uv
    at=xatlas.Atlas(); uvp=a.copy(); at.add_mesh(uvp.astype(np.float32),b.astype(np.uint32),no.astype(np.float32))
    co=xatlas.ChartOptions(); co.max_cost=4.0; co.normal_deviation_weight=1.2; po=xatlas.PackOptions(); po.resolution=SIZE; po.padding=3; po.bilinear=True; po.bruteForce=False
    at.generate(co,po); vm,fi,uv=at[0]; 
    # xatlas may use several pages when the guess is off: scale until one page
    if at.atlas_count>1:
        po.texels_per_unit=at.texels_per_unit*.9
        while at.atlas_count>1:
            at=xatlas.Atlas(); at.add_mesh(uvp.astype(np.float32),b.astype(np.uint32),no.astype(np.float32)); at.generate(co,po); po.texels_per_unit*=.94
        vm,fi,uv=at[0]
    W,Hh=at.width,at.height; scale=SIZE/max(W,Hh); uvpx=uv*np.array([W,Hh])*scale
    # painted views
    F=lambda i:lab==boxes[i][5]
    # soft unsharp: the sheet is small, the atlas is about 1:1
    ims=im.astype(np.float32); ims=np.clip(ims+.45*(ims-cv2.GaussianBlur(ims,(0,0),1.2)),0,255)
    fi_=extend(ims,F(0),3); bi_=extend(ims,F(2),3); si_=extend(ims,F(1),3); fb_=extend(ims,F(0),6); bb_=extend(ims,F(2),6); sb_=extend(ims,F(1),5)
    legc=np.load(f'/tmp/legc_{cid}.npy'); tipz=c['tip'][1]+4
    # rasterise the atlas
    pos=np.full((SIZE,SIZE,3),np.nan,np.float32); nor=np.zeros((SIZE,SIZE,3),np.float32); lbl=np.zeros((SIZE,SIZE),np.uint8)
    V=vv[vm]; N=no[vm]; LB=lb[vm]
    for t in fi:
        p=uvpx[t]; lo=np.floor(p.min(0)-1).astype(int); hi=np.ceil(p.max(0)+1).astype(int); lo=np.maximum(lo,0); hi=np.minimum(hi,SIZE-1)
        yy,xx=np.mgrid[lo[1]:hi[1]+1,lo[0]:hi[0]+1]; q=np.stack([xx+.5,yy+.5],-1)
        d1=p[1]-p[0]; d2=p[2]-p[0]; de=d1[0]*d2[1]-d1[1]*d2[0]
        if abs(de)<1e-9: continue
        r=q-p[0]; u=(r[...,0]*d2[1]-r[...,1]*d2[0])/de; w=(d1[0]*r[...,1]-d1[1]*r[...,0])/de; e=1.2/np.sqrt(abs(de)); ok=(u>-e)&(w>-e)&(u+w<1+e)
        inside=(u>=0)&(w>=0)&(u+w<=1)
        free=np.isnan(pos[lo[1]:hi[1]+1,lo[0]:hi[0]+1,0]); ok&=(free|inside)
        bc=np.stack([1-u-w,u,w],-1)[ok]; Y,X=yy[ok],xx[ok]
        pos[Y,X]=bc@V[t]; nor[Y,X]=bc@N[t]; lbl[Y,X]=LB[t][np.argmax(bc,1)]
    M=~np.isnan(pos[...,0]); p=pos[M]; nn=nor[M]; nn/=np.linalg.norm(nn,axis=1,keepdims=True)+1e-9; L=lbl[M]
    x,y,z=p.T; ax=np.abs(x)
    fx=np.where((z>c['neckb']-4),ax,x) if c.get('mirror') else x
    def S3(img,X,Y): return samp(img,X,Y)
    cf=S3(fi_,c['xc']+fx,z); cb=S3(bi_,c['xcb']-x,z); cs=S3(si_,c['y0']+y,z)
    hd=(L==P['head']); ar=L==P['arm']; lg=L==P['leg']; to=L==P['torso']; ha=L==P['hair']; ft=L==P['foot']; cp=L==P['cape']
    # body: deeper inset (rim light and backdrop bleed live in the last pixels of the outline); hands and hair stay close to the edge
    body=((L==P['torso'])|(L==P['leg'])|((L==P['arm'])&(z<c['wr'][1])))[:,None]
    ins=np.where((L==P['arm']),5.0,np.where(lg|to,np.where(z<c['hem'],3.0,np.where(z<tipz+30,13.0,6.0)),0))*sstep(.5,.93,np.abs(nn[:,0]))*np.sign(nn[:,0])
    fxi=(np.abs(x-ins) if c.get('mirror') else x-ins); xi=x-ins
    cf=np.where(body,S3(fb_,c['xc']+fxi,z),cf); cb=np.where(body,S3(bb_,c['xcb']-xi,z),cb); cs=np.where(body,S3(sb_,c['y0']+y,z),cs)
    # one face: rows between brow and chin come from the front drawing until behind the eye
    z1f,z2f,yf,hwf=c['face']; rows=sstep(z1f-6,z1f+2,z)*sstep(z2f+8,z2f-2,z); ahead=1-sstep(yf,yf+11,c['y0']+y)
    infront=hd*rows*ahead
    xf=np.where(hd&(infront>.02),np.sign(x)*np.minimum(np.abs(x),hwf*np.interp(z,[z2f-34,z2f-16,z2f-6],[1,.86,.5])),x)
    ck=dict(kindle=(228,146),flint=(197,146),tundra=(198,131),sleet=(226,146),rime=(199,128)).get(cid)
    ff=cv2.GaussianBlur(fi_,(0,0),3.0); cheek=S3(ff,c['xc']+xf,z)
    if ck: sk=np.median(ims[ck[1]-4:ck[1]+5,ck[0]-3:ck[0]+4].reshape(-1,3),0); cheek=.06*cheek+.94*sk*np.interp(z,[z1f,ck[1],z2f],[1.0,1.0,.8])[:,None]
    exc=np.clip((np.abs(x)-np.abs(xf))/6,0,1)[:,None]; xq=c['xc']+x+(xf-x)*np.clip(infront*3,0,1)
    cf=np.where((hd&(infront>.02))[:,None],S3(fi_,xq,z)*(1-exc)+cheek*exc,cf)
    # the drawing's cool rim light on the jaw belongs to the light, not the skin: warm it back on the outer face
    if cid in('flint','kindle'):
        chroma=lambda q:(q[...,2]-q[...,0])/(q[...,2]+q[...,0]+1)
        hw=hwf*np.interp(z,[z2f-34,z2f-16,z2f-6],[1,.86,.5]); lum=cf.mean(1)
        g=np.clip((.8*chroma(sk)-chroma(cf))/(.25*chroma(sk)),0,1)*sstep(.74,.88,np.abs(x)/hw)*sstep(70,95,lum)*(hd&(infront>.02))
        tone=np.clip(lum/sk.mean(),.75,1.08)[:,None]*sk; cf=cf*(1-g[:,None])+tone*g[:,None]
    if name=='keeper_fire': cb=np.where(((to|lg)&(z>c['crotch']-62))[:,None],cf,cb)   # the cape hid the trousers in the back drawing
    # flank under the arm: the side view just in front of the arm
    af=interp(c['arm'],z,1)-interp(c['arm'],z,2)-6; tf=interp(c['torso'],z,1)+8
    flank=(to|lg)&(z<c['hem'])&(z>c['arm'][0][0]); syc=np.where(flank,np.minimum(c['y0']+y,np.maximum(af,tf)),c['y0']+y)
    cs=np.where(flank[:,None],S3(sb_,syc,z),cs)
    pw=3.0; wf=np.maximum(-nn[:,1],0)**pw; wb=np.maximum(nn[:,1],0)**pw; ws=np.abs(nn[:,0])**pw
    outer=(nn[:,0]*np.sign(x))>0
    lc=np.interp(z,np.arange(H),legc)
    ws=np.where(hd,ws*(1-infront),ws); wf=np.where(hd,wf+infront*.6,wf); ws=np.where(ar&~outer,0,ws)
    outleg=nn[:,0]*np.sign(x)>0
    low=sstep(tipz-2,tipz+8,z)
    ws=np.where(lg,np.where(outleg,ws*np.where(flank,.8,low),0),ws); ws=np.where(to,np.where(flank,ws,0),ws)
    wf=np.where(hd,wf*1.5,wf)
    if 'strands' in c:
        vis=(ax>43)|(z<62); wf=np.where(ha&~vis,0,wf); wb=np.where(ha,wb+.02,wb); 
    base=1e-3; wf=wf+base*(nn[:,1]<=0); wb=wb+base*(nn[:,1]>0)
    tot=wf+wb+ws; col=(cf*wf[:,None]+cb*wb[:,None]+cs*ws[:,None])/tot[:,None]
    # shoes: only the side view shows them straight; pull the sample inside the outline on top and under the sole
    sy=c['y0']+y; sz=z+np.where(nn[:,2]<0,4.0*(-nn[:,2]),-3.0*nn[:,2]); poly=np.array(c['foot'],np.float32)
    if ft.any():
        fm=np.zeros(lab.shape,np.uint8); cv2.fillPoly(fm,[np.round(poly).astype(np.int32)],1); fo=extend(ims,fm>0,4); fs=cv2.GaussianBlur(fo,(0,0),7); toe=1-sstep(.30,.52,(sy-poly[0][0])/(poly[6][0]-poly[0][0]))
        k_=(np.clip(1-np.abs(nn[:,0])*1.15,0,1)*np.maximum(toe*.85,.35*(nn[:,1]>.5)))[:,None]; col[ft]=(S3(fo,sy,sz)*(1-k_)+S3(fs,sy,sz)*k_)[ft]
    if cp.any():
        cape=S3(bi_,c['xcb']-x,np.clip(z,176,570)); inner=nn[:,1]<-.05; cape=np.where(inner[:,None],cape*np.array([.62,.55,.52]),cape); col[cp]=cape[cp]
    tex=np.zeros((SIZE,SIZE,3),np.float32); tex[M]=np.clip(col,0,255)
    idx=ni.distance_transform_edt(~M,return_distances=False,return_indices=True); tex=tex[tuple(idx)]
    cv2.imwrite(f'/tmp/{name}_paint.png',tex.astype(np.uint8))
    # ── weights + rest pose ──
    x,y,z=vv.T; sgn=np.where(x>=0,1.,-1.); ax=np.abs(x)
    RIG=dict(hip=.964,knee=.533,ankle=.101,crotch=.80,neck=1.50)
    zt=np.array([-400,c['neckb'],c['crotch'],c['knee'],c['floor'],c['floor']+40],float); hr=np.array([1.50+(c['neckb']+400)*S,1.50,.80,.533,0,-40*S])
    zr=np.interp(z,zt,hr)
    trunk=np.stack([x*S,y*S-.045,zr],1)
    # legs: straighten the A stance onto the rig's leg line
    lc=np.interp(z,np.arange(H),legc); lyc=(interp(c['leg'],z,1)+interp(c['leg'],z,2))/2-c['y0']
    ly_r=np.interp(zr,[.101,.533,.964],[-.066,-.087,-.045]); ank=(interp(c['leg'],c['shoe'],1)+interp(c['leg'],c['shoe'],2))/2-c['y0']
    k_leg=1.0
    leg=np.stack([sgn*.121+(x-sgn*lc)*S*k_leg,ly_r+(y-lyc)*S,zr],1)
    foot=np.stack([sgn*.121+(x-sgn*np.interp(c['shoe'],np.arange(H),legc))*S,-.066+(y-ank)*S,zr],1)
    wl=sstep(c['crotch']-62,c['crotch']+14,z); wl=np.where((lb==P['cape']),0,wl); 
    ftw=np.where(lb==P['foot'],1.,sstep(c['shoe']-4,c['shoe']+10,z)*(z>c['shoe']-4)); ftw=np.where(lb==P['cape'],0,ftw)
    kn=sstep(c['knee']-20,c['knee']+20,z)
    # arms
    J=lambda q:np.array([q[0]-c['xc'],0,q[1]],float)
    sh,el,wr,tp=map(J,(c['sh'],c['el'],c['wr'],c['tip']))
    for q in(sh,el,wr,tp): q[1]=np.interp(q[2],[r[0] for r in c['arm']],[r[1] for r in c['arm']])-c['y0']
    La,Lb=np.linalg.norm(el-sh)*S,np.linalg.norm(wr-el)*S
    szr=np.interp(sh[2],zt,hr); jr=[np.array([sh[0]*S,sh[1]*S-.045,szr]),None,None]; jr[1]=jr[0]+[La,0,0]; jr[2]=jr[1]+[Lb,-.01,0]
    pa=np.stack([ax,y,z],1)
    def frame(d):   # bone direction -> +X; front (-Y) stays front
        e1=d/np.linalg.norm(d); e2=np.array([0,1.,0]); e2-=e1*(e1@e2); e2/=np.linalg.norm(e2); e3=np.cross(e1,e2); return np.stack([e1,e2,e3])
    # image space is left handed on Z (down): flip before rotating
    fl=np.array([1,1,-1.]); q=lambda v3:v3*fl
    out=[]
    for a0,b0,r0 in((sh,el,jr[0]),(el,wr,jr[1]),(wr,tp,jr[2])):
        R=frame(q(b0)-q(a0)); loc=(pa*fl-q(a0))@R.T; out.append(loc*S+r0)
    def along(a0,b0): e=(b0-a0); L2=e@e; return ((pa-a0)@e)/L2*np.sqrt(L2)
    we=sstep(-13,13,along(sh,el)-np.linalg.norm(el-sh)); ww=sstep(-8,8,along(el,wr)-np.linalg.norm(wr-el))
    arm=out[0]*(1-we)[:,None]+(out[1]*(1-ww)[:,None]+out[2]*ww[:,None])*we[:,None]; arm[:,0]*=sgn
    bd=interp(c['bd'],z)-c['xc']; pit=c['bd'][2 if cid=='flint' else 1][0]
    band=np.where(z<pit,18.,4.); wa=sstep(-band*.6,band,ax-bd)*(z<c['tip'][1]+12)
    isarm=lb==P['arm']; wa=np.where(isarm&(z>pit+6),1.,wa); wa=np.where((lb==P['leg'])|(lb==P['foot'])|(lb==P['head'])|(lb==P['hair'])|(lb==P['cape'])|((lb==P['torso'])&(z>pit+6)),0,wa)
    # arcade head: 14% larger around the base of the neck
    hs_=1+.14*sstep(c['neckb']+4,c['chin']-6,z)*np.isin(lb,[P['head'],P['hair']]); trunk=np.stack([trunk[:,0]*hs_,(trunk[:,1]+.045)*hs_-.045,1.50+(trunk[:,2]-1.50)*hs_],1)
    e_=np.r_[b[:,[0,1]],b[:,[1,2]],b[:,[2,0]]]; dg=np.bincount(e_[:,0],minlength=len(wa))+np.bincount(e_[:,1],minlength=len(wa))+1e-9
    for _ in range(5): wa=.4*wa+.6*(np.bincount(e_[:,0],wa[e_[:,1]],len(wa))+np.bincount(e_[:,1],wa[e_[:,0]],len(wa)))/dg
    wa=np.where(np.isin(lb,[P['head'],P['hair'],P['cape'],P['leg'],P['foot']]),0,wa)
    # head / neck
    hw=np.where((lb==P['hair']),1.,np.where(lb==P['head'],sstep(c['neckb']+2,c['chin']-10,z),0.)); 
    nw=np.where(lb==P['head'],sstep(c['neckb']+14,c['neckb']-10,z),0.)*(1-hw); nw=np.where(lb==P['torso'],sstep(c['neckb']+8,c['neckb']-14,z)*.7,nw)
    if cid=='rime': hw=np.where(lb==P['head'],sstep(172,138,z),hw); nw=np.where(lb==P['head'],(1-hw)*sstep(212,170,z),nw)
    if cid=='sleet': hw=np.where(lb==P['head'],sstep(180,166,z),hw); nw=np.where(lb==P['torso'],sstep(196,170,z)*.55,nw)
    rest=trunk*(1-wl)[:,None]+leg*wl[:,None]; rest=rest*(1-ftw)[:,None]+foot*ftw[:,None]; rest=rest*(1-wa)[:,None]+arm*wa[:,None]
    B={}
    def addw(n,w): B[n]=B.get(n,0)+w
    side=[('L',x>=0),('R',x<0)]
    core=(1-wa)*(1-wl)*(1-ftw)
    spine=core*(1-hw-nw)
    zs=trunk[:,2]; ks=[('Hips',.95),('Abdomen',1.08),('Torso',1.27),('Chest',1.40)]
    zz=np.clip(zs,ks[0][1],ks[-1][1])
    for i,(n1,z1) in enumerate(ks):
        w=np.zeros(len(zz))
        if i>0: w=np.maximum(w,np.clip((zz-ks[i-1][1])/(z1-ks[i-1][1]),0,1)*(zz<=z1))
        if i<3: w=np.maximum(w,np.clip((ks[i+1][1]-zz)/(ks[i+1][1]-z1),0,1)*(zz>=z1))
        addw(n1,spine*w)
    addw('Neck',core*nw); addw('Head',core*hw)
    LR=np.clip(.5+x/16,0,1); LR=np.where(z>c['crotch'],(x>=0)*1.,LR)
    for s_,w_ in(('L',LR),('R',1-LR)):
        lw=(1-wa)*(1-ftw)*wl*w_; addw('UpperLeg.'+s_,lw*(1-kn)); addw('LowerLeg.'+s_,lw*kn); addw('Foot.'+s_,(1-wa)*ftw*w_)
    for s_,on in side:
        addw('UpperArm.'+s_,wa*(1-we)*on); addw('LowerArm.'+s_,wa*we*(1-ww)*on); addw('Wrist.'+s_,wa*we*ww*on)
    if (lb==P['cape']).any():   # the cape follows the back, and its hem half-follows the legs
        cp=lb==P['cape']; h=sstep(400,592,z)*.55
        for k_ in list(B): B[k_]=np.where(cp,B[k_]*(1-h),B[k_])
        for s_,w_ in(('L',np.clip(.5+x/120,0,1)),('R',np.clip(.5-x/120,0,1))): B['UpperLeg.'+s_]=B['UpperLeg.'+s_]+cp*h*w_
    tw=sum(B.values()); names=list(B); Wt=np.stack([B[k_]/tw for k_ in names],1)
    top4=np.sort(Wt,1)[:,-4][:,None]; Wt=np.where(Wt>=top4,Wt,0); Wt/=Wt.sum(1,keepdims=True)
    # the drawing's Z points down and the rig's up: that mirrors the winding, so turn the faces back outwards
    fo_=vm[fi]; t=rest[fo_]
    if np.einsum('ij,ij->i',t[:,0],np.cross(t[:,1],t[:,2])).sum()<0: fi=fi[:,::-1]
    np.savez_compressed(f'/tmp/char_{name}.npz',rest=rest.astype(np.float32),f=vm[fi],uvl=(uvpx/SIZE)[fi].astype(np.float32),uv=(uvpx/SIZE).astype(np.float32),w=Wt.astype(np.float32),names=np.array(names),
        joints=np.array(jr),src=vm)
    print(cid,'tris',len(fi),'verts',len(vm),'pages',at.atlas_count,'charts',at.chart_count,'top',rest[:,2].max().round(3),'t',round(time.time()-t0,1),flush=True)
main(sys.argv[1])
