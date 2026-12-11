"""Prepare an animated Tripo Studio character GLB for ChenxianJi (Godot 4.6).

Cleans auxiliary bone-shape meshes, normalizes height and forward orientation
(facing -Y in Blender / +Z in Godot), converts locomotion tracks to in-place
loops while preserving vertical bob and sway, and exports all animation clips
as glTF NLA tracks.

Usage:
    blender --background --factory-startup --python \
        assets-src/blender/characters/prepare_tripo_cultivator.py -- \
        source.glb output.glb
"""

import math
import sys
from pathlib import Path

import bpy
from mathutils import Matrix, Vector


FPS = 30
GAME_HEIGHT = 1.87
IN_PLACE_CLIPS = {"walk", "run", "swim"}


def strip_aux_objects(rig, mesh):
    keep = {rig, mesh}
    parent = rig.parent
    while parent is not None:
        keep.add(parent)
        parent = parent.parent
    for obj in list(bpy.context.scene.objects):
        if obj not in keep:
            bpy.data.objects.remove(obj, do_unlink=True)


def measure_rest_mesh(rig, mesh):
    if rig.animation_data:
        rig.animation_data.action = None
    for bone in rig.pose.bones:
        bone.matrix_basis = Matrix.Identity(4)
    bpy.context.view_layer.update()

    dg = bpy.context.evaluated_depsgraph_get()
    em = mesh.evaluated_get(dg)
    pts = [em.matrix_world @ v.co for v in em.data.vertices]
    mins = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    maxs = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    return mins, maxs


def find_hip_bone(rig):
    for name in ("Hip", "Hips", "mixamorig:Hips", "Pelvis"):
        if name in rig.pose.bones:
            return rig.pose.bones[name]
    return rig.pose.bones[0]


def get_hip_location_fcurves(action, hip_name):
    data_path = f'pose.bones["{hip_name}"].location'
    fcurves = {}
    for layer in action.layers:
        for strip in layer.strips:
            for cb in strip.channelbags:
                for fc in cb.fcurves:
                    if fc.data_path == data_path:
                        fcurves[fc.array_index] = fc
    return fcurves


def make_clip_in_place(rig, action, hip, rest_xy):
    rig.animation_data.action = action
    if action.slots:
        rig.animation_data.action_slot = action.slots[0]

    fcurves = get_hip_location_fcurves(action, hip.name)
    if len(fcurves) != 3:
        return

    all_times = sorted({kp.co.x for fc in fcurves.values() for kp in fc.keyframe_points})
    if len(all_times) < 2:
        return

    t_start, t_end = all_times[0], all_times[-1]
    span = max(1e-6, t_end - t_start)

    # Sample unmodified Hip world XY at start and end using exact float frame evaluation.
    def eval_hip_world_xy(frame_f):
        whole = int(math.floor(frame_f))
        bpy.context.scene.frame_set(whole, subframe=frame_f - whole)
        pos = rig.matrix_world @ hip.head
        return pos.x, pos.y

    x0, y0 = eval_hip_world_xy(t_start)
    x1, y1 = eval_hip_world_xy(t_end)

    hip_world_mat = (rig.matrix_world @ hip.bone.matrix_local).to_3x3()
    inv_hip_world = hip_world_mat.inverted()

    # Pre-sample unmodified local Hip location at every existing timestamp before mutating any curve.
    raw_locs = {
        t: Vector((fcurves[0].evaluate(t), fcurves[1].evaluate(t), fcurves[2].evaluate(t)))
        for t in all_times
    }

    # Replace keyframes cleanly at the exact timestamps so no stale fractional keyframes remain.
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
        new_loc = raw_locs[frame_f] + (inv_hip_world @ world_delta)
        for axis in range(3):
            kp = fcurves[axis].keyframe_points[idx]
            kp.co = (frame_f, new_loc[axis])
            kp.interpolation = "LINEAR"

    for fc in fcurves.values():
        fc.update()


def build(source: Path, output: Path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.fps = FPS
    bpy.ops.import_scene.gltf(filepath=str(source))

    rig = next(obj for obj in bpy.context.scene.objects if obj.type == "ARMATURE")
    mesh = next(obj for obj in rig.children if obj.type == "MESH" and obj.name != "Icosphere")
    strip_aux_objects(rig, mesh)

    mins, maxs = measure_rest_mesh(rig, mesh)
    rest_height = max(0.01, maxs.z - mins.z)
    scale_factor = GAME_HEIGHT / rest_height

    # Detect whether model faces +X (width spans Y > X) and needs -90 deg Z turn to face -Y (+Z in Godot).
    needs_turn = (maxs.y - mins.y) > (maxs.x - mins.x)

    hip = find_hip_bone(rig)
    rest_hip_world = rig.matrix_world @ hip.bone.head_local
    rest_xy = Vector((rest_hip_world.x, rest_hip_world.y))

    actions = sorted(list(bpy.data.actions), key=lambda a: a.name)
    if rig.animation_data is None:
        rig.animation_data_create()

    for act in actions:
        make_clip_in_place(rig, act, hip, rest_xy)

    # Clear active action and pack all actions cleanly into NLA tracks for glTF export.
    rig.animation_data.action = None
    for track in list(rig.animation_data.nla_tracks):
        rig.animation_data.nla_tracks.remove(track)

    for act in actions:
        track = rig.animation_data.nla_tracks.new()
        track.name = act.name
        strip = track.strips.new(act.name, int(round(act.frame_range[0])), act)
        if act.slots:
            strip.action_slot = act.slots[0]

    for bone in rig.pose.bones:
        bone.matrix_basis = Matrix.Identity(4)

    # Wrap armature in a clean root Empty that applies centering, facing, and uniform game scale.
    wrapper = bpy.data.objects.new("TripoCultivator", None)
    scene.collection.objects.link(wrapper)
    top = rig
    while top.parent is not None:
        top = top.parent
    top.parent = wrapper
    top.location = Vector((-rest_xy.x, -rest_xy.y, -mins.z))

    if needs_turn:
        wrapper.rotation_euler = (0.0, 0.0, -math.pi / 2.0)
    wrapper.scale = (scale_factor, scale_factor, scale_factor)

    mesh.name = "Cultivator"
    wrapper["attribution"] = (
        "Character mesh, PBR textures, rig, and animations (idle, walk, run, cast_a_spell, swim) "
        "by Tripo Studio (H3.5)."
    )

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
        export_image_format="AUTO",
    )


if __name__ == "__main__":
    source_file, output_file = map(Path, sys.argv[sys.argv.index("--") + 1:])
    build(source_file.resolve(), output_file.resolve())
