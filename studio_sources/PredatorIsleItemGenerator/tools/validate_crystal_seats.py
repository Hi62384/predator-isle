import bpy,json,math
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree
P=Path(__file__).resolve().parents[1];bpy.ops.wm.open_mainfile(filepath=str(P/'assets/crystal/Predator_Isle_Crystal_Equipment.blend'))
def tree(o):
 return BVHTree.FromPolygons([o.matrix_world@v.co for v in o.data.vertices],[list(p.vertices) for p in o.data.polygons])
def inside(t,p):
 d=Vector((.9123,.2731,.1467)).normalized();n=0
 for _ in range(100):
  hit,normal,index,dist=t.ray_cast(p,d,100)
  if hit is None:break
  n+=1;p=hit+d*1e-6
 return n%2==1
report=[]
for col in bpy.data.collections:
 roots=[o for o in col.objects if o.type=='EMPTY' and 'asset_id' in o]
 if not roots:continue
 r=roots[0];meshes=[o for o in r.children_recursive if o.type=='MESH'];seats=[o for o in meshes if 'Seated crystal retaining socket' in o.name];crystals=[o for o in meshes if o.get('component_id')=='crystal_module'];row={'id':r['asset_id'],'seats':[]}
 for seat in seats:
  t=tree(seat);corners=[seat.matrix_world@Vector(c) for c in seat.bound_box];lo=Vector([min(c[i] for c in corners) for i in range(3)]);hi=Vector([max(c[i] for c in corners) for i in range(3)]);center=(lo+hi)/2
  supports=[]
  for ob in meshes:
   if ob==seat or ob in crystals or 'Socket clamping lip' in ob.name:continue
   bt=tree(ob)
   for dx,dy in [(0,0),(.2,0),(-.2,0),(0,.2),(0,-.2)]:
    p=Vector((center.x+dx*(hi.x-lo.x),center.y+dy*(hi.y-lo.y),lo.z+.002))
    if inside(t,p) and inside(bt,p):supports.append(ob.name);break
  overlaps=[]
  for ob in crystals:
   bt=tree(ob);p=Vector((center.x,center.y,hi.z-.004))
   if inside(t,p) and inside(bt,p):overlaps.append(ob.name)
  row['seats'].append({'socket':seat.name,'support_volume_intersections':supports,'crystal_volume_intersections':overlaps,'passed':bool(supports and overlaps)})
 row['passed']=bool(seats) and all(s['passed'] for s in row['seats']);report.append(row)
(P/'reports/crystal_seat_contact_validation.json').write_text(json.dumps(report,indent=2));print('SEAT_CONTACTS',len(report),'FAILURES',[r['id'] for r in report if not r['passed']])
