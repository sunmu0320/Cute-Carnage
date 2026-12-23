"""Blender 5.2 -b --factory-startup --python-exit-code 1 -P build_mart_yard.py
Author in Unity X,Y,Z metres. Pass -- quick for drafts, -- mesh to skip previews.
Only files below MartYard are generated. The editor builder owns prefab assembly.
"""
from pathlib import Path
from math import radians, sin, cos, pi
import sys
import bpy
import bmesh
import numpy as np
from mathutils import Vector as V, Matrix

OUT = Path(__file__).resolve().parents[1]
MART = OUT.parents[1]/'Buildings/Mart'
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'
log = ['Blender '+bpy.app.version_string+' | Unity coordinates, metres | ground origins']
parts = {}
counts = {}
paint = bpy.data.materials.new('M_MartYard')
teal = bpy.data.materials.new('M_MartYard_Teal')

# Two banks in one point-sampled 128px texture. Only the shipping enamel changes.
colors = dict(
    tin='8895a5', flash='a3b0bf', bevel='97a4b3', edge='6d7d8f',
    shadow='4b5665', cream='f2d8ab', trim='c9b894', dark='29292b',
    oxide='88573e', flake='a16b49', pit='664638', rail='586576',
    slat='778393', shine='8d9bab', recess='434d59', cap='9faab4',
    slab='c2bcaf', slab2='c6c0b4', cut='999386', crack='726c61',
    yellow='ffda26', fade='f2c43b', rubber='2b292a', lip='424144',
    ramp='b2ac9f', rim='d1ccbf', stone='a49b8c', chalk='ddd6c7',
    body='ac4e47', high='bf6057', low='883832', seam='692e2c',
    inside='393234', floor='473e3a', iron='b6b4aa', clasp='807e79',
    black='201e20', curl='acb8c3', under='35383f', joint='7c8b99')
alternate = dict(body='508585',high='639998',low='3b696a',seam='2f5052')
tiles = {key: (4+8*(i%8),4+8*(i//8)) for i,key in enumerate(colors)}

def palette():
    data = np.ones((64,128,4),dtype=np.float32)
    for offset,bank in [(0,colors),(64,colors | alternate)]:
        for k,(x,y) in tiles.items():
            x += offset
            data[y-4:y+4,x-4:x+4,:3] = np.array(tuple(bytes.fromhex(bank[k])))/255
    tex = bpy.data.images.new('T_MartYard_BaseColor',128,64,alpha=False)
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

    def box(self,x,X,y,Y,z,Z,c,top=None,bottom=None):
        self.loft([[(a,h,b) for a,b in rect(x,X,z,Z)] for h in (y,Y)],c,bottom,top)

    def prism(self,path,z,Z,c,front=None,back=None):
        self.loft([[(x,y,d) for x,y in path] for d in (z,Z)],c,front,back)

    def finish(self,lo,hi):
        mesh = bpy.data.meshes.new(self.name)
        mesh.from_pydata(self.v,[],self.f)
        assert not mesh.validate(verbose=True)
        uv = mesh.uv_layers.new(name='UVMap')
        for poly,key in zip(mesh.polygons,self.c):
            x,y = tiles[key]
            for j,index in enumerate(poly.loop_indices):
                t = 2*pi*j/poly.loop_total
                uv.data[index].uv = ((x+2*cos(t))/128,(y+2*sin(t))/64)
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
        mesh.materials.append(paint)
        parts[self.name] = obj
        counts[self.name] = len(mesh.polygons)
        coords = np.array([unity(v.co) for v in mesh.vertices])
        a,b = coords.min(0),coords.max(0)
        line = f'{self.name}: {len(mesh.polygons)} tris, {len(volumes)} closed outward shells, min {a.round(4)} max {b.round(4)}'
        print(line)
        log.append(line)
        assert np.allclose(a,lo,atol=.0001) and np.allclose(b,hi,atol=.0001)
        assert counts[self.name] <= 1500

def roof():
    m = Mesh('YardRoof_12x14')
    # Continuous dark under-sheet. The two cream gables sit on the end walls.
    profile = [(-7.4,4),(0,4.72),(7.3,4),(7.3,4.07),(0,4.79),(-7.4,4.07)]
    m.loft([[(x,y,z) for z,y in profile] for x in (-6.3,6.3)],
           lambda j,i:'shadow' if i in (0,1) else 'edge','edge','edge')
    for side in (-6,6):
        m.loft([[(x,4,-7.4),(x,4.733,0),(x,4,7.3)] for x in (side-.215,side+.215)],'cream')
    step = 12.6/25
    for sign,length in [(-1,7.4),(1,7.3)]:
        for i in range(25):
            x = -6.3+step*i
            lifted = sign<0 and i in (5,6)
            def row(d,lift=False):
                def vertex(u,h):
                    bend = 0
                    if lift:
                        bend = max(0,d-3.12)*(.061+.208*((i-5+u/step)/2))
                    return (x+u,4.79-.72*d/length+h+bend,sign*d)
                return [vertex(a,b) for a,b in [(0,-.016),(.009,.007),(.08,.083),
                        (step-.075,.083),(step-.008,.007),(step,-.016)]]
            def finish(j,k):
                return ['edge','bevel',('curl' if lifted and j else 'tin'),'joint','shadow','shadow'][k]
            if lifted:
                m.loft([row(.04),row(3.12),row(5.24,True)],finish,'edge','bevel')
                m.loft([row(5.24),row(length)],finish,'edge','edge')
                continue
            m.loft([row(.04),row(length)],finish,'edge','edge')
            # Flecks and long angular patches follow the crowns of three panels.
            if (sign,i) not in [(1,3),(1,20),(-1,19)]: continue
            start,size = {3:(3.52,3.78),20:(1.45,1.94),19:(3.45,3.32)}[i]
            def scale(path,h,k):
                def ring(t):
                    return [(x+.081+u*.345,4.79-.72*(start+v*size)/length+t,
                            sign*(start+v*size)) for u,v in path]
                m.loft([ring(.081),ring(h)],k)
            scale([(0,.18),(.3,.13),(.38,.02),(.65,.05),(.89,0),(.95,.33),
                   (.74,.43),(1,.46),(.99,.92),(.65,.9),(.39,1),(.04,.96),
                   (.13,.68),(0,.63),(.16,.37)],.087,'oxide')
            scale([(.15,.26),(.43,.17),(.7,.2),(.56,.53),(.29,.49)],.09,'flake')
            scale([(.52,.81),(.9,.57),(.83,.87)],.09,'pit')
            scale([(.05,.06),(.19,.03),(.2,.09)],.087,'oxide')
    cap = [(-.31,4.79),(-.31,4.875),(-.2,4.943),(0,4.97),(.2,4.943),(.31,4.875),(.31,4.79)]
    m.loft([[(x,y,z) for z,y in cap] for x in (-6.3,6.3)],
           lambda j,i:['edge','bevel','flash','flash','bevel','edge','shadow'][i],'bevel','bevel')
    m.finish((-6.3,4,-7.4),(6.3,4.97,7.3))

def shutter(damage):
    m = Mesh('YardShutter_'+('Damaged' if damage else 'Closed'))
    m.box(-1.69,1.69,0 if damage else .05,3.2,.194,.21,'black')
    for side in (-1,1):
        x = side*1.61
        m.box(x-.09,x+.09,0,3.2,-.21,.19,'recess')
        m.box(x-.069,x+.069,.008,3.19,-.249,-.205,'rail','shine')
        m.box(x-.055,x+.055,.044,3.14,-.25,-.245,'slat')
    m.box(-1.53,1.53,3.065,3.2,-.23,.16,'rail','shine')
    m.box(-1.53,1.53,3.065,3.1,-.235,-.22,'shadow')
    def section(x,y,z):
        if damage:
            weight = max(0,1-abs(x-.08)/1.61)
            low = max(0,1-y/3.08)
            y += (.4*max(0,x/1.54)-.48*weight*(1-low))*low
            z += weight*(.036+.266*sin(pi*low))
        return (x,y,z)
    xs = [-1.54,-.67,.08,.84,1.54] if damage else [-1.54,1.54]
    if damage:
        # Recessed black skirt follows the crooked lower edge at gameplay pitch.
        m.loft([[(x,y,z) for y,z in rect(.001,.049+.4*x/1.54,-.201+.036*(1-x/1.54),.198)]
                for x in (.02,1.535)],'black')
    for i in range(16):
        y = .13+i*.185
        path = [(y,-.15),(y+.029,-.198),(y+.152,-.198),(y+.183,-.16),
                (y+.183,-.14),(y,-.14)]
        m.loft([[section(x,a,b) for a,b in path] for x in xs],
               lambda j,k:['shadow','slat' if i%4!=1 else 'joint','shine','rail','rail','rail'][k],
               'rail','rail')
    path = [(0,-.12),(.025,-.218),(.116,-.218),(.15,-.183),(.15,-.12)]
    m.loft([[section(x,a,b) for a,b in path] for x in xs],
           lambda j,k:['dark','rail','shine','rail','rail'][k],'rail','rail')
    m.finish((-1.7,0,-.25),(1.7,3.2,.21))

def dock():
    m = Mesh('YardDock')
    # Fracture runs through the slab. Inset the top fracture independently.
    toe = [(-7.5,-2.16),(-7.26,-2.28),(-7.16,-2.54),(-6.91,-2.61),(-6.69,-3)]
    broken = [(-7.5,-1.84),(-7.21,-2.11),(-7.08,-2.32),(-6.74,-2.5),(-6.41,-3)]
    def ring(h,breakline,shrink):
        return [(x,h,z) for x,z in breakline+[(2.5,-3),(2.5,3),(-7.43,3),(-7.5,2.93)]
                for x,z in [(x+shrink if x==-7.5 else x,z-shrink if z==3 else z)]]
    rows = [ring(0,toe,0),ring(.92,toe,0),ring(1.2,broken,.048)]
    m.loft(rows,lambda j,i: (['crack','stone','crack','cut'][i] if not j else
           ['stone','cut','crack','stone'][i]) if i<4 else ('cut' if not j else 'slab'),
           'cut','slab')
    for x in [-4.17,-.84]:
        m.box(x-.016,x+.016,1.184,1.201,-3.002,2.95,'cut')
        m.box(x-.017,x+.017,.01,1.185,-3.003,-2.99,'crack')
    # Angular islands of paint with missing chunks at the leading edge.
    for i,(a,b) in enumerate([(-6.43,-5.23),(-5.07,-4.19),(-4.15,-3.03),(-2.83,-.86),
                              (-.82,-.34),(-.20,1.18),(1.34,2.48)]):
        pts = [(a,-2.8),(b-.09,-2.8),(b-.14,-2.708),(b,-2.61),(b-.03,-2.49),
               (a+.33,-2.49),(a+.24,-2.55),(a+.19,-2.49),(a+.06,-2.49),
               (a+.10,-2.66),(a-.013,-2.68)]
        if i%2:
            pts = [(a+b-x,-5.29-z) for x,z in pts]
        m.loft([[(x,h,z) for x,z in pts] for h in (1.193,1.202)],'fade' if i==2 else 'yellow')
    for x in (-5.72,-3.27,-1.04,1.32):
        path = [(-.41,.24),(-.35,.17),(.35,.17),(.41,.24),(.41,1.01),(.35,1.08),
                (-.35,1.08),(-.41,1.01)]
        m.loft([[(x+a*s,.625+(b-.625)*s,z) for a,b in path]
                for z,s in [(-3.2,.89),(-3.14,1),(-2.982,1)]],
               lambda j,i:'lip' if i in (4,5,6) else 'rubber','rubber','rubber')
    m.finish((-7.5,0,-3.2),(2.5,1.202,3))
    wedge = Mesh('YardDock_Ramp')
    wedge.prism([(2.5,0),(2.5,1.2),(7.5,0)],-3,3,'ramp','cut','cut')
    wedge.finish((2.5,0,-3),(7.5,1.2,3))

def container():
    m = Mesh('Container_Body')
    m.box(-1.12,1.12,.02,.14,-2.8,2.8,'low','floor')
    m.box(-1.12,1.12,2.36,2.465,-2.88,2.88,'body','body','inside')
    for i in range(7):
        z = (i-3)*.715
        m.box(-1.13,1.13,2.45,2.55,z-.127,z+.127,'body','high')
    for s in (-1,1):
        x = s*1.13
        m.box(x-.085,x+.085,.035,.262,-2.875,2.875,'low','body')
        m.box(x-.085,x+.085,2.31,2.56,-2.875,2.875,'body','high')
        for t in (-1,1):
            z = t*2.821
            m.box(x-.09,x+.09,.17,2.43,z-.103,z+.103,'body')
            for y in (0,2.36):
                m.box(s*1.11-.14,s*1.11+.14,y,y+.24,z-.179,z+.179,'body','high')
        # Folded side skin. Insert a depressed vertex into one broad raised face.
        prof = [(1.11,-2.77)]
        for j in range(10):
            z = (j-4.5)*.54
            if s==1 and j==5:
                prof.extend([(1.11,z-.26),(1.197,z-.229),(1.197,z+.229),(1.11,z+.26)])
                continue
            prof.extend([(1.11,z-.197),(1.197,z-.134),(1.197,z+.134),(1.11,z+.197)])
        prof.extend([(1.11,2.77),(1.035,2.77),(1.035,-2.77)])
        m.loft([[(s*a,h,b) for a,b in prof] for h in (.179,2.39)],
               lambda j,i: ('inside' if i>=len(prof)-3 else
                            ['low','body','body','low'][i%4]),'low','body')
        if s==1:
            idx = len(m.f)-len(prof)-1+4*5+2
            face = m.f.pop(idx)
            m.c.pop(idx)
            center = len(m.v)
            m.v.append(blender((1.048,1.22,.347)))
            for j,a in enumerate(face):
                m.f.append([a,face[(j+1)%4],center])
                m.c.append(['seam','high','body','low'][j])
        for z,size in [(-1.84,1.02),(.65,.43),(1.82,.76)]:
            line = [(0,.061),(.15,.15),(.31,.143),(.42,.209),(.56,.165),
                    (.81,.154),(1,.043),(.7,.068),(.58,.05),(.19,.072)]
            m.loft([[(s*d,y*1.23,z+size*(u-.5)) for u,y in line] for d in (1.208,1.22)],'oxide')
            m.loft([[(s*d,y*1.23,z+size*(u-.5)) for u,y in [(.25,.098),(.43,.175),(.6,.12)]]
                    for d in (1.216,1.224)],'flake')
    m.box(-1.1,1.1,.123,2.39,2.775,2.87,'low')
    for j in range(4):
        x = (j-1.5)*.505
        m.box(x-.129,x+.129,.151,2.41,2.84,2.945,'body')
    for z in (-2.88,2.88):
        m.box(-1.05,1.05,.035,.141,z-.098,z+.098,'body','high')
        m.box(-1.05,1.05,2.35,2.553,z-.098,z+.098,'body','high')
    m.finish((-1.25,0,-3),(1.25,2.6,3))
    # Both states reuse the identical pair of door meshes at their closed coordinates.
    for sign,side in [(-1,'L'),(1,'R')]:
        d = Mesh('Container_Door_'+side)
        d.transform = lambda p:(sign*p[0],p[1],p[2])
        d.box(.008,1.042,.145,2.348,-2.845,-2.768,'low')
        for x in (.064,.982):
            d.box(x-.052,x+.052,.15,2.345,-2.9,-2.742,'body','high')
        for j in range(5):
            y = .21+j*.516
            d.box(.103,.948,y-.057,y+.057,-2.885,-2.73,'body','high')
        d.box(.38,.486,.18,2.31,-2.962,-2.878,'iron')
        for y in (.245,1.238,2.244):
            d.box(.296,.57,y-.083,y+.083,-2.988,-2.874,'clasp','iron')
            d.box(.308,.558,y-.073,y+.073,-3,-2.98,'iron')
        for y in (.48,2.01):
            d.box(.97,1.106,y-.095,y+.095,-2.933,-2.83,'low','body')
        d.finish((min(sign*.008,sign*1.106),.145,-3),(max(sign*.008,sign*1.106),2.348,-2.73))
    total = sum(n for k,n in counts.items() if k.startswith('Container_'))
    log.append(f'Container total {total} tris')
    assert total<=1500,total

texture = palette()
roof()
shutter(False)
shutter(True)
dock()
container()
bpy.ops.export_scene.fbx(filepath=str(OUT/'MartYard.fbx'),object_types={'MESH'},
    apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',
    bake_space_transform=True,mesh_smooth_type='FACE',use_triangles=True,
    bake_anim=False,add_leaf_bones=False)
(OUT/'Source~'/'validation.log').write_text('\n'.join(log)+'\n',encoding='utf-8')


def surface(mat,tex,offset=0):
    mat.use_nodes = True
    tree = mat.node_tree
    shader = tree.nodes.get('Principled BSDF')
    shader.inputs['Roughness'].default_value = .86
    image = tree.nodes.new('ShaderNodeTexImage')
    image.image = tex
    image.interpolation = 'Closest'
    if offset:
        uv = tree.nodes.new('ShaderNodeTexCoord')
        shift = tree.nodes.new('ShaderNodeVectorMath')
        shift.operation = 'ADD'
        shift.inputs[1].default_value = (offset,0,0)
        tree.links.new(uv.outputs['UV'],shift.inputs[0])
        tree.links.new(shift.outputs[0],image.inputs[0])
    tree.links.new(image.outputs[0],shader.inputs['Base Color'])

def warehouse():
    # Read-only copies of the existing module sources, for Blender previews only.
    wall = bpy.data.materials.new('Existing wall')
    surface(wall,bpy.data.images.load(str(MART/'Textures/T_MartWall_BaseColor.png')))
    source = {}
    for name,length in [('Wall_4m',4),('Wall_2m',2),('Wall_OpenFrame_4m',4),('Corner_Pillar',0)]:
        before = set(scene.objects)
        bpy.ops.wm.fbx_import(filepath=str(MART/'Models'/('Mart_'+name+'.fbx')))
        bpy.context.view_layer.update()
        geometry = []
        for o in set(scene.objects)-before:
            if o.type!='MESH': continue
            o.data.transform(o.matrix_world)
            o.matrix_world = Matrix.Identity(4)
            o.data.materials.clear()
            o.data.materials.append(wall)
            geometry.append(o)
            o.hide_render = True
        points = np.array([unity(v.co) for o in geometry for v in o.data.vertices])
        print('Bounds',name,points.min(0),points.max(0))
        source[name] = (geometry,length)
    result = []
    def place(name,x,z,yaw):
        geometry,length = source[name]
        for base in geometry:
            o = base.copy()
            scene.collection.objects.link(o)
            o.matrix_world = (Matrix.Translation(blender((x,0,z))) @
                              Matrix.Rotation(radians(-yaw),4,'Z') @
                              Matrix.Translation(blender((length,0,0))))
            result.append(o)
    for i in range(3):
        place('Wall_OpenFrame_4m' if i==1 else 'Wall_4m',-6+4*i,-7,0)
        place('Wall_4m',6-4*i,7,180)
    for side in (-1,1):
        for z in (-7,7):
            place('Corner_Pillar',side*6,z,0)
        for i in range(4):
            place('Wall_2m' if i==3 else 'Wall_4m',side*6,side*(-7+i*4),-90*side)
    return result

def render():
    quick = 'quick' in sys.argv
    surface(paint,texture)
    surface(teal,texture,.5)
    walls = warehouse()
    scene.render.engine = 'CYCLES'
    scene.cycles.samples = 3 if quick else 12
    scene.cycles.max_bounces = 2
    scene.cycles.use_denoising = True
    scene.view_settings.view_transform = 'AgX'
    scene.view_settings.look = 'AgX - Medium High Contrast'
    scene.world = bpy.data.worlds.new('Studio')
    scene.world.use_nodes = True
    scene.world.node_tree.nodes.get('Background').inputs[0].default_value = (.7,.695,.68,1)
    sun = bpy.data.lights.new('Daylight','SUN')
    sun.energy,sun.angle = 2.45,.21
    light = bpy.data.objects.new('Key',sun)
    scene.collection.objects.link(light)
    light.rotation_euler = V((.51,.68,1)).to_track_quat('Z','Y').to_euler()
    cam = bpy.data.cameras.new('Check')
    cam.type = 'ORTHO'
    scene.camera = bpy.data.objects.new(cam.name,cam)
    scene.collection.objects.link(scene.camera)
    scene.render.image_settings.file_format = 'PNG'
    scene.render.resolution_percentage = 48 if quick else 100
    bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.005))
    ground = bpy.context.object
    ground_material = bpy.data.materials.new('Studio backdrop')
    ground_material.diffuse_color = (.76,.75,.735,1)
    ground.data.materials.append(ground_material)

    def show(name,objects,angle):
        if 'containers' in sys.argv and not name.startswith('YardContainer'):
            return
        print('Rendering',name,flush=True)
        for obj in list(parts.values())+walls:
            obj.hide_render = obj not in objects
        ground.hide_render = name.startswith('YardRoof')
        bpy.context.view_layer.update()
        points = [o.matrix_world @ v.co for o in objects for v in o.data.vertices]
        for label,pitch,yaw in [('Game74_5',74.5,0),('View45',45,angle)]:
            rot = Matrix.Rotation(radians(180+yaw),3,'Z') @ Matrix.Rotation(radians(90-pitch),3,'X')
            xy = np.array([rot.transposed() @ p for p in points])
            center = V((xy.min(0)+xy.max(0))/2)
            w,h,_ = xy.max(0)-xy.min(0)
            scene.camera.rotation_euler = rot.to_euler()
            scene.camera.location = rot @ (center+V((0,0,40)))
            cam.ortho_scale = max(w,h)*1.16
            scene.render.resolution_x = round(1100*max(.52,min(1,w/h)))
            scene.render.resolution_y = round(1100*max(.4,min(1,h/w)))
            scene.render.filepath = str(OUT/'Reference~'/f'{name}_{label}_Blender_v01.png')
            bpy.ops.render.render(write_still=True)
    roof = parts['YardRoof_12x14']
    show(roof.name,[roof],32)
    for suffix in ['Closed','Damaged']:
        obj = parts['YardShutter_'+suffix]
        show(obj.name,[obj],-18)
        obj.location = blender((0,0,-7))
        show('YardWarehouse_'+suffix,walls+[roof,obj],32)
        obj.location = (0,0,0)
    show('YardDock',[parts['YardDock'],parts['YardDock_Ramp']],22)
    body,left,right = [parts['Container_'+s] for s in ('Body','Door_L','Door_R')]
    for variant,material in [('Red',paint),('Teal',teal)]:
        for obj in (body,left,right):
            obj.data.materials[0] = material
        for state,angle in [('Closed',0),('Open',130)]:
            for side,door in [(-1,left),(1,right)]:
                pivot = blender((side*1.055,0,-2.92))
                door.matrix_world = (Matrix.Translation(pivot) @ Matrix.Rotation(radians(side*angle),4,'Z')
                                     @ Matrix.Translation(-pivot))
            show(f'YardContainer_{variant}_{state}',[body,left,right],34)

if 'mesh' not in sys.argv:
    render()

