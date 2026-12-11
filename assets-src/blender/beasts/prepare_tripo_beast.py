"""Prepare a rigged Tripo Studio beast GLB for ChenxianJi (Godot 4.6).

Cleans auxiliary bone-shape meshes, decimates high-poly meshes to game-ready
triangle counts while preserving UVs and skin weights, downscales oversized
textures, normalizes height and forward orientation (-Y in Blender / +Z in
Godot), synthesizes clean anatomically grounded animations by morphology, and
exports all clips as glTF NLA tracks.

Usage:
    blender --background --factory-startup --python \
        assets-src/blender/beasts/prepare_tripo_beast.py -- \
        source.glb output.glb --species boar --morphology quadruped --height 1.18
"""

import argparse
import math
import sys
from pathlib import Path

import bpy
from mathutils import Matrix, Vector

SCRIPT_DIR = str(Path(__file__).resolve().parent)
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

from anim_avian import synthesize_avian_clips
from anim_octopod import synthesize_octopod_clips
from anim_quadruped import detect_quadruped_forward, synthesize_quadruped_clips
from anim_serpentine import synthesize_serpentine_clips
from anim_utils import find_root_bone


FPS = 30
FACING_MAP = {
    "+x": Vector((1.0, 0.0, 0.0)),
    "-x": Vector((-1.0, 0.0, 0.0)),
    "+y": Vector((0.0, 1.0, 0.0)),
    "-y": Vector((0.0, -1.0, 0.0)),
}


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


def detect_forward(rig, mins: Vector, maxs: Vector, morphology: str, facing: str) -> Vector:
    if facing != "auto" and facing in FACING_MAP:
        return FACING_MAP[facing]
    if morphology == "octopod":
        size_x = maxs.x - mins.x
        size_y = maxs.y - mins.y
        return Vector((1.0, 0.0, 0.0)) if size_y >= size_x else Vector((0.0, -1.0, 0.0))
    return detect_quadruped_forward(rig, mins, maxs)


def build(
    source: Path,
    output: Path,
    species: str,
    morphology: str,
    target_height: float,
    target_tris: int,
    max_tex: int,
    facing: str,
):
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

    fwd = detect_forward(rig, mins, maxs, morphology, facing)
    fwd_angle = math.atan2(fwd.y, fwd.x)
    turn_z = (-math.pi / 2.0) - fwd_angle

    if rig.animation_data is None:
        rig.animation_data_create()

    # Clear Tripo's incomplete/buggy preset animations and synthesize complete clean clips.
    for act in list(bpy.data.actions):
        bpy.data.actions.remove(act)

    existing_names = set()
    if morphology == "octopod":
        actions = synthesize_octopod_clips(rig, existing_names, fwd, mins, maxs, species)
    elif morphology == "avian":
        actions = synthesize_avian_clips(rig, existing_names, fwd, mins, maxs, species)
    elif morphology == "serpentine":
        actions = synthesize_serpentine_clips(rig, existing_names, fwd, mins, maxs, species)
    else:
        actions = synthesize_quadruped_clips(rig, existing_names, fwd, mins, maxs, species)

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

    top = rig
    while top.parent is not None:
        top = top.parent
    if top.type == "EMPTY" and top.name.startswith("TripoBeast_"):
        wrapper = top
        wrapper.name = f"TripoBeast_{species}"
        if abs(scale_factor - 1.0) > 1e-3:
            wrapper.scale = tuple(c * scale_factor for c in wrapper.scale)
        if abs(turn_z) > 1e-3:
            eul = wrapper.rotation_quaternion.to_euler() if wrapper.rotation_mode == "QUATERNION" else wrapper.rotation_euler
            wrapper.rotation_mode = "XYZ"
            wrapper.rotation_euler = (eul.x, eul.y, eul.z + turn_z)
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
    parser.add_argument("--morphology", type=str, default="quadruped", choices=["quadruped", "octopod", "avian", "serpentine"])
    parser.add_argument("--height", type=float, default=1.32)
    parser.add_argument("--target-tris", type=int, default=32000)
    parser.add_argument("--max-tex", type=int, default=1536)
    parser.add_argument("--facing", type=str, default="auto", choices=["auto", "+x", "-x", "+y", "-y"])
    return parser.parse_args(argv)


if __name__ == "__main__":
    args = parse_args()
    build(
        args.source.resolve(),
        args.output.resolve(),
        args.species,
        args.morphology,
        args.height,
        args.target_tris,
        args.max_tex,
        args.facing,
    )
