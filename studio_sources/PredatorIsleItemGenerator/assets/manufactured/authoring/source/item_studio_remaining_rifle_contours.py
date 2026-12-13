"""Bounded external furniture refinements, original fixed game-prop configurations.
Constructor modules remain unchanged; animation pivots and closed skins retained.
"""
import bpy, math
import item_studio_hunting as hunting
import lane_military_realism as military
from item_studio_hunting import _longgun_surface_finish
class _Weapon:
 def __init__(self,w):self.w=w
 def __getattr__(self,k):return getattr(self.w,k)
 def mesh(self,name,vertices,faces,**kw):
  aid=self.w.id
  if aid=='SingleShotBreakActionRifle' and name=='Slender walnut forearm':
   vertices,faces=hunting._loft([(-.087,.020,-.012,.043),(-.120,.021,-.015,.043),(-.250,.020,-.014,.042),(-.320,.019,-.010,.040),(-.337,.017,-.007,.037)],28,4,.58)
  if aid=='SingleShotBreakActionRifle' and name=='Forearm latch outline':
   vertices=[(x,y,z+.012)for x,y,z in vertices]
  if aid=='M14Rifle' and name=='Brown_handguard':
   vertices=[(x,y,.130*.86+(z-.130*.86)*.58)for x,y,z in vertices]
  if aid=='MP5' and name=='Tapered_tropical_handguard':
   vertices=[(x*.92,y,.110+(z-.110)*.78)for x,y,z in vertices]
  return self.w.mesh(name,vertices,faces,**kw)
 def line(self,name,points,radius,**kw):
  if self.w.id=='MP5' and name=='Handguard_mold_seam':
   # Seat subtle molding line on the revised side surface, not the old underside.
   sign=1 if points[0][0]>0 else -1
   points=[(sign*.0269,-.170,.0850),(sign*.0254,-.220,.0868),(sign*.0231,-.253,.0896)]
   radius=.0004
  return self.w.line(name,points,radius,**kw)
 def finish(self,*args,**kw):
  w=self.w
  if w.id in ('LeeEnfield','MP5'):
   for role,obs in w.parts.items():
    for ob in obs:
     if w.id=='MP5' and role!='magazine':continue
     inv=ob.matrix_world.inverted()
     for v in ob.data.vertices:
      co=ob.matrix_world@v.co
      if w.id=='LeeEnfield':
       t=max(0,min(1,(-co.y-.14)/.17));t=t*t*(3-2*t)
       co.x*=1-.10*t;co.z=.059+(co.z-.059)*(1-.14*t)
      else:co.z=.055+(co.z-.055)*.90
      v.co=inv@co
     ob.data.normals_split_custom_set([(0.,0.,0.)]*len(ob.data.loops));ob.data.update()
     bpy.ops.object.select_all(action='DESELECT');ob.select_set(True);bpy.context.view_layer.objects.active=ob
     m=ob.modifiers.new('Preserve exterior planes','WEIGHTED_NORMAL');m.keep_sharp=True;m.weight=40;bpy.ops.object.modifier_apply(modifier=m.name);ob.select_set(False)
  notes=args[0] if args else kw.get('notes','')
  return _longgun_surface_finish(w,notes+' Refined bounded furniture contour and calibrated surface grain. Exterior visual asset only.')
class _API:
 def __init__(self,a):self.a=a
 def __getattr__(self,k):return getattr(self.a,k)
 def weapon(self,*a,**kw):return _Weapon(self.a.weapon(*a,**kw))
def build_all(api,only=None):
 allowed=set(only or ('LeeEnfield','WinchesterLeverActionRifle','SingleShotBreakActionRifle','M14Rifle','MP5'))
 assert allowed <= {'LeeEnfield','WinchesterLeverActionRifle','SingleShotBreakActionRifle','M14Rifle','MP5'}
 a=_API(api);out=[]
 if allowed&{'M14Rifle','MP5'}:out+=military.build_all(a,only=allowed&{'M14Rifle','MP5'})
 if allowed&{'LeeEnfield','WinchesterLeverActionRifle','SingleShotBreakActionRifle'}:out+=hunting.build_all(a,only=allowed&{'LeeEnfield','WinchesterLeverActionRifle','SingleShotBreakActionRifle'})
 return out
