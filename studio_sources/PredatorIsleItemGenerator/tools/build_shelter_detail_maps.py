"""Original procedural strand nap and cross-cut timber end grain. No source photographs."""
from pathlib import Path
from PIL import Image,ImageDraw,ImageFilter
import numpy as np, random
R=Path(__file__).resolve().parents[1]/'assets/materials/shelter_detail';R.mkdir(parents=True,exist_ok=True)
n=512;r=random.Random(512733)
height=Image.new('L',(n,n),112);draw=ImageDraw.Draw(height)
for _ in range(7500):
 x=r.randrange(n);y=r.randrange(n);length=r.randrange(12,85);bend=r.randrange(-6,7);value=r.randrange(85,190)
 for dx in [-n,0,n]:
  for dy in [-n,0,n]:draw.line([(x+dx,y+dy),(x+dx+bend,y+dy+length//2),(x+dx+bend+3,y+dy+length)],fill=value,width=1)
h=np.array(height.filter(ImageFilter.GaussianBlur(.4))).astype(float)/255
Y,X=np.mgrid[:n,:n];radius=np.hypot((X-n*.48)/n,(Y-n*.53)/n);angle=np.arctan2(Y-n*.53,X-n*.48)
rings=.5+.5*np.sin(radius*2*np.pi*28+.8*np.sin(angle*3)+.25*np.sin(radius*90));grain=.52+.10*rings+.02*np.sin(X*.5+Y*.37)
for name,a,base in [('fur_nap',h,(126,97,67)),('endgrain',grain,(168,126,77))]:
 rgb=np.stack([np.clip(c*(.72+a*.5),0,255) for c in base],axis=-1).astype('uint8');Image.fromarray(rgb).save(R/f'{name}_albedo.png')
 gy,gx=np.gradient(a);normal=np.stack([-gx*3,gy*3,np.ones_like(a)],axis=-1);normal/=np.linalg.norm(normal,axis=-1)[...,None];Image.fromarray(np.uint8(np.clip((normal*.5+.5)*255,0,255))).save(R/f'{name}_normal.png')
 Image.fromarray(np.uint8(np.clip((.9+a*.06)*255,0,255))).save(R/f'{name}_roughness.png')
