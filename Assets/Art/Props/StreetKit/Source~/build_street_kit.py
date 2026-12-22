"""Blender 5, run --background --factory-startup --python-exit-code 1 --python build_street_kit.py.
Rebuild the FBX and both atlases beside Source~. Unity material bindings live in
the kit's .mat and importer files. No Blender scene or external Python packages needed.
"""
import math
from pathlib import Path

import bmesh
import bpy
import numpy as np

OUT = Path(__file__).resolve().parents[1]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.scene.unit_settings.system = 'METRIC'
N = 512
RAMP_TILE = (32, 458, 96, 506)  # u0, v0, u1, v1 above the kerb trim
concrete, paint = [bpy.data.materials.new("M_StreetKit_" + s)
                   for s in ("Concrete", "Markings")]


def save_texture(kind, rgba):
    image = bpy.data.images.new("T_StreetKit_" + kind, N, N, alpha=True)
    image.alpha_mode = 'STRAIGHT'
    image.pixels.foreach_set((rgba.astype(np.float32) / 255).ravel())
    image.filepath_raw = str(OUT / (image.name + ".png"))
    image.file_format = 'PNG'
    image.save()


def concrete_atlas():
    # Top projection at 120 texels/metre. One dark joint and a narrow light
    # arris read as a recess without splitting the slab mesh every metre.
    v, u = np.indices((N, N))
    x, z = u - 16, v - 16
    atlas = np.full((N, N, 4), 255, np.uint8)
    rgb = atlas[:, :, :3]
    tones = np.array([[0, -5, 3, -2], [4, -1, -4, 1]])
    rgb[:] = [169, 169, 160] + tones[z // 120 % 2, x // 120 % 4, None]
    dx, dz = x % 120, z % 120
    rgb[(dx == 1) | (dz == 1)] = (193, 191, 178)
    rgb[(dx == 118) | (dz == 118)] = (143, 145, 140)
    rgb[(dx == 0) | (dx == 119) | (dz == 0) | (dz == 119)] = (115, 120, 118)
    # Long trim strips, padded vertically. Keep the colour breaks on the
    # actual chamfer so the bevel catches light at the gameplay angle.
    rgb[272:] = (114, 119, 116)
    rgb[312:360] = (149, 150, 142)
    rgb[360:408] = (213, 208, 191)
    rgb[408:480] = (193, 189, 175)
    rgb[446:449] = (136, 138, 129)
    rgb[(v >= 310) & (v < 480) & (dx == 1)] += 9
    rgb[(v >= 310) & (v < 480) & ((dx == 0) | (dx == 119))] = (121, 125, 119)
    # Recessed ramp with a 3 px joint along both flares and the crest.
    u0, v0, u1, v1 = RAMP_TILE
    rgb[v0-6:v1+6, u0-6:u1+6] = (99, 104, 100)
    rgb[v0-6:v1-3, u0+3:u1-3] = (149, 151, 143)
    save_texture("Concrete", atlas)


# Name -> (X length, Z depth, atlas origin, pixel dimensions). The entire
# 4 m dash module is a quad, with a metre of empty space at each end.
marks = {
    'Mark_CenterDash_4m': (4, .15, 56, 488, 400, 15),
    'Mark_EdgeLine_4m': (4, .15, 56, 458, 400, 15),
    # 100 px/m along X and 75 px/m along Z give exact 12 and 9 px strokes.
    'Mark_ParkingStall': (2.5, 5, 10, 16, 250, 375),
    'Mark_Crosswalk_4m': (3, 4, 272, 16, 228, 320),
    'Mark_Arrow': (2.5, 1, 272, 348, 228, 96),
}


def marking_atlas():
    rng = np.random.default_rng(617)
    atlas = np.zeros((N, N, 4), np.uint8)
    atlas[:, :, :3] = (225, 222, 205)
    for name, (length, depth, u, v, w, h) in marks.items():
        j, i = np.indices((h, w))
        x, z = (i + .5) * length / w, (j + .5) * depth / h
        tint = (228, 225, 210)
        if name == 'Mark_CenterDash_4m':
            mask = (x >= 1) & (x < 3)
            tint = (201, 169, 74)  # #C9A94A before wear
        elif name == 'Mark_ParkingStall':
            mask = (x < .12) | (x > length - .12) | (z > depth - .12)
        elif name == 'Mark_Crosswalk_4m':
            mask = z % .875 < .5
        elif name == 'Mark_Arrow':
            dist = abs(z - .5)
            mask = ((x < 1.45) & (dist < .115)) | ((x >= 1.45) & (dist <= (2.5 - x) / 2.1))
        else:
            mask = np.ones_like(x, dtype=bool)

        # Sparse angular flecks and short dry-brush skips in the paint.
        tone = rng.integers(-5, 5, (h // 12 + 1, w // 17 + 1))[j // 12, i // 17]
        for _ in range(w * h // 105):
            a, b = rng.integers(w), rng.integers(h)
            sy, sx = rng.integers(1, 4), rng.integers(1, 7)
            if rng.random() < .28:
                mask[b:b+sy, a:a+sx] = False
            else:
                tone[b:b+sy, a:a+sx] = -rng.integers(18, 54)
        tile = np.empty((h, w, 4), np.uint8)
        tile[:, :, :3] = tint + tone[:, :, None]
        tile[:, :, 3] = 255 * mask
        atlas[v-5:v+h+5, u-5:u+w+5] = np.pad(tile, ((5, 5), (5, 5), (0, 0)), mode='edge')
    save_texture("Markings", atlas)


class Piece:
    def __init__(self, name):
        self.name = name
        self.vertices, self.faces, self.uvs = {}, [], []

    def face(self, points, uv):
        # Work in (run, depth, height). Baking Blender's -Z/Y FBX axes and
        # Unity's X reflection gives local (run, height, depth) in Unity.
        verts, coords = [], []
        for (x, z, y), (u, v) in zip(points, uv, strict=True):
            co = tuple(round(k, 7) for k in (-x, -z, y))
            index = self.vertices.setdefault(co, len(self.vertices))
            if index not in verts:  # apex of the outer fan or flush ramp toe
                verts.append(index)
                coords.append((u / N, v / N))
        if len(verts) >= 3:
            self.faces.append(verts)
            self.uvs.extend(coords)

    def finish(self, material):
        mesh = bpy.data.meshes.new(self.name)
        mesh.from_pydata(list(self.vertices), [], self.faces)
        mesh.materials.append(material)
        mesh.update()
        assert not mesh.validate(verbose=True)
        layer = mesh.uv_layers.new(name="UVMap")
        for loop, uv in zip(layer.data, self.uvs, strict=True):
            loop.uv = uv
        bm = bmesh.new()
        bm.from_mesh(mesh)
        bmesh.ops.triangulate(bm, faces=list(bm.faces))
        assert all(f.calc_area() > 1e-8 for f in bm.faces)
        if material == concrete:
            assert all(e.is_manifold and e.is_contiguous for e in bm.edges), self.name
            assert bm.calc_volume(signed=True) > 0
        else:
            assert all(f.normal.z > .999 for f in bm.faces)
        bm.to_mesh(mesh)
        bm.free()
        mesh.update()
        for poly in mesh.polygons:
            poly.use_smooth = False
        obj = bpy.data.objects.new(self.name, mesh)
        bpy.context.scene.collection.objects.link(obj)
        assert len(mesh.polygons) <= (250 if "Corner" in self.name else 150)
        print(self.name, len(mesh.polygons), 'tris', tuple(round(k, 4) for k in obj.dimensions))


def sidewalk(name, length=2, corner=None, ramp=False, curb=False):
    piece = Piece(name)
    # Cross section from foot to face, 25 mm bevel, kerb cap and pavement.
    # The flares return to the full section at both ends of the ramp.
    stations = [0, .35, 1.65, 2] if ramp else [0, length]
    if corner:
        stations = [i / 6 for i in range(7)]

    def section(t):
        width = .2 if curb else 2
        angle = t * math.pi / 2
        s, c = math.sin(angle), math.cos(angle)
        if corner == 'inner':
            # A 0.5 m road fillet cut out of a square. The incoming tangent
            # starts at (0,.5), the outgoing tangent at (.5,0) faces -Z.
            width = 2 / max(s, c) - .5

        def point(d, height):
            if corner == 'outer':
                return ((2-d)*s, 2-(2-d)*c, height)
            if corner == 'inner':
                return ((.5+d)*s, (.5+d)*c, height)
            return (t, d, height)

        low = ramp and 0 < t < length
        row = [point(0, 0), point(0, 0 if low else .125),
               point(.025, .003 if low else .15), point(.2, .024 if low else .15)]
        if ramp:
            row.append(point(1.25, .15))
        if not curb:
            row.append(point(width, .15))
        row.append(point(width, 0))
        return row

    rows = [section(t) for t in stations]
    for a, b, t, r in zip(rows, rows[1:], stations, stations[1:]):
        for i in range(len(a)):
            j = (i + 1) % len(a)
            quad = [a[i], b[i], b[j], a[j]]
            if ramp and i == 3 and 0 < t < r < length:
                u0, v0, u1, v1 = RAMP_TILE
                uv = [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]
            elif 3 <= i < len(a)-2:
                uv = [(16 + 120*x, 16 + 120*z) for x, z, _ in quad]
            else:
                lo, hi = [(320, 344), (376, 392), (424, 449)][i] if i < 3 else (280, 298)
                scale = 3 if corner == 'outer' else 1
                u0, u1 = 16 + 120*t*scale, 16 + 120*r*scale
                uv = [(u0, lo), (u1, lo), (u1, hi), (u0, hi)]
            piece.face(quad, uv)

    for side, row in enumerate((rows[0], rows[-1])):
        # Fan from the toe keeps each edge of the collinear slab top intact.
        for i in range(1, len(row)-1):
            points = [row[0], row[i], row[i+1]]
            piece.face(points[::-1] if side else points, [(50, 280), (60, 280), (60, 296)])
    piece.finish(concrete)


concrete_atlas()
marking_atlas()
sidewalk("Sidewalk_4m", 4)
sidewalk("Sidewalk_2m")
sidewalk("Sidewalk_CornerOuter", corner='outer')
sidewalk("Sidewalk_CornerInner", corner='inner')
sidewalk("Sidewalk_Ramp_2m", ramp=True)
sidewalk("Curb_4m", 4, curb=True)
for name, (length, depth, u, v, w, h) in marks.items():
    mark = Piece(name)
    mark.face([(0, 0, .01), (length, 0, .01), (length, depth, .01), (0, depth, .01)],
              [(u, v), (u+w, v), (u+w, v+h), (u, v+h)])
    mark.finish(paint)

bpy.ops.export_scene.fbx(filepath=str(OUT / "StreetKit.fbx"), object_types={'MESH'},
    apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y',
    bake_space_transform=True, mesh_smooth_type='FACE', use_triangles=False,
    bake_anim=False, add_leaf_bones=False)
