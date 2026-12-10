"""
Blender 4.5.17 LTS Ancient Mortal Town Expansion Pack Builder for 《尘仙纪》 凡居古坊.
Builds 13 modular, beveled, UV-mapped, material-batched Song-Ming Chinese 3D assets:
  1. smithy_forge.glb      (打铁铺)
  2. apothecary_shop.glb   (回春药铺)
  3. ancient_tavern.glb    (望山酒肆)
  4. village_well.glb      (辘轳古井)
  5. stone_mill.glb        (石磨晒谷场)
  6. village_paifang.glb   (凡居古坊牌坊)
  7. ancient_cottage.glb   (青瓦白墙民居)
  8. earth_shrine.glb      (土地祠)
  9. wishing_tree.glb      (红绸祈愿古树)
 10. waterwheel_frame.glb  (水车支架与引水槽)
 11. waterwheel_wheel.glb  (可旋转木水车轮)
 12. lotus_pavilion.glb    (观荷六角亭)
 13. cloth_rack.glb        (古坊染布晾架)
 14. wooden_cart.glb       (古代独轮运粮车)

All meshes receive clean world-scale triplanar box UVs and canonical material names
so Godot 4 binds every asset to ONE shared PBR Albedo+Normal texture library.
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
        "ember": make_mat("Mat_Ember", (1.0, 0.52, 0.14), roughness=0.25, emission=(1.0, 0.46, 0.10), emission_strength=3.2),
        "sack": make_mat("Mat_BurlapSack", (0.74, 0.64, 0.45), roughness=0.92),
        "grain": make_mat("Mat_GoldenGrain", (0.90, 0.76, 0.36), roughness=0.82),
        "chili": make_mat("Mat_ChiliRed", (0.82, 0.19, 0.14), roughness=0.62),
        "herb": make_mat("Mat_HerbGreen", (0.34, 0.52, 0.28), roughness=0.84),
        "bark": make_mat("Mat_PineBark", (0.34, 0.21, 0.15), roughness=0.90),
        "ginkgo_dark": make_mat("Mat_GinkgoDark", (0.76, 0.54, 0.14), roughness=0.82),
        "ginkgo_gold": make_mat("Mat_GinkgoGold", (0.95, 0.76, 0.22), roughness=0.76),
        "cloth_indigo": make_mat("Mat_ClothIndigo", (0.20, 0.36, 0.54), roughness=0.86),
        "cloth_ochre": make_mat("Mat_ClothOchre", (0.82, 0.64, 0.24), roughness=0.86),
        "cloth_madder": make_mat("Mat_ClothMadder", (0.68, 0.24, 0.22), roughness=0.86),
        "water_dark": make_mat("Mat_WaterDark", (0.10, 0.24, 0.28), roughness=0.14, coat=0.80),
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


def apply_box_uvs_and_merge(parts=None):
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
    moving_parts = {obj.name: part for part, (_, objects) in (parts or {}).items() for obj in objects}
    for o in [o for o in bpy.context.scene.objects if o.type == "MESH"]:
        mname = o.data.materials[0].name if o.data.materials else "Default"
        by_mat.setdefault((moving_parts.get(o.name), mname), []).append(o)

    pivots = {}
    for part, (origin, _) in (parts or {}).items():
        pivot = bpy.data.objects.new(part, None)
        bpy.context.collection.objects.link(pivot)
        pivot.location = origin
        pivots[part] = pivot
    bpy.context.view_layer.update()

    for (part, mname), group in by_mat.items():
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

        if part is not None:
            world = merged.matrix_world.copy()
            merged.parent = pivots[part]
            merged.matrix_world = world


def save_and_export(stem: str, parts=None):
    apply_box_uvs_and_merge(parts)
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
                add_curved_tube(gbm, [pts[0] - d * 0.04, pts[0] + d * 0.02], tile_r * 1.12, sides=6)
        for edge_u in (-1.0, 1.0):
            hip = [roof_pt(edge_u, r / seg_t, side, 0.068) for r in range(seg_t + 1)]
            hip[0] += Vector((edge_u * 0.10, side * 0.08, 0.09))
            add_curved_tube(gbm if with_gold else tbm_b, hip, 0.062, sides=5)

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
    box((center_x, center_y, ridge_z), (ridge_len, 0.20, 0.20), mat_ridge, bevel=0.018)
    if with_gold:
        box((center_x, center_y, ridge_z + 0.12), (ridge_len * 0.90, 0.10, 0.06), mat_gold, bevel=0.01)
        for sx in (-1.0, 1.0):
            fx = center_x + sx * ridge_len * 0.49
            box((fx, center_y, ridge_z + 0.19), (0.24, 0.18, 0.28), mat_gold, bevel=0.02)
            box((fx + sx * 0.08, center_y, ridge_z + 0.39), (0.14, 0.12, 0.20), mat_gold, bevel=0.018, rot=(0, sx * 0.35, 0))
    for side in (-1.0, 1.0):
        box((center_x, center_y + side * depth * 0.56, eaves_z - 0.07), (width * 1.04, 0.13, 0.14), mat_timber, bevel=0.012)


def build_lattice_window(center, width, height, depth, rot_z, mat_frame, mat_paper):
    c = Vector(center)
    def rpos(lx, ly, lz):
        ca, sa = math.cos(rot_z), math.sin(rot_z)
        return (c.x + lx * ca - ly * sa, c.y + lx * sa + ly * ca, c.z + lz)

    box(rpos(0, 0.02, 0), (width - 0.06, 0.02, height - 0.06), mat_paper, bevel=0.0, rot=(0, 0, rot_z))
    bar = 0.055
    for z in (-height * 0.5 + bar * 0.5, height * 0.5 - bar * 0.5):
        box(rpos(0, 0, z), (width, depth, bar), mat_frame, bevel=0.005, rot=(0, 0, rot_z))
    for x in (-width * 0.5 + bar * 0.5, width * 0.5 - bar * 0.5):
        box(rpos(x, 0, 0), (bar, depth, height), mat_frame, bevel=0.005, rot=(0, 0, rot_z))
    for frac in (-0.22, 0.22):
        box(rpos(0, -0.008, height * frac), (width - bar, depth * 0.72, 0.028), mat_frame, bevel=0.003, rot=(0, 0, rot_z))
        box(rpos(width * frac, -0.008, 0), (0.028, depth * 0.72, height - bar), mat_frame, bevel=0.003, rot=(0, 0, rot_z))


def build_lantern_prop(loc, mats, scale=1.0, red=False):
    x, y, z = loc
    cyl((x, y, z + 0.25 * scale), 0.018 * scale, 0.20 * scale, mats["darkwood"], verts=6, bevel=0.0)
    cyl((x, y, z + 0.14 * scale), 0.18 * scale, 0.055 * scale, mats["darkwood"], verts=6, bevel=0.006)
    cyl((x, y, z - 0.20 * scale), 0.15 * scale, 0.05 * scale, mats["darkwood"], verts=6, bevel=0.006)
    cyl((x, y, z - 0.03 * scale), 0.14 * scale, 0.30 * scale, mats["red_lantern"] if red else mats["silk"], verts=8, bevel=0.005)
    cyl((x, y, z - 0.33 * scale), 0.028 * scale, 0.16 * scale, mats["tassel"], verts=6, bevel=0.0)


def build_plaque_frame(py, pz, width, height, mats, tilt_deg=24.0):
    ang = -math.radians(tilt_deg)
    ny, nz = math.cos(math.radians(tilt_deg)), -math.sin(math.radians(tilt_deg))
    box((0, py, pz), (width, 0.075, height), mats["darkwood"], bevel=0.01, rot=(ang, 0, 0))
    box((0, py + ny * 0.022, pz + nz * 0.022), (width + 0.10, 0.045, height + 0.08), mats["gold"], bevel=0.008, rot=(ang, 0, 0))
    for sx in (-width * 0.36, width * 0.36):
        box((sx, py + 0.26, pz + 0.12), (0.08, 0.48, 0.09), mats["darkwood"], bevel=0.006)


def build_dougong(loc, mats):
    x, y, z = loc
    box((x, y, z), (0.32, 0.32, 0.09), mats["darkwood"], bevel=0.01)
    box((x, y, z + 0.08), (0.50, 0.20, 0.08), mats["crimson"], bevel=0.01)
    box((x, y, z + 0.08), (0.20, 0.50, 0.08), mats["crimson"], bevel=0.01)
    box((x, y, z + 0.16), (0.62, 0.24, 0.09), mats["darkwood"], bevel=0.01)


def build_village_well():
    clear_scene()
    mats = palette()
    # Circular flagstone apron
    cyl((0, 0, 0.05), 1.65, 0.10, mats["coping"], verts=16, bevel=0.015)
    # Stone well rim (outer wall + dark water inside + coping ring)
    cyl((0, 0, 0.46), 0.88, 0.78, mats["granite"], verts=16, bevel=0.025)
    torus((0, 0, 0.86), 0.80, 0.13, mats["coping"], segs=20, minor_segs=8)
    cyl((0, 0, 0.58), 0.66, 0.10, mats["water_dark"], verts=14, bevel=0.0)
    # Twin timber A-frame posts supporting windlass & pitched wooden canopy
    for sx in (-0.98, 0.98):
        box((sx, 0, 1.18), (0.14, 0.16, 2.20), mats["darkwood"], bevel=0.012)
        box((sx, 0, 0.26), (0.28, 0.28, 0.32), mats["granite"], bevel=0.015)
    # Windlass axle roller + coiled hemp rope + iron hand-crank
    crank = [
        cyl((0, 0, 1.54), 0.09, 1.98, mats["planks"], verts=10, bevel=0.008, rot=(0, math.pi * 0.5, 0)),
        cyl((0, 0, 1.54), 0.12, 0.52, mats["rope"], verts=12, bevel=0.008, rot=(0, math.pi * 0.5, 0)),
        box((1.12, 0, 1.54), (0.18, 0.05, 0.05), mats["iron"], bevel=0.004),
        box((1.20, 0, 1.38), (0.05, 0.05, 0.36), mats["iron"], bevel=0.004),
        cyl((1.30, 0, 1.22), 0.032, 0.22, mats["planks"], verts=8, bevel=0.004, rot=(0, math.pi * 0.5, 0)),
    ]
    rope = cyl((0, 0, 1.24), 0.018, 0.58, mats["rope"], verts=6, bevel=0.0)
    bucket = [
        cyl((0, 0, 0.96), 0.17, 0.28, mats["planks"], verts=10, bevel=0.008),
        torus((0, 0, 0.88), 0.175, 0.014, mats["iron"], segs=14, minor_segs=5),
    ]
    # Spare wooden bucket beside well
    cyl((1.05, -0.78, 0.26), 0.19, 0.32, mats["planks"], verts=10, bevel=0.008)
    cyl((1.05, -0.78, 0.38), 0.16, 0.04, mats["water_dark"], verts=10, bevel=0.0)
    # Small curved wooden-shingle roof over well
    build_curved_roof(2.25, 1.50, 2.24, mats["roof_tea_a"], mats["roof_tea_b"], mats["gold"], mats["darkwood"], mats["darkwood"], rise=0.64, ribs=9, with_gold=False, lift_corner=0.10)
    save_and_export("village_well", {
        "WellCrank": ((0, 0, 1.54), crank),
        "WellRope": ((0, 0, 1.54), [rope]),
        "WellBucket": ((0, 0, 0.96), bucket),
    })

def build_all():
    # =========================================================================
    # 1. 打铁铺 (smithy_forge) — Open-front ancient blacksmith forge
    # =========================================================================
    clear_scene()
    mats = palette()
    W, D = 4.9, 3.6
    box((0, 0, 0.12), (W + 0.4, D + 0.4, 0.24), mats["granite"], bevel=0.025)
    box((0, 0, 0.26), (W + 0.2, D + 0.2, 0.06), mats["coping"], bevel=0.015)
    # 4 heavy dark timber posts on stone plinths
    for sx in (-2.05, 2.05):
        for sy in (-1.45, 1.45):
            cyl((sx, sy, 0.38), 0.18, 0.18, mats["granite"], verts=8, bevel=0.012)
            cyl((sx, sy, 1.62), 0.11, 2.34, mats["darkwood"], verts=10, bevel=0.008)
    # Rear & left brick/plaster workshop walls (front & right open for airflow & visibility!)
    box((0, 1.42, 1.48), (W - 0.5, 0.22, 2.38), mats["plaster"], bevel=0.012)
    box((0, 1.42, 0.62), (W - 0.46, 0.26, 0.68), mats["granite"], bevel=0.012)
    box((-2.02, 0.12, 1.48), (0.22, D - 0.75, 2.38), mats["plaster"], bevel=0.012)
    # Top timber tie beams
    box((0, -1.45, 2.74), (W - 0.2, 0.18, 0.22), mats["darkwood"], bevel=0.015)
    box((0, 1.45, 2.74), (W - 0.2, 0.18, 0.22), mats["darkwood"], bevel=0.015)
    for sx in (-2.05, 2.05):
        box((sx, 0, 2.74), (0.18, D - 0.4, 0.22), mats["darkwood"], bevel=0.015)

    # Brick forge furnace + glowing fire hearth + tall brick chimney on rear-left
    fx, fy = -1.10, 0.62
    box((fx, fy, 0.76), (1.35, 1.15, 0.96), mats["brick"], bevel=0.02)
    box((fx, fy - 0.06, 1.68), (1.28, 1.05, 0.90), mats["brick"], bevel=0.02)
    # Glowing hearth firebox recess facing front (-Y)
    box((fx, fy - 0.48, 1.12), (0.72, 0.32, 0.46), mats["ember"], bevel=0.01)
    box((fx, fy - 0.56, 1.38), (0.88, 0.18, 0.12), mats["granite"], bevel=0.012)
    box((fx, fy - 0.56, 0.86), (0.88, 0.26, 0.10), mats["granite"], bevel=0.012)
    # Chimney rising above tiled roof
    box((fx, fy + 0.10, 3.38), (0.64, 0.64, 2.75), mats["brick"], bevel=0.02)
    box((fx, fy + 0.10, 4.78), (0.78, 0.78, 0.16), mats["coping"], bevel=0.015)

    # Wooden box bellows (风箱) beside forge
    box((0.28, 0.72, 0.72), (0.98, 0.56, 0.52), mats["planks"], bevel=0.014)
    cyl((0.88, 0.72, 0.72), 0.035, 0.44, mats["darkwood"], verts=8, bevel=0.004, rot=(0, math.pi * 0.5, 0))

    # Heavy tree-stump + iron anvil (铁砧) front-center
    cyl((0.05, -0.48, 0.56), 0.34, 0.58, mats["bark"], verts=10, bevel=0.015)
    box((0.05, -0.48, 0.96), (0.68, 0.32, 0.22), mats["iron"], bevel=0.015)
    cone((0.48, -0.48, 0.98), 0.14, 0.03, 0.30, mats["iron"], verts=8, rot=(0, math.pi * 0.5, 0))
    # Blacksmith hammer resting on anvil
    box((-0.08, -0.52, 1.12), (0.20, 0.10, 0.10), mats["iron"], bevel=0.01)
    cyl((-0.08, -0.68, 1.11), 0.024, 0.36, mats["planks"], verts=8, bevel=0.004, rot=(math.pi * 0.5, 0, 0.2))

    # Water quenching barrel (淬火木桶) + stacked firewood
    cyl((-1.25, -0.78, 0.62), 0.34, 0.68, mats["planks"], verts=12, bevel=0.01)
    cyl((-1.25, -0.78, 0.90), 0.30, 0.06, mats["water_dark"], verts=12, bevel=0.004)
    torus((-1.25, -0.78, 0.48), 0.35, 0.022, mats["iron"], segs=16, minor_segs=6)
    torus((-1.25, -0.78, 0.78), 0.35, 0.022, mats["iron"], segs=16, minor_segs=6)
    for row in range(3):
        for c in range(3 - row):
            cyl((-2.52, -0.75 + c * 0.22 + row * 0.11, 0.24 + row * 0.18), 0.09, 0.85, mats["bark"], verts=8, bevel=0.006, rot=(0, math.pi * 0.5, 0))

    # Weapon & farm-tool rack on right side (农具与铁剑架)
    for ry in (-0.82, 0.25):
        box((1.55, ry, 0.92), (0.12, 0.12, 1.32), mats["darkwood"], bevel=0.008)
    box((1.55, -0.28, 0.56), (0.10, 1.18, 0.08), mats["darkwood"], bevel=0.008)
    box((1.55, -0.28, 1.24), (0.10, 1.18, 0.08), mats["darkwood"], bevel=0.008)
    for idx, wy in enumerate((-0.62, -0.38, -0.14, 0.10)):
        box((1.52, wy, 0.98), (0.04, 0.06, 0.96), mats["iron"], bevel=0.004)
        box((1.52, wy, 0.52), (0.06, 0.18, 0.04), mats["gold" if idx % 2 == 0 else "bronze"], bevel=0.004)

    build_curved_roof(W + 0.2, D + 0.2, 2.86, mats["roof_slate_a"], mats["roof_slate_b"], mats["gold"], mats["ridge"], mats["darkwood"], rise=1.28, ribs=15, with_gold=False)
    build_lantern_prop((1.88, -1.48, 2.26), mats, scale=0.80)
    # Plaque center in Blender: (0, -2.56, 2.58) -> Godot (0, 2.604, 2.615)
    build_plaque_frame(-2.56, 2.58, 1.82, 0.44, mats, tilt_deg=24.0)
    save_and_export("smithy_forge")

    # =========================================================================
    # 2. 回春药铺 (apothecary_shop) — Traditional Chinese Herbalist Shop
    # =========================================================================
    clear_scene()
    mats = palette()
    W, D = 5.0, 3.6
    box((0, 0, 0.16), (W + 0.52, D + 0.52, 0.32), mats["granite"], bevel=0.025)
    box((0, 0, 0.34), (W + 0.58, D + 0.58, 0.08), mats["coping"], bevel=0.018)
    # Front stone step
    box((0, -D * 0.5 - 0.46, 0.12), (2.2, 0.52, 0.24), mats["coping"], bevel=0.015)

    for sx in (-2.12, 2.12):
        for sy in (-1.45, 1.45):
            cyl((sx, sy, 0.46), 0.18, 0.18, mats["granite"], verts=8, bevel=0.012)
            cyl((sx, sy, 1.72), 0.11, 2.38, mats["darkwood"], verts=10, bevel=0.008)

    # Whitewashed plaster walls & warm lattice windows
    box((0, 1.42, 1.60), (W - 0.50, 0.20, 2.42), mats["plaster"], bevel=0.012)
    box((0, 1.42, 0.66), (W - 0.46, 0.24, 0.52), mats["darkwood"], bevel=0.01)
    for sx in (-2.08, 2.08):
        box((sx, 0.25, 1.60), (0.20, D - 0.90, 2.42), mats["plaster"], bevel=0.012)
        build_lattice_window((sx + (0.10 if sx > 0 else -0.10), 0.35, 1.72), 1.15, 0.96, 0.10, (0.5 if sx > 0 else -0.5) * math.pi, mats["darkwood"], mats["paper"])
    # Front side lattice window walls framing central open apothecary doorway
    for sx in (-1.58, 1.58):
        box((sx, -1.42, 1.60), (1.02, 0.18, 2.42), mats["plaster"], bevel=0.01)
        build_lattice_window((sx, -1.50, 1.72), 0.84, 0.92, 0.09, 0.0, mats["darkwood"], mats["paper"])

    # Interior medicine cabinet (百子柜) against rear wall
    box((0, 1.02, 1.42), (3.10, 0.52, 1.98), mats["darkwood"], bevel=0.015)
    for row in range(4):
        for col in range(6):
            dx = -1.20 + col * 0.48
            dz = 0.72 + row * 0.42
            box((dx, 0.74, dz), (0.38, 0.06, 0.32), mats["planks"], bevel=0.006)
            box((dx, 0.70, dz), (0.06, 0.04, 0.05), mats["gold"], bevel=0.003)

    # Front apothecary counter & outdoor herb-display shelves + clay medicine pots
    box((0, -0.52, 0.80), (2.25, 0.68, 0.82), mats["darkwood"], bevel=0.014)
    box((0, -0.52, 1.24), (2.40, 0.78, 0.09), mats["planks"], bevel=0.012)
    for cx in (-0.55, 0.0, 0.55):
        cyl((cx, -0.54, 1.40), 0.10, 0.22, mats["jade"] if cx == 0 else mats["clay_jar"], verts=10, bevel=0.01)
    # Outdoor ceramic medicine shelves left & right of entrance
    for sx in (-1.52, 1.52):
        box((sx, -1.92, 0.62), (0.98, 0.42, 0.62), mats["darkwood"], bevel=0.01)
        box((sx, -1.92, 0.96), (1.06, 0.48, 0.07), mats["planks"], bevel=0.008)
        for jx in (-0.28, 0.02, 0.30):
            cyl((sx + jx, -1.92, 1.12), 0.09, 0.22, mats["clay_jar"] if jx != 0.02 else mats["jade"], verts=10, bevel=0.01)

    # Hanging dried herb bundles (悬草药束) & classic apothecary calabash gourd sign (悬壶)
    for hx in (-1.35, -1.05, -0.75, 0.75, 1.05, 1.35):
        cone((hx, -1.68, 2.38), 0.11, 0.04, 0.48, mats["herb"], verts=8)
        cyl((hx, -1.68, 2.66), 0.02, 0.16, mats["rope"], verts=6, bevel=0.0)
    # Double-bulb gourd hanging under left eave (悬壶济世)
    cyl((-2.02, -1.78, 2.32), 0.11, 0.22, mats["grain"], verts=10, bevel=0.03)
    cyl((-2.02, -1.78, 2.08), 0.16, 0.28, mats["grain"], verts=10, bevel=0.04)
    cyl((-2.02, -1.78, 2.56), 0.02, 0.30, mats["tassel"], verts=6, bevel=0.0)

    build_curved_roof(W + 0.2, D + 0.2, 2.94, mats["roof_teal_a"], mats["roof_teal_b"], mats["gold"], mats["ridge"], mats["darkwood"], rise=1.32, ribs=15, with_gold=True)
    build_lantern_prop((2.00, -1.72, 2.34), mats, scale=0.80)
    build_plaque_frame(-2.58, 2.66, 1.90, 0.46, mats, tilt_deg=24.0)
    save_and_export("apothecary_shop")

    # =========================================================================
    # 3. 望山酒肆 (ancient_tavern) — Grand 2-Story Ancient Chinese Wine Tavern
    # =========================================================================
    clear_scene()
    mats = palette()
    W, D = 6.2, 4.3
    # Stone podium + front steps
    box((0, 0, 0.18), (W + 0.64, D + 0.64, 0.36), mats["granite"], bevel=0.028)
    box((0, 0, 0.39), (W + 0.72, D + 0.72, 0.09), mats["coping"], bevel=0.02)
    for step in range(2):
        sh = 0.16 * (step + 1)
        box((0, -D * 0.5 - 0.72 + step * 0.32, sh * 0.5), (2.9, 0.36, sh), mats["coping"], bevel=0.015)

    # First-floor crimson pillars & white plaster walls
    col_x, col_y = W * 0.5 - 0.36, D * 0.5 - 0.36
    for sx in (-col_x, -1.15, 1.15, col_x):
        cyl((sx, -col_y, 0.52), 0.19, 0.18, mats["granite"], verts=8, bevel=0.012)
        cyl((sx, -col_y, 1.82), 0.12, 2.42, mats["crimson"], verts=10, bevel=0.008)
    for sx in (-col_x, col_x):
        cyl((sx, col_y, 0.52), 0.19, 0.18, mats["granite"], verts=8, bevel=0.012)
        cyl((sx, col_y, 1.82), 0.12, 2.42, mats["crimson"], verts=10, bevel=0.008)

    box((0, col_y - 0.06, 1.78), (W - 0.60, 0.22, 2.52), mats["plaster"], bevel=0.012)
    for sx in (-1.0, 1.0):
        box((sx * (col_x - 0.06), 0.20, 1.78), (0.20, D - 0.90, 2.52), mats["plaster"], bevel=0.012)
        build_lattice_window((sx * (col_x + 0.04), 0.25, 1.90), 1.25, 1.04, 0.10, sx * math.pi * 0.5, mats["darkwood"], mats["paper"])
    for sx in (-1.98, 1.98):
        box((sx, -col_y + 0.06, 1.78), (1.35, 0.18, 2.50), mats["plaster"], bevel=0.01)
        build_lattice_window((sx, -col_y - 0.02, 1.90), 1.06, 1.02, 0.09, 0.0, mats["darkwood"], mats["paper"])

    # Lower porch roof overhang (一楼腰檐)
    build_curved_roof(W + 0.35, D + 0.45, 3.10, mats["roof_teal_a"], mats["roof_teal_b"], mats["gold"], mats["ridge"], mats["darkwood"], rise=0.82, ribs=17, with_gold=False, lift_corner=0.18)

    # Second floor timber loft + carved front balcony railing + glowing windows
    W2, D2 = 5.3, 3.5
    box((0, 0.10, 4.78), (W2, D2, 1.92), mats["plaster"], bevel=0.014)
    for sx in (-W2 * 0.48, -1.15, 1.15, W2 * 0.48):
        box((sx, -D2 * 0.5 + 0.10, 4.78), (0.16, 0.16, 1.96), mats["darkwood"], bevel=0.01)
    for wx in (-1.85, 0.0, 1.85):
        build_lattice_window((wx, -D2 * 0.5 + 0.02, 4.86), 1.12, 0.98, 0.10, 0.0, mats["darkwood"], mats["paper"])
    # Second floor carved balcony handrail
    box((0, -D2 * 0.5 - 0.14, 4.26), (W2 + 0.18, 0.10, 0.10), mats["crimson"], bevel=0.008)
    for rx in (-2.4, -1.6, -0.8, 0.0, 0.8, 1.6, 2.4):
        box((rx, -D2 * 0.5 - 0.14, 3.98), (0.07, 0.07, 0.48), mats["darkwood"], bevel=0.005)
    # 4 glowing crimson lanterns along the 2nd floor eaves!
    for lx in (-2.25, -0.78, 0.78, 2.25):
        build_lantern_prop((lx, -D2 * 0.5 - 0.32, 5.26), mats, scale=0.82, red=True)

    # Grand upper Song-Ming roof
    build_curved_roof(W2 + 0.4, D2 + 0.4, 5.76, mats["roof_teal_a"], mats["roof_teal_b"], mats["gold"], mats["ridge"], mats["darkwood"], rise=1.55, ribs=17, with_gold=True)

    # Stacked red-cloth-sealed earthenware wine jars (坛装老酒) flanking entrance
    for jx, jy, jz in [(-2.35, -2.55, 0.36), (-1.85, -2.62, 0.36), (-2.12, -2.58, 0.84), (2.25, -2.55, 0.36), (1.76, -2.62, 0.36)]:
        cyl((jx, jy, jz), 0.24, 0.48, mats["clay_jar"], verts=12, bevel=0.04)
        cyl((jx, jy, jz + 0.26), 0.15, 0.09, mats["tassel"], verts=10, bevel=0.01)

    # Tall bamboo wine banner pole (酒幌子) on front-left corner
    cyl((-3.25, -2.40, 2.45), 0.055, 4.90, mats["darkwood"], verts=8, bevel=0.005)
    box((-3.25, -2.40, 4.78), (0.95, 0.07, 0.07), mats["darkwood"], bevel=0.006)
    box((-3.55, -2.40, 3.92), (0.64, 0.04, 1.56), mats["parchment"], bevel=0.004)
    box((-3.55, -2.40, 4.68), (0.68, 0.06, 0.10), mats["tassel"], bevel=0.004)
    box((-3.55, -2.40, 3.16), (0.68, 0.06, 0.10), mats["tassel"], bevel=0.004)
    # Red diamond emblem in center of wine banner
    box((-3.55, -2.42, 3.96), (0.34, 0.03, 0.34), mats["tassel"], bevel=0.003, rot=(0, math.pi * 0.25, 0))

    # Outdoor timber dining table & benches in front-right
    tx, ty = 1.65, -3.55
    box((tx, ty, 0.36), (1.10, 0.78, 0.62), mats["darkwood"], bevel=0.012)
    box((tx, ty, 0.71), (1.30, 0.94, 0.08), mats["planks"], bevel=0.012)
    cyl((tx - 0.18, ty, 0.86), 0.09, 0.20, mats["clay_jar"], verts=10, bevel=0.01)
    cyl((tx + 0.18, ty + 0.12, 0.80), 0.05, 0.09, mats["jade"], verts=8, bevel=0.006)
    for by in (ty - 0.78, ty + 0.78):
        box((tx, by, 0.24), (1.12, 0.30, 0.42), mats["planks"], bevel=0.01)

    # Plaque center in Blender: (0, -3.02, 2.86) -> Godot (0, 2.884, 3.075)
    build_plaque_frame(-3.02, 2.86, 2.15, 0.52, mats, tilt_deg=24.0)
    save_and_export("ancient_tavern")

    # =========================================================================
    # 4. 辘轳古井 (village_well) — Ancient Stone Crank-Pulley Well
    # =========================================================================
    build_village_well()

    # =========================================================================
    # 5. 石磨与晒谷架 (stone_mill) — Ancient Stone Mill & Grain/Chili Drying Rack
    # =========================================================================
    clear_scene()
    mats = palette()
    # Left: Stone Millstone on timber base (centered around X = -1.65)
    mx = -1.65
    cyl((mx, 0, 0.04), 1.05, 0.08, mats["coping"], verts=14, bevel=0.012)
    for ang in (0, math.pi * 0.5, math.pi, math.pi * 1.5):
        box((mx + math.cos(ang) * 0.42, math.sin(ang) * 0.42, 0.34), (0.14, 0.14, 0.58), mats["darkwood"], bevel=0.01)
    cyl((mx, 0, 0.70), 0.68, 0.18, mats["coping"], verts=18, bevel=0.018)
    cyl((mx, 0, 0.94), 0.52, 0.30, mats["granite"], verts=18, bevel=0.022)
    # Grain pouring ring & wooden mill handle (磨拐)
    torus((mx, 0, 0.80), 0.58, 0.05, mats["grain"], segs=18, minor_segs=6)
    box((mx + 0.58, 0, 0.96), (0.28, 0.08, 0.08), mats["planks"], bevel=0.006)
    cyl((mx + 0.70, 0, 1.12), 0.04, 0.36, mats["planks"], verts=8, bevel=0.005)
    # Burlap rice sack next to mill
    box((mx - 0.78, -0.58, 0.32), (0.48, 0.44, 0.56), mats["sack"], bevel=0.06)

    # Right: Timber sun-drying trestle table with 3 bamboo trays (rice & red chilies) (X = +1.35)
    rx = 1.35
    for lx in (rx - 1.35, rx + 1.35):
        for ly in (-0.42, 0.42):
            box((lx, ly, 0.38), (0.10, 0.10, 0.76), mats["darkwood"], bevel=0.008)
    box((rx, 0, 0.76), (3.15, 1.02, 0.08), mats["planks"], bevel=0.01)
    for idx, tx in enumerate((rx - 1.00, rx, rx + 1.00)):
        cyl((tx, 0, 0.83), 0.44, 0.06, mats["sack"], verts=14, bevel=0.008)
        torus((tx, 0, 0.87), 0.44, 0.032, mats["planks"], segs=18, minor_segs=6)
        fill = mats["chili"] if idx == 2 else mats["grain"]
        cyl((tx, 0, 0.86), 0.38, 0.05, fill, verts=14, bevel=0.01)
    # Two extra drying trays laid on flagstone ground in front
    for tx, ty, is_chili in [(rx - 0.65, -1.05, False), (rx + 0.72, -1.02, True)]:
        cyl((tx, ty, 0.04), 0.46, 0.06, mats["sack"], verts=14, bevel=0.008)
        torus((tx, ty, 0.08), 0.46, 0.032, mats["planks"], segs=18, minor_segs=6)
        cyl((tx, ty, 0.07), 0.40, 0.05, mats["chili"] if is_chili else mats["grain"], verts=14, bevel=0.01)
    save_and_export("stone_mill")

    # =========================================================================
    # 6. 凡居古坊牌坊 (village_paifang) — Grand 3-Bay Ancient Village Archway
    #    Central opening X in [-2.3, +2.3] (4.6m wide walkable gate!)
    # =========================================================================
    clear_scene()
    mats = palette()
    pillars = [(-4.15, 3.65), (-2.38, 4.85), (2.38, 4.85), (4.15, 3.65)]
    for px, ph in pillars:
        # Carved granite drum-stone base (抱鼓石)
        box((px, 0, 0.24), (0.62, 0.92, 0.48), mats["granite"], bevel=0.025)
        box((px, 0, 0.54), (0.48, 0.62, 0.16), mats["coping"], bevel=0.018)
        # Crimson timber pillar
        cyl((px, 0, 0.58 + ph * 0.5), 0.15, ph, mats["crimson"], verts=12, bevel=0.008)
        build_dougong((px, 0, 0.58 + ph - 0.14), mats)

    # Crossbeams across central span & flanking side spans
    box((0, 0, 4.20), (4.85, 0.28, 0.30), mats["crimson"], bevel=0.016)
    box((0, 0, 4.92), (4.85, 0.26, 0.28), mats["darkwood"], bevel=0.014)
    for sx in (-1.0, 1.0):
        cx = sx * 3.26
        box((cx, 0, 3.45), (1.85, 0.24, 0.24), mats["crimson"], bevel=0.014)
        box((cx, 0, 3.92), (1.85, 0.22, 0.22), mats["darkwood"], bevel=0.012)
        # Hanging red lanterns inside flanking bays
        build_lantern_prop((cx, 0, 2.86), mats, scale=0.88, red=True)

    # Central tall curved roof + twin flanking lower roofs (三楼牌坊)
    build_curved_roof(5.20, 1.55, 5.42, mats["roof_teal_a"], mats["roof_teal_b"], mats["gold"], mats["ridge"], mats["darkwood"], rise=1.08, ribs=15, with_gold=True, center_x=0.0)
    build_curved_roof(2.15, 1.32, 4.24, mats["roof_teal_a"], mats["roof_teal_b"], mats["gold"], mats["ridge"], mats["darkwood"], rise=0.76, ribs=9, with_gold=True, center_x=-3.26)
    build_curved_roof(2.15, 1.32, 4.24, mats["roof_teal_a"], mats["roof_teal_b"], mats["gold"], mats["ridge"], mats["darkwood"], rise=0.76, ribs=9, with_gold=True, center_x=3.26)

    # Plaque frame mounted cleanly between central crossbeams (front & visible!)
    # Plaque center in Blender: (0, -0.34, 4.56) -> Godot (0, 4.575, 0.39)
    ang10 = -math.radians(10)
    ny10, nz10 = math.cos(math.radians(10)), -math.sin(math.radians(10))
    box((0, -0.34, 4.56), (2.35, 0.09, 0.62), mats["darkwood"], bevel=0.012, rot=(ang10, 0, 0))
    box((0, -0.34 + ny10 * 0.025, 4.56 + nz10 * 0.025), (2.48, 0.05, 0.72), mats["gold"], bevel=0.008, rot=(ang10, 0, 0))
    save_and_export("village_paifang")

    # =========================================================================
    # 7. 青瓦白墙民居 (ancient_cottage) — White-Plaster & Grey-Tile Village House
    # =========================================================================
    clear_scene()
    mats = palette()
    W, D = 4.8, 3.4
    box((0, 0, 0.14), (W + 0.44, D + 0.44, 0.28), mats["granite"], bevel=0.024)
    box((0, 0, 0.30), (W + 0.48, D + 0.48, 0.07), mats["coping"], bevel=0.015)
    # Main whitewashed plaster walls + dark timber corner posts & base wainscot
    box((0, 0, 1.56), (W, D, 2.46), mats["plaster"], bevel=0.014)
    box((0, 0, 0.56), (W + 0.05, D + 0.05, 0.46), mats["granite"], bevel=0.012)
    for sx in (-W * 0.5, W * 0.5):
        for sy in (-D * 0.5, D * 0.5):
            box((sx, sy, 1.56), (0.18, 0.18, 2.52), mats["darkwood"], bevel=0.01)
    # Front carved wooden double door + stone stoop
    box((0, -D * 0.5 - 0.04, 1.24), (1.16, 0.12, 1.82), mats["darkwood"], bevel=0.012)
    box((0, -D * 0.5 - 0.08, 1.24), (0.98, 0.08, 1.66), mats["planks"], bevel=0.008)
    box((0, -D * 0.5 - 0.36, 0.12), (1.50, 0.44, 0.24), mats["coping"], bevel=0.015)
    # Warm glowing lattice windows flanking front door & sides
    build_lattice_window((-1.48, -D * 0.5 - 0.04, 1.68), 0.96, 0.88, 0.09, 0.0, mats["darkwood"], mats["paper"])
    build_lattice_window((1.48, -D * 0.5 - 0.04, 1.68), 0.96, 0.88, 0.09, 0.0, mats["darkwood"], mats["paper"])
    for sx in (-1.0, 1.0):
        build_lattice_window((sx * (W * 0.5 + 0.04), 0.0, 1.68), 1.02, 0.86, 0.09, sx * math.pi * 0.5, mats["darkwood"], mats["paper"])
    # Small brick kitchen chimney at rear corner
    box((1.55, 1.15, 3.25), (0.48, 0.48, 2.20), mats["brick"], bevel=0.016)
    box((1.55, 1.15, 4.38), (0.60, 0.60, 0.12), mats["coping"], bevel=0.012)
    # Side large clay water vat (大水缸) & stacked firewood
    cyl((-2.72, -0.82, 0.42), 0.34, 0.72, mats["clay_jar"], verts=12, bevel=0.03)
    cyl((-2.72, -0.82, 0.74), 0.28, 0.05, mats["water_dark"], verts=12, bevel=0.0)
    build_curved_roof(W + 0.32, D + 0.32, 2.86, mats["roof_slate_a"], mats["roof_slate_b"], mats["gold"], mats["ridge"], mats["darkwood"], rise=1.28, ribs=15, with_gold=False, lift_corner=0.20)
    build_lantern_prop((0.92, -D * 0.5 - 0.28, 2.18), mats, scale=0.72)
    save_and_export("ancient_cottage")

    # =========================================================================
    # 8. 土地祠 (earth_shrine) — Village Earth God Shrine with Incense Burner
    # =========================================================================
    clear_scene()
    mats = palette()
    # Two-tier granite stone platform
    box((0, 0, 0.14), (2.35, 2.15, 0.28), mats["granite"], bevel=0.022)
    box((0, 0, 0.36), (1.92, 1.72, 0.18), mats["coping"], bevel=0.018)
    # Shrine stone body + recessed warm candle alcove
    box((0, 0.18, 1.18), (1.42, 1.16, 1.48), mats["granite"], bevel=0.02)
    box((0, -0.34, 1.12), (0.86, 0.24, 1.02), mats["darkwood"], bevel=0.012)
    # Warm glowing miniature shrine tablet & red candles inside niche
    box((0, -0.38, 1.08), (0.28, 0.08, 0.58), mats["gold"], bevel=0.008)
    for cx in (-0.26, 0.26):
        cyl((cx, -0.44, 0.84), 0.04, 0.22, mats["tassel"], verts=8, bevel=0.004)
        cyl((cx, -0.44, 0.99), 0.032, 0.08, mats["ember"], verts=8, bevel=0.004)
    # Twin small carved front stone columns
    for sx in (-0.64, 0.64):
        cyl((sx, -0.62, 1.16), 0.08, 1.44, mats["coping"], verts=8, bevel=0.008)
    # Stone offering table + three-legged bronze incense burner (香炉) out front
    box((0, -1.04, 0.62), (0.98, 0.44, 0.42), mats["granite"], bevel=0.015)
    cyl((0, -1.04, 0.96), 0.18, 0.24, mats["bronze"], verts=12, bevel=0.014)
    torus((0, -1.04, 1.08), 0.17, 0.026, mats["gold"], segs=16, minor_segs=6)
    cyl((0, -1.04, 1.06), 0.12, 0.04, mats["ember"], verts=8, bevel=0.0)
    # Incense sticks sticking upright
    for ix in (-0.04, 0.0, 0.04):
        cyl((ix, -1.04, 1.24), 0.01, 0.30, mats["tassel"], verts=5, bevel=0.0)
    # Miniature upturned tiled shrine roof
    build_curved_roof(1.96, 1.72, 1.96, mats["roof_slate_a"], mats["roof_slate_b"], mats["gold"], mats["ridge"], mats["darkwood"], rise=0.72, ribs=9, with_gold=True, center_y=-0.02, lift_corner=0.22)
    save_and_export("earth_shrine")

    # =========================================================================
    # 9. 红绸祈愿古树 (wishing_tree) — Ancient Ginkgo Tree with Red Prayer Ribbons
    # =========================================================================
    clear_scene()
    mats = palette()
    # Low octagonal stone tree-ring bench around trunk base
    cyl((0, 0, 0.22), 1.38, 0.44, mats["granite"], verts=8, bevel=0.02)
    torus((0, 0, 0.45), 1.28, 0.11, mats["coping"], segs=16, minor_segs=6)

    # Gnarled sweeping trunk + 5 wide branches
    trunk_bm = bmesh.new()
    trunk_pts = [
        Vector((0, 0, 0.2)), Vector((0.08, 0.05, 1.05)),
        Vector((-0.06, 0.08, 1.95)), Vector((0.10, -0.04, 2.85)),
        Vector((0.04, -0.06, 3.65)),
    ]
    add_curved_tube(trunk_bm, trunk_pts, 0.34, sides=8)
    branches = [
        ([Vector((0.05, 0.04, 2.05)), Vector((0.95, 0.25, 2.48)), Vector((1.88, 0.42, 2.75))], 0.14),
        ([Vector((-0.04, 0.06, 2.25)), Vector((-0.98, 0.18, 2.66)), Vector((-1.85, 0.24, 2.90))], 0.14),
        ([Vector((0.04, -0.04, 2.45)), Vector((0.45, -1.15, 2.84)), Vector((0.88, -1.78, 3.02))], 0.12),
        ([Vector((-0.02, 0.08, 2.65)), Vector((-0.55, 1.10, 3.05)), Vector((-0.98, 1.65, 3.22))], 0.12),
        ([Vector((0.08, -0.05, 3.05)), Vector((0.82, -0.65, 3.55)), Vector((1.42, -0.95, 3.85))], 0.11),
    ]
    for pts, rad in branches:
        add_curved_tube(trunk_bm, pts, rad, sides=7)
    bmesh.ops.recalc_face_normals(trunk_bm, faces=trunk_bm.faces)
    tm = bpy.data.meshes.new("AncientTrunk")
    trunk_bm.to_mesh(tm)
    trunk_bm.free()
    to = bpy.data.objects.new("AncientTrunk", tm)
    bpy.context.collection.objects.link(to)
    to.data.materials.append(mats["bark"])
    smooth(to)

    # Golden autumn ginkgo cloud canopy pads
    pads = [
        (1.85, 0.40, 2.95, 1.38),
        (-1.80, 0.22, 3.10, 1.42),
        (0.86, -1.70, 3.18, 1.25),
        (-0.92, 1.58, 3.38, 1.28),
        (1.32, -0.88, 4.02, 1.22),
        (-0.85, -0.95, 3.72, 1.18),
        (0.75, 1.05, 3.88, 1.18),
        (0.05, -0.05, 4.45, 1.45),
        (0.0, 0.0, 5.02, 0.98),
    ]
    for idx, (px, py, pz, rad) in enumerate(pads):
        bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=1.0, location=(px, py, pz))
        o1 = bpy.context.active_object
        o1.scale = (rad, rad * 0.84, 0.48)
        o1.rotation_euler = (0, 0, idx * 0.7)
        bpy.ops.object.transform_apply(scale=True)
        o1.data.materials.append(mats["ginkgo_dark"])

        bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=1.0, location=(px - 0.05, py, pz + 0.26))
        o2 = bpy.context.active_object
        o2.scale = (rad * 0.86, rad * 0.72, 0.30)
        o2.rotation_euler = (0, 0, idx * 0.7)
        bpy.ops.object.transform_apply(scale=True)
        o2.data.materials.append(mats["ginkgo_gold"])

    # Hanging crimson silk prayer ribbons (红绸祈愿带) dangling from the lower branches!
    ribbon_locs = [
        (1.42, 0.28, 2.34, 0.14), (1.76, -0.15, 2.40, -0.10),
        (-1.38, 0.16, 2.44, -0.12), (-1.72, -0.22, 2.52, 0.15),
        (0.68, -1.42, 2.52, 0.18), (1.02, -1.18, 2.60, -0.14),
        (-0.72, -1.12, 2.66, 0.12), (0.38, 1.18, 2.68, -0.16),
        (-0.88, 1.25, 2.64, 0.10), (1.15, 0.85, 2.58, -0.12),
    ]
    for rx, ry, rz, tilt in ribbon_locs:
        box((rx, ry, rz), (0.09, 0.03, 0.76), mats["tassel"], bevel=0.004, rot=(tilt, tilt * 0.6, rx))
        box((rx + 0.02, ry, rz - 0.36), (0.06, 0.03, 0.16), mats["gold"], bevel=0.002, rot=(tilt, 0, rx))
    save_and_export("wishing_tree")

    # =========================================================================
    # 10 & 11. 溪畔木水车 (waterwheel_frame + waterwheel_wheel)
    # =========================================================================
    clear_scene()
    mats = palette()
    # Heavy A-frame timber trestle straddling the wheel (axle height Z = 1.65)
    for sx in (-0.52, 0.52):
        box((sx, -0.68, 0.88), (0.14, 0.16, 1.95), mats["darkwood"], bevel=0.01, rot=(0.34, 0, 0))
        box((sx, 0.68, 0.88), (0.14, 0.16, 1.95), mats["darkwood"], bevel=0.01, rot=(-0.34, 0, 0))
        box((sx, 0, 1.68), (0.18, 0.42, 0.20), mats["darkwood"], bevel=0.012)
    # Elevated wooden/bamboo irrigation flume trough (引水槽) running south (-Y in Blender -> +Z in Godot)
    box((0.76, -1.55, 2.48), (0.34, 3.40, 0.16), mats["planks"], bevel=0.008)
    for sx in (0.60, 0.92):
        box((sx, -1.55, 2.62), (0.06, 3.40, 0.20), mats["darkwood"], bevel=0.006)
    for py in (-0.85, -2.55):
        box((0.76, py, 1.24), (0.14, 0.14, 2.46), mats["darkwood"], bevel=0.008)
    save_and_export("waterwheel_frame")

    clear_scene()
    mats = palette()
    # Spoked wheel centered at origin (so Godot rotates it smoothly around X axis!)
    R = 1.85
    cyl((0, 0, 0), 0.16, 1.18, mats["darkwood"], verts=12, bevel=0.01, rot=(0, math.pi * 0.5, 0))
    for sx in (-0.28, 0.28):
        torus((sx, 0, 0), R, 0.085, mats["planks"], rot=(0, math.pi * 0.5, 0), segs=24, minor_segs=8)
        torus((sx, 0, 0), R * 0.62, 0.055, mats["darkwood"], rot=(0, math.pi * 0.5, 0), segs=20, minor_segs=6)
    num_spokes = 12
    for i in range(num_spokes):
        ang = i * math.pi * 2.0 / num_spokes
        cy, cz = math.cos(ang), math.sin(ang)
        # Twin radial spokes
        for sx in (-0.28, 0.28):
            box((sx, cy * R * 0.5, cz * R * 0.5), (0.07, R, 0.09), mats["darkwood"], bevel=0.006, rot=(ang, 0, 0))
        # Paddle blade & bamboo scoop bucket along outer rim
        box((0, cy * (R + 0.08), cz * (R + 0.08)), (0.64, 0.34, 0.06), mats["planks"], bevel=0.006, rot=(ang, 0, 0))
        cyl((0.36, cy * R, cz * R), 0.085, 0.28, mats["herb"], verts=8, bevel=0.006, rot=(ang + 0.45, 0, 0))
    save_and_export("waterwheel_wheel")

    # =========================================================================
    # 12. 观荷六角亭 (lotus_pavilion) — Hexagonal Lakeside Viewing Pavilion
    # =========================================================================
    clear_scene()
    mats = palette()
    PR = 1.62
    # Waterside timber stilt deck + stone foundation
    cyl((0, 0, 0.18), PR + 0.26, 0.36, mats["granite"], verts=6, bevel=0.02)
    cyl((0, 0, 0.40), PR + 0.18, 0.09, mats["planks"], verts=6, bevel=0.015)
    # 6 crimson corner columns + waist railings (leaving 1 entry side open toward +X/+Y)
    for i in range(6):
        ang = i * math.pi / 3.0 + math.pi / 6.0
        px, py = math.cos(ang) * (PR - 0.12), math.sin(ang) * (PR - 0.12)
        cyl((px, py, 0.52), 0.14, 0.16, mats["granite"], verts=6, bevel=0.01)
        cyl((px, py, 1.62), 0.09, 2.08, mats["crimson"], verts=10, bevel=0.006)
        # Railings between adjacent columns (leave side 0 open for access)
        if i != 0:
            nang = (i + 1) * math.pi / 3.0 + math.pi / 6.0
            nx, ny = math.cos(nang) * (PR - 0.12), math.sin(nang) * (PR - 0.12)
            mx, my = (px + nx) * 0.5, (py + ny) * 0.5
            yaw = math.atan2(ny - py, nx - px)
            seg_len = math.hypot(nx - px, ny - py)
            box((mx, my, 0.96), (seg_len, 0.09, 0.08), mats["crimson"], bevel=0.006, rot=(0, 0, yaw))
            box((mx, my, 0.68), (seg_len, 0.16, 0.08), mats["planks"], bevel=0.006, rot=(0, 0, yaw))
    # Hexagonal upturned pagoda roof (tiered cones + 6 upturned hip ribs + gold lotus finial)
    cone((0, 0, 3.06), PR + 0.72, 0.95, 0.76, mats["roof_teal_a"], verts=6, rot=(0, 0, math.pi / 6.0))
    cone((0, 0, 3.76), 1.02, 0.14, 0.78, mats["roof_teal_b"], verts=6, rot=(0, 0, math.pi / 6.0))
    # 6 upturned corner hip ridges
    hip_bm = bmesh.new()
    for i in range(6):
        ang = i * math.pi / 3.0 + math.pi / 6.0
        ca, sa = math.cos(ang), math.sin(ang)
        pts = [
            Vector((ca * (PR + 0.78), sa * (PR + 0.78), 2.86)),
            Vector((ca * (PR + 0.22), sa * (PR + 0.22), 2.94)),
            Vector((ca * 0.85, sa * 0.85, 3.50)),
            Vector((ca * 0.14, sa * 0.14, 4.14)),
        ]
        add_curved_tube(hip_bm, pts, 0.055, sides=5)
    bmesh.ops.recalc_face_normals(hip_bm, faces=hip_bm.faces)
    hm = bpy.data.meshes.new("PavilionHips")
    hip_bm.to_mesh(hm)
    hip_bm.free()
    ho = bpy.data.objects.new("PavilionHips", hm)
    bpy.context.collection.objects.link(ho)
    ho.data.materials.append(mats["gold"])
    smooth(ho)
    # Golden lotus finial (宝顶) & central hanging warm silk lantern
    cyl((0, 0, 4.28), 0.14, 0.24, mats["gold"], verts=10, bevel=0.02)
    cone((0, 0, 4.54), 0.10, 0.01, 0.30, mats["gold"], verts=10)
    build_lantern_prop((0, 0, 2.28), mats, scale=0.84)
    save_and_export("lotus_pavilion")

    # =========================================================================
    # 13. 古坊染布晾架 (cloth_rack) — Traditional Dyed-Cloth Drying Frames
    # =========================================================================
    clear_scene()
    mats = palette()
    racks = [(-0.72, 0.0, mats["cloth_indigo"]), (0.0, 0.18, mats["cloth_ochre"]), (0.72, -0.10, mats["cloth_madder"])]
    for rx, ry, cmat in racks:
        # Timber posts + horizontal pole
        for sy in (-0.98, 0.98):
            box((rx, ry + sy, 1.32), (0.09, 0.09, 2.64), mats["darkwood"], bevel=0.008)
            box((rx, ry + sy, 0.26), (0.48, 0.08, 0.10), mats["darkwood"], bevel=0.006)
        cyl((rx, ry, 2.52), 0.045, 2.24, mats["planks"], verts=8, bevel=0.005, rot=(math.pi * 0.5, 0, 0))
        # Draped cloth panel hanging over both sides of the pole with gentle wave
        box((rx - 0.05, ry, 1.56), (0.035, 1.52, 1.88), cmat, bevel=0.004, rot=(0, 0.05, 0))
        box((rx + 0.05, ry, 1.62), (0.035, 1.52, 1.76), cmat, bevel=0.004, rot=(0, -0.05, 0))
        cyl((rx, ry, 2.53), 0.055, 1.54, cmat, verts=8, bevel=0.005, rot=(math.pi * 0.5, 0, 0))
    save_and_export("cloth_rack")

    # =========================================================================
    # 14. 古代独轮运粮车 (wooden_cart) — Ancient Wooden Grain Handcart
    # =========================================================================
    clear_scene()
    mats = palette()
    # Two long shafts + slatted cargo bed + rear resting legs
    for sy in (-0.42, 0.42):
        box((0.0, sy, 0.46), (2.25, 0.08, 0.08), mats["darkwood"], bevel=0.006)
    box((0.12, 0.0, 0.52), (1.32, 0.96, 0.07), mats["planks"], bevel=0.008)
    for sx in (-0.54, 0.78):
        box((sx, 0.0, 0.72), (0.07, 0.96, 0.34), mats["darkwood"], bevel=0.006)
    for sy in (-0.44, 0.44):
        box((0.12, sy, 0.72), (1.32, 0.06, 0.34), mats["planks"], bevel=0.006)
        box((-0.62, sy, 0.24), (0.08, 0.08, 0.44), mats["darkwood"], bevel=0.006)
    # Pair of spoked wooden wheels flanking cargo bed
    for sy in (-0.54, 0.54):
        torus((0.28, sy, 0.42), 0.40, 0.042, mats["darkwood"], rot=(math.pi * 0.5, 0, 0), segs=18, minor_segs=6)
        cyl((0.28, sy, 0.42), 0.08, 0.12, mats["iron"], verts=10, bevel=0.006, rot=(math.pi * 0.5, 0, 0))
        for sp in range(6):
            ang = sp * math.pi / 3.0
            box((0.28, sy, 0.42), (0.76, 0.04, 0.05), mats["planks"], bevel=0.004, rot=(0, ang, 0))
    # 3 plump burlap grain sacks loaded on cart
    box((-0.08, -0.16, 0.78), (0.64, 0.46, 0.40), mats["sack"], bevel=0.06)
    box((0.46, 0.14, 0.78), (0.58, 0.44, 0.38), mats["sack"], bevel=0.06)
    box((0.16, 0.0, 1.12), (0.62, 0.48, 0.38), mats["sack"], bevel=0.06)
    save_and_export("wooden_cart")


if __name__ == "__main__":
    import sys

    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if args == ["village_well"]:
        build_village_well()
    else:
        build_all()
