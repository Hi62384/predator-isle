#!/usr/bin/env python3
"""Record exact candidate evidence, without claiming visual approval or promotion."""
import hashlib,json
from pathlib import Path
root=Path(__file__).resolve().parents[2];a=root/'assets/manufactured/authoring';src=a/'source'
ids=['PipePistol','ScrapRevolver','SingleShotSurvivalRifle','ScrapShotgun','Musket','Blunderbuss']
def entry(p):return {'path':str(p.relative_to(root)),'sha256':hashlib.sha256(p.read_bytes()).hexdigest(),'bytes':p.stat().st_size} if p.is_file() else None
sources=['item_studio_handmade','lane_pipe_realism_fix','lane_scrap_revolver_fix','lane_shotguns_realism','final_historical_corrections','lane_handguns_realism','lane_m1911_realism','handgun_uv_finish','pack_realism_api','realism_api','asset_api','build_realistic_asset','render_candidate','create_handmade_finish']
d={'status':'Candidate only; no production promotion or blanket realism approval','sources':[entry(src/(s+'.py')) for s in sources],'assets':[]}
for ident in ids:
 row={'id':ident,'glb':entry(a/'output/glb'/f'{ident}.glb'),'blend':entry(a/'output/individual'/f'{ident}.blend'),'source_manifest':entry(a/'output/individual'/f'{ident}_manifest.json'),'source_qa':entry(a/'qa'/f'{ident}_mesh_validation.json'),'images':{v:entry(a/'previews'/f'{ident}_{v}.png') for v in ['threequarter','side','opposite','muzzle']},'visual_status':'Pending parent native review'}
 blend=a/'output/individual'/f'{ident}.blend'
 row['render_freshness']={v:(a/'previews'/f'{ident}_{v}.png').exists() and blend.exists() and (a/'previews'/f'{ident}_{v}.png').stat().st_mtime >= blend.stat().st_mtime for v in ['threequarter','side','opposite','muzzle']}
 manifest=a/'output/individual'/f'{ident}_manifest.json'
 row['exported_source_sha256']=json.loads(manifest.read_text()).get('source_sha256') if manifest.exists() else None
 d['assets'].append(row)
d['material_maps']=[entry(p) for p in sorted((src/'textures_handmade_candidate').glob('*.png'))]
p=root/'reports/revision/handmade_candidate_evidence.json';p.write_text(json.dumps(d,indent=2)+'\n');print(p)
