"""Source-only contract and external-shape checks; intentionally never imports Blender."""
import importlib.util, math, collections, json
from pathlib import Path
p=Path(__file__).with_name('lane_military.py')
spec=importlib.util.spec_from_file_location('lane',p); lane=importlib.util.module_from_spec(spec); spec.loader.exec_module(lane)
MATS={'steel','steel_light','steel_dark','blued','stainless','aluminum','polymer','polymer_green','rubber','wood','wood_dark','rust','brass','cloth','paint_tan','paint_green','sight_white','sight_red'}
class Weapon:
 def __init__(self,a,id,label,cat): self.a=a; self.id=id; self.ops=[]; self.parts=set(); self.piv={}; self.points=[]; self.warnings=[]
 def add(self,kind,n,mat,part,pts=[]):
  assert mat in MATS,(self.id,n,mat)
  assert part in {'fixed','bolt','trigger','magazine'},(self.id,n,part)
  for pt in pts: assert len(pt)==3 and all(math.isfinite(v) for v in pt),(self.id,n,pt)
  self.parts.add(part); self.points.extend(pts); self.ops.append((kind,n))
 def mesh(self,n,vertices,faces,mat='steel',part='fixed',bevel=0,smooth=True,weighted=True):
  self.add('mesh',n,mat,part,vertices)
  edges=collections.Counter()
  for f in faces:
   assert len(f)>=3 and len(set(f))==len(f),(n,f)
   for i,j in zip(f,f[1:]+f[:1]): assert 0<=i<len(vertices) and 0<=j<len(vertices); edges[tuple(sorted((i,j)))]+=1
  assert set(edges.values())=={2},(self.id,n,'boundary/nonmanifold',collections.Counter(edges.values()))
 def box(self,n,c,s,mat='steel',bevel=.001,part='fixed',rotation=None):
  assert all(x>0 for x in s),(n,s)
  self.add('box',n,mat,part,[(c[i]+sgn*s[i]/2 if i==axis else c[i] for i in range(3)) for axis in []])
  self.points.extend([tuple(c[i]+sgn*s[i]/2 for i in range(3)) for sgn in (-1,1)])
 def profile(self,n,yz,width,x=0,mat='steel',bevel=.001,part='fixed'):
  assert len(yz)>=3 and width>0,(n,yz,width)
  self.add('profile',n,mat,part,[(x+sgn*width/2,y,z) for y,z in yz for sgn in (-1,1)])
  try:
   from shapely.geometry import Polygon
   pg=Polygon(yz)
   if not pg.is_valid:self.warnings.append(n+': invalid silhouette polygon')
  except ImportError:pass
 def cylinder(self,n,a,b,radius,mat='steel',vertices=24,part='fixed',radius2=None):
  assert radius>0 and sum((x-y)**2 for x,y in zip(a,b))>1e-12,(n,a,b,radius)
  self.add('cylinder',n,mat,part,[a,b])
 def tube(self,n,a,b,outer_radius,inner_radius,mat='steel',vertices=24,part='fixed'):
  assert 0<inner_radius<outer_radius,(n,inner_radius,outer_radius)
  self.cylinder(n,a,b,outer_radius,mat,vertices,part)
 def sphere(self,n,c,scale,mat='steel',part='fixed'):
  assert all(v>0 for v in scale),(n,scale)
  self.add('sphere',n,mat,part,[c])
 def line(self,n,pts,radius,mat='steel',part='fixed',closed=False):
  assert len(pts)>1 and radius>0,(n,pts)
  assert all(sum((a-b)**2 for a,b in zip(x,y))>1e-15 for x,y in zip(pts,pts[1:])),(n,'duplicate point')
  self.add('line',n,mat,part,pts)
 def pivot(self,p,xyz,axis='X',motion='rotation'):self.piv[p]=(xyz,axis,motion)
 def finish(self,notes=''):
  assert self.parts-{'fixed'}==self.piv.keys(),(self.id,self.parts,self.piv)
  assert self.parts=={'fixed','bolt','trigger','magazine'},(self.id,self.parts)
  dims=[round(max(p[i] for p in self.points)-min(p[i] for p in self.points),4) for i in range(3)]
  r={'id':self.id,'source_components':len(self.ops),'parts':sorted(self.parts),'coordinate_extent_xyz':dims,'warnings':self.warnings}
  self.a.records.append(r);return r
class API:
 def __init__(self):self.records=[]
 def weapon(self,id,label,cat):return Weapon(self,id,label,cat)
a=API();lane.build_all(a)
assert len(a.records)==8
b=API();lane.build_all(b,only={'MP5','AKM','M16A4'});assert len(b.records)==3
print(json.dumps({'scope':'source contract only; not native Blender or render QA','records':a.records},indent=2))
