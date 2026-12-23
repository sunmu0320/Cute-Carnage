import sys,math,numpy as np
from PIL import Image,ImageDraw,ImageFilter
O=sys.argv[1]
def ch(p,n=4,closed=True):
    for _ in range(n):
        o=[] if closed else [p[0]]
        for i in range(len(p) if closed else len(p)-1):
            a,b=p[i],p[(i+1)%len(p)];o+=[(a[0]*.75+b[0]*.25,a[1]*.75+b[1]*.25),(a[0]*.25+b[0]*.75,a[1]*.25+b[1]*.75)]
        if not closed: o.append(p[-1])
        p=o
    return p
def resample(p,step,closed=False):
    p=np.array(p+(p[:1] if closed else []),float);s=np.r_[0,np.cumsum(np.hypot(*np.diff(p,axis=0).T))];n=round(s[-1]/step);t=np.linspace(0,s[-1],n+1)
    return np.c_[np.interp(t,s,p[:,0]),np.interp(t,s,p[:,1])],t
N=85.8;E=-106;Sz=2.5
# curb line, asphalt on the left, walk on the right: road -> north -> west -> south -> road
arc=lambda cx,cz,r,a0,a1:[(cx+r*math.cos(math.radians(a0+(a1-a0)*k/8)),cz+r*math.sin(math.radians(a0+(a1-a0)*k/8))) for k in range(9)]
mid=ch([(E,40),(E,60),(E,78),(E,N),(-114,N),(-125,N),(-160,N),(-190,N),(-214,N),(-222,N),(-222,72),(-221,62),(-213,57),(-209,50),(-209,38),(-212,31),(-226,27),(-233.5,20),(-233.5,8),(-227,Sz),(-215,Sz),(-190,Sz),(-150,Sz),(-114,Sz),(E,Sz),(E,10),(E,18)],4,False)
path=[(-97,31.3)]+arc(-103,34.3,3,270,180)+mid+arc(-103,22,3,180,90)+[(-95,25)]
P,t=resample(path,.5)
# walk width: 2 m, tapering into the 0.2 m curb after the NE and SW corners
def at(x,z): return t[np.argmin(np.hypot(P[:,0]-x,P[:,1]-z))]
a0,a1=at(-120,N),at(-231.5,23);T=11
sm=lambda f:(lambda q:q*q*(3-2*q))(np.clip(f,0,1))
w=.2+1.8*np.maximum(sm((a0+T-t)/T),sm((t-(a1))/T))
isl={'NE':(-144,-130,65,71),'NW':(-177,-162,65.5,71),'SE':(-117,-109,14.5,22),'SW':(-214,-200,6,12)}
loops={}
for k,(x0,x1,z0,z1) in isl.items():
    r=3
    # clockwise seen from above, so the planting is on the right; slightly uneven like a kerbed island
    c=arc(x0+r,z1-r,r,180,90)+arc(x1-r,z1-r,r,90,0)+arc(x1-r,z0+r,r,0,-90)+arc(x0+r,z0+r,r,-90,-180)
    loops[k]=resample(c,.5,True)[0]
with open(O+'/path.txt','w') as f:
    f.write('Edge\n'+'\n'.join(f'{x:.4f} {z:.4f} {q:.4f}' for (x,z),q in zip(P,w))+'\n')
    for k,l in loops.items(): f.write(f'Island_{k}\n'+'\n'.join(f'{x:.4f} {z:.4f} 0.2' for x,z in l)+'\n')
# paint grid: alphamap texels ax 273.., az 418..
W,H,Q=165,123,8
g=lambda p:[((x+517)*1.024*Q-273*Q,(z+424)*1.024*Q-418*Q) for x,z in p]
im=Image.new('L',(W*Q,H*Q),0);d=ImageDraw.Draw(im)
d.polygon(g([tuple(p) for p in P]+[(-90,25),(-90,31.3)]),fill=255)
for l in loops.values(): d.polygon(g([tuple(p) for p in l]),fill=0)
cov=np.asarray(im.resize((W,H),Image.BOX),float)/255
wk=Image.new('L',(W*Q,H*Q),0);dw=ImageDraw.Draw(wk)
tan=np.gradient(P,axis=0);tan/=np.hypot(*tan.T)[:,None];R=np.c_[tan[:,1],-tan[:,0]]
dw.polygon(g([tuple(p) for p in P]+[tuple(p) for p in (P+R*(w[:,None]+.4))[::-1]]),fill=255)
walk=np.asarray(wk.resize((W,H),Image.BOX),float)/255
hard=cov
near=np.asarray(Image.fromarray((np.maximum(cov,walk)*255).astype('uint8')).filter(ImageFilter.GaussianBlur(2.2)),float)/255
X=(np.arange(W)+273.5)/1.024-517;Z=(np.arange(H)+418.5)/1.024-424
XX,ZZ=np.meshgrid(X,Z)
yard=np.clip(np.minimum(np.minimum(XX+212.5,-194.5-XX),np.minimum(ZZ-85.8,97.5-ZZ))/2.5,0,1)
np.savetxt(O+'/paint.txt',np.c_[cov.ravel(),walk.ravel(),near.ravel(),yard.ravel()],fmt='%.3f')
r=np.hypot(*np.diff(R,axis=0).T);print('len',round(t[-1]),'min radius',round(.5/r.max(),1),'walk full m',round((w>1.99).sum()*.5),'start',P[0],'end',P[-1],'area',round(cov[:,X<-106].sum()/1.024**2))
assert R[len(R)//2] is not None and w[0]>1.99 and w[-1]>1.99 and .5/r.max()>2.05
i=at(E,60);j=int(np.argmin(abs(t-i)));assert R[j][0]>.9,'walk must be on the outside'
im.point(lambda v:v).transpose(Image.FLIP_TOP_BOTTOM).save(O+'/mask.png')
# walk around the storage room: joins the mart's south walk, ends rounded at the storage NW corner
def seg(a,b): return [(a[0]+(b[0]-a[0])*k/20,a[1]+(b[1]-a[1])*k/20) for k in range(21)]
x1,x2,z1,z2,zt=-182.3,-196.3,11.7,21.7,50.25
q=[(p,2.) for p in seg((-179.7,z1),(x1+2,z1))]+[(p,1.96) for p in arc(x1+2,z1+2,2,270,180)]+[(p,2.) for p in seg((x1,z1+2),(x1,z2-1))]
for k in range(17):
    th=math.radians(90*k/16);c,s=math.cos(th),math.sin(th);q.append(((x1-1+c,z2-1+s),3/max(c,s)-1))
q+=[(p,2.) for p in seg((x1-1,z2),(x2+2,z2))]+[(p,1.96) for p in arc(x2+2,z2+2,2,270,180)]+[(p,2.) for p in seg((x2,z2+2),(x2,zt))]+[(p,1.96) for p in arc(x2+2,zt,2,180,90)]
pp=np.array([a for a,_ in q]);ww=np.array([b for _,b in q]);keep=np.r_[True,np.hypot(*np.diff(pp,axis=0).T)>1e-6];pp,ww=pp[keep],ww[keep]
s0=np.r_[0,np.cumsum(np.hypot(*np.diff(pp,axis=0).T))];n=round(s0[-1]*2);tt=np.linspace(0,s0[-1],n+1)
with open(O+'/path.txt','a') as f: f.write('Storage\n'+'\n'.join(f'{np.interp(u,s0,pp[:,0]):.4f} {np.interp(u,s0,pp[:,1]):.4f} {np.interp(u,s0,ww):.4f}' for u in tt)+'\n')
