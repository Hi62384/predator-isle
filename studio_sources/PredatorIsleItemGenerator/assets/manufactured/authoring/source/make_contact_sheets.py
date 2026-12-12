from PIL import Image,ImageDraw,ImageFont
from pathlib import Path
import json,math
ROOT=Path(__file__).resolve().parents[1];PRE=ROOT/'previews';OUT=ROOT/'output'
fontpath='/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf'
font=ImageFont.truetype(fontpath,20);small=ImageFont.truetype(fontpath,14);head=ImageFont.truetype(fontpath,32)
records=json.loads((OUT/'Predator_Isle_Firearms_35_manifest.json').read_text())['weapons']
BG=(25,29,35);CARD=(35,40,48);TEXT=(228,234,240);MUTED=(155,168,183);ACC=(118,204,182)
def sheet(recs,name,title,cols=3,cellw=660,cellh=345):
    rows=math.ceil(len(recs)/cols);im=Image.new('RGB',(cols*cellw+48,rows*cellh+150),BG);d=ImageDraw.Draw(im)
    d.text((28,24),title,font=head,fill=TEXT);d.text((28,72),'PREDATOR ISLE  /  FIXED-CONFIGURATION GAME PROPS  /  metres  /  native model renders',font=small,fill=ACC)
    for i,r in enumerate(recs):
        x=24+(i%cols)*cellw;y=115+(i//cols)*cellh
        d.rounded_rectangle((x,y,x+cellw-14,y+cellh-14),radius=10,fill=CARD)
        p=PRE/(r['id']+'_perspective.png')
        if p.exists():
            art=Image.open(p).convert('RGBA');art.thumbnail((cellw-30,cellh-88),Image.Resampling.LANCZOS);im.paste(art,(x+(cellw-14-art.width)//2,y+10),art)
        d.text((x+18,y+cellh-65),r['label'],font=font,fill=TEXT)
        d.text((x+18,y+cellh-36),f"{r['triangles']:,} triangles   /   {r['mesh_count']} animation meshes   /   {r['bounds_m']['size'][1]:.3f} m OAL",font=small,fill=MUTED)
    im.save(OUT/name,optimize=True)
ids_hand=['PipePistol','ScrapRevolver','Glock17','Glock19','M1911','BerettaM9','DesertEagle','FNFiveSeven','SmithWesson686','ColtPython','RugerSuperRedhawk','SnubNoseRevolver']
hand=[r for r in records if r['id'] in ids_hand]
shot=[r for r in records if r['id'] in ['ScrapShotgun','DoubleBarrelShotgun','Remington870','Mossberg500','SawedOffDoubleBarrel','BenelliM4']]
mil=[r for r in records if r['id'] in ['MP5','Uzi','MAC10','AKM','M16A4','FAL','G36','M14Rifle']]
other=[r for r in records if r not in hand+shot+mil]
sheet(records,'Preview_Overview_35.jpg','35 complete firearm props',cols=5,cellw=500,cellh=275)
sheet(hand,'Preview_Handguns.jpg','Handguns / revolvers',cols=3)
sheet(other,'Preview_Historical_Hunting.jpg','Historical / hunting / marksman',cols=3)
sheet(shot,'Preview_Shotguns.jpg','Shotguns',cols=2,cellw=800,cellh=380)
sheet(mil,'Preview_Military.jpg','Military / submachine guns',cols=2,cellw=800,cellh=380)
# Individually composited representative renders retain a neutral viewing background.
for aid in ['Glock17','SmithWesson686','MP5','Remington870','WinchesterLeverActionRifle','AKM']:
    for kind in ['perspective','side']:
        p=PRE/(aid+'_'+kind+'.png')
        if p.exists():
            art=Image.open(p).convert('RGBA');im=Image.new('RGB',art.size,CARD);im.paste(art,(0,0),art);im.save(PRE/(aid+'_'+kind+'_studio.jpg'),quality=96)
print('CONTACT_SHEETS_CREATED')
