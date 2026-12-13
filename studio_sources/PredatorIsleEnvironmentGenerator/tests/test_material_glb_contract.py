"""Strict cross-tool JSON tokens and embedded normal-vector regression.

Run after MaterialSurfaceTests.gd. Unlike Godot's JSON parser, downstream glTF
importers may reject floating-point tokens for integer indices. Inspect actual
PNG pixels too: valid normal vectors require B=0.5+0.5*sqrt(1-RG_signed^2).
"""
import argparse
import io
import json
from pathlib import Path
import struct
import base64
from urllib.parse import unquote

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
parser = argparse.ArgumentParser()
parser.add_argument("path", nargs="?", default=str(ROOT / "reports/material_surfaces/uv_pbr_contract.glb"))
parser.add_argument("--skip-legacy-filename-source-check", action="store_true",
                    help="For broad assets, do not infer provenance from image basename; caller must compare actual live source texture hashes separately.")
args = parser.parse_args()
path = Path(args.path)
data = path.read_bytes()
document, binary = None, None
if path.suffix.lower() == ".glb":
    assert data[:4] == b"glTF" and struct.unpack_from("<I",data,4)[0] == 2
    assert struct.unpack_from("<I",data,8)[0] == len(data)
    cursor = 12
    while cursor < len(data):
        length, kind = struct.unpack_from("<II",data,cursor)
        payload = data[cursor+8:cursor+8+length]
        if kind == 0x4E4F534A: document = json.loads(payload)
        if kind == 0x004E4942: binary = payload
        cursor += length + 8
    assert document is not None and binary is not None
else:
    document = json.loads(data)
checks = []


def check(name, passed, detail=None):
    checks.append(dict(name=name,passed=bool(passed),detail=detail))


integer_fields = {"index","buffer","bufferView","byteOffset","byteLength","byteStride","target",
                  "count","componentType","mode","indices","material","mesh","sampler","source",
                  "texCoord","wrapS","wrapT","magFilter","minFilter","scene","camera","skin",
                  "skeleton","inverseBindMatrices","input","output"}


def strict_integer_tokens(value, pointer=""):
    if isinstance(value,dict):
        for key, child in value.items():
            location = pointer + "/" + key
            if key in integer_fields and isinstance(child,(int,float)):
                check("integer token "+location, type(child) is int, repr(child))
            if key == "attributes" and isinstance(child,dict):
                for semantic,index in child.items():
                    check("attribute accessor integer "+location+"/"+semantic,type(index) is int,repr(index))
            if key in {"nodes","children","joints"} and isinstance(child,list) and all(isinstance(n,(int,float)) for n in child):
                check("index array tokens "+location,all(type(n) is int for n in child),repr(child))
            strict_integer_tokens(child,location)
    elif isinstance(value,list):
        for index,child in enumerate(value): strict_integer_tokens(child,pointer+"/"+str(index))


strict_integer_tokens(document)


def pixels_for_image(index):
    image = document["images"][int(index)]
    if "uri" in image:
        uri = image["uri"]
        content = base64.b64decode(uri.split(",",1)[1]) if uri.startswith("data:") else (path.parent/unquote(uri)).read_bytes()
        return image,np.asarray(Image.open(io.BytesIO(content)))
    view = document["bufferViews"][int(image["bufferView"]) ]
    start, length = int(view.get("byteOffset",0)),int(view["byteLength"])
    buffer = binary
    if buffer is None:
        uri = document["buffers"][int(view.get("buffer",0))]["uri"]
        buffer = (path.parent/unquote(uri)).read_bytes()
    return image,np.asarray(Image.open(io.BytesIO(buffer[start:start+length])))


normal_sources = set()
for material in document.get("materials",[]):
    if "normalTexture" in material:
        index = int(material["normalTexture"]["index"])
        normal_sources.add(int(document["textures"][index]["source"]))
for source in normal_sources:
    image,pixels = pixels_for_image(source)
    name = image.get("name",str(source))
    signed = pixels[...,:3].astype(float) / 255 * 2 - 1
    norm = np.linalg.norm(signed,axis=-1)
    error = float(np.abs(norm-1).max())
    check(name+" embedded tangent normals remain normalized",error < .018,dict(max_length_error=error,min_length=float(norm.min())))
    expected_blue = .5 + .5 * np.sqrt(np.clip(1 - np.sum(signed[...,:2]**2,axis=-1),0,1))
    blue_error = float(np.abs(pixels[...,2].astype(float)/255-expected_blue).max())
    check(name+" blue channel is correctly encoded",blue_error <= 1.6/255,dict(max_blue_error=blue_error))

for index in range(len(document.get("images",[]))):
    image,pixels = pixels_for_image(index)
    name = image.get("name","")
    original = ROOT / "assets/material_surfaces" / (name+".png")
    if args.skip_legacy_filename_source_check or not original.exists(): continue
    source = np.asarray(Image.open(original))
    if name.endswith("_albedo"):
        check(name+" source pixels preserved in GLB",np.array_equal(source,pixels[...,:3]))
    elif name.endswith("_roughness"):
        check(name+" source red packed into glTF green",np.array_equal(source,pixels[...,1]))
    elif name.endswith("_normal"):
        check(name+" normal red/green channels preserved",np.array_equal(source[...,:2],pixels[...,:2]))
        if image.get("extras",{}).get("pi_normal_encoding") == "tangent_xyz_unit_v1":
            error = float(np.abs(source.astype(float)-pixels[...,:3].astype(float)).max())
            check(name+" original normal RGB within one quantization unit",error <= 1,dict(max_byte_error=error))

report = dict(passed=all(item["passed"] for item in checks),checks=checks,path=str(path),
              scope="Strict integer JSON tokens and actual embedded PBR image bytes; not rendered appearance.")
report_path = path.parent / (path.stem+"_"+path.suffix.lstrip(".").lower()+"_strict_contract.json")
report_path.write_text(json.dumps(report,indent=2)+"\n")
print(f"STRICT_MATERIAL_GLB {len(checks)} checks, {sum(not item['passed'] for item in checks)} failures")
for item in checks:
    if not item["passed"]: print(item)
raise SystemExit(0 if report["passed"] else 1)
