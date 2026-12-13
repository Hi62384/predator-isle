"""Original tileable moss micro-cushion PBR maps. No downloaded photo content.
Offline authored once, never synthesized per generated tree.
"""
from pathlib import Path
import numpy as np
from PIL import Image, ImageFilter
root=Path(__file__).parent/'textures'; root.mkdir(exist_ok=True)
n=256;rng=np.random.default_rng(96871); yy,xx=np.mgrid[:n,:n].astype(float)
h=np.zeros((n,n));variation=np.zeros_like(h)
for _ in range(650):
 x,y=rng.uniform(0,n,2);r=rng.uniform(1.3,4.5)
 dx=np.minimum(abs(xx-x),n-abs(xx-x));dy=np.minimum(abs(yy-y),n-abs(yy-y))
 bump=np.exp(-(dx*dx+dy*dy)/(r*r))*rng.uniform(.55,1)
 h=np.maximum(h,bump)
noise=rng.random((n,n));macro=np.asarray(Image.fromarray((noise*255).astype('uint8')).filter(ImageFilter.GaussianBlur(9))).astype(float)/255
fiber=rng.random((n,n))*.14
v=np.clip(.15+.8*h+fiber,0,1);dry=np.clip((macro-.485)*12,0,.6)
base=np.array([.20,.285,.095]); highlights=np.array([.34,.405,.16]);rgb=base[None,None,:]*(.40+.60*v[:,:,None])+highlights[None,None,:]*(v[:,:,None]**2)*.44
rgb+=dry[:,:,None]*np.array([.07,.025,.005]);rgb=np.clip(rgb,0,1)
Image.fromarray((rgb*255).astype('uint8'),'RGB').save(root/'tree_moss_albedo.png')
dx=(np.roll(h,-1,axis=1)-np.roll(h,1,axis=1))*.75;dy=(np.roll(h,-1,axis=0)-np.roll(h,1,axis=0))*.75
normal=np.stack([-dx,dy,np.ones_like(h)],2);normal/=np.linalg.norm(normal,axis=2,keepdims=True)
Image.fromarray(((normal*.5+.5)*255).astype('uint8'),'RGB').save(root/'tree_moss_normal.png')
Image.fromarray(np.clip(238-h*15,0,255).astype('uint8'),'L').save(root/'tree_moss_roughness.png')
print('Authored three original tileable 256px moss maps')
