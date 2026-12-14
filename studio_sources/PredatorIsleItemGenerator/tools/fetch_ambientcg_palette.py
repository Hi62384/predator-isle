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

def checked_image(data):
    with Image.open(io.BytesIO(data)) as img:
        if img.format != "JPEG" or img.size != (2048, 2048):
            raise ValueError("Expected a 2048 x 2048 JPEG map")
        img.load()
        return img.copy()

def rotate_map(data, role):
    im = checked_image(data).convert("RGB").transpose(Image.Transpose.ROTATE_90)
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
    if all(p.is_file() for p in required):
        for p in required:
            checked_image(p.read_bytes())
        optional = folder / target_name(asset, "Metalness")
        if optional.is_file():
            checked_image(optional.read_bytes())
        return {"asset": asset, "status": "existing",
                "files": {p.name: hashlib.sha256(p.read_bytes()).hexdigest()
                          for p in required + ([optional] if optional.is_file() else [])}}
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
                checked_image(data)
                maps[target_name(asset, role)] = rotate_map(data, role) if spec.get("rotate_ccw") else data
        folder.mkdir(parents=True, exist_ok=True)
        for name, data in maps.items():
            temporary = folder / (name + ".tmp")
            temporary.write_bytes(data)
            temporary.replace(folder / name)
        return {"asset": asset, "status": "installed",
                "archive_sha256": hashlib.sha256(path.read_bytes()).hexdigest(),
                "files": {name: hashlib.sha256(data).hexdigest() for name, data in maps.items()}}

def install_hdri(spec, verify_only=False):
    asset = spec["asset"]
    folder = ROOT / asset
    output = folder / "Environment.hdr"
    if output.is_file():
        with output.open("rb") as stream:
            if not stream.read(16).startswith((b"#?RADIANCE", b"#?RGBE")):
                raise ValueError("Invalid existing HDR panorama")
        return {"asset": asset, "status": "existing"}
    if verify_only:
        raise FileNotFoundError(f"{asset}: missing local HDRI")
    with tempfile.TemporaryDirectory() as tmp:
        path = pathlib.Path(tmp) / "source.zip"
        download(f"{asset}_{spec['format']}.zip", path)
        with zipfile.ZipFile(path) as z:
            candidates = [i for i in z.infolist() if i.filename.lower().endswith(".hdr")
                          and "tonemapped" not in i.filename.lower()]
            preferred = [i for i in candidates if "unclipped" in i.filename.lower()]
            selected = preferred or candidates
            if len(selected) != 1 or selected[0].file_size > LIMIT:
                raise ValueError("No unique unclipped Radiance HDR file")
            data = z.read(selected[0])
        if not data.startswith((b"#?RADIANCE", b"#?RGBE")):
            raise ValueError("Invalid HDR panorama")
        folder.mkdir(parents=True, exist_ok=True)
        temp = output.with_suffix(".tmp")
        temp.write_bytes(data)
        temp.replace(output)
        return {"asset": asset, "status": "installed", "sha256": hashlib.sha256(data).hexdigest()}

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
