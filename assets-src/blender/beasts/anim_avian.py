"""Geometric avian / winged skeletal animation synthesizer (crane & bat).

Identifies left/right wing chains, standing legs, spine/neck/head, and tail
purely by 3D joint positions, generating wingbeats, standing/hovering idle,
wind-blade slashes (crane), diving swoops (bat), stagger, and death clips.
"""

import math
from mathutils import Vector

from anim_utils import (
    add_rot,
    create_procedural_action,
    find_root_bone,
    mark,
    smoothstep,
    walk_chain,
    world_delta_to_bone_loc,
    world_head,
    world_tail,
)


def classify_avian_bones(rig, fwd: Vector, mins: Vector, maxs: Vector):
    up = Vector((0.0, 0.0, 1.0))
    right = fwd.cross(up).normalized()
    root = find_root_bone(rig)
    center = (mins + maxs) * 0.5
    body_width = max(0.2, abs((maxs - mins).dot(right)))
    body_height = max(0.2, maxs.z - mins.z)
    ground_z = mins.z

    # Collect lateral limb roots branching off the torso
    seen_tips = {}
    for b in rig.pose.bones:
        if b == root or b.parent is None:
            continue
        ph = world_head(rig, b)
        lat = (ph - center).dot(right)
        parent_lat = (world_head(rig, b.parent) - center).dot(right)
        if abs(lat) < body_width * 0.06 or abs(parent_lat) >= abs(lat) * 0.85:
            continue
        chain = walk_chain(b)
        if len(chain) < 2:
            continue
        tip = chain[-1].name
        if tip in seen_tips and len(seen_tips[tip]) >= len(chain):
            continue
        seen_tips[tip] = chain

    wing_l = []
    wing_r = []
    leg_l = []
    leg_r = []

    for ch in seen_tips.values():
        h0 = world_head(rig, ch[0])
        t_end = world_tail(rig, ch[-1])
        lat_span = abs((t_end - h0).dot(right))
        vert_drop = h0.z - min(world_tail(rig, c).z for c in ch)
        is_right = (t_end - center).dot(right) > 0.0
        # Wings span laterally much further than legs, or sit high above ground
        if lat_span > vert_drop * 0.85 or min(world_tail(rig, c).z for c in ch) > ground_z + body_height * 0.30:
            if is_right:
                if len(ch) > len(wing_r):
                    wing_r = ch
            else:
                if len(ch) > len(wing_l):
                    wing_l = ch
        else:
            if is_right:
                if len(ch) > len(leg_r):
                    leg_r = ch
            else:
                if len(ch) > len(leg_l):
                    leg_l = ch

    limb_set = set(wing_l + wing_r + leg_l + leg_r)
    mid_bones = [
        b for b in rig.pose.bones
        if b != root and b not in limb_set and abs((world_head(rig, b) - center).dot(right)) < body_width * 0.22
    ]

    # Separate neck/head (forward/upper midline) from tail (rear midline)
    wing_z = (
        (world_head(rig, wing_l[0]).z + world_head(rig, wing_r[0]).z) * 0.5
        if (wing_l and wing_r)
        else ground_z + body_height * 0.55
    )
    head = sorted(
        [b for b in mid_bones if world_head(rig, b).dot(fwd) >= center.dot(fwd) - 0.02 and world_head(rig, b).z >= wing_z - body_height * 0.08],
        key=lambda b: world_head(rig, b).z + world_head(rig, b).dot(fwd),
    )
    head_set = set(head)
    tail = sorted(
        [b for b in mid_bones if b not in head_set and world_head(rig, b).dot(fwd) < center.dot(fwd) - 0.04],
        key=lambda b: -world_head(rig, b).dot(fwd),
    )
    tail_set = set(tail)
    spine = [b for b in mid_bones if b not in head_set and b not in tail_set]

    print(
        "[anim_avian] Detected chains:",
        f"WL={len(wing_l)} WR={len(wing_r)} LL={len(leg_l)} LR={len(leg_r)} Head={len(head)} Tail={len(tail)}",
    )
    return {
        "root": root,
        "fwd": fwd,
        "right": right,
        "up": up,
        "wing_l": wing_l,
        "wing_r": wing_r,
        "leg_l": leg_l,
        "leg_r": leg_r,
        "head": head,
        "spine": spine,
        "tail": tail,
    }


def synthesize_avian_clips(rig, existing_names: set, fwd: Vector, mins: Vector, maxs: Vector, species: str):
    rest_height = max(0.01, maxs.z - mins.z)
    g = classify_avian_bones(rig, fwd, mins, maxs)
    root = g["root"]
    right = g["right"]
    up = g["up"]
    is_bat = species == "bat"
    created = []

    all_bones = g["wing_l"] + g["wing_r"] + g["leg_l"] + g["leg_r"] + g["head"] + g["spine"] + g["tail"]

    def flap_wings(flap_rad: float, sweep_rad: float = 0.0, tip_lag: float = 0.0):
        # Right wing extends along +right: rolling around +fwd by +angle lifts tip UP!
        # Left wing extends along -right: rolling around +fwd by -angle lifts tip UP!
        for idx, b in enumerate(g["wing_r"]):
            w = 0.72 if idx == 0 else (0.55 if idx == 1 else 0.35)
            add_rot(rig, b, fwd, flap_rad * w + (tip_lag if idx >= 1 else 0.0))
            if idx == 0:
                add_rot(rig, b, up, -sweep_rad)
        for idx, b in enumerate(g["wing_l"]):
            w = 0.72 if idx == 0 else (0.55 if idx == 1 else 0.35)
            add_rot(rig, b, fwd, -flap_rad * w - (tip_lag if idx >= 1 else 0.0))
            if idx == 0:
                add_rot(rig, b, up, sweep_rad)

    def pose_biped_leg(chain, phase: float, stride: float, lift_amp: float):
        if not chain:
            return
        p = phase % 1.0
        if p < 0.58:
            t = p / 0.58
            swing = (1.0 - 2.0 * t) * stride
            knee = -0.06 * math.sin(t * math.pi)
        else:
            s = (p - 0.58) / 0.42
            swing = (-1.0 + 2.0 * smoothstep(0.0, 1.0, s)) * stride
            knee = -lift_amp * math.sin(s * math.pi)
        add_rot(rig, chain[0], right, swing)
        if len(chain) >= 2:
            add_rot(rig, chain[1], right, knee)
        if len(chain) >= 3:
            add_rot(rig, chain[2], right, -knee * 0.75)

    # 1. IDLE (hovering flap for bat, graceful breathing + subtle wing rustle for crane)
    if "idle" not in existing_names:
        def idle_pose(u):
            tau = math.tau * u
            if is_bat:
                flap = math.sin(tau * 2.0) * 0.58
                lag = math.cos(tau * 2.0) * 0.25
                bob = -math.cos(tau * 2.0) * rest_height * 0.09 + rest_height * 0.35
                root.location = world_delta_to_bone_loc(rig, root, Vector((0.0, 0.0, bob)))
                add_rot(rig, root, right, 0.14 + math.sin(tau * 2.0) * 0.08)
                flap_wings(flap, sweep_rad=0.10, tip_lag=lag)
            else:
                breath = math.sin(tau)
                root.location = world_delta_to_bone_loc(rig, root, Vector((0.0, 0.0, breath * rest_height * 0.014)))
                flap_wings(-0.22 + breath * 0.08, sweep_rad=-0.16)
                for i, b in enumerate(g["head"]):
                    add_rot(rig, b, right, breath * 0.04 * (1.0 if i == 0 else -0.5))
                    add_rot(rig, b, up, math.sin(tau + 0.5) * 0.08 if i == 0 else 0.0)
                for b in g["tail"]:
                    add_rot(rig, b, right, breath * 0.05)
            return [(root, True)] + mark(all_bones)

        created.append(create_procedural_action(rig, "idle", 48 if is_bat else 72, idle_pose))

    # 2. WALK (aerial flight flap for bat, elegant crane stride + wing balance)
    if "walk" not in existing_names:
        def walk_pose(u):
            tau = math.tau * u
            if is_bat:
                flap = math.sin(tau) * 0.72
                lag = math.cos(tau) * 0.32
                bob = -math.cos(tau) * rest_height * 0.11 + rest_height * 0.38
                root.location = world_delta_to_bone_loc(rig, root, Vector((0.0, 0.0, bob)))
                add_rot(rig, root, right, -0.18 + math.sin(tau) * 0.10)
                flap_wings(flap, sweep_rad=0.16 * math.cos(tau), tip_lag=lag)
            else:
                pose_biped_leg(g["leg_l"], u, stride=0.34, lift_amp=0.52)
                pose_biped_leg(g["leg_r"], u + 0.5, stride=0.34, lift_amp=0.52)
                bob = -math.cos(tau * 2.0) * rest_height * 0.025
                root.location = world_delta_to_bone_loc(rig, root, Vector((0.0, 0.0, bob)))
                add_rot(rig, root, fwd, math.sin(tau) * 0.04)
                flap_wings(-0.10 + math.sin(tau * 2.0) * 0.16, sweep_rad=-0.10)
                for i, b in enumerate(g["head"]):
                    add_rot(rig, b, right, -math.sin(tau * 2.0) * 0.06 if i == 0 else 0.04 * math.sin(tau * 2.0))
            return [(root, True)] + mark(all_bones)

        created.append(create_procedural_action(rig, "walk", 24 if is_bat else 36, walk_pose))

    # 3. RUN (full gliding / fast flapping dash)
    if "run" not in existing_names:
        def run_pose(u):
            tau = math.tau * u
            flap = math.sin(tau) * 0.80
            lag = math.cos(tau) * 0.35
            lift = rest_height * (0.42 if is_bat else 0.18) - math.cos(tau) * rest_height * 0.09
            root.location = world_delta_to_bone_loc(rig, root, Vector((0.0, 0.0, lift)))
            add_rot(rig, root, right, -0.22)
            flap_wings(flap, sweep_rad=0.20 * math.cos(tau), tip_lag=lag)
            if not is_bat:
                pose_biped_leg(g["leg_l"], u, stride=0.45, lift_amp=0.62)
                pose_biped_leg(g["leg_r"], u + 0.5, stride=0.45, lift_amp=0.62)
            return [(root, True)] + mark(all_bones)

        created.append(create_procedural_action(rig, "run", 20, run_pose))

    # 4. WINDUP (crane spreads wings wide & leans back; bat climbs higher before dive)
    if "windup" not in existing_names:
        def windup_pose(u):
            w = smoothstep(0.0, 0.78, u)
            if is_bat:
                flap = math.sin(u * math.tau * 2.5) * 0.45 * w
                root.location = world_delta_to_bone_loc(
                    rig, root, (-fwd * rest_height * 0.14 + Vector((0.0, 0.0, rest_height * (0.35 + 0.35 * w))))
                )
                add_rot(rig, root, right, 0.25 * w)
                flap_wings(0.42 * w + flap, sweep_rad=-0.25 * w)
            else:
                root.location = world_delta_to_bone_loc(
                    rig, root, (-fwd * rest_height * 0.12 + Vector((0.0, 0.0, rest_height * 0.05))) * w
                )
                add_rot(rig, root, right, 0.18 * w)
                flap_wings(0.55 * w, sweep_rad=-0.38 * w)
                for i, b in enumerate(g["head"]):
                    add_rot(rig, b, right, -0.18 * w if i == 0 else 0.08 * w)
            return [(root, True)] + mark(all_bones)

        created.append(create_procedural_action(rig, "windup", 24, windup_pose))

    # 5. STRIKE (crane violent forward wing-blade fan; bat low-altitude swoop dive!)
    if "strike" not in existing_names:
        def strike_pose(u):
            slash = math.sin(min(1.0, u / 0.85) * math.pi)
            if is_bat:
                root.location = world_delta_to_bone_loc(
                    rig, root, (fwd * rest_height * 0.36 + Vector((0.0, 0.0, rest_height * (0.35 - 0.24 * slash))))
                )
                add_rot(rig, root, right, -0.42 * slash)
                flap_wings(-0.45 * slash, sweep_rad=-0.45 * slash)
            else:
                root.location = world_delta_to_bone_loc(
                    rig, root, (fwd * rest_height * 0.22 - Vector((0.0, 0.0, rest_height * 0.06))) * slash
                )
                add_rot(rig, root, right, -0.30 * slash)
                flap_wings(-0.48 * slash, sweep_rad=0.68 * slash)
                for i, b in enumerate(g["head"]):
                    add_rot(rig, b, right, -0.14 * slash if i == 0 else 0.0)
            return [(root, True)] + mark(all_bones)

        created.append(create_procedural_action(rig, "strike", 18, strike_pose))

    # 6. STAGGER
    if "stagger" not in existing_names:
        def stagger_pose(u):
            tau = math.tau * u
            sway = math.sin(tau)
            base_z = rest_height * 0.22 if is_bat else 0.0
            root.location = world_delta_to_bone_loc(rig, root, Vector((0.0, 0.0, base_z - rest_height * 0.04)))
            add_rot(rig, root, fwd, sway * 0.18)
            flap_wings(-0.28 + sway * 0.16, sweep_rad=-0.10)
            return [(root, True)] + mark(all_bones)

        created.append(create_procedural_action(rig, "stagger", 24, stagger_pose))

    # 7. DEATH
    if "death" not in existing_names:
        def death_pose(u):
            d = smoothstep(0.0, 0.88, u)
            root.location = world_delta_to_bone_loc(rig, root, Vector((0.0, 0.0, -rest_height * 0.34 * d)))
            add_rot(rig, root, fwd, 1.42 * d)
            add_rot(rig, root, right, -0.20 * d)
            flap_wings(-0.55 * d, sweep_rad=-0.35 * d)
            return [(root, True)] + mark(all_bones)

        created.append(create_procedural_action(rig, "death", 27, death_pose))

    return created
