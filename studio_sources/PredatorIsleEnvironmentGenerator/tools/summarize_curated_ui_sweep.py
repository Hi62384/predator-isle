#!/usr/bin/env python3
"""Summarize actual UI evidence without pretending numeric checks judge art."""
import argparse, json
from pathlib import Path
p=argparse.ArgumentParser();p.add_argument('directory');a=p.parse_args();d=Path(a.directory)
m=json.loads((d/'manifest.json').read_text());rows=m['records'];excess=[];bad=[]
for r in rows:
 b=r.get('actual_metadata',{}).get('performance_budget',{})
 if b.get('triangles_over_target') or b.get('surfaces_over_target'):
  excess.append({'id':r['prop_id'],'triangles':r['triangles'],'surfaces':r.get('surfaces'),'budget':b})
 if not r.get('export',{}).get('ok',False):bad.append(r['prop_id'])
report={'completed_records':len(rows),'errors':m['errors'],'failed_exports':bad,'planning_target_excesses':excess,'family_counts':{f:sum(r['family']==f for r in rows) for f in sorted({r['family'] for r in rows})},'scope':'Actual UI selection and GLB export only. Planning-target excesses need review; not art or native-platform acceptance.'}
(d/'summary.json').write_text(json.dumps(report,indent=2)+'\n');print(json.dumps(report,indent=2))
