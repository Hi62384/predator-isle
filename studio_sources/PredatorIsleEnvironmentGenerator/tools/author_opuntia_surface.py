"""Original restrained Opuntia epidermis, not photographic/noise-only texture."""
from pathlib import Path
import numpy as np
from PIL import Image,ImageFilter
out=Path(__file__).resolve().parents[1]/'assets/plant_surfaces';n=512
rng=np.random.default_rng(10327);yy,xx=np.mgrid[:n,:n];u=(xx+.5)/n;v=(yy+.5)/n
field=np.zeros((n,n))
for size,weight in [(12,.7),(42,.22),(128,.08)]:
 a=Image.fromarray(np.uint8(rng.random((size,size))*255)).resize((n,n),Image.Resampling.BICUBIC).filter(ImageFilter.GaussianBlur(2))
 field+=(np.asarray(a)/255-.5)*weight
base=np.empty((n,n,3));base[:]=[70,101,72]
base+=field[:,:,None]*np.array([20,22,15])
# Subtle wax bloom and older basal cork, no bright mineral-like speckling.
wax=np.clip(field+.1,0,.35);base+=wax[:,:,None]*[9,11,12]
cork=np.exp(-((v-.06)/.075)**2)*(0.6+field)
base=base*(1-cork[:,:,None]*.17)+np.array([112,101,65])*cork[:,:,None]*.17
height=field*.04;rough=np.ones((n,n))*205+field*13
# Fine raised, softly edged areoles. UV longitude aligns with pad face sampling.
for side in [-1,1]:
 for row,t in enumerate([.26,.53,.80]):
  for col in range(3):
   across=-.57+col*.57+(.10 if row%2 else -.04)
   a=np.arccos(across)*side;uu=(a/(2*np.pi))%1
   du=np.minimum(abs(u-uu),1-abs(u-uu));dv=v-t
   d=(du/.0065)**2+(dv/.009)**2
   fringe=np.exp(-d*1.7);center=np.exp(-d*5)
   alpha=fringe*.55
   base=base*(1-alpha[:,:,None])+np.array([119,111,76])*alpha[:,:,None]
   base-=center[:,:,None]*[15,18,14];height+=fringe*.15;rough+=fringe*25
# Tiny pores are low-amplitude normal relief rather than black color noise.
height+=rng.normal(0,.0014,(n,n))
dy,dx=np.gradient(height);normal=np.stack([-dx*4,-dy*4,np.ones((n,n))],-1);normal/=np.linalg.norm(normal,axis=-1)[:,:,None]
Image.fromarray(np.uint8(np.clip(base,0,255))).save(out/'opuntia_albedo.png')
Image.fromarray(np.uint8(np.clip(normal*.5+.5,0,1)*255)).save(out/'opuntia_normal.png')
Image.fromarray(np.uint8(np.clip(rough,0,255))).convert('RGB').save(out/'opuntia_roughness.png')
