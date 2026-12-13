#!/usr/bin/env python3
"""Original, deterministic UV PBR surfaces; no photographs or external artwork.

Run with Python 3, NumPy and Pillow. Generation happens at authoring time, not
while the user changes a prop seed. All noises are periodic, and normal maps
are derived from an independent physical-relief field (not the albedo image).
The neutral albedos are intended to multiply the catalogue's material colors.
"""
from __future__ import annotations

import hashlib
import json
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parent
VERSION = "original-periodic-pbr-1.0"
TAU = np.pi * 2.0


def hashed(x, y, seed=0):
    """Stable coordinate hash without RNG state or non-periodic image noise."""
    with np.errstate(over="ignore"):
        h = np.asarray(x, dtype=np.uint32) * np.uint32(374761393)
        h = h + np.asarray(y, dtype=np.uint32) * np.uint32(668265263)
        h = h + np.uint32(seed * 374761 % 2**32)
        h = (h ^ (h >> 13)) * np.uint32(1274126177)
        h = h ^ (h >> 16)
    return h.astype(np.float64) / 4294967295.0


def noise(u, v, nx, ny=None, seed=0):
    ny = nx if ny is None else ny
    x, y = u * nx, v * ny
    ix, iy = np.floor(x).astype(np.int64), np.floor(y).astype(np.int64)
    fx, fy = x - ix, y - iy
    fx, fy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)
    a = hashed(ix % nx, iy % ny, seed)
    b = hashed((ix + 1) % nx, iy % ny, seed)
    c = hashed(ix % nx, (iy + 1) % ny, seed)
    d = hashed((ix + 1) % nx, (iy + 1) % ny, seed)
    return (a * (1 - fx) + b * fx) * (1 - fy) + (c * (1 - fx) + d * fx) * fy


def fbm(u, v, seed=1, nx=4, ny=None, octaves=5):
    ny = nx if ny is None else ny
    result = np.zeros_like(u)
    weight, total = 1.0, 0.0
    for octave in range(octaves):
        result += weight * noise(u, v, nx * 2**octave, ny * 2**octave, seed + octave * 13)
        total += weight
        weight *= 0.52
    return result / total


def cells(u, v, nx, ny=None, seed=0):
    """Periodic, jittered cellular aggregate; returns nearest edges and ID."""
    ny = nx if ny is None else ny
    x, y = u * nx, v * ny
    ix, iy = np.floor(x).astype(np.int64), np.floor(y).astype(np.int64)
    f1, f2 = np.full_like(u, 9.0), np.full_like(u, 9.0)
    identity = np.zeros_like(u)
    for oy in (-1, 0, 1):
        for ox in (-1, 0, 1):
            cx, cy = ix + ox, iy + oy
            jitter_x = 0.12 + 0.76 * hashed(cx % nx, cy % ny, seed + 1)
            jitter_y = 0.12 + 0.76 * hashed(cx % nx, cy % ny, seed + 2)
            distance = (x - cx - jitter_x) ** 2 + (y - cy - jitter_y) ** 2
            nearer = distance < f1
            f2 = np.where(nearer, f1, np.minimum(f2, distance))
            identity = np.where(nearer, hashed(cx % nx, cy % ny, seed + 3), identity)
            f1 = np.minimum(f1, distance)
    return np.sqrt(f1), np.sqrt(f2), identity


def smoothstep(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def rgb(value, red=0, green=0, blue=0):
    return np.stack([value + red, value + green, value + blue], axis=-1)


def bark(u, v):
    broad = fbm(u, v, 101, 4, 3)
    warp = noise(u, v, 6, 7, 43) - 0.5
    x = u + 0.021 * warp + 0.008 * np.sin(TAU * (2 * v + noise(u, v, 2, 2, 11)))
    x += (noise(u, v, 47, 39, 181) - 0.5) * 0.006
    y = v + (noise(u, v, 4, 3, 16) - 0.5) * 0.06 + (noise(u, v, 18, 29, 28) - 0.5) * 0.025
    f1, f2, identity = cells(x, y, 15, 3, 29)
    edge = f2 - f1
    plates = smoothstep(0.015, 0.25, edge)
    fissure = 1 - smoothstep(0.005, 0.075, edge)
    fiber = fbm(x, y, 91, 90, 5, 3)
    fine1, fine2, _ = cells(x, y, 43, 9, 52)
    splinter = (1 - smoothstep(0.005, 0.06, fine2 - fine1)) * plates
    flake = fbm(x, y, 64, 44, 29, 3)
    fine = noise(x, y, 197, 103, 67)
    height = 0.31 + plates * (0.27 + identity * 0.13) + fiber * 0.13 - splinter * 0.13
    height += (flake - 0.5) * 0.19 + (fine - 0.5) * 0.06
    shade = 0.72 + plates * 0.15 + (broad - 0.5) * 0.21 + (identity - 0.5) * 0.14
    shade += (fiber - 0.5) * 0.20 + (flake - 0.5) * 0.24 + (fine - 0.5) * 0.08 - fissure * 0.12 - splinter * 0.075
    lichen = smoothstep(0.64, 0.77, noise(u, v, 20, 18, 77)) * smoothstep(0.45, 0.66, broad)
    shade += lichen * 0.055
    return rgb(shade, 0.012 * broad, 0.004 * lichen, -0.012 * broad), height, np.clip(0.90 + fissure * 0.08 - plates * 0.045 + lichen * 0.04, 0, 1), 5.0


def stone(u, v, granite=False, ore=False):
    broad = fbm(u, v, 301, 3, octaves=6)
    warp_x = (noise(u, v, 4, 5, 41) - 0.5) * 0.045
    warp_y = (noise(u, v, 5, 4, 42) - 0.5) * 0.045
    x, y = u + warp_x, v + warp_y
    grain1, grain2, grain = cells(x, y, 67 if granite else 87, seed=33)
    micro = fbm(x, y, 77, 80, octaves=2)
    _, _, aggregate = cells(x, y, 24 if granite else 36, seed=110)
    fracture1, fracture2, fracture_id = cells(x, y, 8, 7, 312)
    fissure = 1 - smoothstep(0.001, 0.023, fracture2 - fracture1)
    fissure *= smoothstep(0.42, 0.64, noise(x, y, 10, 9, 35))
    pit = (1 - smoothstep(0.06, 0.14, grain1)) * smoothstep(0.62, 0.88, grain)
    mica = smoothstep(0.69, 0.9, grain) if granite else smoothstep(0.80, 0.96, grain)
    quartz = smoothstep(0.44, 0.67, aggregate) * (1 - smoothstep(0.71, 0.83, aggregate))
    shade = 0.86 + (broad - 0.5) * 0.34 + (grain - 0.5) * (0.24 if granite else 0.15)
    shade += (micro - 0.5) * 0.13 + quartz * 0.065 - mica * (0.22 if granite else 0.12) - fissure * 0.19 - pit * 0.08
    if ore:
        shade = 0.87 + (broad - 0.5) * 0.21 + (grain - 0.5) * 0.17 - fissure * 0.11
    iron_stain = smoothstep(0.57, 0.71, broad) * 0.033
    height = 0.48 + (broad - 0.5) * 0.21 + (micro - 0.5) * 0.17 + (grain - 0.5) * 0.075 - fissure * 0.15 - pit * 0.11
    rough = np.clip(0.92 + (micro - 0.5) * 0.1 - quartz * 0.10 - mica * 0.09 + fissure * 0.06, 0.67, 1)
    return rgb(shade, iron_stain, -iron_stain * 0.1, -iron_stain * 0.45), height, rough, 2.2 if not ore else 1.2


def sediment(u, v):
    broad = fbm(u, v, 54, 3, 4)
    warping = (fbm(u, v, 81, 3, 2) - 0.5) * 0.08
    y = v + warping
    fine_layer = noise(u, y, 3, 74, 31)
    layers = noise(u, y, 3, 20, 47)
    fine = fbm(u, v, 101, 96, octaves=2)
    f1, f2, _ = cells(u + warping * 0.25, v, 6, 5, 35)
    cracks = (1 - smoothstep(0.002, 0.027, f2 - f1)) * smoothstep(0.46, 0.67, broad)
    flake = smoothstep(0.63, 0.83, fine_layer) * smoothstep(0.40, 0.70, layers)
    shade = 0.86 + (layers - 0.5) * 0.19 + (fine_layer - 0.5) * 0.14 + (fine - 0.5) * 0.16 - cracks * 0.19 - flake * 0.05
    height = 0.48 + (layers - 0.5) * 0.15 + (fine_layer - 0.5) * 0.16 + (fine - 0.5) * 0.15 - cracks * 0.16
    return rgb(shade, 0.018 * layers, 0, -0.014 * layers), height, np.clip(0.91 + fine * 0.07 - flake * 0.07, 0, 1), 2.4


def calcite(u, v):
    broad = fbm(u, v, 809, 4, 3)
    x = u + (fbm(u, v, 55, 3, 6) - 0.5) * 0.16
    flow = noise(x, v, 53, 3, 32)
    micro = fbm(u, v, 18, 60, octaves=2)
    shade = 0.91 + (broad - 0.5) * 0.15 + (flow - 0.5) * 0.12 + (micro - 0.5) * 0.045
    return rgb(shade, 0.007, 0, -0.01), 0.5 + (flow - 0.5) * 0.16 + (micro - 0.5) * 0.07, 0.87 + broad * 0.09, 1.4


def wood(u, v):
    x = u + (noise(u, v, 3, 4, 61) - 0.5) * 0.035
    fibers = noise(x, v, 93, 4, 72)
    grain = noise(x, v, 20, 3, 51)
    micro = fbm(u, v, 111, 80, octaves=2)
    shade = 0.85 + (grain - 0.5) * 0.18 + (fibers - 0.5) * 0.19 + (micro - 0.5) * 0.045
    return rgb(shade, 0.015, 0, -0.015), 0.5 + (fibers - 0.5) * 0.12 + (grain - 0.5) * 0.09, 0.9 + micro * 0.06, 2.0


def rings(u, v):
    dx, dy = u - 0.51, v - 0.48
    angle = np.arctan2(dy, dx)
    radial = np.sqrt(dx * dx * 0.95 + dy * dy * 1.05)
    broad = fbm(u, v, 88, 5, octaves=4)
    warped = radial + (broad - 0.5) * 0.028 + np.sin(angle * 3 + radial * 4) * radial * 0.012
    latewood = (0.5 + 0.5 * np.sin(TAU * (warped * 43 + 0.055 * np.sin(warped * 81)))) ** 8
    fine = fbm(u, v, 41, 90, octaves=2)
    radial_split = np.exp(-((np.sin(angle * 3 + 0.21 + radial * 0.8)) / 0.018) ** 2) * smoothstep(0.15, 0.48, radial)
    shade = 0.91 - latewood * 0.18 + (fine - 0.5) * 0.12 + (broad - 0.5) * 0.08 - radial_split * 0.14
    return rgb(shade, 0.014, 0, -0.015), 0.55 - latewood * 0.05 - radial_split * 0.07 + (fine - 0.5) * 0.05, 0.91 + fine * 0.07, 1.3


def leaf(u, v, petal=False):
    lateral = u - 0.5
    broad = fbm(u, v, 71, 7, 9, 4)
    micro = fbm(u, v, 185, 45, 56, 2)
    midrib = 0.012 * np.sin(v * 8)
    vein = np.exp(-((lateral - midrib) / 0.009) ** 2)
    branches = np.zeros_like(u)
    for rank in range(1, 9):
        origin = rank / 10.0
        branch = origin + np.abs(lateral) * (0.39 + origin * 0.12) + lateral**2 * 0.18
        branches = np.maximum(branches, np.exp(-((v - branch) / 0.0052) ** 2) * 0.6)
    fine_veins = np.exp(-((np.sin((v - np.abs(lateral) * 0.35) * 170) / 0.13)) ** 2)
    fine_veins *= np.abs(lateral) * 0.12
    if petal:
        vein = np.exp(-(np.sin((lateral + lateral * v * 0.8) * 52) / 0.11) ** 2) * 0.33
        branches *= 0.12
    veins = np.maximum(vein, branches) + fine_veins
    edge = np.abs(lateral * 2)**5
    shade = 0.88 + (broad - 0.5) * 0.12 + (micro - 0.5) * 0.035 + veins * 0.075 + edge * 0.025
    height = 0.48 + veins * 0.13 + (micro - 0.5) * 0.025
    return rgb(shade, -0.008 * (1-edge), 0.006, -0.012 * (1-edge)), height, 0.90 + broad * 0.08 - veins * 0.07, 1.8


def organic(u, v):
    broad = fbm(u, v, 183, 4, 5)
    x, y = u + (broad - 0.5) * 0.07, v + (noise(u, v, 5, 4, 12) - 0.5) * 0.07
    f1, f2, _ = cells(x, y, 15, 12, 62)
    boundaries = (1 - smoothstep(0.005, 0.10, f2 - f1))
    fine = fbm(x, y, 391, 56, octaves=2)
    vessels = boundaries * smoothstep(0.48, 0.65, broad)
    shade = 0.91 + (broad - 0.5) * 0.14 + (fine - 0.5) * 0.04 - vessels * 0.055
    height = 0.51 + (broad - 0.5) * 0.07 + (fine - 0.5) * 0.025 + vessels * 0.045
    return rgb(shade, vessels * 0.012, -vessels * 0.008, -vessels * 0.008), height, 0.91 + broad * 0.065 - vessels * 0.035, 1.2


def porous(u, v):
    broad = fbm(u, v, 451, 5, 6)
    f1, _, identity = cells(u, v, 38, 34, 91)
    radius = 0.08 + identity * 0.15
    pore = (1 - smoothstep(radius * 0.45, radius, f1)) * smoothstep(0.22, 0.63, identity)
    lip = np.exp(-((f1 - radius) / 0.035)**2) * 0.04
    fine = fbm(u, v, 61, 75, octaves=2)
    shade = 0.89 + (broad - 0.5) * 0.20 + (fine - 0.5) * 0.09 - pore * 0.24 + lip
    height = 0.54 + (broad - 0.5) * 0.18 + (fine - 0.5) * 0.08 - pore * 0.23 + lip
    return rgb(shade, 0.004, 0, -0.006), height, np.clip(0.93 + pore * 0.07 + (fine - 0.5) * 0.06, 0, 1), 2.2


def fiber(u, v):
    broad = fbm(u, v, 178, 8, 3)
    x = u + (noise(u, v, 4, 5, 71) - 0.5) * 0.015
    strands = noise(x, v, 96, 6, 13)
    secondary = noise(x, v, 49, 14, 41)
    shade = 0.9 + (strands - 0.5) * 0.12 + (secondary - 0.5) * 0.07 + (broad - 0.5) * 0.07
    return rgb(shade), 0.5 + (strands - 0.5) * 0.10 + (secondary - 0.5) * 0.04, 0.9 + broad * 0.07, 1.9


def obsidian(u, v):
    broad = fbm(u, v, 154, 4, 4)
    micro = fbm(u, v, 89, 48, octaves=3)
    f1, f2, _ = cells(u + (broad - 0.5) * 0.08, v, 5, 7, 87)
    fracture = (1 - smoothstep(0.002, 0.018, f2 - f1)) * smoothstep(0.40, 0.69, broad)
    shade = 0.94 + (broad - 0.5) * 0.09 + (micro - 0.5) * 0.025 - fracture * 0.09
    return rgb(shade), 0.5 + (broad - 0.5) * 0.075 - fracture * 0.05, 0.81 + micro * 0.14 + fracture * 0.04, 0.7


def soil(u, v):
    broad = fbm(u, v, 964, 4, 5)
    fine = fbm(u, v, 513, 91, octaves=3)
    f1, f2, clump = cells(u, v, 43, 39, 56)
    gaps = 1 - smoothstep(0.006, 0.075, f2 - f1)
    grit = smoothstep(0.72, 0.92, clump) * smoothstep(0.1, 0.4, f1)
    shade = 0.86 + (broad - 0.5) * 0.21 + (fine - 0.5) * 0.25 + (clump - 0.5) * 0.12 - gaps * 0.055 + grit * 0.055
    height = 0.5 + (broad - 0.5) * 0.14 + (fine - 0.5) * 0.18 + (clump - 0.5) * 0.09 - gaps * 0.07 + grit * 0.04
    return rgb(shade, 0.008, 0, -0.008), height, np.clip(0.95 + (fine - 0.5) * 0.07, 0, 1), 2.2


def membrane(u, v):
    albedo, height, roughness, _ = organic(u, v)
    warp = (fbm(u, v, 801, 3, 5) - 0.5) * 0.07
    wrinkle = noise(u + warp, v, 71, 13, 84)
    albedo += (wrinkle - 0.5)[..., None] * 0.035
    height += (wrinkle - 0.5) * 0.065
    return albedo, height, roughness - 0.025, 1.4


SURFACES = {
    "bark": (512, bark), "stone": (512, stone),
    "granite": (512, lambda u, v: stone(u, v, granite=True)),
    "ore": (512, lambda u, v: stone(u, v, ore=True)),
    "sediment": (512, sediment), "calcite": (512, calcite),
    "wood": (256, wood), "rings": (512, rings),
    "leaf": (256, leaf), "petal": (256, lambda u, v: leaf(u, v, petal=True)),
    "organic": (256, organic), "porous": (256, porous),
    "fiber": (256, fiber), "obsidian": (256, obsidian),
    "soil": (512, soil), "membrane": (256, membrane),
}


def normal_map(height, strength, periodic=True):
    if periodic:
        dx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * 0.5
        dy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * 0.5
    else:
        dy, dx = np.gradient(height)
    # OpenGL/glTF tangent-space +Y normal; image rows increase downward.
    normal = np.stack([-dx * strength, dy * strength, np.ones_like(height)], axis=-1)
    normal /= np.linalg.norm(normal, axis=-1, keepdims=True)
    return normal * 0.5 + 0.5


def quantize(values):
    return np.rint(np.clip(values, 0, 1) * 255).astype(np.uint8)


def main():
    ROOT.mkdir(parents=True, exist_ok=True)
    records = []
    previews = []
    for name, (size, author) in SURFACES.items():
        v, u = np.mgrid[0:size, 0:size].astype(np.float64) / size
        albedo, height, roughness, strength = author(u, v)
        normal = normal_map(height, strength, name not in ("leaf", "petal", "rings"))
        maps = {"albedo": quantize(albedo), "normal": quantize(normal), "roughness": quantize(roughness)}
        files = {}
        for kind, pixels in maps.items():
            path = ROOT / f"{name}_{kind}.png"
            Image.fromarray(pixels).save(path, optimize=True)
            files[kind] = {"file": path.name, "sha256": hashlib.sha256(path.read_bytes()).hexdigest(), "bytes": path.stat().st_size}
        records.append({"surface": name, "size": size, "tileable": name not in ("leaf", "petal", "rings"), "maps": files})
        preview = Image.fromarray(maps["albedo"]).resize((192, 192))
        # Contact sheet includes a separate shaded relief preview, not a render.
        n = normal * 2 - 1
        light = np.array([-0.45, 0.4, 0.8]); light /= np.linalg.norm(light)
        lambert = np.clip(np.sum(n * light, axis=-1), 0, 1) * 0.65 + 0.35
        relief = Image.fromarray(quantize(albedo * lambert[..., None])).resize((192, 192))
        tile = Image.new("RGB", (384, 218), (25, 28, 31))
        tile.paste(preview, (0, 26)); tile.paste(relief, (192, 26))
        ImageDraw.Draw(tile).text((8, 7), f"{name} {size}px | albedo / relief preview", fill=(235, 235, 235))
        previews.append(tile)
        print(f"authored {name}: {size}px albedo / normal / roughness")
    manifest = {"version": VERSION, "provenance": "Original deterministic mathematical material art. No external photographs or texture inputs.", "color_space": {"albedo": "sRGB", "normal": "linear OpenGL +Y tangent space", "roughness": "linear relative multiplier, red channel"}, "surfaces": records}
    (ROOT / "surfaces.json").write_text(json.dumps(manifest, indent=2) + "\n")
    sheet = Image.new("RGB", (384 * 4, 218 * 4), (25, 28, 31))
    for i, preview in enumerate(previews): sheet.paste(preview, ((i % 4) * 384, (i // 4) * 218))
    report = ROOT.parents[1] / "reports" / "material_surfaces_contact_sheet.png"
    sheet.save(report)
    print(f"{len(records)} original material sets; {sum(p.stat().st_size for p in ROOT.glob('*.png')):,} compressed bytes")


if __name__ == "__main__":
    main()
