"""
Blender 4.5.17 LTS script: builds high-craft stylized Chinese Xianxia pavilion
'山门客舍' (mortal_inn) with curved 3D barrel roof tiles, upturned flying eaves,
Dougong brackets, hollow lattice windows, beveled stone plinth & hanging lanterns.
Exports both .blend source and Godot-ready .glb.
"""

import math
import os
import bpy
import bmesh
from mathutils import Vector, Euler

OUT_BLEND = "/home/ryan/workspace/chenxian-ji/assets-src/blender/mortal_inn.blend"
OUT_GLB = "/home/ryan/workspace/chenxian-ji/src/ChenxianJi.Client/assets/models/mortal_inn.glb"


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


def add_bevel(obj, width=0.025, segments=2):
    mod = obj.modifiers.new(name="Bevel", type="BEVEL")
    mod.width = width
    mod.segments = segments
    mod.limit_method = "ANGLE"
    mod.angle_limit = math.radians(30)


def set_smooth_weighted(obj):
    if obj.type != "MESH":
        return
    for poly in obj.data.polygons:
        poly.use_smooth = True


def create_box(name, loc, size, mat, bevel=0.02, rot=(0.0, 0.0, 0.0)):
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=loc, rotation=rot)
    obj = bpy.context.active_object
    obj.name = name
    obj.scale = size
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    obj.data.materials.append(mat)
    if bevel > 0:
        add_bevel(obj, width=bevel, segments=2)
    return obj


def create_cylinder(name, loc, radius, height, mat, vertices=16, bevel=0.015, rot=(0.0, 0.0, 0.0)):
    bpy.ops.mesh.primitive_cylinder_add(vertices=vertices, radius=radius, depth=height, location=loc, rotation=rot)
    obj = bpy.context.active_object
    obj.name = name
    obj.data.materials.append(mat)
    if bevel > 0:
        add_bevel(obj, width=bevel, segments=2)
    set_smooth_weighted(obj)
    return obj


def build_lattice_window(name, center, width, height, depth, rot_z, mat_frame, mat_paper):
    """Builds a real 3D recessed Chinese wooden lattice window with glowing warm rice paper."""
    parent = bpy.data.objects.new(name, None)
    bpy.context.collection.objects.link(parent)
    parent.location = center
    parent.rotation_euler = (0.0, 0.0, rot_z)

    # Warm glowing rice paper backing
    paper = create_box(f"{name}_Paper", (0, 0.02, 0), (width - 0.06, 0.02, height - 0.06), mat_paper, bevel=0.0)
    paper.parent = parent

    # Outer wooden frame bars
    bar = 0.065
    for z in (-height * 0.5 + bar * 0.5, height * 0.5 - bar * 0.5):
        b = create_box(f"{name}_H", (0, 0, z), (width, depth, bar), mat_frame, bevel=0.008)
        b.parent = parent
    for x in (-width * 0.5 + bar * 0.5, width * 0.5 - bar * 0.5):
        b = create_box(f"{name}_V", (x, 0, 0), (bar, depth, height), mat_frame, bevel=0.008)
        b.parent = parent

    # Inner decorative Chinese lattice mullions (3x3 grid + inner square motif)
    mullion = 0.032
    for frac in (-0.22, 0.22):
        mh = create_box(f"{name}_MH", (0, -0.008, height * frac), (width - bar, depth * 0.75, mullion), mat_frame, bevel=0.005)
        mh.parent = parent
        mv = create_box(f"{name}_MV", (width * frac, -0.008, 0), (mullion, depth * 0.75, height - bar), mat_frame, bevel=0.005)
        mv.parent = parent

    # Center diamond filigree accent
    d_size = min(width, height) * 0.28
    for sx in (-1, 1):
        diag = create_box(f"{name}_D", (0, -0.012, 0), (d_size, depth * 0.65, mullion * 0.85), mat_frame, bevel=0.004, rot=(0, sx * math.pi * 0.25, 0))
        diag.parent = parent
    return parent


def build_dougong_bracket(name, loc, mat_wood, mat_trim):
    """Multi-tiered carved Chinese Dougong bracket set crowning each column."""
    parent = bpy.data.objects.new(name, None)
    bpy.context.collection.objects.link(parent)
    parent.location = loc

    tiers = [
        (0.00, (0.36, 0.36, 0.11), mat_trim),
        (0.10, (0.56, 0.24, 0.10), mat_wood),
        (0.10, (0.24, 0.56, 0.10), mat_wood),
        (0.20, (0.72, 0.28, 0.11), mat_trim),
        (0.20, (0.28, 0.72, 0.11), mat_trim),
    ]
    for idx, (dz, sz, m) in enumerate(tiers):
        b = create_box(f"{name}_T{idx}", (0, 0, dz), sz, m, bevel=0.012)
        b.parent = parent
    return parent


def build_palace_lantern(name, loc, mat_wood, mat_gold, mat_silk, mat_tassel):
    """Ornate hexagonal Chinese hanging palace lantern with glowing silk panes & tassel."""
    parent = bpy.data.objects.new(name, None)
    bpy.context.collection.objects.link(parent)
    parent.location = loc

    # Suspension rod & top cap
    rod = create_cylinder(f"{name}_Rod", (0, 0, 0.28), 0.02, 0.24, mat_wood, vertices=8, bevel=0.0)
    rod.parent = parent
    cap = create_cylinder(f"{name}_Cap", (0, 0, 0.16), 0.20, 0.07, mat_wood, vertices=6, bevel=0.01)
    cap.parent = parent
    base = create_cylinder(f"{name}_Base", (0, 0, -0.22), 0.17, 0.06, mat_wood, vertices=6, bevel=0.01)
    base.parent = parent

    # Glowing hexagonal warm silk core
    core = create_cylinder(f"{name}_Silk", (0, 0, -0.03), 0.145, 0.34, mat_silk, vertices=6, bevel=0.008)
    core.parent = parent

    # 6 wooden vertical ribs around the lantern
    for i in range(6):
        ang = i * math.pi / 3.0
        rib = create_box(
            f"{name}_Rib{i}",
            (math.cos(ang) * 0.155, math.sin(ang) * 0.155, -0.03),
            (0.025, 0.025, 0.36),
            mat_wood,
            bevel=0.004,
            rot=(0, 0, ang),
        )
        rib.parent = parent

    # Gold ring & red hanging tassel
    ring = create_cylinder(f"{name}_Ring", (0, 0, -0.27), 0.045, 0.03, mat_gold, vertices=10, bevel=0.005)
    ring.parent = parent
    tassel = create_cylinder(f"{name}_Tassel", (0, 0, -0.38), 0.032, 0.18, mat_tassel, vertices=8, bevel=0.005)
    tassel.parent = parent
    return parent


def build_curved_tiled_roof(width, depth, eaves_z, mat_tile_a, mat_tile_b, mat_gold, mat_ridge, mat_timber):
    """
    True Blender 3D curved Chinese roof with sweeping catenary curve, upturned corner flying eaves,
    individual 3D cylindrical barrel tiles (筒瓦), gold Wadang drip discs (瓦当), and sculpted ridge finials (鸱吻).
    Note: Blender +Z is up, -Y is front (becomes Godot +Z on export).
    """
    def roof_pt(u, t, side, lift=0.0):
        # u in [-1, 1] along X; t in [0, 1] from eave (0) to ridge (1); side in {-1 (front), +1 (back)}
        x = u * width * (0.58 - 0.095 * t)
        y = side * depth * 0.64 * (1.0 - t)
        # Graceful sweeping catenary sag + upturned corner flying eaves
        z = eaves_z + 1.72 * (t ** 1.45) + 0.34 * (abs(u) ** 5.0) * (1.0 - t) + lift
        return Vector((x, y, z))

    # 1. Under-deck curved roof shell (smooth shaded bmesh)
    bm = bmesh.new()
    u_steps = 20
    t_steps = 8
    for side in (-1.0, 1.0):
        grid = []
        for r in range(t_steps + 1):
            t = r / t_steps
            row = []
            for c in range(u_steps + 1):
                u = -1.0 + 2.0 * c / u_steps
                row.append(bm.verts.new(roof_pt(u, t, side, -0.04)))
            grid.append(row)
        for r in range(t_steps):
            for c in range(u_steps):
                v0, v1 = grid[r][c], grid[r][c + 1]
                v2, v3 = grid[r + 1][c + 1], grid[r + 1][c]
                if side < 0:
                    bm.faces.new((v0, v1, v2, v3))
                else:
                    bm.faces.new((v1, v0, v3, v2))

    # Gable triangular end walls under roof
    for end_u in (-1.0, 1.0):
        g_front = [bm.verts.new(roof_pt(end_u, r / t_steps, -1.0, -0.04)) for r in range(t_steps + 1)]
        g_back = [bm.verts.new(roof_pt(end_u, r / t_steps, 1.0, -0.04)) for r in range(t_steps + 1)]
        for r in range(t_steps):
            if end_u > 0:
                bm.faces.new((g_front[r], g_back[r], g_back[r + 1], g_front[r + 1]))
            else:
                bm.faces.new((g_back[r], g_front[r], g_front[r + 1], g_back[r + 1]))

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    deck_mesh = bpy.data.meshes.new("RoofDeckMesh")
    bm.to_mesh(deck_mesh)
    bm.free()
    deck_obj = bpy.data.objects.new("RoofDeck", deck_mesh)
    bpy.context.collection.objects.link(deck_obj)
    deck_obj.data.materials.append(mat_tile_a)
    sol = deck_obj.modifiers.new("Solidify", type="SOLIDIFY")
    sol.thickness = 0.09
    sol.offset = -1.0

    # 2. Individual 3D cylindrical barrel tiles (筒瓦) following the curved slope + gold Wadang end-caps (瓦当)
    tile_bm_a = bmesh.new()
    tile_bm_b = bmesh.new()
    gold_bm = bmesh.new()

    num_ribs = 19
    seg_t = 7
    tile_r = 0.068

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
        # Cap ends
        target_bm.faces.new(list(reversed(rings[0])))
        target_bm.faces.new(rings[-1])

    for side in (-1.0, 1.0):
        for col in range(num_ribs):
            u = -0.98 + 1.96 * col / (num_ribs - 1)
            pts = [roof_pt(u, r / seg_t, side, 0.032) for r in range(seg_t + 1)]
            target = tile_bm_a if col % 2 == 0 else tile_bm_b
            add_curved_tube(target, pts, tile_r, sides=6)

            # Gold embossed Wadang circular end-cap at eave tip (瓦当)
            eave_pt = pts[0]
            eave_dir = (pts[1] - pts[0]).normalized()
            add_curved_tube(gold_bm, [eave_pt - eave_dir * 0.055, eave_pt + eave_dir * 0.02], tile_r * 1.12, sides=8)

        # Sweeping corner hip beams (戗脊) along u = -1 and u = +1
        for edge_u in (-1.0, 1.0):
            hip_pts = [roof_pt(edge_u, r / seg_t, side, 0.085) for r in range(seg_t + 1)]
            # Extra upward curl at very tip of corner flying eave
            hip_pts[0] += Vector((edge_u * 0.14, side * 0.12, 0.12))
            add_curved_tube(gold_bm, hip_pts, 0.075, sides=6)

    for name, tbm, mat in [
        ("RoofTilesA", tile_bm_a, mat_tile_a),
        ("RoofTilesB", tile_bm_b, mat_tile_b),
        ("RoofGoldTrim", gold_bm, mat_gold),
    ]:
        bmesh.ops.recalc_face_normals(tbm, faces=tbm.faces)
        m = bpy.data.meshes.new(name + "Mesh")
        tbm.to_mesh(m)
        tbm.free()
        o = bpy.data.objects.new(name, m)
        bpy.context.collection.objects.link(o)
        o.data.materials.append(mat)
        set_smooth_weighted(o)

    # 3. Main Roof Spine Ridge (正脊) + Sculpted Upturned Chiwen End Finials (鸱吻)
    ridge_z = eaves_z + 1.76
    ridge_len = width * 0.99
    create_box("MainRidge", (0, 0, ridge_z), (ridge_len, 0.24, 0.24), mat_ridge, bevel=0.03)
    create_box("MainRidgeGoldBand", (0, 0, ridge_z + 0.14), (ridge_len * 0.92, 0.14, 0.07), mat_gold, bevel=0.015)

    for sx in (-1.0, 1.0):
        fx = sx * ridge_len * 0.49
        create_box(f"ChiwenBase_{sx}", (fx, 0, ridge_z + 0.22), (0.28, 0.22, 0.34), mat_gold, bevel=0.035)
        create_box(f"ChiwenTip_{sx}", (fx + sx * 0.10, 0, ridge_z + 0.46), (0.18, 0.16, 0.26), mat_gold, bevel=0.03, rot=(0, sx * 0.35, 0))

    # Timber fascia beams beneath front & back eaves
    for side in (-1.0, 1.0):
        create_box(f"EaveBeam_{side}", (0, side * depth * 0.57, eaves_z - 0.08), (width * 1.06, 0.15, 0.16), mat_timber, bevel=0.02)


def build_mortal_inn():
    clear_scene()

    # Refined PBR Xianxia Material Palette (matching xuejin-wendao's dignified celadon/crimson/warm-wood harmony)
    mat_granite = make_mat("GranitePlinth", (0.31, 0.38, 0.40), roughness=0.84)
    mat_coping = make_mat("PaleStoneCoping", (0.74, 0.78, 0.74), roughness=0.78)
    mat_planks = make_mat("VerandaPlanks", (0.58, 0.43, 0.29), roughness=0.76)
    mat_crimson = make_mat("CrimsonColumn", (0.45, 0.18, 0.13), roughness=0.58, coat=0.18)
    mat_darkwood = make_mat("DarkWalnutTrim", (0.24, 0.14, 0.10), roughness=0.66)
    mat_plaster = make_mat("WarmPlasterWall", (0.87, 0.84, 0.76), roughness=0.88)
    mat_tile_a = make_mat("GlazedTealTileA", (0.13, 0.31, 0.34), roughness=0.42, metallic=0.08, coat=0.35)
    mat_tile_b = make_mat("GlazedTealTileB", (0.17, 0.38, 0.40), roughness=0.45, metallic=0.08, coat=0.32)
    mat_ridge = make_mat("RidgeSlate", (0.12, 0.24, 0.28), roughness=0.50, metallic=0.12)
    mat_gold = make_mat("AgedBrassGold", (0.82, 0.66, 0.34), roughness=0.34, metallic=0.68)
    mat_paper = make_mat("WarmLatticePaper", (1.0, 0.85, 0.56), roughness=0.55, emission=(1.0, 0.78, 0.42), emission_strength=1.35)
    mat_silk = make_mat("LanternAmberSilk", (1.0, 0.80, 0.44), roughness=0.40, emission=(1.0, 0.68, 0.26), emission_strength=2.2)
    mat_tassel = make_mat("CrimsonTassel", (0.72, 0.16, 0.14), roughness=0.80)
    mat_jade_jar = make_mat("CeladonJar", (0.24, 0.56, 0.52), roughness=0.28, coat=0.45)

    W = 5.8
    D = 3.9
    front_y = -D * 0.5  # Front faces Blender -Y (= Godot +Z)

    # 1. Two-tier Beveled Stone Foundation + Veranda Deck + 3 Wide Stone Entry Steps
    create_box("StoneBaseLower", (0, 0, 0.20), (W + 0.72, D + 0.72, 0.40), mat_granite, bevel=0.035)
    create_box("StoneBaseCoping", (0, 0, 0.43), (W + 0.80, D + 0.80, 0.11), mat_coping, bevel=0.025)
    create_box("VerandaFloor", (0, 0, 0.505), (W + 0.24, D + 0.24, 0.05), mat_planks, bevel=0.012)

    for step in range(3):
        sh = 0.145 * (step + 1)
        sy = front_y - 1.05 + step * 0.34
        create_box(f"EntryStep_{step}", (0, sy, sh * 0.5), (W * 0.62, 0.38, sh), mat_coping, bevel=0.02)

    # Low stone cheek walls flanking the front steps
    for sx in (-1.0, 1.0):
        create_box(f"StepCheek_{sx}", (sx * (W * 0.31 + 0.14), front_y - 0.72, 0.28), (0.26, 1.06, 0.56), mat_granite, bevel=0.025)
        create_box(f"StepCheekCap_{sx}", (sx * (W * 0.31 + 0.14), front_y - 0.72, 0.59), (0.30, 1.10, 0.07), mat_coping, bevel=0.015)

    # 2. Carved Column Plinth Drums (柱础) + 4 Round Crimson Timber Columns + Dougong Brackets (斗拱)
    col_x = W * 0.5 - 0.38
    col_y = D * 0.5 - 0.36
    for sx in (-1.0, 1.0):
        for sy in (-1.0, 1.0):
            cx, cy = sx * col_x, sy * col_y
            create_cylinder(f"ColPlinth_{sx}_{sy}", (cx, cy, 0.62), 0.23, 0.22, mat_granite, vertices=8, bevel=0.02)
            create_cylinder(f"ColRing_{sx}_{sy}", (cx, cy, 0.75), 0.17, 0.07, mat_coping, vertices=12, bevel=0.01)
            create_cylinder(f"Column_{sx}_{sy}", (cx, cy, 1.98), 0.135, 2.42, mat_crimson, vertices=16, bevel=0.01)
            build_dougong_bracket(f"Dougong_{sx}_{sy}", (cx, cy, 3.16), mat_crimson, mat_darkwood)

    # Structural top tie-beams (额枋)
    create_box("BeamFront", (0, -col_y, 3.30), (W + 0.18, 0.24, 0.30), mat_crimson, bevel=0.02)
    create_box("BeamBack", (0, col_y, 3.30), (W + 0.18, 0.24, 0.30), mat_crimson, bevel=0.02)
    for sx in (-1.0, 1.0):
        create_box(f"BeamSide_{sx}", (sx * col_x, 0, 3.30), (0.24, D + 0.18, 0.30), mat_crimson, bevel=0.02)

    # Decorative carved wooden fretwork apron under front beam (雀替/挂落)
    create_box("FrontFretTrim", (0, -col_y - 0.06, 3.06), (W * 0.86, 0.08, 0.10), mat_darkwood, bevel=0.01)

    # 3. Warm Cream Plaster Walls + Real 3D Hollow Lattice Windows (镂空暖光木格窗)
    create_box("BackWall", (0, col_y - 0.06, 1.86), (W * 0.90, 0.20, 2.66), mat_plaster, bevel=0.015)
    create_box("BackWallSkirt", (0, col_y - 0.06, 0.72), (W * 0.91, 0.23, 0.42), mat_darkwood, bevel=0.012)
    build_lattice_window("BackWinL", (-1.35, col_y - 0.15, 1.95), 1.15, 1.05, 0.10, 0.0, mat_darkwood, mat_paper)
    build_lattice_window("BackWinR", (1.35, col_y - 0.15, 1.95), 1.15, 1.05, 0.10, 0.0, mat_darkwood, mat_paper)

    # Partial side walls with glowing lattice windows + side veranda railings
    for sx in (-1.0, 1.0):
        wx = sx * (col_x - 0.04)
        create_box(f"SideWall_{sx}", (wx, 0.48, 1.86), (0.18, D * 0.56, 2.66), mat_plaster, bevel=0.012)
        build_lattice_window(f"SideWin_{sx}", (wx + sx * 0.09, 0.55, 1.95), 1.15, 1.02, 0.10, sx * math.pi * 0.5, mat_darkwood, mat_paper)
        # Carved low wooden railing along front-side porch opening
        create_box(f"SideRailTop_{sx}", (wx, -0.96, 1.08), (0.10, 1.10, 0.08), mat_crimson, bevel=0.01)
        create_box(f"SideRailBot_{sx}", (wx, -0.96, 0.66), (0.10, 1.10, 0.08), mat_darkwood, bevel=0.01)
        for ry in (-1.28, -0.96, -0.64):
            create_box(f"SideBal_{sx}_{ry}", (wx, ry, 0.87), (0.07, 0.07, 0.36), mat_darkwood, bevel=0.008)

    # 4. Rich Inn Interior: 3-Tier Wine/Scroll Shelves, Ceramic Celadon Jars & Front Service Counter
    for lv in range(3):
        sz = 0.88 + lv * 0.50
        create_box(f"Shelf_{lv}", (0, col_y - 0.46, sz), (W * 0.68, 0.42, 0.07), mat_darkwood, bevel=0.01)
        for col in range(6):
            jx = (col - 2.5) * 0.58
            jar_r = 0.10 + (col + lv) % 3 * 0.025
            jar_h = 0.24 + (col * 2 + lv) % 3 * 0.06
            jm = mat_jade_jar if (col + lv) % 2 == 0 else mat_planks
            create_cylinder(f"Jar_{lv}_{col}", (jx, col_y - 0.46, sz + 0.04 + jar_h * 0.5), jar_r, jar_h, jm, vertices=12, bevel=0.015)

    # Front service counter with wooden ledger & celadon tea flask
    create_box("CounterBody", (0, -0.58, 0.94), (W * 0.54, 0.62, 0.82), mat_crimson, bevel=0.02)
    create_box("CounterTop", (0, -0.58, 1.38), (W * 0.58, 0.78, 0.10), mat_planks, bevel=0.018)
    create_box("CounterTrim", (0, -0.90, 0.95), (W * 0.48, 0.04, 0.64), mat_darkwood, bevel=0.01)
    create_cylinder("CounterFlask", (0.72, -0.58, 1.56), 0.11, 0.28, mat_jade_jar, vertices=12, bevel=0.015)
    create_box("CounterLedger", (-0.52, -0.56, 1.45), (0.58, 0.34, 0.04), mat_paper, bevel=0.006)

    # 5. Sweeping Curved 3D Tiled Roof (筒瓦 + 瓦当 + 飞檐 + 鸱吻)
    build_curved_tiled_roof(W, D, eaves_z=3.54, mat_tile_a=mat_tile_a, mat_tile_b=mat_tile_b, mat_gold=mat_gold, mat_ridge=mat_ridge, mat_timber=mat_darkwood)

    # 6. Twin Ornate Hexagonal Palace Lanterns under Front Eaves
    for sx in (-1.0, 1.0):
        build_palace_lantern(
            f"Lantern_{sx}",
            (sx * (W * 0.31), front_y - 0.12, 2.72),
            mat_darkwood,
            mat_gold,
            mat_silk,
            mat_tassel,
        )

    # 7. Carved Gold-Rimmed Wooden Plaque Frame under Front Eaves (Godot mounts crisp calligraphy text on front)
    create_box("PlaqueBacking", (0, front_y - 0.52, 3.38), (2.26, 0.10, 0.64), mat_darkwood, bevel=0.02, rot=(math.radians(24), 0, 0))
    create_box("PlaqueGoldRim", (0, front_y - 0.49, 3.39), (2.36, 0.06, 0.72), mat_gold, bevel=0.015, rot=(math.radians(24), 0, 0))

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
    build_mortal_inn()
