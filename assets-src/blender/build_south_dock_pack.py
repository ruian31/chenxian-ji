"""
Blender 4.5.17 LTS South Ancient Road & Qingxi Ferry Dock Expansion Pack Builder
for 《尘仙纪》 牌坊外 · 青溪渡口与驿道:
  1. post_station.glb      (青溪驿站)
  2. roadside_pavilion.glb (十里长亭)
  3. ferry_warehouse.glb   (渡口货栈)
  4. ancient_carriage.glb  (古风青篷马车)
  5. road_milestone.glb    (古道里程石碑)
  6. merchant_barge.glb    (青篷大商船)
  7. canopy_boat.glb       (江南乌篷轻舟)
  8. wooden_pier.glb       (青溪木栈码头)

All meshes receive clean world-scale triplanar box UVs and canonical Mat_* material names
so Godot 4 binds every asset to the single shared PBR Albedo+Normal texture library.
"""

import math
import os
import bpy
import bmesh
from mathutils import Vector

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
        "granite": make_mat("Mat_StoneCarved", (0.36, 0.43, 0.45), roughness=0.84),
        "coping": make_mat("Mat_StoneCoping", (0.74, 0.78, 0.74), roughness=0.76),
        "planks": make_mat("Mat_WoodTimber", (0.58, 0.44, 0.30), roughness=0.78),
        "crimson": make_mat("Mat_WoodCrimson", (0.45, 0.18, 0.13), roughness=0.58, coat=0.16),
        "darkwood": make_mat("Mat_DarkWood", (0.24, 0.15, 0.11), roughness=0.68),
        "plaster": make_mat("Mat_PlasterWall", (0.87, 0.84, 0.76), roughness=0.88),
        "brick": make_mat("Mat_BrickWall", (0.48, 0.25, 0.20), roughness=0.88),
        "roof_teal_a": make_mat("Mat_RoofTealA", (0.14, 0.33, 0.36), roughness=0.44, metallic=0.08, coat=0.30),
        "roof_teal_b": make_mat("Mat_RoofTealB", (0.18, 0.40, 0.42), roughness=0.46, metallic=0.08, coat=0.28),
        "roof_slate_a": make_mat("Mat_RoofSlateA", (0.24, 0.29, 0.33), roughness=0.58, metallic=0.05),
        "roof_slate_b": make_mat("Mat_RoofSlateB", (0.30, 0.36, 0.40), roughness=0.60, metallic=0.05),
        "roof_rust_a": make_mat("Mat_RoofRustA", (0.50, 0.27, 0.22), roughness=0.62),
        "roof_rust_b": make_mat("Mat_RoofRustB", (0.58, 0.33, 0.26), roughness=0.64),
        "roof_tea_a": make_mat("Mat_RoofTeaA", (0.44, 0.37, 0.29), roughness=0.68),
        "roof_tea_b": make_mat("Mat_RoofTeaB", (0.51, 0.43, 0.34), roughness=0.70),
        "ridge": make_mat("Mat_RidgeSlate", (0.13, 0.25, 0.29), roughness=0.50, metallic=0.12),
        "gold": make_mat("Mat_Gold", (0.84, 0.68, 0.35), roughness=0.32, metallic=0.74),
        "bronze": make_mat("Mat_Bronze", (0.25, 0.34, 0.33), roughness=0.38, metallic=0.72),
        "iron": make_mat("Mat_DarkIron", (0.18, 0.20, 0.23), roughness=0.42, metallic=0.82),
        "paper": make_mat("Mat_PaperGlow", (1.0, 0.86, 0.58), roughness=0.55, emission=(1.0, 0.78, 0.42), emission_strength=1.25),
        "parchment": make_mat("Mat_Parchment", (0.91, 0.84, 0.68), roughness=0.86),
        "silk": make_mat("Mat_LanternSilk", (1.0, 0.82, 0.46), roughness=0.38, emission=(1.0, 0.70, 0.28), emission_strength=2.1),
        "red_lantern": make_mat("Mat_RedLantern", (0.95, 0.28, 0.16), roughness=0.36, emission=(0.98, 0.30, 0.12), emission_strength=2.2),
        "tassel": make_mat("Mat_CrimsonFabric", (0.72, 0.18, 0.16), roughness=0.78),
        "jade": make_mat("Mat_JadeCeramics", (0.24, 0.56, 0.52), roughness=0.28, coat=0.45),
        "clay_jar": make_mat("Mat_ClayJar", (0.46, 0.24, 0.16), roughness=0.52, coat=0.20),
        "sack": make_mat("Mat_BurlapSack", (0.74, 0.64, 0.45), roughness=0.92),
        "cloth_indigo": make_mat("Mat_ClothIndigo", (0.20, 0.36, 0.54), roughness=0.86),
        "cloth_ochre": make_mat("Mat_ClothOchre", (0.82, 0.64, 0.24), roughness=0.86),
        "cloth_madder": make_mat("Mat_ClothMadder", (0.68, 0.24, 0.22), roughness=0.86),
        "rope": make_mat("Mat_HempRope", (0.68, 0.58, 0.38), roughness=0.92),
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


def cone(loc, r1, r2, h, mat, verts=12, rot=(0.0, 0.0, 0.0), name="Cone"):
    bpy.ops.mesh.primitive_cone_add(vertices=verts, radius1=r1, radius2=r2, depth=h, location=loc, rotation=rot)
    o = bpy.context.active_object
    o.name = name
    o.data.materials.append(mat)
    smooth(o)
    return o


def torus(loc, major_r, minor_r, mat, rot=(0.0, 0.0, 0.0), segs=24, minor_segs=8, name="Torus"):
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


def build_curved_roof(
    width, depth, eaves_z, mat_a, mat_b, mat_gold, mat_ridge, mat_timber,
    rise=1.45, ribs=15, with_gold=False, center_x=0.0, center_y=0.0, lift_corner=0.26
):
    def roof_pt(u, t, side, lift=0.0):
        x = center_x + u * width * (0.58 - 0.085 * t)
        y = center_y + side * depth * 0.64 * (1.0 - t)
        z = eaves_z + rise * (t ** 1.45) + lift_corner * (abs(u) ** 4.8) * (1.0 - t) + lift
        return Vector((x, y, z))

    bm = bmesh.new()
    u_steps, t_steps = 14, 5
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
    seg_t = 5
    tile_r = 0.058
    for side in (-1.0, 1.0):
        for col in range(ribs):
            u = -0.97 + 1.94 * col / max(1, ribs - 1)
            pts = [roof_pt(u, r / seg_t, side, 0.028) for r in range(seg_t + 1)]
            add_curved_tube(tbm_a if col % 2 == 0 else tbm_b, pts, tile_r, sides=5)
            if with_gold:
                d = (pts[1] - pts[0]).normalized()
                add_curved_tube(gbm, [pts[0] - d * 0.02, pts[0] + d * 0.05], 0.050, sides=6)

    for name, bdata, mat in [("TilesA", tbm_a, mat_a), ("TilesB", tbm_b, mat_b), ("EaveGold", gbm, mat_gold)]:
        if len(bdata.verts) == 0:
            bdata.free()
            continue
        bmesh.ops.recalc_face_normals(bdata, faces=bdata.faces)
        mesh = bpy.data.meshes.new(name)
        bdata.to_mesh(mesh)
        bdata.free()
        obj = bpy.data.objects.new(name, mesh)
        bpy.context.collection.objects.link(obj)
        obj.data.materials.append(mat)
        smooth(obj)

    rbm = bmesh.new()
    ridge_pts = [roof_pt(-1.0 + 2.0 * i / 12.0, 1.0, 1.0, 0.09) for i in range(13)]
    add_curved_tube(rbm, ridge_pts, 0.095, sides=6)
    for sx in (-1.0, 1.0):
        for sy in (-1.0, 1.0):
            hip = [roof_pt(sx * (1.0 - 0.02 * r / 4.0), r / 4.0, sy, 0.07) for r in range(5)]
            add_curved_tube(rbm, hip, 0.072, sides=5)
    bmesh.ops.recalc_face_normals(rbm, faces=rbm.faces)
    rm = bpy.data.meshes.new("Ridges")
    rbm.to_mesh(rm)
    rbm.free()
    ro = bpy.data.objects.new("Ridges", rm)
    bpy.context.collection.objects.link(ro)
    ro.data.materials.append(mat_ridge)
    smooth(ro)

    for sx in (-1.0, 1.0):
        end_p = roof_pt(sx, 1.0, 1.0, 0.14)
        box((end_p.x, end_p.y, end_p.z + 0.08), (0.14, 0.16, 0.28), mat_gold if with_gold else mat_ridge, bevel=0.015, rot=(0, sx * 0.24, 0))
    box((center_x, center_y, eaves_z - 0.10), (width * 0.96, depth * 0.94, 0.14), mat_timber, bevel=0.012)


def build_lattice_window(loc, w, h, depth, yaw, mat_frame, mat_paper):
    c = math.cos(yaw)
    s = math.sin(yaw)

    def pt(lx, ly, lz):
        return (loc[0] + lx * c - ly * s, loc[1] + lx * s + ly * c, loc[2] + lz)

    box(pt(0, 0, 0), (w, depth, h), mat_paper, bevel=0.004, rot=(0, 0, yaw))
    t = 0.055
    for sz in (-h * 0.5, h * 0.5):
        box(pt(0, -depth * 0.35, sz), (w + t, depth * 0.9, t), mat_frame, bevel=0.005, rot=(0, 0, yaw))
    for sx in (-w * 0.5, w * 0.5):
        box(pt(sx, -depth * 0.35, 0), (t, depth * 0.9, h + t), mat_frame, bevel=0.005, rot=(0, 0, yaw))
    for lx in (-w * 0.22, 0.0, w * 0.22):
        box(pt(lx, -depth * 0.45, 0), (0.028, 0.035, h), mat_frame, bevel=0.003, rot=(0, 0, yaw))
    for lz in (-h * 0.22, h * 0.22):
        box(pt(0, -depth * 0.45, lz), (w, 0.035, 0.028), mat_frame, bevel=0.003, rot=(0, 0, yaw))


def build_lantern_prop(loc, mats, scale=1.0, red=False):
    x, y, z = loc
    cyl((x, y, z + 0.24 * scale), 0.018 * scale, 0.24 * scale, mats["darkwood"], verts=6, bevel=0.0)
    cyl((x, y, z + 0.13 * scale), 0.13 * scale, 0.04 * scale, mats["darkwood"], verts=8, bevel=0.005)
    cyl((x, y, z), 0.14 * scale, 0.26 * scale, mats["red_lantern"] if red else mats["silk"], verts=10, bevel=0.02 * scale)
    cyl((x, y, z - 0.13 * scale), 0.11 * scale, 0.04 * scale, mats["gold"], verts=8, bevel=0.004)
    cyl((x, y, z - 0.26 * scale), 0.026 * scale, 0.22 * scale, mats["tassel"], verts=6, bevel=0.002)


def build_tilted_plaque(loc, w, h, mats, tilt_deg=24):
    ang = -math.radians(tilt_deg)
    ny = math.cos(math.radians(tilt_deg))
    nz = -math.sin(math.radians(tilt_deg))
    box(loc, (w, 0.08, h), mats["darkwood"], bevel=0.01, rot=(ang, 0, 0))
    box((loc[0], loc[1] + ny * 0.022, loc[2] + nz * 0.022), (w + 0.10, 0.045, h + 0.08), mats["gold"], bevel=0.006, rot=(ang, 0, 0))


def build_all():
    # =========================================================================
    # 1. 青溪驿站 (post_station) — Ancient Official Road Post House & Hitching Rail
    #    Plaque center Blender: (0, -2.62, 2.74) -> Godot (0, 2.764, 2.676), tilt -24 deg
    # =========================================================================
    clear_scene()
    mats = palette()
    W, D = 5.6, 3.8
    # Stone stepped podium + front porch
    box((0, -0.25, 0.16), (W + 0.72, D + 1.10, 0.32), mats["granite"], bevel=0.024)
    box((0, -0.25, 0.35), (W + 0.76, D + 1.14, 0.07), mats["coping"], bevel=0.015)
    box((0, -2.74, 0.14), (2.20, 0.48, 0.28), mats["coping"], bevel=0.016)
    # Main whitewashed plaster walls + stone base wainscot
    box((0, 0.25, 1.62), (W, D - 0.45, 2.50), mats["plaster"], bevel=0.014)
    box((0, 0.25, 0.62), (W + 0.05, D - 0.40, 0.48), mats["granite"], bevel=0.012)
    # Front veranda crimson pillars & corner beams
    for px in (-2.68, -0.98, 0.98, 2.68):
        cyl((px, -2.18, 0.46), 0.16, 0.18, mats["granite"], verts=8, bevel=0.01)
        cyl((px, -2.18, 1.68), 0.105, 2.30, mats["crimson"], verts=10, bevel=0.006)
    for sx in (-W * 0.5, W * 0.5):
        for sy in (-1.42, 1.92):
            box((sx, sy, 1.62), (0.18, 0.18, 2.54), mats["darkwood"], bevel=0.01)
    box((0, -2.18, 2.76), (W + 0.16, 0.18, 0.18), mats["crimson"], bevel=0.01)
    # Carved double timber doors & warm glowing lattice windows
    box((0, -1.46, 1.32), (1.36, 0.12, 1.94), mats["darkwood"], bevel=0.012)
    box((0, -1.50, 1.32), (1.16, 0.08, 1.78), mats["crimson"], bevel=0.008)
    build_lattice_window((-1.86, -1.46, 1.72), 1.05, 0.92, 0.09, 0.0, mats["darkwood"], mats["paper"])
    build_lattice_window((1.86, -1.46, 1.72), 1.05, 0.92, 0.09, 0.0, mats["darkwood"], mats["paper"])
    for sx in (-1.0, 1.0):
        build_lattice_window((sx * (W * 0.5 + 0.04), 0.25, 1.72), 1.15, 0.90, 0.09, sx * math.pi * 0.5, mats["darkwood"], mats["paper"])
    # Official horse hitching rail (拴马桩) + wooden water trough on west side
    for hy in (-1.85, -0.15):
        box((-3.55, hy, 0.62), (0.14, 0.14, 1.24), mats["darkwood"], bevel=0.01)
        cyl((-3.55, hy, 1.28), 0.11, 0.12, mats["coping"], verts=8, bevel=0.01)
    cyl((-3.55, -1.00, 0.92), 0.055, 1.75, mats["planks"], verts=8, bevel=0.005, rot=(math.pi * 0.5, 0, 0))
    box((-3.92, -1.00, 0.30), (0.48, 1.18, 0.36), mats["darkwood"], bevel=0.012)
    # Stacked official mail crates & wax-sealed parcel sacks on east porch
    box((2.05, -1.86, 0.62), (0.68, 0.52, 0.46), mats["planks"], bevel=0.01)
    box((1.55, -1.82, 0.58), (0.46, 0.42, 0.38), mats["sack"], bevel=0.05)
    # Tall crimson banner pole ("驿") beside east front pillar
    cyl((3.22, -2.05, 2.05), 0.048, 4.10, mats["darkwood"], verts=8, bevel=0.005)
    box((3.56, -2.05, 3.72), (0.72, 0.05, 0.05), mats["darkwood"], bevel=0.004)
    box((3.62, -2.05, 3.05), (0.58, 0.04, 1.22), mats["tassel"], bevel=0.005)
    box((3.62, -2.05, 2.40), (0.56, 0.04, 0.10), mats["gold"], bevel=0.003)
    # Sweeping Song-Ming blue-teal tiled roof + twin red veranda lanterns + plaque (clear of eave overhang)
    build_curved_roof(W + 0.55, D + 1.15, 2.94, mats["roof_teal_a"], mats["roof_teal_b"], mats["gold"], mats["ridge"], mats["darkwood"], rise=1.42, ribs=17, with_gold=True, center_y=-0.16, lift_corner=0.28)
    build_lantern_prop((-1.78, -2.38, 2.28), mats, scale=0.84, red=True)
    build_lantern_prop((1.78, -2.38, 2.28), mats, scale=0.84, red=True)
    build_tilted_plaque((0.0, -3.28, 3.06), 1.84, 0.48, mats, tilt_deg=24)
    save_and_export("post_station")

    # =========================================================================
    # 2. 十里长亭 (roadside_pavilion) — Four-Pillar Farewell Pavilion by the River
    # =========================================================================
    clear_scene()
    mats = palette()
    S = 3.25
    # Two-tier octagonal-feel square granite plinth + stone steps on +X and -Y
    box((0, 0, 0.15), (S + 0.72, S + 0.72, 0.30), mats["granite"], bevel=0.025)
    box((0, 0, 0.36), (S + 0.36, S + 0.36, 0.12), mats["coping"], bevel=0.018)
    box((S * 0.5 + 0.42, 0, 0.14), (0.48, 1.38, 0.28), mats["coping"], bevel=0.015)
    box((0, -S * 0.5 - 0.42, 0.14), (1.38, 0.48, 0.28), mats["coping"], bevel=0.015)
    # Four corner crimson pillars + carved stone bases
    off = S * 0.42
    for sx in (-off, off):
        for sy in (-off, off):
            cyl((sx, sy, 0.50), 0.17, 0.18, mats["granite"], verts=8, bevel=0.012)
            cyl((sx, sy, 1.66), 0.11, 2.24, mats["crimson"], verts=10, bevel=0.006)
    # Meirenkao (美人靠) waist railings on back (+Y) & west (-X) sides so front & east open to road
    for (mx, my, sx, sy) in [
        (0, off, off * 2 - 0.24, 0.10),
        (-off, 0, 0.10, off * 2 - 0.24),
    ]:
        box((mx, my, 0.70), (sx + 0.16, sy + 0.16, 0.08), mats["planks"], bevel=0.006)
        box((mx, my, 1.04), (sx, sy, 0.08), mats["crimson"], bevel=0.006)
    # Stone round tea table + 3 stone stools + jade teapot at center
    cyl((0, 0, 0.74), 0.52, 0.64, mats["coping"], verts=12, bevel=0.02)
    cyl((0, 0, 1.08), 0.58, 0.08, mats["granite"], verts=12, bevel=0.015)
    cyl((0.12, 0.08, 1.22), 0.11, 0.18, mats["jade"], verts=10, bevel=0.012)
    for ang in (0.4, 2.4, 4.4):
        cyl((math.cos(ang) * 0.88, math.sin(ang) * 0.88, 0.62), 0.20, 0.40, mats["coping"], verts=10, bevel=0.016)
    # Upper timber lintels & upturned square pagoda roof + golden lotus finial
    for sy in (-off, off):
        box((0, sy, 2.72), (off * 2 + 0.36, 0.16, 0.18), mats["crimson"], bevel=0.01)
    for sx in (-off, off):
        box((sx, 0, 2.72), (0.16, off * 2 + 0.36, 0.18), mats["crimson"], bevel=0.01)
    cone((0, 0, 3.22), S * 0.82, 1.05, 0.82, mats["roof_teal_a"], verts=4, rot=(0, 0, math.pi * 0.25))
    cone((0, 0, 3.96), 1.12, 0.16, 0.82, mats["roof_teal_b"], verts=4, rot=(0, 0, math.pi * 0.25))
    hip_bm = bmesh.new()
    for i in range(4):
        ang = i * math.pi * 0.5 + math.pi * 0.25
        ca, sa = math.cos(ang), math.sin(ang)
        pts = [
            Vector((ca * (S * 0.88), sa * (S * 0.88), 3.04)),
            Vector((ca * (S * 0.52), sa * (S * 0.52), 3.12)),
            Vector((ca * 0.92, sa * 0.92, 3.70)),
            Vector((ca * 0.14, sa * 0.14, 4.38)),
        ]
        add_curved_tube(hip_bm, pts, 0.06, sides=5)
    bmesh.ops.recalc_face_normals(hip_bm, faces=hip_bm.faces)
    hm = bpy.data.meshes.new("PavilionHips")
    hip_bm.to_mesh(hm)
    hip_bm.free()
    ho = bpy.data.objects.new("PavilionHips", hm)
    bpy.context.collection.objects.link(ho)
    ho.data.materials.append(mats["gold"])
    smooth(ho)
    cyl((0, 0, 4.52), 0.14, 0.24, mats["gold"], verts=10, bevel=0.02)
    cone((0, 0, 4.78), 0.10, 0.01, 0.32, mats["gold"], verts=10)
    build_lantern_prop((0, 0, 2.38), mats, scale=0.88)
    save_and_export("roadside_pavilion")

    # =========================================================================
    # 3. 渡口货栈 (ferry_warehouse) — Open-Front Riverside Cargo & Freight Shed
    #    Plaque center Blender: (0, -2.38, 2.66) -> Godot (0, 2.684, 2.436), tilt -24 deg
    # =========================================================================
    clear_scene()
    mats = palette()
    W, D = 5.4, 3.6
    box((0, 0, 0.14), (W + 0.62, D + 0.62, 0.28), mats["granite"], bevel=0.022)
    box((0, 0, 0.31), (W + 0.50, D + 0.50, 0.07), mats["planks"], bevel=0.012)
    # Rear & half-side brick + plaster walls, wide open front for cargo loading
    box((0, D * 0.5 - 0.12, 1.56), (W, 0.24, 2.46), mats["plaster"], bevel=0.012)
    box((0, D * 0.5 - 0.12, 0.72), (W + 0.04, 0.28, 0.74), mats["brick"], bevel=0.012)
    for sx in (-1.0, 1.0):
        box((sx * (W * 0.5 - 0.12), 0.35, 1.56), (0.24, D - 0.90, 2.46), mats["plaster"], bevel=0.012)
        box((sx * (W * 0.5 - 0.12), 0.35, 0.72), (0.28, D - 0.86, 0.74), mats["brick"], bevel=0.012)
    # Sturdy timber columns & overhead roof beam
    for px in (-2.55, -0.85, 0.85, 2.55):
        box((px, -1.68, 1.56), (0.18, 0.18, 2.48), mats["darkwood"], bevel=0.01)
    box((0, -1.68, 2.74), (W + 0.24, 0.18, 0.18), mats["darkwood"], bevel=0.01)
    # Rich cargo piles inside & along front edge: burlap grain sacks, wooden freight crates, clay wine jars
    for (cx, cy, cz, sx, sy, sz) in [
        (-1.72, 0.45, 0.66, 0.86, 0.76, 0.64),
        (-1.68, -0.38, 0.62, 0.78, 0.68, 0.56),
        (-1.70, 0.18, 1.24, 0.74, 0.66, 0.52),
        (1.62, 0.52, 0.66, 0.92, 0.78, 0.64),
        (1.68, 0.48, 1.26, 0.76, 0.66, 0.54),
    ]:
        box((cx, cy, cz), (sx, sy, sz), mats["planks"], bevel=0.014)
        box((cx, cy, cz), (sx + 0.03, sy * 0.14, sz + 0.02), mats["darkwood"], bevel=0.006)
    for (sx, sy, sz) in [(-0.42, 0.65, 0.56), (0.18, 0.68, 0.56), (-0.12, 0.65, 0.96), (-0.45, -0.18, 0.54), (0.15, -0.12, 0.54)]:
        box((sx, sy, sz), (0.56, 0.46, 0.42), mats["sack"], bevel=0.06)
    for (jx, jy) in [(1.32, -0.62), (1.88, -0.58), (1.60, -1.06)]:
        cyl((jx, jy, 0.66), 0.22, 0.62, mats["clay_jar"], verts=12, bevel=0.03)
        cyl((jx, jy, 0.98), 0.14, 0.10, mats["tassel"], verts=10, bevel=0.01)
    # Warm rust-terracotta tiled roof + hanging silk lanterns + plaque (clear of eave overhang)
    build_curved_roof(W + 0.44, D + 0.72, 2.86, mats["roof_rust_a"], mats["roof_rust_b"], mats["gold"], mats["ridge"], mats["darkwood"], rise=1.34, ribs=16, with_gold=False, center_y=-0.06, lift_corner=0.22)
    build_lantern_prop((-1.72, -1.96, 2.22), mats, scale=0.80)
    build_lantern_prop((1.72, -1.96, 2.22), mats, scale=0.80)
    build_tilted_plaque((0.0, -2.84, 2.98), 1.76, 0.46, mats, tilt_deg=24)
    save_and_export("ferry_warehouse")

    # =========================================================================
    # 4. 古风青篷马车 (ancient_carriage) — Traditional Covered Road Carriage
    # =========================================================================
    clear_scene()
    mats = palette()
    # Chassis & long front shafts (pointing toward +X)
    box((-0.22, 0.0, 0.68), (2.28, 1.38, 0.12), mats["planks"], bevel=0.01)
    for sy in (-0.54, 0.54):
        box((0.95, sy, 0.64), (3.85, 0.09, 0.09), mats["darkwood"], bevel=0.008)
    box((2.58, 0.0, 0.64), (0.10, 1.24, 0.08), mats["darkwood"], bevel=0.008)
    # Coach driver bench at front + timber side skirts
    box((0.72, 0.0, 0.92), (0.42, 1.28, 0.12), mats["planks"], bevel=0.01)
    for sy in (-0.66, 0.66):
        box((-0.34, sy, 1.02), (1.96, 0.08, 0.58), mats["crimson"], bevel=0.008)
    box((-1.30, 0.0, 1.02), (0.08, 1.36, 0.58), mats["crimson"], bevel=0.008)
    # Arched indigo cloth carriage canopy (青布拱篷)
    cyl((-0.34, 0.0, 1.32), 0.72, 1.98, mats["cloth_indigo"], verts=14, bevel=0.015, rot=(0, math.pi * 0.5, 0))
    for rx in (-1.28, -0.66, -0.04, 0.58):
        torus((rx, 0.0, 1.32), 0.73, 0.032, mats["darkwood"], rot=(0, math.pi * 0.5, 0), segs=18, minor_segs=6)
    # Rear luggage sack & front warm coach lantern
    box((-1.52, 0.0, 0.92), (0.36, 0.88, 0.44), mats["sack"], bevel=0.05)
    build_lantern_prop((0.86, -0.76, 1.28), mats, scale=0.58)
    # Pair of large 10-spoke wooden wheels
    for sy in (-0.82, 0.82):
        torus((-0.24, sy, 0.64), 0.62, 0.055, mats["darkwood"], rot=(math.pi * 0.5, 0, 0), segs=22, minor_segs=8)
        torus((-0.24, sy, 0.64), 0.64, 0.022, mats["iron"], rot=(math.pi * 0.5, 0, 0), segs=22, minor_segs=6)
        cyl((-0.24, sy, 0.64), 0.11, 0.18, mats["iron"], verts=10, bevel=0.01, rot=(math.pi * 0.5, 0, 0))
        for sp in range(5):
            ang = sp * math.pi / 5.0
            box((-0.24, sy, 0.64), (1.20, 0.05, 0.055), mats["planks"], bevel=0.004, rot=(0, ang, 0))
    save_and_export("ancient_carriage")

    # =========================================================================
    # 5. 古道里程石碑 (road_milestone) — Carved Stone Roadside Stele with Cap Roof
    # =========================================================================
    clear_scene()
    mats = palette()
    # Two-tier granite base + carved stone shaft
    box((0, 0, 0.16), (1.36, 0.92, 0.32), mats["granite"], bevel=0.022)
    box((0, 0, 0.38), (1.06, 0.68, 0.16), mats["coping"], bevel=0.016)
    box((0, 0, 1.32), (0.82, 0.30, 1.78), mats["granite"], bevel=0.020)
    # Recessed inscribed stone tablet face
    box((0, -0.15, 1.32), (0.64, 0.04, 1.44), mats["coping"], bevel=0.008)
    # Decorative upturned stone stele cap (碑额石帽)
    box((0, 0, 2.26), (1.08, 0.52, 0.16), mats["coping"], bevel=0.016)
    build_curved_roof(1.22, 0.84, 2.34, mats["roof_slate_a"], mats["roof_slate_b"], mats["gold"], mats["ridge"], mats["granite"], rise=0.46, ribs=7, with_gold=False, lift_corner=0.14)
    save_and_export("road_milestone")

    # =========================================================================
    # 6. 青篷大商船 (merchant_barge) — River Cargo Boat with Bamboo Canopy & Lantern
    #    Length along X (~6.4m), Beam along Y (~2.15m), waterline at Z=0
    # =========================================================================
    clear_scene()
    mats = palette()
    # Sculpted curved wooden hull via bmesh (tapered upturned bow + stern)
    bm = bmesh.new()
    stations = [
        (-3.20, 0.22, 0.32, 0.42, 0.72),
        (-2.35, 0.68, 0.88, 0.04, 0.54),
        (-1.15, 0.92, 1.08, -0.12, 0.46),
        (0.00,  0.96, 1.12, -0.14, 0.45),
        (1.15,  0.92, 1.08, -0.12, 0.46),
        (2.35,  0.66, 0.86, 0.06, 0.56),
        (3.25,  0.18, 0.28, 0.48, 0.78),
    ]
    rings = []
    for sx, bw, tw, zb, zt in stations:
        v0 = bm.verts.new((sx, -tw, zt))
        v1 = bm.verts.new((sx, -bw, zb))
        v2 = bm.verts.new((sx, bw, zb))
        v3 = bm.verts.new((sx, tw, zt))
        rings.append((v0, v1, v2, v3))
    for i in range(len(rings) - 1):
        a, b = rings[i], rings[i + 1]
        for k in range(3):
            bm.faces.new((a[k], a[k + 1], b[k + 1], b[k]))
        bm.faces.new((b[0], b[3], a[3], a[0]))
    bm.faces.new((rings[0][0], rings[0][3], rings[0][2], rings[0][1]))
    bm.faces.new((rings[-1][0], rings[-1][1], rings[-1][2], rings[-1][3]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    hm = bpy.data.meshes.new("BargeHull")
    bm.to_mesh(hm)
    bm.free()
    hull = bpy.data.objects.new("BargeHull", hm)
    bpy.context.collection.objects.link(hull)
    hull.data.materials.append(mats["darkwood"])
    smooth(hull)

    # Planked wooden deck + gunwale trim
    box((0.0, 0.0, 0.44), (4.65, 1.84, 0.08), mats["planks"], bevel=0.01)
    for sy in (-0.98, 0.98):
        box((0.0, sy, 0.54), (4.70, 0.12, 0.14), mats["crimson"], bevel=0.01)
    # Arched dark bamboo canopy cabin (乌篷船舱) in mid-aft section
    cyl((-0.42, 0.0, 0.82), 0.94, 2.55, mats["roof_slate_a"], verts=14, bevel=0.015, rot=(0, math.pi * 0.5, 0))
    for rx in (-1.62, -0.82, -0.02, 0.78):
        torus((rx, 0.0, 0.82), 0.95, 0.04, mats["darkwood"], rot=(0, math.pi * 0.5, 0), segs=18, minor_segs=6)
    # Front cargo deck: wooden freight crates, burlap sacks & clay wine jars
    box((1.35, -0.34, 0.74), (0.76, 0.62, 0.54), mats["planks"], bevel=0.012)
    box((1.42, 0.36, 0.68), (0.62, 0.50, 0.42), mats["sack"], bevel=0.05)
    cyl((2.05, 0.12, 0.74), 0.20, 0.54, mats["clay_jar"], verts=10, bevel=0.025)
    # Bow lantern pole with glowing red boat lantern (船头引路灯)
    cyl((2.68, 0.0, 1.48), 0.042, 2.10, mats["darkwood"], verts=8, bevel=0.004)
    box((2.92, 0.0, 2.42), (0.58, 0.05, 0.05), mats["darkwood"], bevel=0.004)
    build_lantern_prop((3.12, 0.0, 2.08), mats, scale=0.82, red=True)
    # Stern sculling oar (船尾长橹) & mooring rope coil
    cyl((-2.95, 0.32, 0.68), 0.04, 2.65, mats["planks"], verts=8, bevel=0.004, rot=(0.24, 1.18, 0.25))
    torus((2.32, -0.42, 0.52), 0.18, 0.055, mats["rope"], segs=14, minor_segs=6)
    save_and_export("merchant_barge")

    # =========================================================================
    # 7. 江南乌篷轻舟 (canopy_boat) — Slender Jiangnan Black-Canopy Fishing Sampan
    #    Length along X (~4.5m), Beam along Y (~1.42m), waterline at Z=0
    # =========================================================================
    clear_scene()
    mats = palette()
    bm = bmesh.new()
    stations = [
        (-2.25, 0.14, 0.20, 0.34, 0.56),
        (-1.55, 0.46, 0.60, 0.02, 0.40),
        (0.00,  0.62, 0.74, -0.08, 0.34),
        (1.55,  0.44, 0.58, 0.04, 0.42),
        (2.28,  0.12, 0.18, 0.38, 0.60),
    ]
    rings = []
    for sx, bw, tw, zb, zt in stations:
        rings.append((
            bm.verts.new((sx, -tw, zt)),
            bm.verts.new((sx, -bw, zb)),
            bm.verts.new((sx, bw, zb)),
            bm.verts.new((sx, tw, zt)),
        ))
    for i in range(len(rings) - 1):
        a, b = rings[i], rings[i + 1]
        for k in range(3):
            bm.faces.new((a[k], a[k + 1], b[k + 1], b[k]))
        bm.faces.new((b[0], b[3], a[3], a[0]))
    bm.faces.new((rings[0][0], rings[0][3], rings[0][2], rings[0][1]))
    bm.faces.new((rings[-1][0], rings[-1][1], rings[-1][2], rings[-1][3]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    hm = bpy.data.meshes.new("SampanHull")
    bm.to_mesh(hm)
    bm.free()
    hull = bpy.data.objects.new("SampanHull", hm)
    bpy.context.collection.objects.link(hull)
    hull.data.materials.append(mats["darkwood"])
    smooth(hull)

    box((0.0, 0.0, 0.32), (3.15, 1.12, 0.06), mats["planks"], bevel=0.008)
    # Low woven bamboo canopy (乌篷)
    cyl((-0.18, 0.0, 0.54), 0.62, 1.68, mats["roof_slate_b"], verts=12, bevel=0.012, rot=(0, math.pi * 0.5, 0))
    for rx in (-0.98, -0.18, 0.62):
        torus((rx, 0.0, 0.54), 0.63, 0.03, mats["darkwood"], rot=(0, math.pi * 0.5, 0), segs=16, minor_segs=6)
    # Fishing basket + small warm bow lantern + wooden paddle
    cyl((1.12, 0.16, 0.52), 0.20, 0.34, mats["sack"], verts=10, bevel=0.02)
    cyl((1.72, 0.0, 0.88), 0.032, 1.15, mats["darkwood"], verts=6, bevel=0.003)
    build_lantern_prop((1.88, 0.0, 1.24), mats, scale=0.58)
    cyl((-1.55, -0.26, 0.52), 0.032, 1.95, mats["planks"], verts=6, bevel=0.003, rot=(-0.22, 1.15, -0.18))
    save_and_export("canopy_boat")

    # =========================================================================
    # 8. 青溪木栈码头 (wooden_pier) — Walkable Timber Pier Extending Over River
    #    Origin at shore connection; extends along -Y in Blender (+Z in Godot) from 0 to 6.4m!
    #    Width: 4.4m (X in [-2.2, 2.2]), Deck top at Z=0.14m
    # =========================================================================
    clear_scene()
    mats = palette()
    pier_len = 6.4
    pier_w = 4.4
    # Heavy longitudinal stringers underneath
    for sx in (-1.85, -0.62, 0.62, 1.85):
        box((sx, -pier_len * 0.5, -0.02), (0.18, pier_len, 0.18), mats["darkwood"], bevel=0.008)
    # Individual weathered timber deck planks for rich silhouette & normal relief
    num_planks = 22
    plank_d = pier_len / num_planks - 0.03
    for i in range(num_planks):
        py = -(i + 0.5) * (pier_len / num_planks)
        box((0.0, py, 0.10), (pier_w, plank_d, 0.08), mats["planks"], bevel=0.006)
    # Deep water pilings & heavy mooring bollards (系船木桩) with rope wraps along both sides
    for py in (-0.8, -2.4, -4.0, -5.6, -6.25):
        for sx in (-2.08, 2.08):
            is_bollard = py in (-2.4, -5.6, -6.25)
            ph = 1.65 if is_bollard else 1.20
            cyl((sx, py, -0.45 + ph * 0.5), 0.14, ph, mats["darkwood"], verts=10, bevel=0.012)
            if is_bollard:
                torus((sx, py, 0.58), 0.15, 0.036, mats["rope"], segs=12, minor_segs=6)
                torus((sx, py, 0.66), 0.15, 0.036, mats["rope"], segs=12, minor_segs=6)
    # Side timber edge curbs & lantern posts at pier entrance and end
    for sx in (-2.12, 2.12):
        box((sx, -pier_len * 0.5, 0.18), (0.14, pier_len, 0.10), mats["darkwood"], bevel=0.008)
    for sx in (-1.95, 1.95):
        cyl((sx, -6.15, 1.28), 0.065, 2.28, mats["crimson"], verts=8, bevel=0.006)
        box((sx * 0.88, -6.15, 2.34), (0.48, 0.08, 0.08), mats["darkwood"], bevel=0.005)
        build_lantern_prop((sx * 0.78, -6.15, 2.02), mats, scale=0.78, red=True)
    # Small cargo crate & coiled mooring rope neatly tucked at east corner
    box((1.58, -1.25, 0.36), (0.54, 0.46, 0.42), mats["planks"], bevel=0.01)
    torus((-1.58, -4.85, 0.19), 0.22, 0.06, mats["rope"], segs=14, minor_segs=6)
    save_and_export("wooden_pier")


if __name__ == "__main__":
    build_all()
