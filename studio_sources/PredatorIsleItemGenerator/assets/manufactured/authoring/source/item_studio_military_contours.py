"""Bounded external silhouette corrections from visible photographic landmarks.
No internal engineering, attachment alternatives, or changes to original sources.
"""
import math,bpy
import lane_military_realism as military
from item_studio_integrity_longguns import _Weapon as _IntegrityG36
from item_studio_integrity_caps import _Weapon as _IntegrityCaps
from item_studio_hunting import _longgun_surface_finish

def _map(y,old,new):
 for a,b,c,d in zip(old,old[1:],new,new[1:]):
  if y<=b:return c+(y-a)*(d-c)/(b-a)
 return new[-1]+y-old[-1]
class _Weapon:
 def __init__(self,w):
  self.raw=w;self.base=(_IntegrityG36 if w.id=='G36' else _IntegrityCaps)(w)
 def __getattr__(self,k):return getattr(self.base,k)
 def mesh(self,name,vertices,faces,**kw):
  if self.raw.id=='AKM' and name in ('Lower_wood_handguard','Upper_wood_handguard'):
   lo=min(v[1]for v in vertices);hi=max(v[1]for v in vertices)
   cz=.08*.82 if name.startswith('Lower') else .149*.82
   vs=[]
   for x,y,z in vertices:
    t=(y-lo)/(hi-lo);weight=math.sin(math.pi*t)**.7
    vs.append((x*(1-.15*weight),y,cz+(z-cz)*(1-.24*weight)))
   vertices=vs
  return self.base.mesh(name,vertices,faces,**kw)
 def finish(self,*args,**kw):
  w=self.raw
  if w.id in ('FAL','G36'):
   old,new= (([-.630,-.474,-.198,.147,.438],[-.630,-.474,-.150,.105,.438]) if w.id=='FAL' else ([-.586,-.471,-.217,.148,.429],[-.586,-.471,-.180,.100,.429]))
   zscale=.92 if w.id=='FAL' else .94
   def pos(co):
    co.x*=.96;co.y=_map(co.y,old,new);co.z*=zscale;return co
   for role,obs in w.parts.items():
    for ob in obs:
     inv=ob.matrix_world.inverted()
     for v in ob.data.vertices:
      co=ob.matrix_world@v.co
      if role=='magazine':
       top=.065*.73 if w.id=='G36' else .060*.85
       co.z=top+(co.z-top)*.88
      v.co=inv@pos(co)
     ob.data.normals_split_custom_set([(0.,0.,0.)]*len(ob.data.loops));ob.data.update()
     bpy.ops.object.select_all(action='DESELECT');ob.select_set(True);bpy.context.view_layer.objects.active=ob
     mod=ob.modifiers.new('Preserve manufactured face planes','WEIGHTED_NORMAL');mod.keep_sharp=True;mod.weight=40
     bpy.ops.object.modifier_apply(modifier=mod.name);ob.select_set(False)
   from mathutils import Vector
   for p in w.pivots.values():p['position']=list(pos(Vector(p['position'])))
  notes=args[0] if args else kw.get('notes','')
  if w.id=='AKM':return _longgun_surface_finish(w,notes+' Bounded slimmer wooden forearm with material-aligned fine grain; fixed silhouette remains.')
  return self.base.finish(notes=notes+' Reference-led shorter receiver/longer tapered handguard proportions, modest reduced magazine silhouette. Fixed mechanical iron-only game version; no integrated optic.')
class _API:
 def __init__(self,a):self.a=a
 def __getattr__(self,k):return getattr(self.a,k)
 def weapon(self,*a,**kw):return _Weapon(self.a.weapon(*a,**kw))
def build_all(api,only=None):
 allowed=set(only or ('AKM','FAL','G36'));assert allowed <= {'AKM','FAL','G36'}
 return military.build_all(_API(api),only=allowed)
