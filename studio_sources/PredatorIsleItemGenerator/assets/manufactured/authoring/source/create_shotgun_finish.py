"""Original procedural oxidized-metal PBR maps, not photographic material."""
from PIL import Image,ImageFilter
import numpy as np
from pathlib import Path
p=Path(__file__).parent/'textures';p.mkdir(exist_ok=True)
rng=np.random.default_rng(87503);n=512
noise=np.zeros((n,n))
for size,amount in [(8,.5),(25,.25),(72,.15),(512,.10)]:
 a=Image.fromarray((rng.random((size,size))*255).astype('uint8')).resize((n,n),Image.Resampling.BICUBIC)
 noise+=np.array(a)/255*amount
rust=np.clip((noise-.43)*6,0,1)
fine=rng.normal(0,1.1,(n,n))
base=np.array([47,49,47])[None,None,:]*(1-rust[:,:,None])+np.array([73,49,33])[None,None,:]*rust[:,:,None]
base+=fine[:,:,None]
Image.fromarray(np.clip(base,0,255).astype('uint8')).save(p/'shotgun_oxidized_basecolor.png')
rough=np.clip(.47+.3*rust+fine*.006,0,1)
Image.fromarray((rough*255).astype('uint8')).save(p/'shotgun_oxidized_roughness.png')
h=noise*.1+rng.random((n,n))*.005
dx=(np.roll(h,-1,1)-np.roll(h,1,1))*4;dy=(np.roll(h,-1,0)-np.roll(h,1,0))*4
normal=np.stack([-dx,-dy,np.ones_like(h)],2);normal/=np.linalg.norm(normal,axis=2)[:,:,None]
Image.fromarray(np.clip((normal*.5+.5)*255,0,255).astype('uint8')).save(p/'shotgun_oxidized_normal.png')
