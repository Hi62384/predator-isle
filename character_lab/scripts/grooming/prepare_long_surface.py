"""Approximate intrinsic long-hair color from the licensed authored brown-hair atlas.
Preserves original RGB strand detail and alpha; removes a bounded neutral highlight
component rather than painting invented strands or changing the hairstyle.
"""
from pathlib import Path
import json
import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter
A=Path(__file__).resolve().parents[2]/'assets/grooming'
original=np.asarray(Image.open(A/'long_texture.png').convert('RGBA'));a=original.astype(np.float32)/255
rgb=a[...,:3];alpha=a[...,3];lo=rgb.min(-1);chroma=rgb.max(-1)-lo
# Brown diffuse reference (.2235,.1608,.1059) separates neutral photographic light.
neutral=np.maximum(0,lo-chroma*(.1059/(.2235-.1059)))
removed=np.minimum(neutral*.72,lo*.72)
color=np.clip(rgb-removed[...,None],0,1)
output=np.uint8(np.concatenate([color,alpha[...,None]],-1)*255);output[...,3]=original[...,3]
Image.fromarray(output).save(A/'long_surface_color.png')
lum=color@np.array([.2126,.7152,.0722]);detail=lum-gaussian_filter(lum,1.4)
rough=np.clip(.95-detail*.65,.86,1.)
Image.fromarray(np.uint8(rough*255)).save(A/'long_surface_roughness.png')
(A/'LONG_SURFACE_PROVENANCE.json').write_text(json.dumps({'source':'long_texture.png; licensed CC0 MakeHuman authored long-hair atlas, see LONG_PROVENANCE.md','derived':'Original bounded neutral-highlight separation and source-strand roughness variation; no measured intrinsic/PBR claim','alpha':'Original coverage retained byte-for-byte','geometry':'Unchanged; no extra strands or triangles','limits':'Approximate brown-source decomposition; isotropic StandardMaterial rendering, not a multi-scattering hair BSDF'},indent=2))
