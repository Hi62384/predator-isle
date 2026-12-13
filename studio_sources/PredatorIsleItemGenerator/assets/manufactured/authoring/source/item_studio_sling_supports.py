"""Minimal exterior sling-loop seating revision. Original contours remain untouched.
Only visual support shells are added; no functional mechanism or fabrication data.
"""
import importlib,math
from mathutils import Vector
SITES={
 'BoltActionHuntingRifle':[(.353,-.108,False),(-.283,-.021,True)],
 'LeeEnfield':[(.332,-.100,False),(-.351,-.017,False)],
 'SingleShotBreakActionRifle':[(.326,-.107,False)],
 'AWMSniperRifle':[(.388,-.065,False),(-.355,-.023,False)],
 'Musket':[(-.395,-.022,True)],
}
MODULES={'BoltActionHuntingRifle':'item_studio_hunting','LeeEnfield':'item_studio_remaining_rifle_contours','SingleShotBreakActionRifle':'item_studio_remaining_rifle_contours','AWMSniperRifle':'item_studio_awm_contour','Musket':'item_studio_handmade'}
class _Weapon:
 def __init__(self,w):self.w=w
 def __getattr__(self,k):return getattr(self.w,k)
 def finish(self,notes=''):
  w=self.w
  for index,(y,z,extend)in enumerate(SITES[w.id]):
   # Use the original stud finish, already calibrated by the owning art pass.
   old=[o for obs in w.parts.values()for o in obs if 'stud' in o.name.lower() and o.type=='MESH']
   mat=min(old,key=lambda o:abs(sum((o.matrix_world@v.co).y for v in o.data.vertices)/len(o.data.vertices)-y)).data.materials[0] if old else w.api.materials['steel_dark']
   def point(x,zz):
    if w.id=='LeeEnfield' and y<-.14:
     t=max(0,min(1,(-y-.14)/.17));t=t*t*(3-2*t)
     return(x*(1-.10*t),y,.059+(zz-.059)*(1-.14*t))
    return(x,y,zz)
   pieces=[('loop_cross_support',point(-.010,z-.005),point(.010,z-.005),.002),('stud_to_loop_support',point(0,z-.001),point(0,z-.006),.0023)]
   if extend:pieces.append(('forearm_surface_seat',point(0,z-.001),point(0,z+.014),.0025))
   for label,a,b,r in pieces:
    av,bv=Vector(a),Vector(b);axis=(bv-av).normalized()
    ref=Vector((1,0,0)) if abs(axis.x)<.8 else Vector((0,1,0))
    u=axis.cross(ref).normalized();v=axis.cross(u).normalized();ch=r*.08;n=12
    verts=[tuple(center+radius*(math.cos(i*math.tau/n)*u+math.sin(i*math.tau/n)*v)) for center,radius in [(av,r-ch),(av+axis*ch,r),(bv-axis*ch,r),(bv,r-ch)]for i in range(n)]
    faces=[tuple(reversed(range(n))),tuple(range(3*n,4*n))]
    for ring in range(3):
     for i in range(n):j=(i+1)%n;faces.append((ring*n+i,ring*n+j,(ring+1)*n+j,(ring+1)*n+i))
    obj=w.mesh('Sling_support_'+str(index)+'_'+label,verts,faces,mat='steel_dark',bevel=0,smooth=False,weighted=False)
    for face in obj.data.polygons:
     if len(face.vertices)==4:face.use_smooth=True
    obj.data.materials.clear();obj.data.materials.append(mat)
  return w.finish(notes+' Exterior sling support visually seated; original silhouette and pivots retained.')
class _API:
 def __init__(self,a):self.a=a
 def __getattr__(self,k):return getattr(self.a,k)
 def weapon(self,*a,**kw):return _Weapon(self.a.weapon(*a,**kw))
def build_all(api,only=None):
 selected=set(only or SITES);assert selected<=set(SITES);out=[]
 for id in sorted(selected):out+=importlib.import_module(MODULES[id]).build_all(_API(api),only={id})
 return out
