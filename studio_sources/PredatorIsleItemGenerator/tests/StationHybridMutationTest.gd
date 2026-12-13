extends SceneTree
const B=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ConstructionStationProfiles.gd")
var errors=[]
func _init():call_deferred("run")
func digest(root:Node3D,role:String)->String:
 var hash=HashingContext.new();hash.start(HashingContext.HASH_SHA256)
 for n in root.find_children("*","MeshInstance3D",true,false):
  if str(n.get_meta("component_id",""))!=role:continue
  for surface in n.mesh.get_surface_count():
   var arrays=n.mesh.surface_get_arrays(surface)
   hash.update(var_to_bytes(arrays[Mesh.ARRAY_VERTEX]));hash.update(var_to_bytes(arrays[Mesh.ARRAY_INDEX]))
 return hash.finish().hex_encode()
func run():
 var cases=0;var data=JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleItemGenerator/tools/station_hybrid_candidates.json"))
 for profile in data.families.crafting_station:
  var cfg={"profile_id":profile.id,"materials":{},"parameters":{},"optional_components":{},"seed":731,"condition":.92,"quality":.8}
  for comp in profile.components:
   cfg.materials[comp.get("backend_material",comp.id)]=comp.default_material
   if not comp.get("required",true):cfg.optional_components[comp.id]=comp.get("enabled_default",true)
  for par in profile.parameters:cfg.parameters[par.id]=par.default
  print("MUTATION_BASE ",profile.id)
  var base=B.generate({"id":"station_profile_backend"},cfg)
  if base==null:errors.append([profile.id,"missing base"]);continue
  var module_hash=digest(base,"functional_module");var frame_hash=digest(base,"frame")
  for variation in ["dimensions","frame_material","surface_material","seed","storage"]:
   var c=cfg.duplicate(true)
   if variation=="dimensions":
    for par in profile.parameters:c.parameters[par.id]=par.max
   elif variation=="frame_material":c.materials.frame="iron" if profile.id=="forge" else "bamboo"
   elif variation=="surface_material":c.materials.work_surface="steel" if cfg.materials.work_surface!="steel" else "granite"
   elif variation=="seed":c.seed=9021
   else:
    for k in c.optional_components:c.optional_components[k]=false
   print("MUTATION_VARIANT ",profile.id," ",variation)
   var root=B.generate({"id":"station_profile_backend"},c)
   if root==null:errors.append([profile.id,variation,"null"]);continue
   # Optional processing tray is itself authored and deliberately absent when disabled.
   if not (variation=="storage" and profile.id=="processing") and module_hash!=digest(root,"functional_module"):errors.append([profile.id,variation,"fixed module geometry mutated"])
   if variation=="dimensions" and digest(root,"frame")==frame_hash:errors.append([profile.id,"dimensions inert"])
   if variation=="frame_material" and profile.id!="forge" and digest(root,"frame")==frame_hash:errors.append([profile.id,"bamboo frame geometry inert"])
   if variation=="storage" and profile.id in ["armor","processing"] and root.find_children("*","MeshInstance3D",true,false).size()>=base.find_children("*","MeshInstance3D",true,false).size():errors.append([profile.id,"storage inert"])
   cases+=1;root.free()
  base.free()
 var f=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/station_hybrid_mutations.json",FileAccess.WRITE);f.store_string(JSON.stringify({"cases":cases,"errors":errors},"  "));f.close();print("STATION_HYBRID_MUTATIONS ",cases," errors ",errors);quit(0 if errors.is_empty() else 1)
