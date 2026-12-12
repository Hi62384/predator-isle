"""Offline NASA lunar near-side albedo import. Requires Pillow and numpy.
Run from repository root. No network requests are made by the game.
"""
from pathlib import Path
from io import BytesIO
import hashlib
import urllib.request
import numpy as np
from PIL import Image

URL = "https://svs.gsfc.nasa.gov/vis/a000000/a004700/a004720/lroc_color_poles_1k.jpg"
SHA = "b246064f217f8d479df78c49c7c8595a8f5fbda008a72fd539978d2e121e0109"

def main():
    request = urllib.request.Request(URL, headers={"User-Agent": "PredatorIsle/1.0 offline asset import"})
    with urllib.request.urlopen(request, timeout=60) as response:
        data = response.read(4_000_001)
    if len(data) > 4_000_000 or hashlib.sha256(data).hexdigest() != SHA:
        raise ValueError("NASA source checksum mismatch; inspect and update explicitly.")
    source = np.asarray(Image.open(BytesIO(data)).convert("RGB"), dtype=np.float32)
    if source.shape[:2] != (512, 1024):
        raise ValueError(f"Unexpected lunar source dimensions: {source.shape}")
    # Map the 0-degree longitude / latitude near side onto an orthographic disc.
    # Preserve albedo contrast; do not bake illumination or a white halo.
    q = (np.arange(256, dtype=np.float32) + .5) / 128 - 1
    x, y = np.meshgrid(q, -q)
    r2 = x*x + y*y
    z = np.sqrt(np.maximum(0, 1-r2))
    longitude = np.arctan2(x, z)
    latitude = np.arcsin(np.clip(y, -1, 1))
    u = (longitude/(2*np.pi) + .5) * source.shape[1] - .5
    v = (.5-latitude/np.pi) * source.shape[0] - .5
    u0, v0 = np.floor(u).astype(int), np.floor(v).astype(int)
    fu, fv = (u-u0)[...,None], (v-v0)[...,None]
    u0 %= source.shape[1]
    u1 = (u0+1)%source.shape[1]
    v0 = np.clip(v0, 0, source.shape[0]-1)
    v1 = np.minimum(v0+1, source.shape[0]-1)
    sample = (source[v0,u0]*(1-fu)+source[v0,u1]*fu)*(1-fv)+(source[v1,u0]*(1-fu)+source[v1,u1]*fu)*fv
    gray = sample @ np.array([.2126,.7152,.0722])
    valid = r2<.97
    lo, hi = np.percentile(gray[valid], [1,99])
    if hi-lo<8: raise ValueError("Lunar source lacks albedo contrast")
    gray = np.clip((gray-lo)/(hi-lo)*145+75, 55, 235).astype(np.uint8)
    rgba = np.empty((256,256,4),dtype=np.uint8)
    rgba[:,:,:3]=gray[...,None]
    rgba[:,:,3]=255
    out = Path("assets/sky/moon_surface.png")
    Image.fromarray(rgba).save(out, optimize=True)
    print(f"Imported NASA WAC near-side albedo: {out}, SHA-256 {hashlib.sha256(out.read_bytes()).hexdigest()}")

if __name__ == "__main__":
    main()
