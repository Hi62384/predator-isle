#!/usr/bin/env python3
"""Independent post-export closed-solid, grounding and attribute checks.
Run GeologyLowLodBudgetTests.gd first. Use --baseline for diagnostics only.
"""
from pathlib import Path
import hashlib
import json
import sys
ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / 'tools'))
from audit_geology_surface import audit
stage = 'baseline' if '--baseline' in sys.argv else 'final'
folder = ROOT / 'reports/geology_low_lod_096'
manifest = json.loads((folder / (stage + '.json')).read_text())
failures, records = [], []
for name, expected in manifest['source_sha256'].items():
    original = folder / (Path(name).stem + '.before.gd.txt')
    source = original if stage == 'baseline' and original.exists() else ROOT / name
    if hashlib.sha256(source.read_bytes()).hexdigest() != expected:
        failures.append('stale source evidence: ' + name)
for record in manifest['records']:
    if 'path' not in record:
        continue
    path = ROOT / record['path'].removeprefix('res://')
    result = audit(path)
    result.update(prop_id=record['prop_id'], quality=record['quality'], seed=record['seed'])
    for key in ('boundary_edges', 'nonmanifold_edges', 'inconsistent_directed_edges',
                'collapsed_after_weld', 'zero_area', 'inward_components', 'opposed_normals',
                'collapsed_uv_triangles'):
        if result[key]:
            failures.append(f'{path.name}: {key}={result[key]}')
    # Every isolated scatter stone must touch the attachment plane. Ore growths
    # may embed below that plane, but the whole prop must never float above it.
    if record['prop_id'].startswith('rock_'):
        if any(abs(c['bounds'][0][1]) > 1e-6 for c in result['components']):
            failures.append(path.name + ': ungrounded scatter component')
    elif result['bounds'][0][1] > 1e-6:
        failures.append(path.name + ': floating asset')
    if result['triangles'] != record['triangles']:
        failures.append(path.name + ': post-export triangle mismatch')
    records.append(result)
    print(path.name, 'closed=', result['closed_outward_pass'], 'triangles=', result['triangles'], flush=True)
report = {'stage': stage, 'source_sha256': manifest['source_sha256'],
          'scope': 'Independent actual GLB closed-solid, normal, UV, and attachment-plane audit; not visual approval',
          'records': records, 'failed': len(failures), 'failures': failures}
(folder / (stage + '_topology.json')).write_text(json.dumps(report, indent=2) + '\n')
print('GEOLOGY LOW LOD TOPOLOGY:', len(records), 'fixtures;', len(failures), 'failures')
for failure in failures:
    print('FAIL:', failure)
sys.exit(bool(failures) and stage != 'baseline')
