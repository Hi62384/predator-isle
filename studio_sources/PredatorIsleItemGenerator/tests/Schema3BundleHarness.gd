extends SceneTree
# Deliberately no project preloads: runtime symbols are loaded only after PCK mounts.
var errors=[]
var records=[]
var manifest={}
func _init():call_deferred("run")
func check(ok:bool, message:String):
 if not ok:errors.append(message)
func geometry_digest(node:Node, hash:HashingContext):
 if node is Node3D:hash.update(var_to_bytes(node.transform))
 if node is MeshInstance3D and node.mesh:
  for i in node.mesh.get_surface_count():
   hash.update(var_to_bytes(node.mesh.surface_get_arrays(i)))
 for child in node.get_children():geometry_digest(child,hash)
func run():
 manifest=JSON.parse_string(FileAccess.get_file_as_string(OS.get_cmdline_user_args()[0]))
 if not manifest.get("source_baseline",false):
  check(not ResourceLoader.exists("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd"),"Host runtime unexpectedly visible before pack mount")
  if not ProjectSettings.load_resource_pack(manifest.pack,false):
   errors.append("Cannot mount extracted pack");finish();return
 for path in manifest.expected_definitions:
  check(FileAccess.get_sha256("res://studio_sources/PredatorIsleItemGenerator/"+path)==manifest.expected_definitions[path],"Definition bytes differ: "+path)
 var registry=load("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
 var generator=load("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
 var io=load("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemIO.gd")
 if registry==null or generator==null or io==null:
  errors.append("Packed runtime scripts missing");finish();return
 var definitions=registry.all();var families=0;var firearms=0;var profiles=0;var available=0;var missing=0
 for family in definitions:
  if family.get("kind")=="firearm":firearms+=1
  else:families+=1
  for profile in registry.profiles(family.id):
   profiles+=1
   if profile.get("available",false):available+=1
   else:missing+=1
 check(families==32 and firearms==48 and profiles==220 and available==206 and missing==14,"Catalog census differs from expected32/48/220/206/14")
 var tested_categories={};var missing_checked=false;var persisted=false;var exported=false
 for family in definitions:
  for profile in registry.profiles(family.id):
   var method=str(profile.get("generation_method",family.get("method","")))
   var category="firearm_"+method if family.get("kind")=="firearm" else method
   if not manifest.get("full_catalog",false) and not [str(family.id),str(profile.id)] in [["blade_weapon","knife"],["crafting_station","sewing"],["pipe_pistol","default"],["glock_17","default"],["barrett_m82","default"]]:continue
   var cfg=registry.default_config(family.id,profile.id);var generated=generator.generate(cfg)
   if not profile.get("available",false):
    check(generated.get("root")==null and generated.get("status")!="ready","Missing model substituted: "+family.id)
    check(io.export_item(generated,manifest.exports+"/missing.glb").has("error"),"Missing model export accepted")
    missing_checked=true;records.append({"id":family.id,"profile":profile.id,"status":generated.get("status")});continue
   check(generated.get("root")!=null and generated.get("status")=="ready","Available model failed: "+family.id+"/"+profile.id)
   if generated.get("root")==null:continue
   var hash=HashingContext.new();hash.start(HashingContext.HASH_SHA256);geometry_digest(generated.root,hash)
   records.append({"id":family.id,"profile":profile.id,"status":generated.status,"triangles":generated.triangles,"geometry_sha256":hash.finish().hex_encode(),"category":category})
   if not persisted:
    var path=manifest.exports+"/roundtrip.item.json";check(io.save_config(cfg,path)==OK,"Packed save failed")
    check(io.load_config(path)==generator.normalize(cfg),"Packed save/load changed canonical config");persisted=true
   if not exported or (not tested_categories.has(category) and category in ["hybrid","firearm_hybrid","firearm_premade"]):
    var path=manifest.exports+"/"+str(family.id)+"_"+str(profile.id)+".glb";var result=io.export_item(generated,path)
    check(not result.has("error"),"Packed export failed: "+family.id)
    if not result.has("error"):
     var bytes=FileAccess.get_file_as_bytes(path);check(bytes.size()>12 and bytes.slice(0,4).get_string_from_ascii()=="glTF","Invalid exported GLB")
     var metadata=JSON.parse_string(FileAccess.get_file_as_string(result.metadata_path))
     check(metadata.get("format")=="predator_isle_item_v3" and metadata.get("units")=="metres" and metadata.get("components",[]).size()>0,"Missing exported metadata")
     var moving_count=0
     for c in metadata.get("components",[]):
      check(not str(c.get("path","")).contains("PreviewMannequin"),"Mannequin leaked into export")
      if c.get("moving",false):moving_count+=1
     if category=="firearm_premade":check(moving_count>0,"Manufactured firearm moving-part metadata lost")
    exported=true
   tested_categories[category]=true;generated.root.free();await process_frame;await process_frame
 check(missing_checked and persisted and exported,"Required missing/save/export probes did not execute")
 if not manifest.get("full_catalog",false):check(records.size()==5,"Five explicit representative cases were not exercised")
 finish()
func finish():
 FileAccess.open(manifest.report,FileAccess.WRITE).store_string(JSON.stringify({"records":records,"errors":errors,"native_windows_tested":false,"scope":"Source baseline" if manifest.get("source_baseline",false) else "Exact packed runtime, source-free project; no native Windows test"},"\t"))
 print("SCHEMA3_BUNDLE ",records.size()," records errors ",errors);quit(0 if errors.is_empty() else 1)
