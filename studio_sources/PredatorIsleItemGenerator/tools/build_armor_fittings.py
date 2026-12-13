"""Original reusable visual fittings for Predator Isle. No mechanical specifications."""
import bpy, math, os, json
from mathutils import Vector
OUT=os.path.abspath(os.path.join(os.path.dirname(__file__),'../assets/armor/fittings'))
os.makedirs(OUT,exist_ok=True)
bpy.ops.object.select_all(action='SELECT'); bpy.ops.object.delete(use_global=False)

def mat(name,color,metal=0,rough=.5):
 m=bpy.data.materials.new(name); m.diffuse_color=(*color,1); m.use_nodes=True
 p=m.node_tree.nodes.get('Principled BSDF'); p.inputs['Base Color'].default_value=(*color,1); p.inputs['Metallic'].default_value=metal; p.inputs['Roughness'].default_value=rough
 return m
metal=mat('Dark antique hardware',(.13,.12,.095),.85,.38)
poly=mat('Matte black polymer',(.025,.03,.031),0,.62)

def cube(name,loc,scale,material,bevel=.001):
 bpy.ops.mesh.primitive_cube_add(size=1,location=loc); o=bpy.context.object;o.name=name;o.dimensions=scale
 bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
 if bevel:
  m=o.modifiers.new('Rounded manufactured edges','BEVEL');m.width=bevel;m.segments=2
  bpy.context.view_layer.objects.active=o;bpy.ops.object.modifier_apply(modifier=m.name)
 o.data.materials.append(material)
 return o

def torus(name,major,minor,loc,material):
 bpy.ops.mesh.primitive_torus_add(major_radius=major,minor_radius=minor,major_segments=24,minor_segments=8,location=loc,rotation=(math.pi/2,0,0))
 o=bpy.context.object;o.name=name;o.data.materials.append(material)
 for p in o.data.polygons:p.use_smooth=True
 return o

def clear():
 bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)

def save(name):
 for o in bpy.context.scene.objects:
  if o.type=='MESH':
   bpy.context.view_layer.objects.active=o;o.select_set(True)
   bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.mesh.normals_make_consistent(inside=False);bpy.ops.uv.smart_project(island_margin=.025);bpy.ops.object.mode_set(mode='OBJECT');o.select_set(False)
 # Collapse static fitting parts to one object; preserve material slots, UVs and silhouette.
 meshes=[o for o in bpy.context.scene.objects if o.type=='MESH']
 for o in meshes:o.select_set(True)
 bpy.context.view_layer.objects.active=meshes[0]
 bpy.ops.object.join();bpy.context.object.name=name.title()+'AuthoredFitting'
 bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT,name+'.blend'))
 bpy.ops.export_scene.gltf(filepath=os.path.join(OUT,name+'.glb'),export_format='GLB',export_apply=True,export_yup=True)
 clear()

# Low-cost open frame: bevelled outline, continuous front/back/inside walls.
def chamfered_rectangle(x,z,c):
 return [(-x+c,-z),(x-c,-z),(x,-z+c),(x,z-c),(x-c,z),(-x+c,z),(-x,z-c),(-x,-z+c)]
outer=chamfered_rectangle(.0175,.0155,.0025)
inner=chamfered_rectangle(.0125,.0105,.0015)
verts=[]
for y,profile in [(-.0025,outer),(-.0025,inner),(.0025,outer),(.0025,inner)]:
 verts.extend((x,y,z) for x,z in profile)
faces=[]
for i in range(8):
 j=(i+1)%8
 faces += [(i,j,8+j,8+i),(16+j,16+i,24+i,24+j),(j,i,16+i,16+j),(8+i,8+j,24+j,24+i)]
mesh=bpy.data.meshes.new('Continuous buckle frame mesh');mesh.from_pydata(verts,[],faces);mesh.update()
o=bpy.data.objects.new('Continuous beveled-outline frame',mesh);bpy.context.collection.objects.link(o);o.data.materials.append(metal)
cube('Buckle center bar',(0,.0005,0),(.003,.005,.026),metal,0)
cube('Buckle tongue',(.006,-.003,0),(.014,.003,.003),metal,0)
save('buckle')
# 64-triangle stamped button profile: highlight rim without hundreds of tiny bevels.
verts=[];faces=[]
profile=[(-.0018,.0037),(-.0013,.0069),(.0005,.0074),(.0016,.0058)]
for y,r in profile:
 for i in range(8):
  a=2*math.pi*i/8;verts.append((math.cos(a)*r,y,math.sin(a)*r))
for j in range(3):
 for i in range(8):
  k=(i+1)%8;faces.append((j*8+i,j*8+k,(j+1)*8+k,(j+1)*8+i))
verts.extend([(0,profile[0][0],0),(0,profile[-1][0],0)])
for i in range(8):
 k=(i+1)%8;faces.append((32,k,i));faces.append((33,24+i,24+k))
mesh=bpy.data.meshes.new('Stamped snap profile mesh');mesh.from_pydata(verts,[],faces);mesh.update()
o=bpy.data.objects.new('Stamped snap button',mesh);bpy.context.collection.objects.link(o);o.data.materials.append(metal)
for p in mesh.polygons:p.use_smooth=True
save('snap')
# Distinct molded respirator visual exterior, no internal construction.
bpy.ops.mesh.primitive_uv_sphere_add(segments=24,ring_count=12,radius=1);o=bpy.context.object;o.name='Molded face seal';o.scale=(.058,.028,.055);o.data.materials.append(poly)
for sx in [-1,1]:
 bpy.ops.mesh.primitive_cylinder_add(vertices=24,radius=.026,depth=.025,location=(sx*.056,-.009,-.012),rotation=(math.pi/2,0,0));o=bpy.context.object;o.name='Sealed visual filter housing';o.data.materials.append(poly)
 torus('Housing outer collar',.022,.003,(sx*.056,-.023,-.012),metal)
 for j in range(-2,3):cube('Housing molded grille',(sx*.056+j*.006,-.026,-.012),(.002,.002,.032-abs(j)*.004),poly,.0003)
save('respirator')
json.dump({'author':'Original Predator Isle generated artwork','license':'Project-owned original visual game assets','units':'metres','purpose':'Reusable Blender-authored exterior fittings; not functional designs','files':['buckle.glb','snap.glb','respirator.glb']},open(os.path.join(OUT,'PROVENANCE.json'),'w'),indent=2)
