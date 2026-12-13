"""Run with Blender through run_guarded.py. Arguments: fixture directories.
Checks each available WoodySkinRegressionProbe payload. This is a structural gate,
not a claim of visual realism or exhaustive coverage of arbitrary seeds.
"""
import ast
import collections
import hashlib
import json
from pathlib import Path
import runpy
import sys
import numpy as np

folders = sys.argv[sys.argv.index('--') + 1:]
assert folders, 'Expected one or more fixture directories'
script = Path(__file__).with_name('audit_woody_payload_intersections.py')
records = []
for folder in folders:
    for name in ['young_oak', 'mature_oak', 'old_oak', 'hollow_oak', 'pine', 'maple', 'birch', 'beech', 'willow', 'acacia', 'mangrove']:
        path = Path(folder) / (name + '.json')
        if not path.exists():
            continue
        output = path.with_name(name + '_strict_intersections.json')
        sys.argv = ['audit', '--', str(path), str(output)]
        runpy.run_path(str(script), run_name='__main__')
        data = json.loads(path.read_text())
        audit = json.loads(output.read_text())
        vertices = np.array(data['vertices'], dtype=np.float64)
        indices = np.array(data['indices'], dtype=np.int64).reshape(-1, 3)
        _, remap = np.unique(np.round(vertices, 7), axis=0, return_inverse=True)
        faces = remap[indices]
        edges = collections.Counter()
        directions = collections.Counter()
        parent = list(range(len(_)))
        def root(i):
            while parent[i] != i:
                parent[i] = parent[parent[i]]
                i = parent[i]
            return i
        for triangle in faces:
            for a, b in zip(triangle, np.roll(triangle, -1)):
                a, b = int(a), int(b)
                edges[min(a, b), max(a, b)] += 1
                directions[a, b] += 1
                parent[root(a)] = root(b)
        areas = np.linalg.norm(np.cross(vertices[indices[:, 1]] - vertices[indices[:, 0]], vertices[indices[:, 2]] - vertices[indices[:, 0]]), axis=1) * .5
        r = dict(case=str(path), triangles=len(indices), generation_ms=data['generation_ms'],
                 boundary_edges=sum(v == 1 for v in edges.values()),
                 nonmanifold_edges=sum(v > 2 for v in edges.values()),
                 directed_inconsistencies=sum(directions[a, b] != directions[b, a] for a, b in edges),
                 connected_components=len(set(root(int(i)) for i in np.unique(faces))),
                 zero_area_faces=int(np.sum(areas <= 1e-15)),
                 minimum_triangle_area_m2=float(areas.min()), minimum_y=float(vertices[:, 1].min()),
                 finite=bool(np.isfinite(vertices).all()),
                 proper_intersections=audit['proper_nonadjacent_triangle_intersections'],
                 payload_sha256=hashlib.sha256(path.read_bytes()).hexdigest(),
                 tree_source_sha256=data.get('tree_source_sha256'), profile_source_sha256=data.get('profile_source_sha256'), skin_source_sha256=data.get('skin_source_sha256'))
        r['passed'] = (r['finite'] and r['connected_components'] == 1 and r['minimum_y'] >= -1e-6
                       and all(r[k] == 0 for k in ['boundary_edges', 'nonmanifold_edges', 'directed_inconsistencies', 'zero_area_faces', 'proper_intersections']))
        spans = data.get('qa_spans', [])
        hard_hits, contacts = [], []
        for hit in audit['hits']:
            pair = [next((s for s in spans if s['start'] <= face < s['end']), {}) for face in hit['faces']]
            same_or_neighbor = bool(set([pair[0].get('a'), pair[0].get('b')]) & set([pair[1].get('a'), pair[1].get('b')]))
            if any(s.get('kind') != 'span' for s in pair) or same_or_neighbor:
                hard_hits.append(hit)
            else:
                local_diameters = []
                for span in pair:
                    points = np.array(ast.literal_eval(span['points']) if isinstance(span['points'], str) else span['points'])
                    point = np.array(hit['point_blender_world'])
                    best = (float('inf'), 0.0)
                    for k in range(len(points) - 1):
                        segment = points[k + 1] - points[k]
                        t = float(np.clip(np.dot(point - points[k], segment) / max(np.dot(segment, segment), 1e-20), 0, 1))
                        distance = float(np.linalg.norm(point - points[k] - segment * t))
                        radius = span['radii'][k] * (1 - t) + span['radii'][k + 1] * t
                        if distance < best[0]:
                            best = (distance, radius * 2)
                    local_diameters.append(best[1])
                contacts.append(dict(faces=hit['faces'], point=hit['point_blender_world'],
                                     local_branch_diameters_m=local_diameters,
                                     maximum_local_branch_diameter_m=max(local_diameters),
                                     minimum_local_branch_diameter_m=min(local_diameters)))
        r['hollow_shell_faces'] = data.get('metadata', {}).get('hollow_shell_faces', 0)
        r['hollow_expected'] = name == 'hollow_oak'
        r['local_fold_or_unclassified_intersections'] = len(hard_hits)
        r['separate_branch_contacts'] = len(contacts)
        r['separate_branch_contact_details'] = contacts
        r['large_limb_penetrations'] = sum(c['minimum_local_branch_diameter_m'] > .01 for c in contacts)
        r['terminal_twig_advisory_maximum_diameter_m'] = .01
        r['strict_intersection_free'] = r['proper_intersections'] == 0
        r['passed'] = (r['finite'] and r['connected_components'] == 1 and r['minimum_y'] >= -1e-6
                       and (not r['hollow_expected'] or r['hollow_shell_faces'] >= 3)
                       and all(r[k] == 0 for k in ['boundary_edges', 'nonmanifold_edges', 'directed_inconsistencies', 'zero_area_faces', 'local_fold_or_unclassified_intersections', 'large_limb_penetrations']))
        records.append(r)
    report = Path(folder) / 'structural_gate.json'
    own = [r for r in records if Path(r['case']).parent == Path(folder)]
    assert own, 'No fixture payloads in ' + folder
    report.write_text(json.dumps(dict(passed=all(r['passed'] for r in own), note='Only contacts involving a terminal twig <=10mm actual local diameter are visual-review advisories. Larger limb penetrations and local folds are hard failures. Missing span diagnostics remain hard failures.', cases=own), indent=2))
print('WOODY_STRUCTURAL_GATE', sum(r['passed'] for r in records), '/', len(records))
if not all(r['passed'] for r in records):
    raise RuntimeError('Woody structural regression failed; inspect structural_gate.json')
