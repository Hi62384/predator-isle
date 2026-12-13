extends SceneTree
## Independent import boundary fixtures. Never added to the SceneTree, never exported as production models.
const Assets=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/assets/PremadeAssetRegistry.gd")
var checks: Array=[]
var folder="/tmp/prop_asset_import_safety"
func _initialize() -> void:call_deferred("run")
func record(name: String, passed: bool, detail: Variant="") -> void:
	checks.append({"name":name,"passed":passed,"detail":detail})
	print("ASSET_QA ","PASS " if passed else "FAIL ",name," ",detail)
func fixture(path: String, animation: bool) -> void:
	var root=Node3D.new();root.name="QA_ONLY"
	var mesh=MeshInstance3D.new();mesh.mesh=BoxMesh.new();root.add_child(mesh);mesh.owner=root
	if animation:
		var player=AnimationPlayer.new();player.name="ActiveAnimation";root.add_child(player);player.owner=root
		var action=Animation.new();action.length=0.1
		var track=action.add_track(Animation.TYPE_METHOD)
		action.track_set_path(track,NodePath("."))
		action.track_insert_key(track,0.0,{"method":&"set_meta","args":[&"qa_harmless_animation_called",true]})
		var library=AnimationLibrary.new();library.add_animation("qa_harmless",action);player.add_animation_library("",library)
		player.autoplay="qa_harmless"
	var scene=PackedScene.new();scene.pack(root);ResourceSaver.save(scene,path);root.free()
func run() -> void:
	DirAccess.make_dir_recursive_absolute(folder)
	var assets=Assets.new()
	fixture(folder.path_join("static.tscn"),false)
	fixture(folder.path_join("active.tscn"),true)
	var safe=assets.assign("qa_only_static",folder.path_join("static.tscn"))
	record("static_scene_remains_supported",not safe.has("error"),safe)
	var text=FileAccess.get_file_as_string(folder.path_join("active.tscn"))
	record("fixture_contains_actual_method_track",text.contains('type = "method"') and text.contains('autoplay = &"qa_harmless"'))
	var active=assets.assign("qa_only_active",folder.path_join("active.tscn"))
	record("active_method_animation_rejected",active.has("error"),active)
	var nested=FileAccess.open(folder.path_join("nested.tscn"),FileAccess.WRITE)
	nested.store_string('[gd_scene load_steps=2 format=3]\n[ext_resource type="PackedScene" path="'+folder.path_join("active.tscn")+'" id="1"]\n[node name="Nested" instance=ExtResource("1")]\n');nested.close()
	var nested_result=assets.assign("qa_only_nested",folder.path_join("nested.tscn"))
	record("nested_active_method_animation_rejected",nested_result.has("error"),nested_result)
	var failures=checks.filter(func(c):return not c.passed)
	var report={"scope":"Static imported scene versus script-free active animation boundary. Synthetic fixtures never attached to SceneTree; no imported code executed or production art substituted.","checks":checks,"failures":failures,"passed":failures.is_empty()}
	var file=FileAccess.open("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/asset_import_safety_review.json",FileAccess.WRITE);file.store_string(JSON.stringify(report,"\t"));file.close()
	print("ASSET_QA_SUMMARY ",checks.size()-failures.size(),"/",checks.size())
	quit(0 if failures.is_empty() else 1)
