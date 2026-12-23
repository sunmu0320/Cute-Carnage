"""Blender 5 --background --python-exit-code 1 --python build_mart_signs.py
Author in metres (right, up, out of the sign). Only the two loose meshes
have non-zero origins. The Unity builder replaces the Blender checks/log.
"""
from math import cos, sin, pi, radians, tan
from pathlib import Path
import bmesh
import bpy
import numpy as np
from mathutils import Vector, Matrix, geometry

OUT = Path(__file__).resolve().parents[1]
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'
V = Vector
N = 512
plain, lit = [bpy.data.materials.new("M_MartSigns" + k) for k in ("", "_Lit")]
# 3 rows of swatches below two large, individually painted panel islands.
palette = dict(
    red='ae4435', wine='702e26', trim='f3d39c', rim='ffe8b8',
    shade='b58357', face='ffdb96', side='85491f', edge='fff0b8',
    dead='a18c79', dull='594439', ghost='d77a63', black='302627',
    steel='64504a', bolt='a7886c', copper='f78836', post='894333',
    concrete='bba58e', cap='dbc4a7', glass='a78f80', lamp='fff0ae',
    rust='a25330', worn='f3d39c', crack='bba58e', flake='ffda92')
rgb = {k: tuple(bytes.fromhex(c)) for k, c in palette.items()}
tiles = {k: ((i % 8)*64, (i // 8)*64) for i,k in enumerate(palette)}
panels = {'wall': (12,204,488,86), 'road': (12,306,488,198)}


def paint():
    pixels = np.full((N,N,4), 255, dtype=np.uint8)
    canvas = pixels[:,:,:3]
    canvas[:] = rgb['red']
    for k,(x,y) in tiles.items():
        canvas[y:y+64,x:x+64] = rgb[k]
    rng = np.random.default_rng(1729)

    def chip(x,y,w,h,color):
        for j in range(-h,h+1):
            r = int(w*(1-.77*abs(j)/h)*rng.uniform(.58,1.16))
            shift = int((j/h)*w*.47+sin(j*.71)*w*.14)
            canvas[y+j,x+shift-r:x+shift+r+1] = rgb[color]

    for name,(x,y,w,h) in panels.items():
        # Broad planes of sun-faded tomato paint and a dark gasket.
        for j in range(-6,h+6):
            canvas[y+j] = np.array(rgb['red']) + int(12*j/h-6)
        for i in [1,2,3,4]:
            canvas[y+i:y+i+1,x:x+w] = rgb['wine']
            canvas[y+h-i:y+h-i+1,x:x+w] = rgb['wine']
            canvas[y:y+h,x+i] = canvas[y:y+h,x+w-i] = rgb['wine']
        scars = ([(19,16,7,6),(85,5,6,3),(351,79,15,6),(471,72,5,3),
                  (402,5,8,3),(294,5,5,2)] if name=='wall' else
                 [(15,123,10,13),(265,187,13,7),(16,35,6,7),(444,12,9,4),
                  (480,88,8,7),(183,9,10,5),(56,190,12,5)])
        for a,b,r,s in scars:
            chip(x+a,y+b,r+1,s,'wine')
            chip(x+a,y+b+1,r,s,'cap')
            chip(x+a+r+2,y+b-3,2,2,'shade')
    # Chipped enamel over oxide along a short length of the moulding.
    x,y = tiles['worn']
    for i in range(6,58):
        bottom = int(18+7*sin(i*.49)+4*cos(i*.94))
        top = int(37+9*cos(i*.29)+5*sin(i*.71))
        if 9<i<43 or 46<i<53:
            canvas[y+bottom:y+top,x+i] = rgb['rust']
            if 15<i<32 or 35<i<39:
                canvas[y+bottom+5:y+top-5,x+i] = rgb['dull']
            if i%12<5:
                canvas[y+top:y+top+5,x+i] = rgb['shade']
    for key in ('post','flake'):
        x,y = tiles[key]
        for a,b,w,h in ([(12,51,8,7),(51,16,9,8)] if key=='flake' else
                         [(11,13,8,8),(18,8,8,4),(53,31,7,6),(48,26,6,3),(9,46,4,4)]):
            chip(x+a,y+b,w,h,'rust' if key!='flake' else 'shade')
            chip(x+a,y+b+1,w-2,h-1,'cap' if key!='post' else 'wine')
            chip(x+a+5,y+b-5,2,1,'rust')
    x,y = tiles['crack']
    for j in range(64):
        i = int(25+j*.26+4*sin(j*.23)+1.5*sin(j*.6))
        canvas[y+j,x+i-2:x+i] = rgb['cap']
        canvas[y+j,x+i:x+i+2] = rgb['dull']
        if 18<j<37:
            canvas[y+j,x+i+j-18:x+i+j-17] = rgb['steel']
    tex = bpy.data.images.new("T_MartSigns_BaseColor", N, N, alpha=False)
    tex.pixels.foreach_set((pixels.astype(np.float32)/255).ravel())
    tex.filepath_raw = str(OUT/(tex.name+".png"))
    tex.file_format = 'PNG'
    tex.save()
    return tex


def rot(deg):
    return Matrix.Rotation(radians(deg), 2)


def board(pole):
    lean = 12 if pole else 20
    matrix = Matrix.Rotation(radians(-lean),3,'X') @ Matrix.Rotation(radians(-6 if pole else 0),3,'Z')
    base = V((0,6.17,-.21) if pole else (0,0,2.1*sin(radians(20))+.025))
    return lambda p: base + matrix @ V(p)


def blender(p):
    # StreetKit baked FBX conversion plus Unity X reflection -> (x,y,-out).
    x,y,d = p
    return V((-x,d,y))


def unity(p):
    return V((p.x,p.y,-p.z))


def fmt(p):
    return '('+', '.join(f'{a:.5f}' for a in p)+')'


def rect(x,y,w,h):
    return [(x+i*w/2,y+j*h/2) for i,j in [(-1,-1),(1,-1),(1,1),(-1,1)]]


def circle(x,y,r,n):
    return [(x+r*cos(i*2*pi/n),y+r*sin(i*2*pi/n)) for i in range(n)]


def inset(loop, amount):
    out = []
    for i,b in enumerate(loop):
        a,c = loop[i-1], loop[(i+1)%len(loop)]
        u,v = (b-a).normalized(),(c-b).normalized()
        out.append(b+V((-u.y-v.y,u.x+v.x))*(amount/(1+u.dot(v))))
    return out


def cap_triangles(lines):
    # Constrain every outline segment, including collinear stroke shoulders.
    points = sum(lines,[])
    edges = []
    first = 0
    for line in lines:
        n = len(line)
        edges.extend((first+i,first+(i+1)%n) for i in range(n))
        first += n
    _,_,tris,source,_,_ = geometry.delaunay_2d_cdt(points,edges,[],0,1e-6)
    assert len(source)==len(points)
    for face in tris:
        tri = [source[i][0] for i in face]
        x,y = sum((points[i] for i in tri),V((0,0)))/3
        if sum((a.y>y)!=(b.y>y) and x<a.x+(b.x-a.x)*(y-a.y)/(b.y-a.y)
               for a,b in ((points[i],points[j]) for i,j in edges))%2:
            yield tri


class Part:
    def __init__(self,name,transform,origin=(0,0,0)):
        self.name, self.map, self.origin = name, transform, V(origin)
        self.verts, self.faces, self.uv = [], [], []
        self.local = []

    def solid(self,points,faces):
        start = len(self.verts)
        self.local.extend(map(V,points))
        self.verts.extend(blender(self.map(p)-self.origin) for p in points)
        for face,key in faces:
            self.faces.append([start+i for i in face])
            if key=='worn' and len(face)==3:
                u,v = tiles[key]
                a,b = np.array(points).min(0)[:2]
                w,h = np.array(points).max(0)[:2] - (a,b)
                for i in face:
                    x,y,_ = points[i]
                    self.uv.append(((u+6+52*(x-a)/w)/N,(v+6+52*(y-b)/h)/N))
            elif key in panels:
                u,v,w,h = panels[key]
                for i in face:
                    x,y,_ = points[i]
                    s,t = ((x/12+.5,y/2.1) if key=='wall' else (x/6+.5,y/2.5+.5))
                    self.uv.append(((u+w*s)/N,(v+h*t)/N))
            else:
                x,y = tiles[key]
                # Restrict solid colours to tile centres, allowing mip padding.
                r = 26 if key in ('post','crack','worn','flake') else 5
                coords = rect(x+32,y+32,r*2,r*2) if len(face)==4 else circle(x+32,y+32,r,len(face))
                self.uv.extend((a/N,b/N) for a,b in coords)

    def loft(self,rows,color,top=None,bottom=None):
        n = len(rows[0])
        faces = [(list(reversed(range(n))),bottom or color)]
        for j in range(len(rows)-1):
            for i in range(n):
                a,b = n*j+i,n*j+(i+1)%n
                k = color(j,i) if callable(color) else color
                faces.append(([a,b,b+n,a+n],k))
        faces.append((list(range(n*(len(rows)-1),n*len(rows))),top or color))
        self.solid(sum(rows,[]),faces)

    def slab(self,path,lo,hi,color,side=None,holes=(),bevel=0,edge='edge'):
        # Wind counterforms clockwise. Shared vertices keep sides watertight.
        loops = []
        for j,path2 in enumerate([path,*holes]):
            line = list(map(V,path2))
            if (sum(a.cross(b) for a,b in zip(line,line[1:]+line[:1]))>0) == bool(j):
                line.reverse()
            loops.append(line)
        front = [inset(line,bevel) for line in loops] if bevel else loops
        flat = sum(loops,[])
        n = len(flat)
        points = [(x,y,d) for d in (lo,hi-bevel) for x,y in flat]
        if bevel:
            points += [(x,y,hi) for x,y in sum(front,[])]
        faces = []
        for lines,offset,key in [(loops,0,side or color),(front,len(points)-n,color)]:
            for tri in cap_triangles(lines):
                faces.append(([i+offset for i in tri],key))
        base = 0
        for line in loops:
            for i in range(len(line)):
                a,b = base+i,base+(i+1)%len(line)
                faces.append(([a,b,b+n,a+n],side or color))
                if bevel:
                    faces.append(([a+n,b+n,b+2*n,a+2*n],edge))
            base += len(line)
        self.solid(points,faces)

    def box(self,x,y,w,h,lo,hi,color,side=None,**kw):
        self.slab(rect(x,y,w,h),lo,hi,color,side,**kw)

    def tube(self,path,r,color,n=6):
        path = list(map(V,path))
        rows = []
        axis = V((0,0,1))
        for i,p in enumerate(path):
            t = (path[min(i+1,len(path)-1)]-path[max(i-1,0)]).normalized()
            b = t.cross(axis).normalized()
            axis = b.cross(t).normalized()
            rows.append([p+axis*x+b*y for x,y in circle(0,0,r,n)])
        self.loft(rows,color)

    def finish(self):
        mesh = bpy.data.meshes.new(self.name)
        mesh.from_pydata(self.verts,[],self.faces)
        mesh.materials.append(lit if 'Letters' in self.name else plain)
        mesh.update()
        assert not mesh.validate(verbose=True)
        for loop,uv in zip(mesh.uv_layers.new(name='UVMap').data,self.uv,strict=True):
            loop.uv = uv
        bm = bmesh.new()
        bm.from_mesh(mesh)
        bmesh.ops.triangulate(bm,faces=list(bm.faces))
        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
        assert all(f.calc_area()>1e-9 for f in bm.faces),(self.name,[[fmt(v.co) for v in f.verts] for f in bm.faces if f.calc_area()<=1e-9][:4])
        assert all(e.is_manifold and e.is_contiguous for e in bm.edges),self.name
        assert bm.calc_volume(signed=True)>0
        bm.to_mesh(mesh)
        bm.free()
        mesh.update()
        obj = bpy.data.objects.new(self.name,mesh)
        scene.collection.objects.link(obj)
        obj.location = blender(self.origin)
        coords = np.array([unity(V((-p.x,p.z,p.y))+self.origin) for p in self.verts])
        count = len(mesh.polygons)
        if self.name.startswith("Facade"):
            assert coords[:,2].max() <= 1e-6
        report.append(f'{self.name}  {count} tris  min {fmt(coords.min(0))}  max {fmt(coords.max(0))}  origin {fmt(unity(self.origin))}')
        return count

# Hand-cut channel letters, in hundredths of each glyph's bounding box.
letters = {
    'W': [(0,100),(24,100),(33,49),(45,100),(55,100),(67,49),(76,100),(100,100),
          (80,0),(59,0),(50,40),(41,0),(20,0)],
    'E': [(0,0),(0,100),(100,100),(100,76),(40,76),(40,62),(89,62),(89,39),
          (40,39),(40,25),(100,25),(100,0)],
    'S': [(0,56),(0,85),(21,100),(80,100),(100,85),(100,65),(63,65),(63,76),(38,76),
          (38,65),(88,51),(100,42),(100,14),(79,0),(18,0),(0,13),(0,35),(37,35),
          (37,24),(62,24),(62,34),(12,48)],
    'T': [(0,100),(100,100),(100,75),(70,75),(70,0),(30,0),(30,75),(0,75)],
    'M': [(0,0),(0,100),(27,100),(50,63),(73,100),(100,100),(100,0),(70,0),
          (70,44),(53,12),(47,12),(30,44),(30,0)],
    'A': [(0,0),(32,100),(68,100),(100,0),(68,0),(63,17),(37,17),(32,0)],
    'R': [(0,0),(0,100),(81,100),(100,85),(100,53),(88,42),(77,38),(100,0),
          (62,0),(40,34),(37,34),(37,0)]}
counters = {'A': [(40,40),(50,73),(60,40)], 'R': [(37,58),(62,58),(62,76),(37,76)]}


def glyph(part,ch,x,y,w,h,depth,angle=0,anchor=(0,0),style='on'):
    def shape(path):
        return [V((x,y))+rot(angle) @ (V(((i/100-.5)*w,(j/100-.5)*h))-V(anchor)) for i,j in path]
    front,side,edge = {'on':('face','side','edge'), 'off':('dead','dull','dead'),
                       'loose':('face','shade','edge'),'ghost':('ghost','ghost','ghost')}[style]
    part.slab(shape(letters[ch]),*depth,front,side,
              [shape(counters[ch])] if ch in counters else [],0 if style=='ghost' else .012,edge)


def frame(body,w,h,y):
    # A crushed corner, with a crease in both lips of the rolled trim.
    pole = w==6
    x,b,t = w/2,y-h/2,y+h/2
    contour = [(-x+.06,b),(x-.08,b),(x,b+.08),(x,t-.10),(x-.12,t),
               (-x+.67,t),(-x+.39,t+.045),(-x+.13,t-.12),(-x+.058,t-.33),
               (-x,t-.57),(-x,b+.06)]
    body.slab(contour,0,.075 if pole else .218,'wine','wine')
    if pole:
        # Torn lower right edge reveals the recessed cross bars.
        torn = [(2.13,b),(2.32,b+.22),(2.31,b+.3),(2.44,b+.38),(2.56,b+.61),
                (2.55,b+.68),(2.69,b+.74),(2.73,b+.83),(2.91,b+.91),(3,b+.88)]
        for j in (0,.4):
            body.box(2.49,b+.15+j,.92,.105,.067,.166,'steel','dull',bevel=.009,edge='bolt')
            body.slab(circle(2.77,b+.15+j,.037,6),.165,.19,'bolt','dull')
        body.box(2.77,b+.54,.105,1.04,.075,.136,'dull','black')
        skin = [contour[0],*torn,*contour[3:]]
        body.slab(skin,.074,.23,'road','wine')
        for i in (1,4,7):
            a,c = torn[i:i+2]
            body.slab([a,c,(a[0]-.068,a[1]+.037)],.228,.234,'cap')
    else:
        body.slab(contour,.215,.23,'wall','wine')
    outside = list(map(V,contour))
    inside = [V(p) for p in [(-x+.14,b+.115),(x-.15,b+.115),(x-.115,b+.15),
              (x-.115,t-.15),(x-.15,t-.115),(-x+.69,t-.115),(-x+.43,t-.09),
              (-x+.26,t-.19),(-x+.155,t-.37),(-x+.115,t-.59),(-x+.115,b+.145)]]
    rows = []
    for f,z in [(0,.205),(.01,.273),(.21,.296),(.88,.296),(1,.278),(1,.205)]:
        rows.append([(*a.lerp(c,f),z+(.07 if i==7 else -.032 if i==6 else 0)*min(1,(z-.205)*15))
                     for i,(a,c) in enumerate(zip(outside,inside))])
    faces = []
    n = len(contour)
    for j,k in enumerate(['shade','rim','trim','shade','shade','shade']):
        for i in range(n):
            a,c = i,(i+1)%n
            l = (j+1)%len(rows)
            key = 'worn' if j==2 and i in (6,7) else k
            faces.append(([j*n+a,j*n+c,l*n+c,l*n+a],key))
    body.solid(sum(rows,[]),faces)
    # Folded triangular flap, proud of the frame.
    p = [(-x+.018,t-.54,.287),(-x+.35,t+.036,.326),(-x+.53,t-.02,.281),
         (-x+.39,t-.26,.363),(-x+.25,t-.18,.425)]
    body.solid(p,[([0,1,4],'rim'),([1,2,4],'trim'),([2,3,4],'trim'),
                  ([3,0,4],'shade'),([3,2,1,0],'shade')])
    for a,length in ([(-4.34,1.22),(3.52,.82)] if not pole else [(-1.48,.44)]):
        body.box(a,b+.061,length,.083,.294,.299,'worn','shade')
    body.box(x*.64,t-.058,w*.102,.083,.294,.299,'worn','shade')


def facade():
    mount = board(False)
    body,on,blink,dead = [Part('Facade_'+s,mount) for s in ('Board','LettersOn','LettersFlicker','LetterDead')]
    frame(body,12,2.1,1.05)
    # Wall plates reach the back datum. Wedges intersect the casing just at its back.
    for x in [-5,-1.75,1.75,5]:
        d = 2.1*sin(radians(20))+.025
        body.map = V
        body.loft([[(a,0,0),(a,0,d+.01),(a,1.94,.048),(a,1.94,0)]
                    for a in (x-.085,x+.085)],'steel')
        body.box(x,.97,.32,1.94,0,.055,'dull')
        body.map = mount
    for word,start,widths in [('WEST',-5.51,[1.81,.94,1.02,1.04]),('MAR',.06,[1.34,1.19,1.02])]:
        x = start
        for ch,w in zip(word,widths):
            glyph(dead if ch=='S' else blink if ch in 'MR' else on,ch,x+w/2,1.14,w,1.25,
                  (.226,.516),style='off' if ch=='S' else 'on')
            x += w+.113
    rx = x-.113
    sx,sy = 5.215,1.645
    glyph(body,'T',4.74,1.14,1.32,1.25,(.228,.235),style='ghost')
    body.slab(circle(4.205,sy,.047,8),.232,.241,'rust')
    body.slab(circle(4.205,sy,.031,8),.239,.244,'black')
    body.slab(circle(sx,sy,.094,10),.23,.37,'steel')
    pivot = V((sx,sy,.37))
    loose = Part('Facade_LooseT',mount,mount(pivot))
    anchor = (.554,.785)
    glyph(loose,'T',sx,sy,1.42,1.98,(.37,.65),32,anchor,'loose')
    def wear(points):
        loose.slab([V((sx,sy))+rot(32) @ (V(p)-V(anchor)) for p in points],.648,.653,'cap')
    wear([(-.69,.64),(-.58,.69),(-.55,.63),(-.43,.643),(-.52,.567),(-.69,.54)])
    wear([(.068,-.97),(.16,-.886),(.196,-.91),(.27,-.75),(.27,-.97)])
    loose.slab(circle(sx,sy,.133,12),.647,.681,'rust','dull')
    loose.slab(circle(sx,sy,.108,10),.68,.74,'bolt','steel',bevel=.014,edge='dead')
    loose.slab([V((sx,sy))+rot(49) @ V(p) for p in rect(0,0,.176,.023)],.738,.744,'black')
    end = V((4.10,-.49,.268))
    body.tube([(4.87,.45,.21),(4.88,.22,.295),(4.74,-.138,.29),
               (4.54,-.36,.26),(4.24,-.414,.254),end],.062,'black',8)
    for i in [-1,0,1]:
        body.tube([end+V((.034,.015,.013*i)),end+V((-.075,-.046+i*.032,.025*i)),
                   end+V((-.166-i*.042,-.134+i*.082,.045*i))],.015,'copper')
    # Bound the entire sweep using the arc length between samples.
    left = min((rot(a) @ (p-pivot).xy).x+sx for p in loose.local for a in np.arange(-8,8.01,.25))
    gap = left-rx-.01
    clearance = min(p.z for p in loose.local)-.299
    assert min(gap,clearance)>.04
    report.append(f'Facade sweep +/-8 deg: R gap >= {gap:.3f} m, lower trim gap {clearance:.3f} m')
    report.append('CableSparks '+fmt(unity(mount(end+V((-.166,-.134,0))))))
    return [body,on,blink,dead,loose]

def support(body,x):
    def ring(cx,y,d,w,h,b):
        return [(cx+a,y,d+c) for a,c in
                [(-w+b,-h),(w-b,-h),(w,-h+b),(w,h-b),(w-b,h),(-w+b,h),(-w,h-b),(-w,-h+b)]]
    body.loft([ring(x,0,0,.626,.59,.048),ring(x,.49,0,.596,.56,.066),
               ring(x,.575,0,.544,.514,.1)],
              lambda j,i: 'cap' if j else 'crack' if i==4 else 'concrete','cap','concrete')
    body.box(x,.618,.805,.098,-.405,.405,'rust','post')
    for i in [-.315,.315]:
        for j in [-.315,.315]:
            body.loft([[(a,y,b) for a,b in circle(x+i,j,.056,6)] for y in (.66,.724)],'dull','bolt')
    head = 5.18-x*tan(radians(6))
    rows = [(x,.65,0,.232,.2)]
    if x>0:
        # Twist the front fold out in depth so it survives foreshortening.
        rows += [(x,1.94,0,.232,.20),(x+.07,2.26,.11,.24,.19),
                 (x-.25,2.53,.23,.17,.135),(x-.57,2.84,.355,.285,.235),
                 (x-.50,3.12,.235,.198,.185),(x-.345,3.48,.135,.231,.20)]
    rows.append((x,head,0,.232,.2))
    sections = [ring(*row,.036) for row in rows]
    if x>0:
        for j in (2,3,4,5):
            for i in range(8):
                a,b,c = sections[j][i]
                sections[j][i] = (a,b+(.125 if i in (3,4) else -.076)*(-1)**j,c)
    def metal(j,i):
        if j==0 and i in (0,2,4,6): return 'post'
        if i%2: return 'rust'
        if j in (2,4): return 'wine'
        return 'post' if i==4 else 'wine'
    body.loft(sections,metal,'wine','wine')
    body.box(x,head-.205,.616,.195,-.29,.319,'post','wine',bevel=.015,edge='rust')
    for i in [-.192,.192]:
        body.slab(circle(x+i,head-.205,.051,6),.315,.363,'bolt','dull',bevel=.009,edge='dead')


def pole():
    mount = board(True)
    body,on,blink = [Part('Pole_'+k,mount) for k in ('Body','LettersOn','LettersFlicker')]
    frame(body,6,2.5,0)
    body.map = V
    for x in [-1.73,1.73]:
        support(body,x)
    # Keep one body mesh, restoring board coordinates for the lamp hardware.
    body.map = mount
    for word,y,widths in [('WEST',.628,[1.47,.817,.838,.862]),('MART',-.433,[1.167,1.073,.844,.862])]:
        x = -sum(widths)/2-.135-.03
        for i,(ch,w) in enumerate(zip(word,widths)):
            glyph(blink if i==3 and word=='WEST' else on,ch,x+w/2,y,w,.777,(.226,.432))
            x += w+.09
    body.box(-2.21,1.196,.255,.097,.245,.366,'steel','black')
    body.tube([(-2.21,1.19,.33),(-2.21,1.41,.526)],.055,'steel')
    pivot = V((2.697,.69,.407))
    body.tube([(2.43,1.12,.035),(2.43,1.267,.069),(2.48,1.314,.195),
               (2.55,1.286,.312),(2.61,1.17,.372),(2.637,.886,.388),pivot],.034,'black',7)
    loose = Part('Pole_LooseLamp',mount,mount(pivot))
    loose.slab(circle(pivot.x,pivot.y,.075,8),.36,.47,'steel','black')
    loose.slab(circle(pivot.x,pivot.y,.032,6),.465,.486,'bolt','dull')
    for broken,part in [(False,body),(True,loose)]:
        def light(p):
            x,y,d = p
            if broken:
                return pivot+V((* (rot(34) @ V((x,y-.31))),d))
            return V((-2.21,1.556,.514))+Matrix.Rotation(radians(-16),3,'X') @ V(p)
        part.map = lambda p: mount(light(p))
        if broken:
            part.box(0,.212,.088,.193,-.036,.04,'steel','dull')
        part.box(0,0,.516,.345,-.094,.097,'black','steel',bevel=.018,edge='dull')
        part.box(0,0,.41,.248,.094,.109,'glass' if broken else 'lamp','bolt')
        if broken:
            for i,j in [(-.19,-.12),(.19,-.12),(.13,.12),(-.16,.12)]:
                part.slab([(i,j),(-.024,.003),(.017,.017)],.107,.112,'black')
    return [body,on,blink,loose]


texture = paint()
report = ['Blender | Unity root-space bounds (m) | Unity prefab links pending editor build',
          'Facade: flickerLetters, sparks, loosePart not set yet',
          'Pole: flickerLetters, loosePart not set yet, sparks intentionally null']
for name,make in [('Facade',facade),('Pole',pole)]:
    parts = make()
    total = sum(p.finish() for p in parts)
    report.append(f'{name} total {total} tris')
    assert total <= 2500
print('\n'.join(report))
bpy.ops.export_scene.fbx(filepath=str(OUT/'MartSigns.fbx'), object_types={'MESH'},
    apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',
    bake_space_transform=True,mesh_smooth_type='FACE',use_triangles=False,
    bake_anim=False,add_leaf_bones=False)
(OUT/'Source~'/'import.log').write_text('\n'.join(report)+'\n',encoding='utf-8')


def check_views():
    # Standalone background scene only. Emission is tinted through the same atlas
    # as URP. Preview illumination and the camera are created AFTER FBX export.
    for mat in (plain,lit):
        mat.use_nodes = True
        graph = mat.node_tree
        bsdf = graph.nodes.get('Principled BSDF')
        bsdf.inputs['Roughness'].default_value = .85
        image = graph.nodes.new('ShaderNodeTexImage')
        image.image = texture
        graph.links.new(image.outputs[0],bsdf.inputs['Base Color'])
        if mat==lit:
            tint = graph.nodes.new('ShaderNodeMixRGB')
            tint.blend_type = 'MULTIPLY'
            tint.inputs[0].default_value = 1
            tint.inputs[2].default_value = (1.6,1.05,.5,1)
            graph.links.new(image.outputs[0],tint.inputs[1])
            graph.links.new(tint.outputs[0],bsdf.inputs['Emission Color'])
            bsdf.inputs['Emission Strength'].default_value = 1
    scene.render.engine = 'CYCLES'
    scene.cycles.samples = 8
    scene.cycles.max_bounces = 1
    scene.cycles.use_denoising = True
    scene.view_settings.view_transform = 'AgX'
    scene.view_settings.look = 'AgX - Medium High Contrast'
    scene.world = bpy.data.worlds.new('Studio')
    scene.world.use_nodes = True
    scene.world.node_tree.nodes.get('Background').inputs[0].default_value = (.6,.59,.57,1)
    sun = bpy.data.lights.new('Key','SUN')
    sun.energy,sun.angle = 2.65,.12
    light = bpy.data.objects.new('Key',sun)
    scene.collection.objects.link(light)
    light.rotation_euler = V((.45,.89,1)).to_track_quat('Z','Y').to_euler()
    cam = bpy.data.cameras.new('Check')
    cam.type = 'ORTHO'
    scene.camera = bpy.data.objects.new(cam.name,cam)
    scene.collection.objects.link(scene.camera)
    scene.render.image_settings.file_format = 'PNG'
    scene.render.resolution_percentage = 100
    bpy.context.view_layer.update()
    for sign in ('Facade','Pole'):
        points = []
        for obj in scene.objects:
            if obj.type!='MESH': continue
            obj.hide_render = not obj.name.startswith(sign)
            if not obj.hide_render:
                points.extend(obj.matrix_world @ v.co for v in obj.data.vertices)
        for view,pitch in [('Front',0),('Game66',66.5)]:
            angle = radians(pitch)
            axis = V((0,cos(angle),sin(angle)))
            up = V((0,-sin(angle),cos(angle)))
            ys = [p.dot(up) for p in points]
            wide = sign=='Facade'
            scene.render.resolution_x = 1440 if wide else 880
            cam.ortho_scale = 13.1 if wide else 7.1
            ratio = (max(ys)-min(ys)+.78)/cam.ortho_scale
            scene.render.resolution_y = round(scene.render.resolution_x*ratio)
            cam.ortho_scale *= max(1,ratio)
            scene.camera.rotation_euler = (pi/2-angle,0,pi)
            scene.camera.location = axis*24+up*((min(ys)+max(ys))/2)
            scene.render.filepath = str(OUT/'Reference~'/f'{sign}_{view}.png')
            bpy.ops.render.render(write_still=True)


check_views()

