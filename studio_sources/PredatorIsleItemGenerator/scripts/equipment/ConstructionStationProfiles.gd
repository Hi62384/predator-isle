extends RefCounted
## Connected, metre-scale visual construction modules, not engineering specifications.
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/generation/ProceduralGeometry.gd")
const C=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ContainerFamilyProfiles.gd")
const E=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ProceduralEquipment.gd")
const M=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd")
const PROFILES=["foundation","floor","wall","roof","ramp","stairs","fence","door","gate","platform","bridge"]
static func supports(id:String)->bool:return id in ["building_profile_backend","station_profile_backend"]
static func p(c:Dictionary,k:String,d:float)->float:return float(c.get("parameters",{}).get(k,d))
static func mid(c:Dictionary,k:String,d:String)->String:return M.canonical_id(str(c.get("materials",{}).get(k,d)))
static func box(r:Node3D,c:Dictionary,name:String,size:Vector3,pos:Vector3,key:String)->MeshInstance3D:
 if mid(c,key,"hardwood")=="bamboo" and key in ["frame","supports"]:
  var axis=size.max_axis_index();var span=Vector3.ZERO;span[axis]=size[axis]*.5
  var across=size[(axis+1)%3];var other=size[(axis+2)%3]
  return beam(r,c,name,pos-span,pos+span,minf(across,other),key)
 var n=C.box(r,c,name,size,pos,key,minf(.003,minf(size.x,minf(size.y,size.z))*.08))
 var material_id:String=mid(c,key,"hardwood")
 if material_id in ["hardwood","softwood","dense_hardwood","flexible_wood"]:
  _board_grain(n,c,size.max_axis_index())
  natural_finish(n,c,"timber")
 elif M.material_family(material_id)=="stone":natural_finish(n,c,"stone")
 return n

# Restrained, deterministic tone differences between adjacent natural pieces.
# A small set of finish buckets stays deduplicated by the shared material system.
static func natural_finish(n:MeshInstance3D,c:Dictionary,kind:String)->void:
 var bucket:int=posmod(hash(str(c.get("seed",731))+":"+str(n.get_parent().name)+"/"+str(n.name)),5)
 var amplitude:float=.055+(1.0-float(c.get("quality",.8)))*.075
 var shade:float=roundf((1.0+float(bucket-2)*amplitude*.5)*100.0)/100.0
 n.set_meta("surface_finish_settings",[{"zone":kind+"_natural_piece","albedo_scale":shade,"roughness_min":.66 if kind=="timber" else .79,"roughness_scale":1.0}])
static func _board_grain(n:MeshInstance3D,c:Dictionary,axis:int)->void:
 # Meter-based local projection follows each board's own long axis before rotation.
 # Each board samples a distinct region of the same map; no color or material change.
 var rng=RandomNumberGenerator.new()
 rng.seed=hash(str(c.get("seed",731))+":"+str(n.get_parent().name)+"/"+str(n.name))
 var offset=Vector2(rng.randf_range(0,3.6),rng.randf_range(0,6.0))
 var density=Vector2(rng.randf_range(1.45,1.65),rng.randf_range(1.08,1.20))
 var mesh=C.metric(n.mesh,axis);var output=ArrayMesh.new()
 for surface in mesh.get_surface_count():
  var a=mesh.surface_get_arrays(surface);var uv:PackedVector2Array=a[Mesh.ARRAY_TEX_UV]
  for i in uv.size():uv[i]=uv[i]*density+offset
  a[Mesh.ARRAY_TEX_UV]=uv
  var one=ArrayMesh.new();one.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,a)
  var st=SurfaceTool.new();st.create_from(one,0);st.generate_tangents();st.commit(output)
 n.mesh=output
 n.set_meta("construction_grain_axis",axis);n.set_meta("construction_grain_offset_m",offset)
 n.set_meta("construction_grain_density",density)
static func beam(r:Node3D,c:Dictionary,name:String,a:Vector3,b:Vector3,thick:float,key:String)->MeshInstance3D:
 var n:MeshInstance3D
 if mid(c,key,"hardwood")=="bamboo":
  n=C.part(r,c,C.metric(G.loft([Vector3(0,thick*.5,thick*.5),Vector3(a.distance_to(b),thick*.5,thick*.5)],12)),name,key,"hardwood")
  n.position=a;n.quaternion=Quaternion(Vector3.UP,(b-a).normalized())
  var count=maxi(1,int(a.distance_to(b)/.35))
  for i in range(count):
   var y=(i+.5)*a.distance_to(b)/count
   var band=C.part(r,c,C.metric(G.loft([Vector3(y-.008,thick*.53,thick*.53),Vector3(y+.008,thick*.53,thick*.53)],12)),name+"Node"+str(i),key,"bamboo")
   band.transform=n.transform
 else:
  n=box(r,c,name,Vector3(thick,a.distance_to(b),thick),(a+b)*.5,key);n.quaternion=Quaternion(Vector3.UP,(b-a).normalized())
 return n
static func joint(r:Node3D,c:Dictionary,name:String,pos:Vector3,size:Vector3)->void:
 box(r,c,name,size,pos,"connectors")
static func panel(r:Node3D,c:Dictionary,name:String,width:float,height:float,t:float,pos:Vector3,rotation:Vector3=Vector3.ZERO)->void:
 var material:String=mid(c,"panels","hardwood")
 var wood:bool=M.material_family(material)=="wood_plants"
 var stone:bool=M.material_family(material)=="stone"
 var ceramic:bool=material in ["structural_ceramic","protective_ceramic","fired_clay"]
 var cols:int=maxi(1,ceili(width/(.15 if wood else .4 if stone else .32 if ceramic else 1.0)))
 var rows:int=maxi(1,ceili(height/.25)) if stone or ceramic else 1
 if wood:cols=maxi(2,cols+posmod(int(c.get("seed",731)),3)-1)
 var holder:=Node3D.new();holder.name=name;r.add_child(holder);holder.position=pos;holder.rotation=rotation
 holder.set_meta("panel_construction","staggered_masonry" if stone else "separate_ceramic_tiles" if ceramic else "individual_timber_boards" if wood else "sheet_panels")
 for row in range(rows):
  var edges:Array=[0.0];var cell:float=width/cols
  # Alternate courses use a half-cell offset and fitted boundary pieces.
  # The visible cladding envelope, frame, sockets and nominal stats stay fixed.
  if stone and row%2==1:
   for col in range(cols):edges.append((col+.5)*cell)
  else:
   for col in range(1,cols):edges.append(col*cell)
  edges.append(width)
  for col in range(edges.size()-1):
   var start:float=edges[col];var finish:float=edges[col+1]
   var piece_width:float=finish-start;var piece_height:float=height/rows
   var gap:float=minf(.0025 if wood else .002 if stone or ceramic else .0006,minf(piece_width,piece_height)*.10)
   var center:Vector3=Vector3(-width*.5+(start+finish)*.5,-height*.5+(row+.5)*piece_height,0)
   box(holder,c,"Panel_%d_%d"%[row,col],Vector3(piece_width-gap,piece_height-gap,t),center,"panels")
static func generate(bp:Dictionary,c:Dictionary)->Node3D:
 if not supports(str(bp.get("id",""))):return null
 if bp.get("id")=="station_profile_backend":return station(c)
 var id=str(c.get("profile_id",""))
 if not id in PROFILES:return null
 var r=Node3D.new();r.name="Construction_"+id
 var w=p(c,"width",1.8);var d=p(c,"depth",1.8);var h=p(c,"height",2.2);var t=p(c,"panel_thickness",.035);var f=p(c,"frame_thickness",.10)
 var spacing=p(c,"frame_spacing",.55)
 if id in ["wall","fence","door","gate"]:
  for x in [-w*.5+f*.5,w*.5-f*.5]:beam(r,c,"Upright"+str(r.get_child_count()),Vector3(x,0,0),Vector3(x,h,0),f,"frame")
  for y in [f*.5,h-f*.5]:beam(r,c,"Rail"+str(r.get_child_count()),Vector3(-w*.5,y,0),Vector3(w*.5,y,0),f,"frame")
  var opening=bool(c.get("optional_components",{}).get("window_section",false)) and id=="wall"
  if opening:
   var ow=w*p(c,"opening_width_ratio",.42);var oh=h*.42;var cy=h*.58
   panel(r,c,"LeftPanel",(w-ow)*.5,h,t,Vector3(-(w+ow)*.25,h*.5,f*.5+t*.5))
   panel(r,c,"RightPanel",(w-ow)*.5,h,t,Vector3((w+ow)*.25,h*.5,f*.5+t*.5))
   panel(r,c,"SillPanel",ow,cy-oh*.5,t,Vector3(0,(cy-oh*.5)*.5,f*.5+t*.5))
   panel(r,c,"HeaderPanel",ow,h-cy-oh*.5,t,Vector3(0,(h+cy+oh*.5)*.5,f*.5+t*.5))
   var window_key:String="window_section" if c.get("materials",{}).has("window_section") else "frame"
   for y in [cy-oh*.5,cy+oh*.5]:beam(r,c,"WindowRail"+str(r.get_child_count()),Vector3(-ow*.5-f*.5,y,0),Vector3(ow*.5+f*.5,y,0),f,window_key)
   for x in [-ow*.5,ow*.5]:beam(r,c,"Jamb"+str(r.get_child_count()),Vector3(x,cy-oh*.5,0),Vector3(x,cy+oh*.5,0),f,window_key)
  elif id in ["fence","gate"]:
   var count=maxi(3,int(w/p(c,"slat_spacing",.14)))
   for i in range(count):box(r,c,"Picket"+str(i),Vector3(w/count*.65,h-f,t),Vector3(-w*.5+(i+.5)*w/count,h*.5,f*.5+t*.5),"panels")
  else:panel(r,c,"Cladding",w,h,t,Vector3(0,h*.5,f*.5+t*.5))
  if id in ["door","gate"] or bool(c.get("optional_components",{}).get("reinforcement",false)):
   beam(r,c,"RearDiagonalBrace",Vector3(-w*.5+f,h*.12,-f*.5),Vector3(w*.5-f,h*.88,-f*.5),f*.65,"supports")
  for x in [-w*.5+f*.5,w*.5-f*.5]:
   for y in [f*.5,h-f*.5]:joint(r,c,"CornerPlate"+str(r.get_child_count()),Vector3(x,y,-f*.52),Vector3(f*.8,f*.8,.008))
  if id in ["door","gate"]:
   for y in [h*.2,h*.8]:joint(r,c,"HingeStrap"+str(r.get_child_count()),Vector3(-w*.35,y,f*.5+t+.004),Vector3(w*.28,.055,.008))
   beam(r,c,"Handle",Vector3(w*.32,h*.44,f*.5+t+.04),Vector3(w*.32,h*.56,f*.5+t+.04),.025,"connectors")
   for y in [h*.44,h*.56]:beam(r,c,"HandleFoot"+str(r.get_child_count()),Vector3(w*.32,y,f*.5+t),Vector3(w*.32,y,f*.5+t+.04),.025,"connectors")
 else:
  var elevation=.22 if id=="foundation" else h if id=="platform" else .14
  var rise=p(c,"rise",.8) if id in ["stairs","ramp"] else tan(deg_to_rad(p(c,"roof_pitch",25)))*d if id=="roof" else 0.0
  var count=maxi(2,int(ceil(w/spacing)))
  for i in range(count):
   var x=-w*.5+f*.5+i*(w-f)/(count-1)
   beam(r,c,"Joist"+str(i),Vector3(x,elevation,-d*.5),Vector3(x,elevation+rise,d*.5),f,"frame")
  for z in [-d*.5,d*.5]:beam(r,c,"EndBeam"+str(r.get_child_count()),Vector3(-w*.5,elevation+(rise if z>0 else 0),z),Vector3(w*.5,elevation+(rise if z>0 else 0),z),f,"frame")
  if id=="stairs":
   var n=int(p(c,"tread_count",6));var step=d/n
   for i in range(n):panel(r,c,"Tread"+str(i),w,step+.012,t,Vector3(0,elevation+rise*(i+.5)/n+f*.5+t*.5,-d*.5+step*(i+.5)),Vector3(PI*.5,0,0))
  else:
   var angle=atan2(rise,d);var length=sqrt(d*d+rise*rise)
   panel(r,c,"Deck",w,length,t,Vector3(0,elevation+rise*.5+f*.5+t*.5,0),Vector3(PI*.5-angle,0,0))
  if id in ["platform","foundation"]:
   for x in [-w*.5+f*.5,w*.5-f*.5]:
    for z in [-d*.5+f*.5,d*.5-f*.5]:beam(r,c,"SupportPier"+str(r.get_child_count()),Vector3(x,0,z),Vector3(x,elevation,z),f*1.3,"supports")
   if id=="platform":
    for z in [-d*.5+f*.5,d*.5-f*.5]:beam(r,c,"PlatformBrace"+str(r.get_child_count()),Vector3(-w*.5+f,elevation*.12,z),Vector3(w*.5-f,elevation*.90,z),f*.70,"supports")
  if id=="bridge":
   for x in [-w*.5+f*.5,w*.5-f*.5]:
    for z in [-d*.5+f*.5,d*.5-f*.5]:beam(r,c,"RailPost"+str(r.get_child_count()),Vector3(x,elevation,z),Vector3(x,elevation+.9,z),f*.65,"supports")
    beam(r,c,"Handrail"+str(r.get_child_count()),Vector3(x,elevation+.9,-d*.5),Vector3(x,elevation+.9,d*.5),f*.65,"supports")
  for x in [-w*.5+f*.5,w*.5-f*.5]:
   for z in [-d*.5+f*.5,d*.5-f*.5]:joint(r,c,"JoistBracket"+str(r.get_child_count()),Vector3(x,elevation+(rise*(z/d+.5)),z),Vector3(f*1.12,f*1.05,.009))
 var groups={"frame":[],"panels":[],"connections":[],"supports":[],"window_section":[]}
 for n in r.find_children("*","MeshInstance3D",true,false):
  var role=str(n.get_meta("component_id",""));var key="connections" if role=="connectors" else role
  if groups.has(key):groups[key].append(str(r.get_path_to(n)))
 r.set_meta("assemblies",groups);r.set_meta("complete",true);r.set_meta("supports_static_collision",true)
 r.set_meta("sockets",[{"id":"left_snap","position":[-w*.5,0,0],"type":"module_snap"},{"id":"right_snap","position":[w*.5,0,0],"type":"module_snap"}])
 r.set_meta("construction_note","Visual game assembly; dimensions and connections are not real structural specifications.")
 return G.finish(r)

static func station(c:Dictionary)->Node3D:
 var id=str(c.get("profile_id",""))
 if id in ["anvil","forge","processing"]:return special_station(c)
 if not id in ["workbench","woodworking","sewing","armor"]:return null
 var r=Node3D.new();r.name="Station_"+id
 var w=p(c,"width",1.4);var h=p(c,"work_height",.88);var d=p(c,"depth",.65);var t=p(c,"top_thickness",.065);var f=.075
 var top_material=mid(c,"work_surface","hardwood")
 var shelf_key:String="lower_shelf" if c.get("materials",{}).has("lower_shelf") else "work_surface"
 var shelf_material:String=mid(c,shelf_key,top_material)
 var shelf_metal:bool=M.material_family(shelf_material)=="metals"
 var shelf_solid:bool=M.material_family(shelf_material)=="stone" or shelf_material in ["structural_ceramic","fiberglass_composite","carbon_fiber_composite"]
 var metal_top=M.material_family(top_material)=="metals" or top_material in ["steel","stainless_steel","iron","aluminum"]
 var solid_top=top_material in ["granite","basalt","stone","fiberglass_composite","carbon_fiber_composite"]
 var leg_top=h-.004 if metal_top else h-t
 for x in [-w*.4,w*.4]:
  for z in [-d*.35,d*.35]:beam(r,c,"BenchLeg"+str(r.get_child_count()),Vector3(x,0,z),Vector3(x,leg_top,z),f,"frame")
 for z in [-d*.35,d*.35]:box(r,c,"Apron"+str(r.get_child_count()),Vector3(w*.85,.14,.04),Vector3(0,h-t-.07,z),"frame")
 for x in [-w*.4,w*.4]:box(r,c,"Stretcher"+str(r.get_child_count()),Vector3(.04,.08,d*.80),Vector3(x,.22,0),"frame")
 var count=maxi(3,int(ceil(d/.12))+posmod(int(c.get("seed",731)),3)-1)
 if metal_top:
  box(r,c,"FoldedWorktopFace",Vector3(w,.004,d),Vector3(0,h-.002,0),"work_surface")
  for z in [-d*.5+.002,d*.5-.002]:box(r,c,"FoldedWorktopReturn"+str(r.get_child_count()),Vector3(w,t,.004),Vector3(0,h-t*.5,z),"work_surface")
  for x in [-w*.5+.002,w*.5-.002]:box(r,c,"FoldedWorktopEnd"+str(r.get_child_count()),Vector3(.004,t,d),Vector3(x,h-t*.5,0),"work_surface")
 elif solid_top:
  box(r,c,"SolidWorktopSlab",Vector3(w,t,d),Vector3(0,h-t*.5,0),"work_surface")
 else:
  for i in range(count):box(r,c,"Worktop"+str(i),Vector3(w,t,d/count-.001),Vector3(0,h-t*.5,-d*.5+(i+.5)*d/count),"work_surface")
 if id!="sewing" and bool(c.get("optional_components",{}).get("lower_shelf",true)):
  # Round bamboo stretchers have a smaller vertical extent than rectangular timber.
  # Explicit runners meet every shelf plank/slab at its actual underside.
  if mid(c,"frame","hardwood")=="bamboo":
   for x in [-w*.4,w*.4]:beam(r,c,"ShelfBearingRunner"+str(x),Vector3(x,.235,-d*.35),Vector3(x,.235,d*.35),.05,"frame")
  if shelf_metal:
   box(r,c,"FoldedLowerShelf",Vector3(w*.86,.004,d*.70),Vector3(0,.262,0),shelf_key)
   for z in [-d*.35+.002,d*.35-.002]:box(r,c,"ShelfReturn"+str(r.get_child_count()),Vector3(w*.86,.018,.004),Vector3(0,.269,z),shelf_key)
  elif shelf_solid:
   box(r,c,"SolidLowerShelf",Vector3(w*.86,.025,d*.70),Vector3(0,.2725,0),shelf_key)
  else:
   for i in range(5):box(r,c,"LowerShelf"+str(i),Vector3(w*.86,.025,d*.13),Vector3(0,.2725,-d*.28+i*d*.14),shelf_key)
 for x in [-w*.4,w*.4]:
  for z in [-d*.35,d*.35]:joint(r,c,"CornerFastener"+str(r.get_child_count()),Vector3(x,h-t-.025,z+.023),Vector3(.045,.045,.008))
 if id=="woodworking":
  var cfg=c.duplicate(true);cfg.materials["body"]="hardwood";cfg.materials["handle"]="hardwood";cfg.materials["fittings"]=mid(c,"connectors","steel")
  var start=r.get_child_count();E._woodworking_details(r,cfg,w,h,d)
  for i in range(r.get_child_count()-1,start-1,-1):
   var n=r.get_child(i)
   if n is MeshInstance3D:
    n.mesh=C.metric(n.mesh);n.set_meta("uv_units","metres");n.set_meta("component_id","functional_module")
    if str(n.name).begins_with("StorageShelfPlank"):r.remove_child(n);n.free()
 if id in ["sewing","armor"]:
  if not add_authored_module(r,id+"_top",Vector3(0,h,0),c):r.free();return null
  if id=="sewing":
   # Fixed cast machine seats on a small attached mounting bed. No machine scaling.
   box(r,c,"MachineMountingBed",Vector3(.45,.013,.13),Vector3(-.08,h+.0065,.02),"connectors")
   if not add_authored_module(r,"sewing_treadle",Vector3.ZERO,c):r.free();return null
   for x in [-.40,.40]:
    beam(r,c,"TreadleUpperMount"+str(x),Vector3(x,.60,-.19),Vector3(x,h-t,-.19),.045,"connectors")
   beam(r,c,"TreadleLowerRail",Vector3(-w*.4,.16,-.19),Vector3(w*.4,.16,-.19),.045,"frame")
  r.set_meta("functional_module_contract","Fixed original authored exterior; base dimensions and component materials are customizable. No module-count or processing-capacity simulation.")
 var assemblies={"work_surface":[],"frame":[],"connections":[],"functional_module":[],"lower_shelf":[]}
 for n in r.find_children("*","MeshInstance3D",true,false):
  if n.is_queued_for_deletion():continue
  var role=str(n.get_meta("component_id",""));var key="connections" if role=="connectors" else role
  if assemblies.has(key):assemblies[key].append(str(r.get_path_to(n)))
 r.set_meta("assemblies",assemblies);r.set_meta("complete",true);r.set_meta("sockets",[])
 return G.finish(r)

static func add_authored_module(r:Node3D,id:String,pos:Vector3,c:Dictionary={})->bool:
 var path="res://studio_sources/PredatorIsleItemGenerator/assets/modules/stations/"+id+".glb"
 if not ResourceLoader.exists(path):return false
 var packed=load(path) as PackedScene
 if packed==null:return false
 var module=packed.instantiate() as Node3D
 if module==null:return false
 module.name=id.to_pascal_case();r.add_child(module);module.position=pos
 var material_instances={}
 var identity={"Blackened iron":"iron","Satin tool steel":"tool_steel","Oiled workshop walnut":"hardwood","Tool saddle leather":"leather","Heavy woven work cloth":"canvas","Dull brass fittings":"brass","Aged enamel ivory":"hard_polymer","Worn industrial green":"steel"}
 for n in module.find_children("*","MeshInstance3D",true,false):
  n.set_meta("component_id","functional_module");n.set_meta("preserve_authored_materials",true)
  # Keep overrides alive through MeshInstance native teardown, including cache eviction.
  var material_lifetime=[]
  # Each generated instance owns its materials; preserve imported map identities.
  for surface in n.mesh.get_surface_count():
   var mat=n.get_active_material(surface)
   if mat:
    var key=str(mat.get_instance_id())
    if not material_instances.has(key):
     var original_name=str(mat.resource_name).replace("_"," ")
     var material_id=str(identity.get(original_name,""))
     var finish=M.age_authored_station(mat,material_id,float(c.get("condition",1)),float(c.get("quality",1)),int(c.get("seed",731))) if not material_id.is_empty() else mat.duplicate()
     finish.set_meta("custom_surface",true);finish.set_meta("authored_source_name",original_name)
     if not material_id.is_empty():finish.set_meta("material_id",material_id)
     else:finish.set_meta("fixed_authored_finish",true)
     material_instances[key]=finish
    n.set_surface_override_material(surface,material_instances[key]);material_lifetime.append(material_instances[key])
    if n.mesh.get_surface_count()==1 and material_instances[key].has_meta("material_id"):
     n.set_meta("material_id",material_instances[key].get_meta("material_id"))
  n.set_meta("_studio_material_refs",material_lifetime)
 return true

static func special_station(c:Dictionary)->Node3D:
 var id=str(c.get("profile_id",""));var r=Node3D.new();r.name="Station_"+id
 var w=p(c,"width",.8);var d=p(c,"depth",.65);var h=p(c,"work_height",.9);var t=p(c,"top_thickness",.055)
 var anchor=h-.3505 if id=="anvil" else h
 var f=.09
 if id=="anvil":
  # The anvil stays full-size. Height describes its actual working face.
  var frame=mid(c,"frame","hardwood")
  if frame in ["hardwood","softwood"]:
   var mesh=C.metric(G.loft([Vector3(0,w*.40,d*.40),Vector3(.025,w*.43,d*.43),Vector3(anchor-t,w*.38,d*.38)],20))
   var pedestal=C.part(r,c,mesh,"SolidTimberPedestal","frame","hardwood");_board_grain(pedestal,c,1)
  else:
   for x in [-w*.32,w*.32]:
    for z in [-d*.32,d*.32]:beam(r,c,"PedestalLeg"+str(r.get_child_count()),Vector3(x,0,z),Vector3(x,anchor-t,z),f,"frame")
   for z in [-d*.32,d*.32]:beam(r,c,"PedestalBrace"+str(r.get_child_count()),Vector3(-w*.32,.10,z),Vector3(w*.32,anchor-t-.04,z),.055,"frame")
  box(r,c,"AnvilMountingDeck",Vector3(w,t,d),Vector3(0,anchor-t*.5,0),"work_surface")
  for x in [-w*.32,w*.32]:joint(r,c,"MountDeckPlate"+str(x),Vector3(x,anchor-t*.5,-d*.501),Vector3(.075,t*.8,.008))
  if not add_authored_module(r,"anvil_top",Vector3(0,anchor,0),c):r.free();return null
 elif id=="processing":
  # Side work surfaces leave room for the fixed drum instead of intersecting it.
  for x in [-w*.40,w*.40]:
   for z in [-d*.38,d*.38]:beam(r,c,"ProcessingLeg"+str(r.get_child_count()),Vector3(x,0,z),Vector3(x,h-t,z),f,"frame")
  for z in [-d*.38,d*.38]:beam(r,c,"ProcessingApron"+str(z),Vector3(-w*.40,h-t-.035,z),Vector3(w*.40,h-t-.035,z),.075,"frame")
  for x in [-w*.40,maxf(w*.40,.51)]:beam(r,c,"ProcessingSideRail"+str(x),Vector3(x,h-t,-d*.38),Vector3(x,h-t,d*.38),.075,"frame")
  var side_width=(w-.64)*.5
  box(r,c,"LeftWorkSurface",Vector3(side_width,t,d),Vector3(-(.32+side_width*.5),h-t*.5,0),"work_surface")
  # Unchanged crank ring occupies x=.402..438 through the deck plane.
  # Leave a genuine clearance slot instead of burying its lower half in wood.
  var right_width=w*.5-.47
  box(r,c,"RightClearanceWorkSurface",Vector3(right_width,t,d),Vector3(.47+right_width*.5,h-t*.5,0),"work_surface")
  for z in [-d*.5+.055,d*.5-.055]:box(r,c,"EndWorkSurface"+str(z),Vector3(.64,t,.11),Vector3(0,h-t*.5,z),"work_surface")
  for x in [-.25,.25]:
   beam(r,c,"DrumSeatCrossbar"+str(x),Vector3(x,h-.17,-d*.38),Vector3(x,h-.17,d*.38),.06,"frame")
   box(r,c,"DrumSeatPad"+str(x),Vector3(.055,.02,.10),Vector3(x,h-.14,0),"connectors")
   for z in [-d*.38,d*.38]:beam(r,c,"DrumSupportRiser"+str(x)+str(z),Vector3(x,h-.17,z),Vector3(x,h-t-.035,z),.045,"frame")
  if not add_authored_module(r,"processing_top",Vector3(0,h,0),c):r.free();return null
  beam(r,c,"SeatedCrankExteriorHub",Vector3(.30,h+.05,0),Vector3(.43,h+.05,0),.026,"connectors")
  if bool(c.get("optional_components",{}).get("collection_tray",true)):
   var tray_height=h*.52
   for z in [-d*.38,d*.38]:beam(r,c,"TrayCrossbar"+str(z),Vector3(-w*.40,tray_height-.025,z),Vector3(w*.40,tray_height-.025,z),.05,"frame")
   for x in [-.29,.29]:beam(r,c,"TrayRunner"+str(x),Vector3(x,tray_height-.0125,-d*.38),Vector3(x,tray_height-.0125,d*.38),.025,"connectors")
   if not add_authored_module(r,"processing_tray",Vector3(0,tray_height,0),c):r.free();return null
 elif id=="forge":
  # Cold decorative hearth, with a purpose-specific base, not an operational furnace.
  for x in [-w*.37,w*.37]:
   for z in [-d*.34,d*.34]:beam(r,c,"HearthFrameLeg"+str(r.get_child_count()),Vector3(x,0,z),Vector3(x,h-t,z),.08,"frame")
  for z in [-d*.34,d*.34]:beam(r,c,"HearthBrace"+str(z),Vector3(-w*.37,.10,z),Vector3(w*.37,h-t-.04,z),.06,"frame")
  box(r,c,"HearthSupportSlab",Vector3(w,t,d),Vector3(0,h-t*.5,0),"work_surface")
  if mid(c,"work_surface","granite") in ["granite","basalt"]:
   var courses=maxi(2,int((h-t)/.115));var course_h=(h-t)/courses
   for layer in range(courses):
    for side in [-1.,1.]:
     for block in range(3):box(r,c,"HearthMasonry"+str(r.get_child_count()),Vector3(.14,course_h,d/3-.004),Vector3(side*(w*.5-.07),(layer+.5)*course_h,-d/3+block*d/3),"work_surface")
   box(r,c,"HearthLowerFooting",Vector3(w,.065,d),Vector3(0,.0325,0),"work_surface")
  for x in [-w*.37,w*.37]:joint(r,c,"HearthMount"+str(x),Vector3(x,h-t*.5,-d*.501),Vector3(.10,t*.75,.009))
  if not add_authored_module(r,"forge_upper",Vector3(0,h+.0275,0),c):r.free();return null
  var shelf_y=h-.3425
  box(r,c,"BlowerSeatedShelf",Vector3(.30,.025,.32),Vector3(.55,shelf_y-.0125,-.15),"connectors")
  beam(r,c,"BlowerShelfBracket",Vector3(w*.37,shelf_y-.08,-d*.34),Vector3(.55,shelf_y-.0125,-.15),.035,"connectors")
  if not add_authored_module(r,"forge_blower",Vector3(0,shelf_y,0),c):r.free();return null
 var assemblies={"work_surface":[],"frame":[],"connections":[],"functional_module":[]}
 for n in r.find_children("*","MeshInstance3D",true,false):
  var role=str(n.get_meta("component_id",""));var key="connections" if role=="connectors" else role
  if assemblies.has(key):assemblies[key].append(str(r.get_path_to(n)))
 r.set_meta("assemblies",assemblies);r.set_meta("complete",true);r.set_meta("sockets",[])
 r.set_meta("functional_module_contract","Fixed original authored exterior on a procedural compatible base; no operational construction or capacity simulation.")
 return G.finish(r)
