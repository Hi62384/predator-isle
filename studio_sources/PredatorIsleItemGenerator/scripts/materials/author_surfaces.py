"""Original deterministic item material art, plus explicitly licensed source copies.
Run from the project directory. No runtime generation dependency.
"""
from pathlib import Path
import numpy as np
from PIL import Image
import json, shutil, hashlib
ROOT=Path(__file__).resolve().parents[2]; OUT=ROOT/'assets/materials'; OUT.mkdir(parents=True,exist_ok=True)
SOURCE=ROOT.parent/'item_input_audit/Predator_Isle_Firearm_Realism_Source/realism_study/textures'
PROPS=ROOT.parent/'prop_generator_20261027/assets'
N=512; y,x=np.mgrid[0:N,0:N]/N; rng=np.random.default_rng(731)
def noise(scale,amp=1):
 a=np.zeros((N,N))
 for i in range(9):
  ax=int(rng.integers(max(1,scale//3),scale+1));ay=int(rng.integers(max(1,scale//3),scale+1));p=rng.random()*6.283
  a+=np.sin(6.283185307*(x*ax+y*ay)+p)*rng.uniform(.4,1)
 return a/(np.std(a)+1e-6)*amp
coarse=noise(5); fine=noise(75)
def save(name,col,h,rough,strength=1):
 col=np.broadcast_to(col,(N,N,3)); Image.fromarray(np.uint8(np.clip(col,0,1)*255)).save(OUT/(name+'_albedo.png'))
 dx=(np.roll(h,-1,1)-np.roll(h,1,1))*strength;dy=(np.roll(h,-1,0)-np.roll(h,1,0))*strength
 nm=np.stack([-dx,dy,np.ones_like(dx)],axis=2);nm/=np.linalg.norm(nm,axis=2)[:,:,None]
 Image.fromarray(np.uint8((nm*.5+.5)*255)).save(OUT/(name+'_normal.png'))
 rr=np.broadcast_to(rough,(N,N));Image.fromarray(np.uint8(np.clip(rr,0,1)*255)).save(OUT/(name+'_roughness.png'))
# Thread crossover, not a uniform noise material. Small optical detail, broad gentle dye variation.
warp=(.5+.5*np.cos(x*2*np.pi*64))**2;weft=(.5+.5*np.cos(y*2*np.pi*64))**2
checker=((np.floor(x*64)+np.floor(y*64))%2)
h=(warp*(.75+.25*checker)+weft*(1-.25*checker))*.075 + fine*.001
base=np.array([.50,.47,.39])[None,None,:]*(1+coarse[:,:,None]*.025+(warp+weft)[:,:,None]*.05)
save('canvas',base,h,.88-fine*.009,2.2)
# Supple leather: irregular grain cells, subdued pores, slight uneven dye.
points=rng.uniform(0,1,(320,2));d1=np.ones((N,N))*10;d2=d1.copy()
for px,py in points:
 dx=np.minimum(abs(x-px),1-abs(x-px));dy=np.minimum(abs(y-py),1-abs(y-py));d=dx*dx+dy*dy
 old=d1.copy();d1=np.minimum(d1,d);d2=np.minimum(d2,np.maximum(old,d))
crease=np.exp(-(np.sqrt(d2)-np.sqrt(d1))*280)
pores=np.clip(noise(150)-1.2,0,2)
h=.012*coarse+.004*fine-.045*crease-.008*pores
col=np.array([.24,.145,.082])[None,None,:]*(1+.055*coarse[:,:,None]-.09*crease[:,:,None]-.025*pores[:,:,None])
save('leather',col,h,.66+.035*crease-.01*coarse,2.0)
# Warm ivory with longitudinal growth rather than painted white.
h=.006*np.sin(2*np.pi*x*22+.5*np.sin(2*np.pi*y*3))+.003*fine
save('bone',np.array([.72,.67,.53])[None,None,:]*(1+.023*coarse[:,:,None]+h[:,:,None]),h,.56+.025*coarse,1.1)
# Keratin/chitin alternating lamellae and subtle pits.
h=.012*np.sin(y*2*np.pi*38+.3*coarse)+.003*fine
save('chitin',np.array([.20,.16,.105])[None,None,:]*(1+.055*coarse[:,:,None]+h[:,:,None]),h,.48+.025*coarse,1.3)
# Twisted fibre striation for ropes and bound handle accents.
h=.025*np.sin(2*np.pi*(x*40+y*12))+.008*np.sin(2*np.pi*(x*127+y*32))
save('rope',np.array([.43,.36,.23])[None,None,:]*(1+.05*coarse[:,:,None]+h[:,:,None]),h,.92,1.2)
# Rubber/polymer restrained micrograin.
h=.005*noise(125)
save('polymer',np.array([.115,.12,.115])[None,None,:]*(1+.025*coarse[:,:,None]),h,.68+.018*coarse,1)
# Broad colour in organic surfaces remains subdued, no emissive detail.
h=.01*coarse+.003*fine
save('tissue',np.array([.29,.24,.20])[None,None,:]*(1+.06*coarse[:,:,None]),h,.55+.04*coarse,1)
# Satin steel: restrained longitudinal brushing, no broad cloud normal field.
brushed=.0018*np.sin(2*np.pi*x*113+.07*np.sin(2*np.pi*y*3))+.001*np.sin(2*np.pi*x*173+.2*np.sin(2*np.pi*y*2))
save('satin',np.array([.66,.67,.68])[None,None,:]*(1+brushed[:,:,None]*2),brushed,.46+brushed*3,1.0)
# Existing original author maps used without pixel edits.
for src,dst in [('walnut_albedo_generated.png','walnut_albedo.png'),('walnut_normal.png','walnut_normal.png'),('walnut_roughness.png','walnut_roughness.png'),('blued_matte_basecolor.png','steel_albedo.png'),('blued_matte_normal.png','steel_normal.png'),('blued_matte_roughness.png','steel_roughness.png'),('stainless_basecolor.png','stainless_albedo.png'),('stainless_normal.png','stainless_normal.png'),('stainless_roughness.png','stainless_roughness.png')]:
 
 if (SOURCE/src).exists(): shutil.copy2(SOURCE/src,OUT/dst)
 elif not (OUT/dst).exists(): raise FileNotFoundError('Bundled original source map missing: '+dst)
for src,dst in [('weathered_stone_albedo.png','stone_albedo.png'),('rock_boulder_cracked_normal.png','stone_normal.png'),('source/rock_boulder_cracked_rough_1k.jpg','stone_roughness.jpg')]:
 if (PROPS/'geology_surfaces'/src).exists(): shutil.copy2(PROPS/'geology_surfaces'/src,OUT/dst)
 elif not (OUT/dst).exists(): raise FileNotFoundError('Bundled CC0 source map missing: '+dst)
if (PROPS/'geology_surfaces/PROVENANCE.json').exists(): shutil.copy2(PROPS/'geology_surfaces/PROVENANCE.json',OUT/'STONE_SOURCE_PROVENANCE.json')
# Godot multiplies the scalar roughness by this texture. Normalize source maps
# around .95 so an intended .6 surface does not accidentally become glossy .14.
for q in list(OUT.glob('*_roughness.png'))+list(OUT.glob('*_roughness.jpg')):
 a=np.asarray(Image.open(q).convert('L')).astype(float)/255
 rel=np.clip(.95+(a-a.mean())*.5,.7,1)
 Image.fromarray(np.uint8(rel*255)).save(OUT/(q.stem+'_multiplier.png'))
manifest={'authoring':'Original deterministic textile, leather, bone, chitin, rope, polymer, tissue and satin-steel surfaces authored by author_surfaces.py. Walnut/steel/stainless maps reused from user-owned firearm art source. Stone derived from Poly Haven CC0 Rock Boulder Cracked; see source provenance.','color_space':{'albedo':'sRGB','normal':'OpenGL tangent-space linear','roughness':'linear red channel'},'maps':{}}
for p in OUT.glob('*'):
 if p.suffix.lower() in ('.png','.jpg'):manifest['maps'][p.name]={'sha256':hashlib.sha256(p.read_bytes()).hexdigest(),'size_bytes':p.stat().st_size}
(OUT/'PROVENANCE.json').write_text(json.dumps(manifest,indent=2))
print('wrote',len(manifest['maps']),'maps')
