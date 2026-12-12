"""Original deterministic multi-fiber clump atlas and continuous short-hair field.
No per-strand runtime meshes; outputs are original CC0 procedural artwork.
"""
from pathlib import Path
import numpy as np
from PIL import Image,ImageDraw,ImageFilter
R=Path(__file__).resolve().parents[2]/'assets/grooming';rng=np.random.default_rng(39181)
S=2;im=Image.new('RGBA',(1024*S,512*S));d=ImageDraw.Draw(im)
for col in range(8):
 for j in range(17):
  x0=(col*128+8+j*6.8+rng.uniform(-2,2))*S;start=rng.uniform(0,.12);end=rng.uniform(.72,1);bend=rng.uniform(-5,5)*S;phase=rng.uniform(0,6.28);bright=int(rng.uniform(155,245))
  pts=[]
  for k in range(48):
   t=start+(end-start)*k/47;pts.append((x0+bend*t*t+np.sin(t*9+phase)*1.4*S, t*511*S))
  for k in range(47):
   fade=min(1,k/4,(47-k)/8);alpha=int(230*max(0,fade));d.line([pts[k],pts[k+1]],fill=(bright,bright,bright,alpha),width=max(1,int(rng.uniform(.6,1.1)*S)))
im.resize((1024,512),Image.Resampling.LANCZOS).save(R/'beard_clumps.png')
im=Image.new('RGBA',(512*S,512*S));d=ImageDraw.Draw(im)
for _ in range(1800):
 x,y=rng.uniform(0,512,2)*S;length=rng.uniform(4,15)*S;dx=rng.normal(0,1.7)*S;b=int(rng.uniform(140,230));pts=[(x,y),(x+dx*.3,y+length*.45),(x+dx,y+length)]
 for ox in [-512*S,0,512*S]:
  for oy in [-512*S,0,512*S]:d.line([(px+ox,py+oy) for px,py in pts],fill=(b,b,b,int(rng.uniform(90,205))),width=max(1,int(.65*S)))
im.resize((512,512),Image.Resampling.LANCZOS).save(R/'beard_undercoat.png')
(R/'BEARD_TEXTURE_PROVENANCE.md').write_text('Original procedural artwork, CC0. Compiled by scripts/grooming/prepare_beard_textures.py. Multi-fiber cards and continuous short-fiber coverage replace individual strand geometry. No external image source.\n')
for name,fibers,amplitude,width in [('Coarse',10,1.8,1.5),('Wavy',15,5.5,.85)]:
 im=Image.new('RGBA',(1024*S,512*S));d=ImageDraw.Draw(im)
 for col in range(8):
  for j in range(fibers):
   x0=(col*128+9+j*110/(fibers-1)+rng.uniform(-2,2))*S;phase=rng.uniform(0,6.28);end=rng.uniform(.75,1.);b=int(rng.uniform(150,235));pts=[]
   for k in range(48):
    t=end*k/47;pts.append((x0+np.sin(t*10+phase)*amplitude*S,t*511*S))
   for k in range(47):d.line([pts[k],pts[k+1]],fill=(b,b,b,int(225*min(1,k/4,(47-k)/9))),width=max(1,int(width*S)))
 im.resize((1024,512),Image.Resampling.LANCZOS).save(R/('beard_clumps_'+name.lower()+'.png'))
