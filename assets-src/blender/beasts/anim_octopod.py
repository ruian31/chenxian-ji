"""Geometric octopod/arachnid skeletal animation synthesizer (crab & spider).

Classifies left/right walking leg chains and raised front pincer/fang arms
purely by 3D joint positions, generating alternating tripod/wave scuttling
walks, raised-claw windups, twin-claw slams, stagger, and death clips.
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


def classify_octopod_bones(rig, fwd: Vector, mins: Vector, maxs: Vector):
    up = Vector((0.0, 0.0, 1.0))
    right = fwd.cross(up).normalized()
    root = find_root_bone(rig)
    center = (mins + maxs) * 0.5
    body_width = max(0.15, abs((maxs - mins).dot(right)))
    body_height = max(0.15, maxs.z - mins.z)
    ground_z = mins.z

    left_legs = []
    right_legs = []
    left_claws = []
    right_claws = []

    # Collect limb roots branching outward laterally from midline/body bones
    seen_tips = {}
    for b in rig.pose.bones:
        if b == root or b.parent is None:
            continue
        ph = world_head(rig, b)
        lat = (ph - center).dot(right)
        parent_lat = (world_head(rig, b.parent) - center).dot(right)
        if abs(lat) < body_width * 0.10 or abs(parent_lat) >= abs(lat) * 0.85:
            continue
        chain = walk_chain(b)
        if len(chain) < 2:
            continue
        tip = chain[-1].name
        if tip in seen_tips and len(seen_tips[tip]) >= len(chain):
            continue
        seen_tips[tip] = chain

    for ch in seen_tips.values():
        h0 = world_head(rig, ch[0])
        t_end = world_tail(rig, ch[-1])
        lat = (h0 - center).dot(right)
        is_right = lat > 0.0
        # Raised claws/pedipalps rise well above the carapace midline; walking legs stay lower or descend
        is_raised_claw = max(world_tail(rig, c).z for c in ch) > ground_z + body_height * 0.62 and h0.z > ground_z + body_height * 0.42
        if is_raised_claw:
            (right_claws if is_right else left_claws).append(ch)
        else:
            (right_legs if is_right else left_legs).append(ch)

    # Sort walking legs front-to-back along fwd
    left_legs.sort(key=lambda ch: -world_head(rig, ch[0]).dot(fwd))
    right_legs.sort(key=lambda ch: -world_head(rig, ch[0]).dot(fwd))

    print(
        "[anim_octopod] Detected chains:",
        f"L_legs={len(left_legs)} R_legs={len(right_legs)}",
        f"L_claws={len(left_claws)} R_claws={len(right_claws)}",
    )

    return {
        "root": root,
        "fwd": fwd,
        "right": right,
        "up": up,
        "left_legs": left_legs,
        "right_legs": right_legs,
        "left_claws": left_claws,
        "right_claws": right_claws,
    }


def synthesize_octopod_clips(rig, existing_names: set, fwd: Vector, mins: Vector, maxs: Vector, species: str):
    rest_height = max(0.01, maxs.z - mins.z)
    g = classify_octopod_bones(rig, fwd, mins, maxs)
    root = g["root"]
    right = g["right"]
    up = g["up"]
    created = []

    all_bones = [
        b
        for group in (g["left_legs"], g["right_legs"], g["left_claws"], g["right_claws"])
        for ch in group
        for b in ch
    ]

    def scuttle_leg(chain, side_sign: float, phase: float, amp: float, lift_amp: float):
        p = phase % 1.0
        # Alternating stance (0..0.55) and lift-swing (0.55..1.0)
        if p < 0.55:
            t = p / 0.55
            yaw_sweep = (1.0 - 2.0 * t) * amp * side_sign
            lift = 0.0
        else:
            s = (p - 0.55) / 0.45
            yaw_sweep = (-1.0 + 2.0 * smoothstep(0.0, 1.0, s)) * amp * side_sign
            lift = math.sin(s * math.pi) * lift_amp

        # Root segment sweeps horizontally around `up` and lifts around `fwd`!
        add_rot(rig, chain[0], up, yaw_sweep)
        add_rot(rig, chain[0], fwd, -side_sign * lift)
        if len(chain) >= 2:
            add_rot(rig, chain[1], fwd, side_sign * lift * 0.65)

    def pose_claw(chain, side_sign: float, raise_rad: float, inward_rad: float, open_rad: float = 0.0):
        add_rot(rig, chain[0], right, raise_rad)
        add_rot(rig, chain[0], up, side_sign * inward_rad)
        if len(chain) >= 2:
            add_rot(rig, chain[1], right, raise_rad * 0.55)
            add_rot(rig, chain[1], fwd, -side_sign * open_rad)
        if len(chain) >= 3:
            add_rot(rig, chain[2], right, raise_rad * 0.30)

    # 1. IDLE (72 frames = 2.4s breathing + menacing pincer sway)
    if "idle" not in existing_names:
        def idle_pose(u):
            tau = math.tau * u
            breath = math.sin(tau)
            root.location = world_delta_to_bone_loc(rig, root, Vector((0.0, 0.0, breath * rest_height * 0.018)))
            add_rot(rig, root, right, breath * 0.03)
            add_rot(rig, root, fwd, math.sin(tau * 0.5) * 0.025)
            for ch in g["left_claws"]:
                pose_claw(ch, -1.0, 0.08 * breath, 0.06 * math.sin(tau + 0.5))
            for ch in g["right_claws"]:
                pose_claw(ch, 1.0, 0.08 * math.sin(tau + 0.8), 0.06 * math.sin(tau + 1.2))
            return [(root, True)] + mark(all_bones)

        created.append(create_procedural_action(rig, "idle", 72, idle_pose))

    # 2. WALK (28 frames = 0.93s alternating multi-leg scuttle)
    if "walk" not in existing_names:
        def walk_pose(u):
            tau = math.tau * u
            for i, ch in enumerate(g["left_legs"]):
                scuttle_leg(ch, -1.0, u + (0.0 if i % 2 == 0 else 0.5) + i * 0.06, amp=0.22, lift_amp=0.24)
            for i, ch in enumerate(g["right_legs"]):
                scuttle_leg(ch, 1.0, u + (0.5 if i % 2 == 0 else 0.0) + i * 0.06, amp=0.22, lift_amp=0.24)
            bob = abs(math.sin(tau)) * rest_height * 0.025
            root.location = world_delta_to_bone_loc(rig, root, Vector((0.0, 0.0, bob)))
            add_rot(rig, root, fwd, math.sin(tau) * 0.055)
            add_rot(rig, root, up, math.cos(tau) * 0.045)
            for ch in g["left_claws"]:
                pose_claw(ch, -1.0, 0.06 * math.sin(tau), 0.05)
            for ch in g["right_claws"]:
                pose_claw(ch, 1.0, -0.06 * math.sin(tau), 0.05)
            return [(root, True)] + mark(all_bones)

        created.append(create_procedural_action(rig, "walk", 28, walk_pose))

    # 3. RUN (18 frames = 0.6s rapid scuttle)
    if "run" not in existing_names:
        def run_pose(u):
            tau = math.tau * u
            for i, ch in enumerate(g["left_legs"]):
                scuttle_leg(ch, -1.0, u + (0.0 if i % 2 == 0 else 0.5), amp=0.32, lift_amp=0.34)
            for i, ch in enumerate(g["right_legs"]):
                scuttle_leg(ch, 1.0, u + (0.5 if i % 2 == 0 else 0.0), amp=0.32, lift_amp=0.34)
            root.location = world_delta_to_bone_loc(rig, root, Vector((0.0, 0.0, abs(math.sin(tau)) * rest_height * 0.035)))
            add_rot(rig, root, fwd, math.sin(tau) * 0.08)
            return [(root, True)] + mark(all_bones)

        created.append(create_procedural_action(rig, "run", 18, run_pose))

    # 4. WINDUP (24 frames = 0.8s rear carapace back & raise pincers/front legs high!)
    if "windup" not in existing_names:
        def windup_pose(u):
            w = smoothstep(0.0, 0.78, u)
            tremor = math.sin(u * math.tau * 3.0) * 0.02 * w
            root.location = world_delta_to_bone_loc(
                rig, root, (-fwd * rest_height * 0.10 + Vector((0.0, 0.0, rest_height * 0.09))) * w
            )
            add_rot(rig, root, right, 0.24 * w + tremor)
            for ch in g["left_claws"]:
                pose_claw(ch, -1.0, 0.42 * w, -0.28 * w, open_rad=0.22 * w)
            for ch in g["right_claws"]:
                pose_claw(ch, 1.0, 0.48 * w, -0.28 * w, open_rad=0.22 * w)
            # If spider has no separate raised claws, rear its front pair of legs!
            if not g["left_claws"] and g["left_legs"]:
                pose_claw(g["left_legs"][0], -1.0, 0.55 * w, -0.15 * w)
            if not g["right_claws"] and g["right_legs"]:
                pose_claw(g["right_legs"][0], 1.0, 0.55 * w, -0.15 * w)
            return [(root, True)] + mark(all_bones)

        created.append(create_procedural_action(rig, "windup", 24, windup_pose))

    # 5. STRIKE (18 frames = 0.6s twin-claw crushing slam forward!)
    if "strike" not in existing_names:
        def strike_pose(u):
            slam = math.sin(min(1.0, u / 0.85) * math.pi)
            snap = smoothstep(0.10, 0.45, u) * (1.0 - smoothstep(0.55, 1.0, u))
            root.location = world_delta_to_bone_loc(
                rig, root, (fwd * rest_height * 0.22 - Vector((0.0, 0.0, rest_height * 0.08))) * slam
            )
            add_rot(rig, root, right, -0.26 * slam)
            for ch in g["left_claws"]:
                pose_claw(ch, -1.0, -0.45 * slam, 0.46 * snap)
            for ch in g["right_claws"]:
                pose_claw(ch, 1.0, -0.52 * slam, 0.46 * snap)
            if not g["left_claws"] and g["left_legs"]:
                pose_claw(g["left_legs"][0], -1.0, -0.40 * slam, 0.35 * snap)
            if not g["right_claws"] and g["right_legs"]:
                pose_claw(g["right_legs"][0], 1.0, -0.40 * slam, 0.35 * snap)
            return [(root, True)] + mark(all_bones)

        created.append(create_procedural_action(rig, "strike", 18, strike_pose))

    # 6. STAGGER
    if "stagger" not in existing_names:
        def stagger_pose(u):
            tau = math.tau * u
            sway = math.sin(tau)
            root.location = world_delta_to_bone_loc(rig, root, -fwd * rest_height * 0.08)
            add_rot(rig, root, fwd, sway * 0.16)
            add_rot(rig, root, right, 0.14)
            return [(root, True)] + mark(all_bones)

        created.append(create_procedural_action(rig, "stagger", 24, stagger_pose))

    # 7. DEATH (flip onto back / curl legs inward)
    if "death" not in existing_names:
        def death_pose(u):
            d = smoothstep(0.0, 0.88, u)
            root.location = world_delta_to_bone_loc(rig, root, Vector((0.0, 0.0, rest_height * 0.12 * math.sin(d * math.pi) - rest_height * 0.18 * d)))
            add_rot(rig, root, right, -0.45 * d)
            add_rot(rig, root, fwd, 2.85 * d)
            for ch in g["left_legs"]:
                add_rot(rig, ch[0], fwd, 0.45 * d)
            for ch in g["right_legs"]:
                add_rot(rig, ch[0], fwd, -0.45 * d)
            return [(root, True)] + mark(all_bones)

        created.append(create_procedural_action(rig, "death", 27, death_pose))

    return created
