"""
Blender 4.5.17 LTS Master Asset Pack Builder for 《尘仙纪》 山门凡居坊.
Builds 10 modular, beveled, UV-mapped, material-batched Chinese Xianxia 3D assets:
  1. mortal_inn.glb      (山门客舍)
  2. granary_hall.glb    (粮栈)
  3. market_stall.glb    (凡居集市)
  4. workshop_stall.glb  (木作工棚)
  5. tea_shelter.glb     (山风茶棚)
  6. errands_board.glb   (山门驿牌)
  7. stone_bridge.glb    (青石拱桥)
  8. spirit_mirror.glb   (照灵镜)
  9. scholar_pine.glb    (迎客松)
 10. snow_pine.glb       (覆雪青松)
 11. village_lantern.glb (凡居纸灯柱)

All meshes receive clean world-scale triplanar box UVs and canonical material names
so Godot 4 binds every asset to ONE shared PBR Albedo+Normal texture library (tiny game size!).
"""

import math
import os
import bpy
import bmesh
from mathutils import Vector

BLEND_DIR = "/home/ryan/workspace/chenxian-ji/assets-src/blender"
GLB_DIR = "/home/ryan/workspace/chenxian-ji/src/ChenxianJi.Client/assets/models"
TEX_DIR = "/home/ryan/workspace/chenxian-ji/src/ChenxianJi.Client/assets/textures"

os.makedirs(BLEND_DIR, exist_ok=True)
os.makedirs(GLB_DIR, exist_ok=True)


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def make_mat(name, base_color, roughness=0.75, metallic=0.0, coat=0.0, emission=None, emission_strength=0.0):
    if name in bpy.data.materials:
        return bpy.data.materials[name]
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (*base_color, 1.0)
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic
    if "Coat Weight" in bsdf.inputs:
        bsdf.inputs["Coat Weight"].default_value = coat
    if emission is not None and "Emission Color" in bsdf.inputs:
        bsdf.inputs["Emission Color"].default_value = (*emission, 1.0)
        bsdf.inputs["Emission Strength"].default_value = emission_strength
    return mat


def palette():
    return {
        "granite": make_mat("Mat_StoneCarved", (0.36, 0.43, 0.45), roughness=0.84),
        "coping": make_mat("Mat_StoneCoping", (0.74, 0.78, 0.74), roughness=0.76),
        "planks": make_mat("Mat_WoodTimber", (0.58, 0.44, 0.30), roughness=0.78),
        "crimson": make_mat("Mat_WoodCrimson", (0.45, 0.18, 0.13), roughness=0.58, coat=0.16),
        "darkwood": make_mat("Mat_DarkWood", (0.24, 0.15, 0.11), roughness=0.68),
        "plaster": make_mat("Mat_PlasterWall", (0.87, 0.84, 0.76), roughness=0.88),
        "roof_teal_a": make_mat("Mat_RoofTealA", (0.14, 0.33, 0.36), roughness=0.44, metallic=0.08, coat=0.30),
        "roof_teal_b": make_mat("Mat_RoofTealB", (0.18, 0.40, 0.42), roughness=0.46, metallic=0.08, coat=0.28),
        "roof_rust_a": make_mat("Mat_RoofRustA", (0.50, 0.27, 0.22), roughness=0.62),
        "roof_rust_b": make_mat("Mat_RoofRustB", (0.58, 0.33, 0.26), roughness=0.64),
        "roof_tea_a": make_mat("Mat_RoofTeaA", (0.44, 0.37, 0.29), roughness=0.68),
        "roof_tea_b": make_mat("Mat_RoofTeaB", (0.51, 0.43, 0.34), roughness=0.70),
        "ridge": make_mat("Mat_RidgeSlate", (0.13, 0.25, 0.29), roughness=0.50, metallic=0.12),
        "gold": make_mat("Mat_Gold", (0.84, 0.68, 0.35), roughness=0.32, metallic=0.74),
        "bronze": make_mat("Mat_Bronze", (0.25, 0.34, 0.33), roughness=0.38, metallic=0.72),
        "paper": make_mat("Mat_PaperGlow", (1.0, 0.86, 0.58), roughness=0.55, emission=(1.0, 0.78, 0.42), emission_strength=1.25),
        "parchment": make_mat("Mat_Parchment", (0.91, 0.84, 0.68), roughness=0.86),
        "silk": make_mat("Mat_LanternSilk", (1.0, 0.82, 0.46), roughness=0.38, emission=(1.0, 0.70, 0.28), emission_strength=2.1),
        "tassel": make_mat("Mat_CrimsonFabric", (0.72, 0.18, 0.16), roughness=0.78),
        "jade": make_mat("Mat_JadeCeramics", (0.24, 0.56, 0.52), roughness=0.28, coat=0.45),
        "mirror": make_mat("Mat_SpiritMirror", (0.54, 0.90, 0.84), roughness=0.10, metallic=0.15, coat=0.85, emission=(0.38, 0.88, 0.82), emission_strength=1.55),
        "ember": make_mat("Mat_Ember", (1.0, 0.62, 0.25), roughness=0.3, emission=(1.0, 0.56, 0.18), emission_strength=2.4),
        "sack": make_mat("Mat_BurlapSack", (0.74, 0.64, 0.45), roughness=0.92),
        "grain": make_mat("Mat_GoldenGrain", (0.90, 0.76, 0.36), roughness=0.82),
        "fish": make_mat("Mat_FreshFish", (0.56, 0.70, 0.78), roughness=0.34, metallic=0.18),
        "bark": make_mat("Mat_PineBark", (0.34, 0.21, 0.15), roughness=0.90),
        "pine_dark": make_mat("Mat_PineDark", (0.17, 0.40, 0.30), roughness=0.84),
        "pine_top": make_mat("Mat_PineTop", (0.29, 0.56, 0.40), roughness=0.82),
        "snow": make_mat("Mat_SnowCap", (0.89, 0.93, 0.96), roughness=0.78),
    }


def add_bevel(obj, width=0.02, segments=1):
    if width <= 0:
        return
    mod = obj.modifiers.new("Bevel", type="BEVEL")
    mod.width = width
    mod.segments = segments
    mod.limit_method = "ANGLE"
    mod.angle_limit = math.radians(32)


def smooth(obj):
    if obj.type == "MESH":
        for p in obj.data.polygons:
            p.use_smooth = True


def box(loc, size, mat, bevel=0.018, rot=(0.0, 0.0, 0.0), name="Box"):
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=loc, rotation=rot)
    o = bpy.context.active_object
    o.name = name
    o.scale = size
    bpy.ops.object.transform_apply(scale=True)
    o.data.materials.append(mat)
    add_bevel(o, bevel, segments=1)
    return o


def cyl(loc, r, h, mat, verts=12, bevel=0.012, rot=(0.0, 0.0, 0.0), name="Cyl"):
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=r, depth=h, location=loc, rotation=rot)
    o = bpy.context.active_object
    o.name = name
    o.data.materials.append(mat)
    add_bevel(o, bevel, segments=1)
    smooth(o)
    return o


def torus(loc, major_r, minor_r, mat, rot=(0.0, 0.0, 0.0), segs=28, minor_segs=10, name="Torus"):
    bpy.ops.mesh.primitive_torus_add(
        major_segments=segs, minor_segments=minor_segs,
        major_radius=major_r, minor_radius=minor_r,
        location=loc, rotation=rot,
    )
    o = bpy.context.active_object
    o.name = name
    o.data.materials.append(mat)
    smooth(o)
    return o


def apply_box_uvs_and_merge():
    """Applies all modifiers, generates clean world-scale box UVs, and merges meshes by material to keep .glb tiny."""
    mesh_objs = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    bpy.ops.object.select_all(action="DESELECT")

    # Convert modifiers & unparent keeping world transform
    for o in mesh_objs:
        bpy.context.view_layer.objects.active = o
        o.select_set(True)
        bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
        for mod in list(o.modifiers):
            try:
                bpy.ops.object.modifier_apply(modifier=mod.name)
            except Exception:
                pass
        o.select_set(False)

    # Remove empty helper nodes
    for o in list(bpy.context.scene.objects):
        if o.type == "EMPTY":
            bpy.data.objects.remove(o, do_unlink=True)

    # Group by material and join so each asset has only ~5-10 clean drawcalls!
    by_mat = {}
    for o in [o for o in bpy.context.scene.objects if o.type == "MESH"]:
        mname = o.data.materials[0].name if o.data.materials else "Default"
        by_mat.setdefault(mname, []).append(o)

    for mname, group in by_mat.items():
        bpy.ops.object.select_all(action="DESELECT")
        for o in group:
            o.select_set(True)
        bpy.context.view_layer.objects.active = group[0]
        if len(group) > 1:
            bpy.ops.object.join()
        merged = bpy.context.active_object
        merged.name = f"Mesh_{mname}"

        # World-space triplanar box UV projection (1 UV unit = 1.6 meters)
        bm = bmesh.new()
        bm.from_mesh(merged.data)
        uv_layer = bm.loops.layers.uv.verify()
        scale = 0.62
        mat_w = merged.matrix_world
        for face in bm.faces:
            n = face.normal
            ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
            for loop in face.loops:
                co = mat_w @ loop.vert.co
                if az >= ax and az >= ay:
                    u, v = co.x * scale, co.y * scale
                elif ax >= ay and ax >= az:
                    u, v = co.y * scale, co.z * scale
                else:
                    u, v = co.x * scale, co.z * scale
                loop[uv_layer].uv = (u, v)
        bm.to_mesh(merged.data)
        bm.free()


def save_and_export(stem: str):
    apply_box_uvs_and_merge()
    blend_path = os.path.join(BLEND_DIR, f"{stem}.blend")
    glb_path = os.path.join(GLB_DIR, f"{stem}.glb")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)
    bpy.ops.export_scene.gltf(
        filepath=glb_path,
        export_format="GLB",
        export_apply=True,
        export_yup=True,
        export_materials="EXPORT",
    )
    kb = os.path.getsize(glb_path) / 1024.0
    print(f"[OK] {stem}.glb ({kb:.1f} KB)")


def add_curved_tube(target_bm, points, radius, sides=6):
    rings = []
    for idx, pt in enumerate(points):
        if idx == 0:
            tangent = (points[1] - points[0]).normalized()
        elif idx == len(points) - 1:
            tangent = (points[-1] - points[-2]).normalized()
        else:
            tangent = (points[idx + 1] - points[idx - 1]).normalized()
        up_ref = Vector((0, 0, 1)) if abs(tangent.z) < 0.92 else Vector((1, 0, 0))
        side_v = tangent.cross(up_ref).normalized()
        up_v = side_v.cross(tangent).normalized()
        ring = []
        for s in range(sides):
            ang = s * math.pi * 2.0 / sides
            off = side_v * (math.cos(ang) * radius) + up_v * (math.sin(ang) * radius)
            ring.append(target_bm.verts.new(pt + off))
        rings.append(ring)
    for i in range(len(rings) - 1):
        for s in range(sides):
            ns = (s + 1) % sides
            target_bm.faces.new((rings[i][s], rings[i][ns], rings[i + 1][ns], rings[i + 1][s]))
    target_bm.faces.new(list(reversed(rings[0])))
    target_bm.faces.new(rings[-1])


def build_curved_roof(width, depth, eaves_z, mat_a, mat_b, mat_gold, mat_ridge, mat_timber, rise=1.68, ribs=17, with_gold=True):
    def roof_pt(u, t, side, lift=0.0):
        x = u * width * (0.58 - 0.095 * t)
        y = side * depth * 0.64 * (1.0 - t)
        z = eaves_z + rise * (t ** 1.45) + 0.30 * (abs(u) ** 5.0) * (1.0 - t) + lift
        return Vector((x, y, z))

    bm = bmesh.new()
    u_steps, t_steps = 16, 6
    for side in (-1.0, 1.0):
        grid = [[bm.verts.new(roof_pt(-1.0 + 2.0 * c / u_steps, r / t_steps, side, -0.04)) for c in range(u_steps + 1)] for r in range(t_steps + 1)]
        for r in range(t_steps):
            for c in range(u_steps):
                v0, v1, v2, v3 = grid[r][c], grid[r][c + 1], grid[r + 1][c + 1], grid[r + 1][c]
                bm.faces.new((v0, v1, v2, v3) if side < 0 else (v1, v0, v3, v2))
    for end_u in (-1.0, 1.0):
        gf = [bm.verts.new(roof_pt(end_u, r / t_steps, -1.0, -0.04)) for r in range(t_steps + 1)]
        gb = [bm.verts.new(roof_pt(end_u, r / t_steps, 1.0, -0.04)) for r in range(t_steps + 1)]
        for r in range(t_steps):
            bm.faces.new((gf[r], gb[r], gb[r + 1], gf[r + 1]) if end_u > 0 else (gb[r], gf[r], gf[r + 1], gb[r + 1]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    m = bpy.data.meshes.new("RoofDeck")
    bm.to_mesh(m)
    bm.free()
    deck = bpy.data.objects.new("RoofDeck", m)
    bpy.context.collection.objects.link(deck)
    deck.data.materials.append(mat_a)
    sol = deck.modifiers.new("Solidify", type="SOLIDIFY")
    sol.thickness = 0.08
    sol.offset = -1.0

    tbm_a, tbm_b, gbm = bmesh.new(), bmesh.new(), bmesh.new()
    seg_t = 6
    tile_r = 0.062
    for side in (-1.0, 1.0):
        for col in range(ribs):
            u = -0.97 + 1.94 * col / max(1, ribs - 1)
            pts = [roof_pt(u, r / seg_t, side, 0.030) for r in range(seg_t + 1)]
            add_curved_tube(tbm_a if col % 2 == 0 else tbm_b, pts, tile_r, sides=5)
            if with_gold:
                d = (pts[1] - pts[0]).normalized()
                add_curved_tube(gbm, [pts[0] - d * 0.05, pts[0] + d * 0.02], tile_r * 1.12, sides=6)
        for edge_u in (-1.0, 1.0):
            hip = [roof_pt(edge_u, r / seg_t, side, 0.075) for r in range(seg_t + 1)]
            hip[0] += Vector((edge_u * 0.12, side * 0.10, 0.10))
            add_curved_tube(gbm if with_gold else tbm_b, hip, 0.068, sides=5)

    for nm, tbm, mat in [("TilesA", tbm_a, mat_a), ("TilesB", tbm_b, mat_b), ("GoldTrim", gbm, mat_gold)]:
        if len(tbm.verts) == 0:
            tbm.free()
            continue
        bmesh.ops.recalc_face_normals(tbm, faces=tbm.faces)
        mm = bpy.data.meshes.new(nm)
        tbm.to_mesh(mm)
        tbm.free()
        o = bpy.data.objects.new(nm, mm)
        bpy.context.collection.objects.link(o)
        o.data.materials.append(mat)
        smooth(o)

    ridge_z = eaves_z + rise + 0.04
    ridge_len = width * 0.98
    box((0, 0, ridge_z), (ridge_len, 0.22, 0.22), mat_ridge, bevel=0.02)
    if with_gold:
        box((0, 0, ridge_z + 0.13), (ridge_len * 0.90, 0.12, 0.06), mat_gold, bevel=0.01)
        for sx in (-1.0, 1.0):
            fx = sx * ridge_len * 0.49
            box((fx, 0, ridge_z + 0.21), (0.26, 0.20, 0.30), mat_gold, bevel=0.025)
            box((fx + sx * 0.09, 0, ridge_z + 0.43), (0.16, 0.14, 0.22), mat_gold, bevel=0.02, rot=(0, sx * 0.35, 0))
    for side in (-1.0, 1.0):
        box((0, side * depth * 0.57, eaves_z - 0.08), (width * 1.05, 0.14, 0.15), mat_timber, bevel=0.015)


def build_lattice_window(center, width, height, depth, rot_z, mat_frame, mat_paper):
    c = Vector(center)
    def rpos(lx, ly, lz):
        ca, sa = math.cos(rot_z), math.sin(rot_z)
        return (c.x + lx * ca - ly * sa, c.y + lx * sa + ly * ca, c.z + lz)

    box(rpos(0, 0.02, 0), (width - 0.06, 0.02, height - 0.06), mat_paper, bevel=0.0, rot=(0, 0, rot_z))
    bar = 0.06
    for z in (-height * 0.5 + bar * 0.5, height * 0.5 - bar * 0.5):
        box(rpos(0, 0, z), (width, depth, bar), mat_frame, bevel=0.006, rot=(0, 0, rot_z))
    for x in (-width * 0.5 + bar * 0.5, width * 0.5 - bar * 0.5):
        box(rpos(x, 0, 0), (bar, depth, height), mat_frame, bevel=0.006, rot=(0, 0, rot_z))
    for frac in (-0.22, 0.22):
        box(rpos(0, -0.008, height * frac), (width - bar, depth * 0.72, 0.03), mat_frame, bevel=0.004, rot=(0, 0, rot_z))
        box(rpos(width * frac, -0.008, 0), (0.03, depth * 0.72, height - bar), mat_frame, bevel=0.004, rot=(0, 0, rot_z))


def build_lantern_prop(loc, mats, scale=1.0):
    x, y, z = loc
    cyl((x, y, z + 0.26 * scale), 0.018 * scale, 0.22 * scale, mats["darkwood"], verts=6, bevel=0.0)
    cyl((x, y, z + 0.15 * scale), 0.19 * scale, 0.06 * scale, mats["darkwood"], verts=6, bevel=0.008)
    cyl((x, y, z - 0.21 * scale), 0.16 * scale, 0.05 * scale, mats["darkwood"], verts=6, bevel=0.008)
    cyl((x, y, z - 0.03 * scale), 0.14 * scale, 0.32 * scale, mats["silk"], verts=6, bevel=0.005)
    cyl((x, y, z - 0.34 * scale), 0.028 * scale, 0.16 * scale, mats["tassel"], verts=6, bevel=0.0)


def build_dougong(loc, mats):
    x, y, z = loc
    box((x, y, z), (0.34, 0.34, 0.10), mats["darkwood"], bevel=0.01)
    box((x, y, z + 0.09), (0.54, 0.22, 0.09), mats["crimson"], bevel=0.01)
    box((x, y, z + 0.09), (0.22, 0.54, 0.09), mats["crimson"], bevel=0.01)
    box((x, y, z + 0.18), (0.68, 0.26, 0.10), mats["darkwood"], bevel=0.01)


def build_pavilion_base(W, D, mats, is_granary=False):
    front_y = -D * 0.5
    box((0, 0, 0.20), (W + 0.72, D + 0.72, 0.40), mats["granite"], bevel=0.03)
    box((0, 0, 0.43), (W + 0.80, D + 0.80, 0.11), mats["coping"], bevel=0.02)
    box((0, 0, 0.505), (W + 0.24, D + 0.24, 0.05), mats["planks"], bevel=0.01)
    for step in range(3):
        sh = 0.145 * (step + 1)
        sy = front_y - 1.05 + step * 0.34
        box((0, sy, sh * 0.5), (W * 0.62, 0.38, sh), mats["coping"], bevel=0.018)
    for sx in (-1.0, 1.0):
        box((sx * (W * 0.31 + 0.14), front_y - 0.72, 0.28), (0.24, 1.04, 0.56), mats["granite"], bevel=0.02)
        box((sx * (W * 0.31 + 0.14), front_y - 0.72, 0.59), (0.28, 1.08, 0.07), mats["coping"], bevel=0.012)

    col_x, col_y = W * 0.5 - 0.38, D * 0.5 - 0.36
    for sx in (-1.0, 1.0):
        for sy in (-1.0, 1.0):
            cx, cy = sx * col_x, sy * col_y
            cyl((cx, cy, 0.62), 0.22, 0.22, mats["granite"], verts=8, bevel=0.015)
            cyl((cx, cy, 1.96), 0.13, 2.44, mats["crimson"], verts=12, bevel=0.008)
            build_dougong((cx, cy, 3.16), mats)

    box((0, -col_y, 3.30), (W + 0.18, 0.22, 0.28), mats["crimson"], bevel=0.018)
    box((0, col_y, 3.30), (W + 0.18, 0.22, 0.28), mats["crimson"], bevel=0.018)
    for sx in (-1.0, 1.0):
        box((sx * col_x, 0, 3.30), (0.22, D + 0.18, 0.28), mats["crimson"], bevel=0.018)

    box((0, col_y - 0.06, 1.86), (W * 0.90, 0.20, 2.66), mats["plaster"], bevel=0.012)
    box((0, col_y - 0.06, 0.72), (W * 0.91, 0.23, 0.42), mats["darkwood"], bevel=0.01)
    build_lattice_window((-1.35, col_y - 0.15, 1.95), 1.15, 1.02, 0.10, 0.0, mats["darkwood"], mats["paper"])
    build_lattice_window((1.35, col_y - 0.15, 1.95), 1.15, 1.02, 0.10, 0.0, mats["darkwood"], mats["paper"])
    for sx in (-1.0, 1.0):
        wx = sx * (col_x - 0.04)
        box((wx, 0.48, 1.86), (0.18, D * 0.56, 2.66), mats["plaster"], bevel=0.01)
        build_lattice_window((wx + sx * 0.09, 0.55, 1.95), 1.12, 1.00, 0.10, sx * math.pi * 0.5, mats["darkwood"], mats["paper"])
        box((wx, -0.96, 1.06), (0.10, 1.08, 0.08), mats["crimson"], bevel=0.008)
        for ry in (-1.26, -0.96, -0.66):
            box((wx, ry, 0.84), (0.07, 0.07, 0.36), mats["darkwood"], bevel=0.006)

    if is_granary:
        # Stacked burlap rice sacks, wooden grain bins & brass steelyard counter
        for i in range(4):
            box((-1.55 + i * 0.65, col_y - 0.62, 0.80), (0.56, 0.64, 0.42), mats["sack"], bevel=0.06)
        for i in range(3):
            box((-1.25 + i * 0.68, col_y - 0.62, 1.18), (0.54, 0.58, 0.38), mats["sack"], bevel=0.06)
        for gx in (1.15, 1.82):
            box((gx, col_y - 0.56, 0.90), (0.58, 0.58, 0.68), mats["planks"], bevel=0.015)
            box((gx, col_y - 0.56, 1.24), (0.50, 0.50, 0.06), mats["grain"], bevel=0.01)
        box((0, -0.58, 0.92), (W * 0.52, 0.62, 0.80), mats["darkwood"], bevel=0.018)
        box((0, -0.58, 1.35), (W * 0.56, 0.78, 0.10), mats["planks"], bevel=0.015)
        box((0, -0.90, 0.95), (0.95, 0.05, 0.52), mats["jade"], bevel=0.01)
        cyl((0.55, -0.56, 1.50), 0.16, 0.16, mats["grain"], verts=10, bevel=0.01)
    else:
        for lv in range(3):
            sz = 0.88 + lv * 0.50
            box((0, col_y - 0.46, sz), (W * 0.68, 0.42, 0.07), mats["darkwood"], bevel=0.008)
            for col in range(6):
                jx = (col - 2.5) * 0.58
                jm = mats["jade"] if (col + lv) % 2 == 0 else mats["planks"]
                cyl((jx, col_y - 0.46, sz + 0.18), 0.10, 0.26, jm, verts=10, bevel=0.012)
        box((0, -0.58, 0.92), (W * 0.54, 0.62, 0.80), mats["crimson"], bevel=0.018)
        box((0, -0.58, 1.35), (W * 0.58, 0.78, 0.10), mats["planks"], bevel=0.015)
        cyl((0.72, -0.58, 1.54), 0.11, 0.28, mats["jade"], verts=10, bevel=0.012)
        box((-0.52, -0.56, 1.42), (0.58, 0.34, 0.03), mats["parchment"], bevel=0.004)

    build_curved_roof(W, D, 3.54, mats["roof_teal_a"], mats["roof_teal_b"], mats["gold"], mats["ridge"], mats["darkwood"], ribs=17, with_gold=True)
    for sx in (-1.0, 1.0):
        build_lantern_prop((sx * (W * 0.31), front_y - 0.12, 2.72), mats, scale=0.95)
    # Plaque frame hung cleanly BELOW & IN FRONT of the curved roof eaves (zero Wadang tile clipping!)
    ang = -math.radians(24)
    ny, nz = math.cos(math.radians(24)), -math.sin(math.radians(24))
    py, pz = front_y - 0.78, 3.20
    box((0, py, pz), (2.22, 0.08, 0.58), mats["darkwood"], bevel=0.012, rot=(ang, 0, 0))
    box((0, py + ny * 0.025, pz + nz * 0.025), (2.34, 0.05, 0.68), mats["gold"], bevel=0.008, rot=(ang, 0, 0))
    # Twin carved timber mounting brackets anchoring plaque cleanly back to the eave fascia beam
    for sx in (-0.82, 0.82):
        box((sx, py + 0.28, pz + 0.14), (0.09, 0.52, 0.10), mats["darkwood"], bevel=0.008)


def build_all():
    # 1. 山门客舍 (mortal_inn)
    clear_scene()
    mats = palette()
    build_pavilion_base(5.8, 3.9, mats, is_granary=False)
    save_and_export("mortal_inn")

    # 2. 粮栈 (granary_hall)
    clear_scene()
    mats = palette()
    build_pavilion_base(5.8, 3.9, mats, is_granary=True)
    save_and_export("granary_hall")

    # 3. 凡居集市 (market_stall)
    clear_scene()
    mats = palette()
    box((0, 0, 0.06), (4.3, 3.0, 0.12), mats["coping"], bevel=0.02)
    for dx in (-1.74, 1.74):
        for dy in (-1.12, 1.12):
            cyl((dx, dy, 0.18), 0.14, 0.16, mats["granite"], verts=8, bevel=0.01)
            cyl((dx, dy, 1.32), 0.09, 2.34, mats["darkwood"], verts=10, bevel=0.008)
    build_curved_roof(4.4, 3.1, 2.48, mats["roof_rust_a"], mats["roof_rust_b"], mats["gold"], mats["darkwood"], mats["darkwood"], rise=1.22, ribs=15, with_gold=False)
    # Counter + 3 brimming grain & fish baskets + hanging red market banner
    box((0, -0.58, 0.52), (3.25, 0.80, 0.76), mats["darkwood"], bevel=0.015)
    box((0, -0.58, 0.94), (3.48, 0.94, 0.10), mats["planks"], bevel=0.014)
    for idx, bx in enumerate((-0.95, 0.0, 0.95)):
        cyl((bx, -0.58, 1.14), 0.34, 0.28, mats["sack"], verts=12, bevel=0.015)
        fill = mats["fish"] if idx == 2 else mats["grain"]
        cyl((bx, -0.58, 1.28), 0.29, 0.07, fill, verts=12, bevel=0.01)
    for bx in (-1.15, 0.0, 1.15):
        box((bx, 0.85, 0.42), (0.68, 0.64, 0.58), mats["sack"], bevel=0.05)
    box((-1.92, -0.92, 1.55), (0.06, 0.36, 0.95), mats["tassel"], bevel=0.008)
    build_lantern_prop((1.62, -1.16, 2.02), mats, scale=0.78)
    ang24 = -math.radians(24)
    ny24, nz24 = math.cos(math.radians(24)), -math.sin(math.radians(24))
    box((0, -2.24, 2.22), (1.78, 0.07, 0.44), mats["darkwood"], bevel=0.01, rot=(ang24, 0, 0))
    box((0, -2.24 + ny24 * 0.022, 2.22 + nz24 * 0.022), (1.88, 0.04, 0.52), mats["gold"], bevel=0.008, rot=(ang24, 0, 0))
    for sx in (-0.64, 0.64):
        box((sx, -1.98, 2.34), (0.08, 0.48, 0.09), mats["darkwood"], bevel=0.006)
    save_and_export("market_stall")

    # 4. 木作工棚 (workshop_stall)
    clear_scene()
    mats = palette()
    box((0, 0, 0.06), (4.3, 3.0, 0.12), mats["coping"], bevel=0.02)
    for dx in (-1.74, 1.74):
        for dy in (-1.12, 1.12):
            cyl((dx, dy, 0.18), 0.14, 0.16, mats["granite"], verts=8, bevel=0.01)
            cyl((dx, dy, 1.32), 0.09, 2.34, mats["darkwood"], verts=10, bevel=0.008)
    build_curved_roof(4.4, 3.1, 2.48, mats["roof_teal_a"], mats["roof_teal_b"], mats["gold"], mats["ridge"], mats["darkwood"], rise=1.22, ribs=15, with_gold=False)
    # Heavy carpentry workbench, stacked planed cedar beams & wooden mallet
    box((0, -0.58, 0.52), (3.25, 0.82, 0.76), mats["darkwood"], bevel=0.015)
    box((0, -0.58, 0.95), (3.52, 0.96, 0.11), mats["planks"], bevel=0.014)
    for i in range(5):
        box((-0.95 + i * 0.34, -0.58, 1.12 + (i % 2) * 0.10), (0.20, 0.80, 0.13), mats["planks"], bevel=0.01)
    # Mallet & tool box on right
    box((1.05, -0.56, 1.08), (0.28, 0.14, 0.14), mats["crimson"], bevel=0.015, rot=(0, 0, 0.4))
    cyl((0.88, -0.68, 1.06), 0.028, 0.36, mats["planks"], verts=8, bevel=0.005, rot=(math.pi * 0.5, 0, 0.4))
    # Rear stacked timber logs
    for row in range(3):
        for c in range(3 - row):
            cyl((-0.8 + c * 0.36 + row * 0.18, 0.80, 0.28 + row * 0.28), 0.15, 2.2, mats["bark"], verts=10, bevel=0.01, rot=(0, math.pi * 0.5, 0))
    build_lantern_prop((1.62, -1.16, 2.02), mats, scale=0.78)
    box((0, -2.24, 2.22), (1.78, 0.07, 0.44), mats["darkwood"], bevel=0.01, rot=(ang24, 0, 0))
    box((0, -2.24 + ny24 * 0.022, 2.22 + nz24 * 0.022), (1.88, 0.04, 0.52), mats["gold"], bevel=0.008, rot=(ang24, 0, 0))
    for sx in (-0.64, 0.64):
        box((sx, -1.98, 2.34), (0.08, 0.48, 0.09), mats["darkwood"], bevel=0.006)
    save_and_export("workshop_stall")

    # 5. 山风茶棚 (tea_shelter)
    clear_scene()
    mats = palette()
    box((0, 0, 0.06), (4.2, 2.9, 0.12), mats["coping"], bevel=0.02)
    for dx in (-1.70, 1.70):
        for dy in (-1.10, 1.10):
            cyl((dx, dy, 1.28), 0.085, 2.40, mats["darkwood"], verts=10, bevel=0.008)
    build_curved_roof(4.3, 3.0, 2.46, mats["roof_tea_a"], mats["roof_tea_b"], mats["gold"], mats["darkwood"], mats["darkwood"], rise=1.18, ribs=15, with_gold=False)
    # Tea bar counter + clay brazier + cast-iron teapot + celadon teacups
    box((0, -0.56, 0.50), (3.1, 0.76, 0.72), mats["darkwood"], bevel=0.014)
    box((0, -0.56, 0.92), (3.35, 0.90, 0.10), mats["planks"], bevel=0.014)
    cyl((-0.55, -0.60, 1.08), 0.20, 0.20, mats["granite"], verts=10, bevel=0.012)
    cyl((-0.55, -0.60, 1.22), 0.14, 0.18, mats["bronze"], verts=12, bevel=0.015)
    for cx in (0.18, 0.46, 0.74):
        cyl((cx, -0.58, 1.04), 0.07, 0.11, mats["jade"], verts=10, bevel=0.008)
    # Outdoor tea table & two wooden benches on west side (Blender -X = Godot -X)
    box((-2.65, -0.35, 0.36), (1.05, 0.82, 0.64), mats["darkwood"], bevel=0.014)
    box((-2.65, -0.35, 0.72), (1.26, 0.96, 0.09), mats["planks"], bevel=0.014)
    cyl((-2.52, -0.32, 0.83), 0.07, 0.11, mats["jade"], verts=10, bevel=0.008)
    for bx in (-3.52, -1.78):
        box((bx, -0.35, 0.24), (0.48, 0.54, 0.44), mats["planks"], bevel=0.012)
    build_lantern_prop((1.55, -1.14, 2.00), mats, scale=0.78)
    box((0, -2.18, 2.20), (1.78, 0.07, 0.44), mats["darkwood"], bevel=0.01, rot=(ang24, 0, 0))
    box((0, -2.18 + ny24 * 0.022, 2.20 + nz24 * 0.022), (1.88, 0.04, 0.52), mats["gold"], bevel=0.008, rot=(ang24, 0, 0))
    for sx in (-0.64, 0.64):
        box((sx, -1.92, 2.32), (0.08, 0.48, 0.09), mats["darkwood"], bevel=0.006)
    save_and_export("tea_shelter")

    # 6. 山门驿牌 (errands_board)
    clear_scene()
    mats = palette()
    for sx in (-0.72, 0.72):
        box((sx, 0, 0.10), (0.30, 0.30, 0.20), mats["granite"], bevel=0.015)
        box((sx, 0, 0.98), (0.13, 0.14, 1.66), mats["crimson"], bevel=0.01)
    box((0, 0, 1.24), (1.58, 0.12, 0.84), mats["planks"], bevel=0.012)
    box((0, 0, 1.24), (1.66, 0.09, 0.92), mats["darkwood"], bevel=0.01)
    for ox in (-0.44, 0.0, 0.44):
        box((ox, -0.075, 1.22), (0.32, 0.02, 0.52), mats["parchment"], bevel=0.004)
        cyl((ox, -0.09, 1.43), 0.032, 0.018, mats["tassel"], verts=8, bevel=0.0, rot=(math.pi * 0.5, 0, 0))
    build_curved_roof(2.05, 0.95, 1.72, mats["roof_teal_a"], mats["roof_teal_b"], mats["gold"], mats["ridge"], mats["darkwood"], rise=0.42, ribs=9, with_gold=True)
    # Delivery parcels bundled on wooden pallet in front
    box((0.46, -0.44, 0.06), (0.78, 0.62, 0.08), mats["darkwood"], bevel=0.008)
    box((0.44, -0.44, 0.30), (0.56, 0.46, 0.40), mats["sack"], bevel=0.03)
    box((0.44, -0.44, 0.30), (0.59, 0.06, 0.43), mats["crimson"], bevel=0.005)
    box((0.44, -0.44, 0.30), (0.06, 0.49, 0.43), mats["crimson"], bevel=0.005)
    # Side hanging post lantern
    box((1.05, 0, 1.02), (0.10, 0.10, 2.04), mats["darkwood"], bevel=0.008)
    box((1.16, 0, 1.98), (0.38, 0.09, 0.09), mats["darkwood"], bevel=0.008)
    build_lantern_prop((1.28, 0, 1.66), mats, scale=0.68)
    ang12 = -math.radians(12)
    ny12, nz12 = math.cos(math.radians(12)), -math.sin(math.radians(12))
    box((0, -0.78, 1.56), (1.28, 0.06, 0.34), mats["darkwood"], bevel=0.008, rot=(ang12, 0, 0))
    box((0, -0.78 + ny12 * 0.018, 1.56 + nz12 * 0.018), (1.36, 0.04, 0.40), mats["gold"], bevel=0.006, rot=(ang12, 0, 0))
    for sx in (-0.46, 0.46):
        box((sx, -0.58, 1.64), (0.07, 0.38, 0.07), mats["darkwood"], bevel=0.005)
    save_and_export("errands_board")

    # 7. 青石拱桥 (stone_bridge)
    clear_scene()
    mats = palette()
    # Gently arched bridge span along Blender Y (length 4.8m, width 5.2m)
    segs = 9
    for i in range(segs):
        t0 = -1.0 + 2.0 * i / segs
        t1 = -1.0 + 2.0 * (i + 1) / segs
        tm = (t0 + t1) * 0.5
        arch_z = 0.24 * (1.0 - tm * tm)
        slope = -0.24 * 2.0 * tm * (2.0 / 4.8)
        pitch = math.atan(slope)
        box((0, tm * 2.35, arch_z - 0.06), (5.2, 4.8 / segs + 0.08, 0.26), mats["coping"], bevel=0.015, rot=(pitch, 0, 0))
        # Carved side stone parapets following the arch
        for sx in (-2.44, 2.44):
            box((sx, tm * 2.35, arch_z + 0.32), (0.24, 4.8 / segs + 0.06, 0.50), mats["granite"], bevel=0.014, rot=(pitch, 0, 0))
            box((sx, tm * 2.35, arch_z + 0.60), (0.30, 4.8 / segs + 0.06, 0.08), mats["coping"], bevel=0.012, rot=(pitch, 0, 0))
    # 6 Carved bridge corner & mid posts with brass lotus-bud finials (望柱)
    for sx in (-2.44, 2.44):
        for py in (-2.20, 0.0, 2.20):
            tm = py / 2.35
            az = 0.24 * (1.0 - tm * tm)
            box((sx, py, az + 0.46), (0.36, 0.36, 0.94), mats["coping"], bevel=0.02)
            box((sx, py, az + 0.98), (0.42, 0.42, 0.10), mats["granite"], bevel=0.014)
            cyl((sx, py, az + 1.12), 0.12, 0.20, mats["gold"], verts=8, bevel=0.015)
    # Stone under-arch abutments dipping into water
    for sy in (-1.95, 1.95):
        box((0, sy, -0.35), (5.35, 0.85, 0.72), mats["granite"], bevel=0.025)
    save_and_export("stone_bridge")

    # 8. 照灵镜 (spirit_mirror) — upgraded with shared material names & batching
    clear_scene()
    mats = palette()
    cyl((0, 0, 0.10), 1.85, 0.20, mats["granite"], verts=8, bevel=0.02)
    cyl((0, 0, 0.27), 1.48, 0.16, mats["coping"], verts=8, bevel=0.018)
    torus((0, 0, 0.355), 1.24, 0.025, mats["gold"])
    box((0, 0, 0.46), (1.52, 0.78, 0.22), mats["darkwood"], bevel=0.02)
    box((0, 0, 0.72), (1.16, 0.58, 0.34), mats["darkwood"], bevel=0.02)
    box((0, 0, 0.72), (1.20, 0.62, 0.07), mats["gold"], bevel=0.01)
    box((0, 0, 0.96), (1.44, 0.70, 0.16), mats["darkwood"], bevel=0.02)
    for sx in (-1.0, 1.0):
        px = sx * 0.82
        box((px, 0, 1.82), (0.16, 0.20, 1.62), mats["darkwood"], bevel=0.016)
        box((px, 0, 2.52), (0.20, 0.24, 0.12), mats["gold"], bevel=0.01)
        box((px, 0, 1.12), (0.20, 0.24, 0.12), mats["gold"], bevel=0.01)
        box((px + sx * 0.20, 0, 2.52), (0.30, 0.14, 0.16), mats["darkwood"], bevel=0.016, rot=(0, sx * 0.35, 0))
    box((0, 0, 2.68), (2.06, 0.26, 0.18), mats["darkwood"], bevel=0.02)
    box((0, 0, 2.82), (1.58, 0.18, 0.14), mats["gold"], bevel=0.015)
    cyl((0, 0, 3.00), 0.12, 0.22, mats["mirror"], verts=10, bevel=0.015)
    mz = 1.84
    torus((0, 0, mz), 0.66, 0.072, mats["bronze"], rot=(math.pi * 0.5, 0, 0))
    torus((0, 0, mz), 0.59, 0.030, mats["gold"], rot=(math.pi * 0.5, 0, 0))
    cyl((0, 0.04, mz), 0.62, 0.06, mats["bronze"], verts=24, bevel=0.008, rot=(math.pi * 0.5, 0, 0))
    cyl((0, -0.02, mz), 0.57, 0.04, mats["mirror"], verts=24, bevel=0.008, rot=(math.pi * 0.5, 0, 0))
    for i in range(4):
        ang = math.pi * 0.25 + i * math.pi * 0.5
        bx, by = math.cos(ang) * 1.48, math.sin(ang) * 1.48
        cyl((bx, by, 0.32), 0.16, 0.28, mats["granite"], verts=8, bevel=0.012)
        cyl((bx, by, 0.54), 0.19, 0.22, mats["bronze"], verts=10, bevel=0.015)
        torus((bx, by, 0.65), 0.18, 0.026, mats["gold"], segs=18, minor_segs=6)
        cyl((bx, by, 0.63), 0.12, 0.04, mats["ember"], verts=8, bevel=0.0)
    save_and_export("spirit_mirror")

    # 9 & 10. Sculpted Chinese Scholar Pine (迎客松 & 覆雪青松)
    for stem, snowy in [("scholar_pine", False), ("snow_pine", True)]:
        clear_scene()
        mats = palette()
        # Curved gnarled trunk + 3 reaching limbs built from tapered tubular bmesh
        trunk_bm = bmesh.new()
        trunk_pts = [Vector((0, 0, 0)), Vector((0.06, 0.04, 0.85)), Vector((-0.05, 0.02, 1.75)), Vector((0.08, -0.04, 2.55)), Vector((0.02, -0.05, 3.25))]
        add_curved_tube(trunk_bm, trunk_pts, 0.19, sides=7)
        for limb in [
            [Vector((0.02, 0.02, 1.45)), Vector((0.55, 0.08, 1.62)), Vector((0.98, 0.12, 1.74))],
            [Vector((-0.03, 0.02, 1.85)), Vector((-0.48, 0.05, 2.02)), Vector((-0.82, 0.06, 2.12))],
            [Vector((0.04, -0.02, 2.38)), Vector((0.36, -0.10, 2.54)), Vector((0.62, -0.14, 2.64))],
        ]:
            add_curved_tube(trunk_bm, limb, 0.085, sides=6)
        bmesh.ops.recalc_face_normals(trunk_bm, faces=trunk_bm.faces)
        tm = bpy.data.meshes.new("PineTrunk")
        trunk_bm.to_mesh(tm)
        trunk_bm.free()
        to = bpy.data.objects.new("PineTrunk", tm)
        bpy.context.collection.objects.link(to)
        to.data.materials.append(mats["bark"])
        smooth(to)

        top_mat = mats["snow"] if snowy else mats["pine_top"]
        pads = [
            (0.96, 0.12, 1.78, 1.02),
            (-0.80, 0.06, 2.16, 1.12),
            (0.38, 0.65, 2.04, 0.68),
            (0.60, -0.14, 2.66, 0.98),
            (-0.42, -0.60, 2.56, 0.68),
            (-0.24, 0.04, 3.06, 0.92),
            (0.04, -0.10, 3.58, 0.66),
        ]
        for idx, (px, py, pz, rad) in enumerate(pads):
            bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=1.0, location=(px, py, pz))
            o1 = bpy.context.active_object
            o1.scale = (rad, rad * 0.78, 0.36)
            o1.rotation_euler = (0, 0, idx * 0.8)
            bpy.ops.object.transform_apply(scale=True)
            o1.data.materials.append(mats["pine_dark"])

            bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=1.0, location=(px - 0.04, py, pz + 0.19))
            o2 = bpy.context.active_object
            o2.scale = (rad * 0.84, rad * 0.66, 0.20)
            o2.rotation_euler = (0, 0, idx * 0.8)
            bpy.ops.object.transform_apply(scale=True)
            o2.data.materials.append(top_mat)
        save_and_export(stem)

    # 11. 凡居纸灯柱 (village_lantern)
    clear_scene()
    mats = palette()
    box((0, 0, 0.12), (0.36, 0.36, 0.24), mats["granite"], bevel=0.02)
    box((0, 0, 1.24), (0.12, 0.12, 2.08), mats["darkwood"], bevel=0.01)
    box((-0.16, 0, 2.26), (0.52, 0.10, 0.10), mats["darkwood"], bevel=0.01)
    build_lantern_prop((-0.34, 0, 1.94), mats, scale=0.86)
    save_and_export("village_lantern")


if __name__ == "__main__":
    build_all()
