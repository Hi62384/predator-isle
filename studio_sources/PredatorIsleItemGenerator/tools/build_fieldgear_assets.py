"""Original external visual game props, not functioning equipment designs.
Blender authoring source: closed profiles, shaped shells and reusable fittings.
"""
import bpy, bmesh, math, json, random, sys
from pathlib import Path
from mathutils import Vector
P=Path(__file__).resolve().parents[1]
FG=P/'assets/fieldgear'; FOOD=P/'assets/consumables'
FG.mkdir(exist_ok=True); FOOD.mkdir(exist_ok=True)
bpy.ops.object.select_all(action='SELECT'); bpy.ops.object.delete(use_global=False)
M={}; root=None; asset_ids=[]
def material(key,color,metal=0,rough=.65,surface=None):
 m=bpy.data.materials.new(key);m.use_nodes=True;nodes=m.node_tree.nodes;p=nodes.get('Principled BSDF');p.inputs['Base Color'].default_value=(*color,1);p.inputs['Metallic'].default_value=metal;p.inputs['Roughness'].default_value=rough
 if surface:
  for kind,channel in [('albedo','Base Color'),('normal','Normal')]:
   f=P/'assets/materials'/f'{surface}_{kind}.png'
   if f.exists():
    tex=nodes.new('ShaderNodeTexImage');tex.image=bpy.data.images.load(str(f),check_existing=True)
    if kind=='normal':
     tex.image.colorspace_settings.name='Non-Color';n=nodes.new('ShaderNodeNormalMap');n.inputs['Strength'].default_value=.12;m.node_tree.links.new(tex.outputs['Color'],n.inputs['Color']);m.node_tree.links.new(n.outputs['Normal'],p.inputs['Normal'])
    elif surface in ['canvas','leather','walnut']:
     mix=nodes.new('ShaderNodeMixRGB');mix.blend_type='MULTIPLY';mix.inputs[0].default_value=1;mix.inputs[2].default_value=(*color,1);m.node_tree.links.new(tex.outputs['Color'],mix.inputs[1]);m.node_tree.links.new(mix.outputs[0],p.inputs[channel])
 M[key]=m;return m
material('Satin steel',(.40,.43,.44),.85,.43,'stainless');material('Dark alloy',(.10,.12,.125),.82,.43,'steel');material('Brass',(.47,.30,.09),.85,.43)
material('Olive polymer',(.19,.23,.14),0,.6,'polymer');material('Sand polymer',(.45,.40,.29),0,.65,'polymer');material('Charcoal rubber',(.045,.050,.046),0,.78,'rubber');material('Grey silicone',(.18,.20,.18),0,.68,'rubber')
material('Blue fin rubber',(.12,.20,.23),0,.67,'rubber');material('Clear lens',(.23,.34,.35),.1,.13);material('Dark recess',(.015,.020,.017),0,.75)
material('Cotton dressing',(.83,.81,.70),0,.9,'canvas');material('Canvas webbing',(.35,.39,.25),0,.91,'canvas');material('Brown leather',(.66,.49,.31),0,.73,'leather');material('Wood',(.9,.8,.64),0,.64,'walnut')
material('Enamel',(.37,.43,.35),.2,.41);material('Ration paper',(.55,.47,.31),0,.92);material('White label',(.70,.69,.57),0,.89);material('Ink',(.09,.11,.08),0,.8)
material('Potato skin',(.48,.29,.10),0,.83);material('Roasted potato',(.27,.16,.06),0,.68);material('Carrot',(.24,.065,.015),0,.66);material('Leaf green',(.055,.105,.018),0,.76);material('Dark leaf',(.025,.055,.008),0,.85)
material('Stew broth',(.075,.035,.012),0,.14);material('Cooked meat',(.13,.045,.020),0,.72);material('Charred crust',(.045,.020,.008),0,.83);material('Fat edge',(.27,.16,.07),0,.58);material('Fish skin',(.17,.16,.105),.15,.65);material('Cooked fish',(.13,.105,.060),0,.73);material('Water',(.16,.24,.20),.1,.19)

material('Dried fish skin',(.11,.085,.045),.08,.79)
material('Jerky',(.09,.027,.012),0,.83)
material('Amber glass',(.16,.12,.055),0,.22)
material('Preserve contents',(.075,.085,.025),0,.64)
M['Amber glass'].node_tree.nodes.get('Principled BSDF').inputs['Alpha'].default_value=.48
M['Amber glass'].surface_render_method='DITHERED'
def food_surface(key,base,fiber=False,scales=False):
 import numpy as np
 size=256;y,x=np.mgrid[0:size,0:size]/size
 grain=.04*np.sin(x*127+y*8)+.025*np.sin(x*281-y*17)
 if fiber:grain+=.13*np.sin(x*83+2*np.sin(y*8))+.06*np.sin(x*193+y*4)
 if scales:grain+=.07*np.cos(x*95+np.sin(y*77))*.6+.04*np.cos(y*77)
 patches=.065*np.sin(x*47+y*31)*np.sin(y*59-x*23)
 col=np.clip(np.array(base)[None,None,:]*(1+grain[...,None]+patches[...,None]),.006,.4)
 # Thin irregular browned regions follow tissue grain rather than evenly spaced rods.
 if key=='Cooked meat':
  grain*=.4
  char=(np.sin(y*131+2*np.sin(x*93))>.72)&(np.sin(x*167+y*39)>.35);col[char]*=.67
 rgba=np.concatenate([col,np.ones((size,size,1))],axis=2).astype('float32')
 im=bpy.data.images.new(key+' original surface',width=size,height=size);im.pixels.foreach_set(rgba.reshape(-1));im.pack()
 m=M[key];tex=m.node_tree.nodes.new('ShaderNodeTexImage');tex.image=im;m.node_tree.links.new(tex.outputs['Color'],m.node_tree.nodes.get('Principled BSDF').inputs['Base Color'])
for key,base,fiber,scales in [('Carrot',(.24,.065,.015),False,False),('Stew broth',(.075,.035,.012),False,False),('Cooked meat',(.13,.045,.020),True,False),('Jerky',(.09,.027,.012),True,False),('Fish skin',(.17,.16,.105),False,True),('Dried fish skin',(.11,.085,.045),True,True),('Roasted potato',(.27,.16,.06),False,False)]:food_surface(key,base,fiber,scales)

def begin(id):
 global root
 bpy.ops.object.select_all(action='DESELECT')
 root=bpy.data.objects.new(id+'__ROOT',None);bpy.context.collection.objects.link(root);root['asset_id']=id;root['units']='metres';root['visual_only']=True;root['source']='Original authoring script, Predator Isle Item Studio';asset_ids.append(id)

def finish(o,name,mat,bevel=0,smooth=False):
 o.name=name;o.parent=root;o.data.materials.append(M[mat]);o['component_id']=name.lower().replace(' ','_');o['moving']=False
 bpy.context.view_layer.objects.active=o;o.select_set(True);bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
 if bevel:
  mod=o.modifiers.new('Small construction radius','BEVEL');mod.width=min(bevel,min(o.dimensions)*.40);mod.segments=2;bpy.ops.object.modifier_apply(modifier=mod.name)
 bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.uv.smart_project(angle_limit=1.1,island_margin=.015);bpy.ops.object.mode_set(mode='OBJECT')
 for p in o.data.polygons:p.use_smooth=smooth
 o.select_set(False);return o

def mesh(name,verts,faces,mat,smooth=False):
 me=bpy.data.meshes.new(name);me.from_pydata(verts,[],faces);me.update();o=bpy.data.objects.new(name,me);bpy.context.collection.objects.link(o);return finish(o,name,mat,smooth=smooth)

def box(name,loc,dim,mat,bevel=.003):
 bpy.ops.mesh.primitive_cube_add(size=1,location=loc);o=bpy.context.object;o.dimensions=dim;return finish(o,name,mat,bevel)

def ellipsoid(name,loc,dim,mat,segments=24,rings=12):
 bpy.ops.mesh.primitive_uv_sphere_add(segments=segments,ring_count=rings,location=loc);o=bpy.context.object;o.scale=dim;return finish(o,name,mat,smooth=True)

def cyl(name,loc,r,depth,mat,axis='Z',vertices=24,bevel=.001):
 bpy.ops.mesh.primitive_cylinder_add(vertices=vertices,radius=r,depth=depth,location=loc);o=bpy.context.object
 if axis=='Y':o.rotation_euler.x=math.pi/2
 elif axis=='X':o.rotation_euler.y=math.pi/2
 o=finish(o,name,mat,bevel)
 for p in o.data.polygons:
  if len(p.vertices)==4:p.use_smooth=True
 return o

def tube(name,points,r,mat):
 curve=bpy.data.curves.new(name,'CURVE');curve.dimensions='3D';curve.resolution_u=1;curve.bevel_depth=r;curve.bevel_resolution=1;curve.use_fill_caps=True
 closed=(Vector(points[0])-Vector(points[-1])).length<1e-8
 if closed:points=points[:-1];curve.use_fill_caps=False
 sp=curve.splines.new('POLY');sp.points.add(len(points)-1);sp.use_cyclic_u=closed
 for p,co in zip(sp.points,points):p.co=(*co,1)
 o=bpy.data.objects.new(name,curve);bpy.context.collection.objects.link(o);bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o;bpy.ops.object.convert(target='MESH');return finish(bpy.context.object,name,mat,smooth=True)

def ring(name,loc,r,thick,mat,axis='Z'):
 bpy.ops.mesh.primitive_torus_add(major_segments=32,minor_segments=6,location=loc,major_radius=r,minor_radius=thick);o=bpy.context.object
 if axis=='Y':o.rotation_euler.x=math.pi/2
 elif axis=='X':o.rotation_euler.y=math.pi/2
 return finish(o,name,mat,smooth=True)

def lathe(name,profile,mat,loc=(0,0,0),sides=48):
 verts=[];faces=[]
 # Duplicate cap vertices: smoothing must not blend a long wall with a fan cap.
 for z,r in profile:
  for i in range(sides):
   a=math.tau*i/sides;verts.append((loc[0]+r*math.cos(a),loc[1]+r*math.sin(a),loc[2]+z))
 for j in range(len(profile)-1):
  for i in range(sides):a=j*sides+i;b=j*sides+(i+1)%sides;faces.append((a,b,b+sides,a+sides))
 for j,rev in [(0,True),(len(profile)-1,False)]:
  base=len(verts);verts.extend(verts[j*sides:(j+1)*sides]);face=list(range(base,base+sides));faces.append(tuple(reversed(face)) if rev else tuple(face))
 o=mesh(name,verts,faces,mat,True)
 o.data.polygons[-1].use_smooth=False;o.data.polygons[-2].use_smooth=False
 uv=o.data.uv_layers.active
 for face in o.data.polygons:
  angles=[]
  for vi in face.vertices:
   v=o.data.vertices[vi].co;angles.append((math.atan2(v.y-loc[1],v.x-loc[0])/math.tau)%1)
  if max(angles)-min(angles)>.5:angles=[u+1 if u<.5 else u for u in angles]
  for k,li in enumerate(face.loop_indices):
   v=o.data.vertices[o.data.loops[li].vertex_index].co
   uv.data[li].uv=(angles[k],(v.z-loc[2])/max(.001,profile[-1][0]-profile[0][0]))
 return o

def plate(name,points,depth,mat,loc=(0,0,0),bevel=.002):
 n=len(points);verts=[(x+loc[0],y+loc[1],z+loc[2]) for z in [-depth/2,depth/2] for x,y in points];faces=[tuple(reversed(range(n))),tuple(n+i for i in range(n))]
 faces.extend((i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n))
 o=mesh(name,verts,faces,mat)
 if bevel:
  bpy.context.view_layer.objects.active=o;mod=o.modifiers.new('Molded edge','BEVEL');mod.width=min(bevel,depth*.40);mod.segments=2;bpy.ops.object.modifier_apply(modifier=mod.name)
 return o

def label(loc,width=.04,height=.025,text_lines=3):
 box('Label patch',loc,(width,.0006,height),'White label',.0002)
 for j in range(text_lines):box('Printed indicator',(loc[0],loc[1]-.0004,loc[2]+height*(.28-.23*j)),(width*(.7-.1*j),.0002,height*.045),'Ink',0)

def curved_label(radius,z,width,height,mat='White label',slope=0):
 n=20;half=width/(2*radius);v=[];f=[]
 for zz in [z-height/2,z+height/2]:
  for i in range(n+1):
   a=-math.pi/2-half+2*half*i/n;rr=radius+slope*(zz-z);v.append((rr*math.cos(a),rr*math.sin(a),zz))
 for i in range(n):f.append((i,i+1,i+1+n+1,i+n+1))
 o=mesh('Conforming paper label',v,f,mat,True)
 # A tiny thickness prevents coplanar flicker without a floating card.
 mod=o.modifiers.new('Paper thickness','SOLIDIFY');mod.thickness=.00015;bpy.context.view_layer.objects.active=o;bpy.ops.object.modifier_apply(modifier=mod.name)
 for j in range(3):
  a0=-math.pi/2-half*.65;a1=-math.pi/2+half*(.65-j*.14);zz=z+height*(.25-j*.24)
  tube('Printed label stroke',[((radius+slope*(zz-z)+.0002)*math.cos(a0+(a1-a0)*i/16),(radius+slope*(zz-z)+.0002)*math.sin(a0+(a1-a0)*i/16),zz) for i in range(17)],.00035,'Ink')

def bottle(id='filter_bottle'):
 begin(id)
 lathe('Shaped bottle body',[(0,.029),(.006,.034),(.035,.036),(.14,.036),(.17,.032),(.185,.022),(.19,.021)],'Olive polymer')
 for z in [.04,.055,.07,.085,.10]:ring('Grip rib',(0,0,z),.036,.0012,'Grey silicone')
 lathe('Filter cap',[(.19,.023),(.196,.027),(.22,.027),(.225,.023)],'Charcoal rubber')
 cyl('Drinking spout',(0,0,.233),.009,.022,'Grey silicone',bevel=.002)
 tube('Closed cap retention loop',[(.038+.023*math.cos(math.tau*i/32),0,.208+.018*math.sin(math.tau*i/32)) for i in range(33)],.003,'Charcoal rubber')
 curved_label(.0363,.133,.035,.024)

def stove():
 begin('portable_stove')
 lathe('Fuel canister exterior',[(0,.035),(.005,.047),(.055,.05),(.072,.045),(.081,.027),(.084,.013)],'Sand polymer')
 ring('Rolled base',(0,0,.008),.047,.002,'Satin steel')
 cyl('Burner neck',(0,0,.098),.012,.03,'Brass')
 lathe('Burner bowl',[(.11,.016),(.115,.027),(.126,.032),(.13,.032),(.133,.025)],'Satin steel')
 cyl('Burner dark face',(0,0,.133),.025,.002,'Dark alloy')
 for i in range(20):
  a=math.tau*i/20;cyl('Burner face recess',(.019*math.cos(a),.019*math.sin(a),.1343),.0015,.0007,'Dark recess',vertices=8,bevel=0)
 for i in range(3):
  a=math.tau*i/3; pts=[(.024,0,.113),(.046,0,.143),(.068,0,.143)]
  tube('Folded pot support',[(x*math.cos(a)-y*math.sin(a),x*math.sin(a)+y*math.cos(a),z) for x,y,z in pts],.003,'Satin steel')
 tube('External control loop',[(.010,-.008,.10),(.032,-.023,.096),(.041,-.024,.096)],.002,'Brass')
 box('Control tab',(.039,-.024,.096),(.017,.009,.004),'Charcoal rubber',.001)
 curved_label(.0492,.038,.04,.028,slope=.06)

def fins():
 begin('swimming_fins')
 for side in [-1,1]:
  x=side*.095
  # Broad tapering fin blade, longitudinal shallow channel and raised side ribs.
  rows=[(-.24,.075,.005),(-.22,.083,.008),(-.05,.065,.014),(.06,.046,.020),(.16,.035,.020)]
  verts=[];faces=[]
  for y,w,z in rows:
   for xx in [-w,-w*.55,0,w*.55,w]:verts.append((x+xx,y,z+.005*(1-abs(xx)/w)))
  for j in range(len(rows)-1):
   for i in range(4):a=j*5+i;faces.append((a,a+1,a+6,a+5))
  o=mesh('Flexible fin blade',verts,faces,'Blue fin rubber',True);mod=o.modifiers.new('Rubber thickness','SOLIDIFY');mod.thickness=.006;bpy.context.view_layer.objects.active=o;bpy.ops.object.modifier_apply(modifier=mod.name)
  for sign in [-1,1]:tube('Molded side rib',[(x+sign*w,y,z+.006) for y,w,z in rows],.004,'Charcoal rubber')
  for sign in [-1,1]:tube('Propulsion channel',[(x+sign*w*.55,y,z+.01) for y,w,z in rows[:-1]],.0025,'Blue fin rubber')
  # Open shoe pocket with an anatomically curved rim, not a capped cylinder.
  profile=[(.035,.041),(.05,.043),(.07,.038),(.075,.028),(.075,.024),(.068,.032),(.047,.035),(.04,.028)]
  pocket=lathe('Open soft foot pocket',profile,'Charcoal rubber',loc=(x,.075,0),sides=24)
  for vertex in pocket.data.vertices:vertex.co.y=.075+(vertex.co.y-.075)*1.9
  tube('Heel retention strap',[(x-.035,.12,.04),(x-.043,.18,.035),(x,.20,.032),(x+.043,.18,.035),(x+.035,.12,.04)],.005,'Charcoal rubber')

def mask():
 begin('dive_mask')
 # Twin swept lenses and curved silicone skirt, bridge and continuous head strap.
 for side in [-1,1]:
  pts=[(-.036,-.027),(-.040,.017),(-.025,.031),(.024,.028),(.036,.011),(.029,-.026)]
  pts=[(side*.043+x,y) for x,y in pts]
  lens=plate('Tempered lens',pts,.004,'Clear lens',loc=(0,0,.038),bevel=.003)
  border=[(x,y,.042) for x,y in pts]+[(pts[0][0],pts[0][1],.042)];tube('Rubber lens frame',border,.005,'Charcoal rubber')
  skirt=[(x*1.10,y*1.20,.025) for x,y in pts]+[(pts[0][0]*1.10,pts[0][1]*1.20,.025)];tube('Soft face seal',skirt,.009,'Grey silicone')
 ellipsoid('Nose pocket',(0,-.027,.018),(.019,.030,.022),'Grey silicone')
 tube('Lens bridge',[(-.012,.018,.04),(0,.025,.042),(.012,.018,.04)],.006,'Charcoal rubber')
 for side in [-1,1]:box('Strap buckle',(side*.089,0,.024),(.018,.027,.012),'Charcoal rubber',.003)
 tube('Split head strap',[(-.09,0,.018),(-.10,.06,.014),(-.08,.115,.013),(0,.14,.013),(.08,.115,.013),(.10,.06,.014),(.09,0,.018)],.006,'Charcoal rubber')
 tube('Upper head strap',[(-.10,.055,.019),(-.07,.116,.04),(0,.14,.045),(.07,.116,.04),(.10,.055,.019)],.005,'Charcoal rubber')


def bowl(id):
 begin(id)
 lathe('Enamel mess bowl',[(0,.045),(.004,.055),(.012,.075),(.038,.103),(.047,.109),(.05,.106),(.045,.101),(.014,.070),(.009,.05)],'Enamel')
 ring('Rolled enamel rim',(0,0,.049),.107,.002,'Satin steel')

def vegetable_meal(id='prepared_vegetable_meals'):
 bowl(id);rng=random.Random(731 if id=='prepared_vegetable_meals' else 902)
 roasted=id=='roasted_vegetables'
 count=11 if roasted else 21
 for i in range(count):
  a=rng.uniform(0,math.tau);r=rng.uniform(.008,.046);z=.014+rng.uniform(0,.004)
  if roasted:
   o=organic_flat('Browned root vegetable wedge',(r*math.cos(a),r*math.sin(a),z),.020,.010,.010,'Roasted potato',i);o.rotation_euler.z=a
  elif i%3==0:
   o=organic_flat('Cooked potato piece',(r*math.cos(a),r*math.sin(a),z),.012,.008,.009,'Roasted potato',i);o.rotation_euler.z=a
  elif i%3==1:
   o=organic_flat('Irregular cooked carrot cut',(r*math.cos(a),r*math.sin(a),z),.010,.007,.007,'Carrot',i+17);o.rotation_euler.z=a
  else:
   o=ellipsoid('Wilted greens',(r*math.cos(a),r*math.sin(a),z+.006),(.018,.007,.0017),'Leaf green',16,6);o.rotation_euler.z=a

def folded_cloth(name,loc,size,mat='Cotton dressing',seed=0):
 rng=random.Random(seed); nx=9;ny=7;v=[];f=[]
 for j in range(ny):
  for i in range(nx):
   x=(i/(nx-1)-.5)*size[0];y=(j/(ny-1)-.5)*size[1]
   z=size[2]*(.32*math.sin(i*1.25+j*.7)+.16*math.sin(j*2.4-i*.3))
   v.append((loc[0]+x,loc[1]+y,loc[2]+z))
 for j in range(ny-1):
  for i in range(nx-1):a=j*nx+i;f.append((a,a+1,a+1+nx,a+nx))
 o=mesh(name,v,f,mat,True);mod=o.modifiers.new('Fabric thickness','SOLIDIFY');mod.thickness=.0015;bpy.context.view_layer.objects.active=o;bpy.ops.object.modifier_apply(modifier=mod.name);return o

def strap_loop(name,x,z,width=.03,mat='Canvas webbing'):
 pts=[(x,-.04,z),(x,-.075,z-.015),(x,-.085,z-.09),(x,-.065,z-.17),(x,-.025,z-.20),(x,.0,z-.12),(x,.0,z)]
 # Flat sewn ribbon, continuous bending frame along the loop.
 v=[];f=[]
 for a in pts:v.extend([(a[0]-width*.5,a[1],a[2]),(a[0]+width*.5,a[1],a[2])])
 for i in range(len(pts)-1):a=i*2;f.append((a,a+1,a+3,a+2))
 o=mesh(name,v,f,mat,True);mod=o.modifiers.new('Webbing thickness','SOLIDIFY');mod.thickness=.003;bpy.context.view_layer.objects.active=o;bpy.ops.object.modifier_apply(modifier=mod.name)

def firekit():
 begin('fire_starting_kit')
 box('Leather tool sleeve',(0,0,.015),(.12,.065,.025),'Brown leather',.009)
 for x in [-.035,-.01]:
  cyl('Handled visual rod',(x,0,.04),.006,.10,'Charcoal rubber','Y',16,.002)
  cyl('Dark striker exterior',(x,-.035,.04),.003,.06,'Dark alloy','Y',16)
 plate('Flat striker tab',[(-.02,-.018),(.02,-.018),(.026,.012),(-.026,.012)],.003,'Satin steel',(.035,.0,.04))
 tube('Retention cord',[(-.04,.05,.04),(-.06,.065,.03),(-.045,.09,.018),(.012,.09,.017),(.03,.05,.04)],.002,'Canvas webbing')

def purifier():
 begin('water_purifier')
 lathe('Filter canister',[(0,.035),(.007,.043),(.13,.043),(.15,.034),(.156,.025)],'Sand polymer')
 ring('Service cap seam',(0,0,.13),.043,.002,'Charcoal rubber')
 cyl('Pump shaft',(0,0,.18),.008,.05,'Satin steel')
 box('Pump handle',(0,0,.209),(.075,.025,.016),'Charcoal rubber',.006)
 for side in [-1,1]:
  cyl('Hose fitting',(side*.042,0,.035),.007,.023,'Dark alloy','X')
 tube('Intake hose',[(-.05,0,.035),(-.09,-.02,.025),(-.12,-.08,.015),(-.1,-.13,.014),(-.04,-.15,.017)],.004,'Grey silicone')
 lathe('Intake strainer',[(0,.009),(.03,.014),(.045,.011)],'Charcoal rubber',(-.04,-.15,.018),20)
 tube('Outlet hose',[(.05,0,.035),(.08,.02,.055),(.10,.07,.08),(.08,.12,.06)],.004,'Grey silicone')
 curved_label(.0432,.078,.043,.046)

def foodkit():
 begin('food_preparation_kit')
 box('Wood chopping board',(0,0,.009),(.23,.16,.018),'Wood',.012)
 ring('Carry hole',(-.095,.057,.017),.008,.002,'Dark alloy')
 box('Utensil handle',(.06,.01,.03),(.025,.11,.016),'Wood',.006)
 plate('Preparation blade',[(-.035,-.025),(.035,-.025),(.037,.07),(.018,.09),(-.03,.08)],.0025,'Satin steel',(.06,-.075,.034))
 tube('Spoon stem',[(-.055,-.065,.03),(-.055,-.015,.028),(-.052,.045,.027)],.004,'Wood')
 ellipsoid('Spoon bowl',(-.052,.068,.027),(.021,.031,.006),'Wood')
 folded_cloth('Folded wipe',(-.045,-.015,.027),(.08,.085,.009),'Cotton dressing')

def poultice():
 begin('herbal_poultice_item')
 cloth=folded_cloth('Folded cloth backing',(0,0,.006),(.11,.09,.012),'Cotton dressing')
 material('Muted crushed leaf paste',(.026,.035,.012),0,.79)
 food_surface('Muted crushed leaf paste',(.026,.035,.012),True,False)
 material('Dried leaf fragments',(.043,.047,.018),0,.87)
 from mathutils.bvhtree import BVHTree
 bpy.context.view_layer.update()
 tree=BVHTree.FromPolygons([cloth.matrix_world@v.co for v in cloth.data.vertices],[tuple(p.vertices) for p in cloth.data.polygons])
 def surface(x,y):
  hit=tree.ray_cast(Vector((x,y,.1)),Vector((0,0,-1)))
  return hit[0].z if hit[0] is not None else .006
 N=40;v=[];f=[]
 # Thin irregular spread follows the actual folded cloth surface, not a pile of peas.
 for ringidx,t in enumerate([.08,.35,.65,1.]):
  for i in range(N):
   a=math.tau*i/N;edge=1+.13*math.sin(a*3)+.08*math.sin(a*7+1.3)
   x=.039*t*edge*math.cos(a);y=.024*t*edge*math.sin(a)-.004
   z=surface(x,y)+.00045+.0018*(1-t*t)+.00025*t*math.sin(a*13)
   v.append((x,y,z))
 for j in range(3):
  for i in range(N):k=j*N+i;kn=j*N+(i+1)%N;f.append((k,kn,kn+N,k+N))
 f.append(tuple(reversed(range(N))))
 paste=mesh('Irregular cloth conforming paste',v,f,'Muted crushed leaf paste',True)
 mod=paste.modifiers.new('Thin spread edge','SOLIDIFY');mod.thickness=.0006;bpy.context.view_layer.objects.active=paste;bpy.ops.object.modifier_apply(modifier=mod.name)
 ptree=BVHTree.FromPolygons([paste.matrix_world@v.co for v in paste.data.vertices],[tuple(p.vertices) for p in paste.data.polygons])
 rng=random.Random(914)
 for j in range(14):
  x=rng.uniform(-.025,.025);y=rng.uniform(-.017,.010);a=rng.uniform(0,math.tau);length=rng.uniform(.003,.007);width=rng.uniform(.001,.0024);pts=[]
  for xx,yy in [(-length,0),(-length*.2,width),(length,0),(length*.1,-width*.7)]:
   px=x+xx*math.cos(a)-yy*math.sin(a);py=y+xx*math.sin(a)+yy*math.cos(a)
   hit=ptree.ray_cast(Vector((px,py,.1)),Vector((0,0,-1)));z=hit[0].z+.00012 if hit[0] is not None else surface(px,py)+.0002
   pts.append((px,py,z))
  leaf=mesh('Embedded irregular leaf fleck',pts,[(0,1,2),(0,2,3)],'Dried leaf fragments',True)
 folded_cloth('Folded cloth edge',(0,.03,.015),(.11,.025,.007),'Cotton dressing',2)
 root['note']='Fictional inventory visual only, no real formulation or treatment guidance.'

def dressing():
 begin('prepared_antiseptic_dressing')
 box('Sealed dressing packet',(0,0,.004),(.13,.10,.007),'White label',.005)
 for y in [-.043,.043]:box('Heat sealed edge',(0,y,.008),(.12,.005,.001),'Cotton dressing',.001)
 folded_cloth('Soft gauze pad',(0,0,.014),(.072,.060,.007),'Cotton dressing')
 for x in [-.049,.049]:box('Printed packet bar',(x,0,.008),(.006,.057,.0008),'Ink',.001)

def repellent():
 begin('insect_repellent_container')
 # Smooth blow-moulded shoulder, foot and neck: intentional profile curvature,
 # not a bevelled cube masquerading as a bottle. Exterior prop only.
 material('Repellent HDPE',(.23,.29,.18),0,.43)
 material('Repellent cap',(.085,.10,.085),0,.42)
 material('Repellent actuator',(.34,.36,.30),0,.46)
 profile=[(0,.021),(.001,.024),(.003,.026),(.006,.0273),(.010,.0278),(.080,.0278),(.087,.0275),(.093,.0264),(.099,.0238),(.104,.0203),(.108,.0168),(.111,.0145),(.116,.0143)]
 lathe('Repellent bottle',profile,'Repellent HDPE',sides=64)
 # Base foot and tamper ring remain attached, with shallow mould seams.
 lathe('Moulded base foot',[(.001,.0238),(.002,.0252),(.003,.0261),(.004,.0266)],'Repellent HDPE',sides=64)
 lathe('Tamper band',[(.111,.0146),(.112,.0154),(.115,.0154),(.116,.0148)],'Repellent cap',sides=64)
 lathe('Spray collar',[(.115,.0147),(.116,.016),(.118,.0165),(.127,.0165),(.129,.0155),(.130,.012)],'Repellent cap',sides=64)
 # Fine shallow grip flutes read as manufactured cap detail, not coarse facets.
 for i in range(32):
  angle=math.tau*i/32
  tube('Collar grip flute',[(.01645*math.cos(angle),.01645*math.sin(angle),z) for z in [.119,.1255]],.00025,'Repellent cap')
 lathe('Pump stem exterior',[(.129,.006),(.134,.006)],'Repellent actuator',sides=32)
 actuator=lathe('Rounded spray actuator',[(.132,.009),(.133,.0115),(.136,.012),(.144,.012),(.146,.011),(.147,.008)],'Repellent actuator',sides=48)
 for v in actuator.data.vertices:v.co.y*=1.12
 cyl('Inset nozzle surround',(0,-.013,.140),.0032,.0018,'Repellent cap','Y',32,.0003)
 cyl('Recessed nozzle face',(0,-.014,.140),.0013,.0004,'Dark recess','Y',24,0)
 # Printed label texture carries type/graphics instead of extruded ink rods.
 mat=material('Repellent printed label',(.63,.64,.54),0,.65)
 im=bpy.data.images.load(str(P/'assets/materials/repellent_label.png'),check_existing=True)
 tex=mat.node_tree.nodes.new('ShaderNodeTexImage');tex.image=im
 mat.node_tree.links.new(tex.outputs['Color'],mat.node_tree.nodes.get('Principled BSDF').inputs['Base Color'])
 n=40;radius=.02796;half=1.20;v=[];f=[]
 for z in [.027,.078]:
  for i in range(n+1):
   a=-math.pi/2-half+2*half*i/n;v.append((radius*math.cos(a),radius*math.sin(a),z))
 for i in range(n):f.append((i,i+1,i+1+n+1,i+n+1))
 o=mesh('Conforming printed product label',v,f,'Repellent printed label',True)
 uv=o.data.uv_layers.active
 for poly in o.data.polygons:
  for li in poly.loop_indices:
   vi=o.data.loops[li].vertex_index;uv.data[li].uv=((vi%(n+1))/n,vi//(n+1))
 mod=o.modifiers.new('Thin paper label','SOLIDIFY');mod.thickness=.00009;bpy.context.view_layer.objects.active=o;bpy.ops.object.modifier_apply(modifier=mod.name)
 root['art_revision']='2026-10-28 smooth moulded vessel and conforming printed label'
 root['label_note']='Fictional game prop branding, no real product claims or usage instructions.'

def alarm():
 begin('tripwire_alarm')
 box('Sealed alarm housing',(0,0,.035),(.075,.048,.07),'Olive polymer',.008)
 for i in range(4):box('Sounder slot',(0,-.025,.025+i*.007),(.04,.001,.002),'Dark recess',.0007)
 cyl('Status lens',(.021,-.027,.054),.003,.002,'Clear lens','Y',12)
 cyl('Cable entry grommet',(-.038,0,.04),.005,.006,'Charcoal rubber','X',20,.001)
 pts=[]
 for i in range(33):
  t=i/32;pts.append((-.034-.105*math.sin(t*math.pi*.65),.08*t*t,.04-.026*math.sin(t*math.pi*.5)))
 tube('Connected loose signal cable',pts,.002,'Charcoal rubber')
 box('Carry clip',(0,.031,.045),(.024,.012,.055),'Dark alloy',.004)
 root['note']='Inactive alarm prop with decorative loose lead; no working trap mechanism.'

def anchor_kit():
 begin('climbing_anchor_kit')
 folded_cloth('Canvas roll',(0,0,.007),(.22,.15,.012),'Canvas webbing')
 for i in range(3):
  x=-.06+i*.06
  tube('Closed connector',[(x-.014,-.035,.02),(x-.020,-.018,.02),(x-.015,.027,.02),(x,.04,.02),(x+.015,.027,.02),(x+.012,-.035,.02),(x-.014,-.035,.02)],.004,'Dark alloy')
  cyl('Connector sleeve',(x+.013,-.01,.021),.006,.022,'Satin steel','Y',16)
 for side in [-1,1]:box('Roll tie',(side*.075,0,.026),(.018,.14,.004),'Canvas webbing',.002)
 root['note']='Stylized closed visual connectors, not rated climbing hardware.'

def grapple():
 begin('grappling_device')
 cyl('Central housing',(0,0,.07),.018,.12,'Dark alloy',vertices=24,bevel=.003)
 for i in range(3):
  a=i*math.tau/3;pts=[(.012,0,.11),(.06,0,.12),(.087,0,.08),(.09,0,.045)]
  tube('Curved exterior prong',[(x*math.cos(a),x*math.sin(a),z) for x,y,z in pts],.007,'Satin steel')
 ring('Carry loop',(0,0,.008),.019,.005,'Dark alloy','Y')
 for i in range(7):ring('Coiled visual rope',(0,0,.02+i*.005),.035,.0025,'Canvas webbing')
 root['note']='Nonfunctional fantasy retrieval prop; no load-bearing design.'

def boots():
 begin('climbing_footwear')
 rows=[(.018,.052,.127,-.024),(.032,.056,.130,-.022),(.055,.054,.117,-.014),(.080,.050,.098,-.001),(.107,.044,.075,.020),(.135,.041,.052,.043),(.17,.043,.048,.046),(.202,.043,.048,.046)]
 def dims(z):
  for i in range(len(rows)-1):
   if rows[i][0]<=z<=rows[i+1][0]:
    t=(z-rows[i][0])/(rows[i+1][0]-rows[i][0]);return tuple(rows[i][k]*(1-t)+rows[i+1][k]*t for k in [1,2,3])
  return rows[-1][1:]
 for side in [-1,1]:
  cx=side*.082;N=40;v=[];f=[]
  allrows=rows+[(.202,.037,.041,.046),(.188,.037,.041,.046),(.16,.035,.039,.046)]
  for z,rx,ry,cy in allrows:
   for i in range(N):
    angle=math.tau*i/N;x=rx*math.cos(angle);y=cy+ry*math.sin(angle)
    # Slight anatomical toe asymmetry and waist narrowing.
    x*=1-.05*side*math.sin(angle);v.append((cx+x,y,z))
  for j in range(len(allrows)-1):
   for i in range(N):a=j*N+i;b=j*N+(i+1)%N;f.append((a,b,b+N,a+N))
  f.append(tuple(reversed(range(N))));f.append(tuple((len(allrows)-1)*N+i for i in range(N)))
  mesh('Continuous boot upper '+str(side),v,f,'Brown leather',True)
  # A shaped outsole follows the same last instead of a floating oval base.
  sole=[]
  for i in range(40):
   angle=math.tau*i/40;sole.append((cx+.058*math.cos(angle)*(1-.05*side*math.sin(angle)),-.023+.134*math.sin(angle)))
  plate('Shaped outsole '+str(side),sole,.017,'Charcoal rubber',(0,0,.012),.003)
  for yy in [-.126,-.09,-.05,-.01,.03,.07]:
   for ss in [-1,1]:box('Seated tread lug',(cx+ss*.039,yy,.003),(.023,.017,.008),'Charcoal rubber',.002)
  # Tongue and lace placement are sampled from the actual curved vamp surface.
  def front(x,z):
   rx,ry,cy=dims(z);return cy-ry*math.sqrt(max(0,1-(x/rx)**2))-.0013
  tongue=[];tf=[]
  for j in range(12):
   z=.071+j*.0108
   for x in [-.019,.019]:tongue.append((cx+x,front(x,z),z))
  for j in range(11):a=j*2;tf.append((a,a+1,a+3,a+2))
  o=mesh('Fitted lace tongue '+str(side),tongue,tf,'Brown leather',True);mod=o.modifiers.new('Tongue thickness','SOLIDIFY');mod.thickness=.001;bpy.context.view_layer.objects.active=o;bpy.ops.object.modifier_apply(modifier=mod.name)
  for i in range(6):
   z=.087+i*.017
   for xx in [-.026,.026]:
    cyl('Seated eyelet',(cx+xx,front(xx,z)-.0007,z),.0023,.002,'Dark alloy','Y',12,.0003)
   pts=[]
   for j in range(17):
    t=j/16;x=-.026+.052*t;zz=z+.010*t;pts.append((cx+x,front(x,zz)-.001,zz))
   tube('Surface following lace',pts,.0011,'Charcoal rubber')
  for zz in [.042,.064]:
   rx,ry,cy=dims(zz);tube('Toe seam',[(cx+rx*math.cos(-2.9+2.65*i/32),cy+ry*math.sin(-2.9+2.65*i/32)-.0009,zz) for i in range(33)],.0007,'Charcoal rubber')
  tube('Bound ankle opening',[(cx+.043*math.cos(math.tau*i/40),.046+.048*math.sin(math.tau*i/40),.202) for i in range(41)],.0018,'Brown leather')


def winch():
 begin('portable_winch')
 box('Mounting frame',(0,0,.026),(.22,.13,.035),'Dark alloy',.008)
 for x in [-.095,.095]:box('Spool support',(x,0,.085),(.018,.11,.12),'Dark alloy',.006)
 cyl('Cable drum',(0,0,.095),.042,.17,'Satin steel','X',32,.003)
 for i in range(20):ring('Wound cable',(-.075+i*.0078,0,.095),.043,.0024,'Dark alloy','X')
 for x in [-.09,.09]:cyl('Drum flange',(x,0,.095),.057,.009,'Dark alloy','X',32,.001)
 box('Gear cover',(.126,0,.09),(.046,.096,.09),'Olive polymer',.013)
 tube('Folding crank',[(.153,0,.095),(.17,0,.095),(.17,-.06,.095),(.19,-.06,.095)],.005,'Satin steel')
 cyl('Crank grip',(.19,-.06,.095),.011,.06,'Charcoal rubber','X',20,.004)


def surveying():
 begin('surveying_tool')
 for a in [0,math.tau/3,2*math.tau/3]:tube('Tripod leg',[(.04*math.cos(a),.04*math.sin(a),.48),(.20*math.cos(a),.20*math.sin(a),.02)],.013,'Dark alloy')
 cyl('Tripod head',(0,0,.48),.056,.035,'Dark alloy')
 box('Optical instrument body',(0,0,.56),(.14,.08,.09),'Sand polymer',.014)
 cyl('Sight barrel',(0,-.055,.565),.025,.08,'Dark alloy','Y',24,.003)
 cyl('Objective lens',(0,-.097,.565),.021,.003,'Clear lens','Y',24,0)
 for side in [-1,1]:cyl('Adjustment knob',(side*.078,0,.55),.016,.02,'Charcoal rubber','X',16,.002)
 label((0,.041,.56),.05,.03)


def breathing():
 begin('breathing_equipment')
 lathe('Air cylinder visual shell',[(0,.035),(.018,.068),(.07,.072),(.42,.072),(.47,.062),(.50,.034),(.505,.025)],'Sand polymer')
 cyl('Valve guard',(0,0,.525),.025,.04,'Dark alloy')
 box('Valve knob',(.027,0,.535),(.035,.025,.02),'Charcoal rubber',.006)
 box('Back carrier',(0,.073,.265),(.15,.035,.33),'Charcoal rubber',.01)
 for z in [.14,.36]:ring('Cylinder retention band',(0,0,z),.074,.009,'Canvas webbing')
 for x in [-.06,.06]:strap_loop('Shoulder harness',x,.40,.035)
 tube('Breathing hose',[(0,-.025,.535),(-.12,-.04,.53),(-.17,-.11,.43),(-.14,-.20,.34),(-.06,-.22,.34)],.012,'Charcoal rubber')
 cyl('Mouthpiece housing',(-.04,-.22,.34),.03,.025,'Dark alloy','Y',24,.004)
 box('Soft mouthpiece',(-.04,-.244,.34),(.045,.025,.018),'Grey silicone',.006)
 label((0,-.073,.27),.06,.08)
 root['note']='Visual breathing apparatus only; no working gas system or certified diving properties.'


def organic_flat(name,center,rx,ry,height,mat,seed=0):
 rng=random.Random(seed);N=48 if max(rx,ry)>.04 else 16;v=[];f=[]
 # Irregular closed roast cross-section with a convex top, not an extruded plank.
 rings=[(.0,.16),(.15,.78),(.45,1.0),(.80,.96),(1.0,.72)]
 for t,scale in rings:
  for i in range(N):
   a=math.tau*i/N;ir=1+.10*math.sin(3*a+.5)+.04*math.sin(7*a+seed)
   v.append((center[0]+rx*scale*ir*math.cos(a),center[1]+ry*scale*ir*math.sin(a),center[2]+height*t+.001*math.sin(5*a)*scale))
 for j in range(len(rings)-1):
  for i in range(N):a=j*N+i;b=j*N+(i+1)%N;f.append((a,b,b+N,a+N))
 v.append((center[0],center[1],center[2]+height*1.09));top=len(v)-1
 for i in range(N):f.append(((len(rings)-1)*N+i,(len(rings)-1)*N+(i+1)%N,top))
 f.append(tuple(reversed(range(N))))
 return mesh(name,v,f,mat,True)

def steak():
 bowl('cooked_meat')
 organic_flat('Irregular browned roast',(0,0,.011),.070,.047,.032,'Cooked meat',31)

def fish(id='cooked_fish',dry=False):
 if dry:begin(id)
 else:bowl(id)
 z=.009 if dry else .0305;hscale=.42 if dry else 1.0;wscale=.76 if dry else 1.0
 skin='Dried fish skin' if dry else 'Fish skin';N=24
 rows=[(-.074,.003,.003),(-.068,.013,.008),(-.055,.021,.013),(-.035,.028,.019),(-.01,.030,.021),(.018,.025,.018),(.043,.016,.012),(.060,.006,.004),(.067,.004,.003)]
 verts=[];faces=[]
 for j,(y,w,h) in enumerate(rows):
  for i in range(N):
   a=math.tau*i/N;verts.append((math.cos(a)*w*wscale,y,z+math.sin(a)*h*hscale))
 for j in range(len(rows)-1):
  for i in range(N):a=j*N+i;b=j*N+(i+1)%N;faces.append((a,a+N,b+N,b))
 faces.append(tuple(reversed(range(N))));faces.append(tuple((len(rows)-1)*N+i for i in range(N)))
 body=mesh('Continuous cooked fish skin' if not dry else 'Continuous dried fish skin',verts,faces,skin,True)
 # A forked tail and paired pectoral fins have thin folded surfaces, not detached rods.
 plate('Forked tail fin',[(-.004,.061),(-.025,.080),(-.003,.080),(0,.073),(.003,.080),(.025,.080),(.004,.061)],.0015,skin,(0,0,z),.0004)
 for side in [-1,1]:
  plate('Pectoral fin',[(side*.018,-.042),(side*.038,-.016),(side*.022,-.020)],.0012,skin,(0,0,z+.002),.0003)
  # Dull very small eyes seated in the continuous head, not bright head spheres.
  ellipsoid('Cooked eye',(side*.015,-.061,z+.003*hscale),(.0014,.0016,.001),'Charred crust',12,6)
 # Low dorsal edge follows the back surface and does not float above it.
 for j in range(2,6):
  y,w,h=rows[j];yn,wn,hn=rows[j+1]
  tube('Low dorsal fin seam',[(0,y,z+h*hscale),(0,(y+yn)/2,z+(h+hn)*.5*hscale+.0015),(0,yn,z+hn*hscale)],.00065,skin)

def stew():
 bowl('mixed_stew')
 lathe('Shallow broth surface',[(.033,.080),(.036,.091),(.0378,.092),(.0387,.0928),(.039,.093)],'Stew broth',sides=64)
 rng=random.Random(6)
 for i in range(17):
  a=rng.random()*math.tau;r=rng.uniform(.01,.068);mat=['Roasted potato','Carrot','Cooked meat','Leaf green'][i%4]
  size=(.014,.011,.009);o=organic_flat('Partially submerged ingredient',(r*math.cos(a),r*math.sin(a),.033),size[0]*.5,size[1]*.5,size[2],mat,i)
  o.rotation_euler.z=a

def preserved():
 begin('preserved_food')
 lathe('Tinted preservation jar',[(0,.032),(.004,.039),(.010,.042),(.105,.042),(.117,.039),(.125,.035),(.13,.035)],'Amber glass',sides=64)
 # Visible dark preserve volume and distinct subdued contents behind tinted glass.
 lathe('Dark preserved contents',[(.008,.030),(.015,.037),(.095,.037),(.101,.033)],'Preserve contents',sides=48)
 for i in range(9):
  a=i*2.4;ellipsoid('Preserved vegetable',(.026*math.cos(a),.026*math.sin(a),.02+i*.009),(.009,.008,.012),'Roasted potato' if i%2 else 'Dark leaf',16,8)
 cyl('Twist lid',(0,0,.137),.039,.014,'Dark alloy',vertices=48,bevel=.002)
 for i in range(24):
  a=math.tau*i/24;tube('Lid grip flute',[(.039*math.cos(a),.039*math.sin(a),.132),(.039*math.cos(a),.039*math.sin(a),.142)],.0007,'Dark alloy')
 curved_label(.0423,.066,.047,.043)

def dried_meat():
 begin('dried_meat')
 folded_cloth('Food wrapping',(0,0,.003),(.15,.13,.007),'Ration paper')
 for strip in range(5):
  N=16;v=[];faces=[];cx=(strip-2)*.024;L=.10+.012*math.sin(strip*2.3)
  for j in range(N):
   t=j/(N-1);y=(t-.5)*L;w=.007*(.40+.60*math.sin(math.pi*t)**.45)*(1+.18*math.sin(j*2.8+strip));xc=cx+.004*math.sin(t*5+strip);zz=.008+strip*.001+.003*math.sin(t*4+strip)
   for side in [-1,1]:v.append((xc+side*w,y+.004*math.sin(strip),zz+.001*side*math.sin(j)))
  for j in range(N-1):a=j*2;faces.append((a,a+1,a+3,a+2))
  o=mesh('Irregular fibrous jerky',v,faces,'Jerky',True);mod=o.modifiers.new('Dried meat thickness','SOLIDIFY');mod.thickness=.0023;bpy.context.view_layer.objects.active=o;bpy.ops.object.modifier_apply(modifier=mod.name)

def drink(id,water=False):
 begin(id)
 lathe('Smooth enamel cup',[(0,.025),(.004,.034),(.074,.039),(.078,.038),(.076,.035),(.007,.030)],'Enamel',sides=64)
 ring('Cup rim',(0,0,.077),.037,.0015,'Satin steel')
 tube('Connected curved handle',[(.036+.032*math.sin(math.pi*i/32),0,.0425+.0225*math.cos(math.pi*i/32)) for i in range(33)],.003,'Satin steel')
 cyl('Drink surface',(0,0,.067),.034,.002,'Water' if water else 'Stew broth',vertices=48,bevel=0)
 if not water:
  for i in range(3):ellipsoid('Submerged herb leaf',((i-1)*.010,.006,.0676),(.007,.003,.0003),'Dark leaf',12,6)


def ration():
 begin('portable_rations')
 box('Ration packet',(0,0,.017),(.12,.18,.034),'Ration paper',.009)
 for y in [-.084,.084]:box('Crimped packet seal',(0,y,.017),(.12,.01,.022),'Ration paper',.003)
 # Top-facing label, since food packets sit naturally on a surface.
 o=box('Packet label',(0,0,.0345),(.075,.11,.001),'White label',.002)
 for i in range(4):box('Printed ration line',(0,-.03+i*.017,.0352),(.055-i*.006,.003,.0003),'Ink',0)


def ammunition(id):
 begin(id)
 shotgun=id=='shotgun_ammunition';fictional=id=='fictional_specialized_ammunition'
 box('Storage tray',(0,0,.009),(.11,.07,.018),'Ration paper' if not fictional else 'Dark alloy',.003)
 for i in range(6):
  x=(i%3-1)*.026;y=(i//3-.5)*.028
  if shotgun:
   lathe('Blunt polymer hull',[(.018,.0085),(.022,.0085),(.023,.008),(.066,.008),(.069,.0076)],'Sand polymer',(x,y,0),24)
   lathe('Metallic base rim',[(.018,.0088),(.023,.0088),(.027,.008)],'Brass',(x,y,0),24)
   cyl('Recessed closed hull top',(x,y,.0685),.0072,.001,'Sand polymer',vertices=24,bevel=0)
   for j in range(6):
    a=j*math.tau/6;tube('Subtle closed top crease',[(x+.001*math.cos(a),y+.001*math.sin(a),.0691),(x+.0065*math.cos(a+.12),y+.0065*math.sin(a+.12),.0691)],.00014,'Dark alloy')
  elif fictional:
   lathe('Fictional sealed ceramic capsule',[(.018,.006),(.022,.007),(.049,.007),(.055,.006),(.058,.0035)],'Satin steel',(x,y,0),12)
   ring('Inventory identification collar',(x,y,.047),.0071,.0008,'Sand polymer')
  else:
   lathe('Sealed inventory brass case',[(.018,.0065),(.021,.0065),(.022,.006),(.048,.0058),(.052,.0044),(.056,.0042)],'Brass',(x,y,0),24)
   lathe('Closed copper colored nose',[(.054,.0042),(.061,.004),(.066,.0028),(.070,.0006)],'Brass',(x,y,0),24)
 root['note']='Sealed nonfunctional inventory representation; no internal components or ammunition specifications.'

BUILDERS={'portable_stove':stove,'swimming_fins':fins,'dive_mask':mask,'filter_bottle':bottle,'prepared_vegetable_meals':vegetable_meal,
'fire_starting_kit':firekit,'water_purifier':purifier,'food_preparation_kit':foodkit,'herbal_poultice_item':poultice,'prepared_antiseptic_dressing':dressing,'insect_repellent_container':repellent,'tripwire_alarm':alarm,'climbing_anchor_kit':anchor_kit,'grappling_device':grapple,'climbing_footwear':boots,'portable_winch':winch,'surveying_tool':surveying,'breathing_equipment':breathing,
'cooked_meat':steak,'cooked_fish':fish,'mixed_stew':stew,'roasted_vegetables':lambda:vegetable_meal('roasted_vegetables'),'preserved_food':preserved,'dried_meat':dried_meat,'dried_fish':lambda:fish('dried_fish',True),'herbal_drinks':lambda:drink('herbal_drinks'),'boiled_water':lambda:drink('boiled_water',True),'filtered_water':lambda:bottle('filtered_water'),'portable_rations':ration,'standard_manufactured_firearm_ammunition':lambda:ammunition('standard_manufactured_firearm_ammunition'),'shotgun_ammunition':lambda:ammunition('shotgun_ammunition'),'fictional_specialized_ammunition':lambda:ammunition('fictional_specialized_ammunition')}
FOOD_IDS={'prepared_vegetable_meals','cooked_meat','cooked_fish','mixed_stew','roasted_vegetables','preserved_food','dried_meat','dried_fish','herbal_drinks','boiled_water','filtered_water','portable_rations','standard_manufactured_firearm_ammunition','shotgun_ammunition','fictional_specialized_ammunition'}
CONTACT_AUDIT=[]
def audit_connections(id):
 from mathutils.bvhtree import BVHTree
 def target(prefix):
  return next((o for o in root.children_recursive if o.type=='MESH' and o.name.startswith(prefix)),None)
 def distance(point,prefix):
  o=target(prefix)
  if o is None:return None
  verts=[o.matrix_world@v.co for v in o.data.vertices];faces=[tuple(p.vertices) for p in o.data.polygons]
  tree=BVHTree.FromPolygons(verts,faces,all_triangles=False);hit=tree.find_nearest(Vector(point));return float(hit[3]) if hit else None
 tests=[]
 if id in ['portable_stove','water_purifier','insect_repellent_container','preserved_food']:
  prefix={'portable_stove':'Fuel canister exterior','water_purifier':'Filter canister','insect_repellent_container':'Repellent bottle','preserved_food':'Tinted preservation jar'}[id]
  label_obj=target('Conforming printed product label' if id=='insect_repellent_container' else 'Conforming paper label');distances=[distance(tuple(label_obj.matrix_world@v.co),prefix) for v in label_obj.data.vertices] if label_obj else []
  maxgap=max(distances) if distances and all(d is not None for d in distances) else None
  tests.append({'name':'label_to_actual_container_surface','max_surface_gap_m':maxgap,'pass':maxgap is not None and maxgap<.0008})
 if id in ['herbal_drinks','boiled_water']:
  for label,p in [('upper',(.036,0,.065)),('lower',(.036,0,.020))]:
   d=distance(p,'Smooth enamel cup');tests.append({'name':'handle_'+label,'nearest_surface_m':d,'contact_radius_m':.003,'pass':d is not None and d<=.0032})
 if id in ['filter_bottle','filtered_water']:
  for angle in [2.2,4.1]:
   p=(.038+.023*math.cos(angle),0,.208+.018*math.sin(angle));d=distance(p,'Filter cap');tests.append({'name':'closed_loop_mount','nearest_surface_m':d,'contact_radius_m':.003,'pass':d is not None and d<=.0032})
 if id=='insect_repellent_container':
  for label,point,target_name,limit in [
   ('collar seated on neck',(.0147,0,.115),'Repellent bottle',.0008),
   ('actuator seated over stem',(.006,0,.133),'Rounded spray actuator',.0012),
   ('nozzle seated in actuator',(0,-.013,.140),'Rounded spray actuator',.0007),
   ('label follows body',(0,-.02796,.050),'Repellent bottle',.0003)]:
   d=distance(point,target_name);tests.append({'name':label,'nearest_surface_m':d,'allowed_surface_gap_m':limit,'pass':d is not None and d<=limit})
 if id=='tripwire_alarm':
  d=distance((-.038,0,.04),'Sealed alarm housing');tests.append({'name':'signal_cable_entry','nearest_surface_m':d,'contact_radius_m':.002,'pass':d is not None and d<=.0022})
 if id in ['cooked_meat','cooked_fish','prepared_vegetable_meals','roasted_vegetables','mixed_stew']:
  low=999;bad=0;count=0
  for o in root.children_recursive:
   if o.type!='MESH' or o.name.startswith(('Enamel mess bowl','Rolled enamel rim')):continue
   for vertex in o.data.vertices:
    p=o.matrix_world@vertex.co;r=math.hypot(p.x,p.y);floor=.009 if r<=.05 else .009+(r-.05)*.25 if r<=.07 else r-.056
    clearance=p.z-floor;low=min(low,clearance);bad+=clearance<-.001;count+=1
  tests.append({'name':'food_inside_dish','vertex_count':count,'minimum_clearance_m':low,'penetrating_vertices':bad,'pass':bad==0})
 if tests:CONTACT_AUDIT.append({'id':id,'checks':tests,'pass':all(x['pass'] for x in tests)})

def export(id):
 # Clean triangulation protects tiny manufactured bevels and food cuts from
 # collinear zero-area output; no face-count hiding or validator relaxation.
 for o in root.children_recursive:
  if o.type=='MESH':
   bm=bmesh.new();bm.from_mesh(o.data);bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=1e-8);bmesh.ops.triangulate(bm,faces=list(bm.faces));bmesh.ops.dissolve_degenerate(bm,dist=1e-7,edges=list(bm.edges));bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(o.data);bm.free();o.data.update()
 bpy.context.view_layer.update();audit_connections(id)
 out=FOOD if id in FOOD_IDS else FG
 root['inventory_stackable']=id in FOOD_IDS
 root['preset_quantity']=6 if 'ammunition' in id else 1
 root['quantity_note']='Visual preset contents; authoritative inventory quantities are game data.'
 bpy.ops.object.select_all(action='DESELECT');root.select_set(True)
 for o in root.children_recursive:o.select_set(True)
 bpy.context.view_layer.objects.active=root
 bpy.ops.export_scene.gltf(filepath=str(out/(id+'.glb')),export_format='GLB',use_selection=True,export_extras=True,export_yup=True,export_apply=True)
 triangles=0
 for o in root.children_recursive:
  if o.type=='MESH':o.data.calc_loop_triangles();triangles+=len(o.data.loop_triangles)
 return {'id':id,'asset_path':f'res://assets/{out.name}/{id}.glb','triangles':triangles,'visual_review':'pending','source':'Original Blender exterior game prop'}

sys.path.insert(0,str(P/'tools'))
from fieldgear_wearable_profiles import install
BUILDERS.update(install(globals()))

requested=set(sys.argv[sys.argv.index('--only')+1].split(',')) if '--only' in sys.argv else set(BUILDERS)
old={x['id']:x for x in json.loads((FG/'manifest.json').read_text())} if (FG/'manifest.json').exists() else {}
manifest=[]
for id,fn in BUILDERS.items():
 fn()
 if id in requested:manifest.append(export(id))
 else:
  bpy.context.view_layer.update();audit_connections(id)
  if id in old:manifest.append(old[id])
# Each authored item has its own clean source collection. Enable one collection
# in Blender to inspect canonical metre-scale assets without overlap.
for asset_id in asset_ids:
 item_root=bpy.data.objects.get(asset_id+'__ROOT')
 col=bpy.data.collections.new(asset_id);bpy.context.scene.collection.children.link(col)
 for obj in [item_root]+list(item_root.children_recursive):
  for owner in list(obj.users_collection):owner.objects.unlink(obj)
  col.objects.link(obj)
 col.hide_viewport=asset_id!=asset_ids[0]
 col.hide_render=asset_id!=asset_ids[0]
bpy.ops.wm.save_as_mainfile(filepath=str(FG/'Predator_Isle_Fieldgear_Consumables.blend'))
(FG/'manifest.json').write_text(json.dumps(manifest,indent=2))
(FG/'README.md').write_text('# Field gear and consumables\n\nOriginal exterior-only visual game props, authored with tools/build_fieldgear_assets.py. These are not functional designs or real equipment instructions. Separate fixed objects use metre scale and Y-up GLB export. Original shared project material maps are documented under assets/materials/PROVENANCE.json. Mesh generation and parameter definition do not certify real equipment use. Native visual approval is tracked separately.\n')
(P/'reports/fieldgear_connection_audit.json').write_text(json.dumps({'records':CONTACT_AUDIT,'passed':all(x['pass'] for x in CONTACT_AUDIT)},indent=2))
assert all(x['pass'] for x in CONTACT_AUDIT), 'Actual mesh contact audit failed; inspect reports/fieldgear_connection_audit.json'
print('FIELDGEAR_BUILD_DONE',json.dumps(manifest))
