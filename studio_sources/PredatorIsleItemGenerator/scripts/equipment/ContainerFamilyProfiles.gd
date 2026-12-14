extends RefCounted
## Original open-wall storage and vessel construction. No substitute asset routes.
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/generation/ProceduralGeometry.gd")
const A=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/MaterialToolConstruction.gd")
const M=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd")
const H=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/HybridEquipment.gd")
const STORAGE=["basket","box","crate","chest","barrel","equipment_case"]
const WATER=["waterskin","bottle","canteen","flask","jug","large_carrier"]
const COOKING=["bowl","pot","pan","kettle","large_vessel"]
static func supports(id:String)->bool:return id in ["container_storage_backend","container_water_backend","container_cooking_backend"]
static func p(c:Dictionary,k:String,d:float)->float:return float(c.get("parameters",{}).get(k,d))
static func mid(c:Dictionary,k:String,d:String)->String:return M.canonical_id(str(c.get("materials",{}).get(k,d)))
static func enabled(c:Dictionary,k:String,d:bool=false)->bool:return bool(c.get("optional_components",{}).get(k,d))
static func part(r:Node3D,c:Dictionary,mesh:Mesh,name:String,key:String,fallback:String,volume:float=0)->MeshInstance3D:
 var material_id=mid(c,key,fallback)
 var n=G.mesh_node(r,mesh,name,M.make(material_id,float(c.get("condition",1)),int(c.get("seed",731)),float(c.get("quality",1))),material_id,volume)
 n.set_meta("component_id",key);n.set_meta("uv_units","metres");return n
static func metric(mesh:ArrayMesh,grain_axis:int=-1)->ArrayMesh:
 return G.metric_face_uv(mesh,grain_axis)
static func box(r:Node3D,c:Dictionary,name:String,size:Vector3,position:Vector3,key:String="body",bevel:float=.002)->MeshInstance3D:
 var grain_axis=size.max_axis_index() if M.material_family(mid(c,key,"hardwood"))=="wood_plants" else -1
 var offset:=Vector2.ZERO
 if grain_axis>=0 and c.get("public_family_id","")=="storage_container":offset=timber_offset(c,name)
 var n=part(r,c,G.metric_face_uv(G.rounded_box(size,minf(bevel,minf(size.x,minf(size.y,size.z))*.2)),grain_axis,offset),name,key,"hardwood");n.position=position
 if offset!=Vector2.ZERO:timber_finish(n,c,name,offset)
 return n

static func timber_offset(c:Dictionary,label:String)->Vector2:
 var seed_value:int=731 if float(c.get("quality",1))>=1.0 else int(c.get("seed",731))
 var rng:=RandomNumberGenerator.new();rng.seed=hash(str(seed_value)+":"+label)
 return Vector2(rng.randf_range(.03,1.2),rng.randf_range(.03,2.4))

static func timber_finish(n:MeshInstance3D,c:Dictionary,label:String,offset:Vector2)->void:
 var seed_value:int=731 if float(c.get("quality",1))>=1.0 else int(c.get("seed",731))
 var shade:float=.93+float(posmod(hash(str(seed_value)+":"+label),15))*.01
 n.set_meta("timber_grain_offset_m",offset)
 n.set_meta("surface_finish_settings",[{"zone":"individual_timber","albedo_scale":shade}])
static func metric_reused(node:MeshInstance3D)->void:
 if "Weave" in str(node.name) or "Stake" in str(node.name) or "Rib" in str(node.name):
  var out=ArrayMesh.new()
  for surface in node.mesh.get_surface_count():
   var a=node.mesh.surface_get_arrays(surface);var uv:PackedVector2Array=a[Mesh.ARRAY_TEX_UV]
   for i in uv.size():uv[i]*=.025
   a[Mesh.ARRAY_TEX_UV]=uv;var one=ArrayMesh.new();one.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,a);var st=SurfaceTool.new();st.create_from(one,0);st.generate_tangents();st.commit(out)
  node.mesh=out
 else:node.mesh=metric(node.mesh)
 node.set_meta("uv_units","metres")
 if node.mesh.has_meta("uv_mapping"):node.set_meta("uv_mapping",node.mesh.get_meta("uv_mapping"))
static func contact(r:Node3D,name:String,point:Vector3,target:String,tolerance:float=.004)->void:
 var list=r.get_meta("intended_contacts",[]);list.append({"id":name,"point":[point.x,point.y,point.z],"target_path":target,"max_gap_m":minf(tolerance,.05)});r.set_meta("intended_contacts",list)
static func generate(bp:Dictionary,c:Dictionary)->Node3D:
 if not supports(str(bp.get("id",""))):return null
 var profile:String=str(c.get("profile_id",""));var r=Node3D.new();r.name="Container";r.set_meta("complete",true)
 if bp.id=="container_storage_backend" and profile in STORAGE:_storage(r,c,profile)
 elif bp.id=="container_water_backend" and profile in WATER:_water(r,c,profile)
 elif bp.id=="container_cooking_backend" and profile in COOKING:_cooking(r,c,profile)
 else:r.free();return null
 var body=[]
 for n in r.get_children():
  if n is MeshInstance3D and str(n.get_meta("component_id","")) in ["body","vessel"]:body.append(str(n.name))
 r.set_meta("assemblies",{"body":body});r.set_meta("profile_id",profile)
 r.set_meta("sockets",[]);return G.finish(r)
static func shell(rings:Array,wall:float,sides:int=48,power:float=2)->ArrayMesh:
 var grids=[];var vertices=[];var uvs=[]
 # One reference perimeter makes the longitudinal seam close at every ring.
 # Inner rings may skip a bottom row; never index the outer rings by inner row.
 var reference:float=0.0
 for ring:Vector3 in rings:
  var perimeter:float=0.0
  var previous:=Vector2(ring.y,0)
  for k in range(1,sides+1):
   var angle:float=TAU*float(k)/sides
   var current:=Vector2(signf(cos(angle))*pow(absf(cos(angle)),2.0/power)*ring.y,signf(sin(angle))*pow(absf(sin(angle)),2.0/power)*ring.z)
   perimeter+=previous.distance_to(current);previous=current
  reference=maxf(reference,perimeter)
 reference=maxf(reference,.001)
 for inner in [false,true]:
  var grid=[]
  for ring:Vector3 in rings:
   if inner and ring!=rings[0] and ring.x<=rings[0].x+wall:continue
   var row=[]
   for i in range(sides):
    var angle=TAU*i/sides;var rx=maxf(.0005,ring.y-(wall if inner else 0));var rz=maxf(.0005,ring.z-(wall if inner else 0))
    row.append(Vector3(signf(cos(angle))*pow(absf(cos(angle)),2.0/power)*rx,ring.x+(wall if inner and ring==rings[0] else 0),signf(sin(angle))*pow(absf(sin(angle)),2.0/power)*rz))
   grid.append(row)
  for j in range(grid.size()-1):
   for i in range(sides):
    var k=(i+1)%sides;var a:Vector3=grid[j][i];var b:Vector3=grid[j+1][i];var cc:Vector3=grid[j+1][k];var d:Vector3=grid[j][k];var outward=Vector3(a.x,0,a.z).normalized()*( -1 if inner else 1)
    A.quad(vertices,uvs,a,b,cc,d,outward,Vector2(reference*i/sides,a.y),Vector2(reference*i/sides,b.y),Vector2(reference*(i+1)/sides,cc.y),Vector2(reference*(i+1)/sides,d.y))
  var center=Vector3(0,grid[0][0].y,0)
  for i in range(sides):
   var a:Vector3=grid[0][i];var b:Vector3=grid[0][(i+1)%sides];A.tri(vertices,uvs,center,a,b,Vector3.UP if inner else Vector3.DOWN,Vector2.ZERO,Vector2(a.x,a.z),Vector2(b.x,b.z))
  grids.append(grid)
 for i in range(sides):
  var k=(i+1)%sides
  var a:Vector3=grids[0][-1][i];var b:Vector3=grids[1][-1][i];var cc:Vector3=grids[1][-1][k];var d:Vector3=grids[0][-1][k]
  var u0:float=reference*i/sides;var u1:float=reference*(i+1)/sides
  A.quad(vertices,uvs,a,b,cc,d,Vector3.UP,Vector2(u0,0),Vector2(u0,a.distance_to(b)),Vector2(u1,d.distance_to(cc)),Vector2(u1,0))
 var mesh:=G._mesh(vertices,uvs,true)
 mesh.set_meta("uv_units","metres");mesh.set_meta("uv_wrap_m",reference);mesh.set_meta("uv_mapping","cylindrical");mesh.set_meta("metric_uv",true)
 return mesh
static func _storage(r:Node3D,c:Dictionary,id:String)->void:
 var w=p(c,"width",.45);var h=p(c,"height",.32);var d=p(c,"depth",.30);var wall=minf(p(c,"wall_thickness",.012),minf(w,d)*.35);var material=mid(c,"body","hardwood");var wood=M.material_family(material)=="wood_plants";var boards=3+posmod(int(c.get("seed",731)),3 if id=="crate" else 2)
 if id=="basket":
  var cc=c.duplicate(true);cc.materials.fittings=mid(c,"rim","braided_natural_rope");cc.materials.handle=mid(c,"handles","hardwood");H._harvest_basket(r,cc,w,h,d)
  for n in r.get_children():
   if n is MeshInstance3D:
    metric_reused(n);n.set_meta("component_id","body" if "Weave" in str(n.name) or "Reed" in str(n.name) or "Bamboo" in str(n.name) else "handles" if "Handle" in str(n.name) else "rim")
  if not enabled(c,"handles",true):
   for n in r.get_children():
    if "Handle" in str(n.name):n.free()
  if not enabled(c,"handles",true):r.set_meta("intended_contacts",[])
  r.set_meta("capacity_litres",PI*w*d*.21*h*1000);return
 if id=="barrel":
  _barrel(r,c,w,h,d,wall);return
 if wood:
  box(r,c,"BottomBoards",Vector3(w,wall,d),Vector3(0,wall*.5,0),"body")
  var count=boards;var gap=h*.025 if id=="crate" else .0007
  for j in range(count):
   var y=wall+(h-wall)*(j+.5)/count;var height=(h-wall)/count-gap
   for side in [-1,1]:
    box(r,c,"FrontBackBoard"+str(side)+"_"+str(j),Vector3(w,height,wall),Vector3(0,y,side*(d-wall)*.5),"body")
    box(r,c,"EndBoard"+str(side)+"_"+str(j),Vector3(wall,height,d-wall*2),Vector3(side*(w-wall)*.5,y,0),"body")
  for x in [-1,1]:
   for z in [-1,1]:box(r,c,"InnerCornerPost"+str(x)+str(z),Vector3(wall*1.2,h-wall,wall*1.2),Vector3(x*(w*.5-wall*1.6),h*.5,z*(d*.5-wall*1.6)),"rim")
 else:
  var power=5 if id=="equipment_case" else 7
  part(r,c,shell([Vector3(0,w*.47,d*.47),Vector3(h*.05,w*.5,d*.5),Vector3(h*.94,w*.5,d*.5),Vector3(h,w*.49,d*.49)],wall,48,power),"FormedContainerShell","body","steel")
  for y in [h*.08,h*.90]:
   for side in [-1,1]:box(r,c,"PressedRib"+str(side)+str(y),Vector3(w*.84,.014,.005),Vector3(0,y,side*d*.5),"body",.002)
 if not wood:
  var rim_path=[]
  for i in range(65):
   var a=TAU*i/64;rim_path.append(Vector3(signf(cos(a))*pow(absf(cos(a)),2.0/(5 if id=="equipment_case" else 7))*w*.49,h,signf(sin(a))*pow(absf(sin(a)),2.0/(5 if id=="equipment_case" else 7))*d*.49))
  rim_path[-1]=rim_path[0]
  part(r,c,G.tube(rim_path,.003,8),"MoldedOpeningRim","rim","steel")
 for x in [-w*.40,w*.40]:
  for y in [h*.15,h*.85]:
   var fastener=part(r,c,metric(G.loft([Vector3(0,.0035,.0035),Vector3(.002,.004,.004)],10)),"CornerFastener"+str(x)+str(y),"connections","steel");fastener.rotation.x=PI*.5;fastener.position=Vector3(x,y,-d*.5-.001)
 if enabled(c,"lid",id in ["chest","equipment_case"]):
  if id=="chest":
   var timber_lid=M.material_family(mid(c,"lid","hardwood"))=="wood_plants"
   var lid_boards=clampi(int(ceil(w/.075)),4,10) if timber_lid else 1
   for board in range(lid_boards):
    var left=lerpf(-w*.5,w*.5,float(board)/lid_boards)+(.00035 if board>0 else 0.0)
    var right=lerpf(-w*.5,w*.5,float(board+1)/lid_boards)-(.00035 if board<lid_boards-1 else 0.0)
    var outline=PackedVector2Array([Vector2(left,h),Vector2(right,h)])
    for j in range(5 if timber_lid else 17):
     var x=lerpf(right,left,float(j)/(4.0 if timber_lid else 16.0));outline.append(Vector2(x,h+wall+h*.18*sin((x/w+.5)*PI)))
    var lid=part(r,c,metric(G.profile(outline,d,.001),2 if timber_lid else -1),"ArchedChestLid_"+str(board),"lid","hardwood");lid.position.y=.001
  else:box(r,c,"SeatedLid",Vector3(w*1.01,wall*1.3,d*1.01),Vector3(0,h+wall*.5,0),"lid",.006)
  for x in [-w*.30,w*.30]:box(r,c,"Hinge"+str(x),Vector3(w*.12,.032,.018),Vector3(x,h,d*.5),"connections",.003)
  box(r,c,"ClosureHasp",Vector3(w*.10,.065,.012),Vector3(0,h-.016,-d*.5-.003),"connections",.004)
 if enabled(c,"handles",true):
  for side in [-1,1]:
   var path=[]
   for j in range(25):
    var t=float(j)/24;path.append(Vector3(side*(w*.5+.055*sin(t*PI)),h*.65,lerpf(-d*.22,d*.22,t)))
   part(r,c,G.tube(path,.008,10),"EndCarryHandle"+str(side),"handles","hardwood")
   for z in [-d*.22,d*.22]:contact(r,"handle_contact"+str(side)+str(z),Vector3(side*w*.5,h*.65,z),"EndBoard"+str(side)+"_"+str(clampi(int((h*.65-wall)/(h-wall)*boards),0,boards-1)) if wood else "FormedContainerShell",.004)
 if enabled(c,"dividers",false):box(r,c,"InternalDivider",Vector3(wall,h*.82,d-wall*2),Vector3(0,h*.41+wall,0),"dividers")
 if enabled(c,"reinforcement",false):
  for x in [-w*.36,w*.36]:
   for side in [-1,1]:
    var path=[];var normals=[];var power=5 if id=="equipment_case" else 7
    for i in range(17):
     var t=float(i)/16;var z=d*.5 if wood else d*.5*pow(maxf(.01,1-pow(absf(x)/(w*.5),power)),1.0/power)
     path.append(Vector3(x,h*(.07+.85*t),side*(z+.001)));normals.append(Vector3(0,0,side))
    var name="ExteriorStrap"+("Left" if x<0 else "Right")+("Front" if side<0 else "Back");H._basket_strip(r,c,path,normals,.025,.003,name,"reinforcement")
    var node=r.get_node(name) as MeshInstance3D;node.set_meta("component_id","reinforcement");metric_reused(node)
 r.set_meta("capacity_litres",maxf(w-2*wall,0)*maxf(d-2*wall,0)*maxf(h-wall,0)*1000)
static func _barrel(r:Node3D,c:Dictionary,w:float,h:float,d:float,wall:float)->void:
 var wood=M.material_family(mid(c,"body","hardwood"))=="wood_plants";var count=16+2*posmod(int(c.get("seed",731)),3)
 var radius_at=func(t:float)->float:return .43+.07*sin(t*PI) if wood else .46+.012*sin(t*PI)
 if wood:
  part(r,c,metric(G.loft([Vector3(0,w*.43,d*.43),Vector3(wall,w*.43,d*.43)],48)),"BarrelFloor","body","hardwood")
  for stave in range(count):
   var a0=TAU*(stave+.008)/count;var a1=TAU*(stave+.992)/count;var grids=[];var v=[];var uv=[]
   for inside in [false,true]:
    var grid=[]
    for j in range(9):
     var t=float(j)/8;var fraction:float=radius_at.call(t);var row=[]
     for a in [a0,a1]:
      var point=Vector3(cos(a)*w*fraction,t*h,sin(a)*d*fraction)
      if inside:point-=Vector3(cos(a)/w,0,sin(a)/d).normalized()*wall
      row.append(point)
     grid.append(row)
    for j in range(8):A.quad(v,uv,grid[j][0],grid[j+1][0],grid[j+1][1],grid[j][1],Vector3(cos((a0+a1)*.5),0,sin((a0+a1)*.5))*(-1 if inside else 1))
    grids.append(grid)
   for side in [0,1]:
    var angle=a0 if side==0 else a1;var normal=Vector3(-sin(angle),0,cos(angle))*(-1 if side==0 else 1)
    for j in range(8):A.quad(v,uv,grids[0][j][side],grids[1][j][side],grids[1][j+1][side],grids[0][j+1][side],normal)
   for j in [0,8]:A.quad(v,uv,grids[0][j][0],grids[0][j][1],grids[1][j][1],grids[1][j][0],Vector3.DOWN if j==0 else Vector3.UP)
   part(r,c,metric(G._mesh(v,uv,false)),"CooperedStave"+str(stave),"body","hardwood")
 else:
  var rings=[]
  for j in range(17):
   var t=float(j)/16;var f:float=radius_at.call(t);rings.append(Vector3(t*h,w*f,d*f))
  part(r,c,shell(rings,wall,64),"FormedBarrelShell","body","steel")
 for t in [.12,.50,.86]:
  var band_h=minf(h*.075,.035);var y0=h*t-band_h*.5;var y1=h*t+band_h*.5;var r0=w*float(radius_at.call(y0/h))+.002;var r1=w*float(radius_at.call(y1/h))+.002
  var mesh=H._ore_band_mesh([Vector2(r0,y0),Vector2(r1,y1),Vector2(r1+.002,y1),Vector2(r0+.002,y0),Vector2(r0,y0)],64)
  # Section travels inner-low to inner-high to outer-high: inverse of outer-first shell.
  var arrays=mesh.surface_get_arrays(0);var ix:PackedInt32Array=arrays[Mesh.ARRAY_INDEX];var normals:PackedVector3Array=arrays[Mesh.ARRAY_NORMAL]
  for i in range(0,ix.size(),3):var swap=ix[i+1];ix[i+1]=ix[i+2];ix[i+2]=swap
  for i in normals.size():normals[i]=-normals[i]
  arrays[Mesh.ARRAY_INDEX]=ix;arrays[Mesh.ARRAY_NORMAL]=normals;var corrected=ArrayMesh.new();corrected.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,arrays)
  var band=part(r,c,metric(corrected),"StructuralHoop"+str(t),"rim","steel");band.scale.z=d/w
 if enabled(c,"lid",true):part(r,c,metric(G.loft([Vector3(h-wall*.2,w*float(radius_at.call(1))*.99,d*float(radius_at.call(1))*.99),Vector3(h+wall*.8,w*float(radius_at.call(1))*.99,d*float(radius_at.call(1))*.99)],48)),"SeatedBarrelLid","lid","hardwood")
 if enabled(c,"handles",false):
  for side in [-1,1]:
   var t=.72;var fraction:float=radius_at.call(t);var z=d*.17;var x=side*w*fraction*sqrt(1-pow(z/(d*fraction),2));var path=[]
   for j in range(25):
    var q=float(j)/24;path.append(Vector3(x+side*w*.11*sin(q*PI),h*t-h*.09*sin(q*PI),lerpf(-z,z,q)))
   part(r,c,G.tube(path,.007,10),"BarrelHandle"+str(side),"handles","hardwood")
   for endpoint in [path[0],path[-1]]:
    var angle=fposmod(atan2(endpoint.z/(d*fraction),endpoint.x/(w*fraction)),TAU);var target="CooperedStave"+str(int(floor(angle/TAU*count))) if wood else "FormedBarrelShell"
    contact(r,"barrel_handle"+str(endpoint),endpoint,target,.004)
 r.set_meta("capacity_litres",PI*maxf(w*.46-wall,0)*maxf(d*.46-wall,0)*maxf(h-wall,0)*1000)
static func _water(r:Node3D,c:Dictionary,id:String)->void:
 var h=p(c,"height",.28);var diameter=p(c,"diameter",.12);var radius=diameter*.5;var depth=p(c,"depth_ratio",.85);var wall=minf(p(c,"wall_thickness",.003),radius*.35);var neck=minf(p(c,"opening_diameter",.035)*.5,radius*.92);var soft=id=="waterskin";var flattened=id in ["waterskin","canteen","flask"];var power=3.5 if id in ["flask","large_carrier"] else 2.0
 var rings=[];var samples=32;var handmade=M.material_family(mid(c,"vessel","fired_clay"))=="stone";var form_seed=float(posmod(int(c.get("seed",731)),97))/96
 for j in range(samples+1):
  var t=float(j)/samples;var body_radius=radius
  if soft:body_radius=radius*(.26+.74*pow(sin(clampf(t*1.06,.0,1.0)*PI),.55))*(1+.05*sin(t*PI)*sin(float(int(c.get("seed",731))%101)))
  elif id=="bottle":body_radius=radius*(.91+.09*sin(t*PI))
  elif id=="jug":body_radius=radius*(.75+.25*sin(pow(t,.60+form_seed*.30 if handmade else .75)*PI))
  else:body_radius=radius*(.90+.10*sin(t*PI))
  if t>.70:body_radius=lerpf(body_radius,neck,smoothstep(.70,.91,t))
  if t>.91:body_radius=neck
  var rz=lerpf(body_radius*depth,neck,smoothstep(.70,.91,t))
  rings.append(Vector3(t*h,body_radius,rz))
 part(r,c,shell(rings,wall,48,power),"HollowVessel","vessel","fired_clay")
 var neck_path=[Vector3(0,h-.03,0),Vector3(0,h+.001,0)]
 part(r,c,G.pipe(neck_path,neck+.001,.002,32),"NeckCollar","neck","hardwood")
 if soft:
  for side in [-1,1]:
   var seam=[]
   for ring:Vector3 in rings:seam.append(Vector3(side*(ring.y+.0006),ring.x,0))
   part(r,c,G.tube(seam,.0013,6),"BoundBladderSeam"+str(side),"seal","resin")
 if enabled(c,"closure",true):
  part(r,c,metric(G.loft([Vector3(h-.002,neck*.94,neck*.94),Vector3(h+.005,neck*1.13,neck*1.13),Vector3(h+.024,neck*1.08,neck*1.08)],32)),"RemovableClosure","closure","hardwood")
  var seal=[]
  for i in range(49):seal.append(Vector3(cos(TAU*i/48)*(neck+.0008),h+.002,sin(TAU*i/48)*(neck+.0008)))
  part(r,c,G.tube(seal,.0012,6),"ClosureSeal","seal","natural_rubber")
 if enabled(c,"strap",true):
  var side_y=h*.65;var ring:Vector3=rings[int(samples*.65)];var path=[]
  for j in range(49):
   var a=PI*float(j)/48;path.append(Vector3(-cos(a)*ring.y,side_y+sin(a)*h*.62,0))
  var material=mid(c,"strap","leather")
  part(r,c,G.tube(path,.003,8) if M.material_family(material)=="cordage" else A.band(path,.018,.0025),"CarryingStrap","strap","leather")
  for side in [-1,1]:contact(r,"strap_seat"+str(side),Vector3(side*ring.y,side_y,0),"HollowVessel",.004)
 if id in ["jug","large_carrier"]:
  var path=[]
  for j in range(33):
   var t=float(j)/32;var y=h*(.30+.36*t);var rr:Vector3=rings[int(clampf(y/h*samples,0,samples))];path.append(Vector3(rr.y+radius*.55*sin(t*PI),y,0))
  part(r,c,G.tube(path,.009,12),"IntegratedPourHandle","neck","hard_polymer")
  contact(r,"pour_handle_lower",path[0],"HollowVessel",.004);contact(r,"pour_handle_upper",path[-1],"HollowVessel",.006)
 var volume=0.0
 for j in range(rings.size()-1):volume+=PI*maxf(rings[j].y-wall,0)*maxf(rings[j].z-wall,0)*(rings[j+1].x-rings[j].x)
 r.set_meta("capacity_litres",volume*1000);r.set_meta("construction_family","sewn_flexible_bladder" if soft else "hollow_necked_vessel")
static func _cooking(r:Node3D,c:Dictionary,id:String)->void:
 var diameter=p(c,"diameter",.28);var radius=diameter*.5;var h=p(c,"depth",.16);var wall=minf(p(c,"wall_thickness",.004),radius*.35);var material=mid(c,"vessel","steel");var ceramic=M.material_family(material)=="stone";var form_seed=float(posmod(int(c.get("seed",731)),97))/96
 var rings=[]
 for j in range(25):
  var t=float(j)/24;var rr=radius
  if id=="bowl":
   var foot=.42+.12*form_seed if ceramic else .48;rr=radius*(foot+(1-foot)*pow(sin(t*PI*.5),.85+form_seed*.30 if ceramic else 1.0))
  elif id=="pan":rr=radius*(.82+.18*t)
  elif id=="kettle":rr=radius*(.69+.31*sin(t*PI*.82))
  else:
   var foot=.82+.12*form_seed if ceramic else .92;rr=radius*(foot+(1-foot)*sin(t*PI*.5))
  if ceramic:rr*=1+.025*sin(t*PI)
  rings.append(Vector3(t*h,rr,rr))
 part(r,c,shell(rings,wall,48),"OpenCookingVessel","vessel","steel")
 var rim=[]
 for j in range(65):rim.append(Vector3(cos(TAU*j/64)*rings[-1].y,h,sin(TAU*j/64)*rings[-1].z))
 part(r,c,G.tube(rim,maxf(.002,wall*.55),8),"RolledRim","vessel","steel")
 if id=="pan":
  var length=p(c,"handle_length",.24)
  var grip_rings=[Vector3(0,.009,.012),Vector3(length*.12,.008,.011),Vector3(length*.28,.013,.018),Vector3(length*.65,.015,.020),Vector3(length*.92,.013,.018),Vector3(length,.008,.012)]
  var handle=part(r,c,metric(G.loft(grip_rings,16)),"LongPanHandle","handle","hardwood")
  handle.rotation.z=-PI*.5;handle.position=Vector3(radius*.90,h*.76,0)
  contact(r,"pan_handle_seat",Vector3(radius*.97,h*.76,0),"OpenCookingVessel",.008)
 else:
  var sides=[1,-1] if enabled(c,"second_handle",id in ["pot","large_vessel"]) else [1]
  if id=="bowl":sides=[]
  for side in sides:
   var path=[]
   for j in range(25):
    var t=float(j)/24;var angle=lerpf(-.38,.38,t);var rr=radius*(1+.32*sin(t*PI));path.append(Vector3(side*cos(angle)*rr,h*.72,sin(angle)*rr))
   part(r,c,G.tube(path,.007,10),"SideHandle"+str(side),"second_handle" if side==-1 else "handle","steel")
 if enabled(c,"lid",id=="kettle"):
  var y=h+.001;part(r,c,metric(G.loft([Vector3(y,rings[-1].y*.99,rings[-1].z*.99),Vector3(y+.006,rings[-1].y*1.015,rings[-1].z*1.015),Vector3(y+.015,rings[-1].y*.92,rings[-1].z*.92)],48)),"SeatedCookingLid","lid","steel")
  part(r,c,metric(G.loft([Vector3(y+.014,.011,.011),Vector3(y+.033,.019,.019),Vector3(y+.041,.014,.014)],20)),"LidKnob","handle","hardwood")
 if enabled(c,"spout",id=="kettle"):
  var path=[];var base_radius=lerpf(rings[9].y,rings[10].y,.12)
  for j in range(25):
   var t=float(j)/24;path.append(Vector3(-base_radius-radius*.75*t,h*(.38+.58*t*t),0))
  part(r,c,G.pipe(path,.014,.003,20),"HollowPourSpout","spout","steel")
  contact(r,"spout_seat",path[0],"OpenCookingVessel",.003)
 if enabled(c,"hanging_bail",id=="kettle"):
  var path=[]
  for j in range(41):
   var a=PI*float(j)/40;path.append(Vector3(-cos(a)*radius,h*.68+sin(a)*(radius+.09),0))
  part(r,c,G.tube(path,.004,10),"HangingBail","hanging_bail","steel")
  for endpoint in [path[0],path[-1]]:contact(r,"bail_seat"+str(endpoint.x),endpoint,"OpenCookingVessel",.008)
 var volume=0.0
 for j in range(rings.size()-1):volume+=PI*pow(maxf(rings[j].y-wall,0),2)*(rings[j+1].x-rings[j].x)
 r.set_meta("capacity_litres",volume*1000)

