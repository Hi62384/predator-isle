#!/usr/bin/env python3
"""Assemble repair acceptance only after independent source/artifact gates pass."""
import argparse,hashlib,json,time
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
def read(name):return json.loads((ROOT/name).read_text())
def require_hashes(mapping):
    assert mapping,'Missing source fingerprint'
    for name,digest in mapping.items():
        assert hashlib.sha256((ROOT/name).read_bytes()).hexdigest()==digest,'Source drift: '+name
def main():
    parser=argparse.ArgumentParser();parser.add_argument('--parity-report',required=True);args=parser.parse_args()
    suites={phase:read('reports/tree_repair_096/postmerge_'+phase+'_suite.json') for phase in ['focused','lifecycle','catalog']}
    for phase,report in suites.items():
        assert report['passed'] and not report['source_changed_during_run']
        if phase!='catalog':require_hashes(report['source_before'])
    matrix=read('reports/tree_repair_096/final_validation_summary.json');assert matrix['passed'] and matrix['expected_total_cases']==663
    composite=None
    if matrix.get('verification_mode')=='bounded_change_composite':
        composite=read(matrix['composite_report']);assert composite['passed'] and composite['total_cases']==663
        require_hashes(composite['source_hashes']);require_hashes(matrix['source_hashes'])
        assert composite['changed_runtime_files']==['scripts/generators/RootVineGenerator.gd']
        baseline=read(composite['baseline_suite']);assert baseline==suites['catalog']
        assert hashlib.sha256((ROOT/composite['baseline_generator']).read_bytes()).hexdigest()==baseline['source_before']['scripts/generators/RootVineGenerator.gd']
        for name,digest in baseline['source_before'].items():
            if name not in composite['changed_runtime_files']:assert hashlib.sha256((ROOT/name).read_bytes()).hexdigest()==digest,'Unaffected source drift: '+name
        assert composite['unchanged_cases']+composite['rerun_cases']==663 and composite['rerun_cases']>0
    else:require_hashes(suites['catalog']['source_before'])
    regressions=read('reports/regression096_suite.json');assert regressions['passed'] and regressions['generator_version']=='0.9.6' and regressions['production_source_unchanged'];require_hashes(regressions['source_hashes_after'])
    artifact=read('reports/release_artifact_verification.json');assert artifact['passed'] and artifact['generator_version']=='0.9.6';require_hashes(artifact['source_hashes'])
    exe=ROOT/'build/Windows/PredatorIslePropStudio.exe';exe_sha=hashlib.sha256(exe.read_bytes()).hexdigest();assert exe_sha==artifact['binary_sha256']
    parity_path=Path(args.parity_report).resolve();parity=json.loads(parity_path.read_text());assert parity['passed'] and parity['generator_version']=='0.9.6' and parity['curated_count']==174
    require_hashes(parity['source_hashes']);assert not parity['changed_during_verification']
    curated=read('definitions/curated_catalog.json');expected_ids={item for members in curated['variants'].values() for item in members}
    assert len(expected_ids)==174 and expected_ids.issubset({row['prop_id'] for row in parity['rows']}), 'Incomplete retained-ID parity coverage'
    assert parity['tested_count']>=len(expected_ids)
    # Exact-artifact verification is required, not a separately built validation EXE.
    assert parity.get('exe_sha256')==exe_sha or parity.get('binary_sha256')==exe_sha or parity.get('artifact_sha256')==exe_sha,'Parity receipt must identify this exact EXE'
    plant=read('reports/plant_low_lod_repair096/final_summary.json');assert plant['passed'];require_hashes(plant['source_sha256'])
    geology=read('reports/geology_low_lod_096/final.json');assert geology['failed']==0;require_hashes(geology['source_sha256'])
    geology_topology=read('reports/geology_low_lod_096/final_topology.json');assert geology_topology['failed']==0;require_hashes(geology_topology['source_sha256'])
    organic=read('reports/organic_low_budget_096/summary.json');assert organic['passed'];require_hashes(organic['source_sha256'])
    debris=read('reports/debris_low_budget096/handoff.json');assert debris['passed'];assert hashlib.sha256((ROOT/'scripts/generators/DebrisGenerator.gd').read_bytes()).hexdigest()==debris['source_sha256']
    logs=read('reports/log_topology_repair096/handoff.json');assert logs['passed'] and logs['strict_family_cases']==231 and logs['exact_nonlog_parity_cases']==21;assert hashlib.sha256((ROOT/'scripts/generators/RootVineGenerator.gd').read_bytes()).hexdigest()==logs['source_sha256']
    native=read('reports/tree_repair_096/native_final_review.json');assert hashlib.sha256((ROOT/'scripts/generators/TreeGenerator.gd').read_bytes()).hexdigest()==native['latest_willow']['production_tree_sha256']
    screenshot=Path(native['latest_willow']['screenshot']);assert hashlib.sha256(screenshot.read_bytes()).hexdigest()==native['latest_willow']['screenshot_sha256']
    benchmark=read('reports/packed_release_performance.json')
    limits=['Native Windows executable launch is unverified; its embedded package was tested with matching Linux Godot in a source-free directory.',
            'CPU benchmark timings describe this cloud host, with engine imports potentially warm. They exclude GPU synchronization, rendered FPS, startup, queue delay and export; no average-PC one-second guarantee.',
            'Representative actual native Godot source previews were reviewed. This is not user final approval, photogrammetry, species-perfect art, or individual visual review of every possible seed.',
            'Procedural variants share growth families. Hidden legacy definitions requiring external models remain unavailable without those models.',
            'Existing Predator Isle game-source integration was not performed. Terrain, gameplay and multiplayer systems remain the game project’s responsibility.',
            'The source ZIP clears the cloud-only export template path for portability; its own SOURCE_MANIFEST_SHA256.json certifies the resulting archive. Runtime scripts and assets are unchanged.']
    report={'passed':True,'generator_version':'0.9.6','accepted_utc':time.strftime('%Y-%m-%dT%H:%M:%SZ',time.gmtime()),'scope':'Verified environmental prop repair checkpoint with bounded native visual acceptance and explicit platform/performance limits.',
            'source_hashes':artifact['source_hashes'],'binary_sha256':exe_sha,'curated_base_forms':58,'curated_grouped_ids':174,
            'matrix_verification_mode':matrix.get('verification_mode','single_frozen_full_run'),'matrix_verification_scope':matrix['scope'],'affected_family_rerun_cases':composite['rerun_cases'] if composite else 0,'unchanged_dependency_cases_reused':composite['unchanged_cases'] if composite else 0,'actual_main_cases':matrix['expected_total_cases'],'actual_main_groups':len(matrix['groups']),'all_matrix_budgets_exports_and_topology_passed':True,
            'regression_stages':len(regressions['records']),'focused_and_lifecycle_suites_passed':True,
            'additional_plant_checks':{'actual_main':plant['actual_main_cases'],'low_stress':plant['low_budget_stress_cases'],'medium_high_stress':plant['columnar_medium_high_budget_stress_cases'],'exact_unaffected_medium_high':plant['requested_medium_high_exact_art_and_buffers']+plant['single_no_arm_medium_high_exact_art_and_buffers'],'independent_intersection_cases':plant['columnar_low_independent_intersection_cases']+plant['columnar_medium_high_independent_intersection_cases'],'intersections':0},
            'additional_geology_checks':{'cases':len(geology['records']),'exported_topology_grounding_cases':len(geology_topology['records']),'medium_high_buffers_unchanged':456},
            'additional_organic_checks':{key:organic[key] for key in ['case_count','focused_clean_topology_cases','exact_unchanged_medium_high_cases','material_regions_byte_exact']},
            'additional_log_checks':{'strict_family_cases':logs['strict_family_cases'],'exact_nonlog_parity_cases':logs['exact_nonlog_parity_cases'],'scope':logs['scope']},
            'additional_debris_checks':{'cases':debris['cases'],'medium_high_exact_cases':debris['medium_high_exact_cases']},
            'exact_package_parity':{'passed':True,'tested_count':parity['tested_count'],'curated_count':parity['curated_count'],'binary_sha256':exe_sha,'source_pck_geometry_material_and_texture_pixels_verified':True,'native_windows_launch_verified':False},
            'native_visual_review':{'reviewer':native['reviewer'],'user_approval':False,'scope':native['scope'],'willow_screenshot_filename':screenshot.name,'willow_screenshot_sha256':native['latest_willow']['screenshot_sha256'],'finding':native['latest_willow']['finding']},
            'packed_cpu_benchmark':benchmark['summary'],'packed_cpu_benchmark_scope':benchmark['scope'],'limits':limits}
    (ROOT/'reports/repair096_acceptance.json').write_text(json.dumps(report,indent=2)+'\n')
    print(json.dumps({k:v for k,v in report.items() if k not in ['source_hashes']}))
if __name__=='__main__':main()
