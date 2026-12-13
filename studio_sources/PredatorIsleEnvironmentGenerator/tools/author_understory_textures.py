"""Original deterministic portable plant surface maps, no downloaded imagery."""
from pathlib import Path
import numpy as np
from PIL import Image,ImageDraw,ImageFilter
out=Path(__file__).resolve().parents[1]/'assets/understory';out.mkdir(exist_ok=True)
w,h=256,512
y,x=np.mgrid[0:h,0:w];u=x/(w-1);v=y/(h-1);rng=np.random.default_rng(96012)
for name in ('leaf','monstera','rosette','grass','moss'):
 noise=rng.normal(0,1,(h,w))
 macro=np.sin(u*17+np.sin(v*11))*np.sin(v*23)*.018
 if name=='moss':
  macro=(np.sin(u*51+np.sin(v*34)*2)*np.sin(v*73)+np.sin(u*143)*np.sin(v*137))*.035
  base=np.stack([.22+macro,.32+macro,.095+macro*.5],-1)
 else:
  mid=np.exp(-((u-.5)/.014)**2)
  veins=np.exp(-(np.abs(np.sin((v*9+np.abs(u-.5)*1.8)*np.pi))/.075)**2)*(.3+np.abs(u-.5))
  if name in ('grass','rosette'): veins=(np.sin(u*92)**14)*.3
  bases={'leaf':(.19,.32,.075),'monstera':(.16,.29,.07),'rosette':(.27,.38,.28),'grass':(.24,.36,.09)}
  base=np.array(bases[name])[None,None,:]+macro[:,:,None]+noise[:,:,None]*.006
  base+=mid[:,:,None]*np.array([.025,.045,.01])+veins[:,:,None]*.025
  base*= (.88+.12*np.sin(np.pi*v))[:,:,None]
 rgb=np.uint8(np.clip(base,0,1)*255); alpha=Image.new('L',(w,h),255)
 if name=='monstera':
  draw=ImageDraw.Draw(alpha)
  for side in (-1,1):
   for j in range(5):
    yy=95+j*65; xx=128+side*(44+int(12*np.sin(j)))
    draw.ellipse((xx-11,yy-17,xx+11,yy+17),fill=0)
    edge=0 if side<0 else 255
    draw.polygon([(edge,yy+5),(128+side*70,yy-6),(128+side*60,yy+14),(edge,yy+36)],fill=0)
  alpha=alpha.filter(ImageFilter.GaussianBlur(.6))
 image=Image.fromarray(rgb,'RGB').convert('RGBA');image.putalpha(alpha);image.save(out/(name+'_albedo.png'))
