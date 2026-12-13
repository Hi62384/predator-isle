"""Assemble verified individual external props, preserving canonical roots at origin."""
import bpy,sys,json,hashlib,argparse
from pathlib import Path
from mathutils import Vector
ROOT=Path(__file__).resolve().parents[1]
p=argparse.ArgumentParser();p.add_argument('--name',default='Predator_Isle_Realistic_Firearms');p.add_argument('--ids',default='');args=p.parse_args(sys.argv[sys.argv.index('--')+1:])
bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
scene=bpy.context.scene;scene.name='Asset_Library';scene.unit_settings.system='METRIC';scene.unit_settings.scale_length=1
parent=bpy.data.collections.new('PREDATOR_ISLE_FIREARMS');scene.collection.children.link(parent);records=[];cols=[]
ids=args.ids.split(',') if args.ids else [p.stem for p in (ROOT/'output/individual').glob('*.blend')]
if 'M1911' not in ids:ids.insert(0,'M1911')
# Canonical materials compare actual packed image bytes, scalar inputs and links.
materials={};image_hashes={};canonical_images={}
def signature(m):
 if not m.use_nodes:return str(tuple(m.diffuse_color))
 nodes=[]
 for n in m.node_tree.nodes:
  vals=[]
  for socket in n.inputs:
   if hasattr(socket,'default_value'):
    value=socket.default_value
    try:value=tuple(round(float(x),7) for x in value)
    except TypeError:
     try:value=round(float(value),7)
     except (ValueError,TypeError):value=str(value)
    vals.append((socket.name,value))
  img=None
  if n.type=='TEX_IMAGE' and n.image:
   im=n.image
   if im.as_pointer() not in image_hashes:
    image_hashes[im.as_pointer()]=hashlib.sha256(bytes(im.packed_file.data)).hexdigest() if im.packed_file else im.filepath
   img=(image_hashes[im.as_pointer()],im.colorspace_settings.name)
  nodes.append((n.name,n.bl_idname,tuple(vals),img,getattr(n,'uv_map',None)))
 links=tuple(sorted((l.from_node.name,l.from_socket.name,l.to_node.name,l.to_socket.name) for l in m.node_tree.links))
 return str((sorted(nodes,key=lambda n:n[0]),links))
def deduplicate(col):
 image_hashes.clear()
 for o in col.objects:
  if o.type!='MESH':continue
  for slot in o.material_slots:
   m=slot.material
   if not m:continue
   key=(m.name.split('.')[0],signature(m))
   if key in materials:slot.material=materials[key]
   else:materials[key]=m
 # Share byte-identical packed image datablocks even when material aliases differ.
 for m in bpy.data.materials:
  if not m.use_nodes:continue
  for n in m.node_tree.nodes:
   if n.type!='TEX_IMAGE' or not n.image or not n.image.packed_file:continue
   im=n.image
   key=(hashlib.sha256(bytes(im.packed_file.data)).hexdigest(),im.colorspace_settings.name)
   if key in canonical_images:n.image=canonical_images[key]
   else:canonical_images[key]=im
 for m in list(bpy.data.materials):
  if m.users==0:bpy.data.materials.remove(m)
 for im in list(bpy.data.images):
  if im.users==0:bpy.data.images.remove(im)
for aid in ids:
 if aid=='M1911':
  path=ROOT/'realism_study/output/M1911_RealismStudy.blend';record=json.loads((ROOT/'realism_study/output/M1911_RealismStudy_manifest.json').read_text());cid='M1911_RealismStudy';record['status']='User-approved visual baseline 2026-10-27; original mesh and material data preserved';record['notes']=record['notes'].replace('visual acceptance remains pending.','visual direction approved by user 2026-10-27.')
 else:
  path=ROOT/'output/individual'/(aid+'.blend');record=json.loads((ROOT/'output/individual'/(aid+'_manifest.json')).read_text());cid=aid
 with bpy.data.libraries.load(str(path),link=False) as (src,dst):dst.collections=[cid]
 col=dst.collections[0];assert col is not None;parent.children.link(col);cols.append(col);records.append(record)
 root=next(o for o in col.objects if o.type=='EMPTY' and o.name.endswith('__ROOT'));root.location=(0,0,0)
 # Native geometry, material slots and moving pivots are not changed during append.
 root['canonical_origin']=True;root['visual_art_only']=True
 deduplicate(col)
# Each native collection stays at canonical origin. Separate gallery instances are display only.
gallery=bpy.data.scenes.new('Gallery');gallery.unit_settings.system='METRIC';gallery.unit_settings.scale_length=1
for i,(col,r) in enumerate(zip(cols,records)):
 b=r['bounds_m'];sz=b['size'];center=[(a+c)*.5 for a,c in zip(b['min'],b['max'])];display_scale=min(1.50/sz[1],.64/sz[2])
 ob=bpy.data.objects.new(r['id']+'__DISPLAY_INSTANCE',None);ob.instance_type='COLLECTION';ob.instance_collection=col;ob.scale=(display_scale,)*3;ob.location=(-center[0]*display_scale,(i%5)*1.85-center[1]*display_scale,(i//5)*.95-center[2]*display_scale);ob['display_only']=True;ob['normalized_display_scale']=display_scale;gallery.collection.objects.link(ob)
# Opening scene has clear spacing, originals available in Asset_Library scene.
bpy.context.window.scene=gallery
for area in bpy.context.screen.areas if bpy.context.screen else []:
 if area.type=='VIEW_3D':
  sp=area.spaces.active;sp.shading.type='MATERIAL';sp.region_3d.view_location=(0,3.7,max(0,(len(cols)//5)*.475));sp.region_3d.view_distance=9;sp.region_3d.view_rotation=Vector((1,-.07,.12)).to_track_quat('Z','Y')
text=bpy.data.texts.new('START_HERE');text.write('Predator Isle realistic fixed-configuration firearm game art\n\nGallery scene contains normalized-size display-only collection instances; never export their presentation scale. Asset_Library scene contains canonical weapons at origin, each in its own collection. Select a collection to isolate. All moving components are separate meshes with descriptive motion metadata and visual animation pivots. No rigs or animation clips are authored.\n\nMetres, Blender -Y forward, Z up; GLB export is +Z forward and Y up. Godot gameplay script may rotate asset root 180 degrees around Y for conventional -Z aiming.\n\nSurfaceUV uses shared original tiling PBR maps, not baked photographic textures. Revised weapons have unique reserved BakeAtlas UVs; approved M1911 original UVs are preserved. These external visual props contain no functional manufacturing interiors.\n')
manifest={'name':args.name,'status':'Revised art pack; per-asset review/QA records accompany delivery','units':'metres','canonical_scene':'Asset_Library','display_scene':'Gallery','display_scale':'Normalized presentation instances only; canonical assets and GLBs remain real-world metres','weapons':records,'totals':{'weapons':len(records),'triangles':sum(r['triangles'] for r in records)}}
(ROOT/'output'/(args.name+'_manifest.json')).write_text(json.dumps(manifest,indent=2));bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/'output'/(args.name+'.blend')),compress=True);print('ASSEMBLED '+str(len(records)),flush=True)
