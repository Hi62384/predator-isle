"""Derive oral cavity color from licensed CC0 authored dental/tongue atlases.
Controlled gingival value correction for shadow-limited Compatibility preview;
not measured tissue reflectance or a replacement for anatomical cavity geometry.
"""
from pathlib import Path
import numpy as np,json
from PIL import Image
P=Path(__file__).resolve().parents[2];S=P/'tools/anatomy/downloads/system_assets';A=P/'assets/appearance'
for name,path in [('teeth','teeth/teeth_base/teeth.png'),('tongue','tongue/tongue01/tongue01_diffuse.png')]:
 im=Image.open(S/path).convert('RGB');a=np.asarray(im,dtype=np.float32)/255
 if name=='teeth':
  redness=np.clip((a[...,0]-np.maximum(a[...,1],a[...,2])-.035)/.14,0,1)
  factor=.92-.38*redness
  a*=factor[...,None]
 else:a*=.66
 Image.fromarray(np.uint8(np.clip(a,0,1)*255)).save(A/('oral_'+name+'.png'))
(A/'ORAL_MATERIAL_PROVENANCE.json').write_text(json.dumps({'license':'CC0 MakeHuman system assets','sources':['teeth/teeth_base/teeth.png','tongue/tongue01/tongue01_diffuse.png'],'derivation':'Original color-value correction retaining authored tooth/gingiva detail. Artistic oral cavity approximation, not measured scan data.'},indent=2))
