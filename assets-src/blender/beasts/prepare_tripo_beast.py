"""Prepare a rigged Tripo Studio beast GLB for ChenxianJi (Godot 4.6).

Cleans auxiliary bone-shape meshes, decimates high-poly meshes to game-ready
triangle counts while preserving UVs and skin weights, downscales oversized
textures, normalizes height and forward orientation (-Y in Blender / +Z in
Godot), authors clean anatomically grounded skeletal animations on the Tripo
rig (idle / walk / run / windup / strike / stagger / death), and exports all
clips as glTF NLA tracks.

Usage:
    blender --background --factory-startup --python \
        assets-src/blender/beasts/prepare_tripo_beast.py -- \
        source.glb output.glb --species tiger --height 1.32 --target-tris 40000 --max-tex 1536
"""

import argparse
import math
import sys
from pathlib import Path

import bpy
from mathutils import Matrix, Quaternion, Vector


FPS = 30
IN_PLACE_CLIPS = {"walk", "run", "swim", "fly"}


def strip_aux_objects(rig, mesh):
    keep = {rig, mesh}
    parent = rig.parent
    while parent is not None:
        keep.add(parent)
        parent = parent.parent
    for obj in list(bpy.context.scene.objects):
        if obj not in keep:
            bpy.data.objects.remove(obj, do_unlink=True)


def decimate_mesh(mesh, target_tris: int):
    poly_count = len(mesh.data.polygons)
    if target_tris <= 0 or poly_count <= target_tris:
        for poly in mesh.data.polygons:
            poly.use_smooth = True
        return
    ratio = max(0.001, min(1.0, target_tris / float(poly_count)))
    print(f"[prepare_tripo_beast] Decimating mesh: {poly_count} -> ~{target_tris} polys (ratio={ratio:.5f})")
    bpy.ops.object.select_all(action="DESELECT")
    mesh.select_set(True)
    bpy.context.view_layer.objects.active = mesh

    # Keep Armature modifier last; put Decimate before Armature and apply only Decimate.
    mod = mesh.modifiers.new("GameDecimate", "DECIMATE")
    mod.decimate_type = "COLLAPSE"
    mod.ratio = ratio
    mod.delimit = {"UV"}
    mod.use_collapse_triangulate = True
    while mesh.modifiers[0] != mod:
        bpy.ops.object.modifier_move_up(modifier=mod.name)
    bpy.ops.object.modifier_apply(modifier=mod.name)
    for poly in mesh.data.polygons:
        poly.use_smooth = True
    print(f"[prepare_tripo_beast] Decimated result: {len(mesh.data.polygons)} polys, {len(mesh.data.vertices)} verts")


def resize_textures(max_tex: int):
    if max_tex <= 0:
        return
    for img in bpy.data.images:
        w, h = img.size[:]
        if w <= max_tex and h <= max_tex:
            continue
        scale = max_tex / float(max(w, h))
        nw = max(64, int(round(w * scale)))
        nh = max(64, int(round(h * scale)))
        print(f"[prepare_tripo_beast] Scaling texture {img.name}: {w}x{h} -> {nw}x{nh}")
        img.scale(nw, nh)
        img.pack()


def reset_pose(rig):
    if rig.animation_data:
        rig.animation_data.action = None
    for bone in rig.pose.bones:
        bone.matrix_basis = Matrix.Identity(4)
    bpy.context.view_layer.update()


def measure_rest_mesh(rig, mesh):
    reset_pose(rig)
    dg = bpy.context.evaluated_depsgraph_get()
    em = mesh.evaluated_get(dg)
    pts = [em.matrix_world @ v.co for v in em.data.vertices]
    mins = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    maxs = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    return mins, maxs


def find_root_bone(rig):
    for name in ("tripo::Root", "Root", "Hip", "Hips", "Pelvis"):
        if name in rig.pose.bones:
            return rig.pose.bones[name]
    for b in rig.pose.bones:
        if b.parent is None:
            return b
    return rig.pose.bones[0]


def detect_forward_vector(rig, mins, maxs):
    """Return unit XY vector in Blender world space pointing from tail/hips toward head."""
    head_pts = []
    tail_pts = []
    for b in rig.data.bones:
        pos = rig.matrix_world @ b.head_local
        lname = b.name.lower()
        if "head" in lname:
            head_pts.append(pos)
        elif "tail" in lname:
            tail_pts.append(pos)

    if head_pts and tail_pts:
        h = sum(head_pts, Vector()) / len(head_pts)
        t = sum(tail_pts, Vector()) / len(tail_pts)
        v = Vector((h.x - t.x, h.y - t.y, 0.0))
        if v.length > 1e-4:
            return v.normalized()

    if (maxs.x - mins.x) >= (maxs.y - mins.y):
        return Vector((1.0, 0.0, 0.0))
    return Vector((0.0, -1.0, 0.0))


def canonicalize_action_name(raw_name: str) -> str:
    lower = raw_name.lower()
    for key in ("idle", "walk", "run", "attack", "bite", "roar", "fly", "swim", "death", "stagger"):
        if lower == key or lower.endswith(f":{key}") or lower.endswith(f"_{key}"):
            return key
    return raw_name.replace("preset:", "").replace(":", "_")


def get_bone_location_fcurves(action, bone_name):
    data_path = f'pose.bones["{bone_name}"].location'
    fcurves = {}
    for layer in action.layers:
        for strip in layer.strips:
            for cb in strip.channelbags:
                for fc in cb.fcurves:
                    if fc.data_path == data_path:
                        fcurves[fc.array_index] = fc
    return fcurves


def make_clip_in_place(rig, action, root_bone, rest_xy):
    rig.animation_data.action = action
    if action.slots:
        rig.animation_data.action_slot = action.slots[0]

    fcurves = get_bone_location_fcurves(action, root_bone.name)
    if len(fcurves) != 3:
        return

    all_times = sorted({kp.co.x for fc in fcurves.values() for kp in fc.keyframe_points})
    if len(all_times) < 2:
        return

    t_start, t_end = all_times[0], all_times[-1]
    span = max(1e-6, t_end - t_start)

    def eval_root_world_xy(frame_f):
        whole = int(math.floor(frame_f))
        bpy.context.scene.frame_set(whole, subframe=frame_f - whole)
        pos = rig.matrix_world @ root_bone.head
        return pos.x, pos.y

    x0, y0 = eval_root_world_xy(t_start)
    x1, y1 = eval_root_world_xy(t_end)

    bone_world_mat = (rig.matrix_world @ root_bone.bone.matrix_local).to_3x3()
    inv_bone_world = bone_world_mat.inverted()

    raw_locs = {
        t: Vector((fcurves[0].evaluate(t), fcurves[1].evaluate(t), fcurves[2].evaluate(t)))
        for t in all_times
    }

    for axis in range(3):
        fc = fcurves[axis]
        fc.keyframe_points.clear()
        fc.keyframe_points.add(len(all_times))

    for idx, frame_f in enumerate(all_times):
        u = (frame_f - t_start) / span
        if action.name in IN_PLACE_CLIPS:
            drift_x = (x0 - rest_xy.x) + (x1 - x0) * u
            drift_y = (y0 - rest_xy.y) + (y1 - y0) * u
        else:
            drift_x = x0 - rest_xy.x
            drift_y = y0 - rest_xy.y

        world_delta = Vector((-drift_x, -drift_y, 0.0))
        new_loc = raw_locs[frame_f] + (inv_bone_world @ world_delta)
        for axis in range(3):
            kp = fcurves[axis].keyframe_points[idx]
            kp.co = (frame_f, new_loc[axis])
            kp.interpolation = "LINEAR"

    for fc in fcurves.values():
        fc.update()


def walk_chain(pbone):
    """Return linear bone chain starting at pbone down through first child."""
    chain = [pbone]
    cur = pbone
    while cur.children:
        # Follow the primary downward limb chain (largest vertical drop)
        nxt = min(cur.children, key=lambda c: c.bone.tail_local.z)
        chain.append(nxt)
        cur = nxt
    return chain


def classify_quadruped_bones(rig, fwd: Vector):
    """Identify semantic bone groups on any Tripo quadruped rig by name + spatial geometry."""
    up = Vector((0.0, 0.0, 1.0))
    right = fwd.cross(up).normalized()
    root = find_root_bone(rig)

    def world_head(pb):
        return rig.matrix_world @ pb.bone.head_local

    spine = sorted(
        [b for b in rig.pose.bones if "spine" in b.name.lower()],
        key=lambda b: world_head(b).dot(fwd),
    )
    head = sorted(
        [b for b in rig.pose.bones if "head" in b.name.lower()],
        key=lambda b: b.name,
    )
    tail = sorted(
        [
            b for b in rig.pose.bones
            if "tail" in b.name.lower()
            or (b.parent and ("tail" in b.parent.name.lower() or b.name in ("bone_10", "bone_17", "bone_18")))
        ],
        key=lambda b: -world_head(b).dot(fwd),
    )

    # Identify all 4 leg root chains geometrically from their parent attachment:
    # Front shoulders are children of front Spine bones that drop downward & sit off-center laterally.
    # Hind upper thighs are children of pelvis (tripo::1_Left_Limb_0 or similar) that drop downward & sit off-center laterally.
    spine_set = set(spine)
    tail_set = set(tail)
    head_set = set(head)

    pelvis = None
    for b in root.children:
        if b not in spine_set and any("limb" in b.name.lower() or "pelvis" in b.name.lower() or "hip" in b.name.lower() for _ in [0]):
            pelvis = b
            break

    front_candidates = []
    for sb in spine:
        for ch in sb.children:
            if ch in spine_set or ch in head_set or ch in tail_set:
                continue
            chain = walk_chain(ch)
            if len(chain) >= 3:
                front_candidates.append(chain)

    hind_candidates = []
    if pelvis is not None:
        for ch in pelvis.children:
            if ch in tail_set or ch in spine_set:
                continue
            chain = walk_chain(ch)
            if len(chain) >= 3:
                hind_candidates.append(chain)

    def pick_side(chains, want_right: bool):
        if not chains:
            return []
        best = max(chains, key=lambda ch: world_head(ch[0]).dot(right) * (1.0 if want_right else -1.0))
        return best

    fl_chain = pick_side(front_candidates, want_right=False)
    fr_chain = pick_side(front_candidates, want_right=True)
    hl_chain = pick_side(hind_candidates, want_right=False)
    hr_chain = pick_side(hind_candidates, want_right=True)

    # For front legs, chain[0] is shoulder blade, chain[1] is upper arm, chain[2] is forearm, chain[3] is wrist/paw.
    # For hind legs, chain[0] is thigh, chain[1] is shin, chain[2] is hock/metatarsal, chain[3] is paw.
    def seg(chain, idx):
        return chain[idx] if idx < len(chain) else None

    print(
        "[prepare_tripo_beast] Quadruped chains:",
        "\n  FL:", [b.name for b in fl_chain],
        "\n  FR:", [b.name for b in fr_chain],
        "\n  HL:", [b.name for b in hl_chain],
        "\n  HR:", [b.name for b in hr_chain],
    )

    return {
        "root": root,
        "pelvis": pelvis,
        "fwd": fwd,
        "right": right,
        "up": up,
        "spine": spine,
        "head": head,
        "tail": tail,
        "fl": {"shoulder": seg(fl_chain, 0), "upper": seg(fl_chain, 1), "lower": seg(fl_chain, 2), "paw": seg(fl_chain, 3)},
        "fr": {"shoulder": seg(fr_chain, 0), "upper": seg(fr_chain, 1), "lower": seg(fr_chain, 2), "paw": seg(fr_chain, 3)},
        "hl": {"thigh": seg(hl_chain, 0), "shin": seg(hl_chain, 1), "hock": seg(hl_chain, 2), "paw": seg(hl_chain, 3)},
        "hr": {"thigh": seg(hr_chain, 0), "shin": seg(hr_chain, 1), "hock": seg(hr_chain, 2), "paw": seg(hr_chain, 3)},
    }


def world_rot_to_bone_quat(rig, pbone, axis_world: Vector, angle_rad: float) -> Quaternion:
    if abs(angle_rad) < 1e-6:
        return Quaternion((1.0, 0.0, 0.0, 0.0))
    m_rest = (rig.matrix_world @ pbone.bone.matrix_local).to_3x3()
    r_world = Matrix.Rotation(angle_rad, 3, axis_world.normalized())
    r_local = m_rest.inverted() @ r_world @ m_rest
    return r_local.to_quaternion()


def world_delta_to_bone_loc(rig, pbone, delta_world: Vector) -> Vector:
    m_rest = (rig.matrix_world @ pbone.bone.matrix_local).to_3x3()
    return m_rest.inverted() @ delta_world


def reset_pose_bones_only(rig):
    for b in rig.pose.bones:
        b.location = (0.0, 0.0, 0.0)
        b.rotation_mode = "QUATERNION"
        b.rotation_quaternion = (1.0, 0.0, 0.0, 0.0)
        b.scale = (1.0, 1.0, 1.0)


def create_procedural_action(rig, name: str, frame_count: int, pose_fn):
    action = bpy.data.actions.new(name=name)
    rig.animation_data.action = action
    if action.slots:
        rig.animation_data.action_slot = action.slots[0]

    for b in rig.pose.bones:
        b.rotation_mode = "QUATERNION"

    for frame in range(frame_count + 1):
        u = frame / float(frame_count)
        reset_pose_bones_only(rig)
        touched = pose_fn(u)
        for pbone, write_loc in touched:
            if pbone is None:
                continue
            pbone.keyframe_insert(data_path="rotation_quaternion", frame=frame)
            if write_loc:
                pbone.keyframe_insert(data_path="location", frame=frame)

    return action


def smoothstep(edge0, edge1, x):
    t = max(0.0, min(1.0, (x - edge0) / max(1e-6, edge1 - edge0)))
    return t * t * (3.0 - 2.0 * t)


def add_rot(rig, pbone, axis, angle):
    if pbone is None or abs(angle) < 1e-6:
        return
    q = world_rot_to_bone_quat(rig, pbone, axis, angle)
    pbone.rotation_quaternion = pbone.rotation_quaternion @ q


def synthesize_quadruped_clips(rig, existing_names: set, fwd: Vector, rest_height: float):
    """Synthesize clean, anatomically grounded skeletal clips on a Tripo quadruped rig.

    Sign convention (verified via Rodrigues' formula for right = fwd x up):
      - Around `right`:
          +angle pitches trunk nose UP, and swings a downward-pointing limb FORWARD (+fwd).
          -angle pitches trunk nose DOWN, and swings a downward-pointing limb BACKWARD (-fwd).
    """
    g = classify_quadruped_bones(rig, fwd)
    root = g["root"]
    right = g["right"]
    up = g["up"]
    created = []

    all_limb_bones = [
        b for leg in (g["fl"], g["fr"], g["hl"], g["hr"]) for b in leg.values() if b is not None
    ]

    def mark(bones, include_loc=False):
        return [(b, include_loc) for b in bones if b is not None]

    def pose_front_leg_cycle(leg, phase, stride_amp, lift_amp, stance_frac=0.62):
        p = phase % 1.0
        if p < stance_frac:
            # Grounded stance: sweeps steadily from forward (+stride_amp) to backward (-stride_amp)
            t = p / stance_frac
            swing = (1.0 - 2.0 * t) * stride_amp
            # Slight supportive bend mid-stance; straighter at touch-down and push-off
            elbow = -0.10 * math.sin(t * math.pi)
            paw = -swing * 0.45
            shoulder = swing * 0.25
        else:
            # Swing phase: lifts elbow & paw cleanly, brings leg forward for next contact
            s = (p - stance_frac) / (1.0 - stance_frac)
            ease = smoothstep(0.0, 1.0, s)
            lift = math.sin(s * math.pi)
            swing = (-1.0 + 2.0 * ease) * stride_amp
            # Elbow bends backward (-right) to clear ground, then extends for reach
            elbow = -lift_amp * lift * (1.0 - 0.35 * s)
            paw = -0.35 * lift - swing * 0.25
            shoulder = swing * 0.25 + 0.08 * lift
        add_rot(rig, leg["shoulder"], right, shoulder)
        add_rot(rig, leg["upper"], right, swing)
        add_rot(rig, leg["lower"], right, elbow)
        add_rot(rig, leg["paw"], right, paw)

    def pose_hind_leg_cycle(leg, phase, stride_amp, lift_amp, stance_frac=0.62):
        p = phase % 1.0
        if p < stance_frac:
            # Grounded stance: thigh sweeps from forward (+stride_amp) to push-off (-stride_amp)
            t = p / stance_frac
            swing = (1.0 - 2.0 * t) * stride_amp
            # Gentle push-off extension at the hock near end of stance
            shin = -0.08 * math.sin(t * math.pi)
            hock = 0.08 * math.sin(t * math.pi) - 0.12 * smoothstep(0.65, 1.0, t)
            paw = -swing * 0.35
        else:
            # Swing phase: thigh pulls forward, shin folds back (-right), hock flexes forward (+right)
            s = (p - stance_frac) / (1.0 - stance_frac)
            ease = smoothstep(0.0, 1.0, s)
            lift = math.sin(s * math.pi)
            swing = (-1.0 + 2.0 * ease) * stride_amp + 0.14 * lift
            shin = -lift_amp * lift
            hock = (lift_amp * 0.72) * lift
            paw = -0.25 * lift
        add_rot(rig, leg["thigh"], right, swing)
        add_rot(rig, leg["shin"], right, shin)
        add_rot(rig, leg["hock"], right, hock)
        add_rot(rig, leg["paw"], right, paw)

    # 1. IDLE (72 frames @ 30fps = 2.4s seamless loop)
    if "idle" not in existing_names:
        def idle_pose(u):
            tau = math.tau * u
            breath = math.sin(tau)
            sway = math.sin(tau * 0.5)
            root.location = world_delta_to_bone_loc(rig, root, Vector((0.0, 0.0, breath * rest_height * 0.012)))
            add_rot(rig, root, right, breath * 0.022)
            for i, b in enumerate(g["spine"]):
                add_rot(rig, b, right, -breath * 0.020 * (1.0 - 0.15 * i))
                add_rot(rig, b, up, sway * 0.018)
            for i, b in enumerate(g["head"]):
                add_rot(rig, b, right, breath * 0.040)
                add_rot(rig, b, up, math.sin(tau + 0.6) * 0.085 if i == 0 else 0.0)
            for i, b in enumerate(g["tail"]):
                wave = math.sin(tau - i * 0.45)
                add_rot(rig, b, up, wave * 0.13)
                add_rot(rig, b, right, math.cos(tau - i * 0.45) * 0.045)
            return [(root, True)] + mark(g["spine"] + g["head"] + g["tail"])

        created.append(create_procedural_action(rig, "idle", 72, idle_pose))

    # 2. WALK (36 frames @ 30fps = 1.2s clean 4-beat feline stalking walk)
    if "walk" not in existing_names:
        def walk_pose(u):
            tau = math.tau * u
            # 4-beat lateral sequence: HL(0.00) -> FL(0.25) -> HR(0.50) -> FR(0.75)
            pose_hind_leg_cycle(g["hl"], u + 0.00, stride_amp=0.34, lift_amp=0.46, stance_frac=0.62)
            pose_front_leg_cycle(g["fl"], u + 0.25, stride_amp=0.36, lift_amp=0.48, stance_frac=0.62)
            pose_hind_leg_cycle(g["hr"], u + 0.50, stride_amp=0.34, lift_amp=0.46, stance_frac=0.62)
            pose_front_leg_cycle(g["fr"], u + 0.75, stride_amp=0.36, lift_amp=0.48, stance_frac=0.62)

            bob = -math.cos(tau * 2.0) * rest_height * 0.022
            lat = math.sin(tau) * rest_height * 0.018
            root.location = world_delta_to_bone_loc(rig, root, right * lat + Vector((0.0, 0.0, bob)))
            add_rot(rig, root, right, math.sin(tau * 2.0) * 0.032)
            add_rot(rig, root, fwd, math.sin(tau) * 0.040)

            for i, b in enumerate(g["spine"]):
                add_rot(rig, b, up, math.sin(tau - i * 0.5) * 0.045)
                add_rot(rig, b, right, -math.sin(tau * 2.0) * 0.018)
            for i, b in enumerate(g["head"]):
                # Predator head stabilization during walk
                add_rot(rig, b, right, -math.sin(tau * 2.0) * 0.035 if i == 0 else 0.0)
                add_rot(rig, b, up, -math.sin(tau) * 0.045 if i == 0 else 0.0)
            for i, b in enumerate(g["tail"]):
                add_rot(rig, b, up, math.sin(tau - i * 0.45) * 0.14)
                add_rot(rig, b, right, math.cos(tau * 2.0 - i * 0.35) * 0.035)
            return [(root, True)] + mark(g["spine"] + g["head"] + g["tail"] + all_limb_bones)

        created.append(create_procedural_action(rig, "walk", 36, walk_pose))

    # 3. RUN (20 frames @ 30fps = 0.67s dynamic feline rotary gallop/bound)
    if "run" not in existing_names:
        def run_pose(u):
            tau = math.tau * u
            # Paired bounding phase: front legs together (slightly offset), hind legs together (opposite)
            pose_front_leg_cycle(g["fl"], u + 0.00, stride_amp=0.56, lift_amp=0.68, stance_frac=0.45)
            pose_front_leg_cycle(g["fr"], u + 0.12, stride_amp=0.56, lift_amp=0.68, stance_frac=0.45)
            pose_hind_leg_cycle(g["hl"], u + 0.50, stride_amp=0.54, lift_amp=0.66, stance_frac=0.45)
            pose_hind_leg_cycle(g["hr"], u + 0.62, stride_amp=0.54, lift_amp=0.66, stance_frac=0.45)

            bound_z = math.sin(tau) * rest_height * 0.055
            root.location = world_delta_to_bone_loc(rig, root, Vector((0.0, 0.0, bound_z)))
            add_rot(rig, root, right, math.cos(tau) * 0.13)
            for i, b in enumerate(g["spine"]):
                add_rot(rig, b, right, -math.cos(tau - i * 0.25) * 0.075)
            for i, b in enumerate(g["head"]):
                add_rot(rig, b, right, -math.cos(tau) * 0.09 if i == 0 else 0.0)
            for i, b in enumerate(g["tail"]):
                add_rot(rig, b, right, -math.sin(tau - i * 0.3) * 0.09)
                add_rot(rig, b, up, math.sin(tau - i * 0.4) * 0.06)
            return [(root, True)] + mark(g["spine"] + g["head"] + g["tail"] + all_limb_bones)

        created.append(create_procedural_action(rig, "run", 20, run_pose))

    # 4. WINDUP (24 frames = 0.8s predator crouch & snarl prep)
    if "windup" not in existing_names:
        def windup_pose(u):
            w = smoothstep(0.0, 0.78, u)
            tremor = math.sin(u * math.tau * 3.0) * 0.015 * w
            root.location = world_delta_to_bone_loc(
                rig, root, (-fwd * rest_height * 0.14 + Vector((0.0, 0.0, -rest_height * 0.12))) * w
            )
            add_rot(rig, root, right, -0.14 * w + tremor)
            for i, b in enumerate(g["spine"]):
                add_rot(rig, b, right, (0.08 if i < 2 else -0.06) * w)
            for i, b in enumerate(g["head"]):
                add_rot(rig, b, right, (0.28 if i == 0 else -0.08) * w)
            for leg in (g["fl"], g["fr"]):
                add_rot(rig, leg["upper"], right, -0.28 * w)
                add_rot(rig, leg["lower"], right, 0.48 * w)
                add_rot(rig, leg["paw"], right, -0.18 * w)
            for leg in (g["hl"], g["hr"]):
                add_rot(rig, leg["thigh"], right, 0.30 * w)
                add_rot(rig, leg["shin"], right, -0.45 * w)
                add_rot(rig, leg["hock"], right, 0.25 * w)
            for i, b in enumerate(g["tail"]):
                add_rot(rig, b, right, -0.10 * w)
                add_rot(rig, b, up, math.sin(u * math.tau * 2.0 - i * 0.4) * 0.16 * w)
            return [(root, True)] + mark(g["spine"] + g["head"] + g["tail"] + all_limb_bones)

        created.append(create_procedural_action(rig, "windup", 24, windup_pose))

    # 5. STRIKE (18 frames = 0.6s explosive pounce & double-claw slash)
    if "strike" not in existing_names:
        def strike_pose(u):
            leap = math.sin(min(1.0, u / 0.88) * math.pi)
            slash = smoothstep(0.12, 0.50, u) * (1.0 - smoothstep(0.58, 1.0, u))
            root.location = world_delta_to_bone_loc(
                rig, root, (fwd * rest_height * 0.24 + Vector((0.0, 0.0, rest_height * 0.14))) * leap
            )
            add_rot(rig, root, right, 0.30 * leap)
            for i, b in enumerate(g["spine"]):
                add_rot(rig, b, right, (0.09 if i < 2 else -0.07) * leap)
                add_rot(rig, b, up, 0.12 * slash)
            for i, b in enumerate(g["head"]):
                add_rot(rig, b, right, -0.18 * leap)
            # Front legs reach forward/high (+right) and swipe outward & down
            add_rot(rig, g["fl"]["upper"], right, 0.82 * leap - 0.30 * slash)
            add_rot(rig, g["fl"]["upper"], fwd, -0.22 * slash)
            add_rot(rig, g["fl"]["lower"], right, -0.35 * leap + 0.25 * slash)
            add_rot(rig, g["fr"]["upper"], right, 0.94 * leap - 0.16 * slash)
            add_rot(rig, g["fr"]["upper"], fwd, 0.22 * slash)
            add_rot(rig, g["fr"]["lower"], right, -0.35 * leap + 0.25 * slash)
            # Hind legs drive backward (-right) to launch the leap
            for leg in (g["hl"], g["hr"]):
                add_rot(rig, leg["thigh"], right, -0.45 * leap)
                add_rot(rig, leg["shin"], right, 0.22 * leap)
            for i, b in enumerate(g["tail"]):
                add_rot(rig, b, right, -0.12 * leap)
            return [(root, True)] + mark(g["spine"] + g["head"] + g["tail"] + all_limb_bones)

        created.append(create_procedural_action(rig, "strike", 18, strike_pose))

    # 6. STAGGER (24 frames = 0.8s dazed loop)
    if "stagger" not in existing_names:
        def stagger_pose(u):
            tau = math.tau * u
            sway = math.sin(tau)
            root.location = world_delta_to_bone_loc(
                rig, root, (-fwd * rest_height * 0.06 + Vector((0.0, 0.0, -rest_height * 0.05)))
            )
            add_rot(rig, root, fwd, sway * 0.12)
            for b in g["spine"]:
                add_rot(rig, b, right, -0.05)
                add_rot(rig, b, up, sway * 0.08)
            for i, b in enumerate(g["head"]):
                add_rot(rig, b, right, -0.26 if i == 0 else -0.08)
                add_rot(rig, b, up, -sway * 0.18 if i == 0 else 0.0)
            for b in g["tail"]:
                add_rot(rig, b, right, -0.10)
            return [(root, True)] + mark(g["spine"] + g["head"] + g["tail"])

        created.append(create_procedural_action(rig, "stagger", 24, stagger_pose))

    # 7. DEATH (27 frames = 0.9s collapse to side)
    if "death" not in existing_names:
        def death_pose(u):
            d = smoothstep(0.0, 0.88, u)
            root.location = world_delta_to_bone_loc(
                rig, root, Vector((0.0, 0.0, -rest_height * 0.30 * d))
            )
            add_rot(rig, root, fwd, 1.38 * d)
            add_rot(rig, root, right, -0.10 * d)
            for b in g["spine"]:
                add_rot(rig, b, right, -0.04 * d)
            for i, b in enumerate(g["head"]):
                add_rot(rig, b, right, -0.22 * d if i == 0 else 0.0)
            for leg in (g["fl"], g["fr"]):
                add_rot(rig, leg["upper"], right, 0.25 * d)
            for leg in (g["hl"], g["hr"]):
                add_rot(rig, leg["thigh"], right, -0.25 * d)
            for b in g["tail"]:
                add_rot(rig, b, right, -0.08 * d)
            return [(root, True)] + mark(g["spine"] + g["head"] + g["tail"] + all_limb_bones)

        created.append(create_procedural_action(rig, "death", 27, death_pose))

    return created


def build(source: Path, output: Path, target_height: float, target_tris: int, max_tex: int, species: str, keep_tripo_walk: bool, resynthesize: bool):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.fps = FPS
    bpy.ops.import_scene.gltf(filepath=str(source))

    rig = next(obj for obj in bpy.context.scene.objects if obj.type == "ARMATURE")
    mesh = next(obj for obj in rig.children if obj.type == "MESH" and obj.name != "Icosphere")
    strip_aux_objects(rig, mesh)

    decimate_mesh(mesh, target_tris)
    resize_textures(max_tex)

    mins, maxs = measure_rest_mesh(rig, mesh)
    rest_height = max(0.01, maxs.z - mins.z)
    scale_factor = target_height / rest_height

    fwd = detect_forward_vector(rig, mins, maxs)
    fwd_angle = math.atan2(fwd.y, fwd.x)
    turn_z = (-math.pi / 2.0) - fwd_angle

    root_bone = find_root_bone(rig)
    rest_root_world = rig.matrix_world @ root_bone.bone.head_local
    rest_xy = Vector((rest_root_world.x, rest_root_world.y))

    if rig.animation_data is None:
        rig.animation_data_create()

    actions = []
    for act in sorted(list(bpy.data.actions), key=lambda a: a.name):
        cname = canonicalize_action_name(act.name)
        if resynthesize or (cname == "walk" and not keep_tripo_walk):
            bpy.data.actions.remove(act)
            continue
        act.name = cname
        make_clip_in_place(rig, act, root_bone, rest_xy)
        actions.append(act)

    existing_names = {a.name for a in actions}
    actions.extend(synthesize_quadruped_clips(rig, existing_names, fwd, rest_height))

    # Pack all actions into NLA tracks cleanly for glTF export.
    rig.animation_data.action = None
    for track in list(rig.animation_data.nla_tracks):
        rig.animation_data.nla_tracks.remove(track)

    for act in sorted(actions, key=lambda a: a.name):
        track = rig.animation_data.nla_tracks.new()
        track.name = act.name
        strip = track.strips.new(act.name, int(round(act.frame_range[0])), act)
        if act.slots:
            strip.action_slot = act.slots[0]

    reset_pose(rig)

    # Wrap armature in a clean root Empty that applies centering, facing, and uniform game scale.
    top = rig
    while top.parent is not None:
        top = top.parent
    if top.type == "EMPTY" and top.name.startswith("TripoBeast_"):
        wrapper = top
        wrapper.name = f"TripoBeast_{species}"
        if abs(scale_factor - 1.0) > 1e-3:
            wrapper.scale = tuple(c * scale_factor for c in wrapper.scale)
        if abs(turn_z) > 1e-3:
            wrapper.rotation_euler = (wrapper.rotation_euler.x, wrapper.rotation_euler.y, wrapper.rotation_euler.z + turn_z)
    else:
        wrapper = bpy.data.objects.new(f"TripoBeast_{species}", None)
        scene.collection.objects.link(wrapper)
        top.parent = wrapper
        cx = (mins.x + maxs.x) * 0.5
        cy = (mins.y + maxs.y) * 0.5
        top.location = Vector((-cx, -cy, -mins.z))
        wrapper.rotation_euler = (0.0, 0.0, turn_z)
        wrapper.scale = (scale_factor, scale_factor, scale_factor)

    mesh.name = f"Beast_{species}"
    wrapper["attribution"] = f"Spirit beast ({species}) mesh, PBR textures, and rig by Tripo Studio."

    scene.frame_set(0)
    bpy.context.view_layer.update()

    output.parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.export_scene.gltf(
        filepath=str(output),
        export_format="GLB",
        export_extras=True,
        export_animation_mode="NLA_TRACKS",
        export_force_sampling=True,
        export_optimize_animation_size=True,
        export_skins=True,
        export_image_format="JPEG",
        export_image_quality=85,
    )
    print(f"[prepare_tripo_beast] Exported {output} ({output.stat().st_size / (1024*1024):.2f} MB) with clips: {[a.name for a in actions]}")


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1:]
    parser = argparse.ArgumentParser()
    parser.add_argument("source", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--species", type=str, default="beast")
    parser.add_argument("--height", type=float, default=1.32)
    parser.add_argument("--target-tris", type=int, default=40000)
    parser.add_argument("--max-tex", type=int, default=1536)
    parser.add_argument("--keep-tripo-walk", action="store_true")
    parser.add_argument("--resynthesize", action="store_true")
    return parser.parse_args(argv)


if __name__ == "__main__":
    args = parse_args()
    build(args.source.resolve(), args.output.resolve(), args.height, args.target_tris, args.max_tex, args.species, args.keep_tripo_walk, args.resynthesize)
