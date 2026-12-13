"""Production art material and UV wrapper. Accepted M1911 native file stays untouched."""
import math,bpy
from realism_api import RealismAPI,StudyWeapon,bounded_cleanup,image_node,STUDY
from asset_api import Weapon

class PackWeapon(StudyWeapon):
 def finish(self,notes=''):
  record=Weapon.finish(self,notes)
  repairs=[]
  for obj in self.collection.objects:
   if obj.type!='MESH':continue
   repairs.append(bounded_cleanup(obj))
   uv=obj.data.uv_layers.active;uv.name='SurfaceUV'
   # Original smart projection is retained as an editable per-part atlas.
   bake=obj.data.uv_layers.new(name='BakeAtlas',do_init=True)
   for poly in obj.data.polygons:
    mat=obj.data.materials[poly.material_index];wood=any(t in mat.name.lower() for t in ('wood','walnut'))
    for li in poly.loop_indices:
     v=obj.matrix_world@obj.data.vertices[obj.data.loops[li].vertex_index].co
     n=poly.normal
     if abs(n.x)>=max(abs(n.y),abs(n.z)):xy=(-v.y,v.z)
     elif abs(n.z)>=abs(n.y):xy=(-v.y,v.x)
     else:xy=(v.x,v.z)
     # Wood grain follows the long stock axis; broad UV extent avoids tiny grain.
     if wood:uv.data[li].uv=(xy[1]/.12,xy[0]/.70)
     else:uv.data[li].uv=(xy[0]/.25,xy[1]/.25)
   obj.data.uv_layers.active_index=0;uv.active_render=True
   obj.data.calc_loop_triangles()
   for p in record['parts']:
    if p['name']==obj.name:p['vertices']=len(obj.data.vertices);p['triangles']=len(obj.data.loop_triangles)
  record['bounded_topology_repair']=repairs
  record['uv_scheme']='SurfaceUV material-aligned tileable maps; BakeAtlas unique per-part unwrap for future texturing. No authored animations.'
  return record

class PackRealismAPI(RealismAPI):
 def __init__(self):
  super().__init__()
  for name in ('polymer','polymer_green','rubber','cloth','paint_green','paint_tan','rust','brass','aluminum'):
   m=self.materials[name];bs=m.node_tree.nodes.get('Principled BSDF');links=m.node_tree.links
   for suffix,space,socket in [('roughness','Non-Color','Roughness')]:
    path=STUDY/'textures'/(name+'_'+suffix+'.png')
    if path.exists():n=image_node(m,path,space);links.new(n.outputs['Color'],bs.inputs[socket])
   path=STUDY/'textures'/(name+'_normal.png')
   if path.exists():
    n=image_node(m,path,'Non-Color');nm=m.node_tree.nodes.new('ShaderNodeNormalMap');nm.inputs['Strength'].default_value=.22 if name.startswith('polymer') else .12;links.new(n.outputs['Color'],nm.inputs['Color']);links.new(nm.outputs['Normal'],bs.inputs['Normal'])
 def weapon(self,asset_id,label,category):return PackWeapon(self,asset_id,label,category)
