"""Build the East Creek livestock GLBs with Blender 4.5.

Run: blender --background --python assets-src/blender/animals/build_farm_animals.py
"""

from contextlib import contextmanager
from math import radians
from pathlib import Path

import bpy
from mathutils import Vector


OUTPUT = Path(__file__).resolve().parents[3] / "src/ChenxianJi.Client/assets/models/animals"


def material(name, color):
    result = bpy.data.materials.new(name)
    result.diffuse_color = (*color, 1)
    return result


def finish_part(obj, name, surface):
    obj.name = name
    obj.data.materials.append(surface)
    for face in obj.data.polygons:
        face.use_smooth = True
    return obj


def oval(name, center, radii, surface, tilt=0):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=14, ring_count=8, location=center)
    obj = bpy.context.object
    obj.scale = radii
    obj.rotation_euler.x = radians(tilt)
    return finish_part(obj, name, surface)


def tapered(name, start, end, radius, tip, surface):
    origin, target = Vector(start), Vector(end)
    delta = target - origin
    bpy.ops.mesh.primitive_cone_add(
        vertices=10, radius1=radius, radius2=tip, depth=delta.length, location=(origin + target) / 2
    )
    obj = bpy.context.object
    obj.rotation_euler = delta.to_track_quat("Z", "Y").to_euler()
    return finish_part(obj, name, surface)


def merge_meshes(name, meshes, pivot):
    bpy.ops.object.select_all(action="DESELECT")
    for mesh in meshes:
        mesh.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    if len(meshes) > 1:
        bpy.ops.object.join()
    obj = bpy.context.object
    obj.name = name
    bpy.context.scene.cursor.location = pivot
    bpy.ops.object.origin_set(type="ORIGIN_CURSOR")
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    return obj


@contextmanager
def joint(name, pivot):
    """Bake a group of meshes into one rigid part with its origin at the joint."""
    scene = bpy.context.scene
    existing = set(scene.objects)
    yield
    part = merge_meshes(name, [obj for obj in scene.objects if obj not in existing], pivot)
    part["articulated"] = True


def chicken():
    cream = material("Warm white feathers", (0.89, 0.79, 0.58))
    wing = material("Ochre wing feathers", (0.63, 0.39, 0.16))
    red = material("Crimson comb", (0.67, 0.07, 0.035))
    yellow = material("Yellow beak and feet", (0.83, 0.43, 0.07))
    black = material("Eyes", (0.025, 0.017, 0.011))
    oval("Body", (0, 0, 0.32), (0.19, 0.25, 0.19), cream, tilt=12)
    with joint("HeadPivot", (0, -0.073, 0.333)):
        oval("Neck", (0, -0.16, 0.44), (0.11, 0.11, 0.16), cream, tilt=12)
        oval("Head", (0, -0.205, 0.56), (0.101, 0.105, 0.103), cream)
        tapered("Beak", (0, -0.28, 0.55), (0, -0.388, 0.523), 0.049, 0.003, yellow)
        oval("Wattle", (0, -0.26, 0.481), (0.037, 0.035, 0.051), red)
        for y, height in [(-0.246, 0.042), (-0.205, 0.060), (-0.168, 0.046)]:
            oval("Comb", (0, y, 0.647), (0.023, 0.035, height), red)
        for side in (-1, 1):
            oval("Eye", (side * 0.088, -0.242, 0.579), (0.016, 0.015, 0.016), black)
    with joint("TailPivot", (0, 0.15, 0.38)):
        for side in (-1, 1):
            oval("Tail feather", (side * 0.07, 0.192, 0.445), (0.045, 0.078, 0.14), cream, tilt=-33)
    for side, label in [(-1, "Left"), (1, "Right")]:
        oval("Folded wing", (side * 0.137, 0.032, 0.333), (0.066, 0.158, 0.091), wing, tilt=12)
        hip = (side * 0.082, 0.005, 0.232)
        foot = (side * 0.082, -0.016, 0.022)
        with joint(f"Front{label}", hip):
            tapered("Leg", hip, foot, 0.019, 0.013, yellow)
            for toe in (-0.026, 0, 0.026):
                tapered("Toe", foot, (foot[0] + toe, -0.091, 0.012), 0.013, 0.005, yellow)


def ox():
    hide = material("Chestnut hide", (0.43, 0.19, 0.075))
    dark = material("Dark mane and hooves", (0.13, 0.066, 0.037))
    muzzle = material("Tan muzzle", (0.68, 0.43, 0.24))
    horn = material("Ivory horns", (0.83, 0.73, 0.52))
    black = material("Eyes and nostrils", (0.024, 0.017, 0.012))
    oval("Barrel", (0, 0.10, 1.05), (0.43, 0.80, 0.45), hide)
    oval("Shoulders", (0, -0.35, 1.19), (0.40, 0.44, 0.47), hide)
    with joint("HeadPivot", (0, -0.30, 1.07)):
        oval("Neck", (0, -0.58, 1.20), (0.29, 0.32, 0.43), dark, tilt=27)
        oval("Head", (0, -0.84, 1.22), (0.247, 0.31, 0.265), hide, tilt=-18)
        oval("Muzzle", (0, -1.06, 1.095), (0.214, 0.16, 0.134), muzzle)
        for side in (-1, 1):
            oval("Ear", (side * 0.28, -0.77, 1.36), (0.155, 0.081, 0.055), hide)
            oval("Eye", (side * 0.206, -0.959, 1.294), (0.037, 0.031, 0.026), black)
            oval("Nostril", (side * 0.112, -1.198, 1.125), (0.033, 0.013, 0.022), black)
            base = (side * 0.167, -0.77, 1.424)
            bend = (side * 0.316, -0.79, 1.535)
            tapered("Horn base", base, bend, 0.067, 0.047, horn)
            tapered("Horn tip", bend, (side * 0.405, -0.82, 1.71), 0.048, 0.005, horn)
    for side, label in [(-1, "Left"), (1, "Right")]:
        for y, row in [(-0.36, "Front"), (0.56, "Hind")]:
            x = side * 0.245
            hip = (x, y, 0.93)
            with joint(f"{row}{label}", hip):
                tapered("Leg", hip, (x, y, 0.18), 0.14, 0.076, hide)
                oval("Hoof", (x, y - 0.027, 0.103), (0.097, 0.111, 0.103), dark)
    with joint("TailPivot", (0, 0.76, 1.17)):
        tapered("Tail", (0, 0.76, 1.17), (0.08, 0.90, 0.54), 0.063, 0.035, hide)
        oval("Tail tuft", (0.08, 0.90, 0.51), (0.061, 0.057, 0.11), dark)


def pig():
    pink = material("Peach skin", (0.76, 0.44, 0.33))
    rose = material("Rose snout and ears", (0.64, 0.24, 0.19))
    dark = material("Eyes and hooves", (0.13, 0.071, 0.055))
    oval("Body", (0, 0.11, 0.49), (0.31, 0.49, 0.33), pink)
    with joint("HeadPivot", (0, -0.135, 0.495)):
        oval("Head", (0, -0.28, 0.455), (0.23, 0.255, 0.205), pink)
        oval("Snout", (0, -0.484, 0.418), (0.153, 0.116, 0.097), rose)
        for side in (-1, 1):
            oval("Ear", (side * 0.157, -0.23, 0.628), (0.082, 0.061, 0.134), rose, tilt=-24)
            oval("Eye", (side * 0.178, -0.394, 0.502), (0.027, 0.021, 0.024), dark)
            oval("Nostril", (side * 0.057, -0.586, 0.432), (0.022, 0.012, 0.025), dark)
    for side, label in [(-1, "Left"), (1, "Right")]:
        for y, row in [(-0.155, "Front"), (0.376, "Hind")]:
            x = side * 0.16
            hip = (x, y, 0.375)
            with joint(f"{row}{label}", hip):
                tapered("Leg", hip, (x, y, 0.06), 0.092, 0.051, pink)
                oval("Hoof", (x, y - 0.013, 0.049), (0.058, 0.067, 0.049), dark)
    tail = [(0, 0.513, 0.563), (0.08, 0.65, 0.61), (0.116, 0.68, 0.68),
            (0.051, 0.67, 0.715), (0.013, 0.62, 0.662), (0.064, 0.605, 0.634)]
    with joint("TailPivot", tail[0]):
        for start, end in zip(tail, tail[1:]):
            tapered("Curled tail", start, end, 0.023, 0.022, pink)


def export_animal(name, build):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    build()
    objects = list(bpy.context.scene.objects)
    body = merge_meshes(name.capitalize(), [obj for obj in objects if not obj.get("articulated")], (0, 0, 0))
    for part in (obj for obj in bpy.context.scene.objects if obj.get("articulated")):
        part.parent = body  # Body is at the world origin with identity rotation and scale.
    bpy.ops.export_scene.gltf(filepath=str(OUTPUT / f"{name}.glb"), export_format="GLB", export_animations=False)


if __name__ == "__main__":
    OUTPUT.mkdir(parents=True, exist_ok=True)
    for stem, builder in [("chicken", chicken), ("ox", ox), ("pig", pig)]:
        export_animal(stem, builder)
