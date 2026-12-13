"""Assert complete bracket after combining its intentional material-band seams."""
import json, hashlib
from pathlib import Path
root=Path(__file__).resolve().parents[1]
folder=root/'reports/organic_repair_096'
probe=json.loads((folder/'bracket_probe.json').read_text())
assert hashlib.sha256((root/'scripts/geometry/TreeVariantDetails.gd').read_bytes()).hexdigest()==probe['source_sha256'], 'stale bracket source'
rows=[]
for row in probe['records']:
    path=root/row['path'].removeprefix('res://')
    d=json.loads(path.with_suffix('.topology.json').read_text())
    assert d['sha256']==row['sha256']==hashlib.sha256(path.read_bytes()).hexdigest()
    mesh=next(m for m in d['meshes'] if m.get('name')=='COMBINED_ALL_NODES_WORLD_SPACE')
    for key in ['boundary_edges','nonmanifold_edges','inconsistent_directed_edges','collapsed_faces_after_weld','true_zero_area_faces']:
        assert mesh[key]==0, (path,key,mesh[key])
    assert len(mesh['components'])==1 and mesh['components'][0]['signed_volume_m3']>0
    rows.append({'path':str(path),'triangles':mesh['triangles'],'closed_outward_single_component':True})
(folder/'bracket_contract.json').write_text(json.dumps({'passed':True,'source_sha256':probe['source_sha256'],'records':rows,'limits':'Material-band seams combined; native appearance and attachment to tree still separately reviewed.'},indent=2))
print('TREE_BRACKET_CONTRACT',len(rows),'PASS')
