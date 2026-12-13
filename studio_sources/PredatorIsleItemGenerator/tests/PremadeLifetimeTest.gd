extends SceneTree
const Loader=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/PremadeAssetLoader.gd")
const Registry=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const Exporter=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MeshExporter.gd")
var failures:Array=[]
var checks:=0
func check(value:bool,message:String):
 checks+=1
 if not value: failures.append(message);push_error(message)
func snapshot(root_node:Node)->Dictionary:
 var out:Dictionary={"geometry":[],"materials":[]}
 for node in root_node.find_children("*","MeshInstance3D",true,false):
  out.geometry.append([str(node.name),node.transform])
  for surface in node.mesh.get_surface_count():
   var arrays=node.mesh.surface_get_arrays(surface)
   out.geometry.append(var_to_bytes(arrays).hex_encode().sha256_text())
   var mat=node.get_active_material(surface)
   out.materials.append([str(node.name),surface,mat.albedo_color,mat.metallic,mat.roughness,mat.normal_enabled,mat.normal_scale])
 return out
func _init(): call_deferred("run")
func run():
 var bp=Registry.get_blueprint("glock_17")
 var cfg=Registry.default_config("glock_17")
 var scene=load(bp.asset_path)
 var original=scene.instantiate()
 var original_snapshot=snapshot(original)
 var first=Loader.generate(bp,cfg)
 var first_snapshot=snapshot(first)
 var variants:Array=[]
 for i in range(72):
  var variant=cfg.duplicate(true)
  variant.condition=float(i)/71.0
  variant.materials.finish="stainless_steel" if i%2==0 else "iron"
  var node=Loader.generate(bp,variant)
  check(node!=null,"Variant available "+str(i))
  check(snapshot(node).geometry==first_snapshot.geometry,"Fixed geometry preserved "+str(i))
  variants.append(node)
 check(Loader._finish_materials.size()<=64,"Finish cache bounded")
 check(snapshot(first)==first_snapshot,"Existing instance unchanged after cache churn")
 check(snapshot(original)==original_snapshot,"Imported materials and geometry unchanged")
 for node in variants: node.free()
 first.free()
 original.free()
 var returned=Loader.generate(bp,cfg)
 check(snapshot(returned)==first_snapshot,"Regeneration stable after all instances freed")
 var exported=Exporter.export_mesh(returned,"user://premade_lifetime.glb")
 check(exported.get("ok",false),"Premade export succeeds with private lifetime refs")
 returned.free()
 var report={"checks":checks,"failures":failures,"passed":failures.is_empty(),"note":"Inspect process log too: rendering errors are not Godot script assertion failures."}
 var file=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/premade_lifetime_test.json",FileAccess.WRITE)
 if file: file.store_string(JSON.stringify(report,"\t"))
 print(JSON.stringify(report))
 quit(0 if failures.is_empty() else 1)
