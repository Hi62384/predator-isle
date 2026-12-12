"""Original deterministic PBR fibre textures; requires Pillow. No external imagery."""
from pathlib import Path
from PIL import Image
import random, math
random.seed(42)
w=h=512
images=[Image.new('RGB',(w,h)) for _ in range(3)]
pixels=[image.load() for image in images]
phases=[random.random()*6.28 for _ in range(64)]
tones=[random.uniform(.55,1) for _ in range(64)]
for y in range(h):
    for x in range(w):
        strand=x//8; u=(x%8)/8
        wave=math.sin(u*math.tau+phases[strand]+.10*math.sin(y/70))
        value=int(255*tones[strand]*(.76+.17*wave+random.uniform(-.025,.025)))
        pixels[0][x,y]=(value,value,value)
        nx=.42*math.cos(u*math.tau+phases[strand])
        pixels[1][x,y]=(int(127+127*nx),127,int(127+127*math.sqrt(1-nx*nx)))
        rough=int(195+20*wave);pixels[2][x,y]=(rough,rough,rough)
root=Path(__file__).resolve().parents[2]/'assets/grooming'
for image,name in zip(images,['strand_albedo','strand_normal','strand_roughness']):
    image.save(root/(name+'.png'))
