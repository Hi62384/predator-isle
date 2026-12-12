"""Derive exportable PBR maps from the CC0 MakeHuman authored color atlas.
Original authoring, not copied MakeHuman executable code. No scan/PBR claim.
"""
from pathlib import Path
from PIL import Image
from scipy.ndimage import gaussian_filter,zoom
import numpy as np,json
P=Path(__file__).resolve().parents[2]; A=P/'assets/appearance'; S=P/'tools/anatomy/downloads/system_assets'; N=2048
sources={'young':'skins/young_caucasian_male/young_lightskinned_male_diffuse.png','age':'skins/old_caucasian_male/old_lightskinned_male_diffuse.png'}
pos=np.fromfile(A/'position_atlas.bin',dtype='<f4').reshape(512,512,3);p=zoom(pos,(4,4,1),order=1)
x,y,z=p[...,0],p[...,1],p[...,2]
def gauss(v,c,w):return np.exp(-((v-c)/w)**2)
front=np.clip((z-.035)/.06,0,1);face=np.clip((y-1.43)/.08,0,1)*front
nose=gauss(x,0,.021)*gauss(y,1.553,.025)*face
forehead=gauss(x,0,.064)*gauss(y,1.615,.028)*face
cheeks=gauss(abs(x),.042,.025)*gauss(y,1.535,.034)*face
lips=gauss(x,0,.032)*gauss(y,1.506,.012)*face
under_eye=gauss(abs(x),.033,.022)*gauss(y,1.554,.012)*face
# Surface-specific response at the T-zone, vermilion, cheeks and body.
oil=np.clip(.08+.58*nose+.18*forehead+.12*under_eye+.50*lips,0,1)
red=np.clip(.32*cheeks+.55*lips+.26*gauss(abs(x),.075,.02)*gauss(y,1.56,.035),0,1)
freckle=np.clip(.90*cheeks+.50*nose+.18*forehead+.1*(y>1.2),0,1)
pore_strength=(.4+.9*cheeks+.6*nose+.4*forehead)*(1-.75*lips)*(1-.7*under_eye)
rng=np.random.default_rng(58302);grit=rng.normal(0,1,(N,N));grain=gaussian_filter(grit,.45)-gaussian_filter(grit,1.4)
seeds=rng.random((N,N));dots=np.zeros((N,N)); dots[seeds>.984]=rng.uniform(.4,1.0,np.count_nonzero(seeds>.984));pores=gaussian_filter(dots,.65)-gaussian_filter(dots,1.8)
pore_height=(-pores*.32+grain*.009)*pore_strength
# Sparse irregular melanin spots: preblurred, not thresholded salt-and-pepper pixels.
seed=rng.random((N,N));spots=np.zeros((N,N));spots[seed>.99925]=rng.uniform(.3,1,np.count_nonzero(seed>.99925));spots=gaussian_filter(spots,1.1)*11;spots*=freckle
pigment=gaussian_filter(grit,12);pigment/=max(1e-5,pigment.std());pigment=np.clip(pigment*.03+.5,0,1)
mask=np.stack([oil,red,np.clip(spots,0,1),np.clip(lips,0,1)],-1)
Image.fromarray((mask*255).astype('uint8'),'RGBA').save(A/'skin_regions.png')
Image.fromarray((pigment*255).astype('uint8')).save(A/'pigment_variation.png')
# Dry cheek/temple/body response prevents a continuous plastic specular lobe.
# Low-frequency variation breaks broad forehead sheen without gritty albedo noise.
meso=gaussian_filter(grit,5);meso/=max(1e-5,meso.std())
rough=np.clip(.755-.20*oil+.025*cheeks+.018*meso+.020*grain,.54,.84)
Image.fromarray((rough*255).astype('uint8')).save(A/'skin_roughness.png')
print('Roughness percentiles',np.percentile(rough,[5,50,95]).tolist())
for key,path in sources.items():
 im=Image.open(S/path).convert('RGB').resize((N,N),Image.Resampling.LANCZOS);a=np.asarray(im).astype(np.float32)/255
 if key=='age':
  # Retain authored anatomical creases, but suppress all-over leathery high-frequency contrast.
  # This does not invent detail or turn the authored atlas into a scanned displacement source.
  crow=gauss(abs(x),.052,.018)*gauss(y,1.565,.012)*face
  brow=gauss(x,0,.060)*gauss(y,1.612,.025)*face
  fold_x=.018+(1.548-y)*.30
  nasolabial=gauss(abs(x),fold_x,.008)*gauss(y,1.525,.028)*face
  neck=gauss(y,1.410,.055)*gauss(x,0,.065)*front
  wrinkle=np.clip(.18+.60*brow+.68*crow+.65*nasolabial+.35*neck,0.,.90)
  low=gaussian_filter(a,(1.6,1.6,0))
  a=np.clip(low+(a-low)*wrinkle[...,None],0,1)
  im=Image.fromarray(np.uint8(a*255))
 im.save(A/f'skin_{key}.png')
 lum=a@np.array([.2126,.7152,.0722]);fine=gaussian_filter(lum,.65)-gaussian_filter(lum,2.4)
 # Keep medium texture relief soft; this is an approximate height inference.
 h=pore_height+fine*(.30 if key=='young' else .46)
 if key=='age':h+=(gaussian_filter(lum,1.4)-gaussian_filter(lum,5))*.18*face
 dy,dx=np.gradient(h);normal=np.stack([-dx*3.5,dy*3.5,np.ones_like(dx)],-1);normal/=np.linalg.norm(normal,axis=-1,keepdims=True)
 Image.fromarray(np.uint8(np.clip(normal*.5+.5,0,1)*255)).save(A/f'skin_{key}_normal.png')
# Neutral detail tint retains authored pores/vascular and lip chroma, unlike luminance-only repainting.
Image.open(S/'eyes/materials/brown_eye.png').convert('RGBA').save(A/'eye_base.png')
(A/'REALISTIC_SURFACE_PROVENANCE.json').write_text(json.dumps({'resolution':N,'source_license':'CC0 MakeHuman system assets','sources':sources,'derived_maps':'Original regional masks, deterministic pore microrelief, approximate photo-detail height and roughness. Not measured scans.','coordinates':'Original body rest atlas; features follow UV under morphs.'},indent=2))
print('Prepared 2K source color, regional masks, microrelief and roughness maps.')
