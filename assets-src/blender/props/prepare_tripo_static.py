"""Prepare a static Tripo Studio H3.5 GLB as a drop-in replacement for ChenxianJi.

Measures the existing reference GLB's bounding box and ground offset so the new
Tripo building, tree, landmark, or prop matches its exact footprint/height and
pivot without breaking collisions or scene placement. Decimates high-poly meshes
while preserving UV seams, downscales textures, and exports clean glTF GLB.

Usage:
    blender --background --factory-startup --python \
        assets-src/blender/props/prepare_tripo_static.py -- \
        source.glb output.glb --reference existing.glb --target-tris 20000 --max-tex 1536
"""

import argparse
import math
import sys
from pathlib import Path

import bpy
from mathutils import Vector


def measure_scene_mesh_bounds():
    dg = bpy.context.evaluated_depsgraph_get()
    pts = []
    for obj in bpy.context.scene.objects:
        if obj.type != "MESH" or obj.name == "Icosphere":
            continue
        em = obj.evaluated_get(dg)
        pts.extend(em.matrix_world @ v.co for v in em.data.vertices)
    if not pts:
        raise RuntimeError("No mesh vertices found in scene.")
    mins = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    maxs = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    return mins, maxs


def measure_reference_glb(ref_path: Path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=str(ref_path))
    mins, maxs = measure_scene_mesh_bounds()
    print(
        f"[prepare_tripo_static] Reference {ref_path.name}: "
        f"min={tuple(round(v, 3) for v in mins)} max={tuple(round(v, 3) for v in maxs)} "
        f"size={tuple(round(maxs[i] - mins[i], 3) for i in range(3))}"
    )
    return mins, maxs


def decimate_all_meshes(target_tris: int):
    meshes = [o for o in bpy.context.scene.objects if o.type == "MESH" and o.name != "Icosphere"]
    total_polys = sum(len(o.data.polygons) for o in meshes)
    if target_tris <= 0 or total_polys <= target_tris:
        for o in meshes:
            for poly in o.data.polygons:
                poly.use_smooth = True
        return

    ratio = max(0.001, min(1.0, target_tris / float(total_polys)))
    print(f"[prepare_tripo_static] Decimating {len(meshes)} mesh(es): {total_polys} -> ~{target_tris} polys (ratio={ratio:.5f})")
    for obj in meshes:
        bpy.ops.object.select_all(action="DESELECT")
        obj.select_set(True)
        bpy.context.view_layer.objects.active = obj
        mod = obj.modifiers.new("GameDecimate", "DECIMATE")
        mod.decimate_type = "COLLAPSE"
        mod.ratio = ratio
        mod.delimit = {"UV"}
        mod.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier=mod.name)
        for poly in obj.data.polygons:
            poly.use_smooth = True
    after = sum(len(o.data.polygons) for o in meshes)
    print(f"[prepare_tripo_static] Decimated result: {after} polys")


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
        print(f"[prepare_tripo_static] Scaling texture {img.name}: {w}x{h} -> {nw}x{nh}")
        img.scale(nw, nh)
        img.pack()


def build(
    source: Path,
    output: Path,
    reference: Path | None,
    target_height: float | None,
    fit_mode: str,
    yaw_deg: float,
    target_tris: int,
    max_tex: int,
):
    ref_mins = ref_maxs = None
    if reference is not None and reference.exists():
        ref_mins, ref_maxs = measure_reference_glb(reference)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=str(source))

    for obj in list(bpy.context.scene.objects):
        if obj.name == "Icosphere" or obj.type not in ("MESH", "EMPTY"):
            bpy.data.objects.remove(obj, do_unlink=True)

    decimate_all_meshes(target_tris)
    resize_textures(max_tex)

    # Apply requested yaw first so horizontal footprint comparison matches final orientation
    roots = [o for o in bpy.context.scene.objects if o.parent is None]
    wrapper = bpy.data.objects.new(f"TripoStatic_{output.stem}", None)
    bpy.context.scene.collection.objects.link(wrapper)
    for r in roots:
        r.parent = wrapper

    if abs(yaw_deg) > 1e-3:
        wrapper.rotation_mode = "XYZ"
        wrapper.rotation_euler = (0.0, 0.0, math.radians(yaw_deg))
    bpy.context.view_layer.update()

    mins, maxs = measure_scene_mesh_bounds()
    src_size = maxs - mins

    if ref_mins is not None and ref_maxs is not None:
        ref_size = ref_maxs - ref_mins
        if fit_mode == "height":
            scale = ref_size.z / max(0.01, src_size.z)
        elif fit_mode == "footprint":
            sx = ref_size.x / max(0.01, src_size.x)
            sy = ref_size.y / max(0.01, src_size.y)
            scale = min(sx, sy)
        else:  # balanced: match max horizontal footprint without exceeding 1.25x reference height
            sx = ref_size.x / max(0.01, src_size.x)
            sy = ref_size.y / max(0.01, src_size.y)
            sz = ref_size.z / max(0.01, src_size.z)
            scale = min(max(sx, sy) * 0.96, sz * 1.18)
        target_cx = (ref_mins.x + ref_maxs.x) * 0.5
        target_cy = (ref_mins.y + ref_maxs.y) * 0.5
        target_min_z = ref_mins.z
    else:
        scale = (target_height / max(0.01, src_size.z)) if target_height else 1.0
        target_cx = 0.0
        target_cy = 0.0
        target_min_z = 0.0

    # Uniform scale + align XY center and ground Z to reference
    wrapper.scale = (scale, scale, scale)
    bpy.context.view_layer.update()
    s_mins, s_maxs = measure_scene_mesh_bounds()
    s_cx = (s_mins.x + s_maxs.x) * 0.5
    s_cy = (s_mins.y + s_maxs.y) * 0.5
    wrapper.location = Vector((target_cx - s_cx, target_cy - s_cy, target_min_z - s_mins.z))
    bpy.context.view_layer.update()

    final_mins, final_maxs = measure_scene_mesh_bounds()
    print(
        f"[prepare_tripo_static] Final {output.name}: "
        f"min={tuple(round(v, 3) for v in final_mins)} max={tuple(round(v, 3) for v in final_maxs)} "
        f"size={tuple(round(final_maxs[i] - final_mins[i], 3) for i in range(3))}"
    )

    wrapper["attribution"] = f"Static asset ({output.stem}) mesh and PBR textures by Tripo Studio (H3.5)."
    output.parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.export_scene.gltf(
        filepath=str(output),
        export_format="GLB",
        export_extras=True,
        export_animations=False,
        export_image_format="JPEG",
        export_image_quality=85,
    )
    print(f"[prepare_tripo_static] Exported {output} ({output.stat().st_size / (1024*1024):.2f} MB)")


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1:]
    parser = argparse.ArgumentParser()
    parser.add_argument("source", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--reference", type=Path, default=None)
    parser.add_argument("--height", type=float, default=None)
    parser.add_argument("--fit-mode", choices=["balanced", "height", "footprint"], default="balanced")
    parser.add_argument("--yaw-deg", type=float, default=0.0)
    parser.add_argument("--target-tris", type=int, default=20000)
    parser.add_argument("--max-tex", type=int, default=1536)
    return parser.parse_args(argv)


if __name__ == "__main__":
    args = parse_args()
    build(
        args.source.resolve(),
        args.output.resolve(),
        args.reference.resolve() if args.reference else None,
        args.height,
        args.fit_mode,
        args.yaw_deg,
        args.target_tris,
        args.max_tex,
    )
