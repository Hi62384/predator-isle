extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
const P=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/generation/ProceduralGeometry.gd")
const A=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/VisualConsistencyAudit.gd")
const C=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ContainerFamilyProfiles.gd")
const Repair=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/StaticVisualMeshRepair.gd")
var errors:Array[String]=[]
func _init()->void:call_deferred("run")

func run()->void:
 var material:=StandardMaterial3D.new()
 var source:=BoxMesh.new();source.size=Vector3(.15,.35,.21);source.material=material
 var chart:=P.metric_face_uv(source,1)
 if chart.get_surface_count()!=1 or chart.surface_get_material(0)!=material:errors.append("Chart lost source material")
 var data:=chart.surface_get_arrays(0)
 var vertices:PackedVector3Array=data[Mesh.ARRAY_VERTEX]
 var uv:PackedVector2Array=data[Mesh.ARRAY_TEX_UV]
 var ids:PackedInt32Array=data[Mesh.ARRAY_INDEX]
 for i in range(0,ids.size(),3):
  var cross:Vector3=(vertices[ids[i+1]]-vertices[ids[i]]).cross(vertices[ids[i+2]]-vertices[ids[i]])
  var area:float=absf((uv[ids[i+1]]-uv[ids[i]]).cross(uv[ids[i+2]]-uv[ids[i]]))
  if area<cross.length()*.55 or area>cross.length()*1.001:errors.append("Face chart distorted a triangle");break
 var shell:=C.shell([Vector3(0,.08,.05),Vector3(.005,.10,.07),Vector3(.10,.13,.10),Vector3(.22,.06,.06)],.012,32,2.0)
 if not shell.has_meta("uv_wrap_m") or float(shell.get_meta("uv_wrap_m",0))<.5:errors.append("Vessel circumference metadata missing")
 for profile in ["workbench","woodworking","armor"]:
  var cfg:=R.default_config("crafting_station",profile)
  cfg.components.work_surface.material_id="hardwood"
  cfg.components.lower_shelf.enabled=true;cfg.components.lower_shelf.material_id="steel"
  check_independent(cfg,"lower_shelf","work_surface","steel","hardwood")
  cfg.components.lower_shelf.material_id="granite"
  check_independent(cfg,"lower_shelf","work_surface","granite","hardwood")
  cfg.components.lower_shelf.enabled=false
  check_independent(cfg,"lower_shelf","work_surface","granite","hardwood")
 var wall:=R.default_config("building_module","wall")
 wall.components.window_section.enabled=true;wall.components.window_section.material_id="steel"
 wall.components.frame.material_id="hardwood";wall.components.panels.material_id="granite"
 check_independent(wall,"window_section","frame","steel","hardwood")
 wall.components.window_section.material_id="aluminum_alloy"
 check_independent(wall,"window_section","frame","aluminum_alloy","hardwood")
 wall.components.window_section.enabled=false
 check_independent(wall,"window_section","frame","aluminum_alloy","hardwood")
 # Legacy material choices are inherited only when the independent role is absent.
 var old:=R.default_config("crafting_station","workbench")
 old.components.work_surface.material_id="steel";old.components.erase("lower_shelf")
 var normalized:=G.normalize(old)
 if normalized.components.lower_shelf.material_id!="steel":errors.append("Older partial shelf config did not inherit worktop")
 old.components.lower_shelf={"enabled":true,"material_id":"granite"}
 if G.normalize(old).components.lower_shelf.material_id!="granite":errors.append("Explicit shelf selection was overwritten")
 check_cordage_and_timber()
 check_mesh_repair()
 check_vessel_profiles()
 print("MODEL_SURFACE_CONSISTENCY ",errors)
 quit(0 if errors.is_empty() else 1)

func check_independent(cfg:Dictionary,role:String,parent_role:String,expected:String,parent_material:String)->void:
 var label:String=str(cfg.profile_id)+"/"+role+"/"+expected+"/"+str(cfg.components[role].enabled)
 var normalized:=G.normalize(cfg)
 if normalized.components[role].material_id!=expected:errors.append(label+" normalized selection lost")
 var plan:=G.design_plan(normalized)
 if plan.backend.materials.get(role)!=expected or plan.backend.materials.get(parent_role)!=parent_material:
  errors.append(label+" independent backend bindings lost")
 var result:=G.generate(cfg)
 if result.root==null or result.status!="ready":
  errors.append(label+" generation failed "+str(result.validation))
  if result.root:result.root.free()
  G.clear_cache();return
 var count:int=0;var parent_count:int=0
 for node in result.root.find_children("*","MeshInstance3D",true,false):
  var component:String=str(node.get_meta("component_id",""))
  if component==role:
   count+=1
   if str(node.get_meta("material_id",""))!=expected:errors.append(label+" role material was substituted")
  if component==parent_role:
   parent_count+=1
   if str(node.get_meta("material_id",""))!=parent_material:errors.append(label+" source material was overwritten")
 if bool(cfg.components[role].enabled)!=(count>0):errors.append(label+" optional geometry presence is incorrect")
 if parent_count==0:errors.append(label+" source geometry missing")
 var audit:=A.inspect(result.root)
 if not audit.errors.is_empty():errors.append(label+" invalid geometry "+str(audit.errors))
 result.root.free();G.clear_cache()

func check_cordage_and_timber()->void:
 var fiber=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/SurvivalFiberProfiles.gd")
 for length:float in [.65,2.0,4.0,8.0,12.0]:
  for diameter:float in [.003,.012,.028]:
   for flex:float in [.1,.9]:
    var turns:int=maxi(2,int(ceil(length/(TAU*.15))))
    var points:Array=fiber.coil_centerline(length,diameter,flex,.6,19,turns*48,turns)
    if absf(fiber.path_length(points)-length)>length*.002:errors.append("Cordage sampled length inaccurate")
    if points[0].distance_to(points[-1])<diameter:errors.append("Cordage loose ends overlap")
    for i in range(1,points.size()):
     if not points[i].is_finite() or points[i].y<=points[i-1].y:errors.append("Cordage path invalid");break
 var a:=C.timber_offset({"seed":12,"quality":1.0},"Board1")
 var b:=C.timber_offset({"seed":42,"quality":1.0},"Board1")
 if a!=b or a==C.timber_offset({"seed":12,"quality":1.0},"Board2"):errors.append("Timber grain is not distinct and canonical")
 var cfg:=R.default_config("storage_container","box")
 var result:=G.generate(cfg)
 if result.root==null or result.status!="ready":errors.append("Storage timber generation failed")
 else:
  var offsets:Dictionary={}
  for node in result.root.find_children("*","MeshInstance3D",true,false):
   if node.has_meta("timber_grain_offset_m"):offsets[node.get_meta("timber_grain_offset_m")]=true
  if offsets.size()<4:errors.append("Storage planks reuse a single grain sample")
  result.root.free()
 G.clear_cache()

func check_mesh_repair()->void:
 var arrays:Array=[];arrays.resize(Mesh.ARRAY_MAX)
 arrays[Mesh.ARRAY_VERTEX]=PackedVector3Array([Vector3(0,0,0),Vector3(1,0,0),Vector3(0,1,0),Vector3(0,0,1),Vector3(1,0,1),Vector3(0,1,1),Vector3(0,0,2),Vector3(1,0,2),Vector3(0,1,2)])
 arrays[Mesh.ARRAY_NORMAL]=PackedVector3Array([Vector3(0,0,-1),Vector3(0,0,-1),Vector3(0,0,-1),Vector3(0,0,1),Vector3(0,0,1),Vector3(0,0,1),Vector3(0,0,1),Vector3(0,0,1),Vector3(0,0,-1)])
 arrays[Mesh.ARRAY_TEX_UV]=PackedVector2Array([Vector2.ZERO,Vector2.RIGHT,Vector2.DOWN,Vector2.ZERO,Vector2.RIGHT,Vector2.DOWN,Vector2.ZERO,Vector2.RIGHT,Vector2.DOWN])
 arrays[Mesh.ARRAY_INDEX]=PackedInt32Array([0,1,2,3,4,5,6,7,8,0,0,1])
 var original:=ArrayMesh.new();original.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,arrays)
 var material:=StandardMaterial3D.new();original.surface_set_material(0,material);original.surface_set_name(0,"Source")
 var repaired:=Repair.repair_mesh(original)
 if not repaired.has("mesh"):errors.append("Static mesh repair did not rebuild defective fixture");return
 if repaired.degenerate_removed!=1 or repaired.winding_corrected!=1 or repaired.normal_corners_repaired!=3:errors.append("Static mesh repair counts incorrect: "+str(repaired))
 var mesh:ArrayMesh=repaired.mesh
 if mesh.surface_get_material(0)!=material or mesh.surface_get_name(0)!="Source":errors.append("Static mesh repair lost source surface identity")
 var original_indices:PackedInt32Array=original.surface_get_arrays(0)[Mesh.ARRAY_INDEX]
 if original_indices.size()!=12:errors.append("Static mesh repair modified source")
 var result:=mesh.surface_get_arrays(0)
 if result[Mesh.ARRAY_INDEX].size()!=9 or result[Mesh.ARRAY_VERTEX].size()!=12:errors.append("Static mesh repair lost usable geometry")
 var root:=Node3D.new();var node:=MeshInstance3D.new();node.mesh=mesh;root.add_child(node)
 var audit:=A.inspect(root)
 if audit.degenerate_triangles!=0 or audit.opposed_normal_triangles!=0:errors.append("Repaired mesh still has visual defects "+str(audit))
 if not Repair.repair_mesh(mesh).is_empty():errors.append("Static mesh repair is not idempotent")
 root.free()

func check_vessel_profiles()->void:
 var contacts=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ContactValidator.gd")
 var shapes:Dictionary={}
 for id in ["waterskin","bottle","canteen","flask","jug","large_carrier"]:
  var rings:=C.water_rings(id,.30,.08,.50,.015,.5,false)
  var signature:Array=[]
  for y:float in [.10,.25,.50,.65,.75]:signature.append(C.sample_ring(rings,y).y)
  shapes[JSON.stringify(signature)]=true
  var mouth:Vector3=C.sample_ring(rings,1.0)
  if absf(mouth.y-mouth.z)>.000001 or absf(C.ring_power(mouth.x,rings,5.0,true)-2.0)>.001:errors.append(id+" noncircular neck")
  for quality:float in [.25,1.0]:
   var cfg:=R.default_config("water_container",id);cfg.quality=quality
   if cfg.components.has("strap"):cfg.components.strap.enabled=true
   # Non-waterskin seals are required when the closure is enabled.
   # Test the supported open configuration instead of an invalid selection.
   if id!="waterskin":
    cfg.components.closure.enabled=false;cfg.components.seal.enabled=false
   else:cfg.components.seal.enabled=true
   var result:=G.generate(cfg)
   if result.root==null or result.status!="ready":errors.append(id+" revised vessel failed "+str(result.validation))
   else:
    if not contacts.validate(result.root).passed:errors.append(id+" revised vessel fitting gap "+str(contacts.validate(result.root).failures))
    if not A.inspect(result.root).errors.is_empty():errors.append(id+" revised vessel mesh invalid")
    if id!="waterskin" and result.root.has_node("ClosureSeal"):errors.append(id+" disabled seal generated geometry")
    result.root.free()
   G.clear_cache()
 if shapes.size()!=6:errors.append("Water vessel profiles have identical section silhouettes")
 for id in ["pot","pan","kettle","large_vessel"]:
  var cfg:=R.default_config("cooking_vessel",id);cfg.quality=1.0
  var result:=G.generate(cfg)
  if result.root==null or result.status!="ready":errors.append(id+" cooking vessel failed")
  else:
   var validated:Dictionary=contacts.validate(result.root)
   if not validated.passed:errors.append(id+" cookware fittings "+str(validated.failures))
   result.root.free()
  G.clear_cache()
