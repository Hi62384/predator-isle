#!/usr/bin/env python3
"""Fail-closed role/pivot preservation check against untouched original ItemStudio GLBs."""
import sys,json,struct
from pathlib import Path
root=Path(__file__).resolve().parents[2];assets=root/'assets/manufactured'
def read(p):
 b=p.read_bytes();return json.loads(b[20:20+struct.unpack_from('<I',b,12)[0]])
def roles(d):
 return {n['extras']['part_role']:{k:n.get(k) for k in ['translation','rotation','scale','matrix']}|{'axis':n['extras'].get('motion_axis'),'motion':n['extras'].get('motion')} for n in d['nodes'] if 'mesh'in n and 'part_role'in n.get('extras',{})}
errors=[];checked=[]
for ident in (sys.argv[1:] or ['PipePistol','ScrapRevolver','SingleShotSurvivalRifle','ScrapShotgun','Musket','Blunderbuss']):
 try:
  baseline=roles(read(assets/(ident+'.glb')));candidate=roles(read(assets/'authoring/output/glb'/(ident+'.glb')))
  if baseline!=candidate:errors.append({'id':ident,'baseline':baseline,'candidate':candidate})
  checked.append(ident)
 except Exception as e:errors.append({'id':ident,'error':str(e)})
p=root/'reports/revision/handmade_role_pivot_audit.json';p.write_text(json.dumps({'checked':checked,'errors':errors,'passed':not errors},indent=2)+'\n');print(p, 'PASS' if not errors else 'FAIL');raise SystemExit(bool(errors))
