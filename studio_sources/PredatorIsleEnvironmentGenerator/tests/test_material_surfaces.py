"""Fast offline integrity, deterministic bytes, and PBR map quality checks."""
import hashlib
import json
from pathlib import Path
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
ASSETS = ROOT / "assets/material_surfaces"
manifest = json.loads((ASSETS / "surfaces.json").read_text())
checks = []


def check(label, passed, detail=None):
    checks.append(dict(name=label, passed=bool(passed), detail=detail))


for surface in manifest["surfaces"]:
    name, size = surface["surface"], surface["size"]
    for kind, record in surface["maps"].items():
        path = ASSETS / record["file"]
        check(f"{name}/{kind} manifest SHA256", hashlib.sha256(path.read_bytes()).hexdigest() == record["sha256"])
        pixels = np.asarray(Image.open(path)).astype(float) / 255
        check(f"{name}/{kind} resolution", pixels.shape[:2] == (size, size))
        check(f"{name}/{kind} nonconstant", pixels.std() > .001)
        if kind == "normal":
            normal = pixels * 2 - 1
            error = np.max(np.abs(np.linalg.norm(normal, axis=-1) - 1))
            check(f"{name} normalized tangent normals", error < .014, float(error))
            check(f"{name} outward tangent hemisphere", np.min(normal[..., 2]) > .1)
        if kind == "roughness":
            check(f"{name} plausible roughness multiplier", pixels.min() >= .60 and pixels.max() <= 1, [float(pixels.min()),float(pixels.max())])
        if surface["tileable"]:
            seam_x = np.abs(pixels[:, 0] - pixels[:, -1]).mean()
            seam_y = np.abs(pixels[0] - pixels[-1]).mean()
            adjacent_x = np.abs(pixels[:, 1:] - pixels[:, :-1]).mean()
            adjacent_y = np.abs(pixels[1:] - pixels[:-1]).mean()
            check(f"{name}/{kind} periodic edge continuity", seam_x < adjacent_x * 4 + .007 and seam_y < adjacent_y * 4 + .007,
                  dict(seam_x=float(seam_x),seam_y=float(seam_y),adjacent_x=float(adjacent_x),adjacent_y=float(adjacent_y)))
check("finite original surface set", len(manifest["surfaces"]) == 16)
check("generated map budget below 8MiB", sum(p.stat().st_size for p in ASSETS.glob("*.png")) < 8 * 1024**2)
report = dict(passed=all(c["passed"] for c in checks), checks=checks,
              scope="Source PNG integrity, authored-map structure and seamless boundaries; not renderer acceptance")
(ROOT / "reports/material_surface_assets.json").write_text(json.dumps(report, indent=2) + "\n")
print(f"MATERIAL_ASSET_TESTS {len(checks)} checks, {sum(not c['passed'] for c in checks)} failures")
for item in checks:
    if not item["passed"]: print(item)
raise SystemExit(0 if report["passed"] else 1)
