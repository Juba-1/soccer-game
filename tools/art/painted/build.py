import sys,cv2,numpy as np
from scipy import ndimage as ni
from masks import load
from data import C
def interp(tab,z,k=1): 
    t=np.array(tab,float); return np.interp(z,t[:,0],t[:,k])
def sstep(a,b,x): t=np.clip((x-a)/(b-a),0,1); return t*t*(3-2*t)
def runs(row):
    d=np.diff(np.concatenate([[0],row.astype(np.int8),[0]])); return list(zip(np.flatnonzero(d==1),np.flatnonzero(d==-1)))
P={'torso':0,'leg':1,'arm':2,'head':3,'hair':4,'foot':5,'cape':6}
XH=185;YF,YB=95,150
def volume(cid):
    c=C[cid]; im,m,lab,boxes=load(cid)
    H=im.shape[0]; Zs=np.arange(H); xs=np.arange(-XH,XH+1); X=xs+c['xc']
    fm=np.zeros((H,len(xs)),bool); ok=(X>=0)&(X<im.shape[1]); cl=lab==boxes[0][5]; fm[:,ok]=cl[:,X[ok]]
    if c.get('mirror'):   # hand on the hip: use the free arm's half for the body
        body=Zs>c['neckb']-4
        r=fm[:,XH:].copy(); fm[body,:XH+1]=r[body,::-1]
    sm=lab==boxes[1][5]
    nz,nx,ny=H,len(xs),YF+YB+1
    Y=np.arange(-YF,YB+1,dtype=np.float32)
    F=np.full((nz,nx,ny),-50,np.float32); L=np.zeros((nz,nx,ny),np.uint8)
    y0=c['y0']
    def add(t,cen,part):
        z,x=np.nonzero(t>0)
        f=t[z,x][:,None]-np.abs(Y[None]-cen[z,x][:,None])
        cur=F[z,x]; g=f>cur; cur[g]=f[g]; F[z,x]=cur
        l=L[z,x]; l[g]=P[part]; L[z,x]=l
    bd=interp(c['bd'],Zs); pit=c['bd'][-5][0] if False else [q for q in c['bd']][2 if cid=='flint' else 1][0]
    ax=np.abs(xs)
    def rowwise(mask,side,part,pw=2.4,cond=lambda z:True,lo=0,hi=H,cmin=0):
        t=np.zeros(mask.shape,np.float32); cen=np.zeros(mask.shape,np.float32)
        mask=ni.median_filter(mask,size=(7,1))&(ni.binary_dilation(mask,iterations=1))
        for z in range(lo,min(hi,H)):
            for a,b in runs(mask[z]):
                if b-a<3: continue
                y1,y2=side(z)
                if y2-y1<2: continue
                s=np.abs((np.arange(a,b)+.5-(a+b)/2)/((b-a)/2))
                hh=(y2-y1)/2
                if part=='head' or part=='hair': hh=min(hh,1.35*(b-a)/2+4) if (b-a)<22 else hh
                t[z,a:b]=hh*np.maximum(0,1-s**pw)**(1/pw); cen[z,a:b]=(y1+y2)/2-y0
        return t,cen
    # torso (to the crotch) + legs (from the crotch to the shoe)
    tm=fm.copy()
    for z in range(H):
        lim=bd[z]-c['xc']+(16*sstep(pit+4,pit-25,z) if z<pit+4 else 0)
        if 'tout' in c and z>=c['tout'][0][0]: lim=min(lim,interp(c['tout'],z)-c['xc']) if z<=c['tout'][-1][0] else 400
        elif z>c['bd'][-1][0]+22: lim=400
        tm[z]&=ax<=lim
        if 'lin' in c and c['lin'][0][0]<=z<=c['lin'][-1][0]: tm[z]&=ax>=interp(c['lin'],z)-c['xc']
    tz0=int(c['torso'][0][0])
    if cid in('kindle','sleet','rime','tundra','flint','magmo'):
        for z in range(tz0,c['neckb']+6): tm[z]&=ax<=np.interp(z,*np.array(c.get('tl',[(tz0,24),(c['neckb']+6,bd[c['neckb']+6]-c['xc']+14)])).T)
    t,cen=rowwise(tm,lambda z:(interp(c['torso'],z,1),interp(c['torso'],z,2)),'torso',2.5,lo=tz0,hi=c['crotch']+1); add(t,cen,'torso')
    t,cen=rowwise(tm,lambda z:(interp(c['leg'],z,1),interp(c['leg'],z,2)),'leg',2.2,lo=c['crotch'],hi=c['shoe']+22)
    lc=np.full(H,np.nan)
    for z in range(c['crotch']+12,c['shoe']-2):
        rr=[r for r in runs(tm[z]) if r[1]-XH>10 and r[1]-r[0]>8]
        if rr: a,b=rr[-1]; lc[z]=(a+b)/2-XH
    g=~np.isnan(lc); PL=np.polyfit(Zs[g],lc[g],2); legc=lambda z:np.polyval(PL,np.clip(z,c['crotch'],c['shoe']))
    # inside the shoe: a plain ankle, not the splayed boot of the drawing
    for z in range(c['shoe']-4,c['shoe']+22): t[z]=0
    zz,xx=np.mgrid[0:H,0:nx]; 
    for sgn in(1,-1):
        for z in range(c['shoe']-4,min(H,c['shoe']+22)):
            y1,y2=interp(c['leg'],z,1),interp(c['leg'],z,2); s=np.abs(xs-sgn*legc(z))/((y2-y1)/2*.86)
            w=(y2-y1)/2*np.sqrt(np.maximum(0,1-s**2)); u=w>t[z]; t[z][u]=w[u]; cen[z][u]=(y1+y2)/2-y0
    add(t,cen,'leg')
    # arms: right half of the drawing, mirrored when it is the cleaner one
    armin=interp(c.get('armin',c['bd']),Zs)
    am=fm.copy(); top=int(c['arm'][0][0]); bot=int(c['arm'][-1][0])
    for z in range(H):
        inn=armin[z]-c['xc']-(12*sstep(pit+2,pit-20,z))
        am[z]&=ax>=inn
    if cid=='sleet':
        for z in range(top,236): am[z]&=ax<=np.interp(z,[188,216,236],[70,90,110])
    am[:top]=False; am[bot+2:]=False
    t,cen=rowwise(am,lambda z:(interp(c['arm'],z,1)-interp(c['arm'],z,2),interp(c['arm'],z,1)+interp(c['arm'],z,2)),'arm',2.1,lo=top,hi=bot+2); add(t,cen,'arm')
    # deltoid / collar bone bridge so torso and arm join without a groove
    sx,sz=c['sh'][0]-c['xc'],c['sh'][1]; sr=interp(c['arm'],sz,2); sy=interp(c['arm'],sz,1)-y0
    for q in np.linspace(0,1,7):
        cx=sx*(1-.45*q); r=sr*(1.0-.12*q); cy=sy*(1-q)+q*(interp(c['torso'],sz,1)+interp(c['torso'],sz,2)-2*y0)/2
        d=(xs[None,:]-0)**2
        for sgn in(1,-1):
            rr=r**2-(xs[None,:]-sgn*cx)**2-(Zs[:,None]-sz-2)**2*1.0
            t=np.sqrt(np.maximum(rr,0)).astype(np.float32)*.96
            t*=ni.binary_erosion(fm,iterations=2)
            add(t,np.full_like(t,cy),'torso' if q>.35 else 'arm')
    # head
    hb=c.get('headbottom',c['neckb']); hm=fm.copy(); hw=c['headw']
    lim=np.full(H,float(hw)); 
    for z in range(H):
        if z<(int(c['head'][0][0]) if c['head'][0][0]<100 else 0) or z>hb: hm[z]=False
        if z>c['chin']-14 and 'headbottom' not in c: lim[z]=np.interp(z,[c['chin']-14,c['chin'],hb],[hw,30 if cid in('kindle','flint','sleet') else 38,24 if cid in('kindle','flint','sleet') else 34])
        hm[z]&=ax<=lim[z]
    ht=np.array(c['head'],float); auto=ht[0][0]>100
    prof=[]
    for z in range(H):
        rr=runs(sm[z]); prof.append((max(rr,key=lambda r:r[1]-r[0])) if rr else (np.nan,np.nan))
    prof=np.array(prof,float); bad=np.isnan(prof[:,0])
    for k in(0,1): prof[bad,k]=np.interp(Zs[bad],Zs[~bad],prof[~bad,k])
    prof=ni.gaussian_filter1d(ni.median_filter(np.array(prof,float),size=(5,1)),1.0,axis=0)
    def hs(z):
        if auto and z<ht[0][0]: return prof[z]
        return interp(ht,z,1),interp(ht,z,2)
    z0=boxes[0][2] if auto else int(ht[0][0])
    if cid=='kindle':
        for z in range(z0,100): hm[z]&=ax<=np.interp(z,[z0,80,100],[14,30,39])
    if cid=='sleet':
        for z in range(z0,100): hm[z]&=ax<=np.interp(z,[z0,84,96],[16,36,43])
    # smooth skull/hair volume from both outlines + thin ridges that keep the spikes, nose and brow of each outline
    fa=np.zeros(H); fc=np.zeros(H); sa=np.zeros(H); sc=np.zeros(H); g=np.zeros(H,bool)
    for z in range(z0,hb+1):
        rr=runs(hm[z])
        if not rr: continue
        p,q=rr[0][0]-XH,rr[-1][1]-XH; y1,y2=hs(z); g[z]=True
        fa[z]=(q-p)/2; fc[z]=(p+q)/2; sa[z]=(y2-y1)/2; sc[z]=(y1+y2)/2-y0
    sg=c.get('hsm',7.0); zi=np.flatnonzero(g)
    def sm1(v,s=sg):
        u=v[zi]; pad=30; u=np.concatenate([np.linspace(0 if v is fa or v is sa else u[0],u[0],pad) if False else np.full(pad,u[0]),u,np.full(pad,u[-1])]); r=np.zeros(H); r[zi]=ni.gaussian_filter1d(u,s)[pad:-pad]; return r
    A,Ac,B,Bc=sm1(fa),sm1(fc),sm1(sa),sm1(sc)
    cap=np.sqrt(np.clip(1-np.clip((zi[0]+c.get('capr',34)-np.arange(H))/c.get('capr',34),0,1)**2.2,0,1)); A*=.35+.65*cap; B*=.35+.65*cap
    s=np.abs((xs[None,:]+.5-Ac[:,None])/np.maximum(A,1)[:,None]); t=B[:,None]*np.maximum(0,1-s**2.0)**(1/2.0); t[~g]=0
    dt=ni.distance_transform_edt(hm); t=np.where(hm,np.minimum(t,dt*2.2),0); t=np.maximum(t,np.where(hm,np.minimum(dt*1.1,7),0)).astype(np.float32)
    cen=np.repeat(Bc[:,None],nx,1).astype(np.float32); add(t,cen,'head')
    sideM=np.zeros((H,ny),bool)
    for z in range(z0,hb+1):
        y1,y2=hs(z); y1-=y0; y2-=y0; yy=np.arange(ny)-YF; xsd=np.clip(yy+y0,0,im.shape[1]-1)
        sideM[z]=sm[z,xsd]&(yy>=y1-14)&(yy<=y2+(14 if auto and z<ht[0][0] else 2))
    ds=ni.distance_transform_edt(sideM); ridge=np.minimum(ds*1.0,6.5)
    f=ridge[:,None,:]-np.abs(xs-0.0)[None,:,None]; f[np.broadcast_to(~sideM[:,None,:],f.shape)]=-50; f=f.astype(np.float32)
    u=f>F; F[u]=f[u]; L[u]=P['head']
    if 'tails' in c:
        hx,hy,k=c['tails']; tt=fm.copy(); tt[:, ax<hx]=False; tt[232:]=False
        for z in range(160,232): tt[z]&=ax>interp([(160,60),(180,75),(200,92),(232,112)],z)
        dt=ni.distance_transform_edt(tt); t=np.where(tt,np.minimum(22,2+dt*1.15),0).astype(np.float32)
        cen=np.repeat((hy-y0+(ax-hx)*k)[None,:],H,0).astype(np.float32); add(t,cen,'hair')
    if 'strands' in c:
        bx,by,bz=c['sbase']; B=np.array([bx-c['xc'],by-y0,bz],float)
        zz,xx=np.mgrid[0:H,0:nx]
        for (tx,tz,ty) in c['strands']:
            T=np.array([tx-c['xc'],ty-y0,tz],float); M=(B+T)/2; M[2]-=16; M[:2]+= (T-B)[:2]*.12
            for q in np.linspace(0,1,34):
                p3=(1-q)**2*B+2*q*(1-q)*M+q*q*T; r=10.5*(1-q)**.55+2.2
                a0,a1=int(p3[2]-r-1),int(p3[2]+r+2); b0,b1=int(p3[0]+XH-r-1),int(p3[0]+XH+r+2)
                zq,xq=np.mgrid[max(a0,0):a1,b0:b1]; tt=np.zeros((H,nx),np.float32)
                tt[max(a0,0):a1,b0:b1]=np.sqrt(np.maximum(0,r*r-(zq-p3[2])**2-(xq-XH-p3[0])**2)); add(tt,np.full_like(tt,p3[1]),'hair')
    if 'cape' in c:
        bm=np.zeros_like(fm); Xb=c['xcb']-xs; bl=lab==boxes[2][5]; bm=bl[:,np.clip(Xb,0,im.shape[1]-1)]
        hwz=interp([(150,50),(163,78),(200,87),(300,92),(400,101),(500,115),(575,132),(592,132)],Zs)
        bm&=(ax[None,:]<=hwz[:,None]); bm[:150]=False; bm[592:]=False
        s=ax[None,:]/hwz[:,None]
        cen=(interp(c['cape'],Zs)-y0)[:,None]-interp([(150,34),(200,34),(300,20),(592,14)],Zs)[:,None]*s**2.2+2.2*np.sin(xs[None,:]*2*np.pi/38)*sstep(200,420,Zs)[:,None]
        add(np.where(bm,3.6,0).astype(np.float32),cen.astype(np.float32),'cape')
    # feet: side silhouette, straight ahead
    poly=np.array(c['foot'],float); big=np.zeros((H,ny),np.uint8); q=poly.copy(); q[:,0]=q[:,0]-y0+YF
    cv2.fillPoly(big,[np.round(q).astype(np.int32)],1)
    dt=ni.distance_transform_edt(big); w=c['footw']; e=np.clip(dt/9,0,1); tx=np.where(big>0,w*np.sqrt(np.maximum(0,1-(1-e)**2)),0)
    Yg=np.arange(ny)-YF; toe=poly[0][0]-y0; heel=poly[6][0]-y0
    shape=np.interp((Yg-toe)/(heel-toe),[0,.12,.32,.6,.85,1],[.72,.95,1.04,.84,.84,.7]); tx=tx*shape[None,:]
    for sgn in(1,-1):
        cx=sgn*legc(c['shoe']); 
        f=tx[:,None,:]-np.abs(xs-cx)[None,:,None]; f[np.broadcast_to((tx<=0)[:,None,:],f.shape)]=-50
        u=f>F; F[u]=f[u]; L[u]=P['foot']
    return c,im,F,L,xs,Y,legc,fm,sm,lab,boxes
