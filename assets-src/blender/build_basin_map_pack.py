"""
Blender 4.5.17 LTS Mortal Basin Grand Map Pack Builder
for 《尘仙纪》 凡人界盆地总图（一城·一港·一湖·一田园·双瀑奇观）:
  1.  city_wall_segment.glb  (古城墙段 · 12m 带垛口与马道)
  2.  city_corner_tower.glb  (古城角楼/护翼敌楼 · 敦台+飞檐楼阁)
  3.  city_south_gate.glb    (宏伟南城门楼 · 宽8.4m可穿行拱门+重檐城楼)
  4.  grand_pagoda.glb       (城北五层八角宝塔 · 19m 制高点)
  5.  city_mansion.glb       (城内重檐大宅院 · 丰富四大坊区层次)
  6.  city_inner_gate.glb    (城内坊门/仪门牌楼)
  7.  tall_sailboat.glb      (高桅中式帆船 · 半岛商港地标)
  8.  long_stone_bridge.glb  (港南长石桥 · 13m 跨度石栏长拱桥)
  9.  blossom_tree.glb       (盛开粉花桃树)
  10. maple_tree.glb         (悬崖红叶枫树)
  11. bamboo_cluster.glb     (成簇翠竹林)
  12. natural_rock_arch.glb  (东北天生巨石拱门)
  13. basin_cliff_peak.glb   (盆地青灰奇峰岩块)
  14. lotus_cluster.glb      (江湾荷叶睡莲簇)
"""

import math
import os
import random
import bpy
import bmesh
from mathutils import Vector, Matrix

BLEND_DIR = "/home/ryan/workspace/chenxian-ji/assets-src/blender"
GLB_DIR = "/home/ryan/workspace/chenxian-ji/src/ChenxianJi.Client/assets/models"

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
        "granite": make_mat("Mat_StoneCarved", (0.42, 0.46, 0.48), roughness=0.84),
        "city_stone": make_mat("Mat_CityStone", (0.52, 0.54, 0.54), roughness=0.86),
        "city_crenel": make_mat("Mat_CityCrenel", (0.64, 0.65, 0.63), roughness=0.82),
        "coping": make_mat("Mat_StoneCoping", (0.76, 0.78, 0.74), roughness=0.76),
        "planks": make_mat("Mat_WoodTimber", (0.56, 0.41, 0.28), roughness=0.78),
        "crimson": make_mat("Mat_WoodCrimson", (0.48, 0.17, 0.13), roughness=0.56, coat=0.16),
        "darkwood": make_mat("Mat_DarkWood", (0.24, 0.15, 0.11), roughness=0.68),
        "plaster": make_mat("Mat_PlasterWall", (0.89, 0.86, 0.79), roughness=0.88),
        "roof_slate_a": make_mat("Mat_RoofSlateA", (0.24, 0.29, 0.34), roughness=0.56, metallic=0.05),
        "roof_slate_b": make_mat("Mat_RoofSlateB", (0.30, 0.36, 0.42), roughness=0.58, metallic=0.05),
        "roof_teal_a": make_mat("Mat_RoofTealA", (0.15, 0.34, 0.38), roughness=0.44, metallic=0.08, coat=0.28),
        "roof_teal_b": make_mat("Mat_RoofTealB", (0.19, 0.41, 0.44), roughness=0.46, metallic=0.08, coat=0.26),
        "ridge": make_mat("Mat_RidgeSlate", (0.16, 0.24, 0.28), roughness=0.50, metallic=0.12),
        "gold": make_mat("Mat_Gold", (0.88, 0.72, 0.34), roughness=0.30, metallic=0.76),
        "paper": make_mat("Mat_PaperGlow", (1.0, 0.88, 0.60), roughness=0.55, emission=(1.0, 0.80, 0.45), emission_strength=1.1),
        "red_lantern": make_mat("Mat_RedLantern", (0.96, 0.28, 0.16), roughness=0.36, emission=(0.98, 0.30, 0.12), emission_strength=2.0),
        "tassel": make_mat("Mat_CrimsonFabric", (0.74, 0.18, 0.15), roughness=0.78),
        "sail": make_mat("Mat_SailCream", (0.92, 0.86, 0.72), roughness=0.88),
        "bark": make_mat("Mat_PineBark", (0.34, 0.24, 0.17), roughness=0.92),
        "blossom_light": make_mat("Mat_BlossomPink", (0.98, 0.66, 0.77), roughness=0.80),
        "blossom_deep": make_mat("Mat_BlossomDeep", (0.90, 0.44, 0.60), roughness=0.82),
        "maple_red": make_mat("Mat_MapleRed", (0.82, 0.20, 0.14), roughness=0.80),
        "maple_orange": make_mat("Mat_MapleOrange", (0.92, 0.38, 0.14), roughness=0.80),
        "bamboo_culm": make_mat("Mat_BambooCulm", (0.34, 0.56, 0.24), roughness=0.55),
        "bamboo_leaf": make_mat("Mat_BambooLeaf", (0.24, 0.48, 0.20), roughness=0.78),
        "cliff_rock": make_mat("Mat_CliffRock", (0.44, 0.47, 0.49), roughness=0.92),
        "cliff_moss": make_mat("Mat_CliffMoss", (0.28, 0.44, 0.22), roughness=0.88),
        "lotus_leaf": make_mat("Mat_LotusLeaf", (0.22, 0.48, 0.24), roughness=0.62),
        "lotus_petal": make_mat("Mat_LotusPetal", (0.98, 0.72, 0.80), roughness=0.55),
    }


def add_bevel(obj, width=0.018, segments=1):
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


def box(loc, size, mat, bevel=0.016, rot=(0.0, 0.0, 0.0), name="Box"):
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=loc, rotation=rot)
    o = bpy.context.active_object
    o.name = name
    o.scale = size
    bpy.ops.object.transform_apply(scale=True)
    o.data.materials.append(mat)
    add_bevel(o, bevel, segments=1)
    return o


def cyl(loc, r, h, mat, verts=12, bevel=0.010, rot=(0.0, 0.0, 0.0), name="Cyl"):
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=r, depth=h, location=loc, rotation=rot)
    o = bpy.context.active_object
    o.name = name
    o.data.materials.append(mat)
    add_bevel(o, bevel, segments=1)
    smooth(o)
    return o


def cone(loc, r1, r2, h, mat, verts=10, rot=(0.0, 0.0, 0.0), name="Cone"):
    bpy.ops.mesh.primitive_cone_add(vertices=verts, radius1=r1, radius2=r2, depth=h, location=loc, rotation=rot)
    o = bpy.context.active_object
    o.name = name
    o.data.materials.append(mat)
    smooth(o)
    return o


def icosphere(loc, radius, mat, subdiv=2, scale=(1.0, 1.0, 1.0), jitter=0.0, seed=1, name="Ico"):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=subdiv, radius=radius, location=loc)
    o = bpy.context.active_object
    o.name = name
    o.scale = scale
    bpy.ops.object.transform_apply(scale=True)
    if jitter > 0:
        rng = random.Random(seed)
        bm = bmesh.new()
        bm.from_mesh(o.data)
        for v in bm.verts:
            d = 1.0 + rng.uniform(-jitter, jitter)
            v.co = v.co * d
        bm.to_mesh(o.data)
        bm.free()
    o.data.materials.append(mat)
    smooth(o)
    return o


def apply_box_uvs_and_merge():
    mesh_objs = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    bpy.ops.object.select_all(action="DESELECT")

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

    for o in list(bpy.context.scene.objects):
        if o.type == "EMPTY":
            bpy.data.objects.remove(o, do_unlink=True)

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

        bm = bmesh.new()
        bm.from_mesh(merged.data)
        uv_layer = bm.loops.layers.uv.verify()
        scale = 0.55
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


def build_curved_roof(
    width, depth, eaves_z, mat_a, mat_b, mat_gold, mat_ridge, mat_timber,
    rise=1.45, center_x=0.0, center_y=0.0, lift_corner=0.30, with_gold=False
):
    def roof_pt(u, t, side, lift=0.0):
        x = center_x + u * width * (0.58 - 0.09 * t)
        y = center_y + side * depth * 0.62 * (1.0 - t)
        z = eaves_z + rise * (t ** 1.45) + lift_corner * (abs(u) ** 4.5) * (1.0 - t) + lift
        return Vector((x, y, z))

    bm = bmesh.new()
    u_steps, t_steps = 12, 5
    for side in (-1.0, 1.0):
        grid = [[bm.verts.new(roof_pt(-1.0 + 2.0 * c / u_steps, r / t_steps, side, -0.04)) for c in range(u_steps + 1)] for r in range(t_steps + 1)]
        for r in range(t_steps):
            for c in range(u_steps):
                v0, v1, v2, v3 = grid[r][c], grid[r][c + 1], grid[r + 1][c + 1], grid[r + 1][c]
                bm.faces.new((v0, v1, v2, v3) if side < 0 else (v1, v0, v3, v2))
    # Gable triangles
    for u_end in (-1.0, 1.0):
        v_l = bm.verts.new(roof_pt(u_end, 0.0, -1.0, -0.05))
        v_r = bm.verts.new(roof_pt(u_end, 0.0, 1.0, -0.05))
        v_t = bm.verts.new(roof_pt(u_end, 1.0, 0.0, -0.05))
        bm.faces.new((v_l, v_r, v_t) if u_end > 0 else (v_r, v_l, v_t))

    mesh = bpy.data.meshes.new("RoofMesh")
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new("CurvedRoof", mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(mat_a)
    smooth(obj)

    # Ridge beam & upturned end finials
    ridge_len = width * 0.98
    box((center_x, center_y, eaves_z + rise + 0.08), (ridge_len, 0.22, 0.24), mat_ridge, bevel=0.02)
    for sx in (-1.0, 1.0):
        box((center_x + sx * ridge_len * 0.49, center_y, eaves_z + rise + 0.24), (0.24, 0.24, 0.34), mat_gold if with_gold else mat_ridge, bevel=0.02)
    # Eave fascia beams
    for sy in (-1.0, 1.0):
        box((center_x, center_y + sy * depth * 0.58, eaves_z - 0.06), (width * 1.12, 0.14, 0.14), mat_timber, bevel=0.01)


def build_octagonal_roof(radius, eaves_z, rise, mat_roof, mat_ridge, mat_gold, lift=0.35, sides=8):
    bm = bmesh.new()
    rings = []
    r_steps = 5
    for i in range(r_steps + 1):
        t = i / r_steps
        rad = radius * (1.0 - 0.88 * t)
        z = eaves_z + rise * (t ** 1.4) + lift * ((1.0 - t) ** 3.2) * 0.25
        ring = []
        for s in range(sides):
            ang = (s + 0.5) * (2.0 * math.pi / sides)
            corner_lift = lift * ((1.0 - t) ** 2.6)
            ring.append(bm.verts.new(Vector((math.cos(ang) * rad, math.sin(ang) * rad, z + corner_lift * 0.4))))
        rings.append(ring)

    for i in range(r_steps):
        for s in range(sides):
            ns = (s + 1) % sides
            bm.faces.new((rings[i][s], rings[i][ns], rings[i + 1][ns], rings[i + 1][s]))
    # Top cap
    top_center = bm.verts.new(Vector((0, 0, eaves_z + rise + 0.08)))
    for s in range(sides):
        ns = (s + 1) % sides
        bm.faces.new((rings[-1][s], rings[-1][ns], top_center))

    mesh = bpy.data.meshes.new("OctRoof")
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new("OctRoof", mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(mat_roof)
    smooth(obj)

    # Hip ridges along corners
    for s in range(sides):
        ang = (s + 0.5) * (2.0 * math.pi / sides)
        ex = math.cos(ang) * radius * 0.96
        ey = math.sin(ang) * radius * 0.96
        box((ex, ey, eaves_z + lift * 0.35), (0.18, 0.18, 0.22), mat_gold, bevel=0.02, rot=(0, 0, ang))


def build_lantern(loc, mats, scale=1.0):
    x, y, z = loc
    cyl((x, y, z + 0.20 * scale), 0.02 * scale, 0.22 * scale, mats["darkwood"], verts=6, bevel=0)
    cyl((x, y, z), 0.15 * scale, 0.28 * scale, mats["red_lantern"], verts=10, bevel=0.02 * scale)
    cyl((x, y, z - 0.15 * scale), 0.10 * scale, 0.04 * scale, mats["gold"], verts=8, bevel=0.004)


def build_all():
    # =========================================================================
    # 1. 古城墙段 (city_wall_segment) — 12m long x 4.6m tall x 2.4m thick
    # =========================================================================
    clear_scene()
    mats = palette()
    L, H, T = 12.0, 4.4, 2.4
    # Stepped fortress base + main stone curtain wall
    box((0, 0, 0.45), (L, T + 0.55, 0.90), mats["granite"], bevel=0.03)
    box((0, 0, 2.45), (L, T, 3.60), mats["city_stone"], bevel=0.025)
    # Stone walkway coping on top
    box((0, 0, H - 0.05), (L + 0.04, T + 0.26, 0.24), mats["coping"], bevel=0.02)
    # Outer crenellations (垛口) along -Y (front) and inner parapet along +Y
    for i in range(6):
        cx = -L * 0.5 + 1.0 + i * 2.0
        box((cx, -T * 0.5 - 0.02, H + 0.45), (1.15, 0.34, 0.82), mats["city_crenel"], bevel=0.02)
    box((0, T * 0.5 - 0.12, H + 0.36), (L, 0.28, 0.65), mats["city_crenel"], bevel=0.02)
    # Vertical stone buttresses
    for bx in (-4.0, 0.0, 4.0):
        box((bx, -T * 0.5 - 0.12, 2.0), (0.65, 0.30, 3.8), mats["granite"], bevel=0.02)
    save_and_export("city_wall_segment")

    # =========================================================================
    # 2. 古城角楼 / 护翼敌楼 (city_corner_tower) — 5.8x5.8m Bastion + 2-tier Watchtower
    # =========================================================================
    clear_scene()
    mats = palette()
    S, BH = 5.6, 4.8
    # Heavy stone bastion
    box((0, 0, 0.6), (S + 0.7, S + 0.7, 1.2), mats["granite"], bevel=0.03)
    box((0, 0, 2.7), (S, S, 3.8), mats["city_stone"], bevel=0.03)
    box((0, 0, BH - 0.05), (S + 0.36, S + 0.36, 0.28), mats["coping"], bevel=0.02)
    # Bastion corner merlons
    for sx in (-1, 1):
        for sy in (-1, 1):
            box((sx * (S * 0.5 + 0.02), sy * (S * 0.5 + 0.02), BH + 0.38), (0.9, 0.9, 0.65), mats["city_crenel"], bevel=0.02)
    # Watchtower 1st floor (crimson columns + plaster core + glowing windows)
    box((0, 0, BH + 1.35), (3.8, 3.8, 2.5), mats["plaster"], bevel=0.015)
    for px in (-2.05, 0.0, 2.05):
        for py in (-2.05, 2.05):
            cyl((px, py, BH + 1.35), 0.11, 2.55, mats["crimson"], verts=10)
    for py in (0.0,):
        for px in (-2.05, 2.05):
            cyl((px, py, BH + 1.35), 0.11, 2.55, mats["crimson"], verts=10)
    for sy in (-1.92, 1.92):
        box((0, sy, BH + 1.45), (1.8, 0.10, 1.15), mats["paper"], bevel=0.01)
    for sx in (-1.92, 1.92):
        box((sx, 0, BH + 1.45), (0.10, 1.8, 1.15), mats["paper"], bevel=0.01)
    # Lower eave roof
    build_curved_roof(4.9, 4.9, BH + 2.65, mats["roof_slate_a"], mats["roof_slate_b"], mats["gold"], mats["ridge"], mats["darkwood"], rise=1.05, lift_corner=0.35)
    # Upper lookout floor + sweeping top roof
    box((0, 0, BH + 4.05), (2.7, 2.7, 1.5), mats["crimson"], bevel=0.015)
    box((0, -1.38, BH + 4.10), (1.3, 0.08, 0.85), mats["paper"], bevel=0.01)
    box((0, 1.38, BH + 4.10), (1.3, 0.08, 0.85), mats["paper"], bevel=0.01)
    build_curved_roof(3.6, 3.6, BH + 4.82, mats["roof_slate_a"], mats["roof_slate_b"], mats["gold"], mats["ridge"], mats["darkwood"], rise=1.25, lift_corner=0.38, with_gold=True)
    for sx in (-1.9, 1.9):
        build_lantern((sx, -2.25, BH + 2.15), mats, scale=0.9)
    save_and_export("city_corner_tower")

    # =========================================================================
    # 3. 宏伟南城门楼 (city_south_gate) — 15m wide, CLEAR 8.4m central gateway opening!
    # =========================================================================
    clear_scene()
    mats = palette()
    BH = 5.2
    # Left & Right heavy stone gate piers (inner clear span X in [-4.2, +4.2], total width 15.6m)
    for sx in (-1.0, 1.0):
        box((sx * 6.0, 0, 0.6), (4.0, 4.4, 1.2), mats["granite"], bevel=0.03)
        box((sx * 6.0, 0, 2.9), (3.6, 3.9, 4.2), mats["city_stone"], bevel=0.03)
    # Stone bridge deck & arch lintel spanning OVER the 8.4m gateway (bottom clearance Z = 3.9m!)
    box((0, 0, 4.65), (9.2, 3.9, 1.25), mats["city_stone"], bevel=0.03)
    # Archway decorative stone voussoirs framing top corners
    for sx in (-1.0, 1.0):
        box((sx * 3.85, -1.92, 3.65), (0.85, 0.25, 0.85), mats["coping"], bevel=0.02, rot=(0, sx * 0.45, 0))
        box((sx * 3.85, 1.92, 3.65), (0.85, 0.25, 0.85), mats["coping"], bevel=0.02, rot=(0, sx * 0.45, 0))
    # Top fortress terrace coping + battlements
    box((0, 0, BH + 0.08), (16.0, 4.4, 0.30), mats["coping"], bevel=0.02)
    for i in range(8):
        cx = -7.0 + i * 2.0
        box((cx, -2.05, BH + 0.56), (1.15, 0.32, 0.72), mats["city_crenel"], bevel=0.02)
    # Grand Two-Tier Gate Tower above the arch (Z >= 5.3)
    W1, D1 = 10.2, 3.4
    box((0, 0, BH + 1.65), (W1 - 0.8, D1 - 0.5, 2.7), mats["plaster"], bevel=0.015)
    for px in (-4.8, -2.4, 0.0, 2.4, 4.8):
        for py in (-1.65, 1.65):
            cyl((px, py, BH + 1.65), 0.13, 2.75, mats["crimson"], verts=10)
    for wx in (-3.2, 0.0, 3.2):
        box((wx, -1.48, BH + 1.75), (1.5, 0.10, 1.25), mats["paper"], bevel=0.01)
        box((wx, 1.48, BH + 1.75), (1.5, 0.10, 1.25), mats["paper"], bevel=0.01)
    # Lower grand eave
    build_curved_roof(11.6, 4.6, BH + 3.05, mats["roof_slate_a"], mats["roof_slate_b"], mats["gold"], mats["ridge"], mats["darkwood"], rise=1.20, lift_corner=0.40)
    # Upper gallery hall + grand hip-and-gable roof
    box((0, 0, BH + 4.75), (7.2, 2.5, 1.85), mats["crimson"], bevel=0.015)
    for wx in (-2.0, 0.0, 2.0):
        box((wx, -1.28, BH + 4.80), (1.2, 0.08, 0.95), mats["paper"], bevel=0.01)
    build_curved_roof(8.8, 3.8, BH + 5.70, mats["roof_slate_a"], mats["roof_slate_b"], mats["gold"], mats["ridge"], mats["darkwood"], rise=1.65, lift_corner=0.46, with_gold=True)
    # Imperial plaque above gateway & hanging lanterns
    box((0, -2.18, BH + 3.20), (2.6, 0.16, 0.85), mats["darkwood"], bevel=0.02)
    box((0, -2.22, BH + 3.20), (2.3, 0.10, 0.65), mats["gold"], bevel=0.01)
    for lx in (-4.5, -2.2, 2.2, 4.5):
        build_lantern((lx, -1.95, BH + 2.45), mats, scale=1.0)
    save_and_export("city_south_gate")

    # =========================================================================
    # 4. 城北五层八角宝塔 (grand_pagoda) — 19.5m majestic focal tower
    # =========================================================================
    clear_scene()
    mats = palette()
    # 2-tier carved octagonal stone plinth + front steps
    cyl((0, 0, 0.45), 4.4, 0.90, mats["granite"], verts=8, bevel=0.04)
    cyl((0, 0, 1.05), 3.9, 0.36, mats["coping"], verts=8, bevel=0.03)
    box((0, -4.3, 0.45), (2.4, 1.2, 0.85), mats["coping"], bevel=0.02)
    # 5 tapering octagonal stories
    cur_z = 1.22
    stories = [
        (3.15, 2.75, 4.65, 1.10),
        (2.65, 2.40, 4.05, 1.00),
        (2.20, 2.15, 3.50, 0.92),
        (1.78, 1.90, 2.95, 0.85),
        (1.40, 1.70, 2.45, 1.25),
    ]
    for idx, (body_r, h, roof_r, rise) in enumerate(stories):
        # Plaster & crimson octagonal core
        cyl((0, 0, cur_z + h * 0.5), body_r, h, mats["plaster"] if idx % 2 == 0 else mats["crimson"], verts=8, bevel=0.02)
        # 8 corner crimson columns
        for s in range(8):
            ang = (s + 0.5) * (2.0 * math.pi / 8)
            px = math.cos(ang) * (body_r + 0.14)
            py = math.sin(ang) * (body_r + 0.14)
            cyl((px, py, cur_z + h * 0.5), 0.10, h, mats["crimson"], verts=8, bevel=0.005)
        # Glowing windows on 4 cardinal faces
        for ang_deg in (0, 90, 180, 270):
            ang = math.radians(ang_deg)
            wx = math.cos(ang) * (body_r * 0.95)
            wy = math.sin(ang) * (body_r * 0.95)
            box((wx, wy, cur_z + h * 0.52), (0.14, body_r * 0.52, h * 0.48), mats["paper"], bevel=0.01, rot=(0, 0, ang))
        # Sweeping octagonal eave roof
        roof_mat = mats["roof_teal_a"] if idx % 2 == 0 else mats["roof_slate_a"]
        build_octagonal_roof(roof_r, cur_z + h, rise, roof_mat, mats["ridge"], mats["gold"], lift=0.38)
        cur_z += h + rise * 0.62

    # Golden Pagoda Spire Finial (宝刹)
    cyl((0, 0, cur_z + 0.75), 0.42, 0.45, mats["gold"], verts=12)
    cone((0, 0, cur_z + 2.15), 0.24, 0.03, 2.55, mats["gold"], verts=12)
    icosphere((0, 0, cur_z + 1.45), 0.30, mats["gold"], subdiv=2)
    save_and_export("grand_pagoda")

    # =========================================================================
    # 5. 城内重檐大宅院 (city_mansion) — Grand 2-story Courtyard Residence
    # =========================================================================
    clear_scene()
    mats = palette()
    W, D = 6.8, 4.4
    box((0, 0, 0.22), (W + 0.8, D + 0.9, 0.44), mats["granite"], bevel=0.025)
    box((0, 0, 0.48), (W + 0.86, D + 0.96, 0.08), mats["coping"], bevel=0.015)
    box((0, -D * 0.5 - 0.55, 0.18), (2.2, 0.65, 0.36), mats["coping"], bevel=0.015)
    # 1st floor walls + veranda columns
    box((0, 0.2, 1.80), (W - 0.5, D - 0.8, 2.60), mats["plaster"], bevel=0.015)
    for px in (-3.1, -1.1, 1.1, 3.1):
        cyl((px, -2.05, 1.80), 0.11, 2.60, mats["crimson"], verts=10)
    box((0, -1.62, 1.45), (1.5, 0.12, 2.0), mats["darkwood"], bevel=0.01)
    for wx in (-2.0, 2.0):
        box((wx, -1.62, 1.85), (1.25, 0.10, 1.05), mats["paper"], bevel=0.01)
    build_curved_roof(W + 0.9, D + 1.1, 3.12, mats["roof_slate_a"], mats["roof_slate_b"], mats["gold"], mats["ridge"], mats["darkwood"], rise=1.05, lift_corner=0.30)
    # 2nd floor + wooden gallery railing
    box((0, 0.1, 4.65), (W - 1.7, D - 1.3, 1.95), mats["plaster"], bevel=0.015)
    box((0, -1.60, 4.15), (W - 1.3, 0.10, 0.72), mats["darkwood"], bevel=0.01)
    for wx in (-1.45, 0.0, 1.45):
        box((wx, -1.46, 4.75), (1.05, 0.10, 0.92), mats["paper"], bevel=0.01)
    build_curved_roof(W - 0.6, D - 0.2, 5.62, mats["roof_slate_a"], mats["roof_slate_b"], mats["gold"], mats["ridge"], mats["darkwood"], rise=1.45, lift_corner=0.36, with_gold=True)
    build_lantern((-2.1, -2.25, 2.55), mats, scale=0.88)
    build_lantern((2.1, -2.25, 2.55), mats, scale=0.88)
    save_and_export("city_mansion")

    # =========================================================================
    # 6. 城内坊门/仪门 (city_inner_gate) — 4-Pillar Grand Street Archway (6.4m clear span)
    # =========================================================================
    clear_scene()
    mats = palette()
    for px, h in ((-3.5, 4.6), (-5.2, 3.6), (3.5, 4.6), (5.2, 3.6)):
        box((px, 0, 0.35), (0.72, 0.72, 0.70), mats["granite"], bevel=0.02)
        cyl((px, 0, h * 0.5 + 0.35), 0.16, h, mats["crimson"], verts=10)
    # Cross lintels (clear below Z = 3.9m)
    box((0, 0, 4.25), (7.6, 0.32, 0.42), mats["crimson"], bevel=0.015)
    box((0, 0, 4.78), (7.4, 0.24, 0.32), mats["gold"], bevel=0.01)
    for sx in (-1.0, 1.0):
        box((sx * 4.35, 0, 3.55), (1.9, 0.28, 0.34), mats["crimson"], bevel=0.015)
        build_curved_roof(2.5, 1.45, 3.92, mats["roof_teal_a"], mats["roof_teal_b"], mats["gold"], mats["ridge"], mats["darkwood"], rise=0.72, center_x=sx * 4.35, lift_corner=0.22)
    build_curved_roof(7.8, 1.85, 5.05, mats["roof_teal_a"], mats["roof_teal_b"], mats["gold"], mats["ridge"], mats["darkwood"], rise=1.08, lift_corner=0.30, with_gold=True)
    build_lantern((-2.6, -0.35, 3.72), mats, scale=0.85)
    build_lantern((2.6, -0.35, 3.72), mats, scale=0.85)
    save_and_export("city_inner_gate")

    # =========================================================================
    # 7. 高桅中式帆船 (tall_sailboat) — 8.8m Chinese Junk with Ribbed Lug-Sails
    # =========================================================================
    clear_scene()
    mats = palette()
    # Curved wooden hull
    box((0, 0, 0.55), (2.4, 7.6, 1.10), mats["darkwood"], bevel=0.28)
    box((0, 0, 1.02), (2.25, 7.2, 0.22), mats["planks"], bevel=0.02)
    # Raised stern castle & prow beak
    box((0, 2.75, 1.45), (2.3, 2.1, 0.85), mats["planks"], bevel=0.04)
    box((0, -3.75, 1.25), (1.35, 1.5, 0.65), mats["darkwood"], bevel=0.12, rot=(0.24, 0, 0))
    # Midship wooden cabin + curved canopy roof
    box((0, 1.55, 1.90), (1.75, 2.2, 1.15), mats["crimson"], bevel=0.02)
    build_curved_roof(2.15, 2.55, 2.50, mats["roof_slate_a"], mats["roof_slate_b"], mats["gold"], mats["ridge"], mats["darkwood"], rise=0.58, center_y=1.55, lift_corner=0.14)
    # Tall Main Mast & Fore Mast
    cyl((0, -0.55, 4.35), 0.11, 6.8, mats["darkwood"], verts=10)
    cyl((0, -2.65, 3.25), 0.085, 4.6, mats["darkwood"], verts=10)
    # Ribbed Chinese lug-sails (bamboo battens + cream canvas)
    box((0.18, -0.55, 4.85), (0.09, 2.85, 4.15), mats["sail"], bevel=0.015, rot=(0, 0.08, 0.22))
    for bz in (3.1, 4.0, 4.9, 5.8, 6.7):
        box((0.20, -0.55, bz), (0.14, 2.95, 0.07), mats["darkwood"], bevel=0.005, rot=(0, 0.08, 0.22))
    box((0.15, -2.65, 3.65), (0.08, 1.85, 2.65), mats["sail"], bevel=0.015, rot=(0, 0.06, 0.26))
    for bz in (2.5, 3.4, 4.3, 4.8):
        box((0.17, -2.65, bz), (0.12, 1.92, 0.06), mats["darkwood"], bevel=0.005, rot=(0, 0.06, 0.26))
    # Masthead crimson pennant
    box((0, -0.10, 7.55), (0.06, 1.1, 0.36), mats["tassel"], bevel=0.01)
    # Deck cargo crates
    box((-0.45, -1.55, 1.38), (0.65, 0.65, 0.52), mats["planks"], bevel=0.02)
    box((0.45, -1.35, 1.32), (0.55, 0.55, 0.42), mats["planks"], bevel=0.02)
    save_and_export("tall_sailboat")

    # =========================================================================
    # 8. 港南长石桥 (long_stone_bridge) — 13m span along Y, 4.6m wide, +1.05m arch
    # =========================================================================
    clear_scene()
    mats = palette()
    span = 13.0
    width = 4.6
    segs = 14
    for i in range(segs):
        t0 = i / segs
        t1 = (i + 1) / segs
        tm = (t0 + t1) * 0.5
        y = (tm - 0.5) * span
        z = math.sin(tm * math.pi) * 1.05
        slope = math.cos(tm * math.pi) * 1.05 * math.pi / span
        seg_len = span / segs + 0.14
        # Bridge deck slab
        box((0, y, z - 0.22), (width, seg_len, 0.44), mats["coping"], bevel=0.02, rot=(slope, 0, 0))
        # Side arch spandrel skirts
        box((0, y, z - 0.62), (width - 0.24, seg_len, 0.52), mats["granite"], bevel=0.02, rot=(slope, 0, 0))
        # Left & right stone parapets & posts
        for sx in (-1.0, 1.0):
            box((sx * (width * 0.5 - 0.16), y, z + 0.44), (0.24, seg_len, 0.72), mats["city_crenel"], bevel=0.015, rot=(slope, 0, 0))
            if i % 2 == 0:
                box((sx * (width * 0.5 - 0.16), y, z + 0.58), (0.34, 0.34, 1.08), mats["coping"], bevel=0.02)
    # Twin underwater stone piers supporting the long span
    for py in (-3.2, 3.2):
        box((0, py, -0.85), (width + 0.2, 1.05, 2.3), mats["granite"], bevel=0.04)
    save_and_export("long_stone_bridge")

    # =========================================================================
    # 9. 盛开粉花桃树 (blossom_tree) — Painterly Airy Multi-Tiered Peach/Cherry Blossoms
    # =========================================================================
    clear_scene()
    mats = palette()
    blossom_cream = make_mat("Mat_BlossomCream", (1.00, 0.84, 0.88), roughness=0.76)
    # Gnarled sculpted trunk + spreading organic branches
    cone((0, 0, 1.25), 0.34, 0.17, 2.5, mats["bark"], verts=10, rot=(0.08, -0.07, 0))
    branches = [
        ((-0.78, 0.22, 2.45), 0.16, 0.06, 2.1, (0.22, -0.68, 0.15)),
        ((0.82, -0.20, 2.55), 0.15, 0.06, 2.0, (-0.20, 0.65, -0.10)),
        ((0.12, 0.78, 2.65), 0.14, 0.05, 1.9, (-0.62, 0.12, 0.0)),
        ((-0.25, -0.75, 2.50), 0.13, 0.05, 1.8, (0.58, -0.16, 0.0)),
    ]
    for loc, r1, r2, h, rot in branches:
        cone(loc, r1, r2, h, mats["bark"], verts=8, rot=rot)

    # 22 airy, varied painterly blossom puffs (deep rose base -> vibrant pink mid -> sunlit blush-cream tips!)
    rng = random.Random(901)
    clusters = [
        (0.0, 0.0, 4.15, 0.92, mats["blossom_light"]),
        (0.55, 0.35, 4.45, 0.72, blossom_cream),
        (-0.55, -0.25, 4.35, 0.70, blossom_cream),
        (-1.45, 0.35, 3.35, 0.88, mats["blossom_deep"]),
        (-1.85, 0.75, 3.65, 0.66, mats["blossom_light"]),
        (-1.15, 0.85, 3.85, 0.68, blossom_cream),
        (1.50, -0.35, 3.45, 0.90, mats["blossom_deep"]),
        (1.90, -0.65, 3.72, 0.65, mats["blossom_light"]),
        (1.15, -0.85, 3.95, 0.68, blossom_cream),
        (0.25, 1.45, 3.55, 0.86, mats["blossom_deep"]),
        (0.65, 1.75, 3.85, 0.62, mats["blossom_light"]),
        (-0.35, 1.25, 3.95, 0.68, blossom_cream),
        (-0.35, -1.40, 3.30, 0.84, mats["blossom_deep"]),
        (-0.85, -1.25, 3.62, 0.64, mats["blossom_light"]),
        (0.45, -1.35, 3.68, 0.62, blossom_cream),
        (-0.95, -0.15, 3.75, 0.74, mats["blossom_light"]),
        (0.95, 0.25, 3.82, 0.76, mats["blossom_light"]),
        (0.0, 0.55, 4.55, 0.62, blossom_cream),
        (-1.60, -0.35, 3.15, 0.62, mats["blossom_deep"]),
        (1.55, 0.45, 3.25, 0.64, mats["blossom_deep"]),
        (0.10, -0.55, 4.10, 0.68, mats["blossom_light"]),
        (-0.20, 0.15, 4.72, 0.55, blossom_cream),
    ]
    for idx, (px, py, pz, rad, m) in enumerate(clusters):
        icosphere((px, py, pz), rad, m, subdiv=2, scale=(1.18, 1.12, 0.66), jitter=0.18, seed=910 + idx)
    save_and_export("blossom_tree")

    # =========================================================================
    # 10. 悬崖红叶枫树 (maple_tree) — Layered Painterly Crimson & Vermilion Maple
    # =========================================================================
    clear_scene()
    mats = palette()
    maple_gold = make_mat("Mat_MapleGold", (0.98, 0.58, 0.16), roughness=0.78)
    cone((0, 0, 1.35), 0.34, 0.16, 2.7, mats["bark"], verts=10, rot=(-0.10, 0.12, 0))
    for loc, r1, r2, h, rot in [
        ((-0.85, -0.18, 2.65), 0.16, 0.06, 2.2, (-0.18, -0.68, 0)),
        ((0.88, 0.28, 2.75), 0.15, 0.06, 2.1, (0.26, 0.66, 0)),
        ((0.15, -0.82, 2.60), 0.13, 0.05, 1.9, (0.60, 0.10, 0)),
        ((-0.20, 0.80, 2.70), 0.13, 0.05, 1.9, (-0.58, -0.10, 0)),
    ]:
        cone(loc, r1, r2, h, mats["bark"], verts=8, rot=rot)
    maple_clusters = [
        (0.0, 0.0, 4.35, 0.90, mats["maple_orange"]),
        (-0.55, 0.35, 4.65, 0.66, maple_gold),
        (0.55, -0.25, 4.55, 0.68, maple_gold),
        (-1.55, -0.25, 3.45, 0.88, mats["maple_red"]),
        (-1.95, -0.55, 3.72, 0.66, mats["maple_orange"]),
        (-1.15, 0.45, 3.92, 0.68, maple_gold),
        (1.55, 0.38, 3.55, 0.90, mats["maple_red"]),
        (1.95, 0.68, 3.85, 0.66, mats["maple_orange"]),
        (1.15, -0.45, 3.98, 0.68, maple_gold),
        (0.25, -1.45, 3.45, 0.84, mats["maple_red"]),
        (0.65, -1.72, 3.72, 0.62, mats["maple_orange"]),
        (-0.35, 1.42, 3.65, 0.86, mats["maple_red"]),
        (-0.75, 1.68, 3.92, 0.62, mats["maple_orange"]),
        (0.45, 1.25, 3.95, 0.64, maple_gold),
        (-0.95, -0.85, 3.65, 0.72, mats["maple_orange"]),
        (0.95, 0.85, 3.75, 0.72, mats["maple_orange"]),
        (0.0, 0.15, 4.88, 0.56, maple_gold),
    ]
    for idx, (px, py, pz, rad, m) in enumerate(maple_clusters):
        icosphere((px, py, pz), rad, m, subdiv=2, scale=(1.28, 1.18, 0.52), jitter=0.18, seed=960 + idx)
    save_and_export("maple_tree")

    # =========================================================================
    # 11. 成簇翠竹林 (bamboo_cluster) — Slender Segmented Culms + Delicate Arching Leaf Fronds!
    # =========================================================================
    clear_scene()
    mats = palette()
    bamboo_tip = make_mat("Mat_BambooTip", (0.38, 0.66, 0.24), roughness=0.76)
    rng = random.Random(42)
    culms = [
        (0.0, 0.0, 8.2, 0.088), (-0.85, 0.45, 7.4, 0.078), (0.90, -0.35, 7.8, 0.082),
        (-0.45, -0.90, 7.0, 0.074), (0.55, 0.85, 7.5, 0.078), (-1.45, -0.35, 6.5, 0.070),
        (1.40, 0.45, 6.8, 0.074), (-0.25, 1.35, 6.3, 0.068), (0.25, -1.40, 6.7, 0.072),
        (-1.10, 1.05, 6.0, 0.066), (1.15, -1.05, 6.4, 0.070),
    ]
    for idx, (cx, cy, h, r) in enumerate(culms):
        lean_x = rng.uniform(-0.06, 0.06)
        lean_y = rng.uniform(-0.06, 0.06)
        cyl((cx, cy, h * 0.5), r, h, mats["bamboo_culm"], verts=8, bevel=0.0, rot=(lean_x, lean_y, 0))
        for seg_z in (1.3, 2.6, 3.9, 5.2, 6.4):
            if seg_z < h - 0.4:
                cyl((cx + lean_y * seg_z, cy - lean_x * seg_z, seg_z), r * 1.28, 0.06, mats["bamboo_leaf"], verts=8, bevel=0)

        # Delicate layered arching bamboo leaf sprays (NO chunky diamond octahedrons!)
        for tier_frac, frond_count, spread in ((0.64, 4, 0.95), (0.80, 5, 1.15), (0.94, 5, 0.90)):
            tz = h * tier_frac
            tx = cx + lean_y * tz
            ty = cy - lean_x * tz
            for f in range(frond_count):
                ang = (f / frond_count) * math.pi * 2.0 + idx * 0.65 + tier_frac * 3.1
                fx = tx + math.cos(ang) * (spread * 0.55)
                fy = ty + math.sin(ang) * (spread * 0.55)
                fz = tz + rng.uniform(-0.12, 0.18)
                mat_leaf = bamboo_tip if tier_frac > 0.85 else mats["bamboo_leaf"]
                # Slender arched leaf spray blade
                box((fx, fy, fz), (spread * 1.15, 0.38, 0.06), mat_leaf, bevel=0.015, rot=(0.24, 0.32, ang))
                box((fx + math.cos(ang) * 0.25, fy + math.sin(ang) * 0.25, fz - 0.12),
                    (spread * 0.78, 0.28, 0.05), mat_leaf, bevel=0.012, rot=(0.45, 0.48, ang + 0.22))
    save_and_export("bamboo_cluster")

    # =========================================================================
    # 12. 东北天生巨石拱门 (natural_rock_arch) — Stratified Jagged Shan-Shui Arch
    # =========================================================================
    clear_scene()
    mats = palette()
    for loc, sc, rot, sd in [
        ((-8.5, 0.0, 4.2), (3.8, 3.4, 6.8), (0.08, -0.14, 0.2), 301),
        ((8.5, 0.0, 4.2), (3.8, 3.4, 6.8), (-0.06, 0.14, -0.2), 302),
        ((-6.8, 0.2, 10.2), (3.2, 2.8, 4.6), (0.05, -0.32, 0.1), 303),
        ((6.8, -0.2, 10.2), (3.2, 2.8, 4.6), (-0.05, 0.32, -0.1), 304),
        ((-4.0, 0.0, 14.0), (4.4, 2.8, 2.6), (0.04, -0.26, 0.0), 305),
        ((0.0, 0.0, 15.1), (5.6, 3.0, 2.5), (0.0, 0.0, 0.0), 306),
        ((4.0, 0.0, 14.0), (4.4, 2.8, 2.6), (-0.04, 0.26, 0.0), 307),
    ]:
        o = box(loc, sc, mats["cliff_rock"], bevel=0.35, rot=rot)
        rng = random.Random(sd)
        bm = bmesh.new()
        bm.from_mesh(o.data)
        for v in bm.verts:
            v.co.x += rng.uniform(-0.45, 0.45)
            v.co.y += rng.uniform(-0.40, 0.40)
            v.co.z += rng.uniform(-0.35, 0.35)
        bm.to_mesh(o.data)
        bm.free()
    for x, z, rad in ((-3.5, 16.0, 2.1), (0.0, 16.8, 2.5), (3.5, 16.0, 2.1)):
        icosphere((x, 0.0, z), rad, mats["cliff_moss"], subdiv=2, scale=(1.40, 0.95, 0.40), jitter=0.18, seed=310 + int(x + 10))
    save_and_export("natural_rock_arch")

    # =========================================================================
    # 13. 盆地青灰奇峰岩块 (basin_cliff_peak) — Angular Stratified Shan-Shui Mountain Crags!
    # =========================================================================
    clear_scene()
    mats = palette()
    crags = [
        ((0.0, 0.0, 6.2), (6.4, 5.4, 13.5), (0.06, -0.08, 0.3), 401),
        ((-3.6, 1.4, 4.4), (5.2, 4.8, 9.6), (0.12, -0.18, 0.8), 402),
        ((3.8, -1.5, 4.8), (5.4, 4.6, 10.4), (-0.10, 0.16, -0.5), 403),
        ((0.6, 0.4, 12.2), (3.8, 3.4, 7.6), (0.04, -0.05, 1.1), 404),
        ((-2.2, -2.6, 3.2), (4.8, 4.4, 6.8), (-0.14, -0.10, 0.4), 405),
        ((2.6, 2.4, 3.6), (4.6, 4.2, 7.2), (0.12, 0.14, 1.6), 406),
    ]
    for loc, sc, rot, sd in crags:
        # Tapered faceted rock spire (classic Chinese ink-painting crag silhouette!)
        o = cone(loc, sc[0] * 0.72, sc[0] * 0.24, sc[2], mats["cliff_rock"], verts=7, rot=rot)
        rng = random.Random(sd)
        bm = bmesh.new()
        bm.from_mesh(o.data)
        for v in bm.verts:
            v.co.x *= 1.0 + rng.uniform(-0.24, 0.24)
            v.co.y *= (sc[1] / sc[0]) * (1.0 + rng.uniform(-0.24, 0.24))
            v.co.z += rng.uniform(-0.55, 0.55)
        bm.to_mesh(o.data)
        bm.free()
        # Keep crisp faceted rock planes (flat-shaded crags look 10x sharper than blobby smooth spheres!)
        for p in o.data.polygons:
            p.use_smooth = False

    # Verdant moss terraces & lush mountain shoulder foliage caps
    for loc, rad, sc, sd in [
        ((0.4, 0.3, 15.0), 2.1, (1.15, 1.05, 0.45), 411),
        ((-3.5, 1.4, 8.6), 2.6, (1.25, 1.12, 0.48), 412),
        ((3.7, -1.4, 9.2), 2.7, (1.22, 1.10, 0.46), 413),
        ((-2.1, -2.5, 6.2), 2.4, (1.20, 1.15, 0.45), 414),
        ((2.5, 2.3, 6.6), 2.4, (1.20, 1.10, 0.45), 415),
    ]:
        icosphere(loc, rad, mats["cliff_moss"], subdiv=2, scale=sc, jitter=0.22, seed=sd)
    save_and_export("basin_cliff_peak")

    # =========================================================================
    # 14. 江湾荷叶睡莲簇 (lotus_cluster) — Floating Lotus Pads & Pink Blooms
    # =========================================================================
    clear_scene()
    mats = palette()
    pads = [
        (0.0, 0.0, 0.55), (-0.78, 0.42, 0.44), (0.72, 0.50, 0.48),
        (-0.55, -0.68, 0.42), (0.65, -0.58, 0.38), (1.18, -0.05, 0.34),
        (-1.15, -0.10, 0.36),
    ]
    for px, py, r in pads:
        cyl((px, py, 0.02), r, 0.03, mats["lotus_leaf"], verts=12, bevel=0.005)
    # 3 blooming pink lotus flowers
    for fx, fy, s in ((0.08, 0.06, 1.0), (-0.70, 0.38, 0.82), (0.68, -0.52, 0.78)):
        for p in range(6):
            ang = p * math.pi / 3.0
            box((fx + math.cos(ang) * 0.11 * s, fy + math.sin(ang) * 0.11 * s, 0.12 * s),
                (0.14 * s, 0.08 * s, 0.16 * s), mats["lotus_petal"], bevel=0.02, rot=(0.35, 0, ang))
        icosphere((fx, fy, 0.10 * s), 0.07 * s, mats["gold"], subdiv=1)
    save_and_export("lotus_cluster")


if __name__ == "__main__":
    build_all()
    print("=== ALL 14 MORTAL BASIN GLB ASSETS BUILT SUCCESSFULLY ===")
