extends SceneTree
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const P=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/PremadeAssetLoader.gd")
const IO=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemIO.gd")
const Stats=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemStatCalculator.gd")
var failures:Array=[]
var observations:Array=[]
var checks:int=0
func _init()->void:call_deferred("run")
func check(value:bool,message:String)->void:
 checks+=1
 if not value:failures.append(message);printerr("FAIL ",message)
func invalid(config:Dictionary,label:String)->void:
 var result=G.generate(config)
 check(result.root==null,label+" must not produce a root")
 check(not result.validation.valid,label+" must fail validation")
func run()->void:
 var baseline=R.default_config("axe")
 for field in ["seed","quality","condition","lod","version"]:
  for value in [null,true,"1",[],{},NAN,INF,-INF]:
   var cfg=baseline.duplicate(true);cfg[field]=value;invalid(cfg,field+" "+str(value))
 for field in ["parameters","materials","attachments"]:
  for value in [null,true,1,"axe",[]]:
   var cfg=baseline.duplicate(true);cfg[field]=value;invalid(cfg,field+" invalid container")
 for value in [-2147483648,2147483648,1.5]:
  var cfg=baseline.duplicate(true);cfg.seed=value;invalid(cfg,"bad seed "+str(value))
 for field in ["quality","condition"]:
  for value in [-.01,1.01]:
   var cfg=baseline.duplicate(true);cfg[field]=value;invalid(cfg,"out of range "+field)
 for value in [-1,3,1.5]:
  var cfg=baseline.duplicate(true);cfg.lod=value;invalid(cfg,"bad LOD "+str(value))
 var cfg=baseline.duplicate(true);cfg.blueprint_id="no_such_blueprint";invalid(cfg,"unknown blueprint")
 cfg=baseline.duplicate(true);cfg.parameters["unsupported_parameter"]=1;invalid(cfg,"unknown parameter")
 cfg=baseline.duplicate(true);cfg.attachments["unsupported_attachment"]=true;invalid(cfg,"unknown attachment")
 cfg=baseline.duplicate(true);cfg.materials["unsupported_component"]="steel";invalid(cfg,"unknown material component")
 cfg=baseline.duplicate(true);cfg.generator_version="999.0.0"
 check(not G.validate(cfg).valid,"Future generator version rejected")
 observations.append({"case":"future_generator_version","accepted":G.validate(cfg).valid,"normalized_version":G.normalize(cfg).get("generator_version")})
 cfg=baseline.duplicate(true);cfg["unrecognized_top_level"]=true
 check(not G.validate(cfg).valid,"Unknown top-level field rejected")
 observations.append({"case":"unknown_top_level","accepted":G.validate(cfg).valid,"preserved":G.normalize(cfg).has("unrecognized_top_level")})
 # No destructive asset manipulation: temporary resources exercise loaders directly.
 var missing=R.get_blueprint("glock_17");missing.asset_path="res://studio_sources/PredatorIsleItemGenerator/assets/manufactured/no_such_asset.glb"
 check(P.generate(missing,baseline)==null,"Missing premade has no fallback")
 var file=FileAccess.open("user://independent_corrupt.glb",FileAccess.WRITE);file.store_string("not a GLB");file.close()
 missing.asset_path="user://independent_corrupt.glb"
 check(P.generate(missing,baseline)==null,"Corrupt unimported GLB has no fallback")
 var control=Control.new();var scene=PackedScene.new();scene.pack(control);ResourceSaver.save(scene,"user://independent_wrong_root.tscn");control.free()
 missing.asset_path="user://independent_wrong_root.tscn"
 check(P.generate(missing,baseline)==null,"Non-3D premade root rejected")
 # The exported-sidecar loader must validate nested config just like normal config.
 file=FileAccess.open("user://independent_bad_sidecar.item.json",FileAccess.WRITE);file.store_string(JSON.stringify({"format":"predator_isle_item_v1","config":{"blueprint_id":"axe","quality":-1}}));file.close()
 check(IO.load_config("user://independent_bad_sidecar.item.json").has("error"),"Invalid sidecar config rejected")
 # Quantity geometry and mass should scale without source mutation.
 var food=R.default_config("cooked_meat")
 food.parameters.quantity=1;var one=G.generate(food)
 food.parameters.quantity=4;var four=G.generate(food)
 check(one.root!=null and four.root!=null,"Consumable quantity generates")
 if one.root!=null and four.root!=null:
  check(four.triangles==one.triangles*4,"Quantity four preserves four source meshes")
  check(absf(four.stats.mass_kg-one.stats.mass_kg*4)<.001,"Quantity mass scales by count")
  observations.append({"case":"quantity_four","package_positions":_positions(four.root),"one_bounds":one.stats.bounds_m,"four_bounds":four.stats.bounds_m})
  one.root.free();four.root.free()
 food.parameters.quantity=1.5;invalid(food,"Fractional consumable quantity")
 # Socket placements are recorded alongside actual authored module bounds.
 var crystal=G.generate(R.default_config("crystal_housing"))
 if crystal.root!=null:
  var modules:Array=[];_modules(crystal.root,Transform3D.IDENTITY,modules)
  observations.append({"case":"crystal_socket","sockets":crystal.root.get_meta("sockets",[]),"modules":modules})
  crystal.root.free()
 var report={"checks":checks,"failures":failures,"observations":observations}
 var output=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/independent/core_audit.json",FileAccess.WRITE);output.store_string(JSON.stringify(report,"\t"));output.close()
 print("INDEPENDENT CORE: ",checks," checks; ",failures.size()," failures")
 quit(0 if failures.is_empty() else 1)
func _positions(node:Node)->Array:
 var result:Array=[]
 for child in node.get_children():
  if child is Node3D:result.append([child.position.x,child.position.y,child.position.z])
 return result
func _modules(node:Node,transform:Transform3D,out:Array)->void:
 if node is Node3D:transform=transform*node.transform
 if node is MeshInstance3D and str(node.get_meta("component_id",""))=="crystal_module":
  var box:AABB=transform*node.mesh.get_aabb();var center=box.get_center()
  out.append({"center":[center.x,center.y,center.z],"minimum":[box.position.x,box.position.y,box.position.z],"maximum":[box.end.x,box.end.y,box.end.z]})
 for child in node.get_children():_modules(child,transform,out)
