"""Quick EEVEE-Next 4-pose visual verification renderer for a processed beast GLB.

Usage:
    blender --background --factory-startup --python \
        assets-src/blender/beasts/render_preview.py -- \
        src/ChenxianJi.Client/assets/models/beasts/elephant.glb /tmp/out_dir elephant
"""

import math
import os
import sys
from pathlib import Path

import bpy
from mathutils import Vector


def render(glb_path: Path, out_dir: Path, prefix: str):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=str(glb_path))
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE_NEXT"
    scene.render.resolution_x = 512
    scene.render.resolution_y = 384
    scene.render.image_settings.file_format = "PNG"

    world = bpy.data.worlds.new("W")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = (0.14, 0.16, 0.20, 1.0)
        bg.inputs[1].default_value = 1.0

    sun_d = bpy.data.lights.new("Sun", type="SUN")
    sun_d.energy = 3.2
    sun = bpy.data.objects.new("Sun", sun_d)
    scene.collection.objects.link(sun)
    sun.rotation_euler = (math.radians(50), math.radians(15), math.radians(-35))

    fill_d = bpy.data.lights.new("Fill", type="AREA")
    fill_d.energy = 140.0
    fill_d.size = 4.0
    fill = bpy.data.objects.new("Fill", fill_d)
    scene.collection.objects.link(fill)
    fill.location = (-3.0, -3.0, 2.5)

    # Measure world bounding box of the mesh for automatic framing
    mesh = next(o for o in scene.objects if o.type == "MESH" and o.name != "Icosphere")
    dg = bpy.context.evaluated_depsgraph_get()
    em = mesh.evaluated_get(dg)
    pts = [em.matrix_world @ v.co for v in em.data.vertices]
    mins = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    maxs = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    center = (mins + maxs) * 0.5
    radius = max(0.5, (maxs - mins).length * 0.55)

    cam_d = bpy.data.cameras.new("Cam")
    cam = bpy.data.objects.new("Cam", cam_d)
    scene.collection.objects.link(cam)
    scene.camera = cam
    # Front-right 3/4 view (beast faces -Y in Blender / +Z in Godot)
    cam.location = center + Vector((radius * 1.45, -radius * 1.65, radius * 0.62))
    cam.rotation_euler = (center - cam.location).to_track_quat("-Z", "Y").to_euler()

    rig = next(o for o in scene.objects if o.type == "ARMATURE")
    out_dir.mkdir(parents=True, exist_ok=True)
    for clip, frame in [("idle", 18), ("walk", 9), ("windup", 20), ("strike", 8)]:
        act = bpy.data.actions.get(clip)
        if not act:
            continue
        rig.animation_data.action = act
        if act.slots:
            rig.animation_data.action_slot = act.slots[0]
        scene.frame_set(frame)
        bpy.context.view_layer.update()
        scene.render.filepath = str(out_dir / f"{prefix}_{clip}.png")
        bpy.ops.render.render(write_still=True)
    print(f"[render_preview] Rendered {prefix} (bbox {tuple(round(v,2) for v in mins)} -> {tuple(round(v,2) for v in maxs)})")


if __name__ == "__main__":
    glb, out, pref = sys.argv[sys.argv.index("--") + 1:]
    render(Path(glb).resolve(), Path(out).resolve(), pref)
