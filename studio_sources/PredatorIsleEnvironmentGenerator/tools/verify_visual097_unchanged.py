#!/usr/bin/env python3
"""Exact baseline payload verification; invoke under shared heavy guard after freeze."""
import argparse,hashlib,json,os,subprocess,tempfile
from pathlib import Path
from run_visual097_validation import ROOT,OUT,coverage,fingerprint

def main():
 ap=argparse.ArgumentParser();ap.add_argument('--baseline',default=str(ROOT/'build/baseline096'));ap.add_argument('--godot',default='/usr/local/bin/godot');a=ap.parse_args();baseline=Path(a.baseline).resolve();OUT.mkdir(parents=True,exist_ok=True)
 plan=coverage();defs={d['prop_id']:d for d in json.loads((ROOT/'definitions/props.json').read_text())}
 # Oak-derived presets intentionally change. Other retained species must remain exact.
 ids=plan['untouched_ids']+[i for i in plan['affected_ids'] if defs[i]['generator_family']=='tree' and defs[i].get('generation_parameters',{}).get('species')!='oak' and i not in ['tree_hollow_tree','tree_moss_covered_tree','tree_fungal_infested_tree','tree_dead_deciduous_tree']]
 before=fingerprint();runtime=Path(tempfile.mkdtemp(prefix='prop097_unchanged_'));env=os.environ.copy()
 for key in ['HOME','XDG_DATA_HOME','XDG_CONFIG_HOME','XDG_CACHE_HOME']:(runtime/key).mkdir();env[key]=str(runtime/key)
 def run(cmd,log):
  with log.open('w') as f:r=subprocess.run(cmd,env=env,cwd=ROOT,stdout=f,stderr=subprocess.STDOUT,timeout=300)
  assert r.returncode==0 and 'ERROR:' not in log.read_text(),str(log)
 # The baseline was extracted from released Source ZIP v6, not copied from current source.
 run([a.godot,'--headless','--path',str(baseline),'--editor','--import','--quit'],OUT/'baseline_import.log')
 probe=str(ROOT/'tests/UnchangedVisual097Probe.gd')
 for label,project in [('baseline',baseline),('candidate',ROOT)]:run([a.godot,'--headless','--path',str(project),'--script',probe,'--',str(OUT/(label+'_unchanged.json')),','.join(ids)],OUT/(label+'_unchanged.log'))
 old=json.loads((OUT/'baseline_unchanged.json').read_text())['rows'];new=json.loads((OUT/'candidate_unchanged.json').read_text())['rows'];errors=[]
 if len(old)!=len(new):errors.append('row count')
 for b,c in zip(old,new):
  if b!=c:errors.append({'id':c['id'],'seed':c['seed'],'quality':c['quality']})
 after=fingerprint();changed=[k for k in before.keys()|after.keys() if before.get(k)!=after.get(k)]
 baseline_hashes={str(p.relative_to(baseline)):hashlib.sha256(p.read_bytes()).hexdigest() for directory in ['scripts','assets','definitions','scenes'] for p in (baseline/directory).rglob('*') if p.is_file()}
 delta=[k for k in before.keys()|baseline_hashes.keys() if k not in ['project.godot','export_presets.cfg'] and before.get(k)!=baseline_hashes.get(k)]
 report={'passed':not errors and not changed,'ids':ids,'cases':len(new),'errors':errors,'source_hashes':before,'source_changed_during_run':changed,'baseline_runtime_delta':sorted(delta),'baseline_source_zip_sha256':'8980fcd59843023137890d9e71b31354b8be9a8bfd9380424b2468b12e5515d3','scope':'Exact parts vertices/indices/normals/UV/colors/material descriptors and assembly components at2seeds×3LODs for intentionally untouched routes. Material texture source identity is reported by runtime delta; rendered appearance and GPU viewer are separate.'}
 (OUT/'unchanged_equivalence.json').write_text(json.dumps(report,indent=2)+'\n');print('UNCHANGED_EQUIVALENCE',report['passed'],report['cases']);return 0 if report['passed'] else 1
if __name__=='__main__':raise SystemExit(main())
