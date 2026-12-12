"""Bounded original response maps from existing CC0 oral atlases.
Not scanned roughness/displacement; no random pores or new painted tooth geometry.
"""
from pathlib import Path
import json
import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter, binary_erosion
A=Path(__file__).resolve().parents[2]/'assets/appearance'
for name in ['teeth','tongue']:
    a=np.asarray(Image.open(A/f'oral_{name}.png').convert('RGB').resize((1024,1024),Image.Resampling.LANCZOS),dtype=np.float32)/255.
    lum=a@np.array([.2126,.7152,.0722],dtype=np.float32)
    valid=np.max(a,axis=-1)>.025
    # Never turn black atlas padding/island silhouettes into raised rims.
    interior=gaussian_filter(binary_erosion(valid,iterations=5).astype(np.float32),1.)
    fine=(lum-gaussian_filter(lum,1.3))*interior
    gum=np.clip((a[...,0]-np.maximum(a[...,1],a[...,2])-.018)/.10,0,1)
    if name=='teeth':
        rough=.61-.075*gum+np.clip(fine*.30,-.025,.025)
        height=fine*(.10+.12*gum)
    else:
        rough=.57+np.clip(fine*.35,-.035,.035)
        height=fine*.20
    dy,dx=np.gradient(height)
    nx=np.clip(-dx,-.045,.045)*interior;ny=np.clip(dy,-.045,.045)*interior
    n=np.stack([nx,ny,np.sqrt(np.maximum(0,1-nx*nx-ny*ny))],-1)
    Image.fromarray(np.uint8(np.clip(n*.5+.5,0,1)*255)).save(A/f'oral_{name}_normal.png')
    Image.fromarray(np.uint8(np.clip(rough,0,1)*255)).save(A/f'oral_{name}_roughness.png')
(A/'ORAL_SURFACE_PROVENANCE.json').write_text(json.dumps({'sources':['oral_teeth.png','oral_tongue.png'],'license':'Derived from existing licensed CC0 MakeHuman oral atlases; original response-map processing','processing':'Existing pigment regions select bounded enamel/gingiva response; high-pass source detail only, island-edge erosion; no baked large shadows used as displacement','resolution':1024,'normal_tangent_limit':.045,'limits':'Artistic PBR approximation, not measured material scans, new tooth geometry, or clinical model'},indent=2))
