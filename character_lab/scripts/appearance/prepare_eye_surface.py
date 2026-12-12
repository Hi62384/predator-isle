"""Original bounded microrelief and anatomical response from the CC0 authored eye atlas.
No measured scan/displacement claim; preserves the licensed source fiber/vessel pattern.
"""
from pathlib import Path
import json
import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter
A=Path(__file__).resolve().parents[2]/'assets/appearance'
a=np.asarray(Image.open(A/'eye_base.png').convert('RGBA').resize((1024,1024)),dtype=np.float32)/255
Y,X=np.mgrid[:1024,:1024];cx=np.where(Y<512,724,300);cy=np.where(Y<512,304,728);r=np.hypot(X-cx,Y-cy)
def smooth(lo,hi,v):
 t=np.clip((v-lo)/(hi-lo),0,1);return t*t*(3-2*t)
iris=1-smooth(113,120,r);pupil=1-smooth(34,38,r);stroma=iris*(1-pupil)
lum=a[...,:3]@np.array([.2126,.7152,.0722])
fibers=lum-gaussian_filter(lum,1.4)
# Fine source-defined relief, not broad synthetic eyeball deformation or raised vessels.
height=fibers*.17*stroma
height+=fibers*.004*(1-iris)
dy,dx=np.gradient(height);nx=np.clip(-dx*2,-.07,.07);ny=np.clip(dy*2,-.07,.07)
n=np.stack([nx,ny,np.sqrt(np.maximum(0,1-nx*nx-ny*ny))],-1)
Image.fromarray(np.uint8(np.clip(n*.5+.5,0,1)*255)).save(A/'eye_micro_normal.png')
rough=.42+.21*iris+.13*pupil+np.clip(fibers*1.1,-.035,.035)*stroma
response=np.stack([np.clip(rough,0,1),iris,pupil,np.ones_like(r)],-1)
Image.fromarray(np.uint8(response*255)).save(A/'eye_response.png')
(A/'EYE_SURFACE_PROVENANCE.json').write_text(json.dumps({'source':'eye_base.png, CC0 MakeHuman authored brown_eye atlas','derived':'Original continuous iris/pupil response masks and restrained fiber-derived micro-normal; no measured PBR scan claim','resolution':1024,'geometry':'Existing rigged inner eye and corneal shell retained; no geometry inflation','normal_limit':'Tangent components capped to 0.07'},indent=2))
