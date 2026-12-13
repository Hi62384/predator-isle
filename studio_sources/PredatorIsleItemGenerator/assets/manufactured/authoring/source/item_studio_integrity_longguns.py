"""Isolated exterior-only repair candidates; originals/shared constructors stay unchanged.
Fix closed-shell material interface coincidence, duplicate A-frame cap, and
smooth normals crossing cosmetic shell end rims. No functional internals.
"""
import bpy,bmesh
import item_studio_shotguns as shotguns
import lane_military_realism as military
from item_studio_hunting import _longgun_surface_finish

class _Weapon:
    def __init__(self,w): self.w=w
    def __getattr__(self,k): return getattr(self.w,k)
    def mesh(self,name,vertices,faces,**kw):
        if self.w.id in ('Remington870','Mossberg500') and name=='rounded_rubber_recoil_pad':
            # Seat closed pad 0.2 mm visually into its closed spacer. Do not weld
            # independent rubber/metal shells or retain duplicate coplanar caps.
            y0=min(v[1] for v in vertices)
            vertices=[(x,y-.0002 if abs(y-y0)<1e-8 else y,z) for x,y,z in vertices]
        obj=self.w.mesh(name,vertices,faces,**kw)
        if self.w.id=='G36' and name in ('Long_polymer_handguard','Polymer_curved_magazine'):
            # Rim end faces must not inherit radial skin smoothing/weighted normals.
            # Flat only true axial cap faces; side curvature is unchanged.
            axis=1 if name=='Long_polymer_handguard' else 2
            for p in obj.data.polygons:
                cs=[obj.data.vertices[i].co[axis] for i in p.vertices]
                if max(cs)-min(cs)<1e-7:p.use_smooth=False
            obj.data.normals_split_custom_set([(0.,0.,0.)]*len(obj.data.loops))
            obj.data.update()
        return obj
    def finish(self,*args,**kw):
        if self.w.id=='M16A4':
            legs=[o for o in self.w.parts['fixed'] if 'Front_sight_A_leg' in o.name]
            assert len(legs)==2
            a,b=legs
            bpy.ops.object.select_all(action='DESELECT');a.select_set(True);bpy.context.view_layer.objects.active=a
            mod=a.modifiers.new('Single cast exterior A-frame union','BOOLEAN');mod.operation='UNION';mod.solver='EXACT';mod.object=b
            bpy.ops.object.modifier_apply(modifier=mod.name)
            self.w.parts['fixed'].remove(b);bpy.data.objects.remove(b,do_unlink=True)
            a.name='M16A4__fixed__One_piece_front_sight_A_frame'
            bm=bmesh.new();bm.from_mesh(a.data)
            bmesh.ops.dissolve_limit(bm,angle_limit=1e-5,verts=list(bm.verts),edges=list(bm.edges),use_dissolve_boundaries=False)
            bmesh.ops.triangulate(bm,faces=list(bm.faces))
            bmesh.ops.dissolve_degenerate(bm,dist=1e-7,edges=list(bm.edges))
            bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(a.data);bm.free()
            a.data.normals_split_custom_set([(0.,0.,0.)]*len(a.data.loops));a.data.update();a.select_set(False)
        if self.w.id in ('Remington870','Mossberg500'):
            notes=args[0] if args else kw.get('notes','')
            return _longgun_surface_finish(self.w,notes+' Closed rubber pad seated against spacer; no coincident interface faces.')
        return self.w.finish(*args,**kw)

class _API:
    def __init__(self,api):self.api=api
    def __getattr__(self,k):return getattr(self.api,k)
    def weapon(self,*args,**kw):return _Weapon(self.api.weapon(*args,**kw))

def build_all(api,only=None):
    allowed=set(only or ('Remington870','Mossberg500','M16A4','G36'))
    assert allowed <= {'Remington870','Mossberg500','M16A4','G36'}
    out=[];wrapped=_API(api)
    if allowed & {'Remington870','Mossberg500'}:out+=shotguns.build_all(wrapped,only=allowed & {'Remington870','Mossberg500'})
    if allowed & {'M16A4','G36'}:out+=military.build_all(wrapped,only=allowed & {'M16A4','G36'})
    return out
