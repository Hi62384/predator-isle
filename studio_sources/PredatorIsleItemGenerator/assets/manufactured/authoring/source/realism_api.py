"""Isolated realism-study material/UV overrides. Does not mutate rejected prototypes."""
import bpy,math
from pathlib import Path
from mathutils import Vector
from asset_api import AssetAPI,Weapon
STUDY=Path(__file__).resolve().parents[1]/'realism_study'

def image_node(mat,path,space='sRGB'):
    n=mat.node_tree.nodes.new('ShaderNodeTexImage');n.image=bpy.data.images.load(str(path),check_existing=True);n.image.colorspace_settings.name=space;n.image.pack();return n

def material(name,mapname,metal=.85,rough=.35,wood=False):
    m=bpy.data.materials.new('REALISM_'+name);m.use_nodes=True
    nodes=m.node_tree.nodes;links=m.node_tree.links;bs=nodes.get('Principled BSDF');bs.inputs['Metallic'].default_value=metal;bs.inputs['Roughness'].default_value=rough
    bs.inputs['IOR'].default_value=1.48;bs.inputs['Specular IOR Level'].default_value=.28 if wood else .5
    color=STUDY/'textures'/('walnut_albedo_generated.png' if wood else mapname+'_basecolor.png')
    if color.exists():n=image_node(m,color);links.new(n.outputs['Color'],bs.inputs['Base Color'])
    r=STUDY/'textures'/(('walnut_checkered_roughness.png' if name=='walnut_checkered' else 'walnut_roughness.png') if wood else mapname+'_roughness.png')
    if r.exists():n=image_node(m,r,'Non-Color');links.new(n.outputs['Color'],bs.inputs['Roughness'])
    normal=STUDY/'textures'/(('walnut_checkered_normal.png' if name=='walnut_checkered' else 'walnut_normal.png') if wood else mapname+'_normal.png')
    if normal.exists():
        n=image_node(m,normal,'Non-Color');nm=nodes.new('ShaderNodeNormalMap');nm.inputs['Strength'].default_value=.30 if name=='walnut_checkered' else (.3 if wood else .06);links.new(n.outputs['Color'],nm.inputs['Color']);links.new(nm.outputs['Normal'],bs.inputs['Normal'])
    if wood:
        bs.inputs['Coat Weight'].default_value=.025;bs.inputs['Coat Roughness'].default_value=.45
    m.diffuse_color=(.07,.075,.072,1) if not wood else (.15,.065,.028,1);m.metallic=metal;m.roughness=rough
    return m

def bounded_cleanup(obj):
    """Target only established sub-pixel modifier remnants; no broad decimation."""
    import bmesh
    from mathutils.bvhtree import BVHTree
    bm=bmesh.new();bm.from_mesh(obj.data)
    def counts(mesh):return {'tiny_faces':sum(f.calc_area()<1e-12 for f in mesh.faces),'nonmanifold_edges':sum(not e.is_manifold for e in mesh.edges)}
    before=counts(bm)
    if not any(before.values()):bm.free();return {'mesh':obj.name,'changed':False,'before':before,'after':before,'max_sampled_surface_displacement_m':0.0,'max_bounds_change_m':0.0}
    distance=3e-6 if obj.get('part_role')=='fixed' else 3e-7
    old_positions=[v.co.copy() for v in bm.verts];old_bvh=BVHTree.FromBMesh(bm)
    old_bounds=[(min(v[k] for v in old_positions),max(v[k] for v in old_positions)) for k in range(3)]
    test=bm.copy();verts=set(v for f in test.faces if f.calc_area()<1e-12 for v in f.verts);verts.update(v for e in test.edges if not e.is_manifold for v in e.verts)
    selected=len(verts)
    bmesh.ops.remove_doubles(test,verts=list(verts),dist=distance)
    bmesh.ops.dissolve_degenerate(test,dist=distance,edges=list(test.edges))
    bmesh.ops.recalc_face_normals(test,faces=list(test.faces));after=counts(test)
    if any(after.values()):test.free();bm.free();raise RuntimeError('Bounded cleanup did not pass unchanged QA: '+obj.name+' '+str(after))
    new_positions=[v.co.copy() for v in test.verts];new_bvh=BVHTree.FromBMesh(test)
    distances=[new_bvh.find_nearest(v)[3] for v in old_positions]+[old_bvh.find_nearest(v)[3] for v in new_positions]
    maximum=max(d for d in distances if d is not None)
    new_bounds=[(min(v[k] for v in new_positions),max(v[k] for v in new_positions)) for k in range(3)]
    delta=max(abs(old_bounds[k][j]-new_bounds[k][j]) for k in range(3) for j in range(2))
    if maximum>1e-5 or delta>distance*1.1:test.free();bm.free();raise RuntimeError('Unexpected geometry displacement during tiny repair')
    test.to_mesh(obj.data);obj.data.update();test.free();bm.free()
    return {'mesh':obj.name,'changed':True,'targeted_vertices':selected,'merge_distance_m':distance,'before':before,'after':after,'max_sampled_surface_displacement_m':maximum,'max_bounds_change_m':delta}

def project_study_uv(obj):
    angle=math.radians(16);c,s=math.cos(angle),math.sin(angle)
    uv=obj.data.uv_layers.active;uv.name='SurfaceUV'
    for poly in obj.data.polygons:
        mat=obj.data.materials[poly.material_index];wood='walnut' in mat.name.lower()
        for loop_i in poly.loop_indices:
            v=obj.matrix_world@obj.data.vertices[obj.data.loops[loop_i].vertex_index].co
            if wood and abs(poly.normal.x)>.45:
                across=v.y*c+v.z*s;along=v.z*c-v.y*s;uv.data[loop_i].uv=(across/.042,along/.125)
            elif wood and abs(poly.normal.z)>.45:uv.data[loop_i].uv=(v.x/.042,v.y/.125)
            elif wood:uv.data[loop_i].uv=(v.x/.042,v.z/.125)
            elif abs(poly.normal.x)>.45:uv.data[loop_i].uv=(-v.y/.23,v.z/.05)
            elif abs(poly.normal.z)>.45:uv.data[loop_i].uv=(-v.y/.23,v.x/.045)
            else:uv.data[loop_i].uv=(v.x/.045,v.z/.05)

class StudyWeapon(Weapon):
    def mesh(self,name,vertices,faces,mat='steel',part='fixed',bevel=0,smooth=True,weighted=True):
        obj=super().mesh(name,vertices,faces,mat,part,bevel,smooth,weighted)
        if smooth and not weighted:
            for p in obj.data.polygons:p.use_smooth=True
        return obj
    def finish(self,notes=''):
        record=super().finish(notes);repairs=[]
        for obj in self.collection.objects:
            if obj.type!='MESH':continue
            repairs.append(bounded_cleanup(obj));project_study_uv(obj);obj.data.calc_loop_triangles()
            for part in record['parts']:
                if part['name']==obj.name:part['vertices']=len(obj.data.vertices);part['triangles']=len(obj.data.loop_triangles)
        record['bounded_topology_repair']=repairs
        record['uv_scheme']='SurfaceUV: material-aligned UVs at measured artistic texel scale; shared tiling PBR textures. Not a unique bake atlas.'
        return record

class RealismAPI(AssetAPI):
    def __init__(self):
        super().__init__()
        metal={'blued':('blued',1,.42),'blued_polished':('blued_polished',1,.36),'blued_matte':('blued_matte',1,.52),'black_oxide':('black_oxide',.75,.44),'stainless':('stainless',1,.24),'steel_light':('stainless',1,.27),'steel':('blued',.88,.34),'steel_dark':('black_oxide',.75,.44)}
        for name,(mapname,met,rough) in metal.items():self.materials[name]=material(name,mapname,met,rough)
        for name in ('walnut','walnut_checkered','wood','wood_dark'):
            self.materials[name]=material(name,'walnut',0,.35,True)
    def weapon(self,asset_id,label,category):return StudyWeapon(self,asset_id,label,category)
