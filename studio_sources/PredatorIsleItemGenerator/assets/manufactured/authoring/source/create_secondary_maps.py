from PIL import Image,ImageFilter
import numpy as np
from pathlib import Path
p=Path(__file__).resolve().parents[1]/'realism_study/textures';rng=np.random.default_rng(724)
for name,base,variation in [('polymer',.64,.045),('polymer_green',.65,.04),('rubber',.82,.03),('cloth',.88,.03),('paint_green',.57,.04),('paint_tan',.58,.04),('rust',.78,.08),('brass',.34,.04),('aluminum',.39,.035)]:
 noise=rng.random((512,512));soft=np.asarray(Image.fromarray((noise*255).astype('uint8')).filter(ImageFilter.GaussianBlur(.7))).astype(float)/255
 rough=np.clip((base+(soft-.5)*variation*2)*255,0,255).astype('uint8');Image.fromarray(rough).save(p/(name+'_roughness.png'))
 dx=np.roll(soft,-1,1)-np.roll(soft,1,1);dy=np.roll(soft,-1,0)-np.roll(soft,1,0);v=np.stack([-dx*.6,-dy*.6,np.ones_like(dx)],axis=-1);v/=np.linalg.norm(v,axis=-1,keepdims=True);Image.fromarray(((v*.5+.5)*255).astype('uint8')).save(p/(name+'_normal.png'))
