"""Original tiled directional pelt tufts; deterministic drawn fibers, no external images."""
from PIL import Image,ImageDraw,ImageFilter
import numpy as np,random
from pathlib import Path
n=512;r=random.Random(23095);base=Image.new('RGB',(n,n),(65,49,34));height=Image.new('L',(n,n),55)
a=ImageDraw.Draw(base);h=ImageDraw.Draw(height)
for tuft in range(600):
 x=r.uniform(0,n);y=r.uniform(0,n);length=r.uniform(25,105);lean=r.uniform(-15,15);spread=r.uniform(3,10)
 for strand in range(12):
  off=r.uniform(-spread,spread);value=r.randint(65,155);bend=r.uniform(-3,3)
  pts=[(x+off,y),(x+off*.7+lean*.35,y+length*.45),(x+lean+bend,y+length)]
  for dx in [-n,0,n]:
   for dy in [-n,0,n]:
    p=[(xx+dx,yy+dy) for xx,yy in pts]
    a.line(p,fill=(value,int(value*.77),int(value*.53)),width=1)
    h.line(p,fill=int(value*1.25),width=1)
v=np.array(height.filter(ImageFilter.GaussianBlur(.65))).astype(float)/255
# Softer tuft-scale variation, with fine fibers retained.
gy,gx=np.gradient(v);normal=np.stack([-gx*7,gy*7,np.ones_like(v)],axis=-1);normal/=np.linalg.norm(normal,axis=-1)[...,None]
R=Path(__file__).resolve().parents[1]/'assets/materials/shelter_detail'
base.save(R/'fur_clumped_albedo.png');Image.fromarray(np.uint8(np.clip((normal*.5+.5)*255,0,255))).save(R/'fur_clumped_normal.png');Image.fromarray(np.uint8(np.clip(.86+v*.1,0,1)*255)).save(R/'fur_clumped_roughness.png')
