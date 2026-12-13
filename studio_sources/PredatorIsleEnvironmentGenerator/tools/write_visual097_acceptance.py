#!/usr/bin/env python3
"""Fail-closed acceptance assembler for the exact0.9.7 repair release.
Run only after final CPU, native-review and exact-binary parity gates complete.
"""
import hashlib,json,re,shutil,time
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
def load(path):return json.loads((ROOT/path).read_text())
def sha(path):return hashlib.sha256(path.read_bytes()).hexdigest()
def current(hashes):
 assert hashes,'Missing source fingerprints'
 for relative,digest in hashes.items():assert (ROOT/relative).is_file() and sha(ROOT/relative)==digest,'Source no longer matches receipt: '+relative
version=re.search(r'GENERATOR_VERSION = "([^"]+)"',(ROOT/'scripts/core/PropDNA.gd').read_text()).group(1);assert version=='0.9.7'
focused=load('reports/visual_repair097/postmerge_focused_suite.json');assert focused['passed'] and not focused['source_changed_during_run'];current(focused['source_before'])
matrix=load('reports/visual_repair097/validation.json');assert matrix['passed'] and matrix['total_cases']==532 and not matrix['source_changed_during_run'];composite=load('reports/visual_repair097/normal_correction_composite.json');assert composite['passed'] and composite['historical_matrix_sha256']==sha(ROOT/'reports/visual_repair097/validation.json') and not composite['strict_contract_waived'];current(composite['source_hashes'])
unchanged=load('reports/visual_repair097/unchanged_equivalence.json');assert unchanged['passed'] and unchanged['cases']==504;current(unchanged['source_hashes'])
hollow=load('reports/oak_taper097/hollow_budget_stage_stress.json');assert hollow['passed'] and len(hollow['rows'])==63;assert hollow['tree_sha']==sha(ROOT/'scripts/generators/TreeGenerator.gd') and hollow['skin_sha']==sha(ROOT/'scripts/geometry/WoodyJunctionGeometry.gd')
reg=load('reports/regression097_suite.json');assert reg['passed'] and reg['production_source_unchanged'] and len(reg['records'])==15;current(reg['source_hashes_after'])
native=load('reports/visual_repair097/native_review.json');assert native['status']=='bounded_visual_improvements_accepted_for_frozen_validation' and not native['user_final_acceptance'];current(native.get('accepted_source_hashes',native['reviewed_source_hashes']))
evidence=load('reports/visual_repair097/native/evidence_manifest.json')
for row in evidence['files']:assert sha(ROOT/row['file'])==row['sha256']
artifact=load('reports/release_artifact_verification.json');assert artifact['passed'] and artifact['generator_version']==version;current(artifact['source_hashes'])
parity=load('build/repair097_parity/verification.json');assert parity['passed'] and parity['generator_version']==version and parity['tested_count']==177 and parity['existing_binary_reused'] and not parity['excluded_family'];current(parity['source_hashes'])
exe=ROOT/'build/Windows/PredatorIslePropStudio.exe';binary_sha=sha(exe);assert binary_sha==parity['binary_sha256']==parity['binary_sha256_before']==artifact['binary_sha256']
shutil.copy2(ROOT/'build/repair097_parity/verification.json',ROOT/'reports/visual_repair097/exact_binary_parity.json')
paths=['reports/visual_repair097/'+n for n in ['coverage_plan.json','validation.json','unchanged_equivalence.json','postmerge_focused_suite.json','native_review.json','native/evidence_manifest.json','exact_binary_parity.json','normal_correction_build_guard.json','normal_correction_composite.json','matrix_guard.json','normal_export/manifest.json','normal_export/topology/summary.json','pre_normal_correction/RockGenerator.gd.txt']]
paths+=['reports/regression097_suite.json','reports/oak_taper097/hollow_budget_stage_stress.json','reports/oak_taper097/handoff.json','reports/oak_taper097/independent_audit_handoff.json','reports/cactus_realism097/handoff.json','reports/cactus_realism097/tests.json','reports/geology_realism097/handoff.json','reports/geology_realism097/winding_regression.json','reports/geology_realism097/normal_map_repair.json','reports/shading097/handoff.json']
paths += [row['file'] for row in evidence['files']]
for g in matrix['groups']:
 for name in ['manifest.json','topology/summary.json','generation.log','topology.log']:paths.append('reports/visual_repair097/'+g['name']+'/'+name)
for prop_id in ['rock_granite','ore_sulfur__ore_cluster','crystal_crystal_clusters','cave_stalagmites']:
 normal_contract_path='reports/visual_repair097/normal_export/'+prop_id+'_glb_strict_contract.json'
 assert load(normal_contract_path)['passed'],normal_contract_path
 paths.append(normal_contract_path)
paths=[p for p in paths if (ROOT/p).is_file()]
limits=['Native Windows launch unverified; exact embedded Windows EXE data was exercised using matching Linux Godot, not executed on Windows.','Cloud CPU performance does not establish average-PC timings, GPU frame rate, startup or export latency.','Representative actual native Godot views show bounded improvements; not user final approval, perfect realism, or individual art review of every seed/preset.','Old hollow oak seed6High retains14 fine terminal-twig contacts in structural diagnostics; no accepted cavity or large-limb fold failures.','Existing Predator Isle game source integration has not been performed.','Procedural species/geology presets share growth families; external manufactured/anatomical assets remain unsupplied.']
report={'passed':True,'generator_version':version,'created_utc':time.strftime('%Y-%m-%dT%H:%M:%SZ',time.gmtime()),'source_hashes':artifact['source_hashes'],'binary_sha256':binary_sha,'actual_ui_geometry_budget_cases':matrix['total_cases'],'geometry_matrix_carryforward':composite['scope'],'fresh_corrected_material_export_cases':4,'fresh_pre_post_geometry_equivalence_cases':177,'unchanged_baseline_payload_cases':unchanged['cases'],'hollow_age_budget_cases':len(hollow['rows']),'global_regression_stages':len(reg['records']),'exact_source_exe_glb_parity_cases':parity['tested_count'],'native_review':native,'historical_evidence':'0.9.6 receipts are historical only; they are not relabelled as0.9.7 execution. Untouched output equivalence is freshly proven against Source ZIP v6.','limits':limits,'included_report_paths':paths,'evidence_sha256':{p:sha(ROOT/p) for p in paths}}
(ROOT/'reports/repair097_acceptance.json').write_text(json.dumps(report,indent=2)+'\n');print('REPAIR097_ACCEPTANCE_PASS',binary_sha)
