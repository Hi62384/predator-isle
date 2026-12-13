"""Run independent full-GLB topology diagnostics and assert repaired biomass.
Includes material-seam and combined-node checks; no rendering/scene mutation.
"""
import json,subprocess,sys
from pathlib import Path
root=Path(__file__).resolve().parents[1];folder=root/'reports/organic_repair_096';manifest=json.loads((folder/'cable_probe.json').read_text());rows=[]
for record in manifest['records']:
 path=root/record['path'].removeprefix('res://');out=path.with_suffix('.topology.json')
 subprocess.run([sys.executable,str(root/'tools/audit_glb_topology.py'),str(path),'--output',str(out),'--combine-nodes'],check=True,stdout=subprocess.DEVNULL)
 data=json.loads(out.read_text());assert data['sha256']==record['sha256']
 failures=[]
 for mesh in data['meshes']:
  for key in ['boundary_edges','nonmanifold_edges','inconsistent_directed_edges','true_zero_area_faces']:
   if mesh[key]:failures.append(f'{mesh["name"]}: {key}={mesh[key]}')
  for component in mesh['components']:
   if component['signed_volume_m3']<=0:failures.append(f'{mesh["name"]}: non-outward closed component {component}')
 rows.append(dict(record,passed=not failures,failures=failures,topology=str(out)))
(folder/'closed_outward_exports.json').write_text(json.dumps({'passed':all(r['passed'] for r in rows),'records':rows,'note':'Closed/outward topology alone is not visual acceptance or absence of geometric self intersections.'},indent=2))
for r in rows:print(r['seed'],r['quality'],r['triangles'],r['raw_generation_ms'],'PASS' if r['passed'] else r['failures'])
sys.exit(0 if all(r['passed'] for r in rows) else 1)
