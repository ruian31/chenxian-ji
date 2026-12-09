"""
Blender 4.5.17 LTS High-Craft Sculpted 17-Beast Builder for 《尘仙纪》 (幽翠灵林).

Faithfully crafts all 17 stylized Xianxia spirit beasts with studio-grade anatomical detail:
  - Multi-layered expressive eyes (dark socket, colored iris, pupil, specular glint)
  - 2-segment articulated limbs, paws/hooves, individual curved claws/toenails
  - Layered armor plates, 49-scale pangolin carapace, 18-feather crane wings, 16-tuft fiery lion mane,
    Catmull-Rom tapered trunks/necks/coils/antlers/tusks/horns/whiskers, ragged bat membranes
  - True PBR material differentiation (matte fur, satin scales, metallic gold/brass, glossy eyes,
    emissive spirit accents for frost antlers, thunder dragon fins, fiery lion maw, spider venom eyes)
  - Clean articulated pivots (Body, Neck, Head, Jaw, Tail, ArmL/R, WingL/R, LegFL/FR/BL/BR)
    for rich Godot 4 animations!

Coordinate mapping:
  Authoring space matches Godot/Three.js (X=right, Y=up, Z=forward).
  Exact basis transform M = RotX(+90 deg) converts (tx, ty, tz) -> Blender (tx, -tz, ty)
  so glTF export_yup=True lands pixel-exact in Godot (X=right, Y=up, Z=forward).
"""

import math
import os
import bpy
import bmesh
from mathutils import Vector, Matrix, Euler

GLB_DIR = "/home/ryan/workspace/chenxian-ji/src/ChenxianJi.Client/assets/models"
os.makedirs(GLB_DIR, exist_ok=True)

# Basis transform: Three/Godot (X, Y_up, Z_fwd) -> Blender (X, -Z_fwd, Y_up)
M_G2B = Matrix.Rotation(math.pi * 0.5, 4, "X")
M_B2G = M_G2B.inverted()


def g2b_vec(x, y, z):
    return Vector((x, -z, y))


def g2b_scale(sx, sy, sz):
    return Vector((sx, sz, sy))


def g2b_rot_matrix(rx=0.0, ry=0.0, rz=0.0):
    r_g = Euler((rx, ry, rz), "XYZ").to_matrix().to_4x4()
    return M_G2B @ r_g @ M_B2G


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def hex_rgb(h):
    h = h.lstrip("#")
    return tuple(int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4))


def srgb_to_linear(c):
    return tuple(((v + 0.055) / 1.055) ** 2.4 if v > 0.04045 else v / 12.92 for v in c)


# Material presets for PBR richness
MAT_CACHE = {}


def make_mat(color_hex, style="default"):
    key = (color_hex.lower(), style)
    if key in MAT_CACHE and MAT_CACHE[key].name in bpy.data.materials:
        return MAT_CACHE[key]

    rgb = hex_rgb(color_hex)
    lin = srgb_to_linear(rgb)
    mat = bpy.data.materials.new(name=f"M_{color_hex.lstrip('#')}_{style}")
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (*lin, 1.0)

    if style == "eye_iris":
        bsdf.inputs["Roughness"].default_value = 0.14
        if "Coat Weight" in bsdf.inputs:
            bsdf.inputs["Coat Weight"].default_value = 0.85
        if "Emission Color" in bsdf.inputs:
            bsdf.inputs["Emission Color"].default_value = (*lin, 1.0)
            bsdf.inputs["Emission Strength"].default_value = 0.75
    elif style == "eye_glint":
        bsdf.inputs["Roughness"].default_value = 0.05
        if "Emission Color" in bsdf.inputs:
            bsdf.inputs["Emission Color"].default_value = (*lin, 1.0)
            bsdf.inputs["Emission Strength"].default_value = 1.6
    elif style == "eye_dark":
        bsdf.inputs["Roughness"].default_value = 0.18
        if "Coat Weight" in bsdf.inputs:
            bsdf.inputs["Coat Weight"].default_value = 0.6
    elif style == "metal":
        bsdf.inputs["Roughness"].default_value = 0.28
        bsdf.inputs["Metallic"].default_value = 0.72
        if "Emission Color" in bsdf.inputs:
            bsdf.inputs["Emission Color"].default_value = (*lin, 1.0)
            bsdf.inputs["Emission Strength"].default_value = 0.22
    elif style == "glow":
        bsdf.inputs["Roughness"].default_value = 0.26
        if "Emission Color" in bsdf.inputs:
            bsdf.inputs["Emission Color"].default_value = (*lin, 1.0)
            bsdf.inputs["Emission Strength"].default_value = 0.95
    elif style == "scale":
        bsdf.inputs["Roughness"].default_value = 0.44
        if "Coat Weight" in bsdf.inputs:
            bsdf.inputs["Coat Weight"].default_value = 0.32
    elif style == "horn":
        bsdf.inputs["Roughness"].default_value = 0.34
        if "Coat Weight" in bsdf.inputs:
            bsdf.inputs["Coat Weight"].default_value = 0.28
    elif style == "fur":
        bsdf.inputs["Roughness"].default_value = 0.84
    else:
        bsdf.inputs["Roughness"].default_value = 0.68

    MAT_CACHE[key] = mat
    return mat


class PartGroup:
    """Lightweight virtual joint tree in Godot/Three authoring space that builds clean Blender pivots + batched meshes."""

    def __init__(self, name, pos=(0.0, 0.0, 0.0), rot=(0.0, 0.0, 0.0), scale=1.0, parent=None):
        self.name = name
        self.pos = Vector(pos)
        self.rot = rot
        self.scale = scale if isinstance(scale, (tuple, list)) else (scale, scale, scale)
        self.parent = parent
        self.children = []
        self.prims = []  # list of (bm_factory, mat)
        if parent is not None:
            parent.children.append(self)

    def joint(self, name, x=0.0, y=0.0, z=0.0, rot=(0.0, 0.0, 0.0), scale=1.0):
        return PartGroup(name, (x, y, z), rot, scale, parent=self)

    def _add_mesh_local(self, bm, mat_spec, x=0.0, y=0.0, z=0.0, sx=1.0, sy=1.0, sz=1.0, rot=(0.0, 0.0, 0.0), smooth=True):
        # Transform geometry in Godot space first, then convert to Blender space
        s_mat = Matrix.Diagonal((sx, sy, sz, 1.0))
        r_mat = Euler(rot, "XYZ").to_matrix().to_4x4()
        t_mat = Matrix.Translation((x, y, z))
        xf = M_G2B @ t_mat @ r_mat @ s_mat @ M_B2G
        bmesh.ops.transform(bm, matrix=xf, verts=bm.verts)
        for f in bm.faces:
            f.smooth = smooth
        self.prims.append((bm, mat_spec))

    def mass(self, pigment, x, y, z, sx, sy, sz, rot=(0.0, 0.0, 0.0), style="default", segs=16, rings=10):
        bm = bmesh.new()
        bmesh.ops.create_uvsphere(bm, u_segments=segs, v_segments=rings, radius=1.0)
        self._add_mesh_local(bm, (pigment, style), x, y, z, sx, sy, sz, rot, smooth=True)

    def armor(self, pigment, x, y, z, sx, sy, sz, rx=0.0, ry=0.0, rz=0.0, style="scale", subdiv=1):
        bm = bmesh.new()
        bmesh.ops.create_icosphere(bm, subdivisions=subdiv, radius=1.0)
        self._add_mesh_local(bm, (pigment, style), x, y, z, sx, sy, sz, (rx, ry, rz), smooth=False)

    def spike(self, pigment, p_from, p_to, r_base, r_tip=0.004, sides=8, style="default", smooth=True):
        v0 = Vector(p_from)
        v1 = Vector(p_to)
        delta = v1 - v0
        length = delta.length
        if length < 1e-5:
            return
        center = (v0 + v1) * 0.5
        dir_g = delta / length
        bm = bmesh.new()
        bmesh.ops.create_cone(
            bm,
            cap_ends=True,
            cap_tris=False,
            segments=sides,
            radius1=r_base,
            radius2=max(0.002, r_tip),
            depth=length,
        )
        bmesh.ops.transform(bm, matrix=M_B2G, verts=bm.verts)
        up_g = Vector((0.0, 1.0, 0.0))
        quat = up_g.rotation_difference(dir_g)
        xf_g = Matrix.Translation(center) @ quat.to_matrix().to_4x4()
        bmesh.ops.transform(bm, matrix=M_G2B @ xf_g, verts=bm.verts)
        for f in bm.faces:
            f.smooth = smooth
        self.prims.append((bm, (pigment, style)))

    def taper(self, pigment, rows, sides=10, style="default", smooth=True):
        """Smooth Catmull-Rom lofted tube in Godot coordinates: rows = [[x, y, z, r], ...]."""
        if len(rows) < 2:
            return
        pts = [Vector(r[:3]) for r in rows]
        rads = [float(r[3]) for r in rows]

        def catmull(p0, p1, p2, p3, t):
            t2 = t * t
            t3 = t2 * t
            return 0.5 * (
                (2.0 * p1)
                + (-p0 + p2) * t
                + (2.0 * p0 - 5.0 * p1 + 4.0 * p2 - p3) * t2
                + (-p0 + 3.0 * p1 - 3.0 * p2 + p3) * t3
            )

        # Sample smooth spine
        samples = []
        sample_r = []
        sub = 4
        n = len(pts)
        for i in range(n - 1):
            p0 = pts[max(0, i - 1)]
            p1 = pts[i]
            p2 = pts[i + 1]
            p3 = pts[min(n - 1, i + 2)]
            for s in range(sub):
                t = s / sub
                samples.append(catmull(p0, p1, p2, p3, t))
                sample_r.append(rads[i] + (rads[i + 1] - rads[i]) * t)
        samples.append(pts[-1])
        sample_r.append(rads[-1])

        bm = bmesh.new()
        rings = []
        prev_n = None
        for i, p in enumerate(samples):
            if i == 0:
                tang = (samples[1] - p)
            elif i == len(samples) - 1:
                tang = (p - samples[i - 1])
            else:
                tang = (samples[i + 1] - samples[i - 1])
            if tang.length < 1e-6:
                tang = Vector((0, 0, 1))
            else:
                tang.normalize()

            if prev_n is None:
                ref = Vector((0, 1, 0)) if abs(tang.y) < 0.92 else Vector((1, 0, 0))
                nrm = tang.cross(ref).normalized()
            else:
                # Parallel transport frame prevents twisting artifacts!
                nrm = prev_n - tang * prev_n.dot(tang)
                if nrm.length < 1e-5:
                    ref = Vector((0, 1, 0)) if abs(tang.y) < 0.92 else Vector((1, 0, 0))
                    nrm = tang.cross(ref).normalized()
                else:
                    nrm.normalize()
            prev_n = nrm
            binrm = tang.cross(nrm).normalized()
            r = max(0.002, sample_r[i])
            ring = []
            for j in range(sides):
                ang = j * math.tau / sides
                v_g = p + (nrm * math.cos(ang) + binrm * math.sin(ang)) * r
                ring.append(bm.verts.new(g2b_vec(v_g.x, v_g.y, v_g.z)))
            rings.append(ring)

        for i in range(len(rings) - 1):
            for j in range(sides):
                nj = (j + 1) % sides
                try:
                    bm.faces.new((rings[i][j], rings[i][nj], rings[i + 1][nj], rings[i + 1][j]))
                except ValueError:
                    pass
        try:
            bm.faces.new(list(reversed(rings[0])))
        except ValueError:
            pass
        try:
            bm.faces.new(rings[-1])
        except ValueError:
            pass
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        for f in bm.faces:
            f.smooth = smooth
        self.prims.append((bm, (pigment, style)))

    def membrane(self, pigment, points, triangles, style="scale"):
        """Double-sided thin solidified wing/ear membrane."""
        bm = bmesh.new()
        verts_f = [bm.verts.new(g2b_vec(*p)) for p in points]
        for i in range(0, len(triangles), 3):
            a, b, c = triangles[i], triangles[i + 1], triangles[i + 2]
            try:
                bm.faces.new((verts_f[a], verts_f[b], verts_f[c]))
            except ValueError:
                pass
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bmesh.ops.solidify(bm, geom=bm.faces[:] + bm.edges[:] + bm.verts[:], thickness=0.016)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        for f in bm.faces:
            f.smooth = True
        self.prims.append((bm, (pigment, style)))

    def iris(self, x, y, z, pigment, scale=1.0):
        """Multi-layered expressive eye: socket + glowing iris + dark pupil + specular glint."""
        eye = self.joint(f"Eye_{x:.2f}", x, y, z, rot=(0.0, math.copysign(0.52, x), 0.0), scale=scale)
        eye.mass("#1e1a1d", 0, 0, 0, 0.115, 0.082, 0.065, style="eye_dark", segs=12, rings=8)
        eye.mass(pigment, 0, 0, 0.052, 0.087, 0.061, 0.026, style="eye_iris", segs=12, rings=8)
        eye.mass("#181214", 0.011, 0, 0.072, 0.029, 0.046, 0.011, style="eye_dark", segs=10, rings=6)
        eye.mass("#fff8df", -0.018, 0.025, 0.077, 0.017, 0.014, 0.008, style="eye_glint", segs=8, rings=6)

    def build_into_blender(self, parent_obj=None, is_animated_pivot=True):
        """Creates either a named Blender pivot (with merged multi-material mesh) or bakes into parent."""
        obj = bpy.data.objects.new(self.name, None)
        bpy.context.collection.objects.link(obj)
        obj.location = g2b_vec(self.pos.x, self.pos.y, self.pos.z)
        obj.rotation_euler = g2b_rot_matrix(*self.rot).to_euler()
        obj.scale = g2b_scale(*self.scale)
        if parent_obj is not None:
            obj.parent = parent_obj

        if self.prims:
            # Merge all primitives in this pivot into ONE multi-material mesh (dramatically smaller .glb + fewer draw calls!)
            merged_bm = bmesh.new()
            materials = []
            mat_to_idx = {}
            for sub_bm, (pigment, style) in self.prims:
                mat = make_mat(pigment, style)
                if mat.name not in mat_to_idx:
                    mat_to_idx[mat.name] = len(materials)
                    materials.append(mat)
                m_idx = mat_to_idx[mat.name]
                v_map = {}
                for v in sub_bm.verts:
                    v_map[v.index] = merged_bm.verts.new(v.co)
                sub_bm.verts.ensure_lookup_table()
                for f in sub_bm.faces:
                    try:
                        nf = merged_bm.faces.new([v_map[v.index] for v in f.verts])
                        nf.smooth = f.smooth
                        nf.material_index = m_idx
                    except ValueError:
                        pass
                sub_bm.free()

            mesh_data = bpy.data.meshes.new(self.name + "_Mesh")
            merged_bm.to_mesh(mesh_data)
            merged_bm.free()
            for mat in materials:
                mesh_data.materials.append(mat)

            mesh_obj = bpy.data.objects.new(self.name + "_Geo", mesh_data)
            bpy.context.collection.objects.link(mesh_obj)
            mesh_obj.parent = obj

        for child in self.children:
            child.build_into_blender(obj)
        return obj


def add_hooved_leg(body, name, at, length, width, pelt, hoof, style="fur"):
    hip = body.joint(name, *at)
    hip.mass(pelt, 0, -length * 0.22, 0, width, length * 0.36, width * 1.06, style=style)
    knee = hip.joint(name + "_Knee", 0, -length * 0.51, -0.08)
    knee.spike(pelt, (0, 0.09, 0), (0, -length * 0.44, 0.1), width * 0.65, width * 0.64, style=style)
    knee.mass(hoof, 0, -length * 0.46, 0.12, width * 0.78, length * 0.105, width, rot=(-0.12, 0, 0), style="horn")
    return hip


def export_beast(species_id, root_group, overall_scale=0.82):
    clear_scene()
    MAT_CACHE.clear()
    root_group.scale = (overall_scale, overall_scale, overall_scale)
    root_group.build_into_blender(None)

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
    print(f"  Exported sculpted beast_{species_id}.glb ({size_kb:.1f} KB)")


# ── 1. 岩甲蟹 (crab) ────────────────────────────────────────────────────────
def build_crab():
    body = PartGroup("Body")
    shell, edge, stone, claw = "#4d827b", "#779789", "#284849", "#a17a5c"
    body.mass(stone, 0, 0.54, 0.02, 1.02, 0.32, 0.83, style="scale")
    body.armor(shell, 0, 0.79, -0.08, 1.04, 0.47, 0.83, style="scale")
    body.mass("#294b4b", 0, 0.62, 0.42, 0.68, 0.22, 0.46, style="scale")
    for i in range(13):
        a = i * math.tau / 13
        body.armor(edge if i % 3 else "#a0a88c", 0.88 * math.sin(a), 0.82, 0.65 * math.cos(a), 0.22, 0.17, 0.22, rz=a * 0.4, style="scale")
    for i in range(5):
        body.armor("#688c7d" if i % 2 else "#315b5d", (i - 2) * 0.26, 1.09 - abs(i - 2) * 0.068, -0.15, 0.23, 0.19, 0.57, rz=i * 0.12 - 0.24, style="scale")

    head = body.joint("Head", 0, 0.79, 0.60)
    for side in (-1, 1):
        for i in range(4):
            leg = body.joint(f"Leg_{side}_{i}", side * 0.65, 0.55, 0.35 - i * 0.26)
            knee = (side * (0.62 - i * 0.035), 0.17, 0.11 - i * 0.10)
            leg.spike(shell, (0, 0, 0), knee, 0.12, 0.08, style="scale")
            leg.armor(edge, *knee, 0.125, 0.11, 0.115, style="scale")
            leg.spike(stone, knee, (side * (0.98 - i * 0.03), -0.51, 0.24 - i * 0.11), 0.105, 0.027, style="horn")
        eye_j = head.joint(f"EyeStalk_{side}", side * 0.36, 0, 0)
        eye_j.spike(shell, (0, -0.16, -0.12), (side * 0.10, 0.21, 0.17), 0.077, 0.086, style="scale")
        eye_j.iris(side * 0.11, 0.21, 0.17, "#f4c263", 0.93)

        arm_name = "ActionR" if side == 1 else "ActionL"
        arm = body.joint(arm_name, side * 0.58, 0.58, 0.52, scale=(1.20 if side == 1 else 0.84))
        arm.spike(stone, (0, -0.09, -0.18), (side * 0.45, -0.02, 0.29), 0.13, 0.175, style="scale")
        palm = arm.joint("Palm", side * 0.43, 0.03, 0.32)
        palm.armor(claw, 0, 0.02, 0.13, 0.29, 0.22, 0.31, rz=-side * 0.23, style="horn")
        palm.taper(claw, [[side * 0.15, 0.02, 0.23, 0.17], [side * 0.28, 0.09, 0.55, 0.115], [side * 0.09, 0.10, 0.78, 0.018]], style="horn")
        finger = palm.joint("Finger", -side * 0.14, 0, 0.23)
        finger.taper("#d6a578", [[0, 0, 0, 0.141], [-side * 0.13, 0.05, 0.28, 0.10], [side * 0.12, 0.10, 0.49, 0.012]], style="horn")

    export_beast("crab", body, overall_scale=0.80)


# ── 2. 铁鬃山猪 (boar) ──────────────────────────────────────────────────────
def build_boar():
    body = PartGroup("Body")
    dark, pelt, ridge = "#372c2b", "#795444", "#514345"
    body.mass(pelt, 0, 0.99, -0.15, 0.53, 0.53, 0.97, style="fur")
    body.mass(ridge, 0, 1.13, 0.36, 0.63, 0.61, 0.63, style="fur")
    for i in range(14):
        z = 0.63 - i * 0.105
        peak = math.sin(i / 15.0 * math.pi) * 0.20
        body.spike("#925e48" if i % 4 == 0 else dark,
                   ((i % 3 - 1) * 0.12, 1.53 - max(0, i - 7) * 0.047, z),
                   ((i % 3 - 1) * 0.19, 1.72 + peak - max(0, i - 6) * 0.063, z - 0.22),
                   0.13, 0.006, sides=6, style="fur")
    add_hooved_leg(body, "LegFL", (-0.38, 0.86, 0.52), 0.79, 0.19, dark, "#242126")
    add_hooved_leg(body, "LegFR", (0.38, 0.86, 0.52), 0.79, 0.19, dark, "#242126")
    add_hooved_leg(body, "LegBL", (-0.38, 0.86, -0.73), 0.79, 0.19, dark, "#242126")
    add_hooved_leg(body, "LegBR", (0.38, 0.86, -0.73), 0.79, 0.19, dark, "#242126")

    tail = body.joint("Tail", 0, 1.18, -0.91)
    tail.taper(pelt, [[0, 0, 0, 0.089], [0, 0.07, -0.30, 0.055], [0.14, -0.08, -0.40, 0.023]], style="fur")

    head = body.joint("Head", 0, 0.98, 0.59)
    head.mass(pelt, 0, 0.02, 0.32, 0.43, 0.41, 0.50, style="fur")
    head.mass("#755450", 0, -0.13, 0.68, 0.29, 0.25, 0.36, style="fur")
    head.mass("#b28677", 0, -0.09, 0.94, 0.277, 0.177, 0.09, style="default")
    for side in (-1, 1):
        head.mass(dark, side * 0.103, -0.069, 1.012, 0.042, 0.032, 0.018, style="eye_dark")
        head.armor(ridge, side * 0.32, 0.41, 0.12, 0.14, 0.26, 0.112, rz=-side * 0.31, style="fur")
        head.armor("#ad7168", side * 0.35, 0.46, 0.19, 0.075, 0.14, 0.047, rz=-side * 0.31, style="default")
        head.taper("#e9d5a1", [[side * 0.26, -0.26, 0.49, 0.12], [side * 0.46, -0.20, 0.68, 0.10],
                              [side * 0.53, 0.045, 0.83, 0.069], [side * 0.49, 0.32, 0.77, 0.012]], style="horn")
        head.iris(side * 0.34, 0.11, 0.48, "#ffba66", 0.78)

    export_beast("boar", body, overall_scale=0.80)


# ── 3. 岩背巨象 (elephant) ──────────────────────────────────────────────────
def build_elephant():
    body = PartGroup("Body")
    skin, fold, boulder = "#777f83", "#505c62", "#687271"
    body.mass(skin, 0, 1.55, -0.24, 0.85, 0.89, 1.09, style="default")
    body.mass("#92948a", 0, 1.73, 0.39, 0.87, 0.90, 0.78, style="default")
    for idx, (side, end, nm) in enumerate([(-1, 1, "LegFL"), (1, 1, "LegFR"), (-1, -1, "LegBL"), (1, -1, "LegBR")]):
        hip = body.joint(nm, side * 0.56, 1.29, end * 0.62)
        hip.mass(skin, 0, -0.34, 0, 0.275, 0.55, 0.29, style="default")
        knee = hip.joint(nm + "_Knee", 0, -0.66, 0)
        knee.spike(fold, (0, 0.12, 0), (0, -0.53, 0.02), 0.235, 0.244, style="default")
        knee.mass(skin, 0, -0.51, 0.047, 0.255, 0.14, 0.28, style="default")
        for i in (-1, 0, 1):
            knee.mass("#b9b3a3", i * 0.118, -0.57, 0.25, 0.05, 0.05, 0.039, style="horn")
    for row in range(3):
        for col in range(-2, 3):
            y = 2.27 - 0.10 * abs(col) + math.sin(row) * 0.16
            z = 0.64 - row * 0.54 + (col % 2) * 0.08
            body.armor(boulder if (col + row) % 3 else "#a19e89", col * 0.30, y, z, 0.28, 0.17 + 0.04 * row, 0.37, rz=-col * 0.20, style="scale")

    tail = body.joint("Tail", 0, 1.46, -1.18)
    tail.taper(skin, [[0, 0, 0, 0.094], [0.04, -0.36, -0.21, 0.063], [0.02, -0.87, -0.20, 0.028]], style="default")
    tail.mass(fold, 0.02, -0.84, -0.20, 0.072, 0.15, 0.063, style="fur")

    head = body.joint("Head", 0, 1.60, 0.77)
    head.mass(skin, 0, 0.05, 0.30, 0.58, 0.57, 0.56, style="default")
    head.armor(boulder, 0, 0.46, 0.50, 0.43, 0.22, 0.42, style="scale")
    for side in (-1, 1):
        ear = head.joint("ActionR" if side == 1 else "ActionL", side * 0.38, 0.17, 0.12)
        ear.mass(fold, side * 0.42, -0.07, -0.07, 0.51, 0.62, 0.14, rot=(0, 0, side * 0.27), style="default")
        ear.mass("#998680", side * 0.44, -0.08, 0.045, 0.397, 0.49, 0.09, rot=(0, 0, side * 0.27), style="default")
        head.taper("#e4d3a2", [[side * 0.37, -0.20, 0.52, 0.125], [side * 0.53, -0.42, 0.85, 0.107],
                              [side * 0.60, -0.44, 1.13, 0.075], [side * 0.64, -0.22, 1.39, 0.013]], style="horn")
        head.iris(side * 0.44, 0.11, 0.54, "#eab877", 0.82)

    trunk = head.joint("Trunk", 0, -0.02, 0.70)
    trunk.taper(skin, [[0, 0.02, 0, 0.245], [0, -0.38, 0.26, 0.20], [0, -0.84, 0.31, 0.156],
                       [0.03, -1.17, 0.43, 0.125], [0.065, -1.23, 0.67, 0.103], [0.08, -1.12, 0.81, 0.098]], sides=12, style="default")
    for i in range(5):
        y = -0.19 - i * 0.15
        trunk.taper(fold, [[-0.156, y, 0.29, 0.009], [0, y - 0.02, 0.43 + i * 0.015, 0.025], [0.153, y, 0.29, 0.009]], sides=6, style="default")
    trunk.mass(fold, 0.08, -1.11, 0.808, 0.091, 0.066, 0.048, style="default")

    export_beast("elephant", body, overall_scale=0.82)


# ── 4. 苔背巨鳄 (crocodile) ─────────────────────────────────────────────────
def build_crocodile():
    body = PartGroup("Body")
    dark, hide, moss = "#313e31", "#5b7444", "#82935e"
    body.mass(dark, 0, 0.44, -0.12, 0.60, 0.42, 1.16, style="scale")
    body.mass(hide, 0, 0.60, 0.14, 0.54, 0.35, 0.91, style="scale")
    for side in (-1, 1):
        for end, nm in [(1, "F"), (-1, "B")]:
            leg = body.joint(f"Leg{nm}{'R' if side == 1 else 'L'}", side * 0.36, 0.37, end * 0.57)
            knee = (side * 0.34, -0.07, -0.13)
            leg.spike(hide, (0, 0, 0), knee, 0.17, 0.13, style="scale")
            leg.spike(dark, knee, (side * 0.41, -0.29, 0.12), 0.13, 0.11, style="scale")
            for i in range(3):
                leg.spike("#a5a181", (side * (0.33 + i * 0.085), -0.29, 0.10), (side * (0.35 + i * 0.085), -0.31, 0.27), 0.038, style="horn")
        for i in range(7):
            body.armor(moss if i % 3 else "#a1a077", side * (0.24 + 0.04 * (i % 2)), 0.85 - abs(i - 3) * 0.035, 0.74 - i * 0.26, 0.177, 0.139, 0.196, rz=-side * 0.32, style="scale")

    tail = body.joint("Tail", 0, 0.43, -0.84)
    tail.taper(hide, [[0, 0, 0, 0.38], [0, -0.08, -0.44, 0.29], [0.15, -0.13, -0.91, 0.16], [0.37, -0.19, -1.29, 0.05], [0.51, -0.18, -1.46, 0.009]], style="scale")
    for i in range(6):
        x = i * i * 0.014
        tail.spike(moss, (x, 0.22 - i * 0.047, -0.14 - i * 0.20), (x, 0.39 - i * 0.075, -0.23 - i * 0.20), 0.115 - i * 0.01, 0.005, sides=5, style="scale")

    head = body.joint("Head", 0, 0.51, 0.76)
    head.armor(hide, 0, 0.001, 0.29, 0.41, 0.23, 0.50, style="scale")
    head.mass(hide, 0, -0.035, 0.61, 0.32, 0.14, 0.51, style="scale")
    jaw = head.joint("Jaw", 0, -0.12, 0.13)
    jaw.mass("#ab9d72", 0, -0.08, 0.49, 0.31, 0.12, 0.49, style="scale")
    for side in (-1, 1):
        head.iris(side * 0.28, 0.17, 0.38, "#e8d07a", 0.71)
        head.mass(dark, side * 0.16, 0.067, 0.98, 0.046, 0.028, 0.036, style="eye_dark")
        for i in range(5):
            head.spike("#e0d2a6", (side * (0.28 - i * 0.019), -0.10, 0.43 + i * 0.118),
                       (side * (0.28 - i * 0.020), -0.208, 0.45 + i * 0.118), 0.036, style="horn")

    export_beast("crocodile", body, overall_scale=0.80)


# ── 5. 赤鳞穿山兽 (pangolin) ────────────────────────────────────────────────
def build_pangolin():
    body = PartGroup("Body")
    copper, dark = "#b57455", "#523c3b"
    roll = body.joint("Roll", 0, 0.80, 0)
    roll.mass(dark, 0, -0.04, 0, 0.52, 0.58, 0.81, style="fur")
    roll.mass("#917258", 0, -0.18, 0.38, 0.46, 0.45, 0.58, style="fur")
    for row in range(7):
        z = 0.64 - row * 0.21
        width = 0.49 - 0.027 * abs(row - 3)
        for edge in range(7):
            angle = (edge - 3 + (0.24 if row % 2 else -0.17)) * 0.38
            x = math.sin(angle) * width
            y = math.cos(angle) * (0.48 + 0.13 * math.sin((row + 1) / 8.0 * math.pi))
            roll.armor(copper if (row + edge) % 4 else "#d9a16f", x, y, z, 0.16, 0.084, 0.244, rx=-0.27 + row * 0.05, rz=-angle, style="scale")

    head = roll.joint("Head", 0, -0.13, 0.64)
    head.mass("#95765d", 0, 0.01, 0.21, 0.30, 0.28, 0.41, style="scale")
    head.mass(copper, 0, -0.068, 0.53, 0.151, 0.132, 0.22, style="scale")
    head.mass("#322a31", 0, -0.064, 0.69, 0.105, 0.082, 0.10, style="eye_dark")
    for side in (-1, 1):
        head.iris(side * 0.23, 0.07, 0.29, "#f5c78c", 0.64)
        for end, nm in [(1, "F"), (-1, "B")]:
            leg = roll.joint(f"Leg{nm}{'R' if side == 1 else 'L'}", side * 0.31, -0.29, end * 0.43)
            leg.mass("#714b42", side * 0.065, -0.15, 0.07, 0.16, 0.23, 0.18, style="fur")
            for i in (-1, 0, 1):
                x = side * 0.08 + i * 0.077
                leg.taper("#d3bd9b", [[x, -0.30, 0.12, 0.05], [x, -0.405, 0.20, 0.035], [x, -0.46, 0.28, 0.004]], sides=6, style="horn")

    tail = roll.joint("Tail", 0, -0.09, -0.59)
    tail.taper(dark, [[0, 0.04, 0.04, 0.32], [0, -0.05, -0.38, 0.26], [0.11, -0.14, -0.78, 0.17], [0.21, -0.08, -1.07, 0.02]], style="scale")
    for i in range(6):
        tail.armor(copper if i % 2 else "#995641", i * 0.038, 0.271 - i * 0.055, -0.15 - i * 0.148, 0.24 - i * 0.027, 0.105, 0.205, style="scale")

    export_beast("pangolin", body, overall_scale=0.80)


# ── 6. 霜角白鹿 (deer) ──────────────────────────────────────────────────────
def build_deer():
    body = PartGroup("Body")
    fur, dusk, hoof = "#d8d9cf", "#a8b0b0", "#495961"
    body.mass(fur, 0, 1.27, -0.27, 0.38, 0.44, 0.98, style="fur")
    body.mass(dusk, 0, 1.32, -0.78, 0.37, 0.43, 0.48, style="fur")
    body.mass("#eff0df", 0, 1.26, 0.36, 0.40, 0.44, 0.46, style="fur")
    for i in range(7):
        for side in (-1, 1):
            body.mass("#f5f7ee", side * (0.37 - (i % 3) * 0.018), 1.41 + (i % 3) * 0.086, -0.72 + i * 0.16, 0.029, 0.034, 0.050, style="fur", segs=8, rings=6)
    add_hooved_leg(body, "LegFL", (-0.27, 1.16, 0.49), 1.11, 0.11, dusk, hoof)
    add_hooved_leg(body, "LegFR", (0.27, 1.16, 0.49), 1.11, 0.11, dusk, hoof)
    add_hooved_leg(body, "LegBL", (-0.27, 1.16, -0.79), 1.11, 0.11, dusk, hoof)
    add_hooved_leg(body, "LegBR", (0.27, 1.16, -0.79), 1.11, 0.11, dusk, hoof)

    tail = body.joint("Tail", 0, 1.23, -1.11)
    tail.mass("#f2efe2", 0, 0, 0, 0.153, 0.19, 0.159, rot=(-0.43, 0, 0), style="fur")

    neck = body.joint("Neck", 0, 1.43, 0.36)
    neck.taper(fur, [[0, -0.30, -0.13, 0.34], [0, 0.08, 0.15, 0.31], [0, 0.49, 0.37, 0.22], [0, 0.65, 0.51, 0.18]], style="fur")
    head = neck.joint("Head", 0, 0.58, 0.44)
    head.mass(fur, 0, 0.02, 0.08, 0.25, 0.269, 0.375, style="fur")
    head.mass("#b8bbac", 0, -0.10, 0.33, 0.153, 0.146, 0.21, style="fur")
    head.mass(hoof, 0, -0.094, 0.49, 0.131, 0.079, 0.079, style="eye_dark")
    for side in (-1, 1):
        head.iris(side * 0.196, 0.05, 0.22, "#a0daec", 0.74)
        head.armor("#babcb1", side * 0.28, 0.23, -0.02, 0.123, 0.252, 0.088, rz=-side * 0.58, style="fur")
        head.armor("#b98f87", side * 0.31, 0.255, 0.04, 0.078, 0.147, 0.042, rz=-side * 0.56, style="default")
        ant = head.joint(f"Antler_{side}", side * 0.16, 0.19, -0.08)
        ant.taper("#9be8ff", [[0, 0.02, 0, 0.095], [side * 0.13, 0.27, -0.15, 0.076], [side * 0.31, 0.47, -0.29, 0.057], [side * 0.51, 0.60, -0.48, 0.013]], sides=7, style="glow")
        ant.taper("#c8f4ff", [[side * 0.13, 0.27, -0.15, 0.062], [side * 0.12, 0.46, 0.01, 0.047], [side * 0.16, 0.63, 0.099, 0.009]], sides=6, style="glow")
        ant.taper("#c8f4ff", [[side * 0.30, 0.46, -0.27, 0.049], [side * 0.29, 0.68, -0.27, 0.033], [side * 0.26, 0.80, -0.21, 0.009]], sides=6, style="glow")
        ant.taper("#daf8ff", [[side * 0.40, 0.53, -0.38, 0.040], [side * 0.55, 0.71, -0.26, 0.025], [side * 0.61, 0.78, -0.19, 0.009]], sides=6, style="glow")

    export_beast("deer", body, overall_scale=0.80)


# ── 7. 折风妖鹤 (crane) ─────────────────────────────────────────────────────
def build_crane():
    body = PartGroup("Body")
    ivory, pearl, ink = "#ede5d3", "#bec6bd", "#283542"
    body.mass(ivory, 0, 1.39, -0.10, 0.35, 0.41, 0.62, style="fur")
    body.mass(pearl, 0, 1.26, 0.19, 0.28, 0.31, 0.39, style="fur")
    tail = body.joint("Tail", 0, 1.48, -0.58)
    for i in range(-2, 3):
        tail.armor(pearl if i % 2 else ink, i * 0.11, 0, -0.05, 0.09, 0.068, 0.40, ry=-i * 0.15, rz=i * -0.10, style="scale")

    head = body.joint("Head", 0, 1.48, 0.28)
    head.taper(ivory, [[0, -0.17, -0.12, 0.24], [0, 0.18, 0.24, 0.183], [0, 0.43, 0.18, 0.116], [0, 0.71, 0.10, 0.096], [0, 0.90, 0.22, 0.112]], style="fur")
    head.taper(ink, [[0, 0.43, 0.245, 0.066], [0, 0.66, 0.17, 0.086], [0, 0.90, 0.24, 0.096]], style="fur")
    head.mass(ivory, 0, 0.90, 0.266, 0.129, 0.128, 0.214, style="fur")
    head.armor("#d94842", 0, 1.01, 0.267, 0.105, 0.045, 0.147, style="glow")
    head.spike("#bd9c5e", (0, 0.87, 0.39), (0, 0.83, 0.80), 0.083, 0.009, style="horn")

    for side in (-1, 1):
        head.iris(side * 0.105, 0.925, 0.35, "#f5d09b", 0.45)
        leg = body.joint("LegFR" if side == 1 else "LegFL", side * 0.17, 1.15, -0.06)
        leg.spike("#ac8f70", (0, 0.04, 0.02), (0, -0.50, -0.19), 0.065, 0.045, style="horn")
        knee = leg.joint("Knee", 0, -0.50, -0.19)
        knee.spike("#b69d7f", (0, 0.02, 0), (0, -0.58, 0.13), 0.042, 0.028, style="horn")
        for i in (-1, 0, 1):
            knee.spike("#bf9d7e", (0, -0.59, 0.11), (i * 0.092, -0.61, 0.32), 0.023, 0.006, style="horn")

        wing = body.joint("ActionR" if side == 1 else "ActionL", side * 0.23, 1.55, 0.12, rot=(0, side * 0.25, side * 0.12))
        wing.mass(ivory, side * 0.39, -0.03, -0.23, 0.56, 0.13, 0.42, style="fur")
        tip = wing.joint("WingTip", side * 0.63, -0.025, -0.21)
        for i in range(9):
            x = i * 0.061
            flong = 0.64 if i > 4 else 0.52
            ry = side * (-0.73 - i * 0.084)
            tip.armor("#65717a" if i < 3 else ink, side * (x + 0.14), -0.022 - i * 0.005, -0.26 + i * 0.043, 0.118, 0.045, flong, ry=ry, style="scale")
            tip.armor(ivory if i % 4 else pearl, side * (x + 0.064), 0.015 - i * 0.005, -0.17 + i * 0.047, 0.103, 0.039, flong * 0.60, ry=ry, style="fur")

    export_beast("crane", body, overall_scale=0.80)


# ── 8. 青纹巨蟒 (python) ────────────────────────────────────────────────────
def build_python():
    body = PartGroup("Body")
    jade, belly = "#476f55", "#a9ac71"
    rings = []
    for i in range(41):
        a = i * 0.263 - 1.17
        radius = 0.12 + i * 0.025
        rings.append([math.sin(a) * radius, 0.21 + 0.26 * (1.0 - i / 40.0), math.cos(a) * radius, 0.235 - 0.228 * ((i / 40.0) ** 1.8)])
    body.taper(jade, rings, sides=11, style="scale")
    for i in range(2, len(rings), 2):
        x, y, z, r = rings[i]
        body.armor(belly if i % 6 == 2 else "#6b9570", x, y + r * 0.88, z, r * 0.81, r * 0.26, r * 0.25, ry=i * 0.263 - 1.17, style="scale")

    neck = body.joint("Neck", -0.11, 0.43, 0.12)
    neck.taper(jade, [[0, -0.02, -0.04, 0.245], [-0.16, 0.33, -0.19, 0.23], [-0.16, 0.65, -0.23, 0.198], [-0.07, 0.91, -0.02, 0.17], [0, 0.99, 0.17, 0.155]], sides=11, style="scale")
    neck.taper(belly, [[0, -0.04, 0.119, 0.144], [-0.16, 0.36, -0.015, 0.131], [-0.16, 0.62, -0.059, 0.122], [-0.07, 0.85, 0.128, 0.104], [0, 0.96, 0.283, 0.105]], sides=8, style="scale")
    for i in range(5):
        neck.armor("#6b9570" if i % 2 else "#8aab75", -0.15 + max(0, i - 2) * 0.034, 0.24 + i * 0.143, -0.33 + max(0, i - 2) * 0.08, 0.145, 0.059, 0.071, style="scale")

    head = neck.joint("Head", 0, 0.995, 0.12)
    head.armor("#426b55", 0, 0.015, 0.15, 0.258, 0.176, 0.37, style="scale")
    head.armor("#83a475", 0, 0.14, 0.18, 0.182, 0.065, 0.23, style="scale")
    jaw = head.joint("Jaw", 0, -0.073, -0.031)
    jaw.mass(belly, 0, -0.06, 0.21, 0.198, 0.087, 0.289, style="scale")
    for side in (-1, 1):
        head.iris(side * 0.181, 0.071, 0.259, "#e7c560", 0.72)
        head.taper("#ebe1b3", [[side * 0.15, -0.07, 0.34, 0.039], [side * 0.144, -0.20, 0.34, 0.027], [side * 0.136, -0.254, 0.31, 0.005]], sides=6, style="horn")

    export_beast("python", body, overall_scale=0.80)


# ── 9. 织雾蛛 (spider) ──────────────────────────────────────────────────────
def build_spider():
    body = PartGroup("Body")
    ash, dusk, violet = "#b8b4bf", "#55465c", "#685077"
    body.mass(dusk, 0, 0.65, -0.47, 0.52, 0.43, 0.67, style="scale")
    body.armor(violet, 0, 0.82, -0.53, 0.48, 0.39, 0.61, style="scale")
    for i in range(7):
        z = 0.03 - i * 0.165
        body.armor("#897089" if i % 2 else "#a28ca2", 0, 1.08 - abs(i - 2) * 0.033, z, 0.13 + 0.026 * i, 0.055, 0.091, style="scale")
    body.mass(ash, 0, 0.53, 0.31, 0.37, 0.27, 0.36, style="scale")

    for side in (-1, 1):
        for i in range(4):
            hip = body.joint(f"Leg_{side}_{i}", side * 0.28, 0.57, 0.45 - i * 0.26)
            spread = 0.65 + 0.09 * math.sin(i)
            knee = (side * spread, 0.35 + 0.075 * (i % 2), 0.38 - i * 0.23)
            hip.spike(dusk, (0, -0.035, 0), knee, 0.103, 0.085, style="scale")
            hip.armor(ash, *knee, 0.117, 0.124, 0.13, style="scale")
            shin = hip.joint("Shin", *knee)
            shin.spike(ash, (0, 0.021, 0), (side * 0.35, -0.52, 0.21 - 0.12 * i), 0.075, 0.06, style="scale")
            shin.spike("#777285", (side * 0.35, -0.52, 0.21 - 0.12 * i), (side * 0.44, -0.87, 0.30 - 0.13 * i), 0.062, 0.013, style="horn")
        for i in range(3):
            body.mass("#3d2240", side * (0.084 + i * 0.069), 0.67 + i * 0.042, 0.60 - i * 0.072, 0.063 - i * 0.009, 0.052 - i * 0.006, 0.049, style="eye_dark", segs=10, rings=6)
            body.mass("#f0a8eb", side * (0.084 + i * 0.069), 0.683 + i * 0.042, 0.638 - i * 0.072, 0.039 - i * 0.005, 0.035 - i * 0.005, 0.022, style="glow", segs=10, rings=6)
        fang = body.joint("ActionR" if side == 1 else "ActionL", side * 0.14, 0.50, 0.59)
        fang.taper("#cbb9c0", [[0, 0, 0, 0.085], [side * 0.055, -0.14, 0.13, 0.068], [side * 0.02, -0.27, 0.22, 0.041], [-side * 0.09, -0.30, 0.16, 0.007]], sides=7, style="horn")

    tail = body.joint("Tail", 0, 0.54, -1.0)
    for i in (-1, 0, 1):
        tail.taper("#cfc3db", [[i * 0.125, 0, 0, 0.011], [i * 0.156 + 0.035, -0.23, -0.08, 0.012], [i * 0.181, -0.35, -0.22, 0.005]], sides=6, style="glow")

    export_beast("spider", body, overall_scale=0.80)


# ── 10. 赤耳洞蝠 (bat) ──────────────────────────────────────────────────────
def build_bat():
    body = PartGroup("Body")
    ash, leather, bone = "#635971", "#a45863", "#583b55"
    frame = body.joint("Frame", 0, 1.02, 0)
    frame.mass(ash, 0, 0, 0.02, 0.26, 0.44, 0.28, style="fur")
    frame.mass("#948685", 0, -0.03, 0.19, 0.194, 0.31, 0.14, style="fur")
    head = frame.joint("Head", 0, 0.29, 0.12)
    head.mass(ash, 0, 0.068, 0.104, 0.26, 0.25, 0.247, style="fur")
    head.mass("#b1807f", 0, -0.056, 0.285, 0.119, 0.098, 0.10, style="default")

    for side in (-1, 1):
        ear = head.joint(f"Ear_{side}", side * 0.15, 0.22, 0.02)
        for sc, col, z in [(1.0, "#884956", 0.0), (0.77, "#d27c75", 0.055)]:
            pts = [(-0.105 * sc, 0, z), (0, 0.15 * sc, z - 0.069), (side * 0.19 * sc, 0.47 * sc, z),
                   (side * 0.199 * sc, 0.192 * sc, z + 0.041), (side * 0.11 * sc, -0.058, z + 0.10)]
            ear.membrane(col, pts, [0, 1, 4, 1, 2, 3, 1, 3, 4], style="default")
            ear.taper(col, [[-side * 0.08 * sc, 0, z, 0.062 * sc], [side * 0.052 * sc, 0.22 * sc, z, 0.062 * sc], [side * 0.19 * sc, 0.47 * sc, z, 0.009]], sides=6, style="default")
        head.iris(side * 0.142, 0.10, 0.29, "#ff9d76", 0.65)
        head.spike("#e7ceb7", (side * 0.079, -0.10, 0.30), (side * 0.060, -0.207, 0.326), 0.035, style="horn")

        wing = frame.joint("ActionR" if side == 1 else "ActionL", side * 0.15, 0.13, -0.017)
        root_pts = [(0, 0, 0.023), (side * 0.33, 0.21, 0.055), (side * 0.70, 0.17, -0.115),
                    (side * 0.76, -0.21, -0.54), (side * 0.52, -0.20, -0.39), (side * 0.34, -0.36, -0.49), (side * 0.06, -0.38, -0.23)]
        wing.membrane("#884c62", root_pts, [0, 1, 2, 0, 2, 4, 0, 4, 5, 0, 5, 6, 2, 3, 4], style="default")
        wing.taper(bone, [[*root_pts[i], 0.09 - i * 0.021] for i in range(3)], sides=7, style="horn")
        wing.taper(bone, [[*root_pts[0], 0.057], [*root_pts[4], 0.036], [*root_pts[3], 0.015]], sides=6, style="horn")

        tip = wing.joint("WingTip", side * 0.70, 0.17, -0.115)
        wing_pts = [(0, 0, 0), (side * 0.47, 0.18, -0.01), (side * 1.01, 0.32, -0.24),
                    (side * 0.73, -0.044, -0.52), (side * 0.49, -0.09, -0.47), (side * 0.49, -0.29, -0.78),
                    (side * 0.31, -0.22, -0.62), (side * 0.06, -0.38, -0.43)]
        tip.membrane(leather, wing_pts, [0, 1, 2, 0, 2, 3, 0, 3, 4, 0, 4, 6, 4, 5, 6, 0, 6, 7], style="default")
        for end in (2, 5, 7):
            p = wing_pts[end]
            tip.taper(bone, [[0, 0, 0, 0.055], [p[0] * 0.56, p[1] * 0.56, p[2] * 0.56, 0.028], [p[0], p[1], p[2], 0.006]], sides=6, style="horn")

    export_beast("bat", body, overall_scale=0.80)


# ── 11. 玄岩黑熊 (bear) ─────────────────────────────────────────────────────
def build_bear():
    body = PartGroup("Body")
    coat, fur, rock, blaze = "#2e2729", "#473c3c", "#5d5753", "#e7dec6"
    for side in (-1, 1):
        hip = body.joint("LegBR" if side == 1 else "LegBL", side * 0.45, 0.86, -0.54)
        hip.mass(coat, 0, -0.21, 0, 0.27, 0.38, 0.31, style="fur")
        knee = hip.joint("Knee", 0, -0.43, -0.06)
        knee.spike(coat, (0, 0.08, 0), (0, -0.37, 0.07), 0.20, 0.18, style="fur")
        knee.mass("#221d20", 0, -0.39, 0.14, 0.22, 0.11, 0.28, style="fur")
        for i in (-1, 0, 1):
            knee.taper("#cbb999", [[i * 0.085, -0.42, 0.32, 0.035], [i * 0.09, -0.44, 0.45, 0.006]], sides=6, style="horn")

    torso = body.joint("Torso", 0, 0.92, -0.38)
    torso.mass(coat, 0, 0.06, 0.08, 0.66, 0.58, 0.72, style="fur")
    torso.mass(fur, 0, 0.25, 0.74, 0.74, 0.65, 0.70, style="fur")
    torso.mass(coat, 0, 0.04, 0.72, 0.67, 0.54, 0.66, style="fur")
    for i in range(-2, 3):
        torso.armor(rock if i % 2 else "#4d4644", i * 0.22, 0.81 - abs(i) * 0.06, 0.66 - abs(i) * 0.12, 0.22, 0.14, 0.29, rz=-i * 0.24, style="scale")
    for i in range(-2, 3):
        a = i * 0.36
        torso.armor(blaze, math.sin(a) * 0.39, -0.03 + abs(i) * 0.08, 1.24 - abs(i) * 0.09, 0.14, 0.11, 0.08, rz=-a * 0.5, style="fur")
    torso.mass(coat, 0, 0.12, -0.66, 0.16, 0.15, 0.17, style="fur")

    for side in (-1, 1):
        sh = torso.joint("ActionR" if side == 1 else "ActionL", side * 0.57, 0.16, 0.92)
        sh.mass(coat, side * 0.04, -0.24, 0, 0.28, 0.40, 0.29, style="fur")
        sh.armor(rock, side * 0.18, -0.03, -0.04, 0.19, 0.21, 0.23, rz=-side * 0.3, style="scale")
        el = sh.joint("Elbow", side * 0.06, -0.48, 0.05)
        el.spike(fur, (0, 0.09, 0), (0, -0.43, 0.08), 0.22, 0.19, style="fur")
        el.mass("#221d20", 0, -0.47, 0.16, 0.26, 0.12, 0.30, style="fur")
        for i in range(-1, 3):
            x = (i - 0.5) * 0.095
            el.taper("#d6c4a2", [[x, -0.49, 0.33, 0.038], [x, -0.52, 0.49, 0.022], [x, -0.56, 0.57, 0.005]], sides=6, style="horn")

    head = torso.joint("Head", 0, 0.42, 1.26)
    head.mass(coat, 0, 0.04, 0.24, 0.44, 0.41, 0.45, style="fur")
    head.mass(fur, 0, 0.14, 0.16, 0.40, 0.33, 0.38, style="fur")
    head.mass("#7f6b5d", 0, -0.09, 0.59, 0.25, 0.18, 0.31, style="fur")
    head.mass("#1d181b", 0, -0.03, 0.85, 0.12, 0.085, 0.07, style="eye_dark")
    jaw = head.joint("Jaw", 0, -0.16, 0.27)
    jaw.mass("#645247", 0, -0.05, 0.28, 0.21, 0.10, 0.29, style="fur")
    for side in (-1, 1):
        head.mass(coat, side * 0.33, 0.37, 0.12, 0.14, 0.15, 0.09, style="fur")
        head.mass("#6f5551", side * 0.33, 0.36, 0.18, 0.08, 0.09, 0.04, style="default")
        head.iris(side * 0.25, 0.11, 0.47, "#f0b65c", 0.76)
        head.spike("#ebe0c0", (side * 0.13, -0.14, 0.65), (side * 0.13, -0.25, 0.67), 0.038, style="horn")
        jaw.spike("#ebe0c0", (side * 0.11, 0.01, 0.45), (side * 0.11, 0.11, 0.47), 0.032, style="horn")

    export_beast("bear", body, overall_scale=0.80)


# ── 12. 苍雷灵龙 (dragon) ───────────────────────────────────────────────────
def build_dragon():
    body = PartGroup("Body")
    jade, scale, belly, gold, fin = "#2e5d7a", "#4b86ab", "#e2d7a4", "#e5c66e", "#9ec6ff"
    spine = body.joint("Spine", 0, 1.05, 0)
    torso_rows = [[0, -0.24, -1.05, 0.17], [0, -0.05, -0.62, 0.25], [0, 0.15, -0.14, 0.30], [0, 0.07, 0.34, 0.28], [0, 0.28, 0.72, 0.24]]
    spine.taper(jade, torso_rows, sides=12, style="scale")
    spine.taper(belly, [[x, y - r * 0.58, z, r * 0.68] for x, y, z, r in torso_rows], sides=10, style="scale")
    for i in range(8):
        t = i / 7.0
        z = 0.64 + (-0.94 - 0.64) * t
        y = 0.48 + (-0.06 - 0.48) * t + math.sin(t * math.pi * 1.8) * 0.12
        spine.spike(fin if i % 2 else gold, (0, y, z), (0, y + 0.28 - t * 0.08, z - 0.16), 0.065 - t * 0.018, 0.006, sides=5, style="glow" if i % 2 else "metal")
        for side in (-1, 1):
            spine.armor(scale, side * (0.22 - t * 0.07), y - 0.14, z, 0.09, 0.08, 0.16, rz=-side * 0.35, style="scale")

    neck = spine.joint("Neck", 0, 0.26, 0.68)
    neck.taper(jade, [[0, -0.06, -0.05, 0.24], [0, 0.22, 0.14, 0.21], [0, 0.52, 0.29, 0.18], [0, 0.68, 0.42, 0.17]], sides=10, style="scale")
    neck.taper(belly, [[0, -0.12, 0.10, 0.15], [0, 0.15, 0.27, 0.13], [0, 0.46, 0.41, 0.11], [0, 0.61, 0.50, 0.10]], sides=8, style="scale")
    for i in range(5):
        y = 0.04 + i * 0.15
        z = -0.12 + i * 0.09
        neck.spike(fin if i % 2 else gold, (0, y, z), (0, y + 0.24, z - 0.21), 0.068, 0.007, sides=5, style="glow" if i % 2 else "metal")

    head = neck.joint("Head", 0, 0.67, 0.42)
    head.armor(jade, 0, 0.06, 0.16, 0.24, 0.19, 0.33, style="scale")
    head.armor(scale, 0, -0.01, 0.45, 0.17, 0.13, 0.29, style="scale")
    head.armor(fin, 0, 0.19, 0.13, 0.17, 0.07, 0.24, style="glow")
    jaw = head.joint("Jaw", 0, -0.08, 0.08)
    jaw.mass(belly, 0, -0.05, 0.28, 0.15, 0.07, 0.31, style="scale")
    for side in (-1, 1):
        head.iris(side * 0.185, 0.10, 0.27, "#ffd76a", 0.78)
        head.mass("#1d3b38", side * 0.09, 0.04, 0.68, 0.042, 0.032, 0.038, style="eye_dark")
        head.spike("#f5ecd2", (side * 0.12, -0.08, 0.48), (side * 0.12, -0.19, 0.50), 0.028, style="horn")
        head.spike("#f5ecd2", (side * 0.11, -0.08, 0.35), (side * 0.11, -0.16, 0.37), 0.024, style="horn")
        horn = head.joint(f"Horn_{side}", side * 0.12, 0.20, 0.02)
        horn.taper(gold, [[0, 0, 0, 0.062], [side * 0.12, 0.22, -0.22, 0.048], [side * 0.21, 0.42, -0.46, 0.028], [side * 0.25, 0.56, -0.62, 0.007]], sides=7, style="metal")
        horn.taper("#f3d98b", [[side * 0.12, 0.22, -0.22, 0.036], [side * 0.23, 0.38, -0.18, 0.022], [side * 0.28, 0.49, -0.15, 0.006]], sides=6, style="metal")
        head.spike(fin, (side * 0.21, 0.06, -0.02), (side * 0.42, 0.12, -0.28), 0.075, 0.008, sides=5, style="glow")
        head.spike(scale, (side * 0.18, -0.03, 0.02), (side * 0.36, -0.08, -0.22), 0.062, 0.007, sides=5, style="scale")
        wh = head.joint(f"Whisker_{side}", side * 0.14, -0.04, 0.61)
        wh.taper(gold, [[0, 0, 0, 0.024], [side * 0.24, -0.07, 0.14, 0.018], [side * 0.49, 0.02, -0.05, 0.013], [side * 0.64, -0.10, -0.26, 0.005]], sides=6, style="metal")

    tail = spine.joint("Tail", 0, -0.22, -1.02)
    tail.taper(jade, [[0, 0, 0, 0.17], [0.08, -0.04, -0.42, 0.13], [-0.06, 0.06, -0.82, 0.09], [0.05, 0.20, -1.16, 0.048], [0.08, 0.31, -1.36, 0.012]], sides=9, style="scale")
    for i in range(4):
        tail.spike(fin if i % 2 else gold, (0, 0.07 + i * 0.06, -0.20 - i * 0.26), (0, 0.24 + i * 0.07, -0.34 - i * 0.26), 0.048 - i * 0.007, 0.006, sides=5, style="glow" if i % 2 else "metal")
    for i in range(-2, 3):
        tail.armor(gold if i % 2 else fin, 0.08 + i * 0.075, 0.31 + abs(i) * 0.03, -1.42 - abs(i) * 0.04, 0.065, 0.055, 0.24, ry=i * 0.28, rz=i * 0.22, style="glow" if i % 2 == 0 else "metal")

    for side in (-1, 1):
        for z, y, nm in [(0.44, 0.02, "F"), (-0.54, -0.12, "B")]:
            leg = spine.joint(f"Leg{nm}{'R' if side == 1 else 'L'}", side * 0.23, y, z)
            knee = (side * 0.19, -0.24, 0.06)
            leg.spike(jade, (0, 0, 0), knee, 0.085, 0.062, style="scale")
            leg.spike(scale, knee, (side * 0.13, -0.44, 0.21), 0.062, 0.048, style="scale")
            for i in (-1, 0, 1):
                leg.spike(gold, (side * 0.13 + i * 0.045, -0.44, 0.21), (side * 0.14 + i * 0.07, -0.49, 0.34), 0.024, 0.004, sides=5, style="metal")

    export_beast("dragon", body, overall_scale=0.86)


# ── 13. 炎棘巨蜥 (lizard) ───────────────────────────────────────────────────
def build_lizard():
    body = PartGroup("Body")
    hide, warm, dark, crest = "#a45638", "#cf7a49", "#4b3730", "#eb6e48"
    body.mass(dark, 0, 0.48, -0.06, 0.43, 0.29, 0.86, style="scale")
    body.mass(hide, 0, 0.57, 0.02, 0.41, 0.26, 0.79, style="scale")
    for i in range(8):
        z = 0.52 - i * 0.17
        h = 0.19 + math.sin(i / 7.0 * math.pi) * 0.11
        body.spike(crest if i % 2 else "#f0b163", (0, 0.77 - abs(i - 3) * 0.02, z), (0, 0.77 + h, z - 0.11), 0.055, 0.005, sides=5, style="glow" if i % 2 else "horn")

    for side in (-1, 1):
        for z, front, nm in [(0.48, 1, "F"), (-0.52, -1, "B")]:
            leg = body.joint(f"Leg{nm}{'R' if side == 1 else 'L'}", side * 0.33, 0.44, z)
            knee = (side * 0.34, -0.04, front * 0.08)
            leg.spike(hide, (0, 0, 0), knee, 0.11, 0.085, style="scale")
            leg.spike(dark, knee, (side * 0.43, -0.39, front * 0.16), 0.085, 0.062, style="scale")
            for i in (-1, 0, 1):
                leg.spike(warm, (side * 0.43, -0.39, front * 0.16), (side * (0.48 + i * 0.06), -0.42, front * 0.16 + 0.16 - abs(i) * 0.03), 0.028, 0.006, sides=5, style="horn")

    tail = body.joint("Tail", 0, 0.48, -0.78)
    tail.taper(hide, [[0, 0, 0, 0.24], [0.06, -0.06, -0.44, 0.17], [-0.04, -0.03, -0.92, 0.11], [0.08, 0.09, -1.36, 0.055], [0.16, 0.21, -1.66, 0.012]], sides=9, style="scale")
    for i in range(5):
        tail.spike(crest if i % 2 else warm, (0, 0.14 - i * 0.01, -0.18 - i * 0.26), (0, 0.29 - i * 0.01, -0.28 - i * 0.26), 0.042 - i * 0.005, 0.005, sides=5, style="glow" if i % 2 else "horn")

    neck = body.joint("Neck", 0, 0.59, 0.62)
    neck.mass(hide, 0, 0.06, 0.16, 0.24, 0.21, 0.27, style="scale")
    for side in (-1, 1):
        flap = neck.joint("ActionR" if side == 1 else "ActionL", side * 0.18, 0.10, 0.24, rot=(0, side * 0.25, 0))
        for i in range(5):
            a = -0.65 + i * 0.36
            flap.armor(crest if i % 2 else "#f2b866", side * (0.24 + math.cos(a) * 0.12), math.sin(a) * 0.28, -0.03, 0.24, 0.11, 0.035, ry=-side * 0.22, rz=side * a * 0.85, style="glow" if i % 2 else "scale")

    head = neck.joint("Head", 0, 0.13, 0.31)
    head.armor(hide, 0, 0.03, 0.17, 0.24, 0.16, 0.34, style="scale")
    head.armor(warm, 0, 0.12, 0.12, 0.18, 0.07, 0.23, style="scale")
    jaw = head.joint("Jaw", 0, -0.06, 0.08)
    jaw.mass("#d4b28a", 0, -0.04, 0.22, 0.17, 0.07, 0.28, style="scale")
    for side in (-1, 1):
        head.iris(side * 0.19, 0.09, 0.22, "#96f274", 0.72)
        head.spike(crest, (side * 0.15, 0.14, 0.03), (side * 0.24, 0.24, -0.10), 0.042, 0.006, sides=5, style="glow")

    export_beast("lizard", body, overall_scale=0.80)


# ── 14. 金纹猛虎 (tiger) ────────────────────────────────────────────────────
def build_tiger():
    body = PartGroup("Body")
    coat, warm, cream, stripe = "#d98a3c", "#e8a653", "#f2e8d2", "#262124"
    body.mass(coat, 0, 1.04, -0.14, 0.47, 0.46, 0.95, style="fur")
    body.mass(warm, 0, 1.12, 0.42, 0.52, 0.49, 0.58, style="fur")
    body.mass(cream, 0, 0.86, 0.08, 0.38, 0.28, 0.86, style="fur")
    for i in range(6):
        z = 0.64 - i * 0.27
        for side in (-1, 1):
            body.armor(stripe, side * (0.44 - abs(i - 2) * 0.018), 1.16, z, 0.07, 0.34, 0.08, rz=side * 0.22, style="fur")

    for side in (-1, 1):
        for z, front, nm in [(0.56, 1, "F"), (-0.74, -1, "B")]:
            hip = body.joint(f"Leg{nm}{'R' if side == 1 else 'L'}", side * 0.36, 0.94, z)
            hip.mass(coat, 0, -0.23, 0, 0.20, 0.38, 0.23, style="fur")
            hip.armor(stripe, side * 0.17, -0.19, 0, 0.045, 0.14, 0.18, style="fur")
            knee = hip.joint("Knee", 0, -0.46, -0.04 if front > 0 else -0.08)
            knee.spike(warm, (0, 0.09, 0), (0, -0.42, 0.07), 0.145, 0.125, style="fur")
            knee.mass(cream, 0, -0.43, 0.14, 0.165, 0.095, 0.21, style="fur")
            for i in (-1, 0, 1):
                knee.taper("#efe4c8", [[i * 0.062, -0.45, 0.28, 0.026], [i * 0.065, -0.47, 0.39, 0.005]], sides=6, style="horn")

    tail = body.joint("Tail", 0, 1.14, -0.98)
    tail.taper(coat, [[0, 0, 0, 0.105], [0, -0.18, -0.42, 0.085], [0.08, -0.32, -0.84, 0.072], [0.16, -0.12, -1.20, 0.062], [0.14, 0.10, -1.36, 0.045]], sides=8, style="fur")
    for i in range(5):
        z = -0.24 - i * 0.24
        y = (-0.08 - i * 0.10) if i < 3 else (-0.16 + (i - 2) * 0.10)
        tail.armor(stripe, i * 0.03, y, z, 0.085, 0.075, 0.065, style="fur")

    head = body.joint("Head", 0, 1.18, 0.78)
    head.mass(coat, 0, 0.04, 0.22, 0.39, 0.36, 0.41, style="fur")
    head.mass(cream, 0, -0.09, 0.51, 0.23, 0.15, 0.22, style="fur")
    head.mass("#b86c67", 0, -0.03, 0.69, 0.095, 0.068, 0.055, style="default")
    head.armor(stripe, 0, 0.26, 0.40, 0.15, 0.055, 0.14, style="fur")
    jaw = head.joint("Jaw", 0, -0.14, 0.22)
    jaw.mass(cream, 0, -0.04, 0.24, 0.19, 0.085, 0.24, style="fur")
    for side in (-1, 1):
        head.armor(cream, side * 0.33, -0.06, 0.20, 0.16, 0.18, 0.20, rz=-side * 0.25, style="fur")
        head.armor(stripe, side * 0.36, 0.05, 0.26, 0.06, 0.16, 0.08, rz=-side * 0.20, style="fur")
        head.mass(stripe, side * 0.28, 0.33, 0.10, 0.11, 0.12, 0.08, style="fur")
        head.mass(cream, side * 0.28, 0.34, 0.05, 0.065, 0.065, 0.035, style="fur")
        head.iris(side * 0.23, 0.10, 0.43, "#ffd25a", 0.82)
        head.spike("#f5ecd4", (side * 0.11, -0.13, 0.55), (side * 0.11, -0.25, 0.57), 0.034, style="horn")
        jaw.spike("#f5ecd4", (side * 0.09, 0.01, 0.39), (side * 0.09, 0.10, 0.41), 0.028, style="horn")

    export_beast("tiger", body, overall_scale=0.80)


# ── 15. 银霜孤狼 (wolf) ─────────────────────────────────────────────────────
def build_wolf():
    body = PartGroup("Body")
    slate, mantle, frost = "#697585", "#3c4554", "#cfd9e0"
    body.mass(slate, 0, 1.05, -0.14, 0.37, 0.39, 0.86, style="fur")
    body.mass(mantle, 0, 1.18, -0.08, 0.35, 0.31, 0.76, style="fur")
    body.mass(frost, 0, 0.91, 0.16, 0.34, 0.30, 0.62, style="fur")
    for i in range(-2, 3):
        a = i * 0.45
        body.armor(frost if i % 2 else "#98a6b5", math.sin(a) * 0.35, 1.09 + math.cos(a) * 0.16, 0.52 - abs(i) * 0.05, 0.16, 0.20, 0.24, rz=-a * 0.45, style="fur")

    for side in (-1, 1):
        for z, front, nm in [(0.49, 1, "F"), (-0.71, -1, "B")]:
            hip = body.joint(f"Leg{nm}{'R' if side == 1 else 'L'}", side * 0.28, 0.96, z)
            hip.mass(slate, 0, -0.24, 0, 0.145, 0.36, 0.18, style="fur")
            knee = hip.joint("Knee", 0, -0.49, -0.03 if front > 0 else -0.08)
            knee.spike(mantle, (0, 0.09, 0), (0, -0.43, 0.06), 0.105, 0.088, style="fur")
            knee.mass(frost, 0, -0.44, 0.11, 0.115, 0.08, 0.17, style="fur")

    tail = body.joint("Tail", 0, 1.10, -0.88)
    tail.taper(mantle, [[0, 0, 0, 0.11], [0, -0.12, -0.34, 0.18], [0, -0.24, -0.72, 0.16], [0, -0.18, -1.04, 0.05]], sides=9, style="fur")
    tail.mass(frost, 0, -0.19, -0.94, 0.12, 0.12, 0.22, style="fur")

    head = body.joint("Head", 0, 1.24, 0.64)
    head.mass(slate, 0, 0.04, 0.17, 0.28, 0.27, 0.33, style="fur")
    head.mass(frost, 0, -0.06, 0.47, 0.15, 0.13, 0.29, style="fur")
    head.mass("#242933", 0, -0.01, 0.72, 0.072, 0.055, 0.052, style="eye_dark")
    jaw = head.joint("Jaw", 0, -0.11, 0.19)
    jaw.mass(frost, 0, -0.03, 0.25, 0.12, 0.065, 0.27, style="fur")
    for side in (-1, 1):
        head.spike(mantle, (side * 0.18, 0.22, 0.05), (side * 0.23, 0.53, 0.09), 0.10, 0.016, sides=6, style="fur")
        head.spike(frost, (side * 0.18, 0.23, 0.09), (side * 0.22, 0.46, 0.12), 0.058, 0.010, sides=5, style="fur")
        head.iris(side * 0.18, 0.09, 0.34, "#8de4ff", 0.76)
        head.spike("#f2f7fa", (side * 0.085, -0.10, 0.54), (side * 0.085, -0.20, 0.56), 0.026, style="horn")
        jaw.spike("#f2f7fa", (side * 0.072, 0.01, 0.41), (side * 0.072, 0.09, 0.43), 0.022, style="horn")

    export_beast("wolf", body, overall_scale=0.80)


# ── 16. 玄铁蛮牛 (ox) ───────────────────────────────────────────────────────
def build_ox():
    body = PartGroup("Body")
    hide, shoulder, dark, horn_col = "#3c3230", "#54453f", "#241f22", "#d5c199"
    body.mass(hide, 0, 1.24, -0.26, 0.62, 0.57, 0.96, style="fur")
    body.mass(shoulder, 0, 1.44, 0.38, 0.69, 0.68, 0.72, style="fur")
    body.mass(hide, 0, 1.02, 0.52, 0.38, 0.36, 0.48, style="fur")
    for i in range(6):
        body.armor("#61534a" if i % 2 else dark, 0, 2.02 - i * 0.07, 0.64 - i * 0.22, 0.28 - i * 0.02, 0.12, 0.22, style="scale")
    add_hooved_leg(body, "LegFL", (-0.44, 1.02, 0.58), 0.98, 0.21, hide, dark)
    add_hooved_leg(body, "LegFR", (0.44, 1.02, 0.58), 0.98, 0.21, hide, dark)
    add_hooved_leg(body, "LegBL", (-0.44, 1.02, -0.82), 0.98, 0.21, hide, dark)
    add_hooved_leg(body, "LegBR", (0.44, 1.02, -0.82), 0.98, 0.21, hide, dark)

    tail = body.joint("Tail", 0, 1.32, -1.14)
    tail.taper(hide, [[0, 0, 0, 0.085], [0, -0.36, -0.19, 0.055], [0.03, -0.78, -0.16, 0.03]], sides=7, style="fur")
    tail.mass(dark, 0.03, -0.84, -0.16, 0.09, 0.18, 0.085, style="fur")

    head = body.joint("Head", 0, 1.36, 0.84)
    head.mass(hide, 0, 0.02, 0.24, 0.42, 0.42, 0.48, style="fur")
    head.armor(shoulder, 0, 0.33, 0.16, 0.44, 0.18, 0.34, style="scale")
    head.mass("#6a5850", 0, -0.16, 0.58, 0.30, 0.24, 0.32, style="fur")
    head.mass(dark, 0, -0.18, 0.85, 0.24, 0.14, 0.10, style="eye_dark")
    head.armor("#d8b05c", 0, -0.32, 0.88, 0.12, 0.11, 0.045, style="metal")
    for side in (-1, 1):
        head.mass(dark, side * 0.09, -0.15, 0.93, 0.036, 0.028, 0.02, style="eye_dark")
        head.armor(hide, side * 0.41, 0.16, 0.06, 0.19, 0.10, 0.12, rz=-side * 0.18, style="fur")
        head.iris(side * 0.33, 0.10, 0.42, "#f4b358", 0.78)
        head.taper("#473c38", [[side * 0.30, 0.32, 0.16, 0.13], [side * 0.64, 0.34, 0.24, 0.105], [side * 0.88, 0.50, 0.44, 0.072]], sides=8, style="horn")
        head.taper(horn_col, [[side * 0.84, 0.48, 0.41, 0.076], [side * 0.92, 0.72, 0.62, 0.046], [side * 0.78, 0.94, 0.74, 0.010]], sides=8, style="horn")

    export_beast("ox", body, overall_scale=0.80)


# ── 17. 赤焰雄狮 (lion) ─────────────────────────────────────────────────────
def build_lion():
    body = PartGroup("Body")
    coat, pale, mane_dark, mane_mid, mane_gold = "#d89a4a", "#f1dfb4", "#a63922", "#df682d", "#f7ae48"
    body.mass(coat, 0, 1.08, -0.20, 0.46, 0.45, 0.92, style="fur")
    body.mass("#e3aa56", 0, 1.18, 0.38, 0.52, 0.50, 0.60, style="fur")
    body.mass(pale, 0, 0.89, 0.06, 0.37, 0.27, 0.82, style="fur")

    for side in (-1, 1):
        for z, front, nm in [(0.56, 1, "F"), (-0.76, -1, "B")]:
            hip = body.joint(f"Leg{nm}{'R' if side == 1 else 'L'}", side * 0.36, 0.98, z)
            hip.mass(coat, 0, -0.24, 0, 0.20, 0.38, 0.22, style="fur")
            knee = hip.joint("Knee", 0, -0.48, -0.04 if front > 0 else -0.08)
            knee.spike("#e2ab5c", (0, 0.09, 0), (0, -0.44, 0.07), 0.145, 0.125, style="fur")
            knee.mass(pale, 0, -0.45, 0.14, 0.165, 0.095, 0.21, style="fur")
            for i in (-1, 0, 1):
                knee.taper("#efe2c0", [[i * 0.062, -0.47, 0.28, 0.025], [i * 0.065, -0.49, 0.38, 0.005]], sides=6, style="horn")

    tail = body.joint("Tail", 0, 1.18, -0.98)
    tail.taper(coat, [[0, 0, 0, 0.095], [0, -0.16, -0.44, 0.072], [0.08, -0.28, -0.88, 0.058], [0.14, -0.08, -1.24, 0.048]], sides=8, style="fur")
    tail.mass(mane_dark, 0.15, -0.03, -1.32, 0.12, 0.13, 0.19, style="fur")
    tail.armor(mane_gold, 0.15, 0.04, -1.42, 0.08, 0.09, 0.14, style="glow")

    head = body.joint("Head", 0, 1.28, 0.72)
    mane = head.joint("Mane", 0, 0.04, 0.08)
    for i in range(16):
        a = (i / 16.0) * math.tau
        col = mane_gold if i % 3 == 0 else (mane_mid if i % 2 else mane_dark)
        mane.armor(col, math.sin(a) * 0.48, math.cos(a) * 0.48 + 0.02, -0.02 + math.cos(a) * 0.04,
                   0.22, 0.34, 0.26, rx=-0.28, rz=-a, style="glow" if i % 3 == 0 else "fur")
        mane.spike(mane_gold if i % 2 else mane_mid,
                   (math.sin(a) * 0.46, math.cos(a) * 0.46, -0.02),
                   (math.sin(a) * 0.76, math.cos(a) * 0.76, -0.22), 0.11, 0.012, sides=5, style="glow" if i % 2 else "fur")
    mane.mass(mane_dark, 0, -0.10, -0.14, 0.54, 0.52, 0.42, style="fur")
    head.mass(coat, 0, 0.03, 0.28, 0.36, 0.35, 0.39, style="fur")
    head.mass(pale, 0, -0.09, 0.57, 0.22, 0.15, 0.23, style="fur")
    head.mass("#4d2b25", 0, -0.03, 0.75, 0.10, 0.072, 0.058, style="eye_dark")
    jaw = head.joint("Jaw", 0, -0.14, 0.26)
    jaw.mass(pale, 0, -0.04, 0.26, 0.18, 0.085, 0.25, style="fur")
    jaw.mass("#ff6d3a", 0, 0.01, 0.28, 0.12, 0.045, 0.18, style="glow")
    for side in (-1, 1):
        head.mass(coat, side * 0.29, 0.32, 0.16, 0.11, 0.11, 0.075, style="fur")
        head.mass(mane_dark, side * 0.29, 0.32, 0.11, 0.07, 0.07, 0.04, style="fur")
        head.iris(side * 0.22, 0.10, 0.48, "#ff9c38", 0.84)
        head.spike("#f7eed2", (side * 0.11, -0.13, 0.60), (side * 0.11, -0.25, 0.62), 0.034, style="horn")
        jaw.spike("#f7eed2", (side * 0.09, 0.01, 0.43), (side * 0.09, 0.10, 0.45), 0.028, style="horn")

    export_beast("lion", body, overall_scale=0.80)


def main():
    builders = [
        build_crab, build_boar, build_elephant, build_crocodile, build_pangolin,
        build_deer, build_crane, build_python, build_spider, build_bat,
        build_bear, build_dragon, build_lizard, build_tiger, build_wolf,
        build_ox, build_lion,
    ]
    print(f"Building all {len(builders)} high-craft sculpted spirit beast .glb models...")
    for fn in builders:
        fn()
    print("All 17 high-craft spirit beast models exported!")


if __name__ == "__main__":
    main()
