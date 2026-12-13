"""Original fictional instrument interface texture; relative readings, no real ratings."""
from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
p=Path(__file__).resolve().parents[1]/'assets/textures/devices';p.mkdir(parents=True,exist_ok=True)
im=Image.new('RGB',(512,256),(13,24,25));d=ImageDraw.Draw(im)
f='/usr/share/fonts/truetype/dejavu/DejaVuSansMono.ttf'
a=ImageFont.truetype(f,21);b=ImageFont.truetype(f,48);s=ImageFont.truetype(f,15)
d.text((20,15),'FIELD  /  SCAN',font=a,fill=(137,164,151));d.line((20,48,490,48),fill=(60,87,79),width=2)
d.text((21,63),'42.8',font=b,fill=(177,196,177));d.text((193,91),'REL',font=a,fill=(137,164,151))
d.text((345,64),'SIGNAL',font=s,fill=(137,164,151))
for i in range(7):d.rectangle((345+i*18,119-i*6,356+i*18,124),fill=(137,164,151) if i<5 else (42,64,57))
d.line((20,149,490,149),fill=(60,87,79),width=2)
for x in range(25,488,20):d.line((x,163,x,211),fill=(24,43,39))
pts=[(25+i*8,188+int(8*__import__('math').sin(i*.36)+3*__import__('math').sin(i*1.1))) for i in range(58)]
d.line(pts,fill=(123,161,139),width=2);d.text((20,227),'LOCAL   •   HOLD     [SCAN]',font=s,fill=(137,164,151));im.save(p/'field_readout.png')
