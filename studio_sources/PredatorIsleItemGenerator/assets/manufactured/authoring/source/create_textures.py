"""Deterministic original tileable surface color maps, not sourced photographs."""
from PIL import Image
from pathlib import Path
import random, math
ROOT=Path(__file__).parent/'textures';ROOT.mkdir(exist_ok=True)
# sRGB appearance intentionally darker than common game-prop placeholder textures.
colors={'steel':(88,98,106),'steel_light':(142,152,163),'steel_dark':(48,54,62),'blued':(39,52,65),'stainless':(185,192,196),'aluminum':(124,132,143),'polymer':(13,16,20),'polymer_green':(52,62,40),'rubber':(8,10,13),'wood':(83,43,21),'wood_dark':(57,29,16),'rust':(133,76,39),'brass':(185,147,76),'cloth':(110,119,93),'paint_tan':(149,128,99),'paint_green':(94,105,77),'sight_white':(232,234,224),'sight_red':(212,52,25)}
for key,rgb in colors.items():
    rng=random.Random('PI_asset_texture_v1_'+key);im=Image.new('RGB',(512,512));pix=im.load()
    for y in range(512):
        for x in range(512):
            grain=rng.gauss(0,1.5); shade=1
            if 'wood' in key:
                ring=math.sin(2*math.pi*(x/31+0.16*math.sin(2*math.pi*y/512)+.06*math.sin(2*math.pi*y/128)))
                shade=1+.055*ring+.035*math.sin(2*math.pi*(x/9+.22*math.sin(2*math.pi*y/512)))
            elif 'polymer' in key or key=='rubber':
                grain=rng.gauss(0,2.3)
                if (x%4==0 and y%4==0): grain-=4
            elif key=='cloth':
                shade=1+.055*((x%3==0)+(y%3==0))
            elif key=='rust':
                shade=1+.10*math.sin(x/7)*math.cos(y/11)+.06*math.cos(x/27)
            else:
                shade=1+.018*math.sin(2*math.pi*y/512*83)
            pix[x,y]=tuple(max(0,min(255,round(c*shade+grain))) for c in rgb)
    im.save(ROOT/(key+'_basecolor.png'),optimize=True)
