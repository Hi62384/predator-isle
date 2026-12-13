extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const P=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ProceduralEquipment.gd")
var failures=[]
func _init():call_deferred("run")
func digest(root:Node)->String:
 var bytes=PackedByteArray()
 for mesh in root.find_children("*","MeshInstance3D",true,false):
  for surface in mesh.mesh.get_surface_count():bytes.append_array(mesh.mesh.surface_get_arrays(surface)[Mesh.ARRAY_VERTEX].to_byte_array())
 return bytes.hex_encode().sha256_text()
func run():
 var records=[]
 for id in ["club","improvised_melee_weapon"]:
  for material in R.get_blueprint(id).materials.body:
   var hashes=[];var profiles=[]
   for seed_value in [4,73,731,9021]:
    var cfg=R.default_config(id);cfg.seed=seed_value;cfg.materials.body=material
    var first=P.generate(R.get_blueprint(id),cfg);var second=P.generate(R.get_blueprint(id),cfg)
    var hash_value=digest(first)
    if hash_value!=digest(second):failures.append(id+" nondeterministic")
    hashes.append(hash_value);profiles.append(first.get_meta("handle_profile"))
    first.free();second.free()
   var max_change:float=0
   for profile in profiles:
    for j in profile.size():
     var a=profile[j];var b=profiles[0][j]
     max_change=maxf(max_change,Vector3(a[1],a[2],a[3]).distance_to(Vector3(b[1],b[2],b[3])))
   if max_change<.002:failures.append(id+" "+material+" less than2mm profile change")
   records.append({"id":id,"material":material,"maximum_profile_change_m":max_change,"digests":hashes})
 var file=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/club_seed_profiles.json",FileAccess.WRITE);file.store_string(JSON.stringify({"records":records,"failures":failures},"\t"))
 print("CLUB_SEED_FAILURES ",failures);quit(0 if failures.is_empty() else 1)
