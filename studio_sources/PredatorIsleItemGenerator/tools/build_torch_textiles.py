"""Original torch-local fabric textures; no global cloth/material changes."""
from pathlib import Path
import numpy as np
from PIL import Image
R=Path(__file__).resolve().parents[1]/'assets/textures/torch';R.mkdir(parents=True,exist_ok=True)
n=768;y,x=np.mgrid[0:n,0:n];u=x/n;v=y/n
rng=np.random.default_rng(408);noise=rng.random((n,n))-.5
warp=np.sin(x*2*np.pi/5);weft=np.sin(y*2*np.pi/7)
weave=.50*warp+.38*weft+.20*warp*weft
low=np.sin(u*2*np.pi*3+.2*np.sin(v*2*np.pi*5))*.5+np.sin(v*2*np.pi*4+u*2*np.pi)*.3
# Moderate, localized darkening at top and foot; no broad cloud-noise mask.
edge=np.exp(-((v-.96)/.055)**2)*(.45+.25*np.sin(u*2*np.pi*7)**2)+np.exp(-((v-.03)/.045)**2)*.35
for name,base in [('core',(85,77,66)),('wrap',(104,95,81))]:
 rgb=np.zeros((n,n,3),dtype=float)+np.array(base)
 rgb+=(weave*5.5+noise*5+low*2)[:,:,None]
 rgb*=1-edge[:,:,None]*(.44 if name=='core' else .31)
 Image.fromarray(np.clip(rgb,0,255).astype('uint8'),'RGB').save(R/f'{name}_albedo.png')
rough=np.clip(226+weave*7+noise*5,0,255).astype('uint8');Image.fromarray(rough,'L').save(R/'textile_roughness.png')
height=(weave*.28+noise*.12+np.sin(x*2*np.pi/2.3)*.06)
gx=(np.roll(height,-1,axis=1)-np.roll(height,1,axis=1))*.50;gy=(np.roll(height,-1,axis=0)-np.roll(height,1,axis=0))*.50
normal=np.stack([-gx,-gy,np.ones_like(gx)],axis=-1);normal/=np.linalg.norm(normal,axis=-1,keepdims=True)
Image.fromarray(np.clip((normal*.5+.5)*255,0,255).astype('uint8'),'RGB').save(R/'textile_normal.png')
print('Torch-local textile maps generated')
