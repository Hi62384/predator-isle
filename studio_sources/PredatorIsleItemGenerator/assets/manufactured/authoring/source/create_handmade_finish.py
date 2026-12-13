"""Original subdued game-art oxide maps; not source imagery or a physical recipe."""
from pathlib import Path
from PIL import Image,ImageFilter
import numpy as np
p=Path(__file__).parent/'textures_handmade_candidate';p.mkdir(exist_ok=True)
n=512;r=np.random.default_rng(23081)
a=Image.fromarray((r.random((64,64))*255).astype('uint8')).resize((n,n),Image.Resampling.BICUBIC).filter(ImageFilter.GaussianBlur(2))
f=np.asarray(a)/255.;pits=np.clip((f-.60)*.8,0,.14);grain=r.normal(0,1.5,(n,n));y,x=np.mgrid[:n,:n]
brushing=.7*np.sin(x*.85+y*.008)
rgb=np.array([99,104,106])[None,None,:]+grain[:,:,None]+brushing[:,:,None]
rgb=rgb*(1-pits[:,:,None])+np.array([86,69,53])[None,None,:]*pits[:,:,None]
Image.fromarray(np.uint8(np.clip(rgb,0,255))).save(p/'salvaged_steel_albedo.png')
Image.fromarray(np.uint8(np.clip((.50+pits*.24)*255+grain,0,255))).save(p/'salvaged_steel_roughness.png')
