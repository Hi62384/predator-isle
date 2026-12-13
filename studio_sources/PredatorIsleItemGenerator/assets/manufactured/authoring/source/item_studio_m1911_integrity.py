"""Bounded topology/shading repair of the existing M1911 exterior study, not new mechanisms."""
import bmesh
from mathutils import Vector
from pack_realism_api import PackWeapon
import lane_m1911_realism

class CleanStudyWeapon(PackWeapon):
    def finish(self,notes=''):
        for obj in self.collection.objects:
            if obj.type!='MESH':continue
            bm=bmesh.new();bm.from_mesh(obj.data)
            bmesh.ops.triangulate(bm,faces=[f for f in bm.faces if len(f.verts)>3],quad_method='BEAUTY',ngon_method='BEAUTY')
            bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=1e-7)
            bmesh.ops.dissolve_degenerate(bm,edges=list(bm.edges),dist=1e-7)
            bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(obj.data);bm.free();obj.data.update()
        record=super().finish(notes)
        corrected=0
        for obj in self.collection.objects:
            if obj.type!='MESH':continue
            mesh=obj.data;mesh.calc_loop_triangles();normals=[n.vector.copy() for n in mesh.corner_normals]
            for tri in mesh.loop_triangles:
                avg=sum((normals[i] for i in tri.loops),Vector())
                if avg.length and tri.normal.dot(avg.normalized())<-.05:
                    for i in tri.loops:normals[i]=tri.normal.copy()
                    corrected+=1
            mesh.normals_split_custom_set(normals)
        record['source_corner_normal_repairs']=corrected
        record['integrity_revision']='Stable source triangulation, bounded 0.1-micrometre merge of modifier remnants, preserved external silhouette. No index reversal or double-sided workaround.'
        return record

def build_all(api,only=None):
    lane_m1911_realism.ASSET_ID="M1911"
    api.weapon=lambda ident,label,category:CleanStudyWeapon(api,ident,label,category)
    return lane_m1911_realism.build_all(api,only)
