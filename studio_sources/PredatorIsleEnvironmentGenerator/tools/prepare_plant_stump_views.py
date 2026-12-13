"""Fixed explicit production-GLB views for plant/stump repair QA."""
import json,struct,pathlib
p=pathlib.Path(__file__).resolve().parents[1]/'reports/plant_stump_repair'
for f in (p/'glb').glob('*.glb'):
 id=f.stem;raw=f.read_bytes();n=struct.unpack_from('<I',raw,12)[0];g=json.loads(raw[20:20+n]);a=[g['accessors'][pr['attributes']['POSITION']] for m in g['meshes'] for pr in m['primitives']];lo=[min(x['min'][i] for x in a) for i in range(3)];hi=[max(x['max'][i] for x in a) for i in range(3)];center=[(lo[0]+hi[0])/2,-(lo[2]+hi[2])/2,(lo[1]+hi[1])/2];span=max(hi[i]-lo[i] for i in range(3))*1.2
 views=[{'name':'front','target':center,'span':span,'azimuth':-55,'elevation':15,'bare':False},{'name':'back','target':center,'span':span,'azimuth':125,'elevation':30,'bare':False}]
 if 'stump' in id:views.append({'name':'cut_closeup','target':[center[0],center[1],hi[1]*.84],'span':span*.55,'azimuth':-55,'elevation':38,'bare':False})
 if 'columnar' in id:views.append({'name':'elbow_closeup','target':[center[0],center[1],hi[1]*.53],'span':span*.56,'azimuth':-55,'elevation':15,'bare':False})
 if 'banana' in id:views.append({'name':'leaf_closeup','target':[center[0],center[1],hi[1]*.76],'span':span*.50,'azimuth':-55,'elevation':30,'bare':False})
 (p/f'{id}_input.json').write_text(json.dumps({'glb':str(f),'label':id+' repair validation; actual exported geometry','views':views,'exposure':1.0,'ground':True}))
