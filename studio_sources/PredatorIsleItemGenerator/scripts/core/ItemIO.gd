extends RefCounted
const Generator = preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
const MeshExport = preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MeshExporter.gd")
const CollisionBuilder = preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/StaticCollisionBuilder.gd")
const MAX_CONFIG_BYTES = 1024*1024

static func save_config(config: Dictionary, path: String) -> Error:
	var validation = Generator.validate(config)
	if not validation.valid: return ERR_INVALID_DATA
	var file = FileAccess.open(path,FileAccess.WRITE)
	if file == null: return FileAccess.get_open_error()
	var canonical=Generator.normalize(config)
	var generated=Generator.generate(canonical)
	var payload={"format":"predator_isle_item_v3","config":canonical,"generated_statistics":generated.get("stats",{}),"geometry_status":generated.get("status","unavailable"),"statistics_note":"Derived snapshot only; recalculated from geometry/materials on reconstruction."}
	if generated.get("root")!=null:generated.root.free()
	file.store_string(JSON.stringify(payload,"\t",true))
	file.close()
	return OK

static func load_config(path: String) -> Dictionary:
	var file = FileAccess.open(path,FileAccess.READ)
	if file == null: return {"error":"Cannot open item configuration."}
	if file.get_length()>MAX_CONFIG_BYTES:
		file.close()
		return {"error":"Item configuration exceeds the 1MiB safety limit."}
	var parsed = JSON.new()
	var code = parsed.parse(file.get_as_text())
	file.close()
	if code != OK or not parsed.data is Dictionary: return {"error":"Invalid item JSON: " + parsed.get_error_message()}
	var data: Dictionary = parsed.data
	if data.get("format", "") in ["predator_isle_item_v1","predator_isle_item_v3"] and data.get("config") is Dictionary: data = data.config
	var validation = Generator.validate(data)
	if not validation.valid: return {"error":"; ".join(validation.errors)}
	return Generator.normalize(data)

static func export_item(result: Dictionary, path: String) -> Dictionary:
	if not result.get("config") is Dictionary or result.get("root") == null: return {"error":"Generate an available item before export."}
	var extension = path.get_extension().to_lower()
	if not extension in ["glb","tscn","scn"]: return {"error":"Export extension must be .glb, .tscn or .scn."}
	# Export a pristine regeneration, never a clay/wireframe/isolated preview.
	var fresh = Generator.generate(result.config)
	if fresh.root == null: return {"error":"Cannot regenerate item for export: " + "; ".join(fresh.validation.errors)}
	var root: Node3D = fresh.root
	_strip_preview(root)
	var metadata: Dictionary = {"format":"predator_isle_item_v3","config":fresh.config,"stats":fresh.stats,"units":"metres","up_axis":"Y","triangles":fresh.triangles,"complete":root.get_meta("complete",true),"assembly_state":root.get_meta("assembly_state","default"),"deployment_note":root.get_meta("deployment_note",""),"components":[],"assemblies":root.get_meta("assemblies",{}),"intended_contacts":root.get_meta("intended_contacts",[]),"sockets":root.get_meta("sockets",[]),"collision":{"generated":false,"recommended_strategy":"engine_generated","note":"Generate collision appropriate to use; visual mesh is not a physics guarantee."},"rigging":{"implemented":false,"note":"Static named pieces and pivots; no skin binding or animation clips are claimed."}}
	if bool(fresh.blueprint.get("supports_static_collision",false)):
		if extension in ["tscn","scn"]: metadata.collision = CollisionBuilder.attach(root)
		else: metadata.collision = {"generated":false,"recommended_strategy":"concave_static_visual_triangles","source":"exported_visual_mesh","note":"GLB carries visual geometry. Generate static triangle collision in Godot; this recipe is not an exported physics body."}
	_collect_metadata(root,"",metadata.components)
	var exported: Dictionary = MeshExport.export_mesh(root,path)
	root.free()
	if exported.has("error"): return exported
	metadata["portable_projection"]={"baked_surfaces":exported.get("projection_baked_surfaces",0),"unique_bakes":exported.get("projection_unique_bakes",0),"reused_surfaces":exported.get("projection_reused_surfaces",0),"fallback_surfaces":exported.get("projection_fallback_surfaces",0),"fallback_reasons":exported.get("projection_fallback_reasons",{}),"baked_pixels":exported.get("projection_baked_pixels",0),"note":exported.get("note","")}
	var sidecar = path.get_basename()+".item.json"
	var file = FileAccess.open(sidecar,FileAccess.WRITE)
	if file == null: return {"error":"Mesh exported, but cannot write item metadata: "+sidecar,"partial":true,"path":path}
	file.store_string(JSON.stringify(metadata,"\t",true))
	file.close()
	return {"ok":true,"path":path,"metadata_path":sidecar,"bytes":exported.get("bytes",0),"triangles":fresh.triangles,"projection_fallback":exported.get("projection_fallback",false),"projection_baked_surfaces":exported.get("projection_baked_surfaces",0),"projection_fallback_surfaces":exported.get("projection_fallback_surfaces",0),"note":exported.get("note","")}

static func _strip_preview(node: Node) -> void:
	for child in node.get_children():
		if bool(child.get_meta("preview_only",false)) or str(child.name)=="PreviewMannequin":
			node.remove_child(child)
			child.free()
		else: _strip_preview(child)

static func _collect_metadata(node: Node, parent_path: String, out: Array) -> void:
	var path: String = parent_path+"/"+str(node.name)
	if node is Node3D:
		var basis: Basis = node.transform.basis
		var p: Vector3 = node.position
		out.append({"path":path,"component_id":str(node.get_meta("component_id",node.name)),"moving":bool(node.get_meta("moving",false)),"motion_type":node.get_meta("motion_type",""),"hinge_axis":node.get_meta("hinge_axis",""),"position":[p.x,p.y,p.z],"basis":[basis.x.x,basis.x.y,basis.x.z,basis.y.x,basis.y.y,basis.y.z,basis.z.x,basis.z.y,basis.z.z],"material_id":str(node.get_meta("material_id","authored")),"source_parts":node.get_meta("source_parts",[])})
	for child in node.get_children(): _collect_metadata(child,path,out)
