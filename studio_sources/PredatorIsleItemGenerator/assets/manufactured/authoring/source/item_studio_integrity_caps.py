"""Source-only shading boundaries on three existing exterior game props.
Keep curved skins smooth, terminate smoothing at true axial/rim caps.
No topology/winding workaround, no global double-sided materials.
"""
import bpy
import item_studio_shotguns as shotguns
import lane_military_realism as military
class _Weapon:
 def __init__(self,w):self.w=w
 def __getattr__(self,k):return getattr(self.w,k)
 def mesh(self,name,vertices,faces,**kw):
  obj=self.w.mesh(name,vertices,faces,**kw)
  axis=None
  if self.w.id=='AKM' and name=='Curved_steel_magazine':axis=2
  if self.w.id=='FAL' and name=='Tapered_handguard':axis=1
  if self.w.id=='BenelliM4' and name=='formed_trigger_guard':axis=2
  if axis is not None:
   for p in obj.data.polygons:
    cs=[obj.data.vertices[i].co[axis] for i in p.vertices]
    if max(cs)-min(cs)<1e-7:p.use_smooth=False
   obj.data.normals_split_custom_set([(0.,0.,0.)]*len(obj.data.loops));obj.data.update()
  return obj
class _API:
 def __init__(self,a):self.a=a
 def __getattr__(self,k):return getattr(self.a,k)
 def weapon(self,*a,**kw):return _Weapon(self.a.weapon(*a,**kw))
def build_all(api,only=None):
 allowed=set(only or ('AKM','FAL','BenelliM4'));assert allowed <= {'AKM','FAL','BenelliM4'}
 out=[];a=_API(api)
 if allowed&{'AKM','FAL'}:out+=military.build_all(a,only=allowed&{'AKM','FAL'})
 if 'BenelliM4' in allowed:out+=shotguns.build_all(a,only={'BenelliM4'})
 return out
