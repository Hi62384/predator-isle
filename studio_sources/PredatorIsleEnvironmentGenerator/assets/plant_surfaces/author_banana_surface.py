"""Original banana leaf surface; no photographed pixels or external assets."""
from PIL import Image
import math,random
from pathlib import Path
p=Path(__file__).parent;n=512;r=random.Random(41521)
a=Image.new('RGB',(n,n));normal=Image.new('RGB',(n,n));rough=Image.new('RGB',(n,n));heights=[]
for y in range(n):
 row=[]
 for x in range(n):
  u=(x+.5)/n;v=(y+.5)/n;d=abs(u-.5)
  veins=math.exp(-((math.sin((v-d*.20)*math.pi*48))/.20)**2)
  mid=math.exp(-((u-.5)/.016)**2);fine=r.uniform(-1.5,1.5)
  variation=3*math.sin(v*17)+2*math.sin(u*32+v*9)
  c=[53+variation+veins*3+mid*23+fine,98+variation+veins*5+mid*24+fine,39+variation*.5+mid*7+fine]
  a.putpixel((x,y),tuple(max(0,min(255,int(k))) for k in c));rough.putpixel((x,y),(190,190,190));row.append(veins*.07+mid*.25)
 heights.append(row)
for y in range(n):
 for x in range(n):
  dx=(heights[y][min(n-1,x+1)]-heights[y][max(0,x-1)])*.7;dy=(heights[min(n-1,y+1)][x]-heights[max(0,y-1)][x])*.7
  normal.putpixel((x,y),(int(127.5-dx*127),int(127.5-dy*127),254))
a.save(p/'banana_albedo.png');normal.save(p/'banana_normal.png');rough.save(p/'banana_roughness.png')
# Original subtle waxy cactus epidermis. Avoid reusing a rock/granite fallback.
a=Image.new('RGB',(n,n));normal=Image.new('RGB',(n,n));rough=Image.new('RGB',(n,n))
for y in range(n):
 for x in range(n):
  u=x/n;v=y/n;grain=r.uniform(-1.5,1.5);band=4.0*math.sin(u*math.tau*2+math.sin(v*math.tau))+2.0*math.sin(v*math.tau*3+u*math.tau)
  a.putpixel((x,y),(int(68+grain+band),int(99+grain+band),int(76+grain+band)))
  normal.putpixel((x,y),(127,127,254));rough.putpixel((x,y),(int(185+band),)*3)
a.save(p/'cactus_albedo.png');normal.save(p/'cactus_normal.png');rough.save(p/'cactus_roughness.png')
# Preserve runtime-assigned 3D texture mipmaps after authoring/import regeneration.
for metadata in p.glob('*.png.import'):
 text=metadata.read_text()
 if 'mipmaps/generate=false' in text:
  metadata.write_text(text.replace('mipmaps/generate=false','mipmaps/generate=true'))
