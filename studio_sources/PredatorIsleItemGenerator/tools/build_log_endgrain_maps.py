"""Original muted cross-cut wood rings, solely for isolated raft cut discs."""
from pathlib import Path
import numpy as np
from PIL import Image
R=Path(__file__).resolve().parents[1]/'assets/materials/shelter_detail'
n=512;y,x=np.mgrid[:n,:n]/n;dx=x-.48;dy=y-.53;r=np.hypot(dx,dy);a=np.arctan2(dy,dx)
phase=r*28+.095*np.sin(a*3)+.025*np.sin(r*90)
late=np.exp(-((phase%1-.80)/.10)**2)
ray=.008*np.cos(a*95+r*14);grain=.96-.14*late+ray+.015*np.sin(r*17+a*2)
base=np.array([150,129,100]);color=np.clip(grain[...,None]*base,0,255)
Image.fromarray(color.astype('uint8')).save(R/'endgrain_v2_albedo.png')
h=.012*late;gy,gx=np.gradient(h);normal=np.stack([-gx*12,gy*12,np.ones_like(h)],axis=-1);normal/=np.linalg.norm(normal,axis=-1)[...,None]
Image.fromarray(np.uint8(np.clip((normal*.5+.5)*255,0,255))).save(R/'endgrain_v2_normal.png')
Image.fromarray(np.uint8(np.clip(.91+.035*late,0,1)*255)).save(R/'endgrain_v2_roughness.png')
print('LOG_ENDGRAIN_MAPS_COMPLETE')
