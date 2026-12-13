"""Compare production source values and actual exported GLB texture pixels."""
import io,json,struct,re
from pathlib import Path
import numpy as np
from PIL import Image
ROOT=Path(__file__).resolve().parents[1]
DIR=ROOT/'reports/tree_rebuild/material_swatches'
source=json.loads((DIR/'source_materials.json').read_text())
data=(DIR/'tree_material_swatches.glb').read_bytes()
jl=struct.unpack_from('<I',data,12)[0]
doc=json.loads(data[20:20+jl]);binary=data[20+jl+8:]
checks=[]
def check(name,ok,detail=None):checks.append({'name':name,'passed':bool(ok),'detail':detail})
def pixels(slot):
    image=doc['images'][doc['textures'][slot['index']]['source']]
    view=doc['bufferViews'][image['bufferView']];offset=view.get('byteOffset',0)
    return np.asarray(Image.open(io.BytesIO(binary[offset:offset+view['byteLength']])))
def accessor(index):
    item=doc['accessors'][index];view=doc['bufferViews'][item['bufferView']]
    offset=view.get('byteOffset',0)+item.get('byteOffset',0)
    size={'VEC3':3,'VEC4':4,'SCALAR':1}[item['type']]
    dtype={5126:'<f4',5121:'u1',5123:'<u2'}[item['componentType']]
    a=np.frombuffer(binary,dtype=dtype,count=item['count']*size,offset=offset).reshape(-1,size)
    if item.get('normalized') and item['componentType']!=5126:a=a/np.iinfo(a.dtype).max
    return a
for record in source['records']:
    mat=next(m for m in doc['materials'] if re.fullmatch(re.escape(record['name'])+r'\d*',m.get('name','')))
    pbr=mat['pbrMetallicRoughness']
    check(record['name']+' valid unit-range baseColorFactor',all(0<=v<=1 for v in pbr['baseColorFactor']),pbr['baseColorFactor'])
    if record.get('vertex_color_linear'):
        idx=doc['materials'].index(mat)
        primitive=next(p for mesh in doc['meshes'] for p in mesh['primitives'] if p.get('material')==idx)
        actual=accessor(primitive['attributes']['COLOR_0'])
        check(record['name']+' COLOR_0 copied as linear values, not gamma converted',np.allclose(actual,record['vertex_color_linear'],atol=1/255),actual[0].tolist())
        check(record['name']+' native sRGB vertex flag explicitly false',record['vertex_color_is_srgb'] is False)
    check(record['name']+' sRGB factor is converted exactly once to glTF linear',np.allclose(pbr['baseColorFactor'],record['expected_glb_factor_linear'],atol=1e-6),pbr['baseColorFactor'])
    check(record['name']+' double-sided contract',mat.get('doubleSided',False)==record['double_sided'])
    if record['alpha_cutoff']>=0:
        check(record['name']+' alpha mask and cutoff',mat.get('alphaMode')=='MASK' and abs(mat.get('alphaCutoff',.5)-record['alpha_cutoff'])<1e-6)
    paths=record['textures']
    if 'albedo_texture_path' not in paths:continue
    original=np.asarray(Image.open(ROOT/paths['albedo_texture_path'].removeprefix('res://')))
    exported=pixels(pbr['baseColorTexture'])
    if original.shape[-1]==4:
        # Godot's intentional fix_alpha_border dilates RGB only into invisible
        # texels to avoid dark mip fringes; coverage and visible color stay exact.
        visible=original[...,3]>=round(record['alpha_cutoff']*255)
        check(record['name']+' alpha coverage pixels preserved',np.array_equal(original[...,3],exported[...,3]))
        check(record['name']+' visible sRGB albedo preserved',np.array_equal(original[...,:3][visible],exported[...,:3][visible]),{'transparent_rgb_dilation_is_expected':True})
    else:
        check(record['name']+' sRGB albedo pixels preserved',np.array_equal(original,exported))
    original=np.asarray(Image.open(ROOT/paths['roughness_texture_path'].removeprefix('res://')))
    exported=pixels(pbr['metallicRoughnessTexture'])
    check(record['name']+' linear roughness packed to G without gamma',np.array_equal(original,exported[...,1]))
    original=np.asarray(Image.open(ROOT/paths['normal_texture_path'].removeprefix('res://')))
    exported=pixels(mat['normalTexture'])
    check(record['name']+' tangent normal RG stays linear',np.array_equal(original[...,:2],exported[...,:2]))
    check(record['name']+' normal strength preserved',abs(mat['normalTexture'].get('scale',1)-record['normal_strength'])<1e-6)
    for slot in [pbr['baseColorTexture'],pbr['metallicRoughnessTexture'],mat['normalTexture']]:
        scale=slot.get('extensions',{}).get('KHR_texture_transform',{}).get('scale',[1,1])
        check(record['name']+' matching UV scale per PBR slot',np.allclose(scale,record['uv_scale']))
result={'passed':all(c['passed'] for c in checks),'scope':'Structural/material pixel parity only; native lighting appearance unverified','checks':checks}
(DIR/'tree_material_contract.json').write_text(json.dumps(result,indent=2)+'\n')
print('TREE_MATERIAL_CONTRACT',len(checks),'checks',sum(not c['passed'] for c in checks),'failures')
for c in checks:
    if not c['passed']:print(c)
raise SystemExit(0 if result['passed'] else 1)
