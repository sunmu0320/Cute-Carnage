"""Blender 5.2: blender -b --factory-startup --python build_half_open_box.py -- <output folder>
Coordinates in metres. -Y is the label side. The origin is at the centre of the footprint.
"""
size = (0.60, 0.31, 0.33)  # width, depth, total height including raised flap
flap_angle = 40.0          # degrees from the shut position
crush_depth = 0.095        # vertical drop of the front left rim
crush_width = 0.225        # length of the crushed zone on the long wall

from pathlib import Path
import math
import sys
import bmesh
import bpy
from mathutils import Vector

if "--" in sys.argv:
    OUT = Path(sys.argv[sys.argv.index("--")+1])
elif Path(__file__).parent.name == 'Source~':
    OUT = Path(__file__).resolve().parents[1]
else:
    OUT = Path.cwd() / "Assets/Art/Props/HalfOpenCardboardBox"
    if not (Path.cwd()/"ProjectSettings/ProjectVersion.txt").is_file():
        raise SystemExit("Run from the Unity project root or supply -- <output folder>")
OUT.mkdir(parents=True, exist_ok=True)
W, D, H = size
a = math.radians(flap_angle)
# Total depth includes the peeled tape and any rear overhang of the half-depth flap.
D = (D - .008) / (1 + .5 * max(0, -math.cos(a)))
t = 0.006
L = D/2
rise = L*math.sin(a)
reach = L*math.cos(a)
h = H-rise
c, d = crush_width, crush_depth
assert .1 < c < W*.48 and 0 < d < h*.74 and 15 < flap_angle <= 93
name = "HalfOpenCardboardBox"
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.scene.unit_settings.system = 'METRIC'

# One atlas. All cut edges share a solid, lighter liner swatch.
swatches = dict(kraft='9C8770', lid='A89279', fold='89735E', ridge='B19B82',
                liner='C3AA8C', inside='706050', shadow='514437', seam='786451',
                tape='D3AF8D', peel='E2C2A2', label='F4F1EA', ink='827871')
texw, texh = 256, 128

def paint():
    im = bpy.data.images.new("T_"+name+"_BaseColor", texw, texh, alpha=False)
    data = []
    for y in range(texh):
        for x in range(texw):
            if y < 64:
                key = list(swatches)[min(11, (y//16)*4+x//64)]
            elif y < 96:
                key = 'liner'
            else:
                # Barcode sticker strip, printed entirely inside white margins.
                key = 'label'
                if 102 <= y < 122 and 23 <= x < 232:
                    if ((x//3)*37 ^ (x//9)*11) % 17 < 9:
                        key = 'ink'
            data.extend([n/255 for n in bytes.fromhex(swatches[key])] + [1.0])
    im.pixels.foreach_set(data)
    im.filepath_raw = str(OUT/(im.name+".png"))
    im.file_format = 'PNG'
    im.save()

def build(level):
    verts, faces, uvdata, indices = [], [], [], {}
    near, far = level == 0, level == 2

    def face(points, key, normal, reverse_skin=False):
        points = list(map(Vector, points))
        if key == 'bars':
            xmin,xmax = min(p.x for p in points),max(p.x for p in points)
            zmin,zmax = min(p.z for p in points),max(p.z for p in points)
            uv = [(.01+.98*(p.x-xmin)/(xmax-xmin),(97+30*(p.z-zmin)/(zmax-zmin))/128) for p in points]
        else:
            i = list(swatches).index(key)
            u,v = (32+64*(i%4))/256, (8+16*(i//4))/128
            uv = [(u+0.018*math.cos(k*math.tau/len(points)),
                   v+0.018*math.sin(k*math.tau/len(points))) for k in range(len(points))]
        n = (points[1]-points[0]).cross(points[2]-points[0])
        assert n.length > 1e-9, points
        if n.dot(Vector(normal)) < 0:
            points.reverse()
            uv.reverse()
        f = []
        for p in points:
            co = tuple(round(x,7) for x in (p.x-W/2,p.y-D/2,p.z))
            idx=(co,reverse_skin)
            if idx not in indices:
                indices[idx] = len(verts)
                verts.append(co)
            f.append(indices[idx])
        faces.append(f)
        uvdata.append(uv)

    up, down = (0,0,1),(0,0,-1)
    front, back, left, right = (0,-1,0),(0,1,0),(-1,0,0),(1,0,0)
    # The two walls share an accordion spine. Each hard fold terminates at a
    # vertex of the rim or the base, never at an arbitrary point on a quad.
    A, B, C, E = (0,0,0),(W,0,0),(W,D,0),(0,D,0)
    peak = (.70*d,.48*d,h-d)
    knee = (.14*d,.095*d,h-1.35*d)
    valley = (.47*d,.35*d,h-1.12*d)
    toe = (0,0,(h-1.35*d)*.28)
    q, r = (.55*c,.05*d,h-.32*d),(c,0,h)
    s, j = (.045*d,.33*D,h-.30*d),(0,.48*D,h)
    F, G, K = (W,0,h),(W,D,h),(0,D,h)
    def wall(poly, normal, key='kraft'):
        face(poly,key,normal)
        if level == 1:
            face(poly,'inside',tuple(-v for v in normal), True)
        elif near:
            face([inset(p) for p in poly],'inside',tuple(-v for v in normal))

    def inset(p):
        x,y,z = p
        return (x+t*(1-2*x/W),y+t*(1-2*y/D),z if z>0 else t)

    if far:
        face([A,B,F,r], 'kraft',front)
        face([A,r,peak],'fold',front)
        face([A,E,K,j],'kraft',left)
        face([A,j,peak],'fold',left)
    else:
        for end, top, rim, bend, mid, normal in [
            (B,F,r,q,(c*.69,0,h-1.21*d),front),
            (E,K,j,s,(0,D*.37,h-1.15*d),left)]:
            wall([A,end,mid,toe],normal)
            wall([mid,end,top,rim],normal)
            wall([toe,mid,knee],normal,'kraft')
            wall([knee,mid,valley],normal,'fold')
            wall([valley,mid,peak],normal,'ridge')
            if near:
                # A second ridge breaks up the deep fold into two planar pleats.
                pinch = Vector(peak).lerp(Vector(mid),.56).lerp(Vector(bend),.16)
                pinch += Vector(normal)*.011
                wall([peak,mid,pinch],normal,'fold')
                wall([mid,bend,pinch],normal,'kraft')
                wall([pinch,bend,peak],normal,'fold')
            else:
                wall([peak,mid,bend],normal,'fold')
            wall([bend,mid,rim],normal,'kraft')
    wall([B,C,G,F],right)
    wall([E,C,G,K],back)
    face([A,B,C,E],'kraft',down)
    if near:
        face([inset(p) for p in [A,B,C,E]],'shadow',up)
        ring=[peak,q,r,F,G,K,j,s]
        for p,b in zip(ring,ring[1:]+ring[:1]):
            face([p,b,inset(b),inset(p)],'liner',up)
    elif not far:
        face([A,B,C,E],'shadow',up,True)

    # Three closed panels. Continue the corner folds across the leading lid.
    def raised(p, dz=t):
        return (p[0],p[1],p[2]+dz)
    def lid(tri,key='lid'):
        face([raised(p,0 if far else t) for p in tri],key,up)
    def lip(p,b,normal,wide=True):
        if near:
            # A wider chamfer keeps exposed cut edges visible from above.
            delta = Vector(normal)*(.003 if wide else .0012)
            low = [Vector(v)+delta+Vector((0,0,.001)) for v in (p,b)]
            for edge in low:
                edge.x = min(W,max(0,edge.x))
                edge.y = min(D,edge.y)
            face([low[0],low[1],raised(b),raised(p)],'liner',normal)
            if normal == front or normal == back or wide:
                face([p,b,low[1],low[0]],'seam',down)
        elif not far:
            face([p,b,raised(b),raised(p)],'liner',normal)
    m = (.48*c,D/2,h)
    n = (W-.048,D/2,h)
    if far:
        lid([peak,r,m],'fold')
        lid([peak,m,j],'lid')
    else:
        fold = (.37*c,.34*D,h-.20*d)
        lid([peak,q,fold],'ridge')
        lid([fold,q,r],'fold')
        lid([fold,r,m])
        lid([peak,fold,s],'fold')
        lid([s,fold,j],'ridge')
        lid([j,fold,m])
        lip(peak,q,front)
        lip(s,peak,left)
        lip(q,r,front,wide=False)
        lip(j,s,left,wide=False)
    lid([m,r,F,n])
    lid([F,(W,D,h),(W-.048,D,h),n])
    lid([j,m,(m[0],D,h),K])
    lip(r,F,front,wide=False)
    lip(m,n,back)
    lip(m,(m[0],D,h),right)
    lip(n,(n[0],D,h),left)
    lip(K,j,left,wide=False)
    lip(F,G,right,wide=False)
    if far:
        face([m,n,(n[0],D,h),(m[0],D,h)],'shadow',up)

    # Full width rear hinge. Outer face stays inside the reference bounds.
    flap_normal = (0,math.sin(a),math.cos(a))
    columns = [0,.48,.68,1] if near else [0,.55,1] if not far else [0,1]
    strips = []
    for f in columns:
        sag = .008 if .45 < f < .6 else .003 if f==.68 else 0
        x=f*W
        p=(x,D,h)
        b=(x,D-reach-.6*sag,H-sag)
        offset=Vector(flap_normal)*t
        # Past vertical, keep the inner skin seated on the rim and below the height limit.
        offset.z = max(0, offset.z)
        inner = Vector(b)-offset
        if near:
            inner += Vector((0,math.cos(a),-math.sin(a)))*.003
        strips.append([p,b,inner,Vector(p)-offset])
    for lft,rgt in zip(strips,strips[1:]):
        face([lft[0],rgt[0],rgt[1],lft[1]],'kraft',flap_normal)
        face([lft[3],rgt[3],rgt[2],lft[2]],'inside',tuple(-v for v in flap_normal))
        if not far:
            face([lft[1],rgt[1],rgt[2],lft[2]],'liner',up)
    if not far:
        face(strips[0],'liner',left)
        face(strips[-1],'liner',right)
    # Thin adhesive and two printed labels. No diffuse wear baked into the atlas.
    if not far:
        z=h+t+.0006
        tapeX=.70*W
        x0,x1=tapeX-.014,tapeX+.014
        y=D*.235
        face([(.84*c,y-.009,z),(W-.02,y-.009,z),(W-.02,y+.009,z),(.84*c,y+.009,z)],'tape',up)
        path=[(y+.009,z+.0005),(.003,z+.0005),(-.002,h+.002),(-.002,h-.023)]
        if near:
            path.extend([(-.003,h-.033),(-.006,h-.041),(-.008,h-.05)])
        # Give the turned end a paper-thin return, not coplanar backfaces.
        for i,((ya,za),(yb,zb)) in enumerate(zip(path,path[1:])):
            poly=[(x0,ya,za),(x1,ya,za),(x1,yb,zb),(x0,yb,zb)]
            if i==len(path)-2:
                poly[-1] = (x0,yb,zb-.004)
            face(poly,'tape' if i<3 else 'peel',(0,-1,1))
            if near:
                rev=[(x,yy+.00038,zz-.00038) for x,yy,zz in poly]
                face(rev,'tape',(0,1,-1))
                for k,side in [(1,right),(3,left)]:
                    m=(k+1)%4
                    face([poly[k],poly[m],rev[m],rev[k]],'peel',side)
                if i==len(path)-2:
                    face([poly[2],poly[3],rev[3],rev[2]],'ridge',down)
        for low,high in [(.105,.232),(.275,.422)]:
            x0,x1=.832*W,.93*W
            z0,z1=low*h,high*h
            e=.0018
            outline=[(x0,z0),(x1,z0),(x1,z1),(x0,z1)]
            if near:
                outline=[(x0+e,z0),(x1-e,z0),(x1,z0+e),(x1,z1-e),
                         (x1-e,z1),(x0+e,z1),(x0,z1-e),(x0,z0+e)]
            face([(x,-.00065,z) for x,z in outline],'bars',front)
    mesh = bpy.data.meshes.new(name+"_LOD"+str(level))
    mesh.from_pydata(verts,[],faces)
    mesh.update()
    assert not mesh.validate(verbose=True), "invalid mesh"
    layer=mesh.uv_layers.new(name='UVMap')
    for p,uv in zip(mesh.polygons,uvdata):
        for k,pt in zip(p.loop_indices,uv):
            layer.data[k].uv=pt
    # Triangulate in place so the FBX exporter doesn't name a temporary copy ".001".
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()
    obj=bpy.data.objects.new(mesh.name,mesh)
    bpy.context.scene.collection.objects.link(obj)
    mesh.polygons.foreach_set('use_smooth',[False]*len(mesh.polygons))
    mesh.calc_loop_triangles()
    assert all(tri.area>1e-10 for tri in mesh.loop_triangles)
    print(mesh.name,len(mesh.loop_triangles),"triangles",tuple(round(k,5) for k in obj.dimensions))

paint()
for lod in range(3):
    build(lod)
bpy.ops.export_scene.fbx(filepath=str(OUT/(name+".fbx")),object_types={'MESH'},
    apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',
    bake_space_transform=True,mesh_smooth_type='FACE',use_triangles=False,
    bake_anim=False,add_leaf_bones=False)

