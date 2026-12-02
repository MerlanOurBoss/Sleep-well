# Helpers for building low-poly models straight from Python — taken from "Without Tears".
# Blender → Unity axes: (X, Y, Z) → (X, Z, Y). In Blender: X — right, Y — from the headboard to the window, Z — up.
import bpy, bmesh, math, os
from mathutils import Vector, Matrix

PROJECT = os.environ.get("SW_PROJECT", r"F:/Work KZ/Sleep well")
TEX_DIR = os.path.join(PROJECT, "Assets", "_Project", "Textures")
MODEL_DIR = os.path.join(PROJECT, "Assets", "_Project", "Models")

# Material → (texture, how many meters the texture covers with "cube" unwrapping, preview color in Blender).
# The names match the Unity materials in Assets/_Project/Materials — on import they are matched by name.
# Texel density is 128 px/m: a 32 px texture covers 0.25 m, 64 px — 0.5 m. The carpet and the door are stretched whole.
# The exception is the ceiling (64 px/m): leak stains only read at 240 lines when they're large.
MATS = {
    "Retro_Wallpaper": ("wallpaper", 0.5, (0.62, 0.66, 0.55)),
    "Retro_Ceiling": ("plaster", 1.0, (0.88, 0.87, 0.82)),
    "Retro_Floor": ("floorboards", 0.5, (1, 1, 1)),
    "Retro_Rug": ("rug", 0.25, (1, 1, 1)),
    "Retro_Carpet": ("carpet", 1.0, (1, 1, 1)),
    "Retro_Wood": ("wood", 0.25, (0.6, 0.45, 0.3)),
    "Retro_Door": ("door", 1.0, (0.92, 0.9, 0.82)),
    "Retro_Linen": ("linen", 0.25, (1, 1, 1)),
    "Retro_Blanket": ("blanket", 0.25, (1, 1, 1)),
    "Retro_Curtain": ("linen", 0.25, (0.75, 0.55, 0.5)),
    "Retro_Clothes": ("linen", 0.25, (0.35, 0.3, 0.28)),
    "Retro_Skin": ("skin", 0.25, (0.86, 0.68, 0.58)),
    "Retro_Plastic": ("plastic", 0.25, (0.25, 0.25, 0.27)),
    "Retro_Paint": ("plastic", 0.25, (0.86, 0.84, 0.76)),
    "Retro_Metal": ("plastic", 0.25, (0.7, 0.7, 0.72)),
    "Retro_Window": (None, 1.0, (0.22, 0.3, 0.52)),
    "Retro_ClockGlow": (None, 1.0, (0.15, 0.7, 0.25)),
    "Retro_Dark": (None, 1.0, (0.02, 0.02, 0.02)),
    "Retro_Creature": (None, 1.0, (0, 0, 0)),
}


def V(x, y, z):
    return Vector((x, y, z))


def get_mat(name):
    m = bpy.data.materials.get(name)
    if m:
        return m
    m = bpy.data.materials.new(name)
    tex, _, color = MATS[name]
    m.diffuse_color = (*color, 1)
    try:
        m.use_nodes = True
    except Exception:
        pass
    nt = m.node_tree
    bsdf = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
    bsdf.inputs["Base Color"].default_value = (*color, 1)
    bsdf.inputs["Roughness"].default_value = 0.7
    if tex:
        path = os.path.join(TEX_DIR, tex + ".png")
        if not os.path.exists(path):  # the texture is only needed for the Blender preview
            return m
        img = bpy.data.images.get(tex + ".png") or bpy.data.images.load(path, check_existing=True)
        node = nt.nodes.new("ShaderNodeTexImage")
        node.image = img
        node.interpolation = 'Closest'
        mix = nt.nodes.new("ShaderNodeMix")
        mix.data_type = 'RGBA'
        mix.blend_type = 'MULTIPLY'
        mix.inputs["Factor"].default_value = 1.0
        nt.links.new(node.outputs["Color"], mix.inputs["A"])
        mix.inputs["B"].default_value = (*color, 1)
        nt.links.new(mix.outputs["Result"], bsdf.inputs["Base Color"])
    return m


def collection(name):
    c = bpy.data.collections.get(name)
    if c is None:
        c = bpy.data.collections.new(name)
        bpy.context.scene.collection.children.link(c)
    return c


def clear_collection(name):
    c = bpy.data.collections.get(name)
    if not c:
        return
    for ob in list(c.objects):
        me = ob.data if ob.type == 'MESH' else None
        bpy.data.objects.remove(ob)
        if me and me.users == 0:
            bpy.data.meshes.remove(me)


def rrect(cx, cy, hx, hy, r, seg=4, n_x=2, n_y=6):
    """A rounded rectangle, counterclockwise (top view). Points on the long sides so per-vertex light falls more evenly."""
    pts = []
    corners = [(hx - r, hy - r, 0), (-(hx - r), hy - r, 90), (-(hx - r), -(hy - r), 180), (hx - r, -(hy - r), 270)]
    for k, (ccx, ccy, a0) in enumerate(corners):
        for s in range(seg + 1):
            a = math.radians(a0 + 90 * s / seg)
            pts.append((cx + ccx + r * math.cos(a), cy + ccy + r * math.sin(a)))
        nx_, ny_, _ = corners[(k + 1) % 4]
        a = math.radians(a0 + 90)
        p0 = (ccx + r * math.cos(a), ccy + r * math.sin(a))
        p1 = (nx_ + r * math.cos(a), ny_ + r * math.sin(a))
        n = n_x if k % 2 == 0 else n_y
        for i in range(1, n + 1):
            t = i / (n + 1)
            pts.append((cx + p0[0] + (p1[0] - p0[0]) * t, cy + p0[1] + (p1[1] - p0[1]) * t))
    return pts


def rounded_path(points, radius, seg=4):
    """A polyline with rounded corners (for pipes and curtain rods)."""
    pts = [Vector(p) for p in points]
    out = [pts[0]]
    for i in range(1, len(pts) - 1):
        a, b, c = pts[i - 1], pts[i], pts[i + 1]
        d0, d1 = (b - a), (c - b)
        r = min(radius, d0.length * 0.45, d1.length * 0.45)
        d0n, d1n = d0.normalized(), d1.normalized()
        if abs(d0n.dot(d1n)) > 0.999:
            out.append(b)
            continue
        p0, p1 = b - d0n * r, b + d1n * r
        for s in range(seg + 1):
            t = s / seg
            out.append((p0 * (1 - t) + b * t) * (1 - t) + (b * (1 - t) + p1 * t) * t)  # quadratic Bézier
    out.append(pts[-1])
    return out


def densify(path, step):
    """Adds points on long straight lines — per-vertex light and the jitter look better."""
    out = [Vector(path[0])]
    for p in path[1:]:
        p = Vector(p)
        a = out[-1]
        n = max(1, int((p - a).length / step))
        for i in range(1, n + 1):
            out.append(a.lerp(p, i / n))
    return out


class Builder:
    """The mesh of one object: faces with materials, explicit UVs where needed, cube unwrapping for the rest."""

    def __init__(self, name, coll):
        self.name, self.coll = name, coll
        self.bm = bmesh.new()
        self.uv = self.bm.loops.layers.uv.new("UVMap")
        self.explicit = self.bm.faces.layers.int.new("explicit")
        self.mats = []

    def mi(self, mat):
        if mat not in self.mats:
            self.mats.append(mat)
        return self.mats.index(mat)

    def v(self, co):
        return self.bm.verts.new(co)

    def face(self, verts, mat, uvs=None):
        f = self.bm.faces.new(verts)
        f.material_index = self.mi(mat)
        if uvs:
            for l, uv in zip(f.loops, uvs):
                l[self.uv].uv = uv
            f[self.explicit] = 1
        return f

    def grid(self, origin, du, dv, us, vs, mat, skip=None, uvf=None):
        """A flat grid origin + du·u + dv·v. Normal = du × dv. mat can be a function (u, v) → name."""
        origin, du, dv = Vector(origin), Vector(du), Vector(dv)
        rows = [[self.v(origin + du * u + dv * w) for u in us] for w in vs]
        for j in range(len(vs) - 1):
            for i in range(len(us) - 1):
                cu, cv = (us[i] + us[i + 1]) / 2, (vs[j] + vs[j + 1]) / 2
                if skip and skip(cu, cv):
                    continue
                m = mat(cu, cv) if callable(mat) else mat
                uvs = None
                if uvf:
                    uvs = [uvf(us[i], vs[j]), uvf(us[i + 1], vs[j]), uvf(us[i + 1], vs[j + 1]), uvf(us[i], vs[j + 1])]
                self.face([rows[j][i], rows[j][i + 1], rows[j + 1][i + 1], rows[j + 1][i]], m, uvs)
        return rows

    def loft(self, rings, mat, closed=True, uvf=None):
        """Connects rings in order. Normal = ring tangent × direction to the next ring."""
        vrings = [[self.v(p) for p in ring] for ring in rings]
        n = len(rings[0])
        for j in range(len(vrings) - 1):
            a, b = vrings[j], vrings[j + 1]
            for i in range(n if closed else n - 1):
                k = (i + 1) % n
                self.face([a[i], a[k], b[k], b[i]], mat)
        return vrings

    def fan(self, ring_verts, center, mat, flip=False):
        c = self.v(center)
        n = len(ring_verts)
        for i in range(n):
            a, b = ring_verts[i], ring_verts[(i + 1) % n]
            self.face([c, b, a] if flip else [c, a, b], mat)
        return c

    def box(self, lo, hi, mat, rot_z=0.0, pivot=None):
        lo, hi = Vector(lo), Vector(hi)
        p = [V(x, y, z) for z in (lo.z, hi.z) for y in (lo.y, hi.y) for x in (lo.x, hi.x)]
        if rot_z:
            pv = Vector(pivot) if pivot else (lo + hi) / 2
            R = Matrix.Rotation(rot_z, 3, 'Z')
            p = [pv + R @ (q - pv) for q in p]
        v = [self.v(q) for q in p]
        # 0..3 bottom (y0x0, y0x1, y1x0, y1x1), 4..7 top
        for quad in ((0, 2, 3, 1), (4, 5, 7, 6), (0, 1, 5, 4), (2, 6, 7, 3), (0, 4, 6, 2), (1, 3, 7, 5)):
            self.face([v[i] for i in quad], mat)

    def tube(self, path, radius, mat, sides=8, caps=(True, True), radii=None):
        path = [Vector(p) for p in path]
        rings, prev = [], None
        n = len(path)
        for i, p in enumerate(path):
            if i == 0:
                t = (path[1] - path[0]).normalized()
            elif i == n - 1:
                t = (path[-1] - path[-2]).normalized()
            else:
                t = ((path[i + 1] - path[i]).normalized() + (path[i] - path[i - 1]).normalized()).normalized()
            if prev is None:
                a = V(0, 0, 1) if abs(t.z) < 0.9 else V(1, 0, 0)
                nrm = t.cross(a).normalized()
            else:
                nrm = (prev - t * prev.dot(t)).normalized()
            prev = nrm
            bnm = t.cross(nrm)
            r = radii[i] if radii else radius
            rings.append([p + (nrm * math.cos(2 * math.pi * k / sides) + bnm * math.sin(2 * math.pi * k / sides)) * r
                          for k in range(sides)])
        vr = self.loft(rings, mat)
        if caps[0]:
            self.fan(vr[0], path[0], mat, flip=True)
        if caps[1]:
            self.fan(vr[-1], path[-1], mat)
        return vr

    def lathe(self, center, profile, mat, sides=10, scale=(1, 1)):
        """A body of revolution around the vertical. profile — [(r, z)] bottom to top; r = 0 at the ends — a cap."""
        cx, cy = center
        rings, caps = [], []
        for r, z in profile:
            if r <= 1e-6:
                caps.append(V(cx, cy, z))
                rings.append(None)
            else:
                rings.append([V(cx + r * scale[0] * math.cos(2 * math.pi * k / sides),
                                cy + r * scale[1] * math.sin(2 * math.pi * k / sides), z) for k in range(sides)])
        body = [r for r in rings if r is not None]
        vr = self.loft(body, mat)
        if rings[0] is None:
            self.fan(vr[0], caps[0], mat, flip=True)
        if rings[-1] is None:
            self.fan(vr[-1], caps[-1], mat)
        return vr

    def finish(self, smooth=False, uv_override=None):
        bm = self.bm
        bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS')
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
        bm.normal_update()
        for f in bm.faces:
            if f[self.explicit]:
                continue
            size = MATS[self.mats[f.material_index]][1] or 1.0
            if uv_override:
                for l in f.loops:
                    l[self.uv].uv = uv_override(l.vert.co)
                continue
            n = f.normal
            ax = max(range(3), key=lambda k: abs(n[k]))
            for l in f.loops:
                co = l.vert.co
                u, w = ((co.y, co.z), (co.x, co.z), (co.x, co.y))[ax]
                l[self.uv].uv = (u / size, w / size)
        me = bpy.data.meshes.new(self.name)
        bm.to_mesh(me)
        bm.free()
        for m in self.mats:
            me.materials.append(get_mat(m))
        for p in me.polygons:
            p.use_smooth = smooth
        ob = bpy.data.objects.new(self.name, me)
        self.coll.objects.link(ob)
        return ob


def skin_object(name, coll, verts, edges, radii, mat, roots=(0,), subsurf=1):
    """Limbs and bodies from a "skeleton" of points: a Skin modifier + subdivision, then everything is applied."""
    me = bpy.data.meshes.new(name + "_skel")
    me.from_pydata([tuple(v) for v in verts], edges, [])
    ob = bpy.data.objects.new(name, me)
    coll.objects.link(ob)
    ob.modifiers.new("Skin", 'SKIN')
    if len(me.skin_vertices) == 0:
        me.skin_vertices.new()
    sv = me.skin_vertices[0].data
    for i, r in enumerate(radii):
        sv[i].radius = r if isinstance(r, tuple) else (r, r)
        sv[i].use_root = i in roots
    if subsurf:
        sub = ob.modifiers.new("Sub", 'SUBSURF')
        sub.levels = sub.render_levels = subsurf
    dg = bpy.context.evaluated_depsgraph_get()
    new = bpy.data.meshes.new_from_object(ob.evaluated_get(dg))
    ob.modifiers.clear()
    ob.data = new
    bpy.data.meshes.remove(me)
    new.name = name
    new.materials.clear()
    new.materials.append(get_mat(mat))
    for p in new.polygons:
        p.use_smooth = True
        p.material_index = 0
    box_uv(ob, MATS[mat][1])
    return ob


def box_uv(ob, size):
    me = ob.data
    bm = bmesh.new()
    bm.from_mesh(me)
    uv = bm.loops.layers.uv.verify()
    for f in bm.faces:
        n = f.normal
        ax = max(range(3), key=lambda k: abs(n[k]))
        for l in f.loops:
            co = l.vert.co
            u, w = ((co.y, co.z), (co.x, co.z), (co.x, co.y))[ax]
            l[uv].uv = (u / size, w / size)
    bm.to_mesh(me)
    bm.free()


def ellipsoid(name, coll, center, radii, mat, segments=10, rings=7, rot=None, lumps=0.0, seed=0):
    import random
    rnd = random.Random(seed)
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=segments, v_segments=rings, radius=1.0)
    for v in bm.verts:
        k = 1 + (rnd.uniform(-lumps, lumps) if lumps else 0)
        v.co = V(v.co.x * radii[0] * k, v.co.y * radii[1] * k, v.co.z * radii[2] * k)
        if rot:
            v.co = rot @ v.co
        v.co += Vector(center)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    me.materials.append(get_mat(mat))
    for p in me.polygons:
        p.use_smooth = True
    ob = bpy.data.objects.new(name, me)
    coll.objects.link(ob)
    box_uv(ob, MATS[mat][1])
    return ob
