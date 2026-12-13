"""Original deterministic surface masks; no photo edits or third-party images.
Runtime composites these non-destructively over original PBR albedo textures.
"""
from pathlib import Path
import numpy as np
from PIL import Image, ImageFilter
OUT=Path(__file__).resolve().parents[1]/'assets/materials/wear';OUT.mkdir(parents=True,exist_ok=True)
N=256;rng=np.random.default_rng(28419)
y,x=np.mgrid[0:N,0:N].astype(float)/N

def field(size):
 a=Image.fromarray((rng.random((size,size))*255).astype('uint8'))
 return np.asarray(a.resize((N,N),Image.Resampling.BICUBIC),float)/255
cloud=.55*field(9)+.3*field(24)+.15*field(64)
fine=field(95);grain=(np.sin(x*680+4*np.sin(y*8))+1)/2
scratches=np.zeros((N,N))
for i in range(90):
 xx=rng.integers(0,N);yy=rng.integers(0,N);ln=rng.integers(2,45)
 scratches[yy:min(yy+ln,N),xx:xx+1]=rng.uniform(.25,1)
styles={
 'ferrous':([.30,.105,.035],np.clip((cloud-.40)*3.2,0,1),.95),
 'stainless':([.52,.54,.55],np.maximum(scratches*.75,np.clip((cloud-.61)*1.6,0,.22)),.75),
 'aluminum':([.68,.69,.66],np.maximum(scratches*.7,np.clip((cloud-.46)*1.4,0,.55)),.70),
 'copper':([.17,.30,.24],np.clip((cloud-.48)*2.0,0,.85),.80),
 'wood':([.55,.51,.43],np.clip((cloud-.44)*1.7,0,.65)*(.25+.75*grain),.68),
 'bamboo':([.50,.49,.40],np.clip((cloud-.46)*1.7,0,.65)*(.35+.65*grain),.65),
 'leather':([.48,.35,.24],np.maximum(scratches*.9,np.clip((cloud-.53)*1.6,0,.48)),.72),
 'fiber':([.63,.59,.46],np.maximum(scratches*.4,np.clip((cloud-.43)*2,0,.7)),.85),
 'polymer':([.45,.46,.43],np.maximum(scratches,np.clip((cloud-.58)*1.5,0,.32)),.70),
 'bone':([.43,.38,.28],np.maximum(scratches*.3,np.clip((cloud-.49)*1.8,0,.55)),.8),
 'stone':([.46,.43,.35],np.clip((cloud-.5)*1.4,0,.45),.70),
 'glass':([.66,.68,.68],scratches*.55,.65)}
for name,(color,mask,strength) in styles.items():
 for level in range(1,21):
  amount=level/20; ageing=amount**1.8 if name in ('ferrous','copper') else amount; alpha=np.clip(mask*ageing*strength,0,.95)
  rgb=np.broadcast_to(np.array(color)[None,None,:],(N,N,3))*(.85+.25*fine[...,None])
  rgba=np.dstack([np.clip(rgb,0,1),alpha]);Image.fromarray((rgba*255).astype('uint8'),'RGBA').save(OUT/f'{name}_wear_{level:02}.png',optimize=True)
  if name in ('ferrous','copper'):
   m=((1-alpha)*255).astype('uint8');Image.fromarray(m,'L').save(OUT/f'{name}_metal_{level:02}.png',optimize=True)
# Workmanship is machining/carving/finishing marks, never additional corrosion.
for name in ['metal','organic','cloth','hard']:
 if name=='metal': pattern=np.maximum(scratches*.85,np.clip((fine-.72)*3,0,1)*np.clip((cloud-.53)*4,0,1)); col=[.40,.41,.42]
 elif name=='organic':pattern=(np.sin(x*195+np.sin(y*19))* .5+.5)*(.3+.7*cloud);col=[.42,.34,.24]
 elif name=='cloth':pattern=(np.sin(x*110)*np.sin(y*123)*.5+.5)*(.4+.6*cloud);col=[.29,.28,.23]
 else:pattern=(np.sin(y*370+np.sin(x*31))* .5+.5)*fine;col=[.40,.40,.38]
 for level in range(1,21):
  alpha=pattern*(level/20)*.16
  rgba=np.dstack([np.broadcast_to(col,(N,N,3)),alpha]);Image.fromarray((rgba*255).astype('uint8'),'RGBA').save(OUT/f'{name}_craft_{level:02}.png',optimize=True)
# Culm fibres have irregular spacing/width, not a periodic striped plastic tile.
bn=512;brng=np.random.default_rng(58913)
by,bx=np.mgrid[0:bn,0:bn].astype(float)/bn
columns=brng.normal(0,1,bn)
columns=np.convolve(np.r_[columns[-2:],columns,columns[:2]],np.array([.1,.2,.4,.2,.1]),mode='valid')
bamboo_cloud=np.asarray(Image.fromarray((brng.random((12,12))*255).astype('uint8')).resize((bn,bn),Image.Resampling.BICUBIC),float)/255
fibres=np.zeros((bn,bn))
for i in range(135):
 xx=int(brng.integers(0,bn));start=int(brng.integers(0,100));stop=int(brng.integers(350,bn));width=int(brng.choice([1,1,1,2]))
 fibres[start:stop,xx:min(xx+width,bn)]=brng.uniform(-.012,.008)
a=.555+.035*columns[None,:]+.010*(bamboo_cloud-.5)+fibres*1.5
col=np.dstack([a*.87,a*.88,a*.69]);Image.fromarray((np.clip(col,0,1)*255).astype('uint8')).save(OUT/'bamboo_albedo.png')
# A weak longitudinal fibre normal, not the knots/swirl of walnut.
dx=np.gradient(a,axis=1)*.65;dy=np.gradient(a,axis=0)*.65
normal=np.dstack([-dx,-dy,np.ones_like(a)]);normal/=np.linalg.norm(normal,axis=2)[...,None]
Image.fromarray(((normal*.5+.5)*255).astype('uint8')).save(OUT/'bamboo_normal.png')
Image.fromarray((np.clip(.80+bamboo_cloud*.12,0,1)*255).astype('uint8')).save(OUT/'bamboo_roughness.png')
# Directional rope strands and sub-strand fibres; geometry supplies the cord silhouette.
rn=512;ry,rx=np.mgrid[0:rn,0:rn].astype(float)/rn
strand=np.cos(2*np.pi*(3*rx-2*ry))
fibre=np.sin(2*np.pi*(57*rx-38*ry)+.32*np.sin(2*np.pi*ry*3))
height=.060*strand+.009*fibre
luma=.91+.16*strand+.055*fibre
rope_col=np.stack([luma*.45,luma*.39,luma*.29],axis=-1)
Image.fromarray((np.clip(rope_col,0,1)*255).astype('uint8')).save(OUT/'directional_rope_albedo.png')
dx=np.gradient(height,axis=1)*55;dy=np.gradient(height,axis=0)*55
normal=np.dstack([-dx,-dy,np.ones_like(height)]);normal/=np.linalg.norm(normal,axis=2)[...,None]
Image.fromarray(((normal*.5+.5)*255).astype('uint8')).save(OUT/'directional_rope_normal.png')
Image.fromarray((np.clip(.82+.07*strand+.03*fibre,0,1)*255).astype('uint8')).save(OUT/'directional_rope_roughness.png')
# Localized overlapping planishing impressions, not periodic rows or global cloud noise.
planish=np.zeros((N,N));prng=np.random.default_rng(9330)
for mark in range(24):
 cx,cy=prng.uniform(0,1,2);sx=prng.uniform(.014,.045);sy=prng.uniform(.009,.028);angle=prng.uniform(-np.pi,np.pi)
 xx=((x-cx+.5)%1)-.5;yy=((y-cy+.5)%1)-.5
 u=xx*np.cos(angle)+yy*np.sin(angle);v=-xx*np.sin(angle)+yy*np.cos(angle)
 rr=(u/sx)**2+(v/sy)**2
 planish+=prng.uniform(-1,1)*np.exp(-rr*2)
for level in range(1,21):
 amount=(level/20)**1.45
 height=planish*.045*amount
 dx=np.gradient(height,axis=1)*7;dy=np.gradient(height,axis=0)*7
 normal=np.dstack([-dx,-dy,np.ones_like(height)]);normal/=np.linalg.norm(normal,axis=2)[...,None]
 Image.fromarray(((normal*.5+.5)*255).astype('uint8')).save(OUT/f'metal_craft_normal_{level:02}.png')
 rough=np.clip(.93-np.abs(planish)*amount*.20,0,1)
 Image.fromarray((rough*255).astype('uint8')).save(OUT/f'metal_craft_roughness_{level:02}.png')
(OUT/'PROVENANCE.txt').write_text('Original deterministic procedural wear/workmanship masks and bamboo fibre tile generated by tools/build_material_wear.py. No external image inputs. Runtime preserves original base material maps and composites non-destructively.\n')
print('Generated',len(list(OUT.glob('*.png'))),'original masks')
