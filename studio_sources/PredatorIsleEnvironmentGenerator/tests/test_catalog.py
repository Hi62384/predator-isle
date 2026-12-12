#!/usr/bin/env python3
"""Data-only coverage and schema checks, deliberately not visual/model coverage claims."""
import json,re,sys,collections
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
load=lambda name:json.loads((ROOT/'definitions'/name).read_text())
props=load('props.json');biomes=load('biomes.json');resources=load('resources.json');assets=load('premade_assets.json');manifest=load('catalog_manifest.json')
errors=[]
def check(ok,message):
    if not ok:errors.append(message)
ids={d['prop_id']:d for d in props};bids={b['biome_id'] for b in biomes};rids={r['resource_id'] for r in resources}
check(len(ids)==len(props),'Duplicate prop IDs')
check(len(biomes)==36 and sum(not b['underground'] for b in biomes)==20 and sum(b['underground'] for b in biomes)==16,'Incorrect biome roster')
required=['prop_id','display_name','category','generation_method','generator_family','biome_tags','geology_tags','premade_asset_path','allowed_scale_range','generation_parameters','material_profile','collision_profile','placement_rules','resource_definition','interaction_type','damage_states','destruction_behavior','lod_profile']
for d in props:
    pid=d['prop_id']
    check(re.fullmatch('[a-z0-9_]+',pid) is not None,f'{pid}: malformed ID')
    check(all(k in d for k in required),f'{pid}: schema fields missing')
    check(d['generation_method'] in ['procedural','hybrid','premade'],f'{pid}: method')
    check(bool(d['biome_tags']) and set(d['biome_tags'])<=bids,f'{pid}: invalid/empty biome tags')
    check(d['allowed_scale_range'][0]>0 and d['allowed_scale_range'][1]>=d['allowed_scale_range'][0],f'{pid}: scale')
    check(len(d['damage_states'])>=3,f'{pid}: damage states')
    check(len(d['lod_profile']['levels'])>=3,f'{pid}: LOD levels')
    check(d['destruction_behavior']['terrain_excavation'] is False,f'{pid}: terrain edit')
    r=d['resource_definition']
    if r:
        for key in ['resource_type','maximum_resources','remaining_resources','hardness','richness','size','harvesting_requirements','current_condition','depletion_state','world_persistence_id','regeneration_rules']:
            check(key in r,f'{pid}: resource field {key}')
        check(0<=r['remaining_resources']<=r['maximum_resources'],f'{pid}: resource bounds')
    if d['generation_method']=='premade':check(bool(d['premade_asset_path']),f'{pid}: premade has no expected path')
    if d['premade_asset_path']:
        check(d['premade_asset_path'].endswith(('.glb','.gltf','.tscn')),f'{pid}: unsupported model format')
        check(d['asset_status']=='missing',f'{pid}: expected external asset falsely marked available')
    if d['generation_method']=='hybrid':check(bool(d['required_components']),f'{pid}: hybrid lacks component IDs')
for b in biomes:
    eligible={d['prop_id'] for d in props if b['biome_id'] in d['biome_tags']}
    check(set(b['prop_ids'])==eligible,f'{b["biome_id"]}: inverse registry mismatch')
    check(bool(eligible),f'{b["biome_id"]}: no eligible props')
check('surface_jungle' not in ids['tree_snow_covered_conifer']['biome_tags'],'Snow conifer in jungle')
for key in ['iron','copper','titanium','gold','silver','tin','aluminum_bauxite','lead','zinc','nickel','tungsten','uranium','coal','graphite','natural_bitumen','oil_bearing_rock','sulfur','quartz','flint_chert','limestone','gypsum','salt_halite','clay_bearing_rock','obsidian','pumice','basalt','granite','marble']:
    check(key in rids,f'Missing resource {key}')
    d=ids.get('ore_'+key,{})
    check('resource:'+key in d.get('geology_tags',[]),f'No independent geological gate: {key}')
    check(bool(d.get('generation_parameters',{}).get('applicable_node_shapes',[])),f'No shape presets: {key}')
check(ids['crystal_rainbow_prismatic_crystal']['placement_rules']['density_weight']<.05,'Prismatic not rare')
labels={label for d in props for label in d.get('source_labels',[d.get('source_label','')])}
matrix_path=ROOT/'docs'/'requirements_matrix.json'
source_count=0
if matrix_path.exists():
    matrix=json.loads(matrix_path.read_text())
    for group in matrix['catalog_groups']:
        for item in group['items']:
            source_count+=1;check(item['label'] in labels,f'Unregistered exact source label: {item["label"]}')
for a in assets:check(a['status']=='missing' and a['export_policy']=='block_when_missing',f'Invalid missing asset policy {a["asset_id"]}')
excluded=['Mountains','Hills','Valleys','Ravines','Canyons','Cliffs','Rivers','Lakes','Oceans','Cave tunnels','Cave chambers','Lava rivers','Underground lakes']
for label in excluded:check(label not in {d['display_name'] for d in props},f'Terrain-only feature registered: {label}')
report={'ok':not errors,'definition_count':len(props),'exact_source_entries_checked':source_count,'biomes':len(biomes),'resources':len(resources),'expected_missing_external_assets':len(assets),'methods':dict(collections.Counter(d['generation_method'] for d in props)),'errors':errors,'scope':'Data and source registration only; no geometry/render/model-availability claim.'}
print(json.dumps(report,indent=2))
(ROOT/'tests'/'catalog_validation.json').write_text(json.dumps(report,indent=2)+'\n')
sys.exit(bool(errors))
