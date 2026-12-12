"""Original CC0 fiber response maps derived from our existing beard artwork.
Keeps existing RGBA/coverage unchanged; adds restrained cylindrical fiber relief.
"""
from pathlib import Path
import hashlib,json
import numpy as np
from PIL import Image,ImageFilter
root=Path(__file__).resolve().parents[2]/'assets/grooming'
outputs=[]
for name in ['beard_clumps','beard_clumps_coarse','beard_clumps_wavy','beard_undercoat']:
    source=root/(name+'.png');rgba=np.asarray(Image.open(source).convert('RGBA')).astype(np.float32)/255
    coverage=np.asarray(Image.fromarray((rgba[:,:,3]*255).astype('uint8')).filter(ImageFilter.GaussianBlur(.55))).astype(np.float32)/255
    # Smooth convex cross-section; low amplitude avoids a stamped ridge around cards.
    height=np.sqrt(np.clip(coverage,0,1))
    dy,dx=np.gradient(height)
    strength=.30 if name=='beard_undercoat' else .48
    nx=np.clip(-dx*strength,-.16,.16);ny=np.clip(-dy*strength,-.12,.12)
    nz=np.sqrt(np.maximum(.01,1-nx*nx-ny*ny));normal=np.stack([nx,ny,nz],axis=2)*.5+.5
    Image.fromarray(np.rint(normal*255).astype('uint8'),'RGB').save(root/(name+'_normal.png'))
    luminance=rgba[:,:,:3].mean(axis=2)
    # Relative multiplier leaves the user's roughness in control. Coverage edges
    # are not glossy; individual fibers have subtle source-consistent variation.
    roughness=np.clip(.86+.10*(1-luminance)+.04*(1-coverage),.86,1.)
    Image.fromarray(np.rint(roughness*255).astype('uint8'),'L').save(root/(name+'_roughness.png'))
    outputs.append({'source':source.name,'source_sha256':hashlib.sha256(source.read_bytes()).hexdigest(),'normal':name+'_normal.png','roughness':name+'_roughness.png'})
(root/'BEARD_SURFACE_PROVENANCE.json').write_text(json.dumps({'license':'CC0-1.0','creator':'Original procedural artwork','method':'Source-aligned bounded normal and roughness; original color/alpha unchanged','generator':'scripts/grooming/prepare_beard_surface.py','sources':outputs},indent=2)+'\n')
