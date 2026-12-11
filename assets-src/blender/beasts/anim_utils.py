"""Shared world-space skeletal animation helpers for Tripo beast rigs."""

import math
import bpy
from mathutils import Matrix, Quaternion, Vector


def smoothstep(edge0: float, edge1: float, x: float) -> float:
    t = max(0.0, min(1.0, (x - edge0) / max(1e-6, edge1 - edge0)))
    return t * t * (3.0 - 2.0 * t)


def find_root_bone(rig):
    for name in ("tripo::Root", "Root", "Hip", "Hips", "Pelvis"):
        if name in rig.pose.bones:
            return rig.pose.bones[name]
    for b in rig.pose.bones:
        if b.parent is None:
            return b
    return rig.pose.bones[0]


def world_head(rig, pbone) -> Vector:
    return rig.matrix_world @ pbone.bone.head_local


def world_tail(rig, pbone) -> Vector:
    return rig.matrix_world @ pbone.bone.tail_local


def walk_chain(pbone):
    """Follow the primary chain from a root limb bone down to its tip."""
    chain = [pbone]
    cur = pbone
    while cur.children:
        if len(cur.children) == 1:
            nxt = cur.children[0]
        else:
            # Prefer longest sub-chain, breaking ties by lowest Z (legs) or furthest distance
            nxt = max(cur.children, key=lambda c: (chain_depth(c), -c.bone.tail_local.z))
        chain.append(nxt)
        cur = nxt
    return chain


def chain_depth(pbone) -> int:
    if not pbone.children:
        return 1
    return 1 + max(chain_depth(c) for c in pbone.children)


def world_rot_to_bone_quat(rig, pbone, axis_world: Vector, angle_rad: float) -> Quaternion:
    if abs(angle_rad) < 1e-6 or axis_world.length < 1e-6:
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


def add_rot(rig, pbone, axis: Vector, angle: float):
    if pbone is None or abs(angle) < 1e-6:
        return
    q = world_rot_to_bone_quat(rig, pbone, axis, angle)
    pbone.rotation_quaternion = pbone.rotation_quaternion @ q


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


def mark(bones, include_loc: bool = False):
    return [(b, include_loc) for b in bones if b is not None]
