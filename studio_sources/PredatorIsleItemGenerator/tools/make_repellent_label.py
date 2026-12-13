"""Original fictional game-prop label. No real-world product claims."""
from PIL import Image,ImageDraw,ImageFont
from pathlib import Path
P=Path(__file__).resolve().parents[1]
im=Image.new('RGB',(512,512),(188,193,168));d=ImageDraw.Draw(im)
f='/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf';font=lambda s:ImageFont.truetype(f,s)
d.rectangle((0,0,512,72),fill=(43,57,42));d.text((32,20),'PREDATOR ISLE',font=font(28),fill=(216,219,197))
for xy,text,size in [((32,114),'FIELD',52),((32,178),'REPELLENT',45),((34,273),'OUTDOOR SUPPLIES',22),((34,319),'INVENTORY  /  07',20),((34,446),'ISLE FIELD GOODS',18)]:d.text(xy,text,font=font(size),fill=(40,53,37) if size>=45 else (64,77,53))
d.line((32,251,478,251),fill=(82,94,66),width=3)
for i in range(36):
 x=320+i*4;d.rectangle((x,385,x+1+(i%3==0),441),fill=(58,69,48))
im.save(P/'assets/materials/repellent_label.png')
