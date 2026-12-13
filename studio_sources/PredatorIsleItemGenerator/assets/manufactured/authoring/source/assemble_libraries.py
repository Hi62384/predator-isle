"""Merge two already validated native cohorts; no geometry regeneration."""
import sys,json,hashlib,bpy,bmesh,math
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1];OUT=ROOT/'output'
base='Review_All27_Revision';other='Review_Military_Final'
bpy.ops.wm.open_mainfile(filepath=str(OUT/(base+'.blend')))
records=json.loads((OUT/(base+'_manifest.json')).read_text())['weapons']
rifle_records=json.loads((OUT/'Review_Rifles_Final_manifest.json').read_text())['weapons']
patch_records=json.loads((OUT/'Review_CriticalFixes_manifest.json').read_text())['weapons']
rifle_ids={r['id'] for r in rifle_records+patch_records}
for aid in rifle_ids:
    col=bpy.data.collections[aid]
    for obj in list(col.objects):bpy.data.objects.remove(obj,do_unlink=True)
    bpy.data.collections.remove(col)
records=[r for r in records if r['id'] not in rifle_ids]
more=json.loads((OUT/(other+'_manifest.json')).read_text())['weapons']
materials={m.name:m for m in bpy.data.materials}
with bpy.data.libraries.load(str(OUT/(other+'.blend')),link=False) as (src,dst):
    dst.collections=[r['id'] for r in more]
parent=bpy.data.collections['PREDATOR_ISLE_FIREARMS']
new_cols=list(dst.collections)
with bpy.data.libraries.load(str(OUT/'Review_Rifles_Final.blend'),link=False) as (src,dst):
    dst.collections=[r['id'] for r in rifle_records]
new_cols+=list(dst.collections)
with bpy.data.libraries.load(str(OUT/'Review_CriticalFixes.blend'),link=False) as (src,dst):
    dst.collections=[r['id'] for r in patch_records]
new_cols+=list(dst.collections)
for col in new_cols:
    parent.children.link(col)
    for obj in col.objects:
        if obj.type=='MESH':
            for slot in obj.material_slots:
                if slot.material:
                    base_name=slot.material.name.split('.')[0]
                    if base_name in materials:slot.material=materials[base_name]
records+=rifle_records+more+patch_records
assert len(records)==35 and len(set(r['id'] for r in records))==35
for m in list(bpy.data.materials):
    if m.users==0:bpy.data.materials.remove(m)
for image in list(bpy.data.images):
    if image.users==0:bpy.data.images.remove(image)
qa=[]
for i,r in enumerate(records):
    aid=r['id'];col=bpy.data.collections[aid];root=bpy.data.objects[aid+'__ROOT'];root.location=(0,0,0);bpy.context.view_layer.update()
    # Keep tile-texture UVs unchanged, add a unique second atlas across the entire
    # weapon's moving/fixed meshes for optional future texture baking.
    bpy.ops.object.select_all(action='DESELECT')
    meshes=[o for o in col.objects if o.type=='MESH']
    for o in meshes:
        o.select_set(True);o.data.uv_layers[0].name='TextureUV'
        if 'BakeAtlas' not in o.data.uv_layers:o.data.uv_layers.new(name='BakeAtlas',do_init=True)
        o.data.uv_layers.active_index=1
    bpy.context.view_layer.objects.active=meshes[0]
    bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.uv.select_all(action='SELECT')
    bpy.ops.uv.pack_islands(rotate=True,margin=.012)
    bpy.ops.object.mode_set(mode='OBJECT')
    for o in meshes:
        o.data.uv_layers.active_index=0;o.data.uv_layers[0].active_render=True
    coords=[]
    for obj in col.objects:
        if obj.type!='MESH':continue
        coords += [obj.matrix_world@v.co for v in obj.data.vertices]
        bm=bmesh.new();bm.from_mesh(obj.data);nonmanifold=sum(not e.is_manifold for e in bm.edges);degen=sum(f.calc_area()<1e-12 for f in bm.faces);bm.free()
        uv=obj.data.uv_layers.active;uvbad=0
        if uv:
            for p in obj.data.polygons:
                ps=[uv.data[j].uv for j in p.loop_indices];a=abs(sum(ps[j].x*ps[(j+1)%len(ps)].y-ps[(j+1)%len(ps)].x*ps[j].y for j in range(len(ps))))*.5
                if a<1e-12:uvbad+=1
        else:uvbad=len(obj.data.polygons)
        qa.append({'asset':aid,'mesh':obj.name,'nonmanifold_edges':nonmanifold,'degenerate_faces':degen,'uv_degenerate_faces':uvbad,'uv_layers':len(obj.data.uv_layers),'materials':len(obj.data.materials),'scale':list(obj.scale),'motion':obj.get('motion'),'axis':obj.get('motion_axis')})
    lo=[min(v[k] for v in coords) for k in range(3)];hi=[max(v[k] for v in coords) for k in range(3)]
    size=[hi[k]-lo[k] for k in range(3)];prior=r['bounds_m']['size'];assert max(abs(a-b) for a,b in zip(size,prior))<1e-4,(aid,size,prior)
    r['bounds_m']={'min':lo,'max':hi,'size':size}
    bpy.ops.object.select_all(action='DESELECT')
    for obj in col.objects:obj.select_set(True)
    bpy.ops.export_scene.gltf(filepath=str(OUT/'glb'/(aid+'.glb')),export_format='GLB',use_selection=True,export_apply=True,export_animations=False,export_extras=True,export_yup=True,export_materials='EXPORT',export_cameras=False,export_lights=False)
    r['export_file']='glb/'+aid+'.glb';root.location=(0,(i%5)*1.7,(i//5)*.60)
    print('ASSEMBLED '+aid,flush=True)
errors=sum(q['nonmanifold_edges']+q['degenerate_faces']+q['uv_degenerate_faces'] for q in qa)
assert errors==0,('Final mesh QA errors',errors)
source_files=['asset_api.py','build_pack.py','rifles.py','lane_handguns.py','lane_shotguns.py','lane_military.py']
provenance={f:hashlib.sha256((ROOT/'source'/f).read_bytes()).hexdigest() for f in source_files}
manifest={'title':'Predator Isle — 35 fixed-configuration firearm game props','version':'1.0','status':'visual and import validation in progress','units':'metres','blender_axes':{'forward':'-Y','right':'X','up':'Z'},'gltf_axes':{'forward':'+Z','right':'X','up':'Y'},'configuration':'Complete fixed models; only animation parts separate. No modular attachment interfaces.','uv_scheme':{'TextureUV':'Per-part packed 0–1 islands, shared tileable material textures; parts may overlap each other.','BakeAtlas':'Unique packed islands across all meshes of each weapon; reserved for future baking, not used by the supplied shared materials.'},'source_sha256':provenance,'weapons':records,'totals':{'weapons':35,'triangles':sum(r['triangles'] for r in records),'meshes':sum(r['mesh_count'] for r in records)}}
(OUT/'Predator_Isle_Firearms_35_manifest.json').write_text(json.dumps(manifest,indent=2))
(ROOT/'qa'/'Predator_Isle_Firearms_35_mesh_validation.json').write_text(json.dumps(qa,indent=2))
bpy.ops.object.select_all(action='DESELECT')
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'Predator_Isle_Firearms_35.blend'),compress=True)
print('MASTER_SAVED_35',flush=True)
