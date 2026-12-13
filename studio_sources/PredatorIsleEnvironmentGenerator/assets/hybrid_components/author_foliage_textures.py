"""Original deterministic procedural foliage masks, not photo-derived textures.
Public photographs were viewed as botanical reference only; no reference pixels
are sampled or redistributed. Transparent masks support efficient game LODs.
"""
from PIL import Image, ImageDraw
from pathlib import Path
import random, math
ROOT=Path(__file__).parent/'textures'; ROOT.mkdir(exist_ok=True)
S=2; W,H=256*S,512*S
rng=random.Random(74231)
def pt(x,y):return (int(x*S),int(y*S))
img=Image.new('RGBA',(W,H),(0,0,0,0));d=ImageDraw.Draw(img)
d.line([pt(128,511),pt(126,80),pt(130,20)],fill=(83,85,35,255),width=3*S)
for i in range(43):
 y=475-i*10.1; t=i/43; reach=90*(math.sin(math.pi*(t*.85+.06))**.35)
 for side in [-1,1]:
  startx=128+rng.uniform(-2,2); starty=y+rng.uniform(-4,4)
  endx=startx+side*reach*rng.uniform(.65,1.05);endy=y-35-rng.uniform(0,35)
  midx=(startx+endx)/2;midy=(starty+endy)/2+9
  shade=rng.randrange(-15,16);color=(66+shade,104+shade,39+shade//2,255)
  d.line([pt(startx,starty),pt(midx,midy),pt(endx,endy)],fill=color,width=3*S)
  d.line([pt(midx,midy-1),pt(endx,endy)],fill=(99+shade,132+shade,51+shade//2,255),width=S)
img.resize((256,512),Image.Resampling.LANCZOS).save(ROOT/'needle_spray.png')
# A compound pinna with rounded tapered pinnules and original drawn venation.
img=Image.new('RGBA',(W,H),(0,0,0,0));d=ImageDraw.Draw(img)
d.line([pt(128,511),pt(128,18)],fill=(95,131,47,255),width=3*S)
for i in range(18):
 t=(i+1)/20;y=500-t*470;reach=102*math.sin(math.pi*t)**.58
 for side in [-1,1]:
  dx=side*reach;dy=-25;ln=math.hypot(dx,dy);nx,ny=-dy/ln,dx/ln
  base=(128,y);tip=(128+dx,y+dy);width=12*math.sin(math.pi*t)**.25
  shape=[]
  for j in range(9):
   u=j/8; w=width*math.sin(math.pi*u)**.65*(1+.10*math.sin(u*9*math.pi))
   shape.append(pt(base[0]+dx*u+nx*w,base[1]+dy*u+ny*w))
  for j in range(8,-1,-1):
   u=j/8;w=width*math.sin(math.pi*u)**.65*(1+.10*math.sin(u*9*math.pi+.5))
   shape.append(pt(base[0]+dx*u-nx*w,base[1]+dy*u-ny*w))
  shade=rng.randrange(-12,13);d.polygon(shape,fill=(83+shade,126+shade,48+shade//2,255))
  d.line([pt(*base),pt(*tip)],fill=(108+shade,145+shade,57+shade//2,255),width=S)
  for u in [.25,.48,.7]:
   c=(base[0]+dx*u,base[1]+dy*u);w=width*math.sin(math.pi*u)**.65
   d.line([pt(c[0],c[1]),pt(c[0]+nx*w,c[1]+ny*w-3)],fill=(97+shade,137+shade,50+shade//2,255),width=S)
img.resize((256,512),Image.Resampling.LANCZOS).save(ROOT/'fern_pinna.png')
