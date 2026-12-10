"""
Blender 4.5.17 LTS Sculpted Articulated Character Builder for 《尘仙纪》.
Builds 4 high-craft stylized Xianxia character .glb rigs with clean named joint pivots
(Torso, Head, Ponytail, CapeScarf, ArmL, ArmR, LegL, LegR, SwordPivot) so Godot 4
drives smooth walk cycles, idle breathing, sword slashes, and cape/hair sway:
  1. char_mortal.glb      (山门凡人 · 粗布交领衫 + 挂背竹笠 + 布囊)
  2. char_cultivator.glb  (雪山剑修 · 交领仙袍 + 广袖披帛 + 玉冠长发 + 雕花汉剑)
  3. char_resident.glb    (凡居居民 · 市井长衫)
  4. boss_golem.glb       (演武石傀 · 符文玄石傀儡)
  5. props/sword_scabbard.glb (斜挂背后的汉剑鞘)
"""

import math
import os
import bpy
import bmesh
from mathutils import Vector, Matrix

BLEND_DIR = "/home/ryan/workspace/chenxian-ji/assets-src/blender"
GLB_DIR = "/home/ryan/workspace/chenxian-ji/src/ChenxianJi.Client/assets/models"
os.makedirs(BLEND_DIR, exist_ok=True)
os.makedirs(GLB_DIR, exist_ok=True)


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def make_mat(name, color, roughness=0.72, metallic=0.0, coat=0.0, emission=None, emission_strength=0.0):
    if name in bpy.data.materials:
        return bpy.data.materials[name]
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (*color, 1.0)
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic
    if "Coat Weight" in bsdf.inputs:
        bsdf.inputs["Coat Weight"].default_value = coat
    if emission is not None and "Emission Color" in bsdf.inputs:
        bsdf.inputs["Emission Color"].default_value = (*emission, 1.0)
        bsdf.inputs["Emission Strength"].default_value = emission_strength
    return mat


def make_pivot(name, loc=(0, 0, 0), parent=None):
    empty = bpy.data.objects.new(name, None)
    bpy.context.collection.objects.link(empty)
    empty.location = loc
    if parent is not None:
        empty.parent = parent
    return empty


def smooth_obj(obj, subsurf_levels=1):
    if obj.type != "MESH":
        return
    if subsurf_levels > 0:
        mod = obj.modifiers.new("Subsurf", type="SUBSURF")
        mod.levels = subsurf_levels
        mod.render_levels = subsurf_levels
    for p in obj.data.polygons:
        p.use_smooth = True


def create_loft(name, sections, mat, sides=16, folds=0.0, fold_freq=6, parent=None, loc=(0, 0, 0), subsurf=1):
    """
    Creates a smooth sculpted lofted mesh from elliptical cross-sections:
    sections: list of (z, cx, cy, rx, ry) in Blender coords (Z up, -Y front).
    """
    bm = bmesh.new()
    rings = []
    for r_idx, (z, cx, cy, rx, ry) in enumerate(sections):
        ring = []
        for s in range(sides):
            ang = s * math.pi * 2.0 / sides
            f = 1.0 + folds * math.cos(ang * fold_freq + r_idx * 0.45)
            x = cx + math.cos(ang) * rx * f
            y = cy + math.sin(ang) * ry * f
            ring.append(bm.verts.new((x, y, z)))
        rings.append(ring)

    for r in range(len(rings) - 1):
        for s in range(sides):
            ns = (s + 1) % sides
            bm.faces.new((rings[r][s], rings[r][ns], rings[r + 1][ns], rings[r + 1][s]))
    # Cap bottom & top
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)

    mesh = bpy.data.meshes.new(name + "Mesh")
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.location = loc
    obj.data.materials.append(mat)
    if parent is not None:
        obj.parent = parent
    smooth_obj(obj, subsurf_levels=subsurf)
    return obj


def create_sphere(name, loc, scale, mat, parent=None, rot=(0, 0, 0), segs=16, rings=10):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=segs, ring_count=rings, radius=1.0, location=(0, 0, 0))
    o = bpy.context.active_object
    o.name = name
    o.scale = scale
    bpy.ops.object.transform_apply(scale=True)
    o.location = loc
    o.rotation_euler = rot
    o.data.materials.append(mat)
    if parent is not None:
        o.parent = parent
    smooth_obj(o, subsurf_levels=0)
    return o


def create_ribbon(name, spine_points, widths, thickness, mat, parent=None, subsurf=1):
    """Creates a smooth flowing cloth ribbon / scarf / hair strand along 3D spine points."""
    bm = bmesh.new()
    rows = []
    for i, pt in enumerate(spine_points):
        w = widths[i] * 0.5
        v_l = bm.verts.new((pt[0] - w, pt[1], pt[2]))
        v_r = bm.verts.new((pt[0] + w, pt[1], pt[2]))
        rows.append((v_l, v_r))
    for i in range(len(rows) - 1):
        bm.faces.new((rows[i][0], rows[i][1], rows[i + 1][1], rows[i + 1][0]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name + "Mesh")
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(mat)
    if parent is not None:
        obj.parent = parent
    sol = obj.modifiers.new("Solidify", type="SOLIDIFY")
    sol.thickness = thickness
    smooth_obj(obj, subsurf_levels=subsurf)
    return obj


def create_bevel_box(name, loc, size, mat, parent=None, bevel=0.015, rot=(0, 0, 0)):
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=(0, 0, 0))
    o = bpy.context.active_object
    o.name = name
    o.scale = size
    bpy.ops.object.transform_apply(scale=True)
    o.location = loc
    o.rotation_euler = rot
    o.data.materials.append(mat)
    if parent is not None:
        o.parent = parent
    if bevel > 0:
        mod = o.modifiers.new("Bevel", type="BEVEL")
        mod.width = bevel
        mod.segments = 1
    return o


def build_sculpted_head(parent, mat_skin, mat_hair, mat_hair_hi, mat_gold, mat_eye, style="cultivator"):
    """Sculpted stylized anime/Xianxia head with neck, jawline, ears, eyes, brows, layered bangs & hair crown."""
    head = make_pivot("Head", (0, 0, 1.50), parent)

    # Graceful neck
    create_loft("Neck", [(0.0, 0, 0, 0.068, 0.064), (0.09, 0, -0.004, 0.060, 0.058)], mat_skin, sides=12, parent=head, subsurf=1)

    # Tapered stylized face / cranium (slightly pointed chin facing -Y)
    create_loft(
        "HeadSculpt",
        [
            (0.08, 0, -0.015, 0.062, 0.068),
            (0.13, 0, -0.010, 0.112, 0.118),
            (0.21, 0, -0.002, 0.134, 0.136),
            (0.29, 0, 0.008, 0.130, 0.134),
            (0.35, 0, 0.010, 0.085, 0.092),
        ],
        mat_skin,
        sides=16,
        parent=head,
        subsurf=1,
    )

    # Ears
    for sx in (-1.0, 1.0):
        create_sphere(f"Ear_{sx}", (sx * 0.130, 0.005, 0.195), (0.024, 0.030, 0.044), mat_skin, parent=head)

    # Clean stylized dark eyes & brows on front face (-Y)
    for sx in (-1.0, 1.0):
        create_sphere(f"Eye_{sx}", (sx * 0.048, -0.125, 0.192), (0.019, 0.012, 0.022), mat_eye, parent=head, segs=10, rings=6)
        create_bevel_box(f"Brow_{sx}", (sx * 0.048, -0.130, 0.228), (0.046, 0.010, 0.009), mat_hair, parent=head, bevel=0.002, rot=(0, sx * 0.08, 0))

    # Full rounded sculpted hair cap covering back & crown
    create_loft(
        "HairCrown",
        [
            (0.14, 0, 0.045, 0.126, 0.105),
            (0.22, 0, 0.022, 0.148, 0.140),
            (0.30, 0, 0.010, 0.146, 0.144),
            (0.365, 0, 0.005, 0.105, 0.112),
            (0.39, 0, 0.010, 0.045, 0.050),
        ],
        mat_hair,
        sides=16,
        folds=0.025,
        fold_freq=7,
        parent=head,
        subsurf=1,
    )

    # Layered swept side bangs framing the cheeks (刘海)
    for sx in (-1.0, 1.0):
        create_ribbon(
            f"BangSide_{sx}",
            [
                (sx * 0.05, -0.118, 0.34),
                (sx * 0.105, -0.122, 0.27),
                (sx * 0.122, -0.095, 0.18),
                (sx * 0.108, -0.068, 0.10),
            ],
            [0.08, 0.07, 0.055, 0.022],
            0.020,
            mat_hair,
            parent=head,
        )
    # Center parted forehead wisp
    create_ribbon(
        "BangCenter",
        [(-0.01, -0.115, 0.34), (0.015, -0.138, 0.285), (0.028, -0.142, 0.235)],
        [0.07, 0.052, 0.018],
        0.018,
        mat_hair_hi,
        parent=head,
    )

    # Topknot bun + carved gold/jade hairpin or crown (发冠)
    create_sphere("HairBun", (0, 0.065, 0.415), (0.072, 0.070, 0.062), mat_hair, parent=head)
    if style == "cultivator":
        # Carved gilt hair crown encircling topknot + horizontal jade hairpin
        create_loft("HairCrownCirclet", [(0.385, 0, 0.062, 0.078, 0.075), (0.435, 0, 0.062, 0.074, 0.071)], mat_gold, sides=12, parent=head, subsurf=0)
        create_bevel_box("HairPin", (0.0, 0.065, 0.418), (0.24, 0.016, 0.016), mat_gold, parent=head, bevel=0.004, rot=(0, 0.12, 0.08))
    elif style == "mortal":
        # Simple rustic cloth tie band around topknot
        create_loft("HairBand", [(0.39, 0, 0.065, 0.074, 0.072), (0.415, 0, 0.065, 0.074, 0.072)], mat_gold, sides=10, parent=head, subsurf=0)

    # Articulated flowing ponytail down the back (+Y in Blender = -Z back in Godot)
    ponytail = make_pivot("Ponytail", (0, 0.125, 0.365), head)
    if style == "cultivator":
        create_ribbon(
            "TailMain",
            [(0, 0.0, 0.0), (0, 0.065, -0.14), (0, 0.105, -0.32), (0, 0.130, -0.52)],
            [0.11, 0.14, 0.11, 0.04],
            0.032,
            mat_hair,
            parent=ponytail,
        )
        for sx in (-1.0, 1.0):
            create_ribbon(
                f"TailStrand_{sx}",
                [(sx * 0.03, 0.01, -0.02), (sx * 0.075, 0.07, -0.18), (sx * 0.09, 0.11, -0.40)],
                [0.045, 0.055, 0.02],
                0.022,
                mat_hair_hi,
                parent=ponytail,
            )
    else:
        create_ribbon(
            "TailShort",
            [(0, 0.0, 0.0), (0, 0.055, -0.12), (0, 0.075, -0.24)],
            [0.09, 0.10, 0.04],
            0.028,
            mat_hair,
            parent=ponytail,
        )

    return head


def build_jian_sword(parent, mat_dark, mat_gold, mat_steel, mat_glow):
    """True diamond-cross-section Chinese Jian (汉剑) with lotus crossguard, glowing blade fuller & sword tassel."""
    sword = make_pivot("SwordPivot", (0.02, -0.04, -0.44), parent)
    # Point blade forward along -Y (with slight downward combat readiness angle)
    sword.rotation_euler = (math.radians(-78), 0, 0)

    # Pommel & wrapped hilt
    create_sphere("SwordPommel", (0, 0, -0.14), (0.036, 0.036, 0.044), mat_gold, parent=sword, segs=10, rings=6)
    create_loft("SwordHilt", [(-0.12, 0, 0, 0.022, 0.018), (0.09, 0, 0, 0.024, 0.020)], mat_dark, sides=10, parent=sword, subsurf=0)

    # Sculpted curved lotus crossguard (剑格)
    create_bevel_box("CrossguardCore", (0, 0, 0.115), (0.28, 0.052, 0.048), mat_gold, parent=sword, bevel=0.012)
    for sx in (-1.0, 1.0):
        create_bevel_box(f"CrossguardWing_{sx}", (sx * 0.145, 0, 0.132), (0.065, 0.042, 0.036), mat_gold, parent=sword, bevel=0.008, rot=(0, sx * 0.35, 0))

    # Tapered diamond-section Jian blade (sharp spine + bevel edges)
    bm = bmesh.new()
    blade_z = [0.13, 0.32, 0.72, 1.04, 1.18]
    blade_w = [0.052, 0.046, 0.036, 0.024, 0.002]
    blade_t = [0.014, 0.012, 0.010, 0.007, 0.002]
    rings = []
    for z, w, t in zip(blade_z, blade_w, blade_t):
        rings.append([
            bm.verts.new((-w, 0, z)),
            bm.verts.new((0, -t, z)),
            bm.verts.new((w, 0, z)),
            bm.verts.new((0, t, z)),
        ])
    for i in range(len(rings) - 1):
        for s in range(4):
            ns = (s + 1) % 4
            bm.faces.new((rings[i][s], rings[i][ns], rings[i + 1][ns], rings[i + 1][s]))
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh_data = bpy.data.meshes.new("SwordBladeMesh")
    bm.to_mesh(bmesh_data)
    bm.free()
    blade = bpy.data.objects.new("SwordBlade", bmesh_data)
    bpy.context.collection.objects.link(blade)
    blade.data.materials.append(mat_steel)
    blade.parent = sword

    # Glowing spirit fuller along blade center + sword tassel
    create_bevel_box("BladeGlowCore", (0, 0, 0.62), (0.020, 0.024, 0.90), mat_glow, parent=sword, bevel=0.004)
    create_ribbon("SwordTassel", [(0, 0, -0.15), (-0.04, 0.04, -0.25), (-0.06, 0.06, -0.38)], [0.022, 0.030, 0.014], 0.012, mat_glow, parent=sword, subsurf=0)
    return sword


def build_sword_scabbard():
    clear_scene()
    root = make_pivot("Scabbard")
    leather = make_mat("ScabbardLeather", (0.12, 0.08, 0.055), roughness=0.74)
    bronze = make_mat("ScabbardBronze", (0.52, 0.34, 0.13), roughness=0.42, metallic=0.62)
    # Match the jian blade's length and cross-section. The grip and guard sit outside the mouth.
    create_loft(
        "ScabbardBody",
        [(0.155, 0, 0, 0.071, 0.033), (0.26, 0, 0, 0.069, 0.031),
         (0.91, 0, 0, 0.052, 0.029), (1.20, 0, 0, 0.034, 0.023),
         (1.23, 0, 0, 0.024, 0.017)],
        leather, sides=12, parent=root, subsurf=0,
    )
    for name, start, end, width, depth in [
        ("ScabbardMouth", 0.142, 0.222, 0.080, 0.043),
        ("ScabbardBeltBand", 0.31, 0.37, 0.074, 0.039),
        ("ScabbardTip", 1.13, 1.236, 0.043, 0.030),
    ]:
        create_loft(name, [(start, 0, 0, width, depth),
                           (end, 0, 0, width * 0.86, depth * 0.88)],
                    bronze, sides=12, parent=root, subsurf=0)

    output_dir = os.path.join(GLB_DIR, "props")
    os.makedirs(output_dir, exist_ok=True)
    bpy.ops.export_scene.gltf(filepath=os.path.join(output_dir, "sword_scabbard.glb"), export_format="GLB")


def build_humanoid(stem, style="cultivator"):
    clear_scene()

    if style == "cultivator":
        mat_robe = make_mat("Char_RobeMain", (0.88, 0.87, 0.81), roughness=0.74)
        mat_trim = make_mat("Char_RobeTrim", (0.42, 0.66, 0.76), roughness=0.66)
        mat_sash = make_mat("Char_Sash", (0.14, 0.24, 0.34), roughness=0.62)
        mat_accent = make_mat("Char_Accent", (0.84, 0.70, 0.40), roughness=0.32, metallic=0.68)
        mat_glow = make_mat("Char_BladeGlow", (0.52, 0.92, 1.0), roughness=0.15, emission=(0.45, 0.88, 1.0), emission_strength=1.9)
    elif style == "mortal":
        mat_robe = make_mat("Char_RobeMain", (0.64, 0.54, 0.42), roughness=0.88)
        mat_trim = make_mat("Char_RobeTrim", (0.46, 0.39, 0.31), roughness=0.86)
        mat_sash = make_mat("Char_Sash", (0.31, 0.24, 0.18), roughness=0.84)
        mat_accent = make_mat("Char_Accent", (0.72, 0.58, 0.36), roughness=0.58, metallic=0.25)
        mat_glow = make_mat("Char_BladeGlow", (0.72, 0.76, 0.80), roughness=0.35, metallic=0.72)
    else:  # resident
        mat_robe = make_mat("Char_RobeMain", (0.56, 0.64, 0.52), roughness=0.86)
        mat_trim = make_mat("Char_RobeTrim", (0.72, 0.68, 0.56), roughness=0.84)
        mat_sash = make_mat("Char_Sash", (0.36, 0.28, 0.22), roughness=0.82)
        mat_accent = make_mat("Char_Accent", (0.76, 0.62, 0.38), roughness=0.52, metallic=0.35)
        mat_glow = mat_accent

    mat_skin = make_mat("Char_Skin", (0.91, 0.78, 0.69), roughness=0.68)
    mat_hair = make_mat("Char_Hair", (0.10, 0.11, 0.15), roughness=0.52, coat=0.22)
    mat_hair_hi = make_mat("Char_HairHi", (0.16, 0.19, 0.26), roughness=0.46, coat=0.28)
    mat_eye = make_mat("Char_Eye", (0.06, 0.08, 0.12), roughness=0.18, coat=0.6)
    mat_boot = make_mat("Char_Boot", (0.14, 0.15, 0.19), roughness=0.68)
    mat_steel = make_mat("Char_SwordSteel", (0.28, 0.42, 0.52), roughness=0.28, metallic=0.78)
    mat_bamboo = make_mat("Char_BambooHat", (0.76, 0.64, 0.40), roughness=0.82)

    root = make_pivot("CharacterRoot", (0, 0, 0))
    torso = make_pivot("Torso", (0, 0, 0), root)

    # 1. Sculpted Hanfu Cross-Collar Torso (交领右衽)
    create_loft(
        "TorsoInner",
        [
            (0.92, 0, 0, 0.175, 0.122),
            (1.06, 0, -0.005, 0.162, 0.124),
            (1.24, 0, 0.002, 0.205, 0.132),
            (1.40, 0, 0.004, 0.222, 0.125),
            (1.49, 0, 0.002, 0.132, 0.092),
        ],
        mat_robe,
        sides=16,
        folds=0.025,
        parent=torso,
        subsurf=1,
    )

    # Crisp diagonal Hanfu Y-collar lapels (交领饰边)
    create_ribbon("CollarL", [(-0.10, -0.08, 1.48), (-0.04, -0.126, 1.36), (0.08, -0.134, 1.16)], [0.055, 0.060, 0.055], 0.016, mat_trim, parent=torso)
    create_ribbon("CollarR", [(0.10, -0.08, 1.48), (0.04, -0.122, 1.36), (-0.06, -0.128, 1.18)], [0.052, 0.056, 0.050], 0.014, mat_sash, parent=torso)

    # Embroidered Waist Sash + Gilt Clasp + Hanging Jade Pendant (玉佩)
    create_loft(
        "WaistSash",
        [
            (0.93, 0, 0, 0.192, 0.140),
            (1.01, 0, 0, 0.178, 0.136),
            (1.09, 0, 0, 0.180, 0.138),
        ],
        mat_sash,
        sides=16,
        parent=torso,
        subsurf=1,
    )
    create_bevel_box("BeltBuckle", (0, -0.145, 1.01), (0.11, 0.032, 0.085), mat_accent, parent=torso, bevel=0.008)
    create_ribbon("WaistPendant", [(0.13, -0.11, 0.96), (0.15, -0.12, 0.80), (0.16, -0.12, 0.65)], [0.042, 0.046, 0.024], 0.014, mat_accent, parent=torso, subsurf=0)

    # 2. Pleated Flowing Lower Hanfu Skirt / Split Coat-Tails (with subtle organic cloth folds!)
    create_loft(
        "SkirtLower",
        [
            (0.24, 0, 0.015, 0.345, 0.255),
            (0.50, 0, 0.008, 0.275, 0.205),
            (0.76, 0, 0.004, 0.222, 0.165),
            (0.95, 0, 0.000, 0.186, 0.138),
        ],
        mat_robe,
        sides=18,
        folds=0.055,
        fold_freq=6,
        parent=torso,
        subsurf=1,
    )
    # Front decorative central apron tabard (蔽膝)
    create_ribbon(
        "FrontTabard",
        [(0, -0.142, 0.95), (0, -0.168, 0.72), (0, -0.195, 0.46), (0, -0.215, 0.28)],
        [0.16, 0.19, 0.21, 0.18],
        0.018,
        mat_trim,
        parent=torso,
    )

    # 3. Flowing Shoulder Mantle & Trailing Xianxia Cape/Scarf (云肩与披帛)
    cape = make_pivot("CapeScarf", (0, 0.08, 1.44), torso)
    if style == "cultivator":
        # Smooth contoured shoulder mantle (NO snowman balls!)
        create_loft(
            "ShoulderMantle",
            [
                (1.36, 0, 0.005, 0.255, 0.148),
                (1.44, 0, 0.005, 0.242, 0.138),
                (1.50, 0, 0.002, 0.145, 0.102),
            ],
            mat_trim,
            sides=16,
            folds=0.03,
            parent=torso,
            subsurf=1,
        )
        # Twin graceful floating silk ribbons trailing behind shoulders
        for sx in (-1.0, 1.0):
            create_ribbon(
                f"SilkRibbon_{sx}",
                [
                    (sx * 0.15, 0.02, 0.0),
                    (sx * 0.22, 0.15, -0.24),
                    (sx * 0.26, 0.24, -0.56),
                    (sx * 0.22, 0.30, -0.88),
                ],
                [0.09, 0.11, 0.10, 0.04],
                0.014,
                mat_trim if sx > 0 else mat_sash,
                parent=cape,
            )
    elif style == "mortal":
        # Rustic slung woven bamboo conical hat resting on the back (背负斗笠 — iconic mortal wanderer detail!)
        create_loft(
            "BackBambooHat",
            [
                (0.0, 0, 0, 0.34, 0.34),
                (0.06, 0, 0, 0.21, 0.21),
                (0.13, 0, 0, 0.04, 0.04),
            ],
            mat_bamboo,
            sides=16,
            parent=cape,
            loc=(0, 0.16, -0.22),
            subsurf=1,
        )
        bpy.data.objects["BackBambooHat"].rotation_euler = (math.radians(-78), 0, 0)
        # Small leather travel satchel on left hip
        create_bevel_box("HipSatchel", (-0.21, 0.02, 0.86), (0.12, 0.18, 0.18), mat_sash, parent=torso, bevel=0.025)

    # 4. Sculpted Head & Hair
    build_sculpted_head(torso, mat_skin, mat_hair, mat_hair_hi, mat_accent, mat_eye, style=style)

    # 5. Articulated Walking Legs & Tapered Boots
    for label, sx in [("LegL", -1.0), ("LegR", 1.0)]:
        leg = make_pivot(label, (sx * 0.105, 0.0, 0.90), root)
        create_loft(
            f"{label}_Mesh",
            [
                (-0.84, 0, 0.0, 0.058, 0.062),
                (-0.46, 0, 0.0, 0.068, 0.072),
                (-0.04, 0, 0.0, 0.078, 0.080),
            ],
            mat_boot,
            sides=12,
            parent=leg,
            subsurf=1,
        )
        # Sculpted slightly upturned Xianxia cloth boot
        create_loft(
            f"{label}_Boot",
            [
                (-0.90, 0, -0.04, 0.064, 0.125),
                (-0.84, 0, -0.03, 0.066, 0.118),
                (-0.76, 0, 0.00, 0.060, 0.072),
            ],
            mat_boot,
            sides=12,
            parent=leg,
            subsurf=1,
        )

    # 6. Articulated Wide-Sleeve Arms (flowing smoothly from shoulders!)
    for label, sx in [("ArmL", -1.0), ("ArmR", 1.0)]:
        arm = make_pivot(label, (sx * 0.225, 0.0, 1.40), torso)
        sleeve_bottom_r = 0.135 if style == "cultivator" else 0.095
        create_loft(
            f"{label}_Sleeve",
            [
                (-0.44, sx * 0.04, -0.02, sleeve_bottom_r, sleeve_bottom_r * 0.92),
                (-0.24, sx * 0.03, -0.01, 0.096, 0.094),
                (-0.02, 0.0, 0.0, 0.082, 0.084),
            ],
            mat_robe,
            sides=14,
            folds=0.05,
            parent=arm,
            subsurf=1,
        )
        # Decorative cuff trim band
        create_loft(
            f"{label}_Cuff",
            [
                (-0.45, sx * 0.04, -0.02, sleeve_bottom_r * 1.03, sleeve_bottom_r * 0.95),
                (-0.40, sx * 0.04, -0.02, sleeve_bottom_r * 0.98, sleeve_bottom_r * 0.90),
            ],
            mat_trim if style == "cultivator" else mat_sash,
            sides=14,
            parent=arm,
            subsurf=0,
        )
        # Sculpted hand
        create_sphere(f"{label}_Hand", (sx * 0.04, -0.025, -0.46), (0.048, 0.048, 0.056), mat_skin, parent=arm, segs=10, rings=6)

        if label == "ArmR" and style in ("cultivator", "mortal"):
            build_jian_sword(arm, mat_boot, mat_accent, mat_steel, mat_glow)

    # Apply modifiers cleanly while preserving exact named joint pivot hierarchy!
    for obj in [o for o in bpy.context.scene.objects if o.type == "MESH"]:
        bpy.ops.object.select_all(action="DESELECT")
        bpy.context.view_layer.objects.active = obj
        obj.select_set(True)
        for mod in list(obj.modifiers):
            try:
                bpy.ops.object.modifier_apply(modifier=mod.name)
            except Exception:
                pass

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
    print(f"[OK] {stem}.glb ({os.path.getsize(glb_path) / 1024.0:.1f} KB)")


def build_golem():
    """Sculpted Ancient Rune Stone Golem (演武石傀) with articulated arms & glowing spirit core."""
    clear_scene()
    mat_stone = make_mat("Golem_Stone", (0.26, 0.34, 0.42), roughness=0.82)
    mat_armor = make_mat("Golem_Armor", (0.18, 0.26, 0.34), roughness=0.68, metallic=0.18)
    mat_bronze = make_mat("Golem_Bronze", (0.68, 0.56, 0.34), roughness=0.38, metallic=0.72)
    mat_core = make_mat("Golem_Core", (0.42, 0.88, 1.0), roughness=0.15, emission=(0.38, 0.86, 1.0), emission_strength=2.2)

    root = make_pivot("CharacterRoot", (0, 0, 0))
    torso = make_pivot("Torso", (0, 0, 0), root)

    # Massive tapered carved stone torso
    create_loft(
        "GolemChest",
        [
            (0.90, 0, 0, 0.44, 0.34),
            (1.30, 0, -0.02, 0.66, 0.46),
            (1.78, 0, -0.04, 0.78, 0.52),
            (2.04, 0, 0.00, 0.56, 0.40),
        ],
        mat_stone,
        sides=8,
        parent=torso,
        subsurf=0,
    )
    # Recessed bronze chest frame & luminous spirit rune crystal
    create_bevel_box("ChestFrame", (0, -0.46, 1.48), (0.56, 0.14, 0.56), mat_bronze, parent=torso, bevel=0.025, rot=(0, math.pi * 0.25, 0))
    create_bevel_box("ChestCore", (0, -0.50, 1.48), (0.36, 0.14, 0.36), mat_core, parent=torso, bevel=0.02, rot=(0, math.pi * 0.25, 0))

    # Sculpted stone helmet head with glowing visor slit & bronze horn crest
    head = make_pivot("Head", (0, -0.05, 2.08), torso)
    create_loft("GolemHead", [(0.0, 0, 0, 0.32, 0.30), (0.28, 0, -0.02, 0.36, 0.34), (0.50, 0, 0.02, 0.26, 0.26)], mat_armor, sides=8, parent=head, subsurf=0)
    create_bevel_box("VisorGlow", (0, -0.34, 0.28), (0.40, 0.08, 0.09), mat_core, parent=head, bevel=0.01)
    for sx in (-1.0, 1.0):
        create_bevel_box(f"Horn_{sx}", (sx * 0.34, -0.04, 0.46), (0.14, 0.14, 0.34), mat_bronze, parent=head, bevel=0.02, rot=(0, sx * 0.45, 0))

    # Heavy pillar stone legs
    for label, sx in [("LegL", -1.0), ("LegR", 1.0)]:
        leg = make_pivot(label, (sx * 0.38, 0, 0.92), root)
        create_loft(f"{label}_Stone", [(-0.90, 0, 0, 0.26, 0.30), (-0.42, 0, 0, 0.22, 0.24), (0.0, 0, 0, 0.24, 0.24)], mat_armor, sides=8, parent=leg, subsurf=0)

    # Massive floating-joint stone pauldrons & gauntlets
    for label, sx in [("ArmL", -1.0), ("ArmR", 1.0)]:
        arm = make_pivot(label, (sx * 0.96, 0, 1.72), torso)
        create_bevel_box(f"{label}_Pauldron", (sx * 0.06, 0, 0.08), (0.56, 0.58, 0.52), mat_armor, parent=arm, bevel=0.04, rot=(0, sx * 0.22, 0))
        create_bevel_box(f"{label}_RuneBand", (sx * 0.06, -0.28, 0.08), (0.34, 0.08, 0.14), mat_core, parent=arm, bevel=0.01)
        create_loft(f"{label}_Forearm", [(-1.05, sx * 0.10, -0.06, 0.26, 0.28), (-0.56, sx * 0.06, -0.02, 0.20, 0.22), (-0.15, 0, 0, 0.22, 0.22)], mat_stone, sides=8, parent=arm, subsurf=0)

    for obj in [o for o in bpy.context.scene.objects if o.type == "MESH"]:
        bpy.ops.object.select_all(action="DESELECT")
        bpy.context.view_layer.objects.active = obj
        obj.select_set(True)
        for mod in list(obj.modifiers):
            try:
                bpy.ops.object.modifier_apply(modifier=mod.name)
            except Exception:
                pass

    blend_path = os.path.join(BLEND_DIR, "boss_golem.blend")
    glb_path = os.path.join(GLB_DIR, "boss_golem.glb")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)
    bpy.ops.export_scene.gltf(filepath=glb_path, export_format="GLB", export_apply=True, export_yup=True, export_materials="EXPORT")
    print(f"[OK] boss_golem.glb ({os.path.getsize(glb_path) / 1024.0:.1f} KB)")


if __name__ == "__main__":
    build_humanoid("char_mortal", style="mortal")
    build_humanoid("char_cultivator", style="cultivator")
    build_humanoid("char_resident", style="resident")
    build_golem()
    build_sword_scabbard()
