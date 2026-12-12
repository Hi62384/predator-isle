"""Render-geometry regression: a decorative closed recess must not be hidden by an exterior cap."""
import bpy,sys,json,argparse
from pathlib import Path
from mathutils import Vector
p=argparse.ArgumentParser();p.add_argument('--id',default='SmithWesson686');p.add_argument('--report',required=True);a=p.parse_args(sys.argv[sys.argv.index('--')+1:]);root=Path(__file__).resolve().parent.parent
bpy.ops.wm.open_mainfile(filepath=str(root/'output/individual'/(a.id+'.blend')))
y,z={'SmithWesson686':(-.178,.043),'ColtPython':(-.178,.043),'RugerSuperRedhawk':(-.270,.046),'SnubNoseRevolver':(-.115,.039)}[a.id]
origin=Vector((0,y-.02,z));direction=Vector((0,1,0));hits=[]
for obj in bpy.data.collections[a.id].objects:
 if obj.type!='MESH':continue
 inv=obj.matrix_world.inverted();local=inv@origin;vec=(inv.to_3x3()@direction).normalized()
 hit,point,normal,index=obj.ray_cast(local,vec)
 if hit:
  world=obj.matrix_world@point;distance=(world-origin).length
  mat=obj.data.materials[obj.data.polygons[index].material_index].name
  hits.append({'object':obj.name,'distance':distance,'material':mat})
hits.sort(key=lambda h:h['distance']);ok=bool(hits) and ('cavity' in hits[0]['material'].lower())
Path(a.report).write_text(json.dumps({'asset':a.id,'first_exterior_hit':hits[:3],'unoccluded_closed_visual_recess':ok},indent=2))
assert ok, hits[:3]
