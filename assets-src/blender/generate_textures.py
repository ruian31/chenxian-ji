"""
Generates a compact, cohesive shared hand-painted stylized PBR texture library
(Albedo + Normal Map pairs, 512x512 PNG) for 《尘仙纪》.
Used identically by Blender 4.5 .glb exports and Godot 4.6 terrain/water materials.
"""

import math
import os
import random
from PIL import Image

OUT_DIR = "/home/ryan/workspace/chenxian-ji/src/ChenxianJi.Client/assets/textures"
os.makedirs(OUT_DIR, exist_ok=True)


def hash2(x: int, y: int, seed: int) -> float:
    n = (x * 374761393 + y * 668265263 + seed * 1442695041) & 0xFFFFFFFF
    n = ((n ^ (n >> 13)) * 1274126177) & 0xFFFFFFFF
    return ((n ^ (n >> 16)) & 0x7FFFFFFF) / 2147483647.0


def value_noise(fx: float, fy: float, period: int, seed: int) -> float:
    ix = int(math.floor(fx)) % period
    iy = int(math.floor(fy)) % period
    nx = (ix + 1) % period
    ny = (iy + 1) % period
    tx = fx - math.floor(fx)
    ty = fy - math.floor(fy)
    tx = tx * tx * (3.0 - 2.0 * tx)
    ty = ty * ty * (3.0 - 2.0 * ty)
    a = hash2(ix, iy, seed)
    b = hash2(nx, iy, seed)
    c = hash2(ix, ny, seed)
    d = hash2(nx, ny, seed)
    ab = a + (b - a) * tx
    cd = c + (d - c) * tx
    return ab + (cd - ab) * ty


def fbm(x: int, y: int, size: int, base_period: int, seed: int) -> float:
    total = 0.0
    amp = 0.55
    norm = 0.0
    p = base_period
    for o in range(4):
        total += value_noise(x * p / size, y * p / size, p, seed + o * 31) * amp
        norm += amp
        amp *= 0.5
        p *= 2
    return total / norm


def clamp_byte(v: float) -> int:
    return max(0, min(255, int(round(v * 255.0))))


def height_to_normal(height_grid, size: int, strength: float = 2.4) -> Image.Image:
    img = Image.new("RGB", (size, size))
    px = img.load()
    for y in range(size):
        ym = (y - 1) % size
        yp = (y + 1) % size
        for x in range(size):
            xm = (x - 1) % size
            xp = (x + 1) % size
            dx = (height_grid[y][xp] - height_grid[y][xm]) * strength
            dy = (height_grid[yp][x] - height_grid[ym][x]) * strength
            nx = -dx
            ny = -dy
            nz = 1.0
            inv = 1.0 / math.sqrt(nx * nx + ny * ny + nz * nz)
            px[x, y] = (
                clamp_byte((nx * inv) * 0.5 + 0.5),
                clamp_byte((ny * inv) * 0.5 + 0.5),
                clamp_byte((nz * inv) * 0.5 + 0.5),
            )
    return img


def save_pair(name: str, albedo: Image.Image, height_grid, strength: float = 2.2):
    size = albedo.size[0]
    albedo.save(os.path.join(OUT_DIR, f"{name}_albedo.png"), optimize=True)
    normal = height_to_normal(height_grid, size, strength)
    normal.save(os.path.join(OUT_DIR, f"{name}_normal.png"), optimize=True)
    print(f"Generated {name}_albedo.png + normal")


def gen_wood(name: str, col_dark, col_light, seed: int, planks: bool = True):
    size = 512
    img = Image.new("RGB", (size, size))
    px = img.load()
    h = [[0.5] * size for _ in range(size)]
    plank_h = 64
    for y in range(size):
        row = y // plank_h
        ly = y % plank_h
        row_shift = (row * 97) % size
        tone = 0.90 + hash2(row, 1, seed) * 0.20
        for x in range(size):
            # Elongated wood grain along X
            g1 = fbm(x, (y * 5) % size, size, 8, seed)
            ring = math.sin((y * 0.26 + g1 * 9.5)) * 0.5 + 0.5
            grain = g1 * 0.55 + ring * 0.45
            seam = False
            if planks:
                seam = (ly < 2) or (((x + row_shift) % 256) < 2)
            if seam:
                c = tuple(v * 0.42 for v in col_dark)
                hv = 0.12
            else:
                t = max(0.0, min(1.0, grain * tone))
                c = tuple(col_dark[i] + (col_light[i] - col_dark[i]) * t for i in range(3))
                hv = 0.45 + grain * 0.42
            px[x, y] = tuple(clamp_byte(v) for v in c)
            h[y][x] = hv
    save_pair(name, img, h, strength=2.6)


def gen_courtyard_stone():
    size = 512
    img = Image.new("RGB", (size, size))
    px = img.load()
    h = [[0.5] * size for _ in range(size)]
    cell = 64
    palette = [
        (0.75, 0.80, 0.76),
        (0.70, 0.76, 0.72),
        (0.79, 0.83, 0.79),
        (0.67, 0.74, 0.70),
        (0.73, 0.79, 0.75),
    ]
    for y in range(size):
        r = y // cell
        ly = y % cell
        off = (r % 2) * (cell // 2)
        for x in range(size):
            sx = (x + off) % size
            c = sx // cell
            lx = sx % cell
            n = fbm(x, y, size, 16, 101)
            base = palette[int(hash2(r, c, 77) * len(palette)) % len(palette)]
            if lx < 3 or ly < 3:
                col = (0.34, 0.41, 0.39)
                hv = 0.10
            else:
                edge = min(lx, cell - 1 - lx, ly, cell - 1 - ly)
                bevel = min(1.0, edge / 5.0)
                w = 0.90 + n * 0.18
                # Subtle moss hint near some seams
                moss = max(0.0, (1.0 - edge / 9.0) * (n - 0.52) * 1.4)
                col = (
                    base[0] * w * (1 - moss) + 0.34 * moss,
                    base[1] * w * (1 - moss) + 0.48 * moss,
                    base[2] * w * (1 - moss) + 0.34 * moss,
                )
                hv = 0.40 + bevel * 0.38 + n * 0.18
            px[x, y] = tuple(clamp_byte(v) for v in col)
            h[y][x] = hv
    save_pair("stone_courtyard", img, h, strength=3.4)


def gen_carved_stone():
    size = 512
    img = Image.new("RGB", (size, size))
    px = img.load()
    h = [[0.5] * size for _ in range(size)]
    for y in range(size):
        for x in range(size):
            n = fbm(x, y, size, 12, 202)
            speck = (hash2(x, y, 205) - 0.5) * 0.08
            v = 0.46 + n * 0.24 + speck
            # Warm celadon-grey carved granite
            col = (v * 0.94, v * 0.98, v * 0.96)
            px[x, y] = tuple(clamp_byte(c) for c in col)
            h[y][x] = max(0.0, min(1.0, n * 0.8 + speck))
    save_pair("stone_carved", img, h, strength=2.6)


def gen_plaster_wall():
    size = 512
    img = Image.new("RGB", (size, size))
    px = img.load()
    h = [[0.5] * size for _ in range(size)]
    for y in range(size):
        for x in range(size):
            n = fbm(x, y, size, 8, 303)
            fine = fbm(x, y, size, 32, 309)
            t = n * 0.65 + fine * 0.35
            # Warm aged lime plaster (#e5dfd0)
            col = (0.81 + t * 0.11, 0.78 + t * 0.10, 0.70 + t * 0.10)
            px[x, y] = tuple(clamp_byte(c) for c in col)
            h[y][x] = t
    save_pair("plaster_wall", img, h, strength=1.8)


def gen_glazed_tile(name: str, base_rgb, seed: int):
    size = 512
    img = Image.new("RGB", (size, size))
    px = img.load()
    h = [[0.5] * size for _ in range(size)]
    for y in range(size):
        band = (y % 64) < 4
        for x in range(size):
            n = fbm(x, y, size, 12, seed)
            rib = math.sin((x % 32) / 32.0 * math.pi)
            shade = (0.72 if band else 0.84 + rib * 0.22) * (0.88 + n * 0.24)
            col = tuple(min(1.0, base_rgb[i] * shade) for i in range(3))
            px[x, y] = tuple(clamp_byte(c) for c in col)
            h[y][x] = (0.15 if band else 0.35 + rib * 0.55) * 0.85 + n * 0.15
    save_pair(name, img, h, strength=3.2)


def gen_meadow_grass():
    size = 512
    img = Image.new("RGB", (size, size))
    px = img.load()
    h = [[0.5] * size for _ in range(size)]
    for y in range(size):
        for x in range(size):
            macro = fbm(x, y, size, 6, 501)
            blades = fbm(x, (y * 2) % size, size, 32, 509)
            t = macro * 0.62 + blades * 0.38
            # Painterly celadon-sage hillside grass
            dark = (0.29, 0.40, 0.30)
            light = (0.50, 0.59, 0.39)
            col = tuple(dark[i] + (light[i] - dark[i]) * t for i in range(3))
            px[x, y] = tuple(clamp_byte(c) for c in col)
            h[y][x] = blades * 0.75 + macro * 0.25
    save_pair("meadow_grass", img, h, strength=2.6)


def gen_earth_path():
    size = 512
    img = Image.new("RGB", (size, size))
    px = img.load()
    h = [[0.5] * size for _ in range(size)]
    for y in range(size):
        for x in range(size):
            macro = fbm(x, y, size, 8, 601)
            grit = fbm(x, y, size, 32, 607)
            pebble = 1.0 if hash2(x // 3, y // 3, 613) > 0.965 else 0.0
            t = macro * 0.65 + grit * 0.35
            dark = (0.50, 0.43, 0.33)
            light = (0.71, 0.63, 0.50)
            col = tuple(dark[i] + (light[i] - dark[i]) * t for i in range(3))
            if pebble > 0.5:
                col = tuple(min(1.0, c * 1.14) for c in col)
            px[x, y] = tuple(clamp_byte(c) for c in col)
            h[y][x] = grit * 0.65 + macro * 0.2 + pebble * 0.25
    save_pair("earth_path", img, h, strength=3.0)


def gen_soil_furrow():
    size = 512
    img = Image.new("RGB", (size, size))
    px = img.load()
    h = [[0.5] * size for _ in range(size)]
    for y in range(size):
        for x in range(size):
            ridge = math.sin((x % 64) / 64.0 * math.pi)
            n = fbm(x, y, size, 20, 701)
            t = ridge * 0.65 + n * 0.35
            dark = (0.24, 0.17, 0.12)
            light = (0.46, 0.33, 0.22)
            col = tuple(dark[i] + (light[i] - dark[i]) * t for i in range(3))
            px[x, y] = tuple(clamp_byte(c) for c in col)
            h[y][x] = ridge * 0.72 + n * 0.28
    save_pair("soil_furrow", img, h, strength=3.6)


if __name__ == "__main__":
    gen_wood("wood_timber", (0.36, 0.25, 0.16), (0.64, 0.49, 0.34), 11, planks=True)
    gen_wood("wood_crimson", (0.29, 0.11, 0.09), (0.52, 0.21, 0.15), 22, planks=False)
    gen_courtyard_stone()
    gen_carved_stone()
    gen_plaster_wall()
    gen_glazed_tile("roof_teal", (0.17, 0.38, 0.40), 401)
    gen_glazed_tile("roof_rust", (0.54, 0.30, 0.24), 409)
    gen_meadow_grass()
    gen_earth_path()
    gen_soil_furrow()
    print("All shared PBR textures ready in", OUT_DIR)
