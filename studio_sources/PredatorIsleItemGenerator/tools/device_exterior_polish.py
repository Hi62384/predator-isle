"""Bounded original exterior refinements; no electrical internals or power claims."""
import bpy,math
from mathutils import Vector

def mesh(lib,name,verts,faces,material,smooth=False):
 m=bpy.data.meshes.new(name);m.from_pydata(verts,[],faces);m.update();o=bpy.data.objects.new(name,m);bpy.context.collection.objects.link(o);bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o;lib.finish(o,name,material)
 for p in o.data.polygons:p.use_smooth=smooth
 return o

def annulus(lib,name,section,material,center=(0,0,.43),sides=48):
 v=[];f=[]
 for r,y in section:
  for i in range(sides):
   a=i*math.tau/sides;v.append((center[0]+r*math.cos(a),y,center[2]+r*math.sin(a)))
 for j in range(len(section)):
  for i in range(sides):f.append((j*sides+i,j*sides+(i+1)%sides,((j+1)%len(section))*sides+(i+1)%sides,((j+1)%len(section))*sides+i))
 return mesh(lib,name,v,f,material,True)

def apply(profile,lib,root):
 if profile=='defensive':
  for o in list(root.children_recursive):
   if o.name=='Broad optical housing' or o.name.startswith('Defensive lamp optics'):bpy.data.objects.remove(o,do_unlink=True)
  lib.mat('Optical rim coating',(.055,.060,.062),.45,.43)
  shell=annulus(lib,'Recessed optical shell',[(.098,.065),(.101,.054),(.101,-.066),(.096,-.080),(.086,-.080),(.086,-.067),(.088,-.054),(.088,.055)],'Optical rim coating')
  rear=lib.cyl('Optical rear cover',(0,.061,.43),.096,.010,'Optical rim coating','Y',48,.001)
  # The structural housing includes its physically overlapping rear cover, so
  # the optional rear bracket seats on an actual exterior face, not an aperture.
  bpy.ops.object.select_all(action='DESELECT');shell.select_set(True);rear.select_set(True);bpy.context.view_layer.objects.active=shell;bpy.ops.object.join()
  # Closed thin reflector bowl, not an opaque lens disk.
  annulus(lib,'Deep reflector bowl',[(.085,-.075),(.073,-.063),(.050,-.042),(.012,-.024),(.008,-.024),(.010,-.021),(.051,-.039),(.075,-.060),(.087,-.074)],'Lamp reflector')
  lib.cyl('Seated LED emitter',(0,-.025,.43),.009,.003,'Warm LED','Y',32,.0003)
  lib.cyl('Clear protective lens',(0,-.0805,.43),.086,.0008,'Clear protective glass','Y',48,.00015)
  # Physical protective window and side ribs seated to the existing side pod.
  lib.box('Power pod access panel',(.13,-.046,.389),(.061,.004,.095),'Optical rim coating',.003)
  for x in [.102,.158]:
   upright=lib.box('Power pod protective upright',(x,0,.484),(.006,.047,.080),'Optical rim coating',.001);upright['contact_target']='Side power pod';upright['contact_point']=[x,.45,0]
  lib.box('Power pod seated top bridge',(.13,0,.522),(.062,.047,.006),'Optical rim coating',.001)
  lib.box('Power pod crystal protective window',(.13,-.023,.483),(.049,.0008,.071),'Clear protective glass',.0003)
  for x in [.108,.152]:
   for z in [.352,.426]:lib.cyl('Power pod panel fastener',(x,-.049,z),.0025,.0012,'Satin alloy','Y',16,.0002)
 if profile=='headlamp':
  for o in list(root.children_recursive):
   if o.name=='Continuous elastic headband':bpy.data.objects.remove(o,do_unlink=True)
  points=[(.047,.012),(.064,.025),(.080,.05),(.086,.08),(.080,.11),(.062,.137),(.034,.154),(0,.16),(-.034,.154),(-.062,.137),(-.080,.11),(-.086,.08),(-.080,.05),(-.064,.025),(-.047,.012)]
  p=[Vector(x) for x in points];curve=[]
  for i in range(len(p)-1):
   a=p[max(0,i-1)];b=p[i];c=p[i+1];d=p[min(len(p)-1,i+2)]
   for j in range(4):
    t=j/4;curve.append(.5*((2*b)+(-a+c)*t+(2*a-5*b+4*c-d)*t*t+(-a+3*b-3*c+d)*t*t*t))
  curve.append(p[-1]);v=[];f=[]
  for i,pt in enumerate(curve):
   t=(curve[min(i+1,len(curve)-1)]-curve[max(i-1,0)]).normalized();n=Vector((-t.y,t.x))
   for off,z in [(-.0008,.0405),(.0008,.0405),(.0008,.0695),(-.0008,.0695)]:v.append((pt.x+n.x*off,pt.y+n.y*off,z))
  for i in range(len(curve)-1):
   for j in range(4):f.append((i*4+j,i*4+(j+1)%4,(i+1)*4+(j+1)%4,(i+1)*4+j))
  f.extend([(3,2,1,0),tuple((len(curve)-1)*4+j for j in range(4))]);mesh(lib,'Continuous elastic headband',v,f,'Olive woven strap',True)
 # Replace placeholder three bars with a non-emissive original readout graphic.
 for o in list(root.children_recursive):
  if 'display bar' in o.name.lower():bpy.data.objects.remove(o,do_unlink=True)
 for o in root.children_recursive:
  if o.type!='MESH':continue
  if 'display' in o.name.lower():
   from pathlib import Path
   texture=Path(__file__).resolve().parents[1]/'assets/textures/devices/field_readout.png'
   m=bpy.data.materials.new('Instrument readout graphic');m.use_nodes=True;bs=m.node_tree.nodes.get('Principled BSDF');bs.inputs['Roughness'].default_value=.32
   tex=m.node_tree.nodes.new('ShaderNodeTexImage');tex.image=bpy.data.images.load(str(texture));m.node_tree.links.new(tex.outputs['Color'],bs.inputs['Base Color']);tex.image.pack();o.data.materials.clear();o.data.materials.append(m)
   uv=o.data.uv_layers.active or o.data.uv_layers.new();xs=[v.co.x for v in o.data.vertices];zs=[v.co.z for v in o.data.vertices];lo=min(xs);w=max(xs)-lo;bottom=min(zs);h=max(zs)-bottom
   for poly in o.data.polygons:
    for li in poly.loop_indices:
     v=o.data.vertices[o.data.loops[li].vertex_index].co;uv.data[li].uv=((v.x-lo)/max(w,.001),(v.z-bottom)/max(h,.001))
   o['preserve_surface_uv']=True
  if o.name.startswith('CrystalModule'):
   # Restrained unequal terminal facets; lower inserted seat remains unchanged.
   z0=min(v.co.z for v in o.data.vertices);z1=max(v.co.z for v in o.data.vertices);height=z1-z0
   for v in o.data.vertices:
    t=(v.co.z-z0)/height
    if t>.5:
     a=math.atan2(v.co.y-o.location.y,v.co.x-o.location.x)
     v.co.z-=height*.035*(1+math.sin(a*2+.4))*t
