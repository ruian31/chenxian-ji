"""
Blender 4.5.17 LTS Sculpted 17-Beast Pack Builder for 《尘仙纪》 (幽翠灵林).
Generates all 17 stylized Xianxia wild spirit beasts matching xuejin-wendao's beast-catalog.js:
  crab, boar, elephant, crocodile, pangolin, deer, crane, python, spider,
  bat, bear, dragon, lizard, tiger, wolf, ox, lion.

Coordinate convention: Blender -Y is Forward -> Godot +Z with export_yup=True.
Each rig uses named pivots (Body, Head, ActionL, ActionR, Tail) for live Godot animation.
"""

import math
import os
import bpy
import bmesh
from mathutils import Vector

GLB_DIR = "/home/ryan/workspace/chenxian-ji/src/ChenxianJi.Client/assets/models"
os.makedirs(GLB_DIR, exist_ok=True)


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def hex_rgb(h):
    h = h.lstrip("#")
    return tuple(int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4))


def make_mat(name, color, roughness=0.68, metallic=0.0, emission=None, emission_strength=0.0):
    if isinstance(color, str):
        color = hex_rgb(color)
    if name in bpy.data.materials:
        return bpy.data.materials[name]
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (*color, 1.0)
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic
    if emission is not None and "Emission Color" in bsdf.inputs:
        em = hex_rgb(emission) if isinstance(emission, str) else emission
        bsdf.inputs["Emission Color"].default_value = (*em, 1.0)
        bsdf.inputs["Emission Strength"].default_value = emission_strength
    return mat


def make_pivot(name, loc=(0, 0, 0), parent=None):
    empty = bpy.data.objects.new(name, None)
    bpy.context.collection.objects.link(empty)
    empty.location = loc
    if parent is not None:
        empty.parent = parent
    return empty


def smooth(obj, flat=False):
    if obj.type != "MESH":
        return
    for p in obj.data.polygons:
        p.use_smooth = not flat


def add_sphere(name, loc, scale, mat, parent=None, rot=(0, 0, 0), segs=12, rings=8, flat=False):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=segs, ring_count=rings, radius=1.0, location=(0, 0, 0))
    o = bpy.context.active_object
    o.name = name
    o.scale = scale
    bpy.ops.object.transform_apply(scale=True)
    o.location = loc
    o.rotation_euler = rot
    o.data.materials.append(mat)
    if parent:
        o.parent = parent
    smooth(o, flat=flat)
    return o


def add_cone(name, loc, r1, r2, depth, mat, parent=None, rot=(0, 0, 0), verts=8, flat=False):
    bpy.ops.mesh.primitive_cone_add(vertices=verts, radius1=r1, radius2=r2, depth=depth, location=(0, 0, 0))
    o = bpy.context.active_object
    o.name = name
    o.location = loc
    o.rotation_euler = rot
    o.data.materials.append(mat)
    if parent:
        o.parent = parent
    smooth(o, flat=flat)
    return o


def add_box(name, loc, scale, mat, parent=None, rot=(0, 0, 0), bevel=0.06):
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=(0, 0, 0))
    o = bpy.context.active_object
    o.name = name
    o.scale = scale
    bpy.ops.object.transform_apply(scale=True)
    if bevel > 0:
        mod = o.modifiers.new("Bevel", type="BEVEL")
        mod.width = bevel
        mod.segments = 1
    o.location = loc
    o.rotation_euler = rot
    o.data.materials.append(mat)
    if parent:
        o.parent = parent
    smooth(o, flat=False)
    return o


def add_tube(name, points, radii, mat, parent=None, sides=8):
    """Creates a tapered organic tube along a list of 3D points (x, y, z) and radii."""
    bm = bmesh.new()
    rings = []
    n = len(points)
    for i, pt in enumerate(points):
        p = Vector(pt)
        if i == 0:
            tangent = (Vector(points[1]) - p).normalized()
        elif i == n - 1:
            tangent = (p - Vector(points[i - 1])).normalized()
        else:
            tangent = (Vector(points[i + 1]) - Vector(points[i - 1])).normalized()
        ref = Vector((0, 0, 1)) if abs(tangent.z) < 0.92 else Vector((1, 0, 0))
        side_x = tangent.cross(ref).normalized()
        side_y = side_x.cross(tangent).normalized()
        r = radii[i]
        ring = []
        for s in range(sides):
            ang = s * math.tau / sides
            v = p + (side_x * math.cos(ang) + side_y * math.sin(ang)) * r
            ring.append(bm.verts.new(v))
        rings.append(ring)

    for i in range(n - 1):
        for s in range(sides):
            ns = (s + 1) % sides
            bm.faces.new((rings[i][s], rings[i][ns], rings[i + 1][ns], rings[i + 1][s]))
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)

    mesh = bpy.data.meshes.new(name + "Mesh")
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(mat)
    if parent:
        obj.parent = parent
    smooth(obj, flat=False)
    return obj


def add_eyes(parent, y_front, z_h, x_sep, r, color="#ffe27a"):
    eye_m = make_mat("Eye_" + color, color, roughness=0.2, emission=color, emission_strength=2.2)
    add_sphere("EyeL", (-x_sep, y_front, z_h), (r, r, r), eye_m, parent, segs=8, rings=6)
    add_sphere("EyeR", (x_sep, y_front, z_h), (r, r, r), eye_m, parent, segs=8, rings=6)


def add_four_legs(parent, mat, hoof_mat, x_sep, y_front, y_back, top_z, r_top, r_bot):
    for tag, sx in [("L", -1), ("R", 1)]:
        for pos_tag, py in [("F", y_front), ("B", y_back)]:
            add_cone(f"Leg_{tag}{pos_tag}", (sx * x_sep, py, top_z * 0.5), r_bot, r_top, top_z, mat, parent)
            if hoof_mat:
                add_cone(f"Hoof_{tag}{pos_tag}", (sx * x_sep, py, 0.07), r_bot * 1.15, r_bot * 0.95, 0.14, hoof_mat, parent)


def export_beast(species_id):
    out_path = os.path.join(GLB_DIR, f"beast_{species_id}.glb")
    bpy.ops.export_scene.gltf(
        filepath=out_path,
        export_format="GLB",
        export_yup=True,
        export_apply=True,
        export_normals=True,
        export_materials="EXPORT",
    )
    size_kb = os.path.getsize(out_path) / 1024.0
    print(f"  Exported beast_{species_id}.glb ({size_kb:.1f} KB)")


# ── 1. 岩甲蟹 (crab): 青岩背甲 · 一大一小两只螯 ────────────────────────────
def build_crab():
    clear_scene()
    shell = make_mat("CrabShell", "#3b6e6c", roughness=0.58)
    rock = make_mat("CrabRock", "#548a84", roughness=0.72)
    claw = make_mat("CrabClaw", "#69d9ca", roughness=0.45, emission="#34a89c", emission_strength=0.35)
    leg_m = make_mat("CrabLeg", "#2e4f52", roughness=0.72)

    body = make_pivot("Body", (0, 0, 0.42))
    add_sphere("Carapace", (0, 0, 0.08), (0.68, 0.52, 0.30), shell, body, segs=10, rings=7, flat=True)
    # Rocky dorsal plates
    for lx, ly, lz, sc in [(0, 0.06, 0.32, 0.24), (-0.28, -0.04, 0.26, 0.18), (0.28, -0.02, 0.26, 0.19)]:
        add_sphere("RockPlate", (lx, ly, lz), (sc * 1.3, sc, sc * 0.65), rock, body, segs=7, rings=5, flat=True)

    head = make_pivot("Head", (0, -0.44, 0.56))
    add_cone("EyeStalkL", (-0.16, -0.05, 0.10), 0.035, 0.025, 0.20, leg_m, head, rot=(-0.2, 0, 0.2))
    add_cone("EyeStalkR", (0.16, -0.05, 0.10), 0.035, 0.025, 0.20, leg_m, head, rot=(-0.2, 0, -0.2))
    add_eyes(head, -0.08, 0.20, 0.19, 0.055, "#a6fff2")

    # 6 jointed crab legs
    for side in (-1, 1):
        for idx, y_off in enumerate((-0.14, 0.08, 0.28)):
            pts = [(side * 0.50, y_off, 0.0), (side * 0.78, y_off - 0.04, 0.08), (side * 0.92, y_off - 0.06, -0.38)]
            add_tube(f"Leg_{side}_{idx}", pts, [0.065, 0.055, 0.035], leg_m, body, sides=6)

    # Big right claw (ActionR) & smaller left claw (ActionL)
    act_r = make_pivot("ActionR", (0.52, -0.34, 0.42))
    add_tube("BigArm", [(0, 0, 0), (0.28, -0.24, 0.06), (0.14, -0.58, 0.10)], [0.10, 0.14, 0.16], claw, act_r, sides=8)
    add_sphere("BigPincerTop", (0.04, -0.78, 0.16), (0.24, 0.34, 0.16), claw, act_r, rot=(0.15, 0, 0.22), flat=True)
    add_sphere("BigPincerBot", (0.02, -0.72, 0.00), (0.18, 0.26, 0.11), rock, act_r, rot=(-0.25, 0, 0.15), flat=True)

    act_l = make_pivot("ActionL", (-0.50, -0.34, 0.42))
    add_tube("SmallArm", [(0, 0, 0), (-0.18, -0.22, 0.02), (-0.10, -0.44, 0.04)], [0.07, 0.09, 0.10], claw, act_l, sides=7)
    add_sphere("SmallPincer", (-0.04, -0.56, 0.06), (0.14, 0.20, 0.10), claw, act_l, rot=(0.1, 0, -0.2), flat=True)

    export_beast("crab")


# ── 2. 铁鬃山猪 (boar): 高肩黑鬃 · 向上弯的长獠牙 ──────────────────────────
def build_boar():
    clear_scene()
    coat = make_mat("BoarCoat", "#5d4033", roughness=0.80)
    mane = make_mat("BoarMane", "#261f22", roughness=0.85)
    tusk = make_mat("BoarTusk", "#f4ecd8", roughness=0.38)
    hoof = make_mat("BoarHoof", "#1e1a1b", roughness=0.65)

    body = make_pivot("Body", (0, 0, 0.56))
    add_sphere("Torso", (0, 0.05, 0.04), (0.46, 0.66, 0.44), coat, body)
    add_sphere("HighShoulder", (0, -0.26, 0.18), (0.44, 0.36, 0.42), coat, body)
    # Spiky black ridge mane
    for i in range(6):
        t = i / 5.0
        add_cone(f"Mane_{i}", (0, -0.42 + t * 0.90, 0.56 - t * 0.16), 0.11, 0.02, 0.34 - t * 0.08, mane, body, rot=(-0.25, 0, 0), verts=6, flat=True)
    add_four_legs(body, coat, hoof, 0.28, -0.36, 0.42, 0.56, 0.11, 0.07)

    head = make_pivot("Head", (0, -0.56, 0.62))
    add_sphere("Skull", (0, -0.14, 0.02), (0.30, 0.34, 0.28), coat, head)
    add_cone("Snout", (0, -0.46, -0.05), 0.14, 0.18, 0.28, mane, head, rot=(math.pi * 0.5, 0, 0))
    add_eyes(head, -0.30, 0.12, 0.22, 0.045, "#ffb168")
    # Upward curved tusks
    for sx in (-1, 1):
        add_tube(f"Tusk_{sx}", [(sx * 0.15, -0.36, -0.08), (sx * 0.28, -0.56, 0.02), (sx * 0.32, -0.62, 0.28)], [0.055, 0.042, 0.014], tusk, head, sides=7)
        add_cone(f"Ear_{sx}", (sx * 0.22, -0.04, 0.24), 0.09, 0.02, 0.18, mane, head, rot=(0.2, sx * 0.35, 0))

    tail = make_pivot("Tail", (0, 0.68, 0.64))
    add_tube("BoarTail", [(0, 0, 0), (0, 0.18, -0.08), (0.04, 0.28, -0.22)], [0.04, 0.03, 0.02], mane, tail, sides=6)

    export_beast("boar")


# ── 3. 岩背巨象 (elephant): 裂岩厚皮 · 重而宽的前肩 ────────────────────────
def build_elephant():
    clear_scene()
    hide = make_mat("EleHide", "#6f675e", roughness=0.84)
    rock = make_mat("EleRock", "#9b8766", roughness=0.78)
    tusk = make_mat("EleTusk", "#f6eed8", roughness=0.35)

    body = make_pivot("Body", (0, 0, 0.92))
    add_sphere("Torso", (0, 0.12, 0.16), (0.76, 0.98, 0.72), hide, body, segs=12, rings=8)
    add_sphere("BroadShoulder", (0, -0.44, 0.34), (0.82, 0.56, 0.70), hide, body, segs=10, rings=7)
    # Cracked rock plates on back
    for lx, ly, lz, sc in [(0, -0.18, 0.88, 0.36), (-0.34, 0.14, 0.78, 0.26), (0.34, 0.12, 0.78, 0.26), (0, 0.44, 0.74, 0.30)]:
        add_sphere("BackRock", (lx, ly, lz), (sc * 1.2, sc * 1.1, sc * 0.52), rock, body, segs=7, rings=5, flat=True)
    add_four_legs(body, hide, rock, 0.46, -0.48, 0.58, 0.92, 0.24, 0.19)

    head = make_pivot("Head", (0, -0.88, 1.28))
    add_sphere("HeadDome", (0, -0.18, 0.08), (0.50, 0.48, 0.48), hide, head)
    add_eyes(head, -0.48, 0.14, 0.32, 0.06, "#ffd488")
    # Big flared ears
    for sx in (-1, 1):
        add_sphere(f"Ear_{sx}", (sx * 0.54, 0.04, 0.08), (0.34, 0.10, 0.44), hide, head, rot=(0, sx * 0.25, sx * 0.42))
        add_tube(f"Tusk_{sx}", [(sx * 0.22, -0.42, -0.14), (sx * 0.32, -0.86, -0.18), (sx * 0.36, -1.16, 0.14)], [0.09, 0.07, 0.02], tusk, head, sides=8)
    # Trunk
    add_tube("Trunk", [(0, -0.46, -0.06), (0, -0.78, -0.36), (0, -0.90, -0.76), (0, -1.04, -0.92)], [0.17, 0.13, 0.10, 0.08], hide, head, sides=8)

    tail = make_pivot("Tail", (0, 1.06, 0.96))
    add_tube("EleTail", [(0, 0, 0), (0, 0.24, -0.36), (0, 0.28, -0.56)], [0.06, 0.04, 0.07], hide, tail, sides=6)

    export_beast("elephant")


# ── 4. 苔背巨鳄 (crocodile): 近地长身 · 长满苔痕的尾脊 ─────────────────────
def build_crocodile():
    clear_scene()
    skin = make_mat("CrocSkin", "#33544a", roughness=0.72)
    moss = make_mat("CrocMoss", "#63b888", roughness=0.78)
    belly = make_mat("CrocBelly", "#98b89e", roughness=0.75)

    body = make_pivot("Body", (0, 0, 0.34))
    add_sphere("Torso", (0, 0.0, 0.04), (0.46, 0.92, 0.28), skin, body)
    add_sphere("Belly", (0, 0.0, -0.08), (0.40, 0.82, 0.18), belly, body)
    for i in range(6):
        py = -0.62 + i * 0.26
        add_cone(f"MossSpine_{i}", (0, py, 0.32), 0.12, 0.03, 0.20, moss, body, verts=5, flat=True)
    # Sprawled croc legs
    for sx in (-1, 1):
        for py in (-0.48, 0.46):
            add_tube(f"Leg_{sx}_{py}", [(sx * 0.38, py, -0.02), (sx * 0.62, py - 0.05, -0.10), (sx * 0.68, py - 0.14, -0.30)], [0.11, 0.09, 0.07], skin, body, sides=6)

    head = make_pivot("Head", (0, -0.84, 0.38))
    add_box("UpperJaw", (0, -0.44, 0.04), (0.36, 0.82, 0.18), skin, head, bevel=0.05)
    add_box("LowerJaw", (0, -0.40, -0.08), (0.32, 0.74, 0.11), belly, head, bevel=0.04)
    add_eyes(head, -0.16, 0.18, 0.15, 0.055, "#b5ff91")

    tail = make_pivot("Tail", (0, 0.84, 0.32))
    add_tube("CrocTail", [(0, 0, 0), (0.08, 0.52, -0.02), (-0.06, 1.05, -0.04), (-0.12, 1.52, -0.05)], [0.30, 0.22, 0.13, 0.04], skin, tail, sides=8)
    for i in range(5):
        add_cone(f"TailRidge_{i}", (0, 0.22 + i * 0.26, 0.16 - i * 0.025), 0.08, 0.02, 0.16, moss, tail, verts=5, flat=True)

    export_beast("crocodile")


# ── 5. 赤鳞穿山兽 (pangolin): 赤褐叠鳞 · 蜷起时合拢成甲 ────────────────────
def build_pangolin():
    clear_scene()
    scale_m = make_mat("PangScale", "#a85234", roughness=0.52)
    scale_hi = make_mat("PangHi", "#e0874f", roughness=0.48)
    under = make_mat("PangUnder", "#52352c", roughness=0.80)
    claw = make_mat("PangClaw", "#f2dfc4", roughness=0.45)

    body = make_pivot("Body", (0, 0, 0.46))
    add_sphere("CoreBody", (0, 0.02, 0.04), (0.44, 0.66, 0.38), under, body)
    # Layered overlapping armor plates
    for i in range(6):
        t = i / 5.0
        py = -0.44 + t * 0.92
        pz = 0.24 + math.sin(t * math.pi) * 0.22
        m = scale_hi if i % 2 == 0 else scale_m
        add_sphere(f"ArmorPlate_{i}", (0, py, pz), (0.48 - abs(t - 0.5) * 0.24, 0.22, 0.18), m, body, rot=(0.28, 0, 0), segs=9, rings=5, flat=True)

    # Digging front claws & hind legs
    for sx in (-1, 1):
        add_cone(f"HindLeg_{sx}", (sx * 0.30, 0.34, -0.22), 0.09, 0.12, 0.40, under, body)
        add_cone(f"FrontLeg_{sx}", (sx * 0.30, -0.30, -0.22), 0.09, 0.12, 0.42, under, body)
        add_cone(f"Claw_{sx}", (sx * 0.30, -0.46, -0.38), 0.08, 0.015, 0.26, claw, body, rot=(math.pi * 0.45, 0, 0), verts=5)

    head = make_pivot("Head", (0, -0.62, 0.44))
    add_cone("SnoutCone", (0, -0.26, -0.02), 0.22, 0.06, 0.52, scale_m, head, rot=(-math.pi * 0.5, 0, 0))
    add_eyes(head, -0.18, 0.08, 0.16, 0.04, "#ffd485")

    tail = make_pivot("Tail", (0, 0.62, 0.42))
    add_tube("ArmoredTail", [(0, 0, 0), (0, 0.42, -0.06), (0, 0.88, -0.14), (0, 1.24, -0.18)], [0.28, 0.23, 0.15, 0.06], scale_hi, tail, sides=7)

    export_beast("pangolin")


# ── 6. 霜角白鹿 (deer): 浅霜枝角 · 细长的灰白身形 ──────────────────────────
def build_deer():
    clear_scene()
    coat = make_mat("DeerCoat", "#d8e2e8", roughness=0.72)
    belly = make_mat("DeerBelly", "#eef6fa", roughness=0.75)
    antler = make_mat("DeerAntler", "#8ce4ff", roughness=0.28, emission="#7be3ff", emission_strength=1.15)
    hoof = make_mat("DeerHoof", "#324454", roughness=0.55)

    body = make_pivot("Body", (0, 0, 0.88))
    add_sphere("Torso", (0, 0.04, 0.04), (0.30, 0.66, 0.30), coat, body)
    add_sphere("Chest", (0, -0.36, 0.08), (0.28, 0.30, 0.30), belly, body)
    add_four_legs(body, coat, hoof, 0.19, -0.40, 0.44, 0.88, 0.065, 0.042)

    head = make_pivot("Head", (0, -0.52, 1.06))
    add_tube("Neck", [(0, 0.04, -0.06), (0, -0.14, 0.34), (0, -0.22, 0.54)], [0.16, 0.13, 0.11], coat, head, sides=8)
    add_sphere("Skull", (0, -0.32, 0.58), (0.15, 0.24, 0.15), coat, head)
    add_eyes(head, -0.44, 0.62, 0.12, 0.038, "#9ef0ff")
    # Branching frost antlers
    for sx in (-1, 1):
        add_cone(f"Ear_{sx}", (sx * 0.16, -0.18, 0.68), 0.055, 0.015, 0.18, coat, head, rot=(0.25, sx * 0.5, 0))
        add_tube(f"AntlerMain_{sx}", [(sx * 0.08, -0.22, 0.68), (sx * 0.24, -0.14, 0.96), (sx * 0.36, -0.26, 1.24)], [0.036, 0.028, 0.014], antler, head, sides=6)
        add_tube(f"AntlerBranchA_{sx}", [(sx * 0.20, -0.16, 0.90), (sx * 0.38, -0.32, 1.06)], [0.024, 0.012], antler, head, sides=6)
        add_tube(f"AntlerBranchB_{sx}", [(sx * 0.28, -0.18, 1.06), (sx * 0.16, -0.38, 1.22)], [0.022, 0.011], antler, head, sides=6)

    tail = make_pivot("Tail", (0, 0.66, 0.96))
    add_sphere("DeerTail", (0, 0.08, 0.04), (0.09, 0.14, 0.09), belly, tail)

    export_beast("deer")


# ── 7. 折风妖鹤 (crane): 朱红额冠 · 白翼下的墨黑长翎 ───────────────────────
def build_crane():
    clear_scene()
    white = make_mat("CraneWhite", "#eef4f2", roughness=0.62)
    ink = make_mat("CraneInk", "#1e272e", roughness=0.58)
    crown = make_mat("CraneCrown", "#e03e3e", roughness=0.38, emission="#d43535", emission_strength=0.45)
    beak = make_mat("CraneBeak", "#e2b85e", roughness=0.42)
    leg_m = make_mat("CraneLeg", "#333f47", roughness=0.60)

    body = make_pivot("Body", (0, 0, 0.92))
    add_sphere("Torso", (0, 0.02, 0.04), (0.28, 0.48, 0.26), white, body)
    # Long stilt crane legs
    for sx in (-1, 1):
        add_cone(f"Leg_{sx}", (sx * 0.12, 0.04, -0.44), 0.028, 0.036, 0.90, leg_m, body)

    head = make_pivot("Head", (0, -0.36, 1.08))
    add_tube("Neck", [(0, 0.05, -0.06), (0, -0.14, 0.28), (0, -0.08, 0.62), (0, -0.18, 0.78)], [0.10, 0.075, 0.068, 0.08], white, head, sides=8)
    add_sphere("Skull", (0, -0.22, 0.80), (0.11, 0.14, 0.11), white, head)
    add_sphere("RedCrown", (0, -0.20, 0.90), (0.085, 0.10, 0.055), crown, head)
    add_cone("Beak", (0, -0.50, 0.78), 0.055, 0.01, 0.42, beak, head, rot=(-math.pi * 0.5, 0, 0))
    add_eyes(head, -0.29, 0.82, 0.085, 0.028, "#ffe48a")

    # Sweeping wings with ink-black feather tips
    for tag, sx in [("ActionL", -1), ("ActionR", 1)]:
        wp = make_pivot(tag, (sx * 0.22, -0.02, 1.02))
        add_box("WingWhite", (sx * 0.48, 0.04, 0.08), (0.86, 0.42, 0.07), white, wp, rot=(0.08, sx * -0.18, 0), bevel=0.03)
        add_box("WingInk", (sx * 0.92, 0.14, 0.16), (0.48, 0.36, 0.05), ink, wp, rot=(0.08, sx * -0.22, sx * -0.16), bevel=0.02)

    tail = make_pivot("Tail", (0, 0.48, 0.94))
    add_cone("InkTail", (0, 0.24, -0.08), 0.20, 0.04, 0.52, ink, tail, rot=(math.pi * 0.58, 0, 0))

    export_beast("crane")


# ── 8. 青纹巨蟒 (python): 青黑粗鳞 · 浅色环纹一路延至尾梢 ──────────────────
def build_python():
    clear_scene()
    scales = make_mat("PyScales", "#244233", roughness=0.52)
    ring_m = make_mat("PyRing", "#a9de7e", roughness=0.45, emission="#7ec959", emission_strength=0.35)
    tongue = make_mat("PyTongue", "#e84a5f", roughness=0.4)

    body = make_pivot("Body", (0, 0, 0.22))
    coil_pts = [
        (0.0, -0.55, 0.58),
        (0.28, -0.30, 0.36),
        (0.55, 0.08, 0.16),
        (0.18, 0.48, 0.14),
        (-0.46, 0.32, 0.14),
        (-0.52, -0.18, 0.12),
        (-0.10, -0.26, 0.10),
        (0.38, 0.10, 0.08),
        (0.66, 0.56, 0.06),
        (0.45, 0.98, 0.05),
    ]
    coil_r = [0.16, 0.20, 0.23, 0.22, 0.21, 0.19, 0.16, 0.13, 0.09, 0.04]
    add_tube("SerpentBody", coil_pts, coil_r, scales, body, sides=10)
    # Pale green ring bands along coils
    for idx in (1, 2, 3, 4, 5, 7, 8):
        p = coil_pts[idx]
        r = coil_r[idx] * 1.07
        add_sphere(f"Band_{idx}", p, (r, r, r * 0.82), ring_m, body, segs=8, rings=6)

    head = make_pivot("Head", (0.0, -0.58, 0.84))
    add_sphere("SnakeHead", (0, -0.20, 0.04), (0.24, 0.32, 0.16), scales, head)
    add_eyes(head, -0.34, 0.10, 0.14, 0.048, "#d4ff66")
    add_cone("FangL", (-0.08, -0.44, -0.08), 0.022, 0.004, 0.14, ring_m, head, rot=(math.pi, 0, 0))
    add_cone("FangR", (0.08, -0.44, -0.08), 0.022, 0.004, 0.14, ring_m, head, rot=(math.pi, 0, 0))
    add_box("Tongue", (0, -0.58, -0.02), (0.04, 0.24, 0.015), tongue, head, bevel=0.0)

    export_beast("python")


# ── 9. 织雾蛛 (spider): 灰白长足 · 紫腹垂着细丝 ────────────────────────────
def build_spider():
    clear_scene()
    abdomen = make_mat("SpidAbd", "#7c479e", roughness=0.48, emission="#9b54cc", emission_strength=0.40)
    cara = make_mat("SpidCara", "#b8bcc4", roughness=0.68)
    leg_m = make_mat("SpidLeg", "#ced4dc", roughness=0.62)
    fang = make_mat("SpidFang", "#e0aaff", roughness=0.35, emission="#c77dff", emission_strength=0.9)

    body = make_pivot("Body", (0, 0, 0.56))
    add_sphere("Cephalothorax", (0, -0.22, 0.0), (0.28, 0.30, 0.22), cara, body)
    # 8 long arched pale-grey spider legs
    for side in (-1, 1):
        for idx, (ya, yb, yc) in enumerate([(-0.34, -0.62, -0.82), (-0.18, -0.28, -0.36), (0.02, 0.10, 0.18), (0.18, 0.44, 0.68)]):
            pts = [(side * 0.22, ya, 0.02), (side * 0.68, yb, 0.34), (side * 0.98, yc, -0.54)]
            add_tube(f"SpidLeg_{side}_{idx}", pts, [0.048, 0.038, 0.022], leg_m, body, sides=6)

    head = make_pivot("Head", (0, -0.48, 0.56))
    add_eyes(head, -0.06, 0.08, 0.11, 0.042, "#e8ff78")
    add_eyes(head, -0.08, 0.02, 0.05, 0.032, "#e8ff78")
    for sx in (-1, 1):
        add_cone(f"Chelicera_{sx}", (sx * 0.09, -0.14, -0.08), 0.045, 0.012, 0.20, fang, head, rot=(math.pi * 0.78, 0, 0))

    tail = make_pivot("Tail", (0, 0.32, 0.66))
    add_sphere("PurpleAbdomen", (0, 0.18, 0.08), (0.42, 0.50, 0.38), abdomen, tail)

    export_beast("spider")


# ── 10. 赤耳洞蝠 (bat): 宽大的赤耳 · 边缘破裂的翼膜 ────────────────────────
def build_bat():
    clear_scene()
    fur = make_mat("BatFur", "#3b2c36", roughness=0.78)
    ear_m = make_mat("BatEar", "#d95763", roughness=0.52, emission="#b83b4a", emission_strength=0.35)
    wing_m = make_mat("BatWing", "#5e3645", roughness=0.62)

    body = make_pivot("Body", (0, 0, 1.05))
    add_sphere("Torso", (0, 0, 0), (0.24, 0.26, 0.34), fur, body)

    head = make_pivot("Head", (0, -0.16, 1.32))
    add_sphere("Skull", (0, -0.06, 0.04), (0.20, 0.20, 0.18), fur, head)
    add_eyes(head, -0.22, 0.06, 0.10, 0.040, "#ff9e9e")
    # Huge crimson ears
    for sx in (-1, 1):
        add_cone(f"BigRedEar_{sx}", (sx * 0.22, -0.02, 0.28), 0.15, 0.02, 0.42, ear_m, head, rot=(-0.12, sx * 0.38, 0), verts=5, flat=True)

    # Notched wide bat wings
    for tag, sx in [("ActionL", -1), ("ActionR", 1)]:
        wp = make_pivot(tag, (sx * 0.20, 0.02, 1.12))
        add_box("WingInner", (sx * 0.42, 0.02, 0.08), (0.76, 0.05, 0.46), wing_m, wp, rot=(0.18, 0, sx * -0.12), bevel=0.01)
        add_cone("WingTipA", (sx * 0.94, 0.04, 0.22), 0.24, 0.02, 0.62, wing_m, wp, rot=(0, sx * -math.pi * 0.42, 0), verts=4, flat=True)
        add_cone("WingTipB", (sx * 0.72, 0.04, -0.18), 0.16, 0.02, 0.44, ear_m, wp, rot=(0, sx * -math.pi * 0.62, 0), verts=4, flat=True)

    export_beast("bat")


# ── 11. 玄岩黑熊 (bear): 厚实玄毛 · 胸前月白斑纹与宽掌 ─────────────────────
def build_bear():
    clear_scene()
    fur = make_mat("BearFur", "#272930", roughness=0.84)
    moon = make_mat("BearMoon", "#eaeef5", roughness=0.65, emission="#b8cce0", emission_strength=0.25)
    claw = make_mat("BearClaw", "#d8c39e", roughness=0.45)

    body = make_pivot("Body", (0, 0, 0.72))
    add_sphere("Torso", (0, 0.08, 0.14), (0.62, 0.78, 0.56), fur, body)
    add_sphere("ShoulderHump", (0, -0.34, 0.32), (0.58, 0.46, 0.52), fur, body)
    # Moon-white chest crescent
    add_sphere("MoonMark", (0, -0.68, 0.10), (0.30, 0.14, 0.18), moon, body)
    add_four_legs(body, fur, claw, 0.38, -0.40, 0.52, 0.72, 0.20, 0.16)

    head = make_pivot("Head", (0, -0.78, 1.06))
    add_sphere("Skull", (0, -0.14, 0.04), (0.34, 0.34, 0.30), fur, head)
    add_sphere("Muzzle", (0, -0.44, -0.04), (0.18, 0.20, 0.15), make_mat("BearMuzzle", "#48444a"), head)
    add_eyes(head, -0.38, 0.12, 0.18, 0.045, "#f0b66b")
    for sx in (-1, 1):
        add_sphere(f"RoundEar_{sx}", (sx * 0.26, -0.04, 0.28), (0.12, 0.08, 0.12), fur, head)

    export_beast("bear")


# ── 12. 苍雷灵龙 (dragon): 青鳞长身 · 金角游须缠绕电弧凌空盘踞 ─────────────
def build_dragon():
    clear_scene()
    scale_m = make_mat("DragScale", "#2c7da0", roughness=0.40, metallic=0.18)
    belly = make_mat("DragBelly", "#90e0ef", roughness=0.50)
    gold = make_mat("DragGold", "#f4c95d", roughness=0.28, metallic=0.72, emission="#ffd166", emission_strength=0.45)
    bolt = make_mat("DragBolt", "#b39eff", roughness=0.15, emission="#b39eff", emission_strength=2.6)

    body = make_pivot("Body", (0, 0, 0.92))
    spine_pts = [
        (0.0, -0.72, 0.62),
        (0.32, -0.32, 0.42),
        (0.42, 0.18, 0.18),
        (0.02, 0.56, 0.34),
        (-0.42, 0.32, 0.56),
        (-0.36, -0.14, 0.28),
        (0.05, 0.12, -0.08),
        (0.46, 0.68, 0.02),
        (0.28, 1.18, 0.22),
    ]
    spine_r = [0.22, 0.25, 0.24, 0.22, 0.20, 0.18, 0.15, 0.11, 0.04]
    add_tube("DragonBody", spine_pts, spine_r, scale_m, body, sides=10)
    # Golden dorsal fin crests along back
    for i in range(1, 8):
        p = spine_pts[i]
        add_cone(f"Crest_{i}", (p[0], p[1], p[2] + spine_r[i] + 0.08), 0.07, 0.015, 0.24, gold, body, verts=5, flat=True)
    # Crackling thunder arc rings around hovering dragon
    for idx, p in enumerate([(0.32, -0.18, 0.42), (-0.36, 0.22, 0.50), (0.22, 0.58, 0.20)]):
        add_tube(f"Arc_{idx}", [(p[0] - 0.28, p[1], p[2] - 0.12), (p[0], p[1] - 0.14, p[2] + 0.22), (p[0] + 0.28, p[1] + 0.10, p[2] - 0.06)], [0.024, 0.032, 0.020], bolt, body, sides=5)

    head = make_pivot("Head", (0, -0.76, 1.56))
    add_box("DragSnout", (0, -0.34, 0.02), (0.30, 0.56, 0.24), scale_m, head, bevel=0.06)
    add_box("DragJaw", (0, -0.32, -0.11), (0.24, 0.46, 0.10), belly, head, bevel=0.04)
    add_eyes(head, -0.26, 0.12, 0.16, 0.055, "#d6c8ff")
    # Golden antlers & flowing whiskers
    for sx in (-1, 1):
        add_tube(f"GoldHorn_{sx}", [(sx * 0.11, -0.06, 0.14), (sx * 0.24, 0.24, 0.46), (sx * 0.34, 0.46, 0.64)], [0.05, 0.038, 0.016], gold, head, sides=6)
        add_tube(f"Whisker_{sx}", [(sx * 0.14, -0.52, -0.02), (sx * 0.42, -0.64, -0.10), (sx * 0.62, -0.38, -0.18)], [0.022, 0.018, 0.010], gold, head, sides=5)

    export_beast("dragon")


# ── 13. 炎棘巨蜥 (lizard): 赤纹颈冠 · 脊背尖棘与长尾 ───────────────────────
def build_lizard():
    clear_scene()
    hide = make_mat("LizHide", "#5c342b", roughness=0.66)
    frill = make_mat("LizFrill", "#ff6d3b", roughness=0.45, emission="#ff5a26", emission_strength=0.65)
    spine = make_mat("LizSpine", "#ffb347", roughness=0.42, emission="#ff8822", emission_strength=0.45)

    body = make_pivot("Body", (0, 0, 0.36))
    add_sphere("Torso", (0, 0.02, 0.04), (0.32, 0.64, 0.24), hide, body)
    for i in range(6):
        add_cone(f"Spine_{i}", (0, -0.44 + i * 0.20, 0.28), 0.065, 0.012, 0.24, spine, body, verts=5, flat=True)
    for sx in (-1, 1):
        for py in (-0.36, 0.36):
            add_tube(f"Leg_{sx}_{py}", [(sx * 0.26, py, 0.0), (sx * 0.50, py - 0.06, -0.06), (sx * 0.56, py - 0.14, -0.32)], [0.08, 0.065, 0.045], hide, body, sides=6)

    head = make_pivot("Head", (0, -0.58, 0.46))
    add_sphere("Skull", (0, -0.22, 0.04), (0.20, 0.32, 0.16), hide, head)
    # Flaring fiery neck frill!
    add_sphere("NeckFrill", (0, -0.04, 0.06), (0.48, 0.08, 0.40), frill, head, segs=10, rings=6, flat=True)
    add_eyes(head, -0.34, 0.10, 0.13, 0.045, "#ffdd66")

    tail = make_pivot("Tail", (0, 0.60, 0.36))
    add_tube("WhipTail", [(0, 0, 0), (0.14, 0.48, -0.02), (-0.10, 1.00, -0.04), (0.06, 1.48, -0.02)], [0.18, 0.13, 0.08, 0.025], hide, tail, sides=7)

    export_beast("lizard")


# ── 14. 金纹猛虎 (tiger): 玄金虎纹 · 阔额白颊与粗长虎尾 ────────────────────
def build_tiger():
    clear_scene()
    coat = make_mat("TigCoat", "#e3953b", roughness=0.68)
    stripe = make_mat("TigStripe", "#291e1a", roughness=0.78)
    cheek = make_mat("TigCheek", "#f4efe6", roughness=0.72)

    body = make_pivot("Body", (0, 0, 0.68))
    add_sphere("Torso", (0, 0.05, 0.06), (0.40, 0.78, 0.38), coat, body)
    add_sphere("Chest", (0, -0.44, 0.04), (0.36, 0.30, 0.36), cheek, body)
    # Black tiger stripes across back
    for i in range(4):
        add_sphere(f"Stripe_{i}", (0, -0.32 + i * 0.24, 0.24), (0.42, 0.06, 0.24), stripe, body, segs=8, rings=6)
    add_four_legs(body, coat, cheek, 0.26, -0.46, 0.50, 0.68, 0.12, 0.09)

    head = make_pivot("Head", (0, -0.76, 0.84))
    add_sphere("Skull", (0, -0.14, 0.04), (0.30, 0.30, 0.26), coat, head)
    add_sphere("Cheeks", (0, -0.22, -0.06), (0.34, 0.18, 0.16), cheek, head)
    add_eyes(head, -0.38, 0.10, 0.15, 0.045, "#ffe46b")
    for sx in (-1, 1):
        add_sphere(f"Ear_{sx}", (sx * 0.22, -0.04, 0.24), (0.09, 0.06, 0.09), stripe, head)

    tail = make_pivot("Tail", (0, 0.78, 0.74))
    add_tube("TigerTail", [(0, 0, 0), (0, 0.38, 0.08), (0.08, 0.76, 0.24), (0.14, 0.96, 0.42)], [0.075, 0.065, 0.055, 0.05], coat, tail, sides=7)
    add_sphere("TailTip", (0.14, 0.96, 0.42), (0.06, 0.08, 0.06), stripe, tail)

    export_beast("tiger")


# ── 15. 银霜孤狼 (wolf): 银灰长毛 · 竖耳蓬尾与寒目 ─────────────────────────
def build_wolf():
    clear_scene()
    coat = make_mat("WolfCoat", "#9fb0bf", roughness=0.76)
    frost = make_mat("WolfFrost", "#d8ecfa", roughness=0.65)
    dark = make_mat("WolfDark", "#546575", roughness=0.78)

    body = make_pivot("Body", (0, 0, 0.64))
    add_sphere("Torso", (0, 0.04, 0.04), (0.32, 0.68, 0.30), coat, body)
    add_sphere("Ruff", (0, -0.38, 0.10), (0.36, 0.30, 0.34), frost, body)
    add_four_legs(body, coat, dark, 0.21, -0.40, 0.44, 0.64, 0.085, 0.06)

    head = make_pivot("Head", (0, -0.64, 0.80))
    add_sphere("Skull", (0, -0.14, 0.06), (0.22, 0.26, 0.20), coat, head)
    add_cone("Snout", (0, -0.42, 0.02), 0.11, 0.05, 0.32, frost, head, rot=(-math.pi * 0.5, 0, 0))
    add_eyes(head, -0.32, 0.12, 0.12, 0.042, "#8ce8ff")
    for sx in (-1, 1):
        add_cone(f"Ear_{sx}", (sx * 0.14, -0.06, 0.28), 0.075, 0.015, 0.22, dark, head, rot=(-0.08, sx * 0.15, 0))

    tail = make_pivot("Tail", (0, 0.66, 0.68))
    add_tube("BushyTail", [(0, 0, 0), (0, 0.30, -0.06), (0, 0.60, 0.02), (0, 0.78, 0.14)], [0.09, 0.13, 0.12, 0.04], frost, tail, sides=7)

    export_beast("wolf")


# ── 16. 玄铁蛮牛 (ox): 宽阔黑角 · 厚肩粗蹄如山压境 ─────────────────────────
def build_ox():
    clear_scene()
    hide = make_mat("OxHide", "#363338", roughness=0.76)
    iron = make_mat("OxIron", "#1e1f24", roughness=0.42, metallic=0.35)
    brass = make_mat("OxBrass", "#d9a959", roughness=0.35, metallic=0.65)

    body = make_pivot("Body", (0, 0, 0.78))
    add_sphere("Torso", (0, 0.10, 0.10), (0.58, 0.84, 0.52), hide, body)
    add_sphere("MassiveShoulder", (0, -0.38, 0.28), (0.64, 0.50, 0.58), hide, body)
    add_four_legs(body, hide, iron, 0.38, -0.44, 0.54, 0.78, 0.17, 0.13)

    head = make_pivot("Head", (0, -0.82, 0.96))
    add_box("BullHead", (0, -0.22, -0.02), (0.42, 0.48, 0.38), hide, head, bevel=0.08)
    add_eyes(head, -0.38, 0.08, 0.20, 0.048, "#ffba66")
    # Brass nose ring & wide sweeping iron horns
    add_sphere("NoseRing", (0, -0.48, -0.14), (0.09, 0.04, 0.09), brass, head)
    for sx in (-1, 1):
        add_tube(f"Horn_{sx}", [(sx * 0.18, -0.10, 0.16), (sx * 0.56, -0.18, 0.24), (sx * 0.72, -0.48, 0.44)], [0.095, 0.072, 0.022], iron, head, sides=7)

    tail = make_pivot("Tail", (0, 0.88, 0.86))
    add_tube("OxTail", [(0, 0, 0), (0, 0.26, -0.32), (0, 0.32, -0.56)], [0.05, 0.035, 0.07], iron, tail, sides=6)

    export_beast("ox")


# ── 17. 赤焰雄狮 (lion): 赤金烈鬃 · 炽目雄躯口含烈焰 ───────────────────────
def build_lion():
    clear_scene()
    coat = make_mat("LionCoat", "#d48444", roughness=0.68)
    mane = make_mat("LionMane", "#c93b24", roughness=0.58, emission="#ff5e2b", emission_strength=0.55)
    gold = make_mat("LionGold", "#ffb347", roughness=0.45, emission="#ff9a2e", emission_strength=0.65)

    body = make_pivot("Body", (0, 0, 0.74))
    add_sphere("Torso", (0, 0.08, 0.06), (0.44, 0.78, 0.42), coat, body)
    add_four_legs(body, coat, mane, 0.28, -0.46, 0.52, 0.74, 0.14, 0.10)

    head = make_pivot("Head", (0, -0.68, 0.94))
    # Huge blazing crimson-gold mane collar
    add_sphere("ManeCore", (0, -0.02, 0.06), (0.56, 0.38, 0.56), mane, head, segs=10, rings=7, flat=True)
    for i in range(10):
        ang = i * math.tau / 10.0
        add_cone(f"ManeFlame_{i}", (math.cos(ang) * 0.48, 0.04, 0.06 + math.sin(ang) * 0.48), 0.14, 0.02, 0.34,
                 gold if i % 2 == 0 else mane, head, rot=(0.35, 0, ang - math.pi * 0.5), verts=5, flat=True)
    add_sphere("LionFace", (0, -0.28, 0.02), (0.28, 0.28, 0.26), coat, head)
    add_eyes(head, -0.50, 0.10, 0.14, 0.048, "#fff07a")

    tail = make_pivot("Tail", (0, 0.80, 0.80))
    add_tube("LionTail", [(0, 0, 0), (0, 0.42, 0.06), (0.06, 0.80, 0.26)], [0.06, 0.045, 0.04], coat, tail, sides=6)
    add_sphere("FlameTuft", (0.06, 0.86, 0.30), (0.12, 0.16, 0.12), gold, tail, flat=True)

    export_beast("lion")


def main():
    builders = [
        build_crab, build_boar, build_elephant, build_crocodile, build_pangolin,
        build_deer, build_crane, build_python, build_spider, build_bat,
        build_bear, build_dragon, build_lizard, build_tiger, build_wolf,
        build_ox, build_lion,
    ]
    print(f"Building all {len(builders)} spirit beast .glb models...")
    for fn in builders:
        fn()
    print("All 17 spirit beast models exported successfully!")


if __name__ == "__main__":
    main()
