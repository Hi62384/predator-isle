from pathlib import Path
import json,shutil
root=Path(__file__).resolve().parents[2];src=root/'tools/anatomy/downloads/system_assets';out=root/'assets/grooming';out.mkdir(exist_ok=True)
for name,sub,tex in [('crop','hair/short04/short04','short04_diffuse.png'),('long','hair/long01/long01','long01_diffuse.png'),('brows','eyebrows/eyebrow001/eyebrow001','eyebrow001.png'),('ponytail','hair/ponytail01/ponytail01','ponytail01_diffuse.png'),('braid','hair/braid01/braid01','braid01_diffuse.png'),('coily','hair/afro01/afro01','afro_diffuse.png')]:
 p=src/sub;vv=[];uv=[];faces=[]
 for line in p.with_suffix('.obj').read_text().splitlines():
  q=line.split()
  if not q:continue
  if q[0]=='v':vv.append(list(map(float,q[1:4])))
  if q[0]=='vt':uv.append([float(q[1]),1-float(q[2])])
  if q[0]=='f':
   f=[tuple(int(n)-1 for n in t.split('/')[:2]) for t in q[1:]]
   for i in range(1,len(f)-1):faces.append([f[0],f[i],f[i+1]])
 refs=[];weights=[];offsets=[];scales=[];active=False
 for line in p.with_suffix('.mhclo').read_text().splitlines():
  q=line.split()
  if not q or q[0].startswith('#'):continue
  if q[0] in ['x_scale','y_scale','z_scale']:scales.append([{'x_scale':0,'y_scale':1,'z_scale':2}[q[0]],int(q[1]),int(q[2]),float(q[3])/10])
  if q[0]=='verts':active=True;continue
  if active:
   try:
    if len(q)==1: r=[int(q[0])]*3;w=[1,0,0];o=[0,0,0]
    elif len(q)>=9:r=list(map(int,q[:3]));w=list(map(float,q[3:6]));o=[float(x)/10 for x in q[6:9]]
    else:continue
    refs.append(r);weights.append(w);offsets.append(o)
   except ValueError:active=False
 split={};rr=[];ww=[];oo=[];uu=[];ids=[]
 for f in faces:
  for v,t in f:
   if (v,t) not in split:
    split[v,t]=len(rr);rr.append(refs[v]);ww.append(weights[v]);oo.append(offsets[v]);uu.append(uv[t])
   ids.append(split[v,t])
 (out/f'{name}_proxy.json').write_text(json.dumps({'refs':rr,'weights':ww,'offsets':oo,'uv':uu,'indices':ids,'scales':scales},separators=(',',':')))
 shutil.copy2(p.parent/tex,out/f'{name}_texture.png')
 shutil.copy2(p.with_suffix('.mhclo'),out/f'{name}_SOURCE_LICENSE.mhclo')
 print(name,len(rr),len(ids)//3)
