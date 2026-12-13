"""Original fixed exterior game props. No functional internals or fabrication data.
Run in Blender background. All dimensions are visual metres, source authored here.
"""
import bpy, math, json, os, sys
from mathutils import Vector
from pathlib import Path
P=Path(__file__).resolve().parents[1]; OUT=P/'assets/equipment'; OUT.mkdir(exist_ok=True)
bpy.ops.object.select_all(action='SELECT'); bpy.ops.object.delete(use_global=False)
M={}
def mat(name,color,metal=0,rough=.5,surface=None):
 m=bpy.data.materials.new(name);m.use_nodes=True;n=m.node_tree.nodes;p=n.get('Principled BSDF');p.inputs['Base Color'].default_value=(*color,1);p.inputs['Metallic'].default_value=metal;p.inputs['Roughness'].default_value=rough
 if surface:
  f=P/'assets/materials'/f'{surface}_normal.png'
  if f.exists():
   t=n.new('ShaderNodeTexImage');t.image=bpy.data.images.load(str(f),check_existing=True);t.image.colorspace_settings.name='Non-Color'; normal=n.new('ShaderNodeNormalMap');normal.inputs['Strength'].default_value=.16;m.node_tree.links.new(t.outputs['Color'],normal.inputs['Color']);m.node_tree.links.new(normal.outputs['Normal'],p.inputs['Normal'])
 M[name]=m;return m
mat('Graphite anodized alloy',(.055,.065,.070),.82,.36,'stainless');mat('Satin alloy',(.48,.50,.52),.85,.36,'stainless');mat('Olive polymer',(.17,.19,.135),0,.61,'polymer');mat('Charcoal rubber',(.025,.028,.030),0,.78,'rubber');mat('Olive woven strap',(.11,.13,.085),0,.85,'canvas');mat('Offwhite ceramic',(.63,.62,.55),0,.44);mat('Amber detail',(.53,.29,.055),.2,.45);mat('Dark LCD',(.035,.073,.063),.15,.26);mat('Lens glass',(.20,.29,.31),.35,.13);mat('Lamp reflector',(.66,.68,.69),.94,.18);mat('Warm LED',(.82,.80,.62),.2,.36);mat('Screen legends',(.43,.57,.45),0,.65)
mat('Clear protective glass',(.65,.74,.76),.05,.10);M['Clear protective glass'].node_tree.nodes.get('Principled BSDF').inputs['Alpha'].default_value=.12;M['Clear protective glass'].surface_render_method='DITHERED'
mat('Aux amber lens',(.32,.23,.08),.15,.35)
mat('Photovoltaic silicon',(.006,.014,.032),.28,.28)
mat('Cell conductors',(.13,.16,.19),.65,.36)
mat('Optical coated glass',(.008,.015,.024),.32,.13)
root=None

def finish(o,name,material,bevel=0):
 o.name=name;o.data.materials.append(M[material]);o.parent=root;o['component_id']=name.lower().replace(' ','_');o['moving']=False
 bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
 if bevel:
  mod=o.modifiers.new('Manufactured edge radius','BEVEL');mod.width=min(bevel,min(o.dimensions)*.18);mod.segments=3
  bpy.context.view_layer.objects.active=o;bpy.ops.object.modifier_apply(modifier=mod.name)
 # Auto UV projections are bounded to individual physical pieces.
 bpy.context.view_layer.objects.active=o;bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.uv.smart_project(angle_limit=1.0,island_margin=.025);bpy.ops.object.mode_set(mode='OBJECT')
 for poly in o.data.polygons: poly.use_smooth=False
 return o

def box(name,loc,scale,material='Olive polymer',bevel=.004):
 bpy.ops.mesh.primitive_cube_add(size=1,location=loc);o=bpy.context.object;o.dimensions=scale;return finish(o,name,material,bevel)

def cyl(name,loc,radius,depth,material='Graphite anodized alloy',axis='Z',vertices=24,bevel=.001):
 bpy.ops.mesh.primitive_cylinder_add(vertices=vertices,radius=radius,depth=depth,location=loc);o=bpy.context.object
 if axis=='Y':o.rotation_euler.x=math.pi/2
 elif axis=='X':o.rotation_euler.y=math.pi/2
 o=finish(o,name,material,bevel)
 for poly in o.data.polygons:
  if len(poly.vertices)==4:poly.use_smooth=True
 return o

def tube(name,points,radius,material='Graphite anodized alloy',sides=8):
 # Curves retain smooth continuous bends without a high-resolution subdivision.
 curve=bpy.data.curves.new(name,'CURVE');curve.dimensions='3D';curve.resolution_u=1;curve.bevel_depth=radius;curve.bevel_resolution=2
 sp=curve.splines.new('POLY');sp.points.add(len(points)-1)
 for p,co in zip(sp.points,points):p.co=(*co,1)
 o=bpy.data.objects.new(name,curve);bpy.context.collection.objects.link(o);bpy.context.view_layer.objects.active=o;o.select_set(True);bpy.ops.object.convert(target='MESH');o=bpy.context.object;o.select_set(False);return finish(o,name,material)

def ring(name,loc,major,minor,material='Graphite anodized alloy',axis='Z'):
 bpy.ops.mesh.primitive_torus_add(major_segments=24,minor_segments=6,location=loc,major_radius=major,minor_radius=minor);o=bpy.context.object
 if axis=='Y':o.rotation_euler.x=math.pi/2
 elif axis=='X':o.rotation_euler.y=math.pi/2
 return finish(o,name,material)

def screw(loc,axis='Y'):
 c=cyl('Recessed fastener',loc,.0021,.0012,'Satin alloy',axis,12,.0002)
 return c

def screen(name,loc,size):
 box(name+' recessed bezel',loc,(size[0]+.008,.008,size[1]+.008),'Charcoal rubber',.003)
 box(name+' display',(loc[0],loc[1]-.0045,loc[2]),(size[0],.001,size[1]),'Dark LCD',.002)
 for i in range(3):box(name+' display bar',(loc[0]-size[0]*.25,loc[1]-.0052,loc[2]+size[1]*(.25-i*.23)),(size[0]*(.35+i*.08),.0003,.0008),'Screen legends',.0001)

def begin(id):
 global root
 col=bpy.data.collections.new(id);bpy.context.scene.collection.children.link(col)
 # Create objects in scene collection; parent ownership is the canonical grouping.
 root=bpy.data.objects.new(id+'__ROOT',None);bpy.context.collection.objects.link(root);root['asset_id']=id;root['units']='metres';root['visual_only']=True
 root['notes']='Original exterior-only fixed game asset. No working internal mechanism. Materials and seams are visual construction detail.'

def flashlight():
 begin('flashlight')
 cyl('Battery body',(0,0,.10),.019,.15)
 for z in [.035,.043,.051,.059,.067,.075,.083,.091,.099,.107]:ring('Grip flute',(0,0,z),.019,.0009,'Charcoal rubber')
 cyl('Tail cap',(0,0,.019),.021,.018,bevel=.002)
 cyl('Tail switch',(0,0,.007),.012,.008,'Charcoal rubber')
 cyl('Head shoulder',(0,0,.185),.027,.036,bevel=.003)
 cyl('Bezel',(0,0,.207),.030,.013,bevel=.002)
 cyl('Reflector',(0,0,.214),.025,.003,'Lamp reflector')
 cyl('LED lens',(0,0,.216),.021,.002,'Lens glass')
 ring('Lens retaining ring',(0,0,.2165),.026,.0014,'Satin alloy')
 box('Side switch',(0,-.024,.178),(.014,.009,.018),'Charcoal rubber',.003)
 tube('Pocket spring clip',[(.019,0,.157),(.024,0,.154),(.026,0,.067),(.024,0,.060)],.0016,'Satin alloy')

def headlamp():
 begin('headlamp')
 box('Main weatherproof shell',(0,0,.055),(.082,.046,.052),'Olive polymer',.005)
 box('Housing rear seam',(0,.020,.055),(.077,.012,.047),'Charcoal rubber',.008)
 cyl('Lamp rear housing',(-.014,-.026,.055),.022,.006,axis='Y',bevel=.001)
 ring('Open bezel',(-.014,-.039,.055),.021,.003,'Graphite anodized alloy','Y')
 vertices=[];faces=[]
 for radius,y in [(.019,-.040),(.016,-.037),(.011,-.0335),(.004,-.031)]:
  for i in range(32):
   a=i*math.tau/32;vertices.append((-.014+radius*math.cos(a),y,.055+radius*math.sin(a)))
 for r in range(3):
  for i in range(32):faces.append((r*32+i,r*32+(i+1)%32,(r+1)*32+(i+1)%32,(r+1)*32+i))
 mesh=bpy.data.meshes.new('Concave reflector');mesh.from_pydata(vertices,[],faces);mesh.update();o=bpy.data.objects.new('Concave reflector',mesh);bpy.context.collection.objects.link(o);bpy.context.view_layer.objects.active=o;bpy.ops.object.select_all(action='DESELECT');o.select_set(True);finish(o,'Concave reflector','Lamp reflector')
 for poly in o.data.polygons:poly.use_smooth=True
 cyl('LED emitter',(-.014,-.032,.055),.0035,.001,'Warm LED','Y',16,.0001)
 cyl('Inset clear lens',(-.014,-.043,.055),.019,.0007,'Clear protective glass','Y',32,.0001)
 cyl('Auxiliary lamp bezel',(.027,-.025,.055),.008,.006,'Graphite anodized alloy','Y')
 cyl('Auxiliary amber lens',(.027,-.029,.055),.0058,.001,'Aux amber lens','Y',20,.0001)
 box('Top glove switch',(.017,0,.083),(.025,.024,.007),'Charcoal rubber',.003)
 for x in [-.047,.047]:
  box('Strap lug',(x,.012,.055),(.013,.018,.035),'Graphite anodized alloy',.003)
 # Continuous curved woven headband, seated through both side lugs.
 points=[(.047,.012),(.064,.025),(.080,.05),(.086,.08),(.080,.11),(.062,.137),(.034,.154),(0,.16),(-.034,.154),(-.062,.137),(-.080,.11),(-.086,.08),(-.080,.05),(-.064,.025),(-.047,.012)]
 vertices=[];faces=[]
 for i,(x,y) in enumerate(points):
  prev=Vector(points[max(0,i-1)]);nxt=Vector(points[min(len(points)-1,i+1)]);t=(nxt-prev).normalized();normal=Vector((-t.y,t.x))
  for offset,z in [(-.001,.0405),(.001,.0405),(.001,.0695),(-.001,.0695)]:vertices.append((x+normal.x*offset,y+normal.y*offset,z))
 for i in range(len(points)-1):
  for j in range(4):faces.append((i*4+j,i*4+(j+1)%4,(i+1)*4+(j+1)%4,(i+1)*4+j))
 faces.extend([(3,2,1,0),tuple((len(points)-1)*4+j for j in range(4))])
 mesh=bpy.data.meshes.new('Continuous webbing');mesh.from_pydata(vertices,[],faces);mesh.update();o=bpy.data.objects.new('Continuous elastic headband',mesh);bpy.context.collection.objects.link(o);bpy.context.view_layer.objects.active=o;bpy.ops.object.select_all(action='DESELECT');o.select_set(True);finish(o,'Continuous elastic headband','Olive woven strap')
 for poly in o.data.polygons:poly.use_smooth=True



def lantern():
 begin('lantern')
 cyl('Weighted base',(0,0,.025),.065,.05,'Olive polymer',bevel=.005)
 cyl('Base seam',(0,0,.052),.063,.007,'Charcoal rubber')
 cyl('Diffuser',(0,0,.14),.052,.17,'Offwhite ceramic',vertices=32,bevel=.004)
 for x,y in [(-.054,-.020),(.054,-.020),(-.054,.020),(.054,.020)]:tube('Protective cage',[(x,y,.05),(x*1.05,y,.10),(x*1.05,y,.20),(x,y,.23)],.003)
 cyl('Top cap',(0,0,.235),.063,.023,'Olive polymer',bevel=.005)
 cyl('Control knob',(0,-.064,.032),.013,.009,'Charcoal rubber','Y',16,.002)
 tube('Carry bail',[(.052*math.cos(i*math.pi/20),0,.245+.085*math.sin(i*math.pi/20)) for i in range(21)],.004,'Graphite anodized alloy')
 for z in [.075,.209]:ring('Diffuser seating seal',(0,0,z),.053,.002,'Charcoal rubber')


def radio():
 begin('radio')
 box('Radio chassis',(0,0,.11),(.075,.045,.16),'Olive polymer',.009)
 box('Rear battery pack',(0,.024,.10),(.067,.020,.13),'Charcoal rubber',.006)
 box('Front fascia',(0,-.024,.113),(.064,.007,.14),'Graphite anodized alloy',.006)
 screen('Status',(0,-.030,.155),(.047,.029))
 for i in range(6):box('Speaker slot',(0,-.029,.084+i*.006),(.044-.004*abs(i-2),.003,.0028),'Charcoal rubber',.001)
 for x in [-.019,0,.019]:cyl('Control key',(x,-.031,.125),.004,.004,'Charcoal rubber','Y',12)
 cyl('Volume dial',(.023,0,.201),.010,.021,'Charcoal rubber',vertices=16)
 cyl('Antenna socket',(-.022,0,.202),.009,.017)
 tube('Flexible antenna',[(-.022,0,.206),(-.024,0,.27),(-.028,0,.35)],.0035,'Charcoal rubber')
 box('Side push button',(-.041,0,.14),(.009,.025,.04),'Charcoal rubber',.003)
 tube('Belt clip',[(0,.036,.17),(0,.043,.166),(0,.043,.065),(0,.037,.06)],.004,'Charcoal rubber')
 for x in [-.025,.025]:screw((x,-.031,.052))


def portable_floodlight():
 begin('portable_floodlight')
 box('Diecast lamp shell',(0,0,.47),(.25,.065,.18),'Graphite anodized alloy',.015)
 box('Recessed black gasket',(0,-.035,.47),(.225,.006,.155),'Charcoal rubber',.010)
 box('Reflector panel',(0,-.039,.47),(.210,.003,.14),'Lamp reflector',.008)
 for x in [-.065,-.022,.022,.065]:
  for z in [.43,.47,.51]:box('LED array',(x,-.042,z),(.025,.002,.018),'Warm LED',.002)
 for x in [-.11,.11]:
  tube('Tilt bracket',[(x,0,.48),(x,.04,.35),(x*.4,.04,.32)],.008)
  cyl('Tilt lock',(x,0,.47),.014,.018,'Charcoal rubber','X')
 tube('Stand column',[(0,.04,.08),(0,.04,.34)],.013)
 for a in [0,2.094,4.189]:
  tube('Tripod leg',[(0,.04,.16),(.08*math.cos(a),.04+.08*math.sin(a),.09),(.22*math.cos(a),.04+.22*math.sin(a),.025)],.009)
  box('Rubber foot',(.22*math.cos(a),.04+.22*math.sin(a),.018),(.044,.035,.018),'Charcoal rubber',.005)

def battery_pack():
 begin('battery_pack')
 box('Battery shell',(0,0,.075),(.15,.095,.13),'Olive polymer',.012)
 box('Top gasket',(0,0,.144),(.146,.092,.009),'Charcoal rubber',.003)
 box('Top terminal cover',(0,0,.154),(.14,.087,.016),'Olive polymer',.005)
 for x in [-.07,.07]:
  for y in [-.025,.025]:box('Protective corner rib',(x,y,.072),(.012,.018,.13),'Charcoal rubber',.004)
 tube('Folding carry handle',[(-.047,0,.164),(-.047,0,.2),(-.035,0,.21),(.035,0,.21),(.047,0,.20),(.047,0,.164)],.005,'Charcoal rubber')
 screen('Charge indicator',(0,-.05,.113),(.041,.014))
 for x in [-.034,.034]:cyl('Covered connector',(x,-.05,.061),.014,.008,'Charcoal rubber','Y')

def power_distribution_box():
 begin('power_distribution_box')
 box('Weatherproof housing',(0,0,.11),(.28,.13,.20),'Olive polymer',.015)
 box('Lid seam',(0,-.065,.11),(.268,.010,.19),'Charcoal rubber',.008)
 box('Front cover',(0,-.073,.11),(.26,.016,.18),'Olive polymer',.009)
 for x in [-.085,0,.085]:
  cyl('Protected outlet flange',(x,-.085,.10),.028,.009,'Charcoal rubber','Y')
  cyl('Closed outlet cap',(x,-.093,.10),.024,.005,'Graphite anodized alloy','Y')
 for x in [-.11,.11]:screw((x,-.083,.18));screw((x,-.083,.04))
 box('Safety switch cover',(.065,-.085,.165),(.044,.009,.028),'Amber detail',.004)
 tube('Carry handle',[(-.07,0,.215),(-.07,0,.25),(.07,0,.25),(.07,0,.215)],.007,'Charcoal rubber')

def portable_receiver():
 begin('portable_receiver')
 box('Receiver cabinet',(0,0,.115),(.24,.085,.18),'Olive polymer',.013)
 box('Front fascia',(0,-.046,.115),(.222,.008,.16),'Graphite anodized alloy',.006)
 cyl('Speaker surround',(-.057,-.052,.11),.055,.008,'Charcoal rubber','Y',32,.002)
 for i in range(10):box('Speaker grille slat',(-.057,-.058,.067+i*.009),(.080,.002,.002),'Graphite anodized alloy',.0006)
 screen('Tuning scale',(.061,-.053,.16),(.070,.020))
 cyl('Tuning knob',(.068,-.059,.10),.024,.014,'Charcoal rubber','Y',24,.002)
 cyl('Volume knob',(.035,-.057,.055),.008,.010,'Charcoal rubber','Y')
 tube('Carry handle',[(-.075,0,.21),(-.075,0,.255),(.075,0,.255),(.075,0,.21)],.006,'Charcoal rubber')
 tube('Telescoping antenna',[(.10,.02,.205),(.14,.02,.34),(.16,.02,.40)],.002,'Satin alloy')

def optical_objective(name,loc,radius,outward=-1):
 # Recessed dark optical stack: retaining lip, concave coated lens and iris.
 x,y,z=loc
 ring(name+' retaining lip',loc,radius*.91,radius*.09,'Graphite anodized alloy','Y')
 cyl(name+' dark iris',(x,y-outward*radius*.19,z),radius*.83,radius*.04,'Charcoal rubber','Y',32,.0001)
 verts=[];faces=[]
 for r,depth in [(radius*.83,0),(radius*.57,-radius*.12),(radius*.19,-radius*.19)]:
  for i in range(32):
   a=i*math.tau/32;verts.append((x+r*math.cos(a),y+outward*depth,z+r*math.sin(a)))
 for j in range(2):
  for i in range(32):
   f=(j*32+i,j*32+(i+1)%32,(j+1)*32+(i+1)%32,(j+1)*32+i)
   faces.append(f if outward==-1 else tuple(reversed(f)))
 faces.append(tuple(range(64,96)) if outward==-1 else tuple(reversed(range(64,96))))
 mesh=bpy.data.meshes.new(name+' concave glass');mesh.from_pydata(verts,[],faces);mesh.update()
 ob=bpy.data.objects.new(name+' coated lens',mesh);bpy.context.collection.objects.link(ob);bpy.context.view_layer.objects.active=ob;ob.select_set(True);finish(ob,ob.name,'Optical coated glass')
 for poly in ob.data.polygons:poly.use_smooth=True
 ob.select_set(False)

def solar_power_unit():
 begin('solar_power_unit')
 for side in [-1,1]:
  x=side*.162
  box('Folding alloy frame',(x,0,.16),(.32,.024,.30),'Graphite anodized alloy',.006)
  box('Solar glass',(x,-.014,.16),(.299,.003,.279),'Charcoal rubber',.002)
  for i in range(4):
   for j in range(5):
    box('Photovoltaic cell',(x-.112+i*.074,-.016,.050+j*.054),(.068,.001,.048),'Photovoltaic silicon',0)
    for b in [-1,1]:
     box('Fine cell busbar',(x-.112+i*.074+b*.018,-.01665,.050+j*.054),(.00032,.00012,.047),'Cell conductors',0)
    for f in range(7):
     box('Cell collector trace',(x-.112+i*.074,-.01662,.032+j*.054+f*.006),(.067,.00008,.00009),'Cell conductors',0)
  tube('Rear kickstand',[(x-.11,.018,.27),(x-.11,.18,.015),(x+.11,.18,.015),(x+.11,.018,.27)],.004,'Satin alloy')
 for z in [.065,.25]:cyl('Folding hinge',(0,0,z),.007,.032,'Satin alloy',vertices=16)
 box('Charge controller',(0,.04,.14),(.095,.035,.12),'Olive polymer',.008)
 tube('Carry handle',[(-.055,0,.315),(-.055,0,.35),(.055,0,.35),(.055,0,.315)],.005,'Charcoal rubber')

def portable_generator():
 begin('portable_generator')
 for y in [-.16,.16]:tube('Protective tubular frame',[(-.23,y,.025),(-.23,y,.38),(-.20,y,.405),(.20,y,.405),(.23,y,.38),(.23,y,.025),(-.23,y,.025)],.012)
 for x in [-.23,.23]:tube('Frame crossmember',[(x,-.16,.025),(x,.16,.025)],.012)
 box('Fuel tank',(0,0,.337),(.36,.27,.096),'Olive polymer',.018)
 cyl('Tank cap',(.10,0,.397),.028,.016,'Charcoal rubber',bevel=.003)
 cyl('Alternator enclosure',(.085,0,.17),.10,.18,'Graphite anodized alloy','X',32,.006)
 for z in [.10,.13,.16,.19,.22]:box('Cooling fin',(-.09,0,z),(.12,.18,.010),'Satin alloy',.003)
 box('Control panel',(0,-.176,.20),(.35,.025,.20),'Graphite anodized alloy',.008)
 for x in [-.10,0]:cyl('Outlet cover',(x,-.193,.18),.025,.007,'Charcoal rubber','Y')
 screen('Status',(.095,-.194,.24),(.052,.025))
 box('Switch',(.095,-.196,.17),(.025,.010,.027),'Amber detail',.003)
 for x in [-.19,.19]:
  for y in [-.16,.16]:box('Isolation foot',(x,y,.015),(.065,.050,.025),'Charcoal rubber',.006)

def air_quality_monitor():
 begin('air_quality_monitor')
 box('Sensor housing',(0,0,.095),(.074,.038,.15),'Olive polymer',.010)
 screen('Air display',(0,-.021,.115),(.050,.047))
 for i in range(5):box('Sample grille',(0,-.021,.042+i*.006),(.046,.003,.0024),'Charcoal rubber',.001)
 for x in [-.018,.018]:cyl('Sealed key',(x,-.023,.077),.006,.004,'Charcoal rubber','Y')
 box('Sensor crown',(0,0,.177),(.062,.032,.018),'Charcoal rubber',.004)
 for x in [-.022,-.011,0,.011,.022]:box('Crown vent',(x,-.017,.177),(.004,.002,.009),'Graphite anodized alloy',.001)
 box('Belt retention clip',(0,.026,.10),(.028,.010,.095),'Charcoal rubber',.003)

def radiation_detector():
 begin('radiation_detector')
 box('Survey meter',(0,0,.095),(.11,.052,.16),'Olive polymer',.010)
 screen('Reading',(0,-.029,.13),(.078,.045))
 cyl('Range selector',(.025,-.031,.066),.016,.012,'Charcoal rubber','Y')
 cyl('Confirm key',(-.028,-.03,.064),.007,.006,'Charcoal rubber','Y')
 cyl('Probe body',(.105,0,.10),.017,.16,'Satin alloy',vertices=24,bevel=.003)
 cyl('Probe head',(.105,0,.19),.026,.027,'Graphite anodized alloy',bevel=.003)
 for z in [.065,.135]:box('Probe retention cradle',(.073,0,z),(.034,.034,.018),'Charcoal rubber',.003)
 tube('Probe cable',[(.105,0,.015),(.11,.025,-.015),(.055,.043,-.023),(.01,.04,.005),(.01,.02,.015)],.003,'Charcoal rubber')

def field_research_scanner():
 begin('field_research_scanner')
 box('Scanner body',(0,0,.11),(.15,.095,.12),'Graphite anodized alloy',.014)
 screen('Research display',(0,-.05,.125),(.106,.055))
 optical_objective('Optical sensor',(-.043,-.057,.075),.014)
 for x in [.025,.05]:cyl('User control',(x,-.053,.074),.006,.005,'Charcoal rubber','Y')
 tube('Reinforced grip',[(-.055,0,.17),(-.055,0,.225),(-.04,0,.24),(.04,0,.24),(.055,0,.225),(.055,0,.17)],.009,'Charcoal rubber')
 for x in [-.07,.07]:box('Impact bumper',(x,0,.11),(.020,.10,.10),'Olive polymer',.009)
 optical_objective('Rear sensing aperture',(0,.058,.11),.030,1)

def navigation_device():
 begin('navigation_device')
 box('Handheld navigator',(0,0,.091),(.073,.032,.145),'Olive polymer',.012)
 box('Rubber perimeter',(0,.003,.089),(.079,.030,.148),'Charcoal rubber',.013)
 box('Face plate',(0,-.017,.094),(.065,.008,.133),'Olive polymer',.009)
 screen('Navigation map',(0,-.024,.115),(.048,.057))
 cyl('Directional pad',(0,-.025,.055),.014,.006,'Charcoal rubber','Y',16,.001)
 for x in [-.023,.023]:cyl('Function key',(x,-.026,.067),.0045,.004,'Charcoal rubber','Y',12)
 tube('Lanyard loop',[(-.016,0,.015),(-.016,0,.0),(.016,0,.0),(.016,0,.015)],.002,'Charcoal rubber')


def light_stake():
 begin('light_stake')
 cyl('Ground stake',(0,0,.18),.009,.36,'Graphite anodized alloy',vertices=16)
 box('Foot tab',(0,0,.09),(.09,.022,.010),'Graphite anodized alloy',.003)
 cyl('Lamp head',(0,0,.39),.031,.067,'Olive polymer',bevel=.005)
 cyl('Diffuser window',(0,0,.403),.032,.033,'Offwhite ceramic',bevel=.002)
 cyl('Weather cap',(0,0,.436),.034,.012,'Graphite anodized alloy',bevel=.003)
 cyl('Ground collar',(0,0,.02),.013,.036,'Charcoal rubber')

def area_light_beacon():
 begin('area_light_beacon')
 cyl('Stable weighted base',(0,0,.023),.08,.046,'Olive polymer',bevel=.006)
 cyl('Battery tower',(0,0,.105),.040,.12,'Charcoal rubber',bevel=.006)
 cyl('All round beacon lens',(0,0,.195),.054,.078,'Amber detail',vertices=32,bevel=.007)
 for z in [.165,.182,.199,.216]:ring('Lens optics rib',(0,0,z),.054,.0012,'Amber detail')
 cyl('Weatherproof crown',(0,0,.241),.057,.014,'Graphite anodized alloy',bevel=.004)
 box('Base switch',(0,-.078,.026),(.027,.008,.016),'Charcoal rubber',.003)

def cave_light_marker():
 begin('cave_light_marker')
 box('Rugged marker body',(0,0,.046),(.040,.025,.080),'Olive polymer',.007)
 box('Frosted light strip',(0,-.014,.052),(.027,.004,.047),'Offwhite ceramic',.005)
 ring('Hanging eye',(0,0,.094),.009,.002,'Satin alloy','Y')
 box('Rear spring clip',(0,.018,.043),(.023,.006,.067),'Charcoal rubber',.003)
 cyl('Sealed switch',(0,-.015,.019),.006,.004,'Charcoal rubber','Y',12)

def cable_assembly():
 begin('cable_assembly')
 pts=[]
 for i in range(145):
  t=i/144;a=t*math.tau*3;pts.append((.09*math.cos(a),.09*math.sin(a),.012+t*.023))
 pts=[(.15,-.04,.012),(.11,-.025,.012)]+pts+[(.12,.015,.035),(.17,.025,.035)]
 tube('Flexible coiled cable',pts,.005,'Charcoal rubber')
 cyl('Molded plug A',(.168,-.04,.012),.013,.038,'Olive polymer','X',16,.003)
 cyl('Molded plug B',(.19,.025,.035),.012,.038,'Graphite anodized alloy','X',16,.003)
 for x in [.145,.151,.157]:cyl('Strain relief A',(x,-.04,.012),.007,.003,'Charcoal rubber','X',12,.0005)
 for x in [.166,.172,.178]:cyl('Strain relief B',(x,.025,.035),.007,.003,'Charcoal rubber','X',12,.0005)

def motion_alarm():
 begin('motion_alarm')
 box('Weatherproof sensor enclosure',(0,0,.066),(.072,.043,.11),'Olive polymer',.013)
 box('Rear wall bracket',(0,.027,.066),(.047,.017,.08),'Graphite anodized alloy',.005)
 box('Fresnel sensor window',(0,-.025,.087),(.049,.010,.037),'Offwhite ceramic',.010)
 for i in range(5):box('Lens facet',(0,-.031,.075+i*.006),(.045,.001,.001),'Offwhite ceramic',.0003)
 for i in range(4):box('Alarm sound port',(0,-.023,.031+i*.006),(.031,.003,.002),'Charcoal rubber',.001)
 cyl('Status window',(.022,-.023,.059),.003,.002,'Amber detail','Y',12,.0003)

def surveillance_camera():
 begin('surveillance_camera')
 box('Camera housing',(0,0,.12),(.083,.16,.074),'Olive polymer',.010)
 box('Sunshade',(0,-.014,.162),(.102,.20,.008),'Graphite anodized alloy',.003)
 box('Front gasket',(0,-.083,.12),(.076,.008,.067),'Charcoal rubber',.009)
 cyl('Objective backing',(0,-.089,.12),.026,.008,'Graphite anodized alloy','Y',32,.001)
 optical_objective('Camera objective',(0,-.102,.12),.024)
 for i in range(8):
  a=i*math.tau/8;cyl('Illuminator',(math.cos(a)*.029,-.088,.12+math.sin(a)*.029),.0025,.002,'Warm LED','Y',8,.0002)
 cyl('Tilt joint',(0,.025,.073),.018,.06,'Graphite anodized alloy','X',16,.003)
 tube('Wall mounting arm',[(0,.025,.075),(0,.065,.038),(0,.13,.038)],.010)
 box('Wall mounting plate',(0,.14,.038),(.068,.012,.068),'Graphite anodized alloy',.005)

def advanced_medical_device():
 begin('advanced_medical_device')
 box('Portable monitor housing',(0,0,.12),(.24,.085,.19),'Offwhite ceramic',.014)
 for x in [-.119,.119]:box('Impact bumper',(x,0,.12),(.018,.095,.18),'Charcoal rubber',.008)
 screen('Observation display',(-.025,-.046,.137),(.150,.093))
 cyl('Selector dial',(.091,-.048,.10),.014,.012,'Charcoal rubber','Y',20,.002)
 for z in [.142,.169]:cyl('Function button',(.092,-.048,z),.006,.005,'Olive polymer','Y',12)
 for x in [-.075,-.025,.025]:cyl('Covered accessory port',(x,-.047,.05),.010,.004,'Charcoal rubber','Y')
 tube('Carry handle',[(-.065,0,.22),(-.065,0,.26),(.065,0,.26),(.065,0,.22)],.008,'Charcoal rubber')
 box('Folding support',(0,.055,.092),(.16,.010,.12),'Olive polymer',.004)

BUILDERS={'flashlight':flashlight,'headlamp':headlamp,'lantern':lantern,'radio':radio,'portable_floodlight':portable_floodlight,'battery_pack':battery_pack,'power_distribution_box':power_distribution_box,'portable_receiver':portable_receiver,'solar_power_unit':solar_power_unit,'portable_generator':portable_generator,'air_quality_monitor':air_quality_monitor,'radiation_detector':radiation_detector,'field_research_scanner':field_research_scanner,'navigation_device':navigation_device,'light_stake':light_stake,'area_light_beacon':area_light_beacon,'cave_light_marker':cave_light_marker,'cable_assembly':cable_assembly,'motion_alarm':motion_alarm,'surveillance_camera':surveillance_camera,'advanced_medical_device':advanced_medical_device}


def export_asset(id):
 bpy.ops.object.select_all(action='DESELECT');root.select_set(True)
 for o in root.children_recursive:o.select_set(True)
 bpy.context.view_layer.objects.active=root
 bpy.ops.export_scene.gltf(filepath=str(OUT/(id+'.glb')),export_format='GLB',use_selection=True,export_extras=True,export_yup=True,export_apply=True)
 return sum(len(o.data.polygons) for o in root.children_recursive if o.type=='MESH')

def build_all():
 manifest=[]
 for id,fn in BUILDERS.items():
  fn();poly=export_asset(id)
  col=bpy.data.collections[id]
  for obj in [root]+list(root.children_recursive):
   for current in list(obj.users_collection):current.objects.unlink(obj)
   col.objects.link(obj)
  root.location=(len(manifest)%4*.80,len(manifest)//4*.80,0)
  manifest.append({'id':id,'path':f'res://assets/equipment/{id}.glb','polygon_faces':poly,'original':True,'status':'authored; native visual review pending'})
 bpy.ops.file.pack_all();bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'Predator_Isle_Equipment.blend'))
 (OUT/'manifest.json').write_text(json.dumps(manifest,indent=2))
 (OUT/'README.md').write_text('# Original equipment models\n\nOriginal Blender-authored exterior game props for Predator Isle. Rebuild with tools/build_equipment_assets.py. UVs and fixed components are included. PBR normal maps are original project materials; see assets/materials/PROVENANCE.json. No functional internals, animation clips or certified equipment performance are included. These are distinct authored models, not runtime placeholders.\n')
 print('EQUIPMENT_BUILD_DONE',json.dumps(manifest))

if __name__ == "__main__": build_all()
