"""Original deterministic PBR microstructures; no photo edits or extra geometry."""
from pathlib import Path
import numpy as np
from PIL import Image
R=Path(__file__).resolve().parents[1];out=R/'assets/materials/wear';n=512;y,x=np.mgrid[0:n,0:n]/n
rng=np.random.default_rng(22781);noise=rng.normal(0,1,(n,n))
fields={
 'fired_clay':(.0015*noise+.003*np.sin(2*np.pi*39*y+.3*np.sin(2*np.pi*x)),.88+.018*noise+.018*np.sin(2*np.pi*3*x)*np.sin(2*np.pi*2*y)),
 'sinew_cord':(.018*np.sin(2*np.pi*(18*x+.12*np.sin(2*np.pi*y)))+.002*noise,.80+.045*np.sin(2*np.pi*(18*x+.12*np.sin(2*np.pi*y)))),
 'insect_silk_rope':(.002*np.sin(2*np.pi*(80*x-3*y)),.92+.014*np.sin(2*np.pi*80*x)),
 'synthetic_rope':(.012*(np.cos(2*np.pi*(8*x+8*y))+np.cos(2*np.pi*(8*x-8*y)))+.002*np.sin(2*np.pi*100*x),.87+.035*np.cos(2*np.pi*(8*x+8*y))*np.cos(2*np.pi*(8*x-8*y))),
 'steel_cable':(.002*np.sin(2*np.pi*(66*x-12*y)),.94+.008*np.sin(2*np.pi*66*x)),
 'alien_fiber_cord':(.013*np.sin(2*np.pi*(9*x-3*y+.06*np.sin(2*np.pi*y))),.84+.03*np.sin(2*np.pi*(9*x-3*y))),
 'fine_canvas':(.012*(np.cos(2*np.pi*8*x)*(.6+.4*np.cos(2*np.pi*8*y))+np.cos(2*np.pi*8*y)*(.6-.4*np.cos(2*np.pi*8*x))),.80+.035*np.cos(2*np.pi*8*x)*np.cos(2*np.pi*8*y))}
for name,(h,luma) in fields.items():
 color=np.repeat(np.clip(luma,0,1)[...,None],3,axis=2);Image.fromarray((color*255).astype('uint8')).save(out/(name+'_albedo.png'))
 dx=np.gradient(h,axis=1)*20;dy=np.gradient(h,axis=0)*20;normal=np.stack([-dx,-dy,np.ones_like(h)],axis=-1);normal/=np.linalg.norm(normal,axis=2)[...,None]
 Image.fromarray(((normal*.5+.5)*255).astype('uint8')).save(out/(name+'_normal.png'))
 Image.fromarray((np.clip(.91+.025*noise,0,1)*255).astype('uint8')).save(out/(name+'_roughness.png'))
print('Original cordage/fabric surface variants written')
