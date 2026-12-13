"""Uzi fine-grain wood and matte polymer; GLB vertex/UV/pivot bytes untouched."""
from pathlib import Path
from PIL import Image
import struct,json,io,hashlib
R=Path(__file__).resolve().parents[2]
for name in ['Uzi','MAC10']:
 src=R/'assets/manufactured'/f'{name}.glb';raw=src.read_bytes();n=struct.unpack_from('<I',raw,12)[0];d=json.loads(raw[20:20+n]);off=20+n;size=struct.unpack_from('<I',raw,off)[0];blob=bytearray(raw[off+8:off+8+size])
 def png(im):
  out=io.BytesIO();im.save(out,format='PNG');return out.getvalue()
 def texture(data):
  while len(blob)%4:blob.append(0)
  view=len(d['bufferViews']);d['bufferViews'].append({'buffer':0,'byteOffset':len(blob),'byteLength':len(data)});blob.extend(data)
  image=len(d['images']);d['images'].append({'bufferView':view,'mimeType':'image/png'})
  idx=len(d['textures']);d['textures'].append({'source':image,'sampler':0});return {'index':idx}
 def source_image(info):
  v=d['bufferViews'][d['images'][d['textures'][info['index']]['source']]['bufferView']]
  return Image.open(io.BytesIO(blob[v.get('byteOffset',0):v.get('byteOffset',0)+v['byteLength']])).convert('RGB')
 for m in d['materials']:
  m['doubleSided']=False;p=m['pbrMetallicRoughness'];key=m.get('name','').lower()
  if 'wood' in key and name=='Uzi':
   base=R/'assets/materials/photographic'
   p['baseColorTexture']=texture((base/'fine_grained_wood_col_1k.png').read_bytes());p['baseColorFactor']=[1,1,1,1]
   rough=Image.open(base/'fine_grained_wood_rough_1k.png').convert('L').point(lambda x: int(105+x*.23));packed=Image.merge('RGB',(Image.new('L',rough.size,255),rough,Image.new('L',rough.size,0)))
   p['metallicRoughnessTexture']=texture(png(packed));p['roughnessFactor']=1;p['metallicFactor']=0
   m['normalTexture']=dict(texture((base/'fine_grained_wood_nor_gl_1k.png').read_bytes()),scale=.12)
  if 'polymer' in key and 'metallicRoughnessTexture' in p:
   im=source_image(p['metallicRoughnessTexture']);r,g,b=im.split();g=g.point(lambda x:max(168,x));p['metallicRoughnessTexture']=texture(png(Image.merge('RGB',(r,g,b))));p['roughnessFactor']=1
 d['buffers'][0]['byteLength']=len(blob)
 while len(blob)%4:blob.append(0)
 js=json.dumps(d,separators=(',',':')).encode();js+=b' '*((-len(js))%4)
 result=struct.pack('<III',0x46546c67,2,28+len(js)+len(blob))+struct.pack('<II',len(js),0x4e4f534a)+js+struct.pack('<II',len(blob),0x004e4942)+blob
 dest=R/'assets/manufactured/authoring/output/glb'/f'{name}.glb';dest.write_bytes(result)
 print(name,hashlib.sha256(result).hexdigest())
