"""Geometric serpentine / Chinese dragon skeletal animation synthesizer (python & dragon).

Orders spine/body/tail bones from head to tail tip and drives organic traveling
S-wave undulations, coiled windups, venomous lunges (python), and lightning
breath rears (dragon).
"""

import math
from mathutils import Vector

from anim_utils import (
    add_rot,
    create_procedural_action,
    find_root_bone,
    mark,
    smoothstep,
    world_delta_to_bone_loc,
    world_head,
)


def classify_serpentine_bones(rig, fwd: Vector, mins: Vector, maxs: Vector):
    up = Vector((0.0, 0.0, 1.0))
    right = fwd.cross(up).normalized()
    root = find_root_bone(rig)

    # Sort all non-root bones from front/highest (head) to rear/lowest (tail)
    others = [b for b in rig.pose.bones if b != root]
    others.sort(key=lambda b: -(world_head(rig, b).dot(fwd) + world_head(rig, b).z * 0.45))

    # Split into head (front ~20%), mid body (~45%), and tail (~35%)
    n = max(1, len(others))
    head_n = max(1, min(4, n // 5))
    body_n = max(1, (n - head_n) // 2)
    head = others[:head_n]
    body = others[head_n : head_n + body_n]
    tail = others[head_n + body_n :]

    print(f"[anim_serpentine] Classified bones: head={len(head)} body={len(body)} tail={len(tail)}")
    return {
        "root": root,
        "fwd": fwd,
        "right": right,
        "up": up,
        "ordered": others,
        "head": head,
        "body": body,
        "tail": tail,
    }


def synthesize_serpentine_clips(rig, existing_names: set, fwd: Vector, mins: Vector, maxs: Vector, species: str):
    rest_height = max(0.01, maxs.z - mins.z)
    g = classify_serpentine_bones(rig, fwd, mins, maxs)
    root = g["root"]
    right = g["right"]
    up = g["up"]
    is_dragon = species == "dragon"
    created = []
    ordered = g["ordered"]
    n = max(1, len(ordered))

    # 1. IDLE (sinuous S-sway; gentle levitation hover for dragon)
    if "idle" not in existing_names:
        def idle_pose(u):
            tau = math.tau * u
            hover = (rest_height * 0.14 + math.sin(tau) * rest_height * 0.06) if is_dragon else math.sin(tau) * rest_height * 0.015
            root.location = world_delta_to_bone_loc(rig, root, Vector((0.0, 0.0, hover)))
            add_rot(rig, root, up, math.sin(tau) * 0.06)
            for i, b in enumerate(ordered):
                frac = i / float(n)
                phase = tau - frac * math.tau * 1.2
                add_rot(rig, b, up, math.sin(phase) * (0.09 if is_dragon else 0.07))
                add_rot(rig, b, right, math.cos(phase) * (0.06 if is_dragon else 0.03))
            return [(root, True)] + mark(ordered)

        created.append(create_procedural_action(rig, "idle", 72, idle_pose))

    # 2. WALK (slither / aerial swimming undulation)
    if "walk" not in existing_names:
        def walk_pose(u):
            tau = math.tau * u
            hover = (rest_height * 0.18 + math.sin(tau) * rest_height * 0.07) if is_dragon else 0.0
            lat = math.sin(tau) * rest_height * 0.05
            root.location = world_delta_to_bone_loc(rig, root, right * lat + Vector((0.0, 0.0, hover)))
            add_rot(rig, root, up, math.cos(tau) * 0.12)
            for i, b in enumerate(ordered):
                frac = i / float(n)
                phase = tau - frac * math.tau * 1.6
                add_rot(rig, b, up, math.sin(phase) * 0.16)
                add_rot(rig, b, right, math.cos(phase) * (0.09 if is_dragon else 0.03))
            return [(root, True)] + mark(ordered)

        created.append(create_procedural_action(rig, "walk", 32, walk_pose))

    # 3. RUN (fast whip slither / thunder glide)
    if "run" not in existing_names:
        def run_pose(u):
            tau = math.tau * u
            hover = (rest_height * 0.24 + math.sin(tau) * rest_height * 0.08) if is_dragon else 0.0
            lat = math.sin(tau) * rest_height * 0.07
            root.location = world_delta_to_bone_loc(rig, root, right * lat + Vector((0.0, 0.0, hover)))
            add_rot(rig, root, up, math.cos(tau) * 0.16)
            for i, b in enumerate(ordered):
                frac = i / float(n)
                phase = tau - frac * math.tau * 1.8
                add_rot(rig, b, up, math.sin(phase) * 0.20)
                add_rot(rig, b, right, math.cos(phase) * (0.12 if is_dragon else 0.04))
            return [(root, True)] + mark(ordered)

        created.append(create_procedural_action(rig, "run", 20, run_pose))

    # 4. WINDUP (coil back & rear head high)
    if "windup" not in existing_names:
        def windup_pose(u):
            w = smoothstep(0.0, 0.78, u)
            tremor = math.sin(u * math.tau * 3.0) * 0.02 * w
            z_off = rest_height * (0.28 if is_dragon else 0.10) * w
            root.location = world_delta_to_bone_loc(rig, root, -fwd * rest_height * 0.16 * w + Vector((0.0, 0.0, z_off)))
            add_rot(rig, root, right, 0.22 * w + tremor)
            for i, b in enumerate(g["head"]):
                add_rot(rig, b, right, (0.24 if is_dragon else 0.18) * w)
            for i, b in enumerate(g["body"]):
                add_rot(rig, b, up, (0.14 if i % 2 == 0 else -0.14) * w)
            return [(root, True)] + mark(ordered)

        created.append(create_procedural_action(rig, "windup", 24, windup_pose))

    # 5. STRIKE (python fang lunge / dragon thunder-breath surge forward)
    if "strike" not in existing_names:
        def strike_pose(u):
            lunge = math.sin(min(1.0, u / 0.85) * math.pi)
            root.location = world_delta_to_bone_loc(
                rig, root, fwd * rest_height * (0.26 if is_dragon else 0.34) * lunge + Vector((0.0, 0.0, rest_height * (0.18 if is_dragon else 0.04)))
            )
            add_rot(rig, root, right, -0.22 * lunge)
            for i, b in enumerate(g["head"]):
                add_rot(rig, b, right, (-0.18 if is_dragon else -0.26) * lunge)
            for i, b in enumerate(g["tail"]):
                add_rot(rig, b, up, math.sin(u * math.tau + i * 0.5) * 0.14 * lunge)
            return [(root, True)] + mark(ordered)

        created.append(create_procedural_action(rig, "strike", 18, strike_pose))

    # 6. STAGGER
    if "stagger" not in existing_names:
        def stagger_pose(u):
            tau = math.tau * u
            sway = math.sin(tau)
            root.location = world_delta_to_bone_loc(rig, root, -fwd * rest_height * 0.08)
            add_rot(rig, root, fwd, sway * 0.16)
            for b in g["head"]:
                add_rot(rig, b, right, -0.18)
                add_rot(rig, b, up, -sway * 0.16)
            return [(root, True)] + mark(ordered)

        created.append(create_procedural_action(rig, "stagger", 24, stagger_pose))

    # 7. DEATH
    if "death" not in existing_names:
        def death_pose(u):
            d = smoothstep(0.0, 0.88, u)
            root.location = world_delta_to_bone_loc(rig, root, Vector((0.0, 0.0, -rest_height * 0.32 * d)))
            add_rot(rig, root, fwd, 1.45 * d)
            for b in g["head"]:
                add_rot(rig, b, right, -0.25 * d)
            return [(root, True)] + mark(ordered)

        created.append(create_procedural_action(rig, "death", 27, death_pose))

    return created
