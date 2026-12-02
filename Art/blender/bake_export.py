# Bakes shading (AO) into vertex colors and exports collections to Assets/_Project/Models/*.fbx — as in "Without Tears".
#   exec(open(r"<project>/Art/blender/bake_export.py", encoding="utf-8").read())
# All models are exported relative to the origin: in Unity they fall into place without offsets.
# The creature (Creature, CreatureLean) — pivot between the feet; Monster.cs moves it.
import bpy, os

PROJECT = os.environ.get("SW_PROJECT", r"F:/Work KZ/Sleep well")
MODEL_DIR = os.path.join(PROJECT, "Assets", "_Project", "Models")
os.makedirs(MODEL_DIR, exist_ok=True)

STATIC = ["Room", "Bed", "Wardrobe", "Nightstand", "Props"]
UNLIT = {"WindowGlass", "Glass"}         # they glow by themselves — no shading needed


def meshes(names):
    return [o for n in names for o in bpy.data.collections[n].objects if o.type == 'MESH']


def ensure_color(ob, white=False):
    me = ob.data
    for a in list(me.color_attributes):
        me.color_attributes.remove(a)
    a = me.color_attributes.new("Col", 'FLOAT_COLOR', 'POINT')
    me.color_attributes.active_color = a
    try:
        me.color_attributes.render_color_index = 0
    except Exception:
        pass
    if white:
        for d in a.data:
            d.color = (1, 1, 1, 1)
    return a


def bake(objs):
    for o in bpy.context.view_layer.objects:
        o.select_set(False)
    for o in objs:
        o.hide_set(False)
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.bake(type='AO', target='VERTEX_COLORS')


def smooth(e0, e1, x):
    t = min(1.0, max(0.0, (x - e0) / (e1 - e0)))
    return t * t * (3 - 2 * t)


def grade(ob):
    """Softer and darker, plus grime where it builds up in an old flat."""
    a = ob.data.color_attributes["Col"]
    mw = ob.matrix_world
    for v, d in zip(ob.data.vertices, a.data):
        ao = d.color[0]
        k = 0.28 + 0.72 * ao ** 1.15
        r = g = b = k
        p = mw @ v.co
        if ob.name == "Walls":                            # wallpaper darkens toward the floor
            grime = 0.8 + 0.2 * smooth(0.0, 0.4, p.z)
            r, g, b = r * grime, g * grime * 0.98, b * grime * 0.95
        if ob.name == "Ceiling":                          # soot above the ceiling lamp
            dist = ((p.x - 0.0) ** 2 + (p.y - 0.3) ** 2) ** 0.5
            soot = 0.82 + 0.18 * smooth(0.1, 0.7, dist)
            r, g, b = r * soot, g * soot, b * soot
        if ob.name == "Corridor":
            r, g, b = r * 0.35, g * 0.35, b * 0.38
        d.color = (r, g, b, 1)


def run_bake():
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.device = 'CPU'
    sc.cycles.samples = 48
    if sc.world is None:
        sc.world = bpy.data.worlds.new("World")
    sc.world.light_settings.distance = 0.6
    sc.render.bake.target = 'VERTEX_COLORS'

    statics = [o for o in meshes(STATIC) if o.name not in UNLIT]
    unlit = [o for o in meshes(STATIC) if o.name in UNLIT]
    leg = meshes(["PlayerLeg"])
    creature = meshes(["Creature", "CreatureLean"])
    for o in statics + leg:
        ensure_color(o)
    for o in unlit + creature:
        ensure_color(o, white=True)
    for o in creature + leg:
        o.hide_render = True                              # their shadows don't fall on the room: they come and go
    bake(statics)
    for o in leg:
        o.hide_render = False
    bake(leg)
    for o in creature:
        o.hide_render = False
    for o in statics + leg:
        grade(o)


def export_all():
    out = {}
    for coll in STATIC + ["PlayerLeg", "Creature", "CreatureLean"]:
        objs = meshes([coll])
        for o in bpy.context.view_layer.objects:
            o.select_set(False)
        for o in objs:
            o.hide_set(False)
            o.select_set(True)
        path = os.path.join(MODEL_DIR, coll + ".fbx")
        bpy.ops.export_scene.fbx(filepath=path, use_selection=True, apply_scale_options='FBX_SCALE_ALL',
                                 axis_forward='-Z', axis_up='Y', bake_space_transform=True, object_types={'MESH'},
                                 use_mesh_modifiers=True, mesh_smooth_type='FACE', colors_type='LINEAR',
                                 prioritize_active_color=True, use_tspace=False, add_leaf_bones=False,
                                 bake_anim=False, path_mode='STRIP', use_custom_props=False)
        out[coll] = len(objs)
    return out


run_bake()
exported = export_all()
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(PROJECT, "Art", "Bedroom.blend"), copy=False)
result = {"exported": exported}
