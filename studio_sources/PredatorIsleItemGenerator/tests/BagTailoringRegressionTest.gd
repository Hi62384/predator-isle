extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
const C=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ContactValidator.gd")
const F=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/SurvivalFiberProfiles.gd")
const M=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd")
var failures:Array[String]=[]
func _init()->void:call_deferred("run")
func run()->void:
 var cases:int=0
 for profile in ["pouch","satchel","small_backpack","expedition","framed_cargo"]:
  for fabric in ["canvas","leather","waterproof_fabric"]:
   var cfg:=R.default_config("backpack_bag",profile)
   cfg.components.body.material_id=fabric;cfg.quality=1.0
   var result:=G.generate(cfg)
   if result.root==null or result.status!="ready":
    failures.append(profile+" "+fabric+" generation");continue
   var root:Node3D=result.root
   var flap:=root.get_node_or_null("OverlappingLid") as MeshInstance3D
   var hem:=root.get_node_or_null("OverlappingLidBoundHem") as MeshInstance3D
   var stitches:=root.get_node_or_null("OverlappingLidTopstitch") as MeshInstance3D
   if not flap or not hem or not stitches:failures.append(profile+" tailoring geometry absent")
   else:
    var mat:=flap.get_active_material(0) as StandardMaterial3D
    if not mat or not flap.get_meta("tailored_flap_metric_uv",false) or not stitches.get_meta("batched_stitch_geometry",false):failures.append(profile+" missing tailoring metadata")
    elif not mat.albedo_texture or not mat.normal_texture or not mat.roughness_texture:failures.append(profile+" incomplete PBR")
    var arrays:=flap.mesh.surface_get_arrays(0);var coords:PackedVector2Array=arrays[Mesh.ARRAY_TEX_UV]
    var max_uv:float=0.0
    for point in coords:max_uv=maxf(max_uv,maxf(absf(point.x),absf(point.y)))
    if max_uv>3.0:failures.append(profile+" invalid metre UV")
   var contact:=C.validate(root)
   if not contact.passed:failures.append(profile+" contact "+str(contact.failures))
   root.free();G.clear_cache();cases+=1
   await process_frame
 # Every public cordage choice must survive private strap dispatch.
 for material_id in ["braided_natural_rope","synthetic_rope"]:
  var cfg:=R.default_config("backpack_bag","small_backpack")
  cfg.components.straps.material_id=material_id
  cfg.components.closure.material_id="sinew_cord"
  var generated:=G.generate(cfg)
  if generated.root==null:failures.append("Cordage bag generation "+material_id);continue
  var role_count:int=0;var closure_count:int=0
  for node in generated.root.find_children("*","MeshInstance3D",true,false):
   var role:String=str(node.get_meta("component_id",""))
   if role=="straps":
    role_count+=1
    if M.canonical_id(str(node.get_meta("material_id","")))!=material_id:failures.append("Strap material was substituted: "+material_id)
   if role=="closure" and not node.get_meta("fixed_hardware_material",false):
    closure_count+=1
    if M.canonical_id(str(node.get_meta("material_id","")))!="sinew_cord":failures.append("Closure material was substituted")
  if role_count==0 or closure_count==0:failures.append("Missing canonical bag roles")
  generated.root.free();G.clear_cache()
 # The band UVs must carry physical length, not restart on every segment.
 var band:=F.metric_textile_band([Vector3.ZERO,Vector3(0,.2,0),Vector3(0,.4,.05)],.03,.003)
 var uv:PackedVector2Array=band.surface_get_arrays(0)[Mesh.ARRAY_TEX_UV]
 var max_v:float=0.0
 for point in uv:max_v=maxf(max_v,point.y)
 if max_v<.40 or max_v>.43:failures.append("band longitudinal UV reset")
 # Batched stitches must remain closed, finite meshes with metric UVs.
 var stitch_vertices:Array=[];var stitch_uv:Array=[]
 F.append_stitch(stitch_vertices,stitch_uv,Vector3.ZERO,Vector3(.004,.003,0),.00045)
 if stitch_vertices.size()!=48 or stitch_uv.size()!=48:failures.append("direct stitch topology differs from closed four-sided sweep")
 for point:Vector3 in stitch_vertices:
  if not point.is_finite():failures.append("nonfinite stitch vertex")
 var stitch_max_uv:float=0.0
 for point:Vector2 in stitch_uv:stitch_max_uv=maxf(stitch_max_uv,maxf(absf(point.x),absf(point.y)))
 if stitch_max_uv>.006:failures.append("stitch UV is not metric")
 # Common material overrides on unconfigured surfaces must survive.
 var box:=BoxMesh.new()
 var mesh:=ArrayMesh.new()
 for i in range(2):mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,box.surface_get_arrays(0))
 var fixture:=MeshInstance3D.new();fixture.mesh=mesh
 fixture.material_override=M.make("canvas",1.0,731,1.0)
 fixture.set_meta("surface_finish_settings",[{"zone":"decorative_panel","albedo_scale":.8}])
 var container:=Node3D.new();container.add_child(fixture)
 M.apply_workmanship(container,{"condition":1.0,"quality":1.0,"seed":731})
 if not fixture.get_active_material(0) or not fixture.get_active_material(1):failures.append("unconfigured material surface lost")
 container.free()
 print("BAG_TAILORING ",cases," cases; failures=",failures)
 quit(0 if failures.is_empty() and cases==15 else 1)
