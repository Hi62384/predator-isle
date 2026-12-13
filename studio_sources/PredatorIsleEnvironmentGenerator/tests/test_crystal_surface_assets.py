"""Contract for authored portable mineral surface maps, not visual acceptance."""
import hashlib,json
from pathlib import Path
import numpy as np
from PIL import Image
root=Path(__file__).resolve().parents[1]/'assets/mineral_surfaces'
m=json.loads((root/'manifest.json').read_text())
checks=[]
for kind,record in m['maps'].items():
 p=root/record['file'];a=np.array(Image.open(p)).astype(float)/255
 checks.append((kind+' hash',hashlib.sha256(p.read_bytes()).hexdigest()==record['sha256']))
 checks.append((kind+' dimensions',a.shape[:2]==(256,256)))
 checks.append((kind+' finite/nonconstant',np.isfinite(a).all() and a.std()>.0001))
 sx=np.abs(a[:,0]-a[:,-1]).mean();sy=np.abs(a[0]-a[-1]).mean()
 nx=np.abs(a[:,1:]-a[:,:-1]).mean();ny=np.abs(a[1:]-a[:-1]).mean()
 checks.append((kind+' periodic',sx<nx*4+.007 and sy<ny*4+.007))
 if kind=='roughness':checks.append(('roughness restrained',a.min()>=.60 and a.max()<=1))
 if kind=='albedo':checks.append(('clouding restrained',a.min()>.75 and a.max()<1))
print('CRYSTAL_SURFACE_ASSETS',len(checks),'checks',sum(not b for _,b in checks),'failures')
for name,ok in checks:
 if not ok:print('FAIL',name)
assert all(b for _,b in checks)
