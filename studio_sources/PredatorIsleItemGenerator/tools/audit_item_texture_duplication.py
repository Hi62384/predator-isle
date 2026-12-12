import pathlib,json,struct,hashlib,collections
from PIL import Image
from io import BytesIO
ROOT=pathlib.Path(__file__).resolve().parents[1]
p=ROOT/'assets/manufactured'
groups=collections.defaultdict(list);pixels=collections.defaultdict(list);files=[]
for f in sorted(p.glob('*.glb')):
 b=f.read_bytes();n=struct.unpack_from('<I',b,12)[0];d=json.loads(b[20:20+n]);start=20+n+8;imagebytes=0
 for i,img in enumerate(d.get('images',[])):
  if 'bufferView' not in img:continue
  view=d['bufferViews'][img['bufferView']];x=b[start+view.get('byteOffset',0):start+view.get('byteOffset',0)+view['byteLength']]
  im=Image.open(BytesIO(x));h=hashlib.sha256(x).hexdigest();ph=hashlib.sha256(im.convert('RGBA').tobytes()).hexdigest()
  row={'file':f.name,'image':img.get('name',str(i)),'bytes':len(x),'size':list(im.size),'mode':im.mode,'encoded_sha256':h,'pixel_sha256':ph}
  groups[h].append(row);pixels[(im.size,ph)].append(row);imagebytes+=len(x)
 files.append({'file':f.name,'bytes':len(b),'embedded_image_bytes':imagebytes})
pnggroups=collections.defaultdict(list);ctexgroups=collections.defaultdict(list)
for f in p.glob('*.png'):
 b=f.read_bytes();pnggroups[hashlib.sha256(b).hexdigest()].append({'file':f.name,'bytes':len(b)})
for f in (ROOT/'.godot/imported').glob('*.ctex'):
 if not any(f.name.startswith(g['file'][:-4]+'_') for g in files):continue
 b=f.read_bytes();ctexgroups[hashlib.sha256(b).hexdigest()].append({'file':f.name,'bytes':len(b)})
def summary(g):
 return {'occurrences':sum(map(len,g.values())),'unique':len(g),'total_bytes':sum(x['bytes'] for a in g.values() for x in a),'deduplicated_bytes':sum(a[0]['bytes'] for a in g.values()),'exact_duplicate_bytes':sum(sum(x['bytes'] for x in a[1:]) for a in g.values()),'groups':[a for a in g.values() if len(a)>1]}
out={'glb_files':files,'embedded_encoded':summary(groups),'embedded_decoded':{'unique':len(pixels),'note':'RGBA pixel hash plus dimensions, ignoring encoding metadata'},'extracted_png':summary(pnggroups),'imported_ctex':summary(ctexgroups)}
(ROOT/'reports/independent/texture_duplication.json').write_text(json.dumps(out,indent=2))
print(json.dumps({k:{x:y for x,y in v.items() if x!='groups'} if isinstance(v,dict) else {'count':len(v),'bytes':sum(x['bytes'] for x in v)} for k,v in out.items()},indent=2))
