extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
const P=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/generation/ProceduralGeometry.gd")
const A=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/VisualConsistencyAudit.gd")
const C=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ContainerFamilyProfiles.gd")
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
