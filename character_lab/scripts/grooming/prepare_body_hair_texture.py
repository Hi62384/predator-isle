"""Original anti-aliased body-fiber patches: eight irregular variants, seven widths."""
from pathlib import Path
from PIL import Image,ImageDraw
import random,math
P=Path(__file__).resolve().parents[2]/'assets/grooming';S=3;w,h=256,512
for thickness in [.5,.75,1.,1.25,1.5,1.75,2.]:
 atlas=Image.new('RGBA',(w*8,h))
 for variant in range(8):
  rng=random.Random(41903+variant*719);im=Image.new('RGBA',(w*S,h*S));draw=ImageDraw.Draw(im)
  for i in range(7):
   root=rng.uniform(.12,.88);start=rng.uniform(.02,.45);length=min(.96-start,rng.uniform(.45,.86));bend=rng.uniform(-.07,.07);slope=rng.uniform(-.13,.13);tone=rng.randrange(180,256);width=rng.uniform(2.0,3.2)*thickness
   points=[]
   for j in range(70):
    t=j/69;xx=root+bend*math.sin(t*math.pi)+slope*t
    points.append((xx*w*S,(start+t*length)*h*S))
   for j in range(len(points)-1):
    t=j/(len(points)-1);alpha=int(255*min(1.,(1.-t)*8)*(.75+.25*math.sin(math.pi*t)))
    draw.line([points[j],points[j+1]],fill=(tone,tone,tone,alpha),width=max(1,round(S*width*(1.-.65*t))))
  atlas.paste(im.resize((w,h),Image.Resampling.LANCZOS),(variant*w,0))
 atlas.save(P/f'body_fiber_{round(thickness*100)}.png')
