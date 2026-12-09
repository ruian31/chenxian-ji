"""
Blender 4.5.17 LTS script: builds the Xianxia sacred artifact '照灵镜' (spirit_mirror)
with beveled octagonal stone dais, gold inlaid ring, 4 bronze incense braziers,
carved rosewood lotus pedestal & cloud-scroll frame, and glowing celadon spirit mirror disc.
Exports both .blend source and Godot-ready .glb.
"""

import math
import os
import bpy
import bmesh
from mathutils import Vector

OUT_BLEND = "/home/ryan/workspace/chenxian-ji/assets-src/blender/spirit_mirror.blend"
OUT_GLB = "/home/ryan/workspace/chenxian-ji/src/ChenxianJi.Client/assets/models/spirit_mirror.glb"


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def make_mat(name, base_color, roughness=0.75, metallic=0.0, coat=0.0, emission=None, emission_strength=0.0):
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


def add_bevel(obj, width=0.02, segments=2):
    mod = obj.modifiers.new("Bevel", type="BEVEL")
    mod.width = width
    mod.segments = segments
    mod.limit_method = "ANGLE"
    mod.angle_limit = math.radians(30)


def smooth(obj):
    if obj.type == "MESH":
        for p in obj.data.polygons:
            p.use_smooth = True


def box(name, loc, size, mat, bevel=0.018, rot=(0.0, 0.0, 0.0)):
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=loc, rotation=rot)
    o = bpy.context.active_object
    o.name = name
    o.scale = size
    bpy.ops.object.transform_apply(scale=True)
    o.data.materials.append(mat)
    if bevel > 0:
        add_bevel(o, width=bevel, segments=2)
    return o


def cyl(name, loc, r, h, mat, verts=16, bevel=0.015, rot=(0.0, 0.0, 0.0)):
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=r, depth=h, location=loc, rotation=rot)
    o = bpy.context.active_object
    o.name = name
    o.data.materials.append(mat)
    if bevel > 0:
        add_bevel(o, width=bevel, segments=2)
    smooth(o)
    return o


def torus(name, loc, major_r, minor_r, mat, rot=(0.0, 0.0, 0.0)):
    bpy.ops.mesh.primitive_torus_add(
        major_segments=36,
        minor_segments=12,
        major_radius=major_r,
        minor_radius=minor_r,
        location=loc,
        rotation=rot,
    )
    o = bpy.context.active_object
    o.name = name
    o.data.materials.append(mat)
    smooth(o)
    return o


def build_spirit_mirror():
    clear_scene()

    mat_stone_dark = make_mat("DaisGranite", (0.34, 0.41, 0.43), roughness=0.82)
    mat_stone_light = make_mat("DaisJadeStone", (0.76, 0.80, 0.77), roughness=0.76)
    mat_rosewood = make_mat("CarvedRosewood", (0.28, 0.14, 0.11), roughness=0.52, coat=0.25)
    mat_bronze = make_mat("AgedBronze", (0.25, 0.34, 0.33), roughness=0.40, metallic=0.72)
    mat_gold = make_mat("InlaidGold", (0.86, 0.70, 0.36), roughness=0.30, metallic=0.80)
    mat_jade_glass = make_mat(
        "SpiritJadeMirror",
        (0.54, 0.90, 0.84),
        roughness=0.10,
        metallic=0.15,
        coat=0.85,
        emission=(0.38, 0.88, 0.82),
        emission_strength=1.55,
    )
    mat_ember = make_mat("IncenseEmber", (1.0, 0.62, 0.25), roughness=0.3, emission=(1.0, 0.56, 0.18), emission_strength=2.6)

    # 1. Two-tier Octagonal Carved Stone Dais + Inlaid Gold Ring
    cyl("DaisTier1", (0, 0, 0.10), 1.85, 0.20, mat_stone_dark, verts=8, bevel=0.025)
    cyl("DaisTier2", (0, 0, 0.27), 1.48, 0.16, mat_stone_light, verts=8, bevel=0.022)
    torus("DaisGoldInlay", (0, 0, 0.355), 1.24, 0.025, mat_gold)

    # 2. Stepped Rosewood Lotus Pedestal (莲座)
    box("PedestalFoot", (0, 0, 0.46), (1.52, 0.78, 0.22), mat_rosewood, bevel=0.025)
    box("PedestalWaist", (0, 0, 0.72), (1.16, 0.58, 0.34), mat_rosewood, bevel=0.022)
    box("PedestalGoldBand", (0, 0, 0.72), (1.20, 0.62, 0.07), mat_gold, bevel=0.012)
    box("PedestalCap", (0, 0, 0.96), (1.44, 0.70, 0.16), mat_rosewood, bevel=0.025)

    # 3. Sculpted Mirror Side Pillars + Cloud-Scroll Arch Frame
    for sx in (-1.0, 1.0):
        px = sx * 0.82
        box(f"MirrorPillar_{sx}", (px, 0, 1.82), (0.16, 0.20, 1.62), mat_rosewood, bevel=0.02)
        box(f"PillarClaspTop_{sx}", (px, 0, 2.52), (0.20, 0.24, 0.12), mat_gold, bevel=0.012)
        box(f"PillarClaspBot_{sx}", (px, 0, 1.12), (0.20, 0.24, 0.12), mat_gold, bevel=0.012)
        # Winged cloud-scroll finial curling outward
        box(f"ScrollWing_{sx}", (px + sx * 0.20, 0, 2.52), (0.30, 0.14, 0.16), mat_rosewood, bevel=0.02, rot=(0, sx * 0.35, 0))

    # Top curved arch beam + jade lotus crown
    box("ArchBeam", (0, 0, 2.68), (2.06, 0.26, 0.18), mat_rosewood, bevel=0.025)
    box("ArchRidge", (0, 0, 2.82), (1.58, 0.18, 0.14), mat_gold, bevel=0.02)
    cyl("CrownOrb", (0, 0, 3.00), 0.12, 0.22, mat_jade_glass, verts=12, bevel=0.02)

    # 4. Circular Celadon-Jade Spirit Mirror Disc with Bronze & Gold Bezels
    # Front faces Blender -Y (= Godot +Z), so mirror disc lies in X-Z plane (rotate 90 deg around X)
    mirror_z = 1.84
    torus("MirrorOuterBezel", (0, 0, mirror_z), 0.66, 0.075, mat_bronze, rot=(math.pi * 0.5, 0, 0))
    torus("MirrorGoldRing", (0, 0, mirror_z), 0.59, 0.032, mat_gold, rot=(math.pi * 0.5, 0, 0))
    cyl("MirrorBacking", (0, 0.04, mirror_z), 0.62, 0.06, mat_bronze, verts=28, bevel=0.01, rot=(math.pi * 0.5, 0, 0))
    cyl("MirrorSpiritGlass", (0, -0.02, mirror_z), 0.57, 0.04, mat_jade_glass, verts=32, bevel=0.01, rot=(math.pi * 0.5, 0, 0))

    # 4 small bronze mounting lugs linking bezel to pillars & pedestal
    for sx in (-1.0, 1.0):
        box(f"LugSide_{sx}", (sx * 0.72, 0, mirror_z), (0.16, 0.08, 0.09), mat_gold, bevel=0.01)
    box("LugBot", (0, 0, 1.12), (0.14, 0.10, 0.16), mat_gold, bevel=0.01)
    box("LugTop", (0, 0, 2.54), (0.14, 0.10, 0.16), mat_gold, bevel=0.01)

    # 5. Four Corner Bronze Incense Braziers (青铜香炉) around the Octagonal Dais
    for i in range(4):
        ang = math.pi * 0.25 + i * math.pi * 0.5
        bx, by = math.cos(ang) * 1.48, math.sin(ang) * 1.48
        cyl(f"BrazierPed_{i}", (bx, by, 0.32), 0.16, 0.28, mat_stone_dark, verts=8, bevel=0.015)
        cyl(f"BrazierBowl_{i}", (bx, by, 0.54), 0.19, 0.22, mat_bronze, verts=12, bevel=0.02)
        torus(f"BrazierRim_{i}", (bx, by, 0.65), 0.18, 0.028, mat_gold)
        cyl(f"BrazierEmber_{i}", (bx, by, 0.63), 0.12, 0.04, mat_ember, verts=10, bevel=0.005)

    os.makedirs(os.path.dirname(OUT_BLEND), exist_ok=True)
    os.makedirs(os.path.dirname(OUT_GLB), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND)
    bpy.ops.export_scene.gltf(
        filepath=OUT_GLB,
        export_format="GLB",
        export_apply=True,
        export_yup=True,
        export_materials="EXPORT",
    )
    print(f"Exported {OUT_BLEND} and {OUT_GLB}")


if __name__ == "__main__":
    build_spirit_mirror()
