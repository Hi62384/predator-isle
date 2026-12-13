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
 var cfg:=R.default_config("crafting_station","workbench")
 cfg.components.work_surface.material_id="hardwood"
 cfg.components.lower_shelf.enabled=true;cfg.components.lower_shelf.material_id="steel"
 var result:=G.generate(cfg)
 if result.root==null:errors.append("Independent shelf fixture failed")
 else:
  var count:int=0
  for node in result.root.find_children("*","MeshInstance3D",true,false):
   if str(node.get_meta("component_id",""))=="lower_shelf":
    count+=1
    if str(node.get_meta("material_id",""))!="steel":errors.append("Shelf substituted top material")
  if count==0:errors.append("Shelf role is missing")
  var audit:=A.inspect(result.root)
  if not audit.errors.is_empty():errors.append("Station visual audit "+str(audit.errors))
  result.root.free()
 G.clear_cache()
 cfg=R.default_config("building_module","wall")
 cfg.components.window_section.enabled=true;cfg.components.window_section.material_id="steel"
 cfg.components.panels.material_id="granite"
 result=G.generate(cfg)
 if result.root==null:errors.append("Masonry wall fixture failed")
 else:
  var count:int=0
  for node in result.root.find_children("*","MeshInstance3D",true,false):
   if str(node.get_meta("component_id",""))=="window_section":
    count+=1
    if str(node.get_meta("material_id",""))!="steel":errors.append("Window substituted frame material")
  if count==0:errors.append("Window role is missing")
  result.root.free()
 G.clear_cache()
 print("MODEL_SURFACE_CONSISTENCY ",errors)
 quit(0 if errors.is_empty() else 1)
