"""Shared organic sculpting, anatomical lofting, and PBR baking toolkit for Blender 4.5.

Workflow for realistic, non-sphere-glued game animals:
  1. SculptVolume builds continuous organic regions by joining overlapping anatomical
     masses and running Voxel Remesh -> Smooth -> Collapse Decimate, eliminating all
     harsh sphere-intersection creases while keeping low game-ready triangle counts.
  2. Anatomical lofting helpers create crisp layered forms (curved horns, cupped ears,
     layered feathers, two-part beaks, cloven hooves, multi-layer eyes).
  3. Procedural 3D world-space materials (directional fur/feather/skin grain, anatomical
     color gradients, raytraced AO crevice darkening) are baked via Cycles into compact
     embedded PBR Albedo + Roughness + Tangent-Space Normal maps for glTF / Godot 4.6.
"""

from contextlib import contextmanager
import math
from pathlib import Path

import bmesh
import bpy
from mathutils import Euler, Matrix, Vector


OUTPUT_DIR = Path(__file__).resolve().parents[3] / "src/ChenxianJi.Client/assets/models/animals"


def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 4
    scene.cycles.use_denoising = False


def srgb_to_linear(rgb):
    return tuple(((c + 0.055) / 1.055) ** 2.4 if c > 0.04045 else c / 12.92 for c in rgb)


def link_mesh_object(name, bm, material=None, smooth=True):
    mesh = bpy.data.meshes.new(name)
    bm.normal_update()
    bm.to_mesh(mesh)
    bm.free()
    if smooth and len(mesh.polygons):
        mesh.polygons.foreach_set("use_smooth", [True] * len(mesh.polygons))
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    if material is not None:
        obj.data.materials.append(material)
    return obj


def _make_ellipsoid_bm(center, radii, rot_deg=(0.0, 0.0, 0.0), segs=18, rings=12):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=segs, v_segments=rings, radius=1.0)
    rot = Euler(tuple(math.radians(a) for a in rot_deg), "XYZ").to_matrix().to_4x4()
    scl = Matrix.Diagonal((*radii, 1.0))
    xf = Matrix.Translation(center) @ rot @ scl
    bmesh.ops.transform(bm, matrix=xf, verts=bm.verts)
    return bm


def _make_capsule_bm(start, end, r_start, r_end, segs=14, rings=6):
    """Smooth rounded capsule between two 3D points with independent end radii."""
    p0, p1 = Vector(start), Vector(end)
    delta = p1 - p0
    length = delta.length
    if length < 1e-5:
        return _make_ellipsoid_bm(p0, (r_start, r_start, r_start))
    tangent = delta / length
    ref = Vector((0, 0, 1)) if abs(tangent.z) < 0.92 else Vector((1, 0, 0))
    u = tangent.cross(ref).normalized()
    v = tangent.cross(u).normalized()

    # Profile along axis: hemispherical start cap + body + hemispherical end cap
    profile = []
    cap_steps = max(3, rings // 2)
    for i in range(cap_steps):
        ang = -math.pi * 0.5 + (math.pi * 0.5) * (i / cap_steps)
        profile.append((p0 + tangent * (math.sin(ang) * r_start), max(0.001, math.cos(ang) * r_start)))
    mid_steps = max(2, rings)
    for i in range(mid_steps + 1):
        t = i / mid_steps
        profile.append((p0.lerp(p1, t), r_start + (r_end - r_start) * t))
    for i in range(1, cap_steps + 1):
        ang = (math.pi * 0.5) * (i / cap_steps)
        profile.append((p1 + tangent * (math.sin(ang) * r_end), max(0.001, math.cos(ang) * r_end)))

    return _loft_rings_bm(profile, u, v, segs=segs, cap_ends=True)


def _loft_rings_bm(profile, u_vec, v_vec, segs=14, cap_ends=True):
    """Build closed mesh from list of (center_vec, rx_or_r) or (center_vec, rx, ry)."""
    bm = bmesh.new()
    rings = []
    for item in profile:
        if len(item) == 2:
            c, rx = item
            ry = rx
        else:
            c, rx, ry = item
        ring = []
        for s in range(segs):
            ang = s * math.tau / segs
            pt = c + u_vec * (math.cos(ang) * rx) + v_vec * (math.sin(ang) * ry)
            ring.append(bm.verts.new(pt))
        rings.append(ring)

    for i in range(len(rings) - 1):
        r0, r1 = rings[i], rings[i + 1]
        for s in range(segs):
            ns = (s + 1) % segs
            bm.faces.new((r0[s], r0[ns], r1[ns], r1[s]))

    if cap_ends and len(rings) >= 2:
        c0 = sum((v.co for v in rings[0]), Vector()) / segs
        v0 = bm.verts.new(c0)
        for s in range(segs):
            ns = (s + 1) % segs
            bm.faces.new((v0, rings[0][ns], rings[0][s]))
        c1 = sum((v.co for v in rings[-1]), Vector()) / segs
        v1 = bm.verts.new(c1)
        for s in range(segs):
            ns = (s + 1) % segs
            bm.faces.new((v1, rings[-1][s], rings[-1][ns]))

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def catmull_rom(p0, p1, p2, p3, t):
    t2 = t * t
    t3 = t2 * t
    return 0.5 * (
        (2.0 * p1)
        + (-p0 + p2) * t
        + (2.0 * p0 - 5.0 * p1 + 4.0 * p2 - p3) * t2
        + (-p0 + 3.0 * p1 - 3.0 * p2 + p3) * t3
    )


def make_spline_tube_bm(
    points_and_radii,
    sides=14,
    subdiv=4,
    cap_start=True,
    cap_end=True,
    ring_waves=0.0,
    ring_freq=0.0,
    aspect=(1.0, 1.0),
    round_caps=False,
):
    """Smooth parallel-transport Catmull-Rom lofted tube.

    Each row is (x, y, z, rx) or (x, y, z, rx, ry) where rx is along world-X-like normal
    and ry is along world-Z-like binormal (computed via parallel transport).
    """
    pts = [Vector(r[:3]) for r in points_and_radii]
    rxs = [float(r[3]) for r in points_and_radii]
    rys = [float(r[4]) if len(r) >= 5 else float(r[3]) for r in points_and_radii]

    samples = []
    s_rx = []
    s_ry = []
    n = len(pts)
    for i in range(n - 1):
        p0 = pts[max(0, i - 1)]
        p1 = pts[i]
        p2 = pts[i + 1]
        p3 = pts[min(n - 1, i + 2)]
        for s in range(subdiv):
            t = s / subdiv
            samples.append(catmull_rom(p0, p1, p2, p3, t))
            s_rx.append(rxs[i] + (rxs[i + 1] - rxs[i]) * t)
            s_ry.append(rys[i] + (rys[i + 1] - rys[i]) * t)
    samples.append(pts[-1])
    s_rx.append(rxs[-1])
    s_ry.append(rys[-1])

    # Optionally append hemispherical caps at both ends for watertight sculpting volumes
    if round_caps and len(samples) >= 2:
        t0 = (samples[1] - samples[0]).normalized()
        t1 = (samples[-1] - samples[-2]).normalized()
        r0 = (s_rx[0] + s_ry[0]) * 0.5
        r1 = (s_rx[-1] + s_ry[-1]) * 0.5
        pre_p = [samples[0] - t0 * (r0 * 0.92), samples[0] - t0 * (r0 * 0.55)]
        pre_rx = [s_rx[0] * 0.28, s_rx[0] * 0.78]
        pre_ry = [s_ry[0] * 0.28, s_ry[0] * 0.78]
        post_p = [samples[-1] + t1 * (r1 * 0.55), samples[-1] + t1 * (r1 * 0.92)]
        post_rx = [s_rx[-1] * 0.78, s_rx[-1] * 0.28]
        post_ry = [s_ry[-1] * 0.78, s_ry[-1] * 0.28]
        samples = pre_p + samples + post_p
        s_rx = pre_rx + s_rx + post_rx
        s_ry = pre_ry + s_ry + post_ry

    bm = bmesh.new()
    rings = []
    prev_n = None
    total = max(1, len(samples) - 1)
    for i, p in enumerate(samples):
        if i == 0:
            tang = samples[1] - p
        elif i == len(samples) - 1:
            tang = p - samples[i - 1]
        else:
            tang = samples[i + 1] - samples[i - 1]
        if tang.length < 1e-6:
            tang = Vector((0, 1, 0))
        else:
            tang.normalize()

        if prev_n is None:
            ref = Vector((0, 0, 1)) if abs(tang.z) < 0.92 else Vector((0, 1, 0))
            nrm = ref.cross(tang).normalized()
        else:
            nrm = prev_n - tang * prev_n.dot(tang)
            if nrm.length < 1e-5:
                ref = Vector((0, 0, 1)) if abs(tang.z) < 0.92 else Vector((0, 1, 0))
                nrm = ref.cross(tang).normalized()
            else:
                nrm.normalize()
        prev_n = nrm
        binrm = tang.cross(nrm).normalized()

        wave = 1.0
        if ring_waves > 0.0 and ring_freq > 0.0:
            u_param = i / total
            wave = 1.0 + ring_waves * math.sin(u_param * math.tau * ring_freq) * (1.0 - 0.65 * u_param)

        rx = max(0.0015, s_rx[i] * aspect[0] * wave)
        ry = max(0.0015, s_ry[i] * aspect[1] * wave)
        ring = []
        for j in range(sides):
            ang = j * math.tau / sides
            pt = p + nrm * (math.cos(ang) * rx) + binrm * (math.sin(ang) * ry)
            ring.append(bm.verts.new(pt))
        rings.append(ring)

    for i in range(len(rings) - 1):
        r0, r1 = rings[i], rings[i + 1]
        for j in range(sides):
            nj = (j + 1) % sides
            bm.faces.new((r0[j], r0[nj], r1[nj], r1[j]))

    if cap_start:
        c0 = sum((v.co for v in rings[0]), Vector()) / sides
        v0 = bm.verts.new(c0)
        for j in range(sides):
            nj = (j + 1) % sides
            bm.faces.new((v0, rings[0][nj], rings[0][j]))
    if cap_end:
        c1 = sum((v.co for v in rings[-1]), Vector()) / sides
        v1 = bm.verts.new(c1)
        for j in range(sides):
            nj = (j + 1) % sides
            bm.faces.new((v1, rings[-1][j], rings[-1][nj]))

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


class SculptVolume:
    """Collects overlapping organic volumes and merges them into one seamless sculpted mesh."""

    def __init__(self, name, material):
        self.name = name
        self.material = material
        self._bms = []

    def ellipsoid(self, center, radii, rot_deg=(0.0, 0.0, 0.0), segs=18, rings=12):
        self._bms.append(_make_ellipsoid_bm(center, radii, rot_deg, segs, rings))
        return self

    def mirror_ellipsoid(self, center, radii, rot_deg=(0.0, 0.0, 0.0), segs=16, rings=10):
        cx, cy, cz = center
        rx, ry, rz = rot_deg
        self.ellipsoid((cx, cy, cz), radii, (rx, ry, rz), segs, rings)
        if abs(cx) > 1e-5:
            self.ellipsoid((-cx, cy, cz), radii, (rx, -ry, -rz), segs, rings)
        return self

    def capsule(self, start, end, r_start, r_end, segs=14, rings=6):
        self._bms.append(_make_capsule_bm(start, end, r_start, r_end, segs, rings))
        return self

    def mirror_capsule(self, start, end, r_start, r_end, segs=14, rings=6):
        self.capsule(start, end, r_start, r_end, segs, rings)
        if abs(start[0]) > 1e-5 or abs(end[0]) > 1e-5:
            self.capsule((-start[0], start[1], start[2]), (-end[0], end[1], end[2]), r_start, r_end, segs, rings)
        return self

    def tube(self, rows, sides=14, subdiv=4, round_caps=True):
        self._bms.append(make_spline_tube_bm(rows, sides=sides, subdiv=subdiv, round_caps=round_caps))
        return self

    def add_bmesh(self, bm):
        self._bms.append(bm)
        return self

    def build(self, voxel_size=0.014, smooth_iters=7, target_tris=1800, clip_min_z=None):
        """Remesh all anatomical masses into one continuous organic surface and decimate cleanly."""
        objs = []
        for idx, bm in enumerate(self._bms):
            objs.append(link_mesh_object(f"{self.name}_part{idx}", bm, self.material, smooth=True))

        bpy.ops.object.select_all(action="DESELECT")
        for o in objs:
            o.select_set(True)
        bpy.context.view_layer.objects.active = objs[0]
        if len(objs) > 1:
            bpy.ops.object.join()
        obj = bpy.context.object
        obj.name = self.name

        # 1. Voxel remesh melts every muscle mass into one watertight seamless skin
        remesh = obj.modifiers.new("VoxelRemesh", "REMESH")
        remesh.mode = "VOXEL"
        remesh.voxel_size = voxel_size
        remesh.use_smooth_shade = True

        # 2. Smooth eliminates voxel stair-stepping and blends anatomical transitions organically
        smooth = obj.modifiers.new("OrganicSmooth", "SMOOTH")
        smooth.factor = 0.5
        smooth.iterations = smooth_iters

        bpy.ops.object.modifier_apply(modifier=remesh.name)
        bpy.ops.object.modifier_apply(modifier=smooth.name)

        # Optional ground clipping so soles/hooves sit perfectly flat on z = clip_min_z
        if clip_min_z is not None:
            for v in obj.data.vertices:
                if v.co.z < clip_min_z:
                    v.co.z = clip_min_z

        # 3. Decimate to crisp game-ready triangle count
        tri_count = sum(max(1, len(p.vertices) - 2) for p in obj.data.polygons)
        if target_tris and tri_count > target_tris:
            dec = obj.modifiers.new("GameDecimate", "DECIMATE")
            dec.decimate_type = "COLLAPSE"
            dec.ratio = max(0.03, min(1.0, target_tris / tri_count))
            bpy.ops.object.modifier_apply(modifier=dec.name)

        obj.data.polygons.foreach_set("use_smooth", [True] * len(obj.data.polygons))
        return obj


def build_feather_blade(
    name,
    base,
    tip,
    width,
    thickness,
    arch,
    roll_deg,
    material,
    cup=0.012,
    segments=6,
):
    """Build a gracefully arched, slightly cupped organic feather blade (pointed oval silhouette)."""
    p0, p1 = Vector(base), Vector(tip)
    axis = p1 - p0
    length = axis.length
    fwd = axis / max(1e-5, length)
    ref = Vector((0, 0, 1)) if abs(fwd.z) < 0.92 else Vector((0, 1, 0))
    side = fwd.cross(ref).normalized()
    up = side.cross(fwd).normalized()

    # Apply roll around feather axis
    roll = math.radians(roll_deg)
    side_r = side * math.cos(roll) + up * math.sin(roll)
    up_r = -side * math.sin(roll) + up * math.cos(roll)

    bm = bmesh.new()
    rings = []
    # Cross-section has 6 points: dorsal spine, right mid, right edge, ventral spine, left edge, left mid
    for i in range(segments + 1):
        t = i / segments
        # Feather width profile: tapers at quill, broadest around 40-65%, pointed rounded tip
        w_env = math.sin(math.pow(t, 0.72) * math.pi)
        w = max(0.002, width * (0.18 + 0.82 * w_env))
        th = max(0.0012, thickness * (1.0 - 0.65 * t) * (0.35 + 0.65 * w_env))
        c = p0.lerp(p1, t) + up_r * (arch * math.sin(t * math.pi))

        pts = [
            c + up_r * (th * 0.65),
            c + side_r * (w * 0.55) + up_r * (th * 0.25 - cup * 0.35 * w_env),
            c + side_r * w - up_r * (cup * w_env),
            c - up_r * (th * 0.55),
            c - side_r * w - up_r * (cup * w_env),
            c - side_r * (w * 0.55) + up_r * (th * 0.25 - cup * 0.35 * w_env),
        ]
        rings.append([bm.verts.new(pt) for pt in pts])

    n_sec = 6
    for i in range(len(rings) - 1):
        r0, r1 = rings[i], rings[i + 1]
        for j in range(n_sec):
            nj = (j + 1) % n_sec
            bm.faces.new((r0[j], r0[nj], r1[nj], r1[j]))

    # Cap base and tip
    for end_ring, flip in [(rings[0], True), (rings[-1], False)]:
        center = sum((v.co for v in end_ring), Vector()) / n_sec
        vc = bm.verts.new(center)
        for j in range(n_sec):
            nj = (j + 1) % n_sec
            bm.faces.new((vc, end_ring[nj], end_ring[j]) if flip else (vc, end_ring[j], end_ring[nj]))

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return link_mesh_object(name, bm, material, smooth=True)


def build_cupped_ear(
    name,
    base,
    tip,
    width,
    thickness,
    cup_depth,
    forward_vec,
    material,
    segments=7,
):
    """Build an anatomically cupped, concave leaf-shaped mammal ear (ox or pig)."""
    p0, p1 = Vector(base), Vector(tip)
    axis = (p1 - p0)
    length = axis.length
    fwd = axis / max(1e-5, length)
    open_dir = Vector(forward_vec).normalized()
    # Orthogonalize opening direction against ear axis
    open_dir = (open_dir - fwd * open_dir.dot(fwd)).normalized()
    across = fwd.cross(open_dir).normalized()

    bm = bmesh.new()
    rings = []
    # 8-vertex cross section: concave inner shell + rounded rim + convex outer back
    for i in range(segments + 1):
        t = i / segments
        w_env = math.sin(math.pow(t, 0.78) * math.pi)
        w = max(0.004, width * (0.28 + 0.72 * w_env))
        cup = cup_depth * (0.35 + 0.65 * w_env) * (1.0 - 0.35 * t)
        th = max(0.003, thickness * (1.0 - 0.55 * t))
        c = p0.lerp(p1, t) + open_dir * (cup_depth * 0.25 * math.sin(t * math.pi))

        # Inner concave face (facing open_dir) -> edge -> outer convex face
        pts = [
            c - open_dir * (cup * 0.65) + open_dir * (th * 0.35),  # inner center
            c + across * (w * 0.58) - open_dir * (cup * 0.25) + open_dir * (th * 0.25),
            c + across * w + open_dir * (cup * 0.35),  # top/front rim
            c + across * (w * 0.58) - open_dir * (cup * 0.35 + th * 0.75),
            c - open_dir * (cup * 0.85 + th),  # outer back spine
            c - across * (w * 0.58) - open_dir * (cup * 0.35 + th * 0.75),
            c - across * w + open_dir * (cup * 0.35),  # bottom/back rim
            c - across * (w * 0.58) - open_dir * (cup * 0.25) + open_dir * (th * 0.25),
        ]
        rings.append([bm.verts.new(pt) for pt in pts])

    n_sec = 8
    for i in range(len(rings) - 1):
        r0, r1 = rings[i], rings[i + 1]
        for j in range(n_sec):
            nj = (j + 1) % n_sec
            bm.faces.new((r0[j], r0[nj], r1[nj], r1[j]))

    for end_ring, flip in [(rings[0], True), (rings[-1], False)]:
        center = sum((v.co for v in end_ring), Vector()) / n_sec
        vc = bm.verts.new(center)
        for j in range(n_sec):
            nj = (j + 1) % n_sec
            bm.faces.new((vc, end_ring[nj], end_ring[j]) if flip else (vc, end_ring[j], end_ring[nj]))

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return link_mesh_object(name, bm, material, smooth=True)


def build_cloven_hoof(name, ankle_pos, toe_length, toe_width, hoof_height, material, dewclaw_scale=0.35):
    """Build a realistic split two-toed cloven hoof sitting cleanly at z = 0.0 + rear dewclaws."""
    ax, ay, az = ankle_pos
    objs = []
    # Two splayed hoof toes (medial + lateral) with crisp flat ground sole at z = 0
    for side in (-1, 1):
        bm = bmesh.new()
        # 5 vertical slices from z=0 (wide flat sole) up to coronary band at z=hoof_height
        levels = [
            (0.0,      ay - toe_length * 0.42, ay + toe_length * 0.34, toe_width * 0.46, side * toe_width * 0.53),
            (0.18,     ay - toe_length * 0.44, ay + toe_length * 0.35, toe_width * 0.47, side * toe_width * 0.52),
            (0.55,     ay - toe_length * 0.34, ay + toe_length * 0.33, toe_width * 0.44, side * toe_width * 0.50),
            (0.88,     ay - toe_length * 0.22, ay + toe_length * 0.30, toe_width * 0.40, side * toe_width * 0.46),
            (1.05,     ay - toe_length * 0.14, ay + toe_length * 0.24, toe_width * 0.34, side * toe_width * 0.38),
        ]
        rings = []
        for frac, y_front, y_back, hw, cx_off in levels:
            z = frac * hoof_height
            yc = (y_front + y_back) * 0.5
            ry = (y_back - y_front) * 0.5
            cx = ax + cx_off
            ring = []
            for s in range(10):
                ang = s * math.tau / 10
                # Flatten inner cleft face slightly so the two toes sit side-by-side cleanly
                dx = math.cos(ang) * hw
                if side * dx < 0:
                    dx *= 0.68
                dy = math.sin(ang) * ry
                # Taper toe tip slightly at front (-Y)
                if dy < 0:
                    dx *= 0.84
                ring.append(bm.verts.new((cx + dx, yc + dy, z)))
            rings.append(ring)

        for i in range(len(rings) - 1):
            r0, r1 = rings[i], rings[i + 1]
            for s in range(10):
                ns = (s + 1) % 10
                bm.faces.new((r0[s], r0[ns], r1[ns], r1[s]))
        for end_ring, flip in [(rings[0], True), (rings[-1], False)]:
            center = sum((v.co for v in end_ring), Vector()) / 10
            vc = bm.verts.new(center)
            for s in range(10):
                ns = (s + 1) % 10
                bm.faces.new((vc, end_ring[ns], end_ring[s]) if flip else (vc, end_ring[s], end_ring[ns]))

        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        objs.append(link_mesh_object(f"{name}_toe{side}", bm, material, smooth=True))

        # Stubby tucked rear dewclaw sitting cleanly on back of fetlock
        dc_start = (ax + side * toe_width * 0.36, ay + toe_length * 0.24, hoof_height * 1.02)
        dc_end = (ax + side * toe_width * 0.40, ay + toe_length * 0.36, hoof_height * 0.68)
        dc_bm = _make_capsule_bm(
            dc_start,
            dc_end,
            toe_width * 0.22 * dewclaw_scale,
            toe_width * 0.14 * dewclaw_scale,
            segs=8,
            rings=3,
        )
        objs.append(link_mesh_object(f"{name}_dew{side}", dc_bm, material, smooth=True))

    return objs


def build_realistic_eye(name, pos, radius, out_dir, lid_mat, eye_mat, iris_mat=None):
    """Build a grounded anatomical eye: subtle eyelid rim + glossy cornea/dark iris."""
    p = Vector(pos)
    d = Vector(out_dir).normalized()
    quat = Vector((0, 0, 1)).rotation_difference(d)

    objs = []
    # Main glossy eyeball slightly recessed
    bm_ball = bmesh.new()
    bmesh.ops.create_uvsphere(bm_ball, u_segments=14, v_segments=10, radius=radius)
    bmesh.ops.transform(bm_ball, matrix=Matrix.Translation(p), verts=bm_ball.verts)
    objs.append(link_mesh_object(f"{name}_ball", bm_ball, eye_mat, smooth=True))

    # Optional subtle iris dome right on the front of the eyeball
    if iris_mat is not None:
        bm_iris = bmesh.new()
        bmesh.ops.create_uvsphere(bm_iris, u_segments=12, v_segments=8, radius=1.0)
        xf = Matrix.Translation(p + d * (radius * 0.58)) @ quat.to_matrix().to_4x4() @ Matrix.Diagonal((radius * 0.62, radius * 0.62, radius * 0.48, 1.0))
        bmesh.ops.transform(bm_iris, matrix=xf, verts=bm_iris.verts)
        objs.append(link_mesh_object(f"{name}_iris", bm_iris, iris_mat, smooth=True))

    # Sculpted upper & lower eyelid folds hugging the eyeball
    for lid_sign, z_off, r_scale in [(1, 0.36, 1.16), (-1, -0.34, 1.08)]:
        bm_lid = bmesh.new()
        bmesh.ops.create_uvsphere(bm_lid, u_segments=14, v_segments=8, radius=1.0)
        up_v = Vector((0, 0, 1))
        side_v = d.cross(up_v)
        if side_v.length < 1e-4:
            side_v = Vector((1, 0, 0))
        else:
            side_v.normalize()
        true_up = side_v.cross(d).normalized()
        rot_m = Matrix((
            (side_v.x, d.x, true_up.x, 0),
            (side_v.y, d.y, true_up.y, 0),
            (side_v.z, d.z, true_up.z, 0),
            (0, 0, 0, 1),
        ))
        lid_pos = p - d * (radius * 0.22) + true_up * (radius * z_off)
        xf = Matrix.Translation(lid_pos) @ rot_m @ Matrix.Diagonal((radius * r_scale, radius * 0.85, radius * 0.42, 1.0))
        bmesh.ops.transform(bm_lid, matrix=xf, verts=bm_lid.verts)
        objs.append(link_mesh_object(f"{name}_lid{lid_sign}", bm_lid, lid_mat, smooth=True))

    return objs


def make_organic_shader(
    name,
    belly_srgb,
    mid_srgb,
    back_srgb,
    z_range=(0.0, 1.0),
    grain_stretch=(35.0, 12.0, 35.0),
    mottle_scale=4.5,
    mottle_mix=0.22,
    ao_distance=0.18,
    ao_darkness=0.42,
    roughness_base=0.84,
    roughness_var=0.08,
    bump_strength=0.28,
    y_grad_range=None,
    y_tint_srgb=None,
    y_tint_amount=0.0,
):
    """Build a rich world-space 3D procedural organic shader ready for Cycles PBR baking.

    Uses Geometry->Position so fur/feather/skin coloration and countershading flow seamlessly
    across separate articulated parts (body, head, neck, legs, tail).
    """
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes["Principled BSDF"]

    geom = nt.nodes.new("ShaderNodeNewGeometry")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(geom.outputs["Position"], sep.inputs["Vector"])

    # Countershading gradient along Z (belly -> mid -> back)
    z_map = nt.nodes.new("ShaderNodeMapRange")
    z_map.clamp = True
    z_map.inputs["From Min"].default_value = z_range[0]
    z_map.inputs["From Max"].default_value = z_range[1]
    nt.links.new(sep.outputs["Z"], z_map.inputs["Value"])

    # Macro organic mottling noise
    mottle = nt.nodes.new("ShaderNodeTexNoise")
    mottle.inputs["Scale"].default_value = mottle_scale
    mottle.inputs["Detail"].default_value = 5.0
    mottle.inputs["Roughness"].default_value = 0.62
    nt.links.new(geom.outputs["Position"], mottle.inputs["Vector"])

    # Blend Z gradient slightly with macro noise so transitions look natural, never striped
    grad_jitter = nt.nodes.new("ShaderNodeMath")
    grad_jitter.operation = "MULTIPLY_ADD"
    grad_jitter.inputs[1].default_value = mottle_mix
    grad_jitter.inputs[2].default_value = -0.5 * mottle_mix
    nt.links.new(mottle.outputs["Fac"], grad_jitter.inputs[0])

    grad_sum = nt.nodes.new("ShaderNodeMath")
    grad_sum.operation = "ADD"
    grad_sum.use_clamp = True
    nt.links.new(z_map.outputs["Result"], grad_sum.inputs[0])
    nt.links.new(grad_jitter.outputs["Value"], grad_sum.inputs[1])

    ramp = nt.nodes.new("ShaderNodeValToRGB")
    cr = ramp.color_ramp
    cr.elements[0].position = 0.12
    cr.elements[0].color = (*srgb_to_linear(belly_srgb), 1.0)
    mid_el = cr.elements.new(0.52)
    mid_el.color = (*srgb_to_linear(mid_srgb), 1.0)
    cr.elements[-1].position = 0.88
    cr.elements[-1].color = (*srgb_to_linear(back_srgb), 1.0)
    nt.links.new(grad_sum.outputs["Value"], ramp.inputs["Fac"])

    color_out = ramp.outputs["Color"]

    # Optional front-to-back anatomical tint (e.g., darker shoulders/neck on ox, paler snout/chest)
    if y_grad_range is not None and y_tint_srgb is not None and y_tint_amount > 0.0:
        y_map = nt.nodes.new("ShaderNodeMapRange")
        y_map.clamp = True
        y_map.inputs["From Min"].default_value = y_grad_range[0]
        y_map.inputs["From Max"].default_value = y_grad_range[1]
        nt.links.new(sep.outputs["Y"], y_map.inputs["Value"])

        y_fac = nt.nodes.new("ShaderNodeMath")
        y_fac.operation = "MULTIPLY"
        y_fac.inputs[1].default_value = y_tint_amount
        nt.links.new(y_map.outputs["Result"], y_fac.inputs[0])

        y_mix = nt.nodes.new("ShaderNodeMix")
        y_mix.data_type = "RGBA"
        y_mix.inputs[7].default_value = (*srgb_to_linear(y_tint_srgb), 1.0)
        nt.links.new(y_fac.outputs["Value"], y_mix.inputs[0])
        nt.links.new(color_out, y_mix.inputs[6])
        color_out = y_mix.outputs[2]

    # Fine directional fur / feather / pore grain using stretched 3D coordinates
    mapping = nt.nodes.new("ShaderNodeVectorMath")
    mapping.operation = "MULTIPLY"
    mapping.inputs[1].default_value = grain_stretch
    nt.links.new(geom.outputs["Position"], mapping.inputs[0])

    grain = nt.nodes.new("ShaderNodeTexNoise")
    grain.inputs["Scale"].default_value = 1.0
    grain.inputs["Detail"].default_value = 8.0
    grain.inputs["Roughness"].default_value = 0.68
    nt.links.new(mapping.outputs["Vector"], grain.inputs["Vector"])

    # Subtle micro-color variation from fur/feather strands
    grain_col = nt.nodes.new("ShaderNodeMix")
    grain_col.data_type = "RGBA"
    grain_col.blend_type = "MULTIPLY"
    grain_col.inputs[0].default_value = 0.34
    grain_ramp = nt.nodes.new("ShaderNodeValToRGB")
    grain_ramp.color_ramp.elements[0].position = 0.22
    grain_ramp.color_ramp.elements[0].color = (0.64, 0.62, 0.60, 1.0)
    grain_ramp.color_ramp.elements[1].position = 0.80
    grain_ramp.color_ramp.elements[1].color = (1.16, 1.14, 1.10, 1.0)
    nt.links.new(grain.outputs["Fac"], grain_ramp.inputs["Fac"])
    nt.links.new(color_out, grain_col.inputs[6])
    nt.links.new(grain_ramp.outputs["Color"], grain_col.inputs[7])
    color_out = grain_col.outputs[2]

    # Raytraced Ambient Occlusion for rich grounded crevice shading (under belly, eyes, ears, wings)
    ao = nt.nodes.new("ShaderNodeAmbientOcclusion")
    ao.samples = 8
    ao.inputs["Distance"].default_value = ao_distance
    nt.links.new(color_out, ao.inputs["Color"])

    ao_mix = nt.nodes.new("ShaderNodeMix")
    ao_mix.data_type = "RGBA"
    ao_mix.blend_type = "MULTIPLY"
    ao_mix.inputs[0].default_value = ao_darkness
    nt.links.new(color_out, ao_mix.inputs[6])
    nt.links.new(ao.outputs["AO"], ao_mix.inputs[7])
    nt.links.new(ao_mix.outputs[2], bsdf.inputs["Base Color"])

    # Modulated natural roughness
    r_map = nt.nodes.new("ShaderNodeMapRange")
    r_map.clamp = True
    r_map.inputs["From Min"].default_value = 0.25
    r_map.inputs["From Max"].default_value = 0.75
    r_map.inputs["To Min"].default_value = max(0.05, roughness_base - roughness_var)
    r_map.inputs["To Max"].default_value = min(0.98, roughness_base + roughness_var)
    nt.links.new(grain.outputs["Fac"], r_map.inputs["Value"])
    nt.links.new(r_map.outputs["Result"], bsdf.inputs["Roughness"])

    # Directional fur / feather / skin normal bump
    if bump_strength > 0.0:
        bump = nt.nodes.new("ShaderNodeBump")
        bump.inputs["Strength"].default_value = bump_strength
        bump.inputs["Distance"].default_value = 0.008
        nt.links.new(grain.outputs["Fac"], bump.inputs["Height"])
        nt.links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])

    return mat


def make_pbr_material(name, color_srgb, roughness=0.75, metallic=0.0, coat=0.0, bump_scale=0.0, bump_strength=0.0):
    """Simple glTF-clean Principled BSDF material for crisp detail parts (eyes, horns, hooves, beaks)."""
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes["Principled BSDF"]
    lin = srgb_to_linear(color_srgb)
    bsdf.inputs["Base Color"].default_value = (*lin, 1.0)
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic
    if "Coat Weight" in bsdf.inputs:
        bsdf.inputs["Coat Weight"].default_value = coat
    if bump_scale > 0.0 and bump_strength > 0.0:
        tex_coord = nt.nodes.new("ShaderNodeTexCoord")
        noise = nt.nodes.new("ShaderNodeTexNoise")
        noise.inputs["Scale"].default_value = bump_scale
        noise.inputs["Detail"].default_value = 6.0
        bump = nt.nodes.new("ShaderNodeBump")
        bump.inputs["Strength"].default_value = bump_strength
        bump.inputs["Distance"].default_value = 0.008
        nt.links.new(tex_coord.outputs["Object"], noise.inputs["Vector"])
        nt.links.new(noise.outputs["Fac"], bump.inputs["Height"])
        nt.links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])
    return mat


def bake_objects_to_pbr(objects, tex_prefix, size=512, margin=6):
    """Unwrap `objects` together onto a shared UV atlas and bake Albedo, Roughness, and Normal maps.

    All objects should currently use procedural 3D shader trees (driven by Geometry->Position)
    so textures flow seamlessly across articulated joints without hard seams!
    """
    if not objects:
        return None

    # 1. Clean shared Smart UV Project across all organic parts simultaneously
    bpy.ops.object.select_all(action="DESELECT")
    for obj in objects:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(66.0), island_margin=0.018, correct_aspect=True)
    bpy.ops.object.mode_set(mode="OBJECT")

    # 2. Allocate baked images (short canonical names so Godot extracts <stem>_albedo.png etc.)
    img_albedo = bpy.data.images.new("albedo", width=size, height=size, alpha=False)
    img_albedo.colorspace_settings.name = "sRGB"

    img_rough = bpy.data.images.new("rough", width=size, height=size, alpha=False)
    img_rough.colorspace_settings.name = "Non-Color"

    img_norm = bpy.data.images.new("normal", width=size, height=size, alpha=False)
    img_norm.colorspace_settings.name = "Non-Color"

    # Collect unique procedural materials on these objects
    mats = []
    for obj in objects:
        for slot in obj.material_slots:
            if slot.material and slot.material not in mats:
                mats.append(slot.material)

    # Helper to attach a temporary bake target Image Texture node to every procedural material
    bake_nodes = []
    for mat in mats:
        nt = mat.node_tree
        node = nt.nodes.new("ShaderNodeTexImage")
        node.location = (-800, 400)
        for n in nt.nodes:
            n.select = False
        node.select = True
        nt.nodes.active = node
        bake_nodes.append(node)

    scene = bpy.context.scene
    scene.render.bake.margin = margin
    scene.render.bake.use_clear = True

    # Bake Base Color (with shader-evaluated Ambient Occlusion!)
    for node in bake_nodes:
        node.image = img_albedo
    scene.cycles.samples = 8
    bpy.ops.object.bake(type="DIFFUSE", pass_filter={"COLOR"})

    # Bake Roughness
    for node in bake_nodes:
        node.image = img_rough
    scene.cycles.samples = 2
    bpy.ops.object.bake(type="ROUGHNESS")

    # Bake Tangent-Space Normal
    for node in bake_nodes:
        node.image = img_norm
    scene.cycles.samples = 2
    bpy.ops.object.bake(type="NORMAL")

    # Pack images so glTF embeds them cleanly
    for img in (img_albedo, img_rough, img_norm):
        img.pack()

    # 3. Build single clean glTF-native Principled BSDF material backed by the baked PBR maps
    baked_mat = bpy.data.materials.new(f"Baked_{tex_prefix}")
    baked_mat.use_nodes = True
    nt = baked_mat.node_tree
    bsdf = nt.nodes["Principled BSDF"]

    n_alb = nt.nodes.new("ShaderNodeTexImage")
    n_alb.image = img_albedo
    nt.links.new(n_alb.outputs["Color"], bsdf.inputs["Base Color"])

    n_rgh = nt.nodes.new("ShaderNodeTexImage")
    n_rgh.image = img_rough
    nt.links.new(n_rgh.outputs["Color"], bsdf.inputs["Roughness"])

    n_nrm_tex = nt.nodes.new("ShaderNodeTexImage")
    n_nrm_tex.image = img_norm
    n_nrm_map = nt.nodes.new("ShaderNodeNormalMap")
    n_nrm_map.inputs["Strength"].default_value = 0.85
    nt.links.new(n_nrm_tex.outputs["Color"], n_nrm_map.inputs["Color"])
    nt.links.new(n_nrm_map.outputs["Normal"], bsdf.inputs["Normal"])

    # Assign the unified baked material to all baked objects
    for obj in objects:
        obj.data.materials.clear()
        obj.data.materials.append(baked_mat)

    return baked_mat


def join_with_pivot(name, objs, pivot):
    """Join a list of objects into one clean mesh whose origin sits precisely at `pivot`."""
    bpy.ops.object.select_all(action="DESELECT")
    for obj in objs:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    if len(objs) > 1:
        bpy.ops.object.join()
    part = bpy.context.object
    part.name = name
    bpy.context.scene.cursor.location = pivot
    bpy.ops.object.origin_set(type="ORIGIN_CURSOR")
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    return part


class AnimalRig:
    """Collects body parts and articulated joint groups, bakes PBR atlases, and exports GLB."""

    def __init__(self, stem):
        self.stem = stem
        self.body_objs = []
        self.joints = []  # list of (name, pivot, parent_name, objs)
        self.baked_objs = []

    def add_body(self, objs, bake=True):
        items = objs if isinstance(objs, (list, tuple)) else [objs]
        self.body_objs.extend(items)
        if bake:
            self.baked_objs.extend(items)
        return items

    @contextmanager
    def joint(self, name, pivot, parent_name=None, bake=True):
        """Record all objects created inside this block as one articulated joint."""
        scene = bpy.context.scene
        existing = set(scene.objects)
        yield
        created = [o for o in scene.objects if o not in existing]
        self.joints.append((name, pivot, parent_name, created))
        if bake:
            for obj in created:
                if not obj.get("skip_bake"):
                    self.baked_objs.append(obj)

    def mark_unbaked(self, objs):
        items = objs if isinstance(objs, (list, tuple)) else [objs]
        for obj in items:
            obj["skip_bake"] = True
        return items

    def export(self, tex_size=512):
        # 1. Bake all organic meshes together in resting world space before parenting/joining
        bake_objects_to_pbr(self.baked_objs, self.stem, size=tex_size)

        # 2. Join root body mesh at world origin (0, 0, 0)
        body = join_with_pivot(self.stem.capitalize(), self.body_objs, (0.0, 0.0, 0.0))

        # 3. Join each articulated joint with origin at its exact anatomical pivot
        built_joints = {}
        joint_parents = {}
        for name, pivot, parent_name, objs in self.joints:
            part = join_with_pivot(name, objs, pivot)
            built_joints[name] = part
            joint_parents[name] = parent_name

        # 4. Parent joints cleanly with exact local pivot offsets (no matrix_parent_inverse drift)
        for name, part in built_joints.items():
            p_name = joint_parents[name]
            parent = built_joints.get(p_name, body) if p_name else body
            world_pos = part.matrix_world.translation.copy()
            parent_pos = parent.matrix_world.translation.copy()
            part.parent = parent
            part.matrix_parent_inverse = Matrix.Identity(4)
            part.location = world_pos - parent_pos
            part.rotation_euler = (0.0, 0.0, 0.0)
            part.scale = (1.0, 1.0, 1.0)

        # Ensure no n-gons (>4 verts) remain so glTF tangent generation always succeeds cleanly
        for obj in bpy.context.scene.objects:
            if obj.type == "MESH" and any(len(p.vertices) > 4 for p in obj.data.polygons):
                bm = bmesh.new()
                bm.from_mesh(obj.data)
                ngons = [f for f in bm.faces if len(f.verts) > 4]
                if ngons:
                    bmesh.ops.triangulate(bm, faces=ngons)
                bm.to_mesh(obj.data)
                bm.free()
                obj.data.polygons.foreach_set("use_smooth", [True] * len(obj.data.polygons))

        OUTPUT_DIR.mkdir(parents=True, exist_ok=True)
        out_path = OUTPUT_DIR / f"{self.stem}.glb"
        bpy.ops.export_scene.gltf(
            filepath=str(out_path),
            export_format="GLB",
            export_animations=False,
            export_normals=True,
            export_tangents=True,
            export_materials="EXPORT",
            export_image_format="AUTO",
        )
        print(f"[farm_animals] Exported {out_path} ({out_path.stat().st_size / 1024:.1f} KB)")
