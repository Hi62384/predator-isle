"""Derive a tileable cloud weather field from a CC0 sky photograph.
Preserve the existing procedural cloud type and curl channels. The red
channel provides only broad cloud occupancy, not baked sunlight or color;
the 3D density integration, day/night, wind and local light remain dynamic.
Requires numpy, Pillow and opencv-python-headless. Run from repo root.
"""
from pathlib import Path
from urllib.parse import urlparse
from io import BytesIO
import hashlib
import json
import urllib.request
import numpy as np
import cv2
from PIL import Image

ASSET = "kloofendal_48d_partly_cloudy_puresky"
API = f"https://api.polyhaven.com/files/{ASSET}"
OUT = Path("data/photographic-sky")
SOURCE = Path("assets/sky/cloud_weather_procedural.png")

def get(url, maximum):
    request = urllib.request.Request(url, headers={"User-Agent":"PredatorIsle/1.0 offline CC0 asset import"})
    with urllib.request.urlopen(request, timeout=90) as response:
        if urlparse(response.geturl()).hostname not in ("api.polyhaven.com","dl.polyhaven.org","cdn.polyhaven.com"):
            raise ValueError("Unexpected download origin")
        data = response.read(maximum+1)
    if len(data)>maximum: raise ValueError("Asset exceeds size limit")
    return data

def main():
    record = json.loads(get(API, 2_000_000))
    item = record["hdri"]["2k"]["hdr"]
    raw = get(item["url"], 24_000_000)
    digest = hashlib.md5(raw).hexdigest()
    if digest.lower()!=item["md5"].lower(): raise ValueError("HDRI checksum mismatch")
    img = cv2.imdecode(np.frombuffer(raw,np.uint8),cv2.IMREAD_UNCHANGED)
    if img is None or img.ndim!=3 or img.shape[1]!=img.shape[0]*2 or not np.isfinite(img).all():
        raise ValueError("Invalid HDR sky panorama")
    img = img[:,:,::-1].astype(np.float32)
    # Orthographic map on a nominal cloud-height plane. Avoid the ground,
    # then estimate cloud occupancy from the loss of blue-sky chromaticity.
    u=(np.arange(256,dtype=np.float32)+.5)/256
    x,z=np.meshgrid((u-.5)*16,(u-.5)*16)
    y=np.full_like(x,2.0)
    az=np.arctan2(x,z)
    elev=np.arctan2(y,np.hypot(x,z))
    sx=(az/(2*np.pi)+.5)*img.shape[1]-.5
    sy=(.5-elev/np.pi)*img.shape[0]-.5
    rgb=cv2.remap(img,sx,sy,cv2.INTER_LINEAR,borderMode=cv2.BORDER_WRAP)
    rgb=np.maximum(rgb,0)
    lum=rgb @ np.array([.2126,.7152,.0722],dtype=np.float32)
    blue=np.maximum(rgb[:,:,2],1e-5)
    chroma=(rgb[:,:,2]-rgb[:,:,0])/blue
    cloud=np.clip((.44-chroma)/.38,0,1)
    # Exclude the bright sun and its extreme HDR glare from density.
    limit=max(float(np.percentile(lum,98.5)),1e-5)
    cloud=np.where(lum>limit,np.clip((.44-chroma)/.38,0,.35),cloud)
    cloud=cv2.GaussianBlur(cloud.astype(np.float32),(0,0),.85)
    # Seamless wrap at world repeat edges; blend back to original weather
    # field along the border rather than mirroring obvious cloud shapes.
    edge=np.minimum(u,1-u)
    edge=np.clip(edge/.13,0,1)
    window=edge*edge*(3-2*edge)
    weight=np.outer(window,window)*.52
    weather=np.array(Image.open(SOURCE).convert("RGBA"))
    r=weather[:,:,0].astype(np.float32)/255
    photo=.21+.65*cloud
    combined=np.clip(r*(1-weight)+photo*weight,0,1)
    if np.std(combined)<.05: raise ValueError("Photographic weather has insufficient contrast")
    weather[:,:,0]=np.rint(combined*255).astype(np.uint8)
    OUT.mkdir(parents=True,exist_ok=True)
    Image.fromarray(weather).save(OUT/"cloud_weather_photo.png",optimize=True)
    # Review images are previews only. No photographs or second sun are
    # baked into the background or used for ambient-light calculations.
    preview=np.power(img/(1+img),1/2.2)
    preview=(np.clip(preview,0,1)*255).astype(np.uint8)
    Image.fromarray(preview).resize((1024,512)).save(OUT/"source_sky_reference.jpg",quality=90)
    Image.fromarray(np.rint(cloud*255).astype(np.uint8)).save(OUT/"photo_cloud_mask.png")
    (OUT/"source.json").write_text(json.dumps({"asset":ASSET,"license":"CC0","source":item["url"],"md5":digest,"asset_page":f"https://polyhaven.com/a/{ASSET}"},indent=2)+"\n")
    print("Photographic field prepared for visual review, not automatically applied.")

if __name__ == "__main__":
    main()
