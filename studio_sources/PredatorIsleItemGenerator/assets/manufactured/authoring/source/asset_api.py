"""Predator Isle art-only asset helpers. Metres, -Y forward, X right, Z up."""
import bpy, math, json, random
from pathlib import Path
from mathutils import Vector
from collections import defaultdict

ROOT=Path(__file__).resolve().parents[1]
MATERIAL_COLORS={
'steel':((.115,.135,.15),.92,.29),'steel_light':((.31,.35,.39),.9,.25),
'steel_dark':((.038,.045,.055),.88,.34),'blued':((.025,.038,.052),.9,.26),
'stainless':((.5,.54,.56),.95,.23),'aluminum':((.20,.22,.25),.8,.32),
'polymer':((.025,.028,.031),.0,.67),'polymer_green':((.095,.115,.065),.0,.65),
'rubber':((.012,.014,.016),.0,.81),'wood':((.23,.085,.025),.0,.4),
'wood_dark':((.09,.035,.018),.0,.42),'rust':((.23,.084,.028),.65,.76),
'brass':((.50,.31,.07),.87,.28),'cloth':((.16,.19,.12),.0,.9),
'paint_tan':((.31,.23,.14),.15,.55),'paint_green':((.12,.15,.08),.15,.6),
'sight_white':((.82,.84,.74),.0,.36),'sight_red':((.65,.035,.015),.0,.34),
}

def make_materials():
    out={}
    for name,(rgb,metal,rough) in MATERIAL_COLORS.items():
        m=bpy.data.materials.new('PI_'+name); m.use_nodes=True
        m.diffuse_color=(*rgb,1); m.metallic=metal; m.roughness=rough
        n=m.node_tree.nodes.get('Principled BSDF'); n.inputs['Base Color'].default_value=(*rgb,1)
        n.inputs['Metallic'].default_value=metal; n.inputs['Roughness'].default_value=rough
        if name in ('polymer','polymer_green','rubber','cloth'): n.inputs['Specular IOR Level'].default_value=.22
        tex=ROOT/'source'/'textures'/f'{name}_basecolor.png'
        if tex.exists():
            img=bpy.data.images.load(str(tex),check_existing=True); img.pack()
            node=m.node_tree.nodes.new('ShaderNodeTexImage'); node.image=img; node.label='UV surface finish / subtle wear'
            m.node_tree.links.new(node.outputs['Color'],n.inputs['Base Color'])
        out[name]=m
    return out

def apply_modifier(obj,mod):
    bpy.context.view_layer.objects.active=obj
    bpy.ops.object.modifier_apply(modifier=mod.name)

def relink(obj,col):
    for c in list(obj.users_collection): c.objects.unlink(obj)
    col.objects.link(obj)

def origin_at(obj,point):
    p=Vector(point); world=obj.matrix_world.copy()
    for v in obj.data.vertices: v.co-=p
    obj.location=p

class Weapon:
    def __init__(self,api,asset_id,label,category):
        self.api=api; self.id=asset_id; self.label=label; self.category=category
        self.collection=bpy.data.collections.new(asset_id); api.assets.children.link(self.collection)
        self.root=bpy.data.objects.new(asset_id+'__ROOT',None); self.root.empty_display_type='PLAIN_AXES'; self.root.empty_display_size=.07
        self.collection.objects.link(self.root); self.parts=defaultdict(list); self.pivots={}; self.component_names=[]
        self.root['asset_id']=asset_id; self.root['display_name']=label; self.root['category']=category
        self.root['units']='metres'; self.root['forward_axis']='-Y'; self.root['configuration']='fixed non-modular visual prop'
    def _add(self,obj,name,mat,part,bevel=0,smooth=True,weighted=True):
        obj.name=self.id+'__'+part+'__'+name; relink(obj,self.collection)
        obj.data.materials.clear(); obj.data.materials.append(self.api.materials[mat])
        bpy.context.view_layer.objects.active=obj; obj.select_set(True)
        bpy.ops.object.transform_apply(location=False,rotation=True,scale=True)
        if bevel:
            mod=obj.modifiers.new('Manufactured edge radii','BEVEL'); mod.width=bevel; mod.segments=2; mod.affect='EDGES'; mod.limit_method='ANGLE'
            mod.angle_limit=.35
            apply_modifier(obj,mod)
        # Curve conversion can duplicate coincident end-ring vertices. Weld only
        # within this authored component, never across independent prop shells.
        import bmesh
        bm=bmesh.new(); bm.from_mesh(obj.data)
        bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=1e-7)
        bmesh.ops.dissolve_degenerate(bm,dist=1e-7,edges=list(bm.edges))
        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
        bm.to_mesh(obj.data); bm.free(); obj.data.update()
        for poly in obj.data.polygons: poly.use_smooth=smooth if weighted else (smooth and len(poly.vertices)<=4)
        if smooth and weighted:
            try:
                mod=obj.modifiers.new('Weighted surface normals','WEIGHTED_NORMAL'); mod.keep_sharp=True; mod.weight=40
                apply_modifier(obj,mod)
            except Exception: pass
        obj.select_set(False); self.parts[part].append(obj); self.component_names.append(name)
        return obj
    def mesh(self,name,vertices,faces,mat='steel',part='fixed',bevel=0,smooth=True,weighted=True):
        mesh=bpy.data.meshes.new(name); mesh.from_pydata(vertices,[],faces); mesh.update()
        obj=bpy.data.objects.new(name,mesh); self.collection.objects.link(obj)
        import bmesh
        bm=bmesh.new(); bm.from_mesh(mesh); bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces)); bm.to_mesh(mesh); bm.free()
        return self._add(obj,name,mat,part,bevel,smooth,weighted)
    def box(self,name,center,size,mat='steel',bevel=.001,part='fixed',rotation=None):
        bpy.ops.mesh.primitive_cube_add(size=1,location=center); obj=bpy.context.object; obj.dimensions=size
        if rotation: obj.rotation_euler=rotation
        return self._add(obj,name,mat,part,bevel)
    def profile(self,name,yz_outline,width,x=0,mat='steel',bevel=.001,part='fixed'):
        n=len(yz_outline); vertices=[(xx,y,z) for xx in (x-width/2,x+width/2) for y,z in yz_outline]
        faces=[tuple(reversed(range(n))),tuple(range(n,2*n))]
        faces += [(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)]
        mesh=bpy.data.meshes.new(name); mesh.from_pydata(vertices,[],faces); mesh.update()
        obj=bpy.data.objects.new(name,mesh); self.collection.objects.link(obj)
        # Consistent outward normals for arbitrary clockwise/counterclockwise profiles.
        import bmesh
        bm=bmesh.new(); bm.from_mesh(mesh); bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces)); bm.to_mesh(mesh); bm.free()
        return self._add(obj,name,mat,part,bevel)
    def cylinder(self,name,p1,p2,radius,mat='steel',vertices=24,part='fixed',radius2=None):
        a,b=Vector(p1),Vector(p2); d=b-a
        if radius2 is None:
            bpy.ops.mesh.primitive_cylinder_add(vertices=vertices,radius=radius,depth=d.length,end_fill_type='NGON',location=(a+b)/2)
        else:
            bpy.ops.mesh.primitive_cone_add(vertices=vertices,radius1=radius,radius2=radius2,depth=d.length,end_fill_type='NGON',location=(a+b)/2)
        obj=bpy.context.object; obj.rotation_euler=d.to_track_quat('Z','Y').to_euler()
        return self._add(obj,name,mat,part,min(radius*.08,.0007))
    def tube(self,name,p1,p2,outer_radius,inner_radius,mat='steel',vertices=24,part='fixed'):
        a,b=Vector(p1),Vector(p2); d=(b-a).normalized(); other=Vector((1,0,0)) if abs(d.x)<.8 else Vector((0,1,0))
        u=d.cross(other).normalized(); v=d.cross(u).normalized(); vs=[]
        for c,r in [(a,outer_radius),(b,outer_radius),(a,inner_radius),(b,inner_radius)]:
            vs += [c+r*(math.cos(i*2*math.pi/vertices)*u+math.sin(i*2*math.pi/vertices)*v) for i in range(vertices)]
        fs=[]
        for i in range(vertices):
            j=(i+1)%vertices; n=vertices
            fs.extend([(i,j,n+j,n+i),(2*n+j,2*n+i,3*n+i,3*n+j),(j,i,2*n+i,2*n+j),(n+i,n+j,3*n+j,3*n+i)])
        mesh=bpy.data.meshes.new(name); mesh.from_pydata(vs,[],fs); mesh.update(); obj=bpy.data.objects.new(name,mesh); self.collection.objects.link(obj)
        return self._add(obj,name,mat,part,min(outer_radius*.05,.0005))
    def sphere(self,name,center,scale,mat='steel',part='fixed'):
        bpy.ops.mesh.primitive_uv_sphere_add(segments=16,ring_count=8,location=center); obj=bpy.context.object; obj.scale=scale
        return self._add(obj,name,mat,part,0)
    def line(self,name,points,radius,mat='steel',part='fixed',closed=False):
        curve=bpy.data.curves.new(name,'CURVE'); curve.dimensions='3D'; curve.resolution_u=1; curve.bevel_resolution=2; curve.bevel_depth=radius; curve.use_fill_caps=True
        spline=curve.splines.new('POLY'); spline.points.add(len(points)-1)
        for p,co in zip(spline.points,points): p.co=(*co,1)
        spline.use_cyclic_u=closed or (points[0]==points[-1])
        obj=bpy.data.objects.new(name,curve); self.collection.objects.link(obj); bpy.context.view_layer.objects.active=obj; obj.select_set(True)
        bpy.ops.object.convert(target='MESH'); obj=bpy.context.object
        return self._add(obj,name,mat,part,0)
    def pivot(self,part,xyz,axis='X',motion='rotation'):
        self.pivots[part]={'position':list(xyz),'axis':axis,'motion':motion}
    def finish(self,notes=''):
        mesh_records=[]
        for part,objs in self.parts.items():
            bpy.ops.object.select_all(action='DESELECT')
            for obj in objs: obj.select_set(True)
            bpy.context.view_layer.objects.active=objs[0]
            bpy.ops.object.join(); obj=bpy.context.object; obj.name=self.id+'__'+('Body' if part=='fixed' else part)
            # Apply world locations into vertices before authoring the visual pivot.
            bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
            pivot=self.pivots.get(part,{'position':[0,0,0],'axis':'NONE','motion':'fixed' if part=='fixed' else 'unspecified'})
            origin_at(obj,pivot['position']); obj.parent=self.root
            obj['part_role']=part; obj['motion']=pivot['motion']; obj['motion_axis']=pivot['axis']; obj['pivot_visual_only']=True
            bpy.context.view_layer.objects.active=obj
            bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
            bpy.ops.uv.smart_project(angle_limit=math.radians(66),island_margin=.018,area_weight=.2,correct_aspect=True,scale_to_bounds=True)
            bpy.ops.object.mode_set(mode='OBJECT')
            for v in obj.data.vertices:
                if not all(math.isfinite(c) for c in v.co): raise ValueError('Non-finite geometry: '+obj.name)
            obj.data.calc_loop_triangles()
            mesh_records.append({'name':obj.name,'part':part,'vertices':len(obj.data.vertices),'triangles':len(obj.data.loop_triangles),'pivot':pivot})
        record={'id':self.id,'label':self.label,'category':self.category,'notes':notes,'parts':mesh_records,'source_components':len(self.component_names),'component_names':self.component_names}
        self.api.records.append(record); self.root['notes']=notes; self.root['source_component_count']=len(self.component_names)
        bpy.ops.object.select_all(action='DESELECT')
        print('WEAPON_FINISHED '+self.id+' '+str(sum(x['triangles'] for x in mesh_records)),flush=True)
        return record

class AssetAPI:
    def __init__(self):
        self.materials=make_materials(); self.assets=bpy.data.collections.new('PREDATOR_ISLE_FIREARMS'); bpy.context.scene.collection.children.link(self.assets)
        self.records=[]
    def weapon(self,asset_id,label,category): return Weapon(self,asset_id,label,category)
