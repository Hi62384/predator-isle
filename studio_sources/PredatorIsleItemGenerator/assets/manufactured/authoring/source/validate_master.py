import bpy,sys,json,hashlib,bmesh,math
from pathlib import Path
R=Path(__file__).resolve().parents[1];name=sys.argv[-1];bpy.ops.wm.open_mainfile(filepath=str(R/'output'/(name+'.blend')))
manifest=json.loads((R/'output'/(name+'_manifest.json')).read_text());errors=[];rows=[]
for r in manifest['weapons']:
 aid=r['id'];col=bpy.data.collections.get(aid)
 if not col:errors.append('missing collection '+aid);continue
 roots=[o for o in col.objects if o.type=='EMPTY' and o.name.endswith('__ROOT')]
 if len(roots)!=1:errors.append('root count '+aid);continue
 root=roots[0]
 if root.location.length>1e-8:errors.append('noncanonical root '+aid)
 meshes=[o for o in col.objects if o.type=='MESH'];tris=0
 for o in meshes:
  o.data.calc_loop_triangles();tris+=len(o.data.loop_triangles)
  if not o.data.uv_layers:errors.append('no UV '+o.name)
  if not o.parent:errors.append('no parent '+o.name)
  for slot in o.material_slots:
   if slot.material is None:errors.append('missing material '+o.name)
 rows.append({'asset':aid,'meshes':len(meshes),'triangles':tris,'root_origin':list(root.location)})
 if tris!=r['triangles']:errors.append('triangle mismatch '+aid)
for im in bpy.data.images:
 if im.source=='FILE' and not im.packed_file:errors.append('unpacked '+im.name)
instances=[o for o in bpy.data.scenes['Gallery'].objects if o.instance_type=='COLLECTION']
if len(instances)!=len(rows):errors.append('gallery count')
report={'file':name+'.blend','weapons':len(rows),'meshes':sum(r['meshes'] for r in rows),'triangles':sum(r['triangles'] for r in rows),'packed_images':sum(bool(i.packed_file) for i in bpy.data.images),'materials':len(bpy.data.materials),'gallery_instances':len(instances),'rows':rows,'errors':errors}
(R/'qa'/(name+'_native_verification.json')).write_text(json.dumps(report,indent=2));print('MASTER_VERIFICATION '+json.dumps(report),flush=True);assert not errors,errors
