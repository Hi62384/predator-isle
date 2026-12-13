"""Original deterministic moss cushion color/cutout grain, no external source art.
Alpha is bounded above .5 so only the mesh's feathered contour is fragmented;
interior cushions stay solid. Standard glTF MASK plus COLOR_0 alpha suffices.
"""
from pathlib import Path
import numpy as np
from PIL import Image
rng=np.random.default_rng(731)
size=512

def noise(n):
    a=rng.random((n,n),dtype=np.float32)
    return np.asarray(Image.fromarray(a).resize((size,size),Image.Resampling.BICUBIC)).clip(0,1)
macro=noise(12);clumps=noise(64);grain=noise(210)
shade=(.3*macro+.43*clumps+.27*grain)
color=np.stack([.10+.18*shade,.15+.23*shade,.035+.065*shade],axis=-1)
alpha=.52+.48*(.58*grain+.42*clumps)
rgba=np.concatenate((color,alpha[...,None]),axis=-1)
p=Path(__file__).resolve().parents[1]/'assets/hybrid_components/textures/tree_moss_feathered.png'
Image.fromarray(np.uint8(np.clip(rgba,0,1)*255),'RGBA').save(p)
print(p)
