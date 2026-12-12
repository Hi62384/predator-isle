import sys,os,json,math,importlib,argparse
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent))
import bpy, bmesh
from mathutils import Vector
from asset_api import AssetAPI,ROOT
p=argparse.ArgumentParser();p.add_argument('--modules',default='lane_handguns,lane_rifles,lane_shotguns,lane_military');p.add_argument('--only',default='');p.add_argument('--name',default='Predator_Isle_Firearms_35');p.add_argument('--render',action='store_true');p.add_argument('--render-only',default='');p.add_argument('--export',action='store_true');p.add_argument('--load',default='');args=p.parse_args(sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else [])
bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
for c in list(bpy.data.collections):
    if c.users==0: bpy.data.collections.remove(c)
scene=bpy.context.scene; scene.unit_settings.system='METRIC';scene.unit_settings.scale_length=1.0
scene.render.engine='CYCLES';scene.cycles.device='CPU';scene.cycles.samples=64;scene.cycles.use_denoising=False
scene.render.threads_mode='FIXED';scene.render.threads=2
scene.render.image_settings.file_format='PNG';scene.render.image_settings.color_mode='RGBA';scene.render.film_transparent=True
scene.render.resolution_x=1200;scene.render.resolution_y=580;scene.render.resolution_percentage=100
scene.view_settings.view_transform='AgX'
if args.load:
    bpy.ops.wm.open_mainfile(filepath=args.load);records=json.loads((ROOT/'output'/f'{Path(args.load).stem}_manifest.json').read_text())['weapons']
else:
    api=AssetAPI()
    only=set(args.only.split(',')) if args.only else None
    for mod in args.modules.split(','):
        module=importlib.import_module(mod)
        print('BUILD_MODULE '+mod,flush=True)
        module.build_all(api,only=only)
    records=api.records

qa=[]
for record in records:
    aid=record['id']; col=bpy.data.collections[aid]; root=bpy.data.objects[aid+'__ROOT']; meshes=[o for o in col.objects if o.type=='MESH']
    coords=[o.matrix_world@v.co for o in meshes for v in o.data.vertices]
    minco=[min(v[k] for v in coords) for k in range(3)];maxco=[max(v[k] for v in coords) for k in range(3)]
    record['bounds_m']={'min':minco,'max':maxco,'size':[maxco[k]-minco[k] for k in range(3)]}
    record['triangles']=sum(x['triangles'] for x in record['parts']);record['mesh_count']=len(meshes)
    for obj in meshes:
        bm=bmesh.new();bm.from_mesh(obj.data)
        boundary=sum(e.is_boundary for e in bm.edges);nonmanifold=sum(not e.is_manifold for e in bm.edges);degenerate=sum(f.calc_area()<1e-12 for f in bm.faces);bm.free()
        uv=obj.data.uv_layers.active; uv_degenerate=0
        if uv:
            for poly in obj.data.polygons:
                pts=[uv.data[i].uv for i in poly.loop_indices]; area=abs(sum(pts[i].x*pts[(i+1)%len(pts)].y-pts[(i+1)%len(pts)].x*pts[i].y for i in range(len(pts))))*.5
                if area<1e-12: uv_degenerate+=1
        else: uv_degenerate=len(obj.data.polygons)
        qa.append({'asset':aid,'mesh':obj.name,'boundary_edges':boundary,'nonmanifold_edges':nonmanifold,'degenerate_faces':degenerate,'uv_layers':len(obj.data.uv_layers),'uv_degenerate_faces':uv_degenerate,'material_slots':len(obj.data.materials),'invalid_material_indices':sum(p.material_index>=len(obj.data.materials) for p in obj.data.polygons),'unit_scale':list(obj.scale),'pivot_motion':obj.get('motion')})
    if args.export:
        out=ROOT/'output'/'glb';out.mkdir(exist_ok=True)
        bpy.ops.object.select_all(action='DESELECT')
        for obj in col.objects: obj.select_set(True)
        root.location=(0,0,0);bpy.context.view_layer.update()
        bpy.ops.export_scene.gltf(filepath=str(out/(aid+'.glb')),export_format='GLB',use_selection=True,export_apply=True,export_animations=False,export_extras=True,export_yup=True,export_materials='EXPORT',export_cameras=False,export_lights=False)
    record['export_file']='glb/'+aid+'.glb' if args.export else None

manifest={'title':'Predator Isle — 35 fixed-configuration firearm game props','version':'1.0','status':'production candidate — visual game art, not manufacturing data','units':'metres','blender_axes':{'forward':'-Y','right':'X','up':'Z'},'gltf_axes':'glTF standard Y up; export converts Blender axes','configuration':'Complete fixed models; only gameplay animation parts are separate. No modular attachment interfaces.','weapons':records,'totals':{'weapons':len(records),'triangles':sum(x['triangles'] for x in records),'meshes':sum(x['mesh_count'] for x in records)}}
(ROOT/'output'/f'{args.name}_manifest.json').write_text(json.dumps(manifest,indent=2))
(ROOT/'qa'/f'{args.name}_mesh_validation.json').write_text(json.dumps(qa,indent=2))
print('QA_SUMMARY '+json.dumps({'meshes':len(qa),'nonmanifold':sum(x['nonmanifold_edges'] for x in qa),'degenerate':sum(x['degenerate_faces'] for x in qa),'uv_degenerate':sum(x['uv_degenerate_faces'] for x in qa)}),flush=True)

# Gallery layout is display-only. Each GLB was written with its root at zero.
for i,record in enumerate(records):
    root=bpy.data.objects[record['id']+'__ROOT'];root.location=(0,(i%5)*1.7,(i//5)*.60)
    root['gallery_grid_offset_only']=True
# Gallery lights are kept separately and never included in asset exports.
studio=bpy.data.collections.get('STUDIO_PREVIEW') or bpy.data.collections.new('STUDIO_PREVIEW')
if not studio.name in scene.collection.children: scene.collection.children.link(studio)
def studio_obj(obj):
    for c in list(obj.users_collection):c.objects.unlink(obj)
    studio.objects.link(obj)
world=bpy.data.worlds.new('Neutral studio') if not scene.world else scene.world;scene.world=world;world.use_nodes=True;world.node_tree.nodes['Background'].inputs[0].default_value=(.35,.39,.44,1);world.node_tree.nodes['Background'].inputs[1].default_value=.32
for name,loc,energy,size in [('Key softbox',(1.6,-1.2,1.9),150,2.3),('Rim strip',(-1,.4,1.5),200,1.8),('Front fill',(1.2,1.3,.4),50,1.6)]:
    bpy.ops.object.light_add(type='AREA',location=loc);obj=bpy.context.object;obj.name=name;obj.data.energy=energy;obj.data.shape='DISK';obj.data.size=size;obj.rotation_euler=(-obj.location).to_track_quat('-Z','Y').to_euler();studio_obj(obj)
bpy.ops.object.camera_add(location=(2,-.5,.65));camera=bpy.context.object;camera.name='Preview camera';camera.data.type='ORTHO';studio_obj(camera);scene.camera=camera
camera.location=(12,2.2,3.4);target=Vector((0,3.3,1.8));camera.rotation_euler=(target-camera.location).to_track_quat('-Z','Y').to_euler();camera.data.ortho_scale=8.5
# User opens on a useful organized collection overview in material-preview-compatible solid view.
for area in bpy.context.screen.areas if bpy.context.screen else []:
    if area.type=='VIEW_3D':
        area.spaces.active.shading.type='MATERIAL';area.spaces.active.region_3d.view_distance=8
        area.spaces.active.region_3d.view_location=(0,3.3,1.8)
        area.spaces.active.region_3d.view_rotation=Vector((1,-.12,.18)).to_track_quat('Z','Y')
# Embedded usage and provenance data.
text=bpy.data.texts.new('START_HERE — Predator Isle Firearms');text.write('PREDATOR ISLE / FIXED CONFIGURATION GAME-ART PACK\n\nMetres; -Y forward; X right; Z up. Weapon root local origin at visual receiver/grip.\nGallery root positions are display offsets only. GLB exports are centred at their local roots.\nEach collection contains one ROOT, combined Body mesh and named moving-part meshes.\nMoving part pivots and motion metadata are visual animation guides, not mechanical specifications.\nNo rigs or animations included. Surfaces use packed UV color textures and PBR materials.\nExternal prop shells only; not suitable for manufacturing or mechanical use.\nSee manifest, per-mesh QA and delivery README for budgets and documented limitations.\n')
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/'output'/(args.name+'.blend')),compress=True)
print('BLEND_SAVED '+args.name,flush=True)
if args.render:
    for record in records:
        if args.render_only and record['id'] not in args.render_only.split(','): continue
        aid=record['id'];root=bpy.data.objects[aid+'__ROOT'];old=root.location.copy();root.location=(0,0,0)
        for other in records:
            for obj in bpy.data.collections[other['id']].objects:obj.hide_render=(other['id']!=aid)
        b=record['bounds_m'];mid=Vector([(b['min'][k]+b['max'][k])*.5 for k in range(3)]);length=b['size'][1];height=b['size'][2]
        camera.location=mid+Vector((2,-.50,.58));camera.rotation_euler=(mid-camera.location).to_track_quat('-Z','Y').to_euler();camera.data.ortho_scale=max(length*1.16,height*2.45,.28)
        scene.render.filepath=str(ROOT/'previews'/(aid+'_perspective.png'));bpy.ops.render.render(write_still=True)
        camera.location=mid+Vector((2,0,.04));camera.rotation_euler=(mid-camera.location).to_track_quat('-Z','Y').to_euler();camera.data.ortho_scale=max(length*1.12,height*2.4,.28)
        scene.render.filepath=str(ROOT/'previews'/(aid+'_side.png'));bpy.ops.render.render(write_still=True)
        root.location=old
        print('RENDERED '+aid,flush=True)
print('PACK_COMPLETE '+str(len(records)),flush=True)
