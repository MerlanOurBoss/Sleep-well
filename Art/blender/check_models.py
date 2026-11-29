# Проверки геометрии из gamedev:create-game-assets (3D gates) для коллекций в открытой сцене Blender.
#   exec(open(r"<проект>/Art/blender/check_models.py", encoding="utf-8").read())  → result
# Считает: треугольники, грани нулевой площади, висячие вершины и рёбра, рёбра с 3+ гранями,
# плотность текселей (px/м) по материалам — разброс показывает, насколько ровно лежат текстуры.
import bpy, bmesh, statistics

TEX_PX = {"Retro_Wallpaper": 64, "Retro_Ceiling": 64, "Retro_Floor": 64, "Retro_Rug": 32, "Retro_Wood": 32,
          "Retro_Linen": 32, "Retro_Blanket": 32, "Retro_Curtain": 32, "Retro_Clothes": 32, "Retro_Skin": 32,
          "Retro_Plastic": 32, "Retro_Paint": 32, "Retro_Metal": 32}
GROUPS = ("Room", "Bed", "Wardrobe", "Nightstand", "Props", "PlayerLeg", "Creature", "CreatureLean")


def check(groups=GROUPS):
    out, density = {}, {}
    for g in groups:
        coll = bpy.data.collections.get(g)
        if not coll:
            continue
        s = {"tris": 0, "zero_area": 0, "loose_verts": 0, "loose_edges": 0, "edges_3plus_faces": 0}
        for ob in coll.objects:
            if ob.type != 'MESH':
                continue
            bm = bmesh.new()
            bm.from_mesh(ob.data)
            bm.transform(ob.matrix_world)
            uv = bm.loops.layers.uv.active
            s["tris"] += sum(len(f.verts) - 2 for f in bm.faces)
            s["zero_area"] += sum(1 for f in bm.faces if f.calc_area() < 1e-8)
            s["loose_verts"] += sum(1 for v in bm.verts if not v.link_edges)
            s["loose_edges"] += sum(1 for e in bm.edges if not e.link_faces)
            s["edges_3plus_faces"] += sum(1 for e in bm.edges if len(e.link_faces) > 2)
            if uv:
                mats = ob.data.materials
                for f in bm.faces:
                    m = mats[f.material_index].name if f.material_index < len(mats) else None
                    if m not in TEX_PX or f.calc_area() < 1e-6:
                        continue
                    pts = [l[uv].uv for l in f.loops]
                    uva = 0.5 * abs(sum(pts[i].x * pts[(i + 1) % len(pts)].y - pts[(i + 1) % len(pts)].x * pts[i].y
                                        for i in range(len(pts))))
                    density.setdefault(m, []).append(TEX_PX[m] * (uva / f.calc_area()) ** 0.5)
            bm.free()
        out[g] = s
    dens = {}
    for m, vals in density.items():
        vals.sort()
        q = lambda p: round(vals[min(len(vals) - 1, int(p * len(vals)))])
        dens[m] = {"p10": q(0.1), "median": round(statistics.median(vals)), "p90": q(0.9)}
    med = [d["median"] for d in dens.values()]
    return {"groups": out, "texel_px_per_m": dens,
            "texel_median_spread": [min(med), max(med)] if med else None}


result = check()
