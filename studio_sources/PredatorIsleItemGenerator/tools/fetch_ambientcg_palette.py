#!/usr/bin/env python3
"""Install the curated CC0 texture palette locally. Never executes archive contents.

Run from any directory with Python 3 and Pillow. Only selected texture/HDR
maps are retained. Downloads are bounded, independently validated and hashed.
"""
import argparse
import concurrent.futures
import hashlib
import io
import json
import pathlib
import tempfile
import urllib.request
import zipfile

from PIL import Image

ROOT = pathlib.Path(__file__).resolve().parents[1] / "assets" / "materials" / "ambientcg"
LIMIT = 100 * 1024 * 1024
REQUIRED = ("Color", "NormalGL", "Roughness")
FORMAT = "2K-JPG"

def target_name(asset, role):
    return f"{asset}_{FORMAT}_{role}.jpg"

def checked_image(data, rectangular=False):
    with Image.open(io.BytesIO(data)) as img:
        w, h = img.size
        # Older non-square source scans retain their aspect ratio in the 2K pack.
        size_ok = (w, h) == (2048, 2048)
        if rectangular:
            size_ok = 1792 <= max(w, h) <= 2304 and min(w, h) >= 256
        if img.format != "JPEG" or not size_ok:
            raise ValueError(f"Unexpected JPEG map dimensions: {w} x {h} ({img.format})")
        img.load()
        return img.copy()

def check_map_set(maps, rectangular=False):
    sizes = set()
    for data in maps.values():
        with checked_image(data, rectangular) as im:
            sizes.add(im.size)
    if len(sizes) != 1:
        raise ValueError(f"PBR maps must have identical dimensions, got {sorted(sizes)}")
    return next(iter(sizes))

def rotate_map(data, role, rectangular=False):
    im = checked_image(data, rectangular).convert("RGB").transpose(Image.Transpose.ROTATE_90)
    if role == "NormalGL":
        r, g, b = im.split()
        im = Image.merge("RGB", (g.point(lambda x: 255-x), r, b))
    out = io.BytesIO()
    im.save(out, format="JPEG", quality=98, subsampling=0)
    return out.getvalue()

def download(archive, dest):
    request = urllib.request.Request("https://ambientcg.com/get?file=" + archive,
                                    headers={"User-Agent": "PredatorIsle-AssetInstaller/1.0"})
    with urllib.request.urlopen(request, timeout=75) as response, open(dest, "wb") as out:
        total = 0
        while chunk := response.read(256 * 1024):
            total += len(chunk)
            if total > LIMIT:
                raise ValueError("Archive exceeded bounded download size")
            out.write(chunk)

def member(archive, suffix, optional=False):
    matches = [i for i in archive.infolist() if not i.is_dir()
               and pathlib.PurePosixPath(i.filename).name.lower().endswith(suffix.lower())]
    if optional and not matches:
        return None
    if len(matches) != 1 or matches[0].file_size > LIMIT:
        raise ValueError(f"Missing, ambiguous or oversized archive member: {suffix}")
    return archive.read(matches[0])

def install_surface(asset, spec, verify_only=False):
    folder = ROOT / asset
    roles = list(REQUIRED) + (["Metalness"] if spec.get("metal") else [])
    required = [folder / target_name(asset, role) for role in REQUIRED]
    rectangular = bool(spec.get("rectangular"))
    if all(p.is_file() for p in required):
        optional = folder / target_name(asset, "Metalness")
        paths = required + ([optional] if optional.is_file() else [])
        maps = {p.name: p.read_bytes() for p in paths}
        size = check_map_set(maps, rectangular)
        return {"asset": asset, "status": "existing", "dimensions": list(size),
                "files": {name: hashlib.sha256(data).hexdigest()
                          for name, data in maps.items()}}
    if verify_only:
        raise FileNotFoundError(f"{asset}: incomplete local map set")
    with tempfile.TemporaryDirectory() as tmp:
        path = pathlib.Path(tmp) / "source.zip"
        download(f"{asset}_{FORMAT}.zip", path)
        maps = {}
        with zipfile.ZipFile(path) as z:
            for role in roles:
                data = member(z, "_" + role + ".jpg", role == "Metalness")
                if data is None:
                    continue
                maps[target_name(asset, role)] = rotate_map(data, role, rectangular) if spec.get("rotate_ccw") else data
        size = check_map_set(maps, rectangular)
        folder.mkdir(parents=True, exist_ok=True)
        for name, data in maps.items():
            temporary = folder / (name + ".tmp")
            temporary.write_bytes(data)
            temporary.replace(folder / name)
        return {"asset": asset, "status": "installed", "dimensions": list(size),
                "archive_sha256": hashlib.sha256(path.read_bytes()).hexdigest(),
                "files": {name: hashlib.sha256(data).hexdigest() for name, data in maps.items()}}

def hdr_format(data):
    if data.startswith((b"#?RADIANCE", b"#?RGBE")):
        return ".hdr"
    if data.startswith(b"\x76\x2f\x31\x01"):
        return ".exr"
    raise ValueError("Invalid HDR/EXR panorama signature")

def select_panorama(archive):
    # ambientCG's current ZIP packaging can include OpenEXR, Radiance,
    # tonemapped previews and renderer-specific files. Never choose an LDR
    # preview or an explicitly clipped panorama.
    candidates = []
    for entry in archive.infolist():
        name = pathlib.PurePosixPath(entry.filename).name.lower()
        if entry.is_dir() or pathlib.PurePosixPath(name).suffix not in (".hdr", ".exr"):
            continue
        if "tonemapped" in name or "tone_mapped" in name or "tone-mapped" in name:
            continue
        if "clipped" in name and "unclipped" not in name:
            continue
        if "preview" in name or "thumbnail" in name:
            continue
        candidates.append(entry)
    preferred = [i for i in candidates if "unclipped" in pathlib.PurePosixPath(i.filename).name.lower()]
    selected = preferred or candidates
    # Equivalent encodings are permitted. Prefer Radiance for established
    # Godot import behavior; reject ambiguity within the chosen encoding.
    for ext in (".hdr", ".exr"):
        matching = [i for i in selected if i.filename.lower().endswith(ext)]
        if not matching:
            continue
        if len(matching) != 1 or matching[0].file_size > LIMIT:
            raise ValueError(f"Ambiguous or oversized {ext} panorama: {[i.filename for i in matching]}")
        entry = matching[0]
        data = archive.read(entry)
        if hdr_format(data) != ext:
            raise ValueError(f"HDR panorama extension/signature mismatch: {entry.filename}")
        return entry.filename, ext, data
    raise ValueError(f"No unique unclipped HDR/EXR panorama; archive entries: {[i.filename for i in archive.infolist()][:30]}")

def install_hdri(spec, verify_only=False):
    asset = spec["asset"]
    folder = ROOT / asset
    for ext in (".hdr", ".exr"):
        output = folder / ("Environment" + ext)
        if output.is_file():
            if output.stat().st_size > LIMIT:
                raise ValueError("Existing HDR panorama exceeds size limit")
            data = output.read_bytes()
            if hdr_format(data) != ext:
                raise ValueError("Invalid existing HDR panorama")
            return {"asset": asset, "status": "existing", "file": output.name,
                    "sha256": hashlib.sha256(data).hexdigest()}
    if verify_only:
        raise FileNotFoundError(f"{asset}: missing local HDRI")
    with tempfile.TemporaryDirectory() as tmp:
        path = pathlib.Path(tmp) / "source.zip"
        download(f"{asset}_{spec['format']}.zip", path)
        with zipfile.ZipFile(path) as z:
            original, ext, data = select_panorama(z)
        output = folder / ("Environment" + ext)
        folder.mkdir(parents=True, exist_ok=True)
        temp = output.with_suffix(".tmp")
        temp.write_bytes(data)
        temp.replace(output)
        return {"asset": asset, "status": "installed", "archive_member": original,
                "file": output.name, "sha256": hashlib.sha256(data).hexdigest()}

def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--verify-only", action="store_true")
    parser.add_argument("--allow-missing", action="store_true")
    args = parser.parse_args()
    spec = json.loads((ROOT / "palette.json").read_text())
    jobs = {}
    results = []
    with concurrent.futures.ThreadPoolExecutor(max_workers=3) as pool:
        for asset, options in spec["assets"].items():
            jobs[pool.submit(install_surface, asset, options, args.verify_only)] = asset
        jobs[pool.submit(install_hdri, spec["hdri"], args.verify_only)] = spec["hdri"]["asset"]
        for future in concurrent.futures.as_completed(jobs):
            try:
                result = future.result()
            except Exception as exc:
                result = {"asset": jobs[future], "status": "failed", "error": str(exc)}
            print(json.dumps(result), flush=True)
            results.append(result)
    results.sort(key=lambda r: r["asset"])
    (ROOT / "installation_report.json").write_text(json.dumps(results, indent=2) + "\n")
    return 0 if args.allow_missing or all(x["status"] != "failed" for x in results) else 1

if __name__ == "__main__":
    raise SystemExit(main())
