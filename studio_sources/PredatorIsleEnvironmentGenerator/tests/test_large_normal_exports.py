"""Verify1K/2K/4K actual exported PNG vectors against source reference bytes."""
from pathlib import Path
import io,json,struct
from urllib.parse import unquote
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
folder = ROOT / "reports/large_normal_exports"
manifest = json.loads((folder/"large_normal_export_tests.json").read_text())
checks = []
for record in manifest["records"]:
    path = ROOT / record["path"].removeprefix("res://")
    raw = path.read_bytes()
    binary = None
    if path.suffix == ".glb":
        size = struct.unpack_from("<I",raw,12)[0]
        document = json.loads(raw[20:20+size])
        binary = raw[28+size:]
    else: document = json.loads(raw)
    slot = document["materials"][0]["normalTexture"]
    texture = document["textures"][slot["index"]]
    image = document["images"][texture["source"]]
    if "uri" in image:
        content = (path.parent/unquote(image["uri"])).read_bytes()
    else:
        view = document["bufferViews"][image["bufferView"]]
        start = view.get("byteOffset",0)
        content = binary[start:start+view["byteLength"]]
    pixels = np.asarray(Image.open(io.BytesIO(content)))[...,:3]
    source_path = ROOT / record["source"].removeprefix("res://")
    source = np.asarray(Image.open(source_path))[...,:3]
    # Bound comparison memory to rows even for4K sources.
    max_error,max_norm_error,rg_exact = 0,0.0,True
    for begin in range(0,len(source),128):
        a,b = source[begin:begin+128],pixels[begin:begin+128]
        max_error = max(max_error,int(np.abs(a.astype(np.int16)-b.astype(np.int16)).max()))
        rg_exact = rg_exact and np.array_equal(a[...,:2],b[...,:2])
        signed = b.astype(np.float32)/255*2-1
        max_norm_error = max(max_norm_error,float(np.abs(np.linalg.norm(signed,axis=-1)-1).max()))
    checks.append({"path":str(path),"dimension":record["dimension"],"passed":max_error<=1 and rg_exact and max_norm_error<.014,"max_rgb_byte_error":max_error,"red_green_exact":rg_exact,"max_normal_length_error":max_norm_error})
report = {"passed":bool(checks) and all(c["passed"] for c in checks),"checks":checks,"scope":"Exact source red/green and complete normal RGB parity within one8-bit quantization unit in actual1K/2K/4K GLB/GLTF exports."}
(folder/"large_normal_pixel_parity.json").write_text(json.dumps(report,indent=2)+"\n")
print("LARGE_NORMAL_PIXELS",len(checks),"checks",sum(not c["passed"] for c in checks),"failures")
raise SystemExit(0 if report["passed"] else 1)
