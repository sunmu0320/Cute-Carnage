"""Blender 5.2 -b --factory-startup --python-exit-code 1 -P build_mart_front.py
Author in Unity X,Y,Z metres. Pass -- quick for drafts, -- mesh to skip previews.
Only files below MartFront are generated. The editor builder owns prefab assembly.
"""
from pathlib import Path
from math import radians, sin, cos, pi
import sys
import bpy
import bmesh
import numpy as np
from mathutils import Vector as V, Matrix

OUT = Path(__file__).resolve().parents[1]

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'
log = ['Blender '+bpy.app.version_string+' | Unity coordinates, metres | ground origins']
parts = {}
counts = {}
paint = bpy.data.materials.new('M_MartFront')

glass = bpy.data.materials.new('GlassPreview')
colors = dict(
    cream='eedbb7', edge='fff0d2', beige='bfac8e', tan='9d8f7b',
    shell='e4e1d6', porcelain='faf6e8', patina='bcb9ac', shadow='776f64',
    red='b54c40', cherry='d65c48', wine='833932', dark='29282a',
    steel='9aa4a7', rail='75838b', zinc='c7cdca', joint='4e5a60',
    recess='323b42', rubber='222327', rust='855940', scuff='a27553',
    yellow='edb734', sun='ffd549', ochre='bd8330', chip='ffe291',
    frost='daedf0', snow='f7fbf5', ice='acd2e2', blue='6f9bae',
    deep='395e71', liner='507c90', crack='dfefee', ash='877a6c',
    bright='f1f6f6', tray='c2ccd1', grip='e64330',
    shelf='87acbc', bag='e7f4f5', tie='6395ad')
tiles = {k:(4+8*(i%8),4+8*(i//8)) for i,k in enumerate(colors)}

def palette():
    data = np.ones((64,64,4),dtype=np.float32)
    for k,(x,y) in tiles.items():
        data[y-4:y+4,x-4:x+4,:3] = np.array(tuple(bytes.fromhex(colors[k])))/255
    tex = bpy.data.images.new('T_MartFront_BaseColor',64,64,alpha=False)
    tex.pixels.foreach_set(data.ravel())
    tex.filepath_raw = str(OUT/(tex.name+'.png'))
    tex.file_format = 'PNG'
    tex.save()
    return tex

def blender(p):
    x,y,z = p
    return V((-x,-z,y))

def unity(p):
    return V((-p.x,p.z,-p.y))

def rect(a,b,c,d):
    return [(a,c),(b,c),(b,d),(a,d)]

class Mesh:
    def __init__(self,name):
        self.name = name
        self.v, self.f, self.c, self.starts = [],[],[],[]
        self.smooth = set()
        self.transform = lambda p:p

    def loft(self,rows,color,start=None,end=None):
        # All islands are closed shells with two caps and matching perimeter loops.
        n,base = len(rows[0]),len(self.v)
        self.starts.append(base)
        def face(indices,key):
            self.f.append([base+i for i in indices])
            self.c.append(key)
        for row in rows:
            assert len(row)==n
            self.v.extend(blender(self.transform(p)) for p in row)
        face(list(reversed(range(n))),start or color)
        for j in range(len(rows)-1):
            for i in range(n):
                a,b = j*n+i,j*n+(i+1)%n
                face([a,b,b+n,a+n],color(j,i) if callable(color) else color)
        face(range(n*(len(rows)-1),n*len(rows)),end or color)

    def ring(self,rows,colors):
        # Closed band with a real opening through its centre.
        n,base = len(rows[0]),len(self.v)
        self.starts.append(base)
        for row in rows:
            assert len(row)==n
            self.v.extend(blender(self.transform(p)) for p in row)
        for j,c in enumerate(colors):
            for i in range(n):
                self.f.append([base+(r%len(rows))*n+k%n
                               for r,k in [(j,i),(j,i+1),(j+1,i+1),(j+1,i)]])
                self.c.append(c)

    def box(self,x,X,y,Y,z,Z,c,top=None,bottom=None):
        self.loft([[(a,h,b) for a,b in rect(x,X,z,Z)] for h in (y,Y)],c,bottom,top)

    def prism(self,path,z,Z,c,front=None,back=None):
        self.loft([[(x,y,d) for x,y in path] for d in (z,Z)],c,front,back)

    def finish(self):
        mesh = bpy.data.meshes.new(self.name)
        mesh.from_pydata(self.v,[],self.f)
        assert not mesh.validate(verbose=True)
        uv = mesh.uv_layers.new(name='UVMap')
        for poly,key in zip(mesh.polygons,self.c):
            poly.use_smooth = poly.vertices[0] in self.smooth
            x,y = tiles[key]
            for j,index in enumerate(poly.loop_indices):
                t = 2*pi*j/poly.loop_total
                uv.data[index].uv = ((x+2*cos(t))/64,(y+2*sin(t))/64)
        bm = bmesh.new()
        bm.from_mesh(mesh)
        bmesh.ops.triangulate(bm,faces=list(bm.faces))
        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
        bm.normal_update()
        assert all(v.link_faces and v.is_manifold for v in bm.verts)
        assert all(e.is_contiguous and e.is_manifold for e in bm.edges)
        assert all(f.calc_area()>1e-9 for f in bm.faces)
        # Signed volume per component, so a flipped island cannot hide in the sum.
        volumes = np.zeros(len(self.starts))
        bm.verts.index_update()
        from bisect import bisect_right
        for f in bm.faces:
            a,b,c = f.verts
            i = bisect_right(self.starts,a.index)-1
            ref = self.v[self.starts[i]]
            volumes[i] += (a.co-ref).dot((b.co-ref).cross(c.co-ref))/6
        assert min(volumes)>1e-10,(self.name,volumes)
        bm.to_mesh(mesh)
        bm.free()
        mesh.update()
        obj = bpy.data.objects.new(self.name,mesh)
        scene.collection.objects.link(obj)
        mesh.materials.append(glass if self.name=='Glass' else paint)
        parts[self.name] = obj
        counts[self.name] = len(mesh.polygons)
        coords = np.array([unity(v.co) for v in mesh.vertices])
        a,b = coords.min(0),coords.max(0)
        line = f'{self.name}: {len(mesh.polygons)} tris, {len(volumes)} closed outward shells, min {a.round(4)} max {b.round(4)}'
        print(line)
        log.append(line)


    def beam(self,a,b,width,color,n=4):
        # A square or triangular section, aligned to the least parallel axis.
        d = (V(b)-V(a)).normalized()
        ref = V((0,1,0)) if abs(d.y)<.92 else V((1,0,0))
        u = d.cross(ref).normalized()
        v = d.cross(u)
        radius = width*(.707107 if n==4 else .59)
        offsets = [radius*(u*cos(t)+v*sin(t)) for t in angles(n,pi/n)]
        self.loft([[V(p)+o for o in offsets] for p in (a,b)],color)

def angles(n,start=0):
    return [start+2*pi*i/n for i in range(n)]

groups = {}
def publish(meshes,budget,target=None):
    coords = np.array([unity(v) for m in meshes for v in m.v])
    a,b = coords.min(0),coords.max(0)
    origin = (a+b)/2
    origin[1] = a[1]
    assert abs(a[1])<.0001, a
    for m in meshes:
        m.v = [p-blender(origin) for p in m.v]
        m.finish()
    total = sum(counts[m.name] for m in meshes)
    name = meshes[0].name
    groups[name] = [parts[m.name] for m in meshes]
    dims = b-a
    line = f'{name} W x D x H (m) {dims[[0,2,1]].round(5)} | {total}/{budget} tris | recentered by {origin.round(5)}'
    print(line,flush=True)
    log.append(line)
    assert total<=budget,line
    if target:
        assert np.allclose(dims[[0,2,1]],target,atol=.0001),line

def bollard(state):
    m = Mesh('Bollard'+state)
    m.box(-.18,.18,0,.047,-.18,.18,'joint','rail')
    fallen = state=='_Fallen'
    bent = state=='_Bent'
    if fallen:
        # A torn, hollow socket. The broken shaft rests on a flat facet.
        rim = [.16,.206,.117,.172,.135,.228]
        m.loft([[(r*cos(t),rim[i] if h is None else h,r*sin(t))
                 for i,t in enumerate(angles(6))]
                for r,h in [(.14,.04),(.14,None),(.105,None),(.105,.073)]],
               lambda j,i:['ochre' if i!=4 else 'rust','steel','rust'][j],'rust','recess')
    n = 7 if fallen else 8
    rings = [(.15 if fallen else .04,.14),(.48,.14),(.59,.14),(.737,.14),
             (.85,.14),(.958,.14),(1.018,.107),(1.05,.059)]
    if fallen:
        del rings[5]
    rows = []
    for j,(h,r) in enumerate(rings):
        row = []
        for i,t in enumerate(angles(n)):
            radius = r
            if bent and j in (1,2) and i in (5,6,7):
                radius -= (.07 if i==6 else .029)*(1 if j==1 else .6)
            x,z = radius*cos(t),radius*sin(t)
            if fallen:
                d = h+.102+([0,.028,-.012,.044,-.016,.036,-.009][i] if j==0 else 0)
                row.append((d*.966+z*.259,.14*cos(pi/n)+x,-d*.259+z*.966))
            elif bent and j:
                # Tilt about a buckled ankle, keeping the plate flat.
                u = (h-.08)*sin(radians(20))+x*cos(radians(20))
                row.append((u*.866-z*.5,.08+(h-.08)*cos(radians(20))-x*sin(radians(20)),u*.5+z*.866))
            else:
                row.append((x,h,z))
        rows.append(row)
    def stripe(j,i):
        if j in (1,3): return 'dark'
        if j==0 and i==5 and bent: return 'ochre'
        if j==len(rows)-2: return 'chip' if i==6 else 'sun'
        return 'yellow'
    m.loft(rows,stripe,'joint','sun')
    if not fallen:
        m.prism([(-.068,.044),(.018,.044),(-.01,.107)],-.131,-.095,'scuff')
    publish([m],150, (.36,.36,1.05) if not state else None)

def cart(m,simple=False):
    # Nose at -Z in the loose variants. Rotate the parked carts as a unit.
    def bar(a,b,w=.048,c='bright'):
        m.beam(a,b,w,c,3 if simple else 4)
    def point(side,t,h):
        return (side*(.202+.06*t+.039*h),.46+(.389+.054*t)*h,
                -.393+.714*t+(.063*t-.078)*h)
    def outline(h,margin,dy):
        return [(x+s*margin,y+dy,z+(2*t-1)*margin)
                for s,t in [(-1,0),(1,0),(1,1),(-1,1)]
                for x,y,z in [point(s,t,h)]]

    m.loft([outline(0,.023,dy) for dy in (-.037,.022)],'steel','zinc','tray')
    # Mitred corners keep the heavy lip continuous even on the simplified cart.
    m.ring([outline(1,r,dy) for r,dy in
            [(.03,.032),(-.034,.032),(-.034,-.032),(.03,-.032)]],
           ['snow','bright','zinc','bright'])
    for s in (-1,1):
        bar(point(s,0,.49),point(s,1,.49))
        for t in (0,1/3,2/3,1):
            bar(point(s,t,0),point(s,t,1))
        bar((s*.254,.163,.358),(s*.297,.997,.449),.062,'zinc')
        bar((s*.254,.17,.36),(s*.189,.17,-.421),.058,'zinc')
        bar((s*.254,.173,.358),point(s,0,0),.052,'steel')
        bar(point(s,1,1),(s*.297,.99,.449),.05 if simple else .052,'bright')
        if not simple:
            bar(point(s,1,0),(s*.27,.46,.393),.05,'zinc')
        for t in (0,1):
            # Right leading fork knocked askew.
            yaw = radians(32 if s==1 and t==0 and not simple else 0)
            tilt = radians(16 if yaw else 0)
            r = .078
            center = V((s*(.252 if t else .19),0,.35 if t else -.39))
            rot = Matrix.Rotation(yaw,3,'Y') @ Matrix.Rotation(tilt,3,'Z')
            def axle(a,y,z):
                return center + rot @ V((a,y,z))
            if simple:
                # Spend the extra facets on the wheels facing the entrance.
                if t:
                    m.loft([[(center.x+u,.1*(cos(k)+cos(pi/5)),center.z+.093*sin(k))
                             for k in angles(5)] for u in (-.04,.04)],'rubber')
                else:
                    m.box(center.x-.04,center.x+.04,0,.17,center.z-.07,center.z+.07,'rubber')
            else:
                center.y = r*cos(tilt)+.036*sin(tilt)
                for a,b,radius,c in [(-.036,.036,r,'rubber'),(.032,.046,.04,'steel')]:
                    m.loft([[axle(s*u,radius*cos(k),radius*sin(k)) for k in angles(8 if c=='rubber' else 6)]
                            for u in (a,b)],c)
                bar(axle(-s*.04,0,0),(center.x,.199,center.z+.015),.054,'joint')
    for t in (0,1):
        bar(point(-1,t,.49),point(1,t,.49))
        for x in ([0] if simple else [-.34,.34]):
            bar(point(x,t,0),point(x,t,1))
    bar((-.19,.17,-.417),(.19,.17,-.417),.055,'steel')
    if simple:
        m.box(-.33,.33,.938,1.0525,.38,.506,'grip')
    else:
        m.loft([[(x,.995+r*cos(k),.439+r*1.14*sin(k)) for k in angles(8,pi/8)]
                for x,r in [(-.33,.062),(-.273,.062),(-.26,.056),
                            (.26,.056),(.273,.062),(.33,.062)]],
               lambda j,i:'red' if j in (0,4) else 'grip','wine','wine')

def loose_cart(tipped):
    m = Mesh('ShoppingCart'+('_Tipped' if tipped else ''))
    cart(m)
    if tipped:
        # Roll onto the outer handle and wheel, settling both against the ground.
        points = np.array([unity(p) for p in m.v])
        # Find a supporting plane through front basket, rear rim and rear caster.
        regions = [points[points[:,2]<0],points[(points[:,2]>=0)&(points[:,1]>.45)],
                   points[(points[:,2]>=0)&(points[:,1]<=.45)]]
        normal = np.array([1,0,0])
        for _ in range(10):
            triple = np.array([r[np.argmin(r @ normal)] for r in regions])
            normal = np.cross(triple[1]-triple[0],triple[2]-triple[0])
            normal /= normal[0]
        assert min(points @ normal) >= triple[0] @ normal - .00001
        rot = V(normal).rotation_difference(V((0,1,0))).to_matrix()
        m.v = [blender(rot @ V(p)) for p in points]
        floor = min(p.z for p in m.v)
        for p in m.v: p.z -= floor
    # Keep the v01 placement envelope after settling the thicker basket.
    width,depth = (1.13355,1.03585) if tipped else (.66191,1.0085)
    span = np.ptp(np.array(m.v),axis=0)
    for p in m.v:
        p.x *= width/span[0]
        p.y *= depth/span[1]
    publish([m],700,(width,depth,.67625 if tipped else 1.05228))


def corral():
    m = Mesh('CartCorral')
    # Leave a clear aisle along -Z. Each full-size basket has its own slot.
    for i in range(-2,3):
        m.transform = lambda p: (i-p[0],p[1],.095-p[2])
        first = len(m.v)
        cart(m,True)
        parked = np.array([unity(v) for v in m.v[first:]])
        # Match the five individual boxes in MartFrontImport, handle at -Z.
        assert np.allclose(parked.min(0),(i-.331,0,-.411),atol=.0001)
        assert np.allclose(parked.max(0),(i+.331,1.0525,.596),atol=.0001)
        assert parked[-8:,2].max() < -.28
    log.append('Five parked carts, 0.338 m gaps, handles at -Z. Individual collider bounds passed.')
    m.transform = lambda p:p
    for s in (-1,1):
        x = s*2.63
        for z in (-.88,.88):
            m.box(x-.12,x+.12,0,.065,z-.12,z+.12,'joint','rail')
            m.box(x-.074,x+.074,.06,1.03,z-.074,z+.074,'steel')
            m.box(x-.1,x+.1,.92,1.1,z-.1,z+.1,'yellow','sun')
            m.box(x-.088,x+.088,.065,.26,z-.088,z+.088,'ochre','yellow')
        for y in (.395,1.018):
            if s==1 and y>1:
                m.loft([[(a,h,z) for a,h in rect(cx-.066,cx+.066,cy-.066,cy+.066)]
                       for z,cx,cy in [(-.88,x,y),(-.29,x-.04,y-.03),(.12,x-.16,y-.18),(.88,x,y)]],
                       lambda j,i:'scuff' if j==1 and i==1 else 'steel','steel','steel')
            else:
                m.box(x-.066,x+.066,y-.066,y+.066,-.88,.88,'steel','zinc')
    for y in (.395,1.018):
        m.box(-2.63,2.63,y-.066,y+.066,.814,.946,'steel','zinc')
    for x in (-1.15,1.15):
        m.loft([[(x+u,y,.88+v) for u,v in rect(-r,r,-r,r)]
                for y,r in [(0,.102),(.064,.071),(1.09,.071)]],
               lambda j,i:'joint' if j==0 else 'rail','joint','zinc')
    publish([m],1800,(5.5,2,1.1))

def posts_and_carts():
    for state in ('','_Bent','_Fallen'): bollard(state)
    for tipped in (False,True): loose_cart(tipped)
    corral()

posts_and_carts()

def clipped(w,d,r):
    return [(-w+r,-d),(w-r,-d),(w,-d+r),(w,d-r),(w-r,d),(-w+r,d),(-w,d-r),(-w,-d+r)]

def casing(m,rows,c,top):
    m.loft([[(x,y,z) for x,z in clipped(w,d,r)] for w,d,y,r in rows],c,'shadow',top)

def chest():
    m = Mesh('IceFreezer_Chest')
    m.box(-.85,.85,0,.083,-.406,.406,'joint')
    # Buckled enamel around a recessed front corner.
    rows = []
    for h,dent in [(.068,0),(.28,.021),(.54,.107),(.67,.036),(.841,0)]:
        path = clipped(.887,.431,.037)
        path[1:1] = [(-.77,-.431),(-.61+dent*.5,-.431+dent),(-.45,-.431+dent*.3),(-.32,-.431)]
        rows.append([(x,h,z) for x,z in path])
    m.loft(rows,lambda j,i: ('patina' if i==1 and j in (1,2) else
                             'porcelain' if i==2 and j==2 else 'shell'),'tan','joint')
    casing(m,[(.892,.437,.062,.038),(.892,.437,.129,.038),(.883,.43,.144,.04)],
           lambda j,i:'tan' if j==0 else 'patina','patina')
    for path,c in [
            ([(-.826,.065),(-.42,.065),(-.52,.1),(-.735,.108),(-.78,.128)],'rust'),
            ([(.482,.065),(.81,.065),(.776,.127),(.677,.103),(.63,.118)],'rust'),
            ([(-.8,.13),(-.71,.13),(-.744,.218),(-.775,.157)],'scuff'),
            ([(.701,.13),(.783,.13),(.751,.184)],'scuff')]:
        m.prism(path,-.439,-.424,c)
    for h in (.24,.305,.37):
        m.box(.48,.77,h,h+.029,-.436,-.42,'shadow')
    casing(m,[(.9,.45,.812,.046),(.9,.45,.853,.046)],'patina','porcelain')
    m.box(-.811,.811,.851,.86,-.369,.367,'recess')
    for s in [-1,1]:
        # Rear-hinged lid with an inset panel, gasket and folded pull.
        a = radians(9.5 if s>0 else 0)
        m.transform = lambda p:(p[0]+s*.445,.863+p[1]*cos(a)-p[2]*sin(a),.408+p[2]*cos(a)+p[1]*sin(a))
        m.box(-.421,.421,-.011,.009,-.81,-.004,'joint')
        m.loft([[(x,h,z-.404) for x,z in clipped(w,d,.031)]
                for h,w,d in [(0,.436,.428),(.059,.436,.428),(.08,.412,.404),
                              (.08,.351,.329),(.063,.334,.312)]],
               lambda j,i:['shell','porcelain','porcelain','patina'][j],'patina','shell')
        m.box(-.122,.122,.012,.082,-.855,-.794,'joint','rail')
        m.box(-.101,.101,.048,.093,-.858,-.809,'rail','steel')
        for x in (-.303,.303):
            m.box(x-.047,x+.047,-.04,.053,-.036,.032,'rail','steel')
    m.transform = lambda p:p
    m.box(-.026,.026,.534,.818,-.439,-.428,'patina')
    m.box(-.046,.046,.677,.794,-.449,-.431,'rail','zinc')
    # Fit the raised lid within the requested total height.
    top = max(v.z for v in m.v)
    for v in m.v:
        if v.z>.45: v.z = .45+(v.z-.45)*.6/(top-.45)
    publish([m],600,(1.8,.9,1.05))

def slope(x,h,z):
    return x,.874+.8*(z+.39)+h,z

def glazing():
    g = Mesh('Glass')
    g.transform = lambda p:slope(*p)
    g.box(-.832,.832,-.019,0,-.388,-.044,'ice')
    # Four exterior corners, three interior corners. Bridge both faces and
    # close the thickness around both boundaries, leaving the aperture empty.
    outer = rect(-.832,.832,-.044,.306)
    hole = [(.242,.058),(.41,.094),(.293,.179)]
    base = len(g.v)
    g.starts.append(base)
    for h in (0,-.019):
        g.v.extend(blender(slope(x,h,z)) for x,z in outer+hole)
    def face(*indices):
        g.f.append([base+i for i in indices])
        g.c.append('ice')
    for a,b,c in [(0,1,4),(1,5,4),(1,2,5),(2,6,5),(2,3,6),(3,4,6),(3,0,4)]:
        face(a,b,c)
        face(c+7,b+7,a+7)
    for path in [(0,1,2,3),(4,5,6)]:
        for i,a in enumerate(path):
            b = path[(i+1)%len(path)]
            face(a,b,b+7,a+7)
    return g,hole

def ice_bag(m,x,z,angle):
    # Lie along the shelf, tapering from a full pillow to a gathered neck.
    def local(u,v,h):
        return (x+u*cos(angle)-v*sin(angle),h,z+u*sin(angle)+v*cos(angle))
    first = len(m.v)
    m.loft([[local(u,w*cos(k),-.124+r*sin(k)) for k in angles(5,pi/2)]
            for u,w,r in [(-.222,.067,.048),(-.15,.12,.095),
                          (.054,.12,.094),(.145,.034,.034)]],
           lambda j,i:'frost' if j<2 else 'bag','bag','ice')
    m.smooth.update(range(first,len(m.v)))
    # A narrow cinch and flared fold of plastic beyond it.
    m.loft([[local(u,v,h) for v,h in [(-w,-.131),(w,-.131),(0,top)]]
            for u,w,top in [(.122,.043,-.052),(.16,.033,-.058),(.229,.075,-.039)]],
           lambda j,i:'tie' if j==0 else 'snow','ice','frost')

def merchandiser():
    m = Mesh('IceFreezer_Glass')
    g,hole = glazing()
    m.box(-.84,.84,0,.08,-.403,.41,'joint')
    # Recess the well beneath the sloped liner so the front row sits clear.
    casing(m,[(.9,.45,.061,.04),(.9,.45,.202,.04),(.889,.44,.795,.04),
              (.824,.39,.58,.04)],lambda j,i:['red','cream','liner'][j],'deep')
    for s in (-1,1):
        m.loft([[(s*x,y,z) for z,y in [(-.413,.781),(.405,.781),(.405,1.481),(-.413,.845)]]
                for x in (.818,.888)],'cream')
    m.box(-.889,.889,.785,1.476,.301,.439,'cream','beige')
    m.box(-.9,.9,1.447,1.5,.274,.45,'cream','edge')
    m.transform = lambda p:slope(*p)
    m.box(-.83,.83,-.265,-.20,-.407,.31,'liner','shelf')
    for j,z in enumerate((-.188,.127)):
        for i,x in enumerate((-.535,0,.535)):
            ice_bag(m,x,z,radians((4,-3,3,-3,4,-4)[3*j+i]))
    # The crossbar sits between rows so it never hides the middle bag.
    m.ring([[(x,h,z) for x,z in path] for path,h in [
        (rect(-.895,.895,-.418,.315),.032),(rect(-.81,.81,-.358,.259),.032),
        (rect(-.81,.81,-.358,.259),-.089),(rect(-.895,.895,-.418,.315),-.089)]],
        ['edge','joint','beige','cream'])
    m.box(-.822,.822,-.068,.03,-.068,-.022,'joint','steel')
    for x in (-.419,.419):
        m.box(x-.13,x+.13,.019,.075,-.42,-.367,'joint','zinc')
    m.ring([[((x-.315)*scale+.315,h,(z-.11)*scale+.11) for x,z in hole]
            for scale,h in [(1.18,.002),(1,.002),(1,0),(1.18,0)]],
           ['crack','liner','ice','ice'])
    m.transform = lambda p:p
    m.box(-.9,.9,.786,.876,-.45,-.402,'cream','edge')
    for h in (.307,.383):
        m.box(-.772,-.432,h,h+.041,-.45,-.426,'shadow')
    publish([m,g],600,(1.8,.9,1.5))

chest()
merchandiser()

texture = palette()
bpy.ops.export_scene.fbx(filepath=str(OUT/'MartFront.fbx'),object_types={'MESH'},
    apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',
    bake_space_transform=True,mesh_smooth_type='FACE',use_triangles=True,
    bake_anim=False,add_leaf_bones=False)


def check_export():
    # Reimport before moving any original object for the contact sheet.
    before = set(scene.objects)
    bpy.ops.wm.fbx_import(filepath=str(OUT/'MartFront.fbx'))
    bpy.context.view_layer.update()
    imported = set(scene.objects)-before
    assert len(imported)==len(parts)
    for obj in imported:
        name = obj.name.split('.')[0]
        src = parts[name]
        xyz = np.array([obj.matrix_world @ v.co for v in obj.data.vertices])
        expected = np.array([v.co for v in src.data.vertices])
        assert np.allclose(xyz.min(0),expected.min(0),atol=.0001),(name,xyz.min(0),expected.min(0))
        assert np.allclose(xyz.max(0),expected.max(0),atol=.0001),(name,xyz.max(0),expected.max(0))
        assert len(obj.data.polygons)==counts[name]
        assert all(len(f.vertices)==3 and f.area>0 for f in obj.data.polygons)
        assert obj.data.uv_layers.active
        def swatches(mesh):
            return sorted(tuple(int(8*a) for a in item.uv) for item in mesh.uv_layers.active.data)
        assert swatches(src.data)==swatches(obj.data)
        bpy.data.objects.remove(obj,do_unlink=True)
    log.append('FBX round trip passed: 9 mesh names, bounds, triangles and UV swatches.')
    print(log[-1],flush=True)

check_export()
(OUT/'Source~'/'validation.log').write_text('\n'.join(log)+'\n',encoding='utf-8')

def render():
    tree = paint.node_tree
    shader = tree.nodes.get('Principled BSDF')
    shader.inputs['Roughness'].default_value = .85
    image = tree.nodes.new('ShaderNodeTexImage')
    image.image = texture
    image.interpolation = 'Closest'
    tree.links.new(image.outputs[0],shader.inputs['Base Color'])
    # Preview the existing URP material's tint and alpha on the upper faces.
    tree = glass.node_tree
    shader = tree.nodes.get('Principled BSDF')
    shader.inputs['Base Color'].default_value = (.263,.604,.89,1)
    shader.inputs['Roughness'].default_value = .14
    mix = tree.nodes.new('ShaderNodeMixShader')
    side = tree.nodes.new('ShaderNodeNewGeometry')
    trans = tree.nodes.new('ShaderNodeBsdfTransparent')
    shader.inputs['Alpha'].default_value = .35
    tree.links.new(side.outputs['Backfacing'],mix.inputs[0])
    tree.links.new(shader.outputs[0],mix.inputs[1])
    tree.links.new(trans.outputs[0],mix.inputs[2])
    tree.links.new(mix.outputs[0],tree.nodes.get('Material Output').inputs['Surface'])

    quick = 'quick' in sys.argv
    scene.render.engine = 'CYCLES'
    scene.cycles.samples = 3 if quick else 12
    scene.cycles.max_bounces = 2
    scene.cycles.use_denoising = True
    scene.view_settings.view_transform = 'AgX'
    scene.view_settings.look = 'AgX - Medium High Contrast'
    scene.world = bpy.data.worlds.new('Studio')
    scene.world.node_tree.nodes.get('Background').inputs[0].default_value = (.67,.713,.78,1)
    sun = bpy.data.lights.new('Daylight','SUN')
    sun.energy,sun.angle = 2.75,.18
    light = bpy.data.objects.new('Key',sun)
    scene.collection.objects.link(light)
    light.rotation_euler = V((.42,.4,1)).to_track_quat('Z','Y').to_euler()
    cam = bpy.data.cameras.new('Check')
    cam.type = 'ORTHO'
    scene.camera = bpy.data.objects.new(cam.name,cam)
    scene.collection.objects.link(scene.camera)
    scene.render.image_settings.file_format = 'PNG'
    scene.render.resolution_percentage = 100
    bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.001))
    mat = bpy.data.materials.new('Studio backdrop')
    mat.node_tree.nodes.get('Principled BSDF').inputs[0].default_value = (.233,.224,.216,1)
    bpy.context.object.data.materials.append(mat)
    scale = .5 if quick else 1
    width = scene.render.resolution_x = int(1200*scale)
    height = scene.render.resolution_y = int(2060*scale)
    cam.ortho_scale = 20.6
    sheet = np.ones((height,width*2+8,4),dtype=np.float32)*.26
    sheet[:,:,3] = 1
    temp = OUT/'Reference~'/'_column.png'
    for col,pitch in enumerate([74.5,45]):
        rot = Matrix.Rotation(pi,3,'Z') @ Matrix.Rotation(radians(90-pitch),3,'X')
        scene.camera.rotation_euler = rot.to_euler()
        scene.camera.location = rot @ V((0,0,40))
        def place(name,x,y,s,yaw):
            objects = groups[name]
            turn = Matrix.Rotation(radians(yaw*col),3,'Z') * s
            points = np.array([rot.transposed() @ (turn @ v.co)
                               for obj in objects for v in obj.data.vertices])
            u,v,_ = (points.min(0)+points.max(0))/2
            off = V((u-x,(v-y)/sin(radians(pitch)),0))
            for obj in objects:
                obj.matrix_world = Matrix.Translation(off) @ turn.to_4x4()
        place('Bollard',-4.63,8.18,3.14,25)
        place('Bollard_Bent',-1.94,8.18,3.14,22)
        place('Bollard_Fallen',2.56,8.18,3.14,13)
        place('IceFreezer_Glass',-3,3.63,2.5,24)
        place('IceFreezer_Chest',2.9,3.63,2.5,24)
        place('ShoppingCart',-3.15,-1.62,3.62,27)
        place('ShoppingCart_Tipped',2.45,-1.62,3.62,-26)
        place('CartCorral',0,-7.12,1.73,16)
        scene.render.filepath = str(temp)
        bpy.ops.render.render(write_still=True)
        tile = bpy.data.images.load(str(temp))
        tile.colorspace_settings.name = 'Non-Color'
        buf = np.empty(width*height*4,dtype=np.float32)
        tile.pixels.foreach_get(buf)
        left = col*(width+8)
        sheet[:,left:left+width] = buf.reshape((height,width,4))
        bpy.data.images.remove(tile)
        temp.unlink()
    result = bpy.data.images.new('MartFront_Blender_v02',sheet.shape[1],height,alpha=False)
    result.pixels.foreach_set(sheet.ravel())
    result.filepath_raw = str(OUT/'Reference~'/(result.name+'.png'))
    result.file_format = 'PNG'
    result.save()

if 'mesh' not in sys.argv:
    render()
