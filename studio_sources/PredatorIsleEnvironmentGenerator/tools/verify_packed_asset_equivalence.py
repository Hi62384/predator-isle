#!/usr/bin/env python3
"""Guarded, isolated Windows-PCK source parity + portable GLB roundtrip audit.
This does NOT execute Windows code or establish rendered visual acceptance.
"""
import argparse, hashlib, io, json, os, re, struct, subprocess, tempfile, time
from PIL import Image
import numpy as np
from pathlib import Path
ROOT = Path(__file__).resolve().parents[1]
GODOT = '/usr/local/bin/godot'

def hashes():
    paths = [p for d in ('scripts','assets','definitions','scenes') for p in (ROOT/d).rglob('*') if p.is_file() and '__pycache__' not in p.parts]
    paths += [ROOT/'project.godot', ROOT/'export_presets.cfg']
    return {str(p.relative_to(ROOT)):hashlib.sha256(p.read_bytes()).hexdigest() for p in sorted(paths)}

def run(cmd, log, cwd=ROOT, env=None):
    with log.open('w') as stream: result=subprocess.run(cmd,cwd=cwd,env=env,stdout=stream,stderr=subprocess.STDOUT)
    text=log.read_text(errors='replace')
    if result.returncode or 'SCRIPT ERROR:' in text or 'ERROR:' in text: raise RuntimeError(f'{log}: exit={result.returncode}; inspect log')

def embedded_albedo_contract(path, materials):
    raw=path.read_bytes();n=struct.unpack_from('<I',raw,12)[0];doc=json.loads(raw[20:20+n]);binary=raw[28+n:]
    available=set();normal_rg=set();roughness_green=set();masked=0
    def pixels_at(slot):
        image=doc['images'][doc['textures'][slot['index']]['source']]
        assert 'bufferView' in image, 'External texture in portable GLB'
        view=doc['bufferViews'][image['bufferView']];start=view.get('byteOffset',0)
        return np.asarray(Image.open(io.BytesIO(binary[start:start+view['byteLength']])).convert('RGBA'))
    for material in doc.get('materials',[]):
        pbr=material.get('pbrMetallicRoughness',{})
        if 'normalTexture' in material:normal_rg.add(hashlib.sha256(pixels_at(material['normalTexture'])[...,:2].tobytes()).hexdigest())
        if 'metallicRoughnessTexture' in pbr:roughness_green.add(hashlib.sha256(pixels_at(pbr['metallicRoughnessTexture'])[...,1].tobytes()).hexdigest())
        slot=pbr.get('baseColorTexture')
        if not slot:continue
        image=doc['images'][doc['textures'][slot['index']]['source']]
        assert 'bufferView' in image, 'External texture in portable GLB'
        view=doc['bufferViews'][image['bufferView']];start=view.get('byteOffset',0)
        pixels=Image.open(io.BytesIO(binary[start:start+view['byteLength']])).convert('RGBA')
        available.add((pixels.width,pixels.height,hashlib.sha256(pixels.tobytes()).hexdigest()))
        if material.get('alphaMode')=='MASK':
            # Fully opaque source atlases may legitimately use MASK. Exact RGBA hash below checks preservation.
            masked+=1
    missing=[]
    for material in materials:
        normal=material.get('normal_pixels');roughness=material.get('roughness_export_pixels',material.get('roughness_pixels'))
        if normal and normal['rg_sha256'] not in normal_rg:missing.append('normal RG:'+material['name'])
        if roughness:
            channel=int(material.get('roughness_texture_channel',0))
            if channel<4 and roughness['channel_sha256'][channel] not in roughness_green:missing.append('roughness channel:'+material['name'])
        image=material.get('albedo_pixels')
        if image and (image['width'],image['height'],image['rgba_sha256']) not in available:
            missing.append(material['name'] or '<unnamed>')
    return missing,masked

def main():
    parser=argparse.ArgumentParser();parser.add_argument('--output',default='build/repair096_parity');parser.add_argument('--smoke',action='store_true');parser.add_argument('--expect-version');parser.add_argument('--exclude-family');parser.add_argument('--ids');parser.add_argument('--existing-exe',help='Verify this exact already-built PE/PCK without rebuilding or changing it');args=parser.parse_args()
    if args.expect_version:
        version=re.search(r'GENERATOR_VERSION = "([^"]+)"',(ROOT/'scripts/core/PropDNA.gd').read_text()).group(1)
        assert version==args.expect_version,(version,args.expect_version)
    out=(ROOT/args.output).resolve();out.mkdir(parents=True,exist_ok=True)
    run([GODOT,'--headless','--path',str(ROOT),'--editor','--import','--quit'],out/'import.log')
    before=hashes();(out/'source_hashes_before.json').write_text(json.dumps(before,indent=2))
    template=ROOT/'build/templates/windows_release_x86_64.exe'
    template_sha=hashlib.sha256(template.read_bytes()).hexdigest()
    assert template_sha=='91724f15024a3a545e28ccd83134403d31ce2323a38e51c95e4dfa282f732ab6', 'Official template identity changed'
    exe=Path(args.existing_exe).resolve() if args.existing_exe else out/'PredatorIslePropStudio_validation.exe'
    if not args.existing_exe:
        run([GODOT,'--headless','--path',str(ROOT),'--export-release','Windows Desktop',str(exe)],out/'pack.log')
    (out/'source_hashes_after_pack.json').write_text(json.dumps(hashes(),indent=2))
    assert exe.read_bytes()[:2]==b'MZ' and exe.read_bytes()[-4:]==b'GDPC'
    binary_sha_before=hashlib.sha256(exe.read_bytes()).hexdigest()
    isolated=Path(tempfile.mkdtemp(prefix='prop096_asset_parity_'))
    env=os.environ.copy()
    for key in ['HOME','XDG_DATA_HOME','XDG_CONFIG_HOME','XDG_CACHE_HOME']:
        p=isolated/key;p.mkdir();env[key]=str(p)
    probe=ROOT/'tools/PackedAssetEquivalenceProbe.gd'
    extra=['--smoke'] if args.smoke else []
    if args.exclude_family:extra += ['--exclude-family',args.exclude_family]
    if args.ids:extra += ['--ids',args.ids]
    run([GODOT,'--headless','--path',str(ROOT),'--script',str(probe),'--',str(out/'source'),*extra],out/'source.log',env=env)
    run([GODOT,'--headless','--path',str(isolated),'--main-pack',str(exe),'--script',str(probe),'--',str(out/'packed'),'--export',*extra],out/'packed.log',cwd=isolated,env=env)
    (out/'source_hashes_after_probes.json').write_text(json.dumps(hashes(),indent=2))
    source=json.loads((out/'source/probe.json').read_text());packed=json.loads((out/'packed/probe.json').read_text())
    errors=[];rows=[]
    if source['version'] != packed['version']:errors.append('Source/PCK generator version differs')
    if args.expect_version and packed['version'] != args.expect_version:errors.append('Packed generator version is not requested release version')
    if hashlib.sha256(exe.read_bytes()).hexdigest()!=binary_sha_before:errors.append('Exact EXE changed during verification')
    source_by_id={r['prop_id']:r for r in source['rows']}
    for row in packed['rows']:
        old=source_by_id.get(row['prop_id']);parity=old is not None and old['source']==row['source'] and old['dna']==row['dna'] and old['bounds_min']==row['bounds_min'] and old['bounds_size']==row['bounds_size']
        if not parity:errors.append(row['prop_id']+': source/PCK data differ')
        missing,mask_count=embedded_albedo_contract(out/'packed'/(row['prop_id']+'.glb'),row['source']['materials'])
        if missing:errors.append(row['prop_id']+': embedded texture pixel mismatch: '+str(missing))
        rtrip=row.get('roundtrip',{})
        if rtrip.get('triangles')!=row['source']['triangles']:errors.append(row['prop_id']+': GLB triangle loss')
        for field in ['bounds_min','bounds_size']:
            if not np.allclose(rtrip.get(field,[]),row['source'][field],rtol=1e-6,atol=1e-5):errors.append(row['prop_id']+': GLB bounds/grounding drift '+field)
        # Imported materials may be deduplicated; compare feature sets rather than resource IDs.
        keys=['transparency','cull_mode','normal_enabled','albedo_texture','normal_texture','roughness_texture']
        a={tuple(m[k] for k in keys) for m in row['source']['materials']}
        b={tuple(m[k] for k in keys) for m in rtrip.get('materials',[])}
        if a!=b:errors.append(row['prop_id']+': GLB material flags/textures differ')
        try:
            run(['python',str(ROOT/'tests/test_material_glb_contract.py'),str(out/'packed'/(row['prop_id']+'.glb')),'--skip-legacy-filename-source-check'],out/'packed'/(row['prop_id']+'_contract.log'))
        except RuntimeError as exc:errors.append(str(exc))
        rows.append({'prop_id':row['prop_id'],'curated_default':row['curated_default'],'family':row['family'],'source_pck_equal':parity,'roundtrip_material_features_equal':a==b,'triangles':row['source']['triangles']})
    if set(source_by_id)!={r['prop_id'] for r in packed['rows']}:errors.append('Different source/PCK ID sets')
    if source['raw_obj_sources']!=packed['raw_obj_sources']:errors.append('Raw OBJ companion hash mismatch')
    if source['compact_templates']!=packed['compact_templates']:errors.append('Compacted template payload source/PCK mismatch')
    block=(ROOT/'scripts/geometry/BotanicalGeometry.gd').read_text().split('static func compact_foliage',1)[1].split('var templates:',1)[0]
    whitelist=dict(re.findall(r'"([a-z0-9_]+)"\s*:\s*"([a-f0-9]{64})"',block))
    for name,digest in whitelist.items():
        if packed['raw_obj_sources'].get(name+'.obj.txt')!=digest:errors.append(name+': packed optimized parser whitelist mismatch')
        if packed['compact_templates'].get(name,{}).get('compiled_instances')!=1:errors.append(name+': optimized component did not compile in actual PCK')
    after=hashes(); changed=sorted(k for k in set(before)|set(after) if before.get(k)!=after.get(k))
    if changed:errors.append('Source changed during verification; affected checks require rerun')
    report={'passed':not errors,'generator_version':packed['version'],'curated_count':packed['curated_count'],'curated_base_count':packed['curated_base_count'],'tested_count':len(rows),'excluded_family':args.exclude_family,'errors':errors,'rows':rows,'source_hashes':before,'changed_during_verification':changed,'raw_obj_sources':packed['raw_obj_sources'],'compact_templates':packed['compact_templates'],'binary_path':str(exe),'existing_binary_reused':bool(args.existing_exe),'binary_sha256_before':binary_sha_before,'official_template_sha256':template_sha,'binary_sha256':hashlib.sha256(exe.read_bytes()).hexdigest(),'binary_bytes':exe.stat().st_size,'isolated_cwd':str(isolated),'native_windows_verified':False,'rendered_appearance_verified':False,'scope':'Exact current source vs isolated official Windows-template embedded PCK: geometry arrays, transforms, material parameters and decompressed texture pixels. All packed GLBs exported/reimported with topology counts, material features and embedded normal contract.'}
    (out/'verification.json').write_text(json.dumps(report,indent=2)+'\n')
    print(json.dumps({k:v for k,v in report.items() if k not in ('rows','source_hashes','raw_obj_sources')}));return bool(errors)
if __name__=='__main__':raise SystemExit(main())
