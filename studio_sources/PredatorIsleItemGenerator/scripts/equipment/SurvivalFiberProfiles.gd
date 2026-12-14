extends RefCounted
## Original flexible equipment profile construction; coiled cordage is a visual asset.
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/generation/ProceduralGeometry.gd")
const M=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd")
const A=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/MaterialToolConstruction.gd")
const H=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/HybridEquipment.gd")
const ROPE_PROFILES=["string","twine","primitive","braided","sinew","insect_silk","synthetic","cable"]
const BAG_IDS={"pouch":"small_pouch","satchel":"satchel","small_backpack":"small_backpack","expedition":"expedition_backpack","framed_cargo":"heavy_cargo_pack"}
static func supports(id:String)->bool:return id=="rope_cordage_backend" or id in BAG_IDS.values()
static func p(c:Dictionary,k:String,d:float)->float:return float(c.get("parameters",{}).get(k,d))
static func mid(c:Dictionary,k:String,d:String)->String:return M.canonical_id(str(c.get("materials",{}).get(k,d)))
static func enabled(c:Dictionary,k:String,d:bool=false)->bool:return bool(c.get("optional_components",{}).get(k,d))
static func part(r:Node3D,c:Dictionary,mesh:Mesh,label:String,key:String,fallback:String,volume:float=0)->MeshInstance3D:
 var material_id=mid(c,key,fallback);var n=G.mesh_node(r,mesh,label,M.make(material_id,float(c.get("condition",1)),int(c.get("seed",731)),float(c.get("quality",1))),material_id,volume)
 n.set_meta("component_id",key);n.set_meta("uv_units","metres");return n
static func generate(bp:Dictionary,c:Dictionary)->Node3D:
 if str(c.get("profile_id","")) in BAG_IDS and str(bp.get("id",""))==BAG_IDS[str(c.profile_id)]:return bag(c)
 if str(bp.get("id",""))!="rope_cordage_backend" or str(c.get("profile_id","")) not in ROPE_PROFILES:return null
 return rope(c)
static func rope(c:Dictionary)->Node3D:
 var root=Node3D.new();root.name="CoiledCordage"
 var length=p(c,"length",4);var diameter=p(c,"diameter",.010);var flex=p(c,"flexibility",.7);var core=p(c,"core_thickness",.25) if enabled(c,"core") else 0.0
 var strands=clampi(int(p(c,"strand_count",3)),2,8);var pattern=str(c.get("parameters",{}).get("pattern","laid"));var material_id=mid(c,"fibers","braided_natural_rope")
 var is_wire=material_id=="steel_cable";var is_sinew=material_id=="sinew_cord"
 var turns=maxi(2,int(ceil(length/(TAU*.15))));var samples_per_turn:int=[36,48,64][clampi(int(c.get("lod",1)),0,2)]
 var samples=turns*samples_per_turn;var seed_value=int(c.get("seed",731));var phase=posmod(seed_value,107)*.038
 var path:=coil_centerline(length,diameter,flex,float(c.get("quality",1)),seed_value,samples,turns)
 var outward:Array=[];var across:Array=[]
 for i in range(path.size()):
  var direction:Vector3=(path[mini(i+1,samples)]-path[maxi(i-1,0)]).normalized()
  var radial:Vector3=Vector3(path[i].x,0,path[i].z).normalized()
  radial=(radial-direction*radial.dot(direction)).normalized()
  outward.append(radial);across.append(direction.cross(radial).normalized())
 var strand_radius=diameter*(.25 if strands<=3 else .18 if strands<=5 else .135)
 var orbit=diameter*.5-strand_radius
 if core>0:orbit=maxf(orbit,diameter*core*.5+strand_radius*.65)
 var twists=float(turns)*minf(float(samples_per_turn)/10.0,4.8)
 var assemblies={"fibers":[],"finished_ends":[]}
 for strand in range(strands):
  var points:Array=[]
  for i in path.size():
   var t=float(i)/samples;var theta=t*TAU*twists+TAU*strand/strands
   if pattern=="braided":theta+=.36*sin(t*TAU*twists*.5+TAU*strand/strands)
   var radial=orbit*(1+.045*sin(theta*2+phase)) if not is_wire else orbit
   points.append(path[i]+outward[i]*cos(theta)*radial+across[i]*sin(theta)*radial*(.65 if is_sinew else 1.0))
  var label="LaidStrand%02d"%strand
  var node=part(root,c,tube(points,strand_radius,[4,5,6][clampi(int(c.get("lod",1)),0,2)]),label,"fibers","braided_natural_rope",PI*strand_radius*strand_radius*length*1.08)
  node.set_meta("cordage_path",points);assemblies.fibers.append(label)
 if core>0:part(root,c,tube(path,diameter*core*.5,8),"InnerCore","core","primitive_plant_cord",PI*pow(diameter*core*.5,2)*length)
 for end in [0,1]:
  var index=0 if end==0 else samples;var direction=1 if end==0 else -1;var endpath:Array=[]
  for j in range(4):endpath.append(path[index+direction*j])
  var fitting=mid(c,"finished_ends","sinew_cord");var label="FinishedEnd%d"%end
  if M.material_family(fitting)=="metals" or fitting in ["leather","rawhide","natural_resin"]:
   part(root,c,G.pipe(endpath,diameter*.52,diameter*.07,12),label,"finished_ends","leather",TAU*diameter*.5*diameter*.07*endpath[0].distance_to(endpath[-1]))
  else:
   var bind:Array=[]
   for j in range(49):
    var t=float(j)/48;var u:float=t*3.0;var j0:int=mini(int(floor(u)),2);var blend:float=u-j0
    var i0:int=index+direction*j0;var i1:int=i0+direction
    var center:Vector3=path[i0].lerp(path[i1],blend);var angle=t*TAU*5
    var axis:Vector3=outward[i0].lerp(outward[i1],blend).normalized()
    var binormal:Vector3=across[i0].lerp(across[i1],blend).normalized()
    bind.append(center+axis*cos(angle)*diameter*.52+binormal*sin(angle)*diameter*.52)
   part(root,c,tube(bind,diameter*.065,6),label,"finished_ends","sinew_cord",PI*pow(diameter*.065,2)*TAU*diameter*.52*5)
  assemblies.finished_ends.append(label)
 root.set_meta("assemblies",assemblies);root.set_meta("complete",true);root.set_meta("sockets",[])
 root.set_meta("cordage_length_m",length);root.set_meta("cordage_centerline_length_m",path_length(path));root.set_meta("construction_family","wire_lay" if is_wire else "flat_sinew_lay" if is_sinew else pattern+"_fiber_lay")
 return root

# A visible, seated loose tail at the bottom and a distinct final turn
# replace the perfectly stacked circular hoops. Solve the actual sampled
# centreline length rather than claiming length from the nominal radius.
static func coil_centerline(length:float,diameter:float,flex:float,quality:float,seed_value:int,samples:int,turns:int)->Array:
 var phase:float=posmod(731 if quality>=1.0 else seed_value,107)*.038
 var winding:float=turns-.24
 var path:Array=[]
 var pitch:float=diameter*1.38
 var radius:float=length/(TAU*winding)
 for i in range(samples+1):
  var t:float=float(i)/samples;var a:float=t*TAU*winding
  var tail:float=pow(1.0-clampf(t*winding/.25,0,1),2)
  var final_turn:float=pow(clampf((t*winding-winding+.23)/.23,0,1),2)
  var variation:float=(.009+.018*flex)*(1.0-.55*quality)
  var wobble:float=1.0+variation*sin(a*2.0+phase)+variation*.45*sin(a*3.0-phase)
  var r:float=radius*wobble*(1.0+(.18+.14*flex)*tail+.05*final_turn)
  path.append(Vector3(cos(a)*r,diameter*.65+t*winding*pitch,sin(a)*r*(.94+.04*flex)))
 # Only scale the planar radius; the vertical turn spacing is never
 # compressed. Four corrections converge to the target for valid profiles.
 for iteration in range(4):
  var factor:float=length/maxf(path_length(path),.001)
  for i in path.size():
   var point:Vector3=path[i];point.x*=factor;point.z*=factor;path[i]=point
 return path

static func path_length(path:Array)->float:
 var length:float=0.0
 for i in range(1,path.size()):length+=path[i-1].distance_to(path[i])
 return length

static func bag(c:Dictionary)->Node3D:
 var root=Node3D.new();root.name="TailoredBag";var profile=str(c.profile_id);var w=p(c,"width",.34);var h=p(c,"height",.48);var d=p(c,"depth",.18)
 var cfg=c.duplicate(true);cfg.parameters.length=h;cfg.materials.body=mid(c,"body","canvas");cfg.materials.fabric=cfg.materials.body;cfg.materials.fittings=mid(c,"straps","leather");cfg.materials.handle=cfg.materials.fittings;cfg.materials.hardware="steel"
 # Preserve the actual selected cordage ID; strap() dispatches geometry
 # by material family, not by a legacy alias.
 H._soft_body(root,cfg,w,h,d)
 flap(root,cfg,w*.95,h,d,"OverlappingLid")
 var shoulder=p(c,"strap_spacing",.25)
 if profile in ["small_backpack","expedition","framed_cargo"]:
  for sign_value in [-1,1]:
   var upper=Vector3(sign_value*w*shoulder,h*.88,-H._body_surface_z(w,h,d,sign_value*w*shoulder,h*.88)+.001);var lower=Vector3(sign_value*w*shoulder,h*.12,-H._body_surface_z(w,h,d,sign_value*w*shoulder,h*.12)+.001)
   H._contact(root,"shoulder_top"+str(sign_value),upper,"BagBody",.004);H._contact(root,"shoulder_bottom"+str(sign_value),lower,"BagBody",.004)
   strap(root,cfg,[upper,Vector3(sign_value*w*shoulder,h*.72,-d*.92),Vector3(sign_value*w*shoulder,h*.35,-d*1.04),lower],.043,"ShoulderStrap%d"%sign_value)
 else:
  var rise=h*(.18 if profile=="pouch" else .9)
  var attach_x=w*.5*(.84+.16*sin(.78*PI));var shift=.007*sin(.78*PI)*.78
  var left=Vector3(-attach_x+shift,h*.78,0);var right=Vector3(attach_x+shift,h*.78,0)
  strap(root,cfg,[left,Vector3(-w*.50,h+rise,0),Vector3(w*.50,h+rise,0),right],.018 if profile=="pouch" else .032,"CarrySling")
  H._contact(root,"sling_left",left,"BagBody",.004);H._contact(root,"sling_right",right,"BagBody",.004)
 if enabled(c,"extra_pockets",profile in ["expedition","framed_cargo"]):
  var count=clampi(int(p(c,"compartments",2)),1,4)
  for i in range(count):
   var pocket=Node3D.new();pocket.name="SewnPocket%d"%i;root.add_child(pocket);pocket.position=Vector3((float(i)-float(count-1)*.5)*w*.83/count,h*.13,d*.40)
   var pcfg=cfg.duplicate(true);pcfg.materials.body=mid(c,"extra_pockets","canvas");pcfg.materials.fabric=pcfg.materials.body
   H._soft_body(pocket,pcfg,w*.76/count,h*.37,d*.32,"PocketBody");flap(pocket,pcfg,w*.74/count,h*.37,d*.32,"PocketLid")
 if enabled(c,"frame",profile=="framed_cargo"):
  for sign_value in [-1,1]:
   part(root,c,tube([Vector3(sign_value*w*.36,h*.03,-d*.52),Vector3(sign_value*w*.36,h*.95,-d*.52)],.009,10),"FrameUpright%d"%sign_value,"frame","aluminum_alloy",PI*.009*.009*h*.92*.28)
  for y in [h*.10,h*.50,h*.88]:part(root,c,tube([Vector3(-w*.36,y,-d*.52),Vector3(w*.36,y,-d*.52)],.008,10),"FrameCrossbar%d"%int(y*1000),"frame","aluminum_alloy",PI*.008*.008*w*.72*.28)
 var backing=part(root,c,backing_mesh(w,h,d),"BackingPanel","backing","cloth",w*.65*h*.70*.003)
 H._contact(root,"backing_seated_center",Vector3(0,h*.49,-H._body_surface_z(w,h,d,0,h*.49)-.001),"BagBody",.006)
 if enabled(c,"padding"):
  for side in [-1,1]:
   var pad=part(root,c,G.rounded_box(Vector3(w*.30,h*.55,.022),.009),"BackPadding%d"%side,"padding","cloth",w*.30*h*.55*.022)
   pad.position=Vector3(side*w*.21,h*.49,-d*.48)
 if enabled(c,"hip_belt"):
  var hipcfg=cfg.duplicate(true);hipcfg.materials.fittings=mid(c,"hip_belt","leather")
  strap(root,hipcfg,[Vector3(-w*.38,h*.13,-d*.42),Vector3(-w*.68,h*.13,-d*.75),Vector3(0,h*.13,-d*1.1),Vector3(w*.68,h*.13,-d*.75),Vector3(w*.38,h*.13,-d*.42)],.065,"HipBelt")
 var closure=str(c.parameters.get("closure_type","buckle"))
 var closecfg=cfg.duplicate(true);closecfg.materials.fittings=mid(c,"closure","leather")
 for side in [-1,1]:
  var x=side*w*.25
  if closure=="buckle":
   strap(root,closecfg,[Vector3(x,h*.92,d*.25),Vector3(x,h*.73,d*.48),Vector3(x,h*.55,d*.48)],.020,"ClosureTab%d"%side)
   H._fitting(root,cfg,"buckle",Vector3(x,h*.65,d*.49),"ClosureBuckle%d"%side)
  else:
   var cord=[Vector3(x,h*.85,d*.32),Vector3(x*.8,h*.75,d*.49),Vector3(-x*.8,h*.70,d*.50),Vector3(-x,h*.78,d*.39)]
   strap(root,closecfg,cord,.008,"LacedClosure%d"%side)
 # Canonical component roles are public editor roles, not private material
 # keys such as fittings/fabric. This also keeps component isolation useful.
 for child in root.get_children():
  var label:String=str(child.name)
  if label.begins_with("SewnPocket"):assign_role(child,"extra_pockets")
  elif label.begins_with("ShoulderStrap") or label.begins_with("CarrySling"):assign_role(child,"straps")
  elif label.begins_with("Closure") or label.begins_with("LacedClosure"):
   assign_role(child,"closure",label.begins_with("ClosureBuckle"))
  elif label.begins_with("HipBelt"):assign_role(child,"hip_belt")
  elif label.begins_with("BagBody") or label.begins_with("BoundSeam") or label.begins_with("OverlappingLid"):assign_role(child,"body")
 root.set_meta("capacity_litres",w*h*d*720.0);root.set_meta("complete",true);root.set_meta("sockets",[])
 G.assemblies(root,{"body":["bagbody"],"straps":["shoulderstrap","carrysling"],"closure":["overlappinglid","closure"]})
 for node in root.find_children("*","MeshInstance3D",true,false):
  if "Body" in str(node.name):node.set_meta("volume_m3",(node.mesh.get_aabb().size.x*node.mesh.get_aabb().size.y+node.mesh.get_aabb().size.x*node.mesh.get_aabb().size.z+node.mesh.get_aabb().size.y*node.mesh.get_aabb().size.z)*2*.002)
 return root

static func assign_role(node:Node,role:String,fixed_hardware:bool=false)->void:
 node.set_meta("component_id",role)
 if fixed_hardware:node.set_meta("fixed_hardware_material",true)
 for child in node.get_children():assign_role(child,role,fixed_hardware)

static func flap(root: Node3D,cfg: Dictionary,w: float,h: float,d: float,label: String)->void:
 var vertices: Array=[];var uvs: Array=[];var grid: Array=[];var underside: Array=[];var rows:=24;var cols:=24
 for j in range(rows+1):
  var t:=float(j)/rows;var row: Array=[];var inside: Array=[]
  for i in range(cols+1):
   var u:=float(i)/cols;var edge:=absf(u-.5)*2
   var z: float;var y: float
   if t<.60:
    z=lerpf(-d*.34,d*.34,t/.60);y=h+.012*sin(t/.60*PI*.6)
   else:
    var f: float=(t-.60)/.40;z=d*.34+d*.12*sin(f*PI*.5);y=h+.011-h*.13*(1-cos(f*PI*.5))
   var breadth:=w*(.80+.13*sin(t*PI))
   y-=.004*pow(edge,4)
   if t<.60:y+=.006 # Sewn rear/top lid stays above the body crown, never punches triangular corners through it.
   # The edge and centre contact positions stay fixed; only the unsupported
   # flap interior carries the cloth's shallow drape.
   var fold:float=pow(sin(u*PI)*sin(t*PI),2.0)*sin(u*PI*4.0+t*PI*2.0)
   if mid(cfg,"fabric","canvas")=="leather":fold*=.40
   y+=minf(h*.018,.007)*fold
   var point:=Vector3((u-.5)*breadth,y,z)
   row.append(point);inside.append(point+Vector3(0,-.004,-.001))
  grid.append(row);underside.append(inside)
 for j in range(rows+1):
  for i in range(cols+1):
   var tangent:Vector3=grid[mini(j+1,rows)][i]-grid[maxi(j-1,0)][i]
   var normal:Vector3=tangent.cross(Vector3.RIGHT).normalized()
   underside[j][i]=grid[j][i]-normal*.003
 for j in range(rows):
  for i in range(cols):
   # part() declares metre UVs. Do not pre-divide by a tile size and then
   # apply the material's physical tile scale again.
   var ua:=Vector2(float(i)/cols*w,float(j)/rows*d*1.8);var ub:=Vector2(float(i)/cols*w,float(j+1)/rows*d*1.8);var uc:=Vector2(float(i+1)/cols*w,float(j+1)/rows*d*1.8);var ud:=Vector2(float(i+1)/cols*w,float(j)/rows*d*1.8)
   G._quad(vertices,uvs,grid[j][i],grid[j+1][i],grid[j+1][i+1],grid[j][i+1],ua,ub,uc,ud)
   G._quad(vertices,uvs,underside[j][i+1],underside[j+1][i+1],underside[j+1][i],underside[j][i],ud,uc,ub,ua)
 var border: Array=[];var back: Array=[]
 for j in range(rows+1):border.append(grid[j][0]);back.append(underside[j][0])
 for i in range(1,cols+1):border.append(grid[-1][i]);back.append(underside[-1][i])
 for j in range(rows-1,-1,-1):border.append(grid[j][-1]);back.append(underside[j][-1])
 for i in range(cols-1,0,-1):border.append(grid[0][i]);back.append(underside[0][i])
 var hem_distance:float=0.0
 for i in range(border.size()):
  var nxt: int=(i+1)%border.size()
  var end_distance:float=hem_distance+border[i].distance_to(border[nxt])
  G._quad(vertices,uvs,border[i],back[i],back[nxt],border[nxt],Vector2(hem_distance,0),Vector2(hem_distance,.003),Vector2(end_distance,.003),Vector2(end_distance,0))
  hem_distance=end_distance
 var flap:=part(root,cfg,G._mesh_reversed(vertices,uvs,true),label,"fabric","canvas")
 flap.set_meta("tailored_flap_metric_uv",true)
 # A continuous hem follows the actual folded panel, and the stitch row
 # is a single batched detail mesh, not a mesh instance for every stitch.
 var seam:Array=border.duplicate();seam.append(border[0])
 var hem:=part(root,cfg,tube(seam,clampf(w*.006,.00065,.0017),6),label+"BoundHem","fabric","canvas")
 var hem_material:StandardMaterial3D=hem.material_override.duplicate()
 hem_material.albedo_color*=Color(.74,.74,.74,1);hem.material_override=hem_material
 var stitch_path:Array=[]
 for j in range(2,rows-1):stitch_path.append(grid[j][2].lerp(grid[j][0],.30))
 for i in range(2,cols-1):stitch_path.append(grid[rows-2][i].lerp(grid[rows][i],.30))
 for j in range(rows-2,1,-1):stitch_path.append(grid[j][cols-2].lerp(grid[j][cols],.30))
 stitched_edge(root,cfg,stitch_path,label+"Topstitch",clampf(w*.003,.00045,.0009))
 

static func stitched_edge(root:Node3D,cfg:Dictionary,path:Array,label:String,radius:float)->void:
 if path.size()<2:return
 var spacing:float=radius*6.5;var v:Array=[];var uv:Array=[]
 var accumulated:float=0.0
 for i in range(path.size()-1):
  var a:Vector3=path[i];var b:Vector3=path[i+1];var distance:float=a.distance_to(b)
  if distance<.00001:continue
  var direction:Vector3=(b-a)/distance
  var offset:float=fposmod(-accumulated,spacing)
  while offset+radius*3.0<distance:
   var start:Vector3=a+direction*offset+Vector3(0,radius*.9,radius*.8)
   var finish:Vector3=start+direction*radius*3.0
   append_stitch(v,uv,start,finish,radius*.52)
   offset+=spacing
  accumulated+=distance
 if v.is_empty():return
 var stitch:=part(root,cfg,G._mesh(v,uv,false),label,"fabric","canvas")
 var mat:StandardMaterial3D=stitch.material_override.duplicate()
 mat.albedo_color=mat.albedo_color.lerp(Color(.60,.54,.42,1),.58)
 stitch.material_override=mat;stitch.set_meta("batched_stitch_geometry",true)

# Append directly into the shared vertex batch. Avoid hundreds of temporary
# ArrayMesh/SurfaceTool allocations while editing a textile item.
static func append_stitch(v:Array,uv:Array,start:Vector3,finish:Vector3,radius:float)->void:
 var delta:=finish-start
 var length:=delta.length()
 if length<.000001:return
 var tangent:=delta/length
 var reference:=Vector3.RIGHT if absf(tangent.x)<.8 else Vector3.UP
 var axis:Vector3=(reference-tangent*reference.dot(tangent)).normalized()
 var across:=tangent.cross(axis).normalized()
 var circumference:float=TAU*radius
 for i in range(4):
  var a:float=TAU*float(i)/4.0
  var b:float=TAU*float(i+1)/4.0
  var first:Vector3=radius*(axis*cos(a)+across*sin(a))
  var second:Vector3=radius*(axis*cos(b)+across*sin(b))
  var u0:float=circumference*float(i)/4.0
  var u1:float=circumference*float(i+1)/4.0
  A.quad(v,uv,start+first,finish+first,finish+second,start+second,(first+second).normalized(),Vector2(u0,0),Vector2(u0,length),Vector2(u1,length),Vector2(u1,0))
  A.tri(v,uv,start,start+first,start+second,-tangent,Vector2.ZERO,Vector2(first.dot(axis),first.dot(across)),Vector2(second.dot(axis),second.dot(across)))
  A.tri(v,uv,finish,finish+second,finish+first,tangent,Vector2.ZERO,Vector2(second.dot(axis),second.dot(across)),Vector2(first.dot(axis),first.dot(across)))

static func backing_mesh(w:float,h:float,d:float)->ArrayMesh:
 var outer=[];var inner=[];var vertices=[];var uvs=[];var cols=10;var rows=14
 for j in range(rows+1):
  var a=[];var b=[];var y=h*(.14+.70*float(j)/rows)
  for i in range(cols+1):
   var x=w*.65*(float(i)/cols-.5);var z=-H._body_surface_z(w,h,d,x,y)-.004
   a.append(Vector3(x,y,z));b.append(Vector3(x,y,z+.003))
  outer.append(a);inner.append(b)
 for j in range(rows):
  for i in range(cols):
   var uv0=Vector2(float(i)/cols*w*.65,float(j)/rows*h*.70);var uv1=Vector2(float(i+1)/cols*w*.65,float(j+1)/rows*h*.70)
   G._quad(vertices,uvs,outer[j][i],outer[j][i+1],outer[j+1][i+1],outer[j+1][i],uv0,Vector2(uv1.x,uv0.y),uv1,Vector2(uv0.x,uv1.y))
   G._quad(vertices,uvs,inner[j][i],inner[j+1][i],inner[j+1][i+1],inner[j][i+1],uv0,Vector2(uv0.x,uv1.y),uv1,Vector2(uv1.x,uv0.y))
 var border=[];var back=[]
 for i in range(cols+1):border.append(outer[0][i]);back.append(inner[0][i])
 for j in range(1,rows+1):border.append(outer[j][-1]);back.append(inner[j][-1])
 for i in range(cols-1,-1,-1):border.append(outer[-1][i]);back.append(inner[-1][i])
 for j in range(rows-1,0,-1):border.append(outer[j][0]);back.append(inner[j][0])
 for i in border.size():
  var next=(i+1)%border.size();G._quad(vertices,uvs,border[i],back[i],back[next],border[next],Vector2.ZERO,Vector2(0,.003),Vector2(.01,.003),Vector2(.01,0))
 return G._mesh(vertices,uvs,true)

static func strap(root:Node3D,c:Dictionary,path:Array,width:float,label:String,material_key:String="fittings")->void:
 var points=H._curved(path,10);var material_id=mid(c,material_key,"leather")
 if M.material_family(material_id)=="cordage" or material_id=="plant_fiber":
  for side in [-1,1]:
   var cord=[]
   for i in points.size():cord.append(points[i]+Vector3.RIGHT*side*width*.18*sin(PI*float(i)/(points.size()-1)))
   part(root,c,tube(cord,clampf(width*.10,.0015,.004),8),label+"Cord"+str(side),material_key,"braided_natural_rope")
 else:
  part(root,c,metric_textile_band(points,width,.003),label,material_key,"leather")
  for end in [0,points.size()-1]:
   var neighbor=mini(3,points.size()-1) if end==0 else maxi(0,points.size()-4)
   var anchor=[points[end],points[end]+(points[neighbor]-points[end]).normalized()*.018]
   part(root,c,metric_textile_band(anchor,width*1.18,.004),label+"SewnAnchor"+str(end),material_key,"leather")

# The shared band builder uses 0..1 UVs per quad. The tailored bag
# needs continuous metre-scale UVs along the strap, including curved spans.
static func metric_textile_band(path:Array,width:float,thickness:float)->ArrayMesh:
 var sweep:=G._sweep_data(path)
 if sweep.is_empty():return ArrayMesh.new()
 var points:Array=sweep.points;var rings:Array=[];var v:Array=[];var uv:Array=[]
 var distances:Array=[0.0]
 for j in range(points.size()):
  if j>0:distances.append(float(distances[-1])+points[j].distance_to(points[j-1]))
  var ring:Array=[]
  for corner in [Vector2(-1,-1),Vector2(1,-1),Vector2(1,1),Vector2(-1,1)]:
   ring.append(points[j]+sweep.axes[j]*corner.x*width*.5+sweep.across[j]*corner.y*thickness*.5)
  rings.append(ring)
 if sweep.closed:rings[-1]=rings[0]
 var cross_distance:Array=[0.0,width,width+thickness,2.0*width+thickness,2.0*(width+thickness)]
 for j in range(rings.size()-1):
  for i in range(4):
   var k:int=(i+1)%4
   A.quad(v,uv,rings[j][i],rings[j+1][i],rings[j+1][k],rings[j][k],(rings[j][i]+rings[j][k])*.5-points[j],Vector2(cross_distance[i],distances[j]),Vector2(cross_distance[i],distances[j+1]),Vector2(cross_distance[i+1],distances[j+1]),Vector2(cross_distance[i+1],distances[j]))
 if not sweep.closed:
  for end in [0,rings.size()-1]:
   var outward:Vector3=(points[0]-points[1]).normalized() if end==0 else (points[-1]-points[-2]).normalized()
   A.quad(v,uv,rings[end][0],rings[end][1],rings[end][2],rings[end][3],outward,Vector2.ZERO,Vector2(width,0),Vector2(width,thickness),Vector2(0,thickness))
 var mesh:=G._mesh(v,uv,false)
 mesh.set_meta("uv_units","metres");mesh.set_meta("uv_wrap_m",2.0*(width+thickness))
 return mesh

static func tube(path:Array,radius:float,sides:int=8)->ArrayMesh:
 var source=G.tube(path,radius,sides);var mesh=ArrayMesh.new()
 for surface in source.get_surface_count():
  var arrays=source.surface_get_arrays(surface);var uv:PackedVector2Array=arrays[Mesh.ARRAY_TEX_UV]
  for i in uv.size():uv[i].x*=TAU*radius
  arrays[Mesh.ARRAY_TEX_UV]=uv;mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,arrays)
 mesh.set_meta("uv_units","metres");mesh.set_meta("uv_wrap_m",TAU*radius)
 if source.has_meta("uv_loop_m"):mesh.set_meta("uv_loop_m",source.get_meta("uv_loop_m"))
 return mesh
