extends SceneTree
const Registry=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const Generator=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
const IO=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemIO.gd")
var failures: Array=[]
var records: Array=[]
func _init()->void:call_deferred("run")
func check(ok:bool,message:String)->void:
	if not ok:failures.append(message);printerr("FAIL ",message)
func run()->void:
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path("res://studio_sources/PredatorIsleItemGenerator/reports/exports"))
	for id in ["axe","knife","expedition_backpack","armor_padded","armor_metal_plated","pipe_pistol","glock_17","crystal_containment_case"]:
		var cfg=Registry.default_config(id)
		var result=Generator.generate(cfg)
		if result.root==null:failures.append(id+" unavailable for requested export test");continue
		var path="res://studio_sources/PredatorIsleItemGenerator/reports/exports/"+id+".glb"
		var exported=IO.export_item(result,ProjectSettings.globalize_path(path))
		result.root.free()
		check(exported.get("ok",false),id+" actual GLB export "+str(exported.get("error","")))
		if not exported.get("ok",false):continue
		var doc=GLTFDocument.new();var state=GLTFState.new()
		var error=doc.append_from_file(path,state)
		check(error==OK,id+" independent GLB parse")
		var imported=doc.generate_scene(state)
		check(imported!=null,id+" independent GLB scene")
		if imported!=null:
			check(not _has_preview(imported),id+" export excludes mannequin/preview")
			check(Generator.triangle_count(imported)==int(exported.triangles),id+" triangle count survives export")
			imported.free()
		var sidecar=path.get_basename()+".item.json"
		var loaded=IO.load_config(sidecar)
		check(not loaded.has("error"),id+" exported sidecar reloads")
		check(JSON.stringify(Generator.normalize(cfg))==JSON.stringify(loaded),id+" exported config round trip")
		var metadata=JSON.parse_string(FileAccess.get_file_as_string(sidecar))
		check(metadata is Dictionary and metadata.get("components",[]).size()>0,id+" component metadata")
		if id in ["pipe_pistol","glock_17"]:
			var moving=0
			for component in metadata.get("components",[]):
				if component.get("moving",false):moving+=1
			check(moving>=2,id+" moving part pivot metadata retained")
		if id=="crystal_containment_case":
			check(metadata.get("assembly_state","")=="deployed_inspection",id+" explicit deployment metadata retained")
			var hinged=false
			for component in metadata.get("components",[]):
				if component.get("moving",false) and component.get("motion_type","")=="hinge":hinged=true
			check(hinged,id+" authored moving hinge retained")
		records.append({"id":id,"triangles":exported.triangles,"bytes":exported.bytes,"path":path})
	var report={"failures":failures,"records":records,"stage":"actual_GLTF_roundtrip"}
	var file=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/export_test.json",FileAccess.WRITE);file.store_string(JSON.stringify(report,"\t"));file.close()
	print("EXPORT TEST: ",records.size()," items, ",failures.size()," failures")
	quit(0 if failures.is_empty() else 1)
func _has_preview(node:Node)->bool:
	if str(node.name).contains("PreviewMannequin") or bool(node.get_meta("preview_only",false)):return true
	for child in node.get_children():
		if _has_preview(child):return true
	return false
