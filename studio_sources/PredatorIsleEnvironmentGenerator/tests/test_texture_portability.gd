extends SceneTree
const Exporter=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropExporter.gd")
const Assets=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/assets/PremadeAssetRegistry.gd")
var folder="/tmp/prop_texture_portability"
func _initialize() -> void:call_deferred("run")
func run() -> void:
	DirAccess.make_dir_recursive_absolute(folder)
	var texture=load("res://studio_sources/PredatorIsleEnvironmentGenerator/assets/hybrid_components/textures/needle_spray.png")
	if not texture is Texture2D:print("TEXTURE_QA_FAIL source texture absent");quit(1);return
	var material=StandardMaterial3D.new();material.albedo_texture=texture;material.transparency=BaseMaterial3D.TRANSPARENCY_ALPHA_SCISSOR;material.alpha_scissor_threshold=0.3;material.normal_enabled=true;material.normal_texture=texture;material.roughness_texture=texture
	var node=MeshInstance3D.new();node.name="QA_ONLY_TEXTURE_FIXTURE";node.mesh=QuadMesh.new();node.material_override=material
	var results={"source_texture_class":texture.get_class(),"source_texture_path":texture.resource_path,"source_alpha":alpha_range(texture)}
	for ext in ["tscn","res","glb"]:
		results[ext]=Exporter.export_prop(node,folder.path_join("textured."+ext))
	var imported=Assets.new().instantiate_path(folder.path_join("textured.glb"))
	if imported.has("node"):
		var meshes=mesh_nodes(imported.node)
		var mat=meshes[0].get_active_material(0) if not meshes.is_empty() else null
		results["glb_alpha_mask"]=mat is BaseMaterial3D and mat.transparency==BaseMaterial3D.TRANSPARENCY_ALPHA_SCISSOR
		results["glb_alpha_range"]=alpha_range(mat.albedo_texture) if mat is BaseMaterial3D and mat.albedo_texture else []
		imported.node.free()
	results["source_material_unchanged"]=material.albedo_texture==texture and material.normal_texture==texture and material.roughness_texture==texture and texture is CompressedTexture2D
	node.free()
	var file=FileAccess.open("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/texture_portability_export_review.json",FileAccess.WRITE);file.store_string(JSON.stringify(results,"\t"));file.close()
	print("TEXTURE_EXPORT_REVIEW ",JSON.stringify(results))
	quit(0 if results.get("glb_alpha_mask",false) and results.get("source_material_unchanged",false) and not results.tscn.has("error") and not results.res.has("error") else 1)
func alpha_range(texture: Texture2D) -> Array:
	var image=texture.get_image();var low=1.0;var high=0.0
	for y in image.get_height():
		for x in image.get_width():
			var a=image.get_pixel(x,y).a;low=minf(low,a);high=maxf(high,a)
	return [low,high]
func mesh_nodes(node: Node) -> Array:
	var result=[]
	if node is MeshInstance3D:result.append(node)
	for child in node.get_children():result.append_array(mesh_nodes(child))
	return result
