# Bedroom models for "Sleep Tight" — following the gamedev:create-game-assets pipeline (see Art/art-direction-brief.md).
# The build approach comes from "Without Tears" (lib.py), plus:
#   • a uniform texel density of 128 px/m (sizes are in lib.py, MATS);
#   • furniture is bevelled boxes with a grid ≤ 0.25 m (per-vertex light falls evenly, edges catch highlights);
#   • no faces hidden inside others (trims aren't sunk into the base);
#   • the door and wardrobe doors are separate objects pivoted on their hinges;
#   • more detail near the camera: a blanket with a fold and thickness, a pillow in a pillowcase, a clock with glowing hands.
# Geometry checks — check_models.py, baking and export — bake_export.py.
# Run in Blender (opens an empty scene):
#   exec(open(r"<project>/Art/blender/bedroom.py", encoding="utf-8").read())
import os, math, random

exec(open(os.path.join(os.environ.get("SW_PROJECT", r"F:/Work KZ/Sleep well"), "Art", "blender", "lib.py"),
          encoding="utf-8").read())

H = 2.6
X0, X1, Y0, Y1 = -2.0, 2.0, -2.0, 2.5
WALL = 0.12
WIN_X0, WIN_X1, WIN_Z0, WIN_Z1 = -0.4, 0.8, 0.95, 2.05
DOOR_Y0, DOOR_Y1, DOOR_TOP = 0.95, 1.85, 2.05
BED_X, BED_Y0, BED_Y1, MATTRESS = 0.47, -1.9, 0.2, 0.57
CELL = 0.25
TMP = None


def steps(a, b, step, cuts=()):
    # not beyond b: in bedroom.py rounding pushed the grid past the edge of the opening
    vals = set(round(a + i * step, 4) for i in range(int((b - a) / step + 1e-6) + 1))
    vals.update(round(c, 4) for c in cuts if a <= c <= b)
    vals.add(round(b, 4))
    return sorted(vals)


def smoothstep(e0, e1, x):
    t = min(1.0, max(0.0, (x - e0) / (e1 - e0)))
    return t * t * (3 - 2 * t)


def box_uv_bm(bm, size):
    uv = bm.loops.layers.uv.get("UVMap") or bm.loops.layers.uv.new("UVMap")
    for f in bm.faces:
        n = f.normal
        ax = max(range(3), key=lambda k: abs(n[k]))
        for l in f.loops:
            co = l.vert.co
            u, w = ((co.y, co.z), (co.x, co.z), (co.x, co.y))[ax]
            l[uv].uv = (u / size, w / size)


def cbox(lo, hi, mat, r=0.012, rot_z=0.0, pivot=None, cell=CELL):
    """A box with bevel r and faces cut by a grid ≤ cell. Returns a temporary bmesh with UVs."""
    lo, hi = Vector(lo), Vector(hi)
    size = hi - lo
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co = Vector((v.co.x * size.x, v.co.y * size.y, v.co.z * size.z)) + (lo + hi) / 2
    r = min(r, 0.45 * min(size))
    if r > 0.001:
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=r, segments=1, affect='EDGES', profile=0.5)
    for axis in range(3):
        edges = [e for e in bm.edges
                 if abs((e.verts[1].co - e.verts[0].co).normalized()[axis]) > 0.99 and e.calc_length() > cell]
        if edges:
            cuts = max(int(math.ceil(max(e.calc_length() for e in edges) / cell)) - 1, 1)
            bmesh.ops.subdivide_edges(bm, edges=edges, cuts=cuts, use_grid_fill=True)
    if rot_z:
        pv = Vector(pivot) if pivot is not None else (lo + hi) / 2
        R = Matrix.Rotation(rot_z, 3, 'Z')
        for v in bm.verts:
            v.co = pv + R @ (v.co - pv)
    bm.normal_update()
    box_uv_bm(bm, MATS[mat][1])
    return bm


class Asm:
    """One object from parts: bevelled boxes, Builder grids, skeleton bodies. The pivot is the origin."""

    def __init__(self, name, coll):
        self.name, self.coll, self.parts, self.mats = name, coll, [], []

    def gi(self, mat):
        if mat not in self.mats:
            self.mats.append(mat)
        return self.mats.index(mat)

    def mesh(self, me):
        # ellipsoids and skeleton bodies name their UV layer differently — joining would produce two layers
        while len(me.uv_layers) > 1:
            me.uv_layers.remove(me.uv_layers[1])
        if me.uv_layers:
            me.uv_layers[0].name = "UVMap"
        idx = [self.gi(m.name) for m in me.materials]
        for p in me.polygons:
            p.material_index = idx[p.material_index]
        self.parts.append(me)

    def box(self, lo, hi, mat, **kw):
        bm = cbox(lo, hi, mat, **kw)
        me = bpy.data.meshes.new("part")
        bm.to_mesh(me)
        bm.free()
        me.materials.append(get_mat(mat))
        self.mesh(me)

    def build(self, fn, **finish):
        b = Builder("part", TMP)
        fn(b)
        ob = b.finish(**finish)
        me = ob.data
        bpy.data.objects.remove(ob)
        self.mesh(me)

    def obj(self, ob):
        me = ob.data
        me.transform(ob.matrix_world)
        bpy.data.objects.remove(ob)
        self.mesh(me)

    def finish(self, origin=(0, 0, 0), smooth=False):
        bm = bmesh.new()
        for me in self.parts:
            bm.from_mesh(me)
            bpy.data.meshes.remove(me)
        o = Vector(origin)
        for v in bm.verts:
            v.co -= o
        me = bpy.data.meshes.new(self.name)
        bm.to_mesh(me)
        bm.free()
        for m in self.mats:
            me.materials.append(get_mat(m))
        if smooth:
            for p in me.polygons:
                p.use_smooth = True
        ob = bpy.data.objects.new(self.name, me)
        ob.location = o
        self.coll.objects.link(ob)
        return ob


def surface(b, f, us, vs, mat, uvf=None):
    """A curved grid: point = f(u, v). Normal — ∂u × ∂v."""
    rows = [[b.v(f(u, w)) for u in us] for w in vs]
    for j in range(len(vs) - 1):
        for i in range(len(us) - 1):
            uvs = None
            if uvf:
                uvs = [uvf(us[i], vs[j]), uvf(us[i + 1], vs[j]), uvf(us[i + 1], vs[j + 1]), uvf(us[i], vs[j + 1])]
            b.face([rows[j][i], rows[j][i + 1], rows[j + 1][i + 1], rows[j + 1][i]], mat, uvs)


def lathe_ring(cx, cy, r, z, sides):
    return [V(cx + r * math.cos(2 * math.pi * k / sides), cy + r * math.sin(2 * math.pi * k / sides), z) for k in range(sides)]


# ======================================================================== bed (the reference asset)
def blanket_top(u, v):
    """A duvet over a lying person; at the sides and the foot it hangs almost vertically."""
    side = abs(u)
    x = u if side <= BED_X else math.copysign(BED_X + 0.025 + 0.04 * (side - BED_X), u)
    y = v if v <= BED_Y1 else BED_Y1 + 0.025 + 0.04 * (v - BED_Y1)
    xb, yb = max(-BED_X, min(BED_X, u)), min(v, BED_Y1)
    torso = smoothstep(-1.3, -1.1, yb) * (1 - smoothstep(-0.5, -0.3, yb)) * max(0.0, 1 - (xb / 0.33) ** 2) ** 0.55 * 0.13
    legs_on = smoothstep(-0.6, -0.4, yb) * (1 - smoothstep(-0.02, 0.06, yb))
    legs = legs_on * 0.1 * sum(max(0.0, 1 - ((xb - s) / 0.12) ** 2) for s in (-0.11, 0.11))
    feet = math.exp(-((yb - 0.05) / 0.09) ** 2) * 0.11 * sum(math.exp(-((xb - s) / 0.075) ** 2) for s in (-0.1, 0.1))
    body = max(torso, legs, feet)
    # folds: run from the bumps to the edges, not random noise
    pull = 0.018 * math.sin(xb * 18 + 2.0 * math.sin(yb * 3)) * smoothstep(0.15, 0.45, abs(xb)) \
        + 0.012 * math.sin(yb * 11 + xb * 4) * (1 - body / 0.16)
    z = MATTRESS + 0.03 + body + pull
    drop = max(side - BED_X, 0.0) + max(v - BED_Y1, 0.0)
    z -= min(drop, 0.34)
    # the edge ripples slightly where it hangs
    if drop > 0:
        z += 0.015 * math.sin((x + y) * 25) * smoothstep(0.0, 0.3, drop)
    return V(x, y, z)


def build_bed():
    c = collection("Bed")
    a = Asm("BedFrame", c)
    for sx in (-1, 1):
        px = sx * (BED_X + 0.01)
        for py, top in ((BED_Y0 - 0.03, 1.02), (BED_Y1 + 0.025, 0.7)):
            a.box(V(px - 0.03, py - 0.03, 0), V(px + 0.03, py + 0.03, top), "Retro_Wood", r=0.008)
            a.build(lambda b, px=px, py=py, top=top: b.lathe((px, py), [(0.0, top), (0.032, top), (0.038, top + 0.03),
                                                                        (0.022, top + 0.06), (0.0, top + 0.075)],
                                                             "Retro_Wood", sides=8))
        a.box(V(px - 0.022, BED_Y0, 0.24), V(px + 0.022, BED_Y1, 0.43), "Retro_Wood")       # side rails
    # headboard and footboard — panels with an arch on top
    for y0, y1, base, top in ((BED_Y0 - 0.045, BED_Y0 - 0.015, 0.43, 0.97), (BED_Y1 + 0.01, BED_Y1 + 0.04, 0.43, 0.64)):
        def panel(b, y0=y0, y1=y1, base=base, top=top):
            us = steps(-BED_X + 0.02, BED_X - 0.02, 0.12)
            arch = lambda u: top - 0.06 * (u / BED_X) ** 2
            for yy, flip in ((y0, False), (y1, True)):
                surface(b, (lambda u, w, yy=yy: V(u, yy, base + (arch(u) - base) * w)) if not flip else
                        (lambda u, w, yy=yy: V(-u, yy, base + (arch(-u) - base) * w)), us, steps(0, 1, 0.25), "Retro_Wood")
            surface(b, lambda u, w: V(u, y0 + (y1 - y0) * w, arch(u)), us, [0, 1], "Retro_Wood")
        a.build(panel)
    a.finish()

    a = Asm("Mattress", c)
    a.box(V(-BED_X, BED_Y0, 0.43), V(BED_X, BED_Y1, MATTRESS), "Retro_Linen", r=0.04)
    a.finish()

    # pillow in a pillowcase: flat corners, a plump middle
    a = Asm("Pillow", c)
    cx, cy, hx, hy, zc, th = 0.0, -1.66, 0.33, 0.19, 0.62, 0.075
    def pillow(b):
        def p(u, v, s):
            puff = (1 - abs(u) ** 4) * (1 - abs(v) ** 4)
            dent = 0.35 * math.exp(-((u - 0.05) ** 2 + (v + 0.1) ** 2) / 0.18)   # the dent from the head
            return V(cx + u * hx * (1 + 0.04 * puff), cy + v * hy, zc + s * th * puff * (1 - (dent if s > 0 else 0)))
        us = steps(-1, 1, 0.2)
        surface(b, lambda u, v: p(u, v, 1), us, us, "Retro_Linen")
        surface(b, lambda u, v: p(-u, v, -1), us, us, "Retro_Linen")
    a.build(pillow)
    a.finish()

    # blanket: the top, thickness along the hanging edge, the duvet cover folded at the chest
    a = Asm("Blanket", c)
    def blanket(b):
        us = steps(-0.8, 0.8, 0.05, (-BED_X, BED_X))
        vs = steps(-1.22, 0.56, 0.06, (BED_Y1,))
        surface(b, blanket_top, us, vs, "Retro_Blanket")
        # hem: the underside of the hanging edge, so the blanket isn't paper-thin
        edge = [blanket_top(u, vs[-1]) for u in us]
        surface(b, lambda u, w: blanket_top(u, vs[-1]) + V(0, -0.03 * w, -0.012 * w), list(reversed(us)), [0, 1], "Retro_Blanket")
        for sgn in (-1, 1):
            uu = sgn * us[-1]
            surface(b, lambda v, w, uu=uu: blanket_top(uu, v) + V(-sgn * 0.03 * w, 0, -0.012 * w),
                    vs if sgn > 0 else list(reversed(vs)), [0, 1], "Retro_Blanket")
        # fold: a light strip of the duvet cover turned down over the chest
        def fold(u, w):
            y = -1.22 - 0.12 * w
            base = blanket_top(u, -1.22)
            return V(base.x, y, base.z + 0.025 + 0.03 * math.sin(w * math.pi))
        surface(b, fold, steps(-0.8, 0.8, 0.04, (-BED_X, BED_X)), steps(0, 1, 0.25), "Retro_Linen")
        surface(b, lambda u, w: fold(-u, w) + V(0, 0, -0.025), steps(-0.8, 0.8, 0.04, (-BED_X, BED_X)), steps(0, 1, 0.25), "Retro_Linen")
    a.build(blanket)
    a.finish()


# ======================================================================== room
def build_room():
    c = collection("Room")
    zs = steps(0, H, CELL, (WIN_Z0, WIN_Z1, DOOR_TOP))

    a = Asm("Floor", c)
    a.build(lambda b: b.grid(V(0, 0, 0), V(1, 0, 0), V(0, 1, 0), steps(X0, X1, CELL), steps(Y0, Y1, CELL), "Retro_Floor"))
    a.finish()
    a = Asm("Ceiling", c)
    a.build(lambda b: b.grid(V(0, 0, H), V(1, 0, 0), V(0, -1, 0), steps(X0, X1, CELL), steps(-Y1, -Y0, CELL), "Retro_Ceiling"))
    a.finish()

    def walls(b):
        b.grid(V(0, Y0, 0), V(-1, 0, 0), V(0, 0, 1), steps(-X1, -X0, CELL), zs, "Retro_Wallpaper")
        b.grid(V(0, Y1, 0), V(1, 0, 0), V(0, 0, 1), steps(X0, X1, CELL, (WIN_X0, WIN_X1)), zs, "Retro_Wallpaper",
               skip=lambda u, z: WIN_X0 < u < WIN_X1 and WIN_Z0 < z < WIN_Z1)
        b.grid(V(X0, 0, 0), V(0, 1, 0), V(0, 0, 1), steps(Y0, Y1, CELL, (DOOR_Y0, DOOR_Y1)), zs, "Retro_Wallpaper",
               skip=lambda u, z: DOOR_Y0 < u < DOOR_Y1 and z < DOOR_TOP)
        b.grid(V(X1, 0, 0), V(0, -1, 0), V(0, 0, 1), steps(-Y1, -Y0, CELL), zs, "Retro_Wallpaper")
        wz = steps(WIN_Z0, WIN_Z1, CELL)
        b.grid(V(0, Y1 + 0.005, WIN_Z0), V(1, 0, 0), V(0, 1, 0), steps(WIN_X0, WIN_X1, CELL), [0, WALL - 0.005], "Retro_Paint")
        b.grid(V(0, Y1 + WALL, WIN_Z1), V(1, 0, 0), V(0, -1, 0), steps(WIN_X0, WIN_X1, CELL), [0, WALL], "Retro_Paint")
        b.grid(V(WIN_X0, Y1, 0), V(0, 1, 0), V(0, 0, 1), [0, WALL], wz, "Retro_Paint")
        b.grid(V(WIN_X1, Y1 + WALL, 0), V(0, -1, 0), V(0, 0, 1), [0, WALL], wz, "Retro_Paint")
        dz, dy = steps(0, DOOR_TOP, CELL), steps(DOOR_Y0, DOOR_Y1, CELL)
        b.grid(V(X0, DOOR_Y0, 0), V(-1, 0, 0), V(0, 0, 1), [0, WALL], dz, "Retro_Paint")
        b.grid(V(X0 - WALL, DOOR_Y1, 0), V(1, 0, 0), V(0, 0, 1), [0, WALL], dz, "Retro_Paint")
        b.grid(V(X0, 0, DOOR_TOP), V(-1, 0, 0), V(0, 1, 0), [0, WALL], dy, "Retro_Paint")
        b.grid(V(X0 - WALL, 0, 0), V(1, 0, 0), V(0, 1, 0), [0, WALL], dy, "Retro_Wood")
    a = Asm("Walls", c)
    a.build(walls)
    a.finish()

    # skirting boards and the ceiling cornice — bevelled
    a = Asm("Trim", c)
    k, d = 0.08, 0.022
    for lo, hi in ((V(X0, Y0, 0), V(X1, Y0 + d, k)), (V(X0, Y1 - d, 0), V(X1, Y1, k)),
                   (V(X0, Y0 + d, 0), V(X0 + d, DOOR_Y0 - 0.07, k)), (V(X0, DOOR_Y1 + 0.07, 0), V(X0 + d, Y1 - d, k)),
                   (V(X1 - d, Y0 + d, 0), V(X1, Y1 - d, k))):
        a.box(lo, hi, "Retro_Wood", r=0.006)
    cd, ch = 0.05, 0.05
    for lo, hi in ((V(X0, Y0, H - ch), V(X1, Y0 + cd, H)), (V(X0, Y1 - cd, H - ch), V(X1, Y1, H)),
                   (V(X0, Y0 + cd, H - ch), V(X0 + cd, Y1 - cd, H)), (V(X1 - cd, Y0 + cd, H - ch), V(X1, Y1 - cd, H))):
        a.box(lo, hi, "Retro_Ceiling", r=0.015)
    a.finish()

    # window: double frames, as in panel blocks; the glass is separate (no shading)
    a = Asm("WindowGlass", c)
    for gy in (Y1 + 0.03, Y1 + 0.1):
        a.build(lambda b, gy=gy: b.grid(V(0, gy, 0), V(1, 0, 0), V(0, 0, 1), steps(WIN_X0, WIN_X1, CELL), steps(WIN_Z0, WIN_Z1, CELL), "Retro_Window"))
    a.finish()

    a = Asm("WindowFrame", c)
    t = 0.05
    mx = (WIN_X0 + WIN_X1) / 2
    for f0, f1 in ((Y1 + 0.005, Y1 + 0.03), (Y1 + 0.075, Y1 + 0.1)):
        for lo, hi in ((V(WIN_X0, f0, WIN_Z0), V(WIN_X0 + t, f1, WIN_Z1)), (V(WIN_X1 - t, f0, WIN_Z0), V(WIN_X1, f1, WIN_Z1)),
                       (V(WIN_X0 + t, f0, WIN_Z0), V(WIN_X1 - t, f1, WIN_Z0 + t)), (V(WIN_X0 + t, f0, WIN_Z1 - t), V(WIN_X1 - t, f1, WIN_Z1)),
                       (V(mx - 0.025, f0, WIN_Z0 + t), V(mx + 0.025, f1, WIN_Z1 - t)),
                       (V(WIN_X0 + t, f0, 1.68), V(mx - 0.025, f1, 1.73)), (V(mx + 0.025, f0, 1.68), V(WIN_X1 - t, f1, 1.73))):
            a.box(lo, hi, "Retro_Paint", r=0.006)
    for hx in (mx - 0.06, mx + 0.06):                                        # window latches
        a.box(V(hx - 0.008, Y1 - 0.012, 1.25), V(hx + 0.008, Y1 + 0.005, 1.4), "Retro_Metal", r=0.003)
    a.box(V(WIN_X0 - 0.1, Y1 - 0.22, WIN_Z0 - 0.045), V(WIN_X1 + 0.1, Y1 + 0.005, WIN_Z0), "Retro_Paint", r=0.012)  # windowsill
    a.finish()

    # cast-iron radiator: sections with rounded ribs
    a = Asm("Radiator", c)
    for i in range(10):
        x = -0.24 + i * 0.095
        a.box(V(x - 0.036, Y1 - 0.135, 0.16), V(x + 0.036, Y1 - 0.045, 0.74), "Retro_Paint", r=0.022)
    def pipes(b):
        for z in (0.22, 0.68):
            b.tube([V(-0.3, Y1 - 0.09, z), V(0.66, Y1 - 0.09, z)], 0.022, "Retro_Paint", sides=8)
        b.tube([V(0.68, Y1 - 0.09, 0.68), V(0.8, Y1 - 0.09, 0.68), V(0.8, Y1 - 0.09, 0.0)], 0.016, "Retro_Paint", sides=8)
        b.tube([V(-0.32, Y1 - 0.09, 0.22), V(-0.42, Y1 - 0.09, 0.22), V(-0.42, Y1 - 0.09, 0.0)], 0.016, "Retro_Paint", sides=8)
    a.build(pipes)
    a.finish()

    # curtains: gathered on rings at the top, the folds widen toward the bottom; both hang the same way.
    # The rod sits on brackets in front of the windowsill (it sticks out 0.22 m) so the fabric doesn't cross it.
    a = Asm("Curtains", c)
    rod_y = Y1 - 0.3
    def curtains(b):
        b.tube([V(-1.1, rod_y, 2.32), V(1.5, rod_y, 2.32)], 0.014, "Retro_Wood", sides=8)
        for bx in (-1.08, 1.48):                                            # wall brackets
            b.tube([V(bx, Y1, 2.32), V(bx, rod_y, 2.32)], 0.008, "Retro_Metal", sides=4)
        for xa, xb, seed in ((-1.05, -0.3, 0.0), (0.7, 1.45, 1.7)):
            def curtain(u, z, xa=xa, xb=xb, seed=seed):
                x = xa + (xb - xa) * u
                depth = 0.03 + 0.03 * (1 - smoothstep(0.9, 2.3, z))      # no more than 0.06 — 2 cm short of the windowsill
                y = rod_y + depth * math.sin(u * 18 + seed)
                return V(x, y, z)
            surface(b, curtain, steps(0, 1, 1 / 18), steps(0.82, 2.3, 0.15), "Retro_Curtain")
            surface(b, lambda u, z, f=curtain: f(1 - u, z) + V(0, 0.004, 0), steps(0, 1, 1 / 18), steps(0.82, 2.3, 0.15), "Retro_Curtain")
        for i in range(16):                                                # rings on the rod
            x = -1.0 + i * 0.16
            if -0.3 < x < 0.7:
                continue
            b.lathe((x, rod_y), [(0.0, 2.3), (0.02, 2.3), (0.02, 2.34), (0.0, 2.34)], "Retro_Metal", sides=6)
    a.build(curtains)
    a.finish()

    # door: the leaf is separate, pivoted on the hinges (can be opened in Unity)
    w = DOOR_Y1 - DOOR_Y0 - 0.02
    hinge = V(X0 - 0.04, DOOR_Y0 + 0.01, 0)
    a = Asm("Door", c)
    dx0, dx1 = X0 - 0.06, X0 - 0.02
    door_uv = lambda co: ((co.y - DOOR_Y0) / w, co.z / DOOR_TOP)
    def slab(b):
        b.box(V(dx0, DOOR_Y0 + 0.01, 0.015), V(dx1, DOOR_Y1 - 0.01, DOOR_TOP - 0.01), "Retro_Door")
    a.build(slab, uv_override=door_uv)
    for z0, z1 in ((0.2, 0.95), (1.15, 1.9)):                              # panel trims — on the outside of the leaf
        y0, y1, k = DOOR_Y0 + 0.09, DOOR_Y1 - 0.09, 0.025
        for lo, hi in ((V(dx1, y0, z0), V(dx1 + 0.01, y1, z0 + k)), (V(dx1, y0, z1 - k), V(dx1 + 0.01, y1, z1)),
                       (V(dx1, y0, z0 + k), V(dx1 + 0.01, y0 + k, z1 - k)), (V(dx1, y1 - k, z0 + k), V(dx1 + 0.01, y1, z1 - k))):
            a.build(lambda b, lo=lo, hi=hi: b.box(lo, hi, "Retro_Door"), uv_override=door_uv)
    hy = DOOR_Y1 - 0.12
    a.box(V(dx1, hy - 0.025, 0.9), V(dx1 + 0.012, hy + 0.025, 1.12), "Retro_Metal", r=0.004)   # escutcheon plate
    a.box(V(dx1 + 0.012, hy - 0.012, 0.995), V(dx1 + 0.055, hy + 0.012, 1.015), "Retro_Metal", r=0.004)
    a.box(V(dx1 + 0.045, hy - 0.14, 0.995), V(dx1 + 0.06, hy + 0.012, 1.015), "Retro_Metal", r=0.005)  # lever handle
    a.box(V(dx1 + 0.012, hy - 0.006, 0.93), V(dx1 + 0.014, hy + 0.006, 0.96), "Retro_Dark", r=0.0)    # keyhole
    a.finish(origin=hinge)

    a = Asm("DoorCasing", c)
    e0, e1 = X0, X0 + 0.018
    for lo, hi in ((V(e0, DOOR_Y0 - 0.07, 0), V(e1, DOOR_Y0, DOOR_TOP)), (V(e0, DOOR_Y1, 0), V(e1, DOOR_Y1 + 0.07, DOOR_TOP)),
                   (V(e0, DOOR_Y0 - 0.07, DOOR_TOP), V(e1, DOOR_Y1 + 0.07, DOOR_TOP + 0.07))):
        a.box(lo, hi, "Retro_Paint", r=0.006)
    a.box(V(X0, DOOR_Y1 + 0.16, 1.02), V(X0 + 0.02, DOOR_Y1 + 0.24, 1.1), "Retro_Paint", r=0.006)  # light switch
    a.finish()

    a = Asm("Corridor", c)
    def corridor(b):
        b.grid(V(0, 0, 0), V(1, 0, 0), V(0, 1, 0), steps(-3.4, X0 - WALL, 0.3), steps(0.3, 2.5, 0.3), "Retro_Floor")
        b.grid(V(-3.4, 0, 0), V(0, 1, 0), V(0, 0, 1), steps(0.3, 2.5, 0.3), steps(0, H, 0.3), "Retro_Wallpaper")
    a.build(corridor)
    a.finish()

    # lampshade with a fringe
    a = Asm("Lamp", c)
    lx, ly = 0.0, 0.3
    shade = [(0.28, 2.05), (0.25, 2.13), (0.16, 2.24), (0.05, 2.3), (0.0, 2.32)]
    def lamp(b):
        b.tube([V(lx, ly, H), V(lx, ly, 2.31)], 0.006, "Retro_Dark", sides=4)
        b.lathe((lx, ly), shade, "Retro_Paint", sides=16)
        inner = [(r * 0.97, z - 0.005) for r, z in reversed(shade[:-1])]
        b.loft([lathe_ring(lx, ly, r, z, 16) for r, z in inner], "Retro_Paint")
        for k in range(24):                                                 # fringe
            ang = 2 * math.pi * k / 24
            p = V(lx + 0.285 * math.cos(ang), ly + 0.285 * math.sin(ang), 2.05)
            b.tube([p, p + V(0, 0, -0.07)], 0.006, "Retro_Curtain", sides=3)
    a.build(lamp)
    a.obj(ellipsoid("bulb", TMP, V(lx, ly, 2.19), (0.04, 0.04, 0.055), "Retro_Paint", segments=8, rings=5))
    a.finish()

    # carpet on the wall: sags slightly, with a fringe at the bottom
    a = Asm("WallCarpet", c)
    cy0, cy1, cz0, cz1 = -1.1, 0.6, 0.75, 2.05
    def carpet(b):
        f = lambda u, z: V(X0 + 0.014 + 0.012 * math.sin((u - cy0) / (cy1 - cy0) * math.pi) * smoothstep(cz1, cz0, z), u, z)
        surface(b, f, steps(cy0, cy1, 0.17), steps(cz0, cz1, 0.13), "Retro_Carpet",
                uvf=lambda u, z: ((u - cy0) / (cy1 - cy0), (z - cz0) / (cz1 - cz0)))
        for i in range(18):
            y = cy0 + 0.04 + i * (cy1 - cy0 - 0.08) / 17
            b.tube([V(X0 + 0.016, y, cz0), V(X0 + 0.018, y, cz0 - 0.05)], 0.005, "Retro_Curtain", sides=3)
    a.build(carpet)
    a.finish()


# ======================================================================== wardrobe
def wardrobe_door(c, name, y0, y1, hinge_y, angle, handle_y):
    a = Asm(name, c)
    x0, x1 = 1.39, 1.418
    piv = V(1.404, hinge_y, 0)
    a.box(V(x0, y0, 0.16), V(x1, y1, 2.03), "Retro_Wood", r=0.008, rot_z=angle, pivot=piv)
    for zz0, zz1 in ((0.3, 1.0), (1.15, 1.9)):                              # trims on top of the leaf
        k, ya, yb = 0.025, y0 + 0.07, y1 - 0.07
        for lo, hi in ((V(x0 - 0.01, ya, zz0), V(x0, yb, zz0 + k)), (V(x0 - 0.01, ya, zz1 - k), V(x0, yb, zz1)),
                       (V(x0 - 0.01, ya, zz0 + k), V(x0, ya + k, zz1 - k)), (V(x0 - 0.01, yb - k, zz0 + k), V(x0, yb, zz1 - k))):
            a.box(lo, hi, "Retro_Wood", r=0.004, rot_z=angle, pivot=piv)
    a.box(V(x0 - 0.025, handle_y - 0.01, 1.0), V(x0 - 0.01, handle_y + 0.01, 1.16), "Retro_Metal", r=0.004, rot_z=angle, pivot=piv)
    a.finish(origin=piv)


def build_wardrobe():
    c = collection("Wardrobe")
    a = Asm("WardrobeBody", c)
    # the body is open at the front: sides, top, bottom, back — dark inside
    a.box(V(1.42, 0.1, 0.1), V(2.0, 0.12, 2.05), "Retro_Wood", r=0.006)
    a.box(V(1.42, 1.28, 0.1), V(2.0, 1.3, 2.05), "Retro_Wood", r=0.006)
    a.box(V(1.42, 0.12, 2.03), V(2.0, 1.28, 2.05), "Retro_Wood", r=0.0)
    a.box(V(1.42, 0.12, 0.1), V(2.0, 1.28, 0.16), "Retro_Wood", r=0.0)
    a.build(lambda b: b.grid(V(1.98, 0, 0), V(0, -1, 0), V(0, 0, 1), steps(-1.28, -0.12, CELL), steps(0.16, 2.03, CELL), "Retro_Dark"))
    a.box(V(1.4, 0.08, 0), V(2.0, 1.32, 0.1), "Retro_Wood", r=0.01)                       # plinth
    a.box(V(1.37, 0.05, 2.05), V(2.0, 1.35, 2.1), "Retro_Wood", r=0.012)                   # two-step cornice
    a.box(V(1.39, 0.07, 2.1), V(2.0, 1.33, 2.14), "Retro_Wood", r=0.012)
    a.build(lambda b: b.tube([V(1.75, 0.15, 1.85), V(1.75, 1.25, 1.85)], 0.012, "Retro_Metal", sides=6))  # hanging rail
    a.finish()
    # a coat on a hanger deep inside — visible through the gap
    a = Asm("WardrobeCoat", c)
    a.build(lambda b: b.tube([V(1.75, 0.38, 1.85), V(1.75, 0.38, 1.79)], 0.004, "Retro_Metal", sides=3))
    a.obj(ellipsoid("coat", TMP, V(1.75, 0.38, 1.45), (0.12, 0.22, 0.36), "Retro_Clothes", segments=8, rings=6, lumps=0.12, seed=21))
    a.finish()
    wardrobe_door(c, "WardrobeDoorRight", 0.71, 1.29, 1.29, 0.0, 0.75)
    wardrobe_door(c, "WardrobeDoorLeft", 0.11, 0.69, 0.11, math.radians(24), 0.65)


# ======================================================================== nightstand, clock, glass, book
def build_nightstand():
    c = collection("Nightstand")
    x0, x1, y0, y1 = 0.63, 1.07, -1.82, -1.38
    a = Asm("Nightstand", c)
    for xx in (x0 + 0.04, x1 - 0.04):
        for yy in (y0 + 0.04, y1 - 0.04):
            a.build(lambda b, xx=xx, yy=yy: b.lathe((xx, yy), [(0.0, 0.0), (0.014, 0.0), (0.02, 0.1), (0.0, 0.1)], "Retro_Wood", sides=6))
    a.box(V(x0, y0, 0.1), V(x1, y1, 0.6), "Retro_Wood", r=0.01)
    a.box(V(x0 - 0.015, y0 + 0.03, 0.43), V(x0, y1 - 0.03, 0.57), "Retro_Wood", r=0.005)     # drawer
    a.build(lambda b: b.grid(V(x0 - 0.001, 0, 0), V(0, -1, 0), V(0, 0, 1), [-y1 + 0.03, -y0 - 0.03], [0.14, 0.4], "Retro_Dark"))  # shelf niche
    a.finish()
    # the drawer handle faces the bed — easier to set separately
    a = Asm("NightstandKnob", c)
    def knob(b):
        b.tube([V(x0 - 0.015, -1.6, 0.5), V(x0 - 0.04, -1.6, 0.5)], 0.012, "Retro_Metal", sides=6)
    a.build(knob)
    a.finish()

    # an "Elektronika" digital clock: a little box facing the bed, the display is dark glass.
    # The digits are drawn by DigitalClock in Unity (seven-segment) so the time runs. The display center is (0.795, −1.61, 0.645),
    # BedroomSceneBuilder uses the same (in Unity — (0.795, 0.645, −1.61)).
    a = Asm("Clock", c)
    a.box(V(0.80, -1.71, 0.60), V(0.93, -1.51, 0.69), "Retro_Plastic", r=0.008)
    a.box(V(0.81, -1.70, 0.585), V(0.92, -1.52, 0.60), "Retro_Plastic", r=0.004)          # stand
    a.box(V(0.795, -1.695, 0.612), V(0.80, -1.525, 0.678), "Retro_Dark", r=0.0)            # display
    for k, y in enumerate((-1.66, -1.62, -1.58)):                                           # buttons on top
        a.box(V(0.85, y - 0.01, 0.69), V(0.87, y + 0.01, 0.697), "Retro_Metal", r=0.002)
    a.finish()

    a = Asm("Glass", c)
    a.build(lambda b: b.lathe((0.97, -1.45), [(0.0, 0.6), (0.032, 0.6), (0.038, 0.72), (0.0, 0.72)], "Retro_Window", sides=10))
    a.finish()
    a = Asm("Book", c)
    a.box(V(0.94, -1.8, 0.6), V(1.05, -1.6, 0.63), "Retro_Clothes", r=0.004, rot_z=math.radians(-6))  # off to the side of the clock
    a.finish()


# ======================================================================== rug, bentwood chair with a coat
def build_props():
    c = collection("Props")
    a = Asm("Rug", c)
    def rug(b):
        b.grid(V(0, 0, 0.006), V(1, 0, 0), V(0, 1, 0), steps(0.6, 1.3, 0.175), steps(-1.0, 0.2, CELL), "Retro_Rug")
        for y, sgn in ((-1.0, -1), (0.2, 1)):                               # fringe at the ends
            for i in range(10):
                x = 0.63 + i * 0.07
                b.box(V(x - 0.006, min(y, y + sgn * 0.04), 0.001), V(x + 0.006, max(y, y + sgn * 0.04), 0.004), "Retro_Rug")
    a.build(rug)
    a.finish()

    cx, cy = -1.45, 2.0
    R = Matrix.Rotation(math.radians(-154), 3, 'Z')
    P = lambda x, y, z: V(cx, cy, 0) + R @ V(x, y, z)
    a = Asm("Chair", c)
    def chair(b):
        ring = [P(0.2 * math.cos(2 * math.pi * k / 16), 0.2 * math.sin(2 * math.pi * k / 16), 0.46) for k in range(16)]
        b.tube(ring + [ring[0]], 0.016, "Retro_Wood", sides=6, caps=(False, False))   # seat rim
        seat = [P(0.19 * math.cos(2 * math.pi * k / 16), 0.19 * math.sin(2 * math.pi * k / 16), 0.47) for k in range(16)]
        b.fan([b.v(p) for p in seat], P(0, 0, 0.475), "Retro_Wood")
        for sx, sy in ((-1, 1), (1, 1)):                                    # front legs slightly splayed
            b.tube([P(sx * 0.14, sy * 0.13, 0.46), P(sx * 0.17, sy * 0.17, 0.0)], 0.016, "Retro_Wood", sides=6)
        for sx in (-1, 1):                                                  # back legs run into the bent backrest
            b.tube(densify(rounded_path([P(sx * 0.18, -0.22, 0.0), P(sx * 0.15, -0.15, 0.46), P(sx * 0.16, -0.2, 0.92),
                                         P(0.0, -0.24, 1.0)], 0.12), 0.08), 0.016, "Retro_Wood", sides=6)
        b.tube(densify([P(-0.15, -0.17, 0.62), P(0.0, -0.2, 0.6), P(0.15, -0.17, 0.62)], 0.08), 0.012, "Retro_Wood", sides=6)
        ring2 = [P(0.15 * math.cos(2 * math.pi * k / 14), 0.15 * math.sin(2 * math.pi * k / 14), 0.2) for k in range(14)]
        b.tube(ring2 + [ring2[0]], 0.01, "Retro_Wood", sides=5, caps=(False, False))   # ring between the legs
    a.build(chair)
    a.finish()

    # a hooded coat hunches on the backrest, a sleeve hangs to the floor — the silhouette of someone sitting
    a = Asm("Coat", c)
    a.obj(ellipsoid("s", TMP, P(0, -0.2, 0.97), (0.26, 0.11, 0.12), "Retro_Clothes", segments=12, rings=6, rot=R, lumps=0.12, seed=11))
    a.obj(ellipsoid("b", TMP, P(0, -0.17, 0.72), (0.24, 0.14, 0.27), "Retro_Clothes", segments=12, rings=7, rot=R, lumps=0.1, seed=12))
    a.obj(ellipsoid("l", TMP, P(0.02, 0.02, 0.5), (0.21, 0.21, 0.05), "Retro_Clothes", segments=12, rings=5, rot=R, lumps=0.15, seed=13))
    a.obj(ellipsoid("h", TMP, P(0.02, -0.21, 1.11), (0.11, 0.1, 0.09), "Retro_Clothes", segments=10, rings=6, rot=R, lumps=0.15, seed=14))
    a.obj(ellipsoid("hem", TMP, P(0.03, 0.17, 0.33), (0.2, 0.05, 0.16), "Retro_Clothes", segments=10, rings=5, rot=R, lumps=0.2, seed=15))
    def sleeves(b):
        b.tube([P(0.25, -0.15, 0.95), P(0.28, -0.03, 0.72), P(0.26, 0.07, 0.44), P(0.25, 0.1, 0.22)], 0.045, "Retro_Clothes", sides=8)
        b.tube([P(-0.25, -0.15, 0.95), P(-0.27, -0.06, 0.75), P(-0.2, 0.04, 0.56)], 0.042, "Retro_Clothes", sides=8)
    a.build(sleeves)
    a.finish()


# ======================================================================== leg
def build_leg():
    c = collection("PlayerLeg")
    chain = [((0.28, -0.42, 0.64), 0.075), ((0.42, -0.24, 0.65), 0.065), ((0.52, -0.1, 0.65), 0.05),
             ((0.6, -0.06, 0.62), 0.05), ((0.68, -0.03, 0.57), 0.042), ((0.74, -0.01, 0.53), 0.032),
             ((0.76, 0.0, 0.5), (0.034, 0.03)), ((0.8, 0.07, 0.48), (0.04, 0.022)), ((0.82, 0.15, 0.48), (0.036, 0.016))]
    verts = [V(*co) for co, _ in chain]
    radii = [r for _, r in chain]
    edges = [(i, i + 1) for i in range(len(chain) - 1)]
    ob = skin_object("Leg", c, verts, edges, radii, "Retro_Skin", roots=(0,), subsurf=1)
    me = ob.data
    for v in me.vertices:
        v.co -= V(0.28, -0.42, 0.64)
    ob.location = V(0.28, -0.42, 0.64)                                      # pivot — at the hip


# ======================================================================== the creature (the character from "Without Tears", a bit more detailed)
def creature(name, c, pelvis_co, legs, spine, arms, head):
    verts, edges, radii = [], [], []
    def add(co, r, parent=None):
        verts.append(V(*co))
        radii.append(r)
        i = len(verts) - 1
        if parent is not None:
            edges.append((parent, i))
        return i
    pelvis = add(pelvis_co, (0.11, 0.07))
    for sx in (-1, 1):
        prev = pelvis
        for co, r in legs:
            prev = add((sx * co[0], co[1], co[2]), r, prev)
    prev = pelvis
    chest = None
    for k, (co, r) in enumerate(spine):
        prev = add(co, r, prev)
        if k == 2:
            chest = prev
    for sx in (-1, 1):
        prev = chest
        for co, r in arms["chain"]:
            prev = add((sx * co[0], co[1], co[2]), r, prev)
        wr = prev
        for (m, t) in arms["fingers"]:
            mid = add((sx * m[0], m[1], m[2]), 0.011, wr)
            tip = add((sx * t[0], t[1], t[2]), 0.006, mid)
    body = skin_object(name, c, verts, edges, radii, "Retro_Creature", roots=(pelvis,))
    decimate(body, 3600)                                                    # budget from the brief: ≤ 4000 triangles
    ellipsoid(name + "Head", c, V(*head[0]), (0.08, 0.1, 0.15), "Retro_Creature", segments=10, rings=7, rot=head[1])


def decimate(ob, target):
    tris = sum(len(p.vertices) - 2 for p in ob.data.polygons)
    if tris <= target:
        return
    mod = ob.modifiers.new("Decimate", 'DECIMATE')
    mod.ratio = target / tris
    dg = bpy.context.evaluated_depsgraph_get()
    new = bpy.data.meshes.new_from_object(ob.evaluated_get(dg))
    ob.modifiers.clear()
    old = ob.data
    ob.data = new
    bpy.data.meshes.remove(old)
    new.name = ob.name
    for p in new.polygons:
        p.use_smooth = True


def build_creatures():
    legs = [((0.09, 0, 1.0), 0.06), ((0.1, 0.06, 0.55), 0.044), ((0.11, -0.02, 0.08), 0.03),
            ((0.12, 0.09, 0.03), (0.034, 0.02)), ((0.125, 0.2, 0.02), (0.02, 0.011))]
    spine = [((0, 0.0, 1.25), (0.095, 0.065)), ((0, 0.05, 1.5), (0.115, 0.07)), ((0, 0.1, 1.68), (0.125, 0.075)),
             ((0, 0.16, 1.8), 0.036), ((0, 0.21, 1.87), 0.032)]
    fingers = [((0.235, 0.2, 0.74), (0.215, 0.22, 0.56)), ((0.25, 0.2, 0.73), (0.25, 0.235, 0.53)),
               ((0.265, 0.2, 0.74), (0.285, 0.22, 0.55)), ((0.28, 0.19, 0.76), (0.31, 0.2, 0.6))]
    arms = {"chain": [((0.2, 0.1, 1.7), 0.042), ((0.26, 0.12, 1.28), 0.03), ((0.25, 0.17, 0.86), 0.024)], "fingers": fingers}
    tilt = Matrix.Rotation(math.radians(16), 3, 'Y') @ Matrix.Rotation(math.radians(-12), 3, 'X')
    creature("Creature", collection("Creature"), (0, 0, 1.02), legs, spine, arms, ((0.025, 0.25, 1.98), tilt))

    legs_l = [((0.09, -0.06, 0.96), 0.06), ((0.11, 0.1, 0.52), 0.044), ((0.11, -0.04, 0.08), 0.03),
              ((0.12, 0.06, 0.03), (0.034, 0.02)), ((0.125, 0.17, 0.02), (0.02, 0.011))]
    spine_l = [((0, 0.1, 1.16), (0.095, 0.065)), ((0, 0.32, 1.27), (0.115, 0.07)), ((0, 0.52, 1.24), (0.125, 0.075)),
               ((0, 0.68, 1.15), 0.036), ((0, 0.84, 1.02), 0.032)]
    fingers_l = [((0.4, 0.55 + fy, 0.61), (0.34, 0.55 + fy * 1.2, 0.555)) for fy in (-0.06, -0.02, 0.02, 0.06)]
    arms_l = {"chain": [((0.21, 0.5, 1.26), 0.042), ((0.48, 0.36, 1.05), 0.03), ((0.43, 0.55, 0.64), 0.024)], "fingers": fingers_l}
    tilt_l = Matrix.Rotation(math.radians(28), 3, 'Y') @ Matrix.Rotation(math.radians(-25), 3, 'X')
    creature("CreatureLean", collection("CreatureLean"), (0, -0.06, 0.98), legs_l, spine_l, arms_l, ((0.02, 0.97, 0.93), tilt_l))


GROUPS = ("Room", "Bed", "Wardrobe", "Nightstand", "Props", "PlayerLeg", "Creature", "CreatureLean")


def build_all(only=None):
    global TMP
    TMP = collection("_tmp")
    for name in (only or GROUPS):
        clear_collection(name)
    builders = {"Room": build_room, "Bed": build_bed, "Wardrobe": build_wardrobe, "Nightstand": build_nightstand,
                "Props": build_props, "PlayerLeg": build_leg}
    for name in (only or GROUPS):
        if name in builders:
            builders[name]()
    if only is None or "Creature" in only:
        build_creatures()
    bpy.data.collections.remove(TMP)
    tris = lambda n: sum(sum(len(p.vertices) - 2 for p in o.data.polygons)
                         for o in bpy.data.collections[n].objects if o.type == 'MESH')
    return {n: tris(n) for n in (only or GROUPS) if bpy.data.collections.get(n)}


if os.environ.get("SW_BUILD_ONLY"):
    result = build_all(os.environ["SW_BUILD_ONLY"].split(","))
else:
    bpy.ops.wm.read_homefile(use_empty=True)
    result = build_all()
