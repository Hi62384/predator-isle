extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ProfileBackendRegistry.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/GenerationBackend.gd")
const IO=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemIO.gd")
var failures:Array=[];var records:Array=[]
func _init()->void:call_deferred("run")
func run()->void:
	DirAccess.make_dir_recursive_absolute("res://studio_sources/PredatorIsleItemGenerator/reports/utility_revision_exports")
	for id in ["pickaxe","hammer_weapon","shovel","hoe","sickle","hand_saw","chisel"]:
		for variant in [0,1]:
			var cfg=R.default_config(id);cfg.seed=731 if variant==0 else 1234
			if variant==1:
				var bp=R.get_blueprint(id)
				if bp.materials.handle.has("bamboo"):cfg.materials.handle="bamboo"
				elif bp.materials.handle.has("steel"):cfg.materials.handle="steel"
				cfg.attachments.grip_wrap=true;cfg.attachments.lanyard=true
				for parameter in bp.parameters:
					if parameter.id=="thickness" and id not in ["hand_saw","chisel"]:cfg.parameters.thickness=parameter.max
			var result=G.generate(cfg)
			if result.root==null:failures.append(id+" generation "+str(result));continue
			var path="res://studio_sources/PredatorIsleItemGenerator/reports/utility_revision_exports/"+id+"_"+str(variant)+".glb"
			var exported=IO.export_item(result,ProjectSettings.globalize_path(path));result.root.free()
			if not exported.get("ok",false):failures.append(id+" export "+str(exported));continue
			var doc=GLTFDocument.new();var state=GLTFState.new()
			if doc.append_from_file(path,state)!=OK:failures.append(id+" reload");continue
			var root=doc.generate_scene(state)
			if G.triangle_count(root)!=exported.triangles:failures.append(id+" changed triangle count")
			for node in root.find_children("*","MeshInstance3D",true,false):
				var vol:=0.0
				for surface in node.mesh.get_surface_count():
					var arrays=node.mesh.surface_get_arrays(surface);var vertices:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX];var indices:PackedInt32Array=arrays[Mesh.ARRAY_INDEX]
					if node.get_active_material(surface).cull_mode!=BaseMaterial3D.CULL_BACK:failures.append(id+" doublesided export")
					for i in range(0,indices.size(),3):vol+=vertices[indices[i]].dot(vertices[indices[i+1]].cross(vertices[indices[i+2]]))/6
				if vol>=-1e-12:failures.append(id+" inward/open solid "+str(node.name))
			root.free();records.append({"id":id,"variant":variant,"triangles":exported.triangles,"bytes":exported.bytes})
	var f=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/utility_revision_export.json",FileAccess.WRITE);f.store_string(JSON.stringify({"records":records,"failures":failures},"\t"));print("UTILITY_REVISION_EXPORT ",records.size()," failures ",failures);quit(0 if failures.is_empty() else 1)
