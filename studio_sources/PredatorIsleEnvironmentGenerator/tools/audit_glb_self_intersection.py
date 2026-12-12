"""Blender BVH broad phase + explicit triangle intersection tests.
Use under guard: blender -b --python-exit-code1 -P script -- glb output [name_regex].
Excludes shared-edge neighbors, removes point-only contacts, includes coplanar
positive-area overlap. Diagnostic for structural wood, not intersecting leaf cards.
"""
import bpy,sys,json,re,math,hashlib
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree
args=sys.argv[sys.argv.index('--')+1:];path=Path(args[0]);out=Path(args[1]);pattern=re.compile(args[2] if len(args)>2 else 'trunk_and_branches')
bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False);bpy.ops.import_scene.gltf(filepath=str(path))
vertices=[];triangles=[];weld={};owners=[];tol=1e-7
for obj in bpy.context.scene.objects:
 if obj.type!='MESH' or not pattern.search(obj.name):continue
 obj.data.calc_loop_triangles();mapping=[]
 for v in obj.data.vertices:
  co=obj.matrix_world@v.co;key=tuple(round(x/tol) for x in co)
  if key not in weld:weld[key]=len(vertices);vertices.append(co)
  mapping.append(weld[key])
 for t in obj.data.loop_triangles:triangles.append(tuple(mapping[x] for x in t.vertices));owners.append(obj.name)
assert triangles,'No matching structural meshes'
bvh=BVHTree.FromPolygons(vertices,triangles,all_triangles=True,epsilon=1e-9);other=BVHTree.FromPolygons(vertices,triangles,all_triangles=True,epsilon=1e-9);pairs=sorted(set(tuple(sorted(p)) for p in bvh.overlap(other) if p[0]!=p[1]));hits=[];eps=1e-9

def segment_triangle(p,q,a,b,c):
 d=q-p;e1=b-a;e2=c-a;h=d.cross(e2);det=e1.dot(h)
 if abs(det)<1e-15:return None
 inv=1/det;s=p-a;u=inv*s.dot(h)
 if u < -eps or u > 1+eps:return None
 v=inv*d.dot(s.cross(e1))
 if v < -eps or u+v > 1+eps:return None
 t=inv*e2.dot(s.cross(e1))
 if eps < t < 1-eps:return p+d*t
 return None

def area2(poly):return abs(sum(poly[i][0]*poly[(i+1)%len(poly)][1]-poly[(i+1)%len(poly)][0]*poly[i][1] for i in range(len(poly))))*.5

def coplanar_overlap(a,b):
 normal=(a[1]-a[0]).cross(a[2]-a[0]);axis=max(range(3),key=lambda i:abs(normal[i]));indices=[i for i in range(3) if i!=axis];poly=[(v[indices[0]],v[indices[1]]) for v in a];clip=[(v[indices[0]],v[indices[1]]) for v in b]
 sign=1 if sum(clip[i][0]*clip[(i+1)%3][1]-clip[(i+1)%3][0]*clip[i][1] for i in range(3))>=0 else -1
 for i in range(3):
  aa,bb=clip[i],clip[(i+1)%3]
  def side(p):return sign*((bb[0]-aa[0])*(p[1]-aa[1])-(bb[1]-aa[1])*(p[0]-aa[0]))
  result=[]
  for k,p in enumerate(poly):
   q=poly[(k+1)%len(poly)];sp,sq=side(p),side(q)
   if sp>=0:result.append(p)
   if (sp>=0)!=(sq>=0):
    t=sp/(sp-sq);result.append((p[0]+t*(q[0]-p[0]),p[1]+t*(q[1]-p[1])))
  poly=result
  if len(poly)<3:return False
 return area2(poly)>1e-12

# Calibrate the broad+narrow phase against deliberately crossing test triangles.
calibration=[Vector(v) for v in [(-1,-1,0),(1,-1,0),(0,1,0),(0,0,-1),(0,0,1),(1,0,0)]]
cal_tris=[(0,1,2),(3,4,5)]
ca=BVHTree.FromPolygons(calibration,cal_tris,all_triangles=True);cb=BVHTree.FromPolygons(calibration,cal_tris,all_triangles=True)
assert any(x!=y for x,y in ca.overlap(cb)),'BVH missed known crossing triangles'
assert segment_triangle(calibration[3],calibration[4],*calibration[:3]) is not None,'Narrow phase missed known crossing'
for ia,ib in pairs:
 fa,fb=triangles[ia],triangles[ib];common=set(fa)&set(fb)
 if len(common)>=2:continue
 aa=[vertices[x] for x in fa];bb=[vertices[x] for x in fb];na=(aa[1]-aa[0]).cross(aa[2]-aa[0]);nb=(bb[1]-bb[0]).cross(bb[2]-bb[0]);hit=None
 if na.length_squared<1e-24 or nb.length_squared<1e-24:continue
 if abs(na.normalized().dot(nb.normalized()))>1-1e-8 and max(abs((v-aa[0]).dot(na.normalized())) for v in bb)<1e-8:
  if coplanar_overlap(aa,bb):hit=(sum(aa,Vector())+sum(bb,Vector()))/6
 else:
  for first,second in [(aa,bb),(bb,aa)]:
   for k in range(3):
    point=segment_triangle(first[k],first[(k+1)%3],*second)
    if point is not None and all((point-vertices[v]).length>1e-7 for v in common):hit=point;break
   if hit is not None:break
 if hit is not None:hits.append({'faces':[ia,ib],'objects':[owners[ia],owners[ib]],'point_blender_world':list(hit)})
r={'glb':str(path),'sha256':hashlib.sha256(path.read_bytes()).hexdigest(),'mesh_name_regex':pattern.pattern,'weld_tolerance':tol,'known_crossing_calibration_passed':True,'triangles':len(triangles),'bvh_candidate_pairs':len(pairs),'proper_nonadjacent_triangle_intersections':len(hits),'hits':hits,'note':'Shared-edge triangles excluded; shared-vertex contacts filtered; coplanar positive-area overlaps included. This is not visual acceptance.'};out.parent.mkdir(parents=True,exist_ok=True);out.write_text(json.dumps(r,indent=2));print('SELF_INTERSECTION_REPORT',len(hits),str(out))
