extends SceneTree
## Independent exhaustive low-LOD availability/mesh check. No screen or visual-quality claim.
const Generator=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropGenerator.gd")
var rows: Array=[]
var g
var geometry_quality = 0
var output_path = "res://studio_sources/PredatorIsleEnvironmentGenerator/reports/full_catalog_runtime_review.json"
func _initialize() -> void:
	var args = OS.get_cmdline_user_args()
	for i in args.size():
		if args[i] == "--quality" and i+1 < args.size(): geometry_quality=clampi(int(args[i+1]),0,2)
		if args[i] == "--report" and i+1 < args.size(): output_path=args[i+1]
	call_deferred("run")
func run() -> void:
	var start=Time.get_ticks_msec()
	var hashes_before=source_hashes()
	g=Generator.new();g.prepare()
	var catalog=JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleEnvironmentGenerator/definitions/props.json"))
	var matrix=JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleEnvironmentGenerator/docs/requirements_matrix.json"))
	var forbidden: Array=[]
	for item in matrix.excluded_terrain_features:forbidden.append(str(item.label).to_lower())
	var totals={"procedural_generated":0,"hybrid_assembled":0,"premade_loaded":0,"missing_external_asset":0,"failed":0,"mesh_warnings":0}
	for index in catalog.size():
		var d: Dictionary=catalog[index]
		var row={"prop_id":d.prop_id,"display_name":d.display_name,"generation_method":d.generation_method,"generator_family":d.generator_family,"quality":geometry_quality,"seed":24681,"status":"not_run","source_labels":d.get("source_labels",[d.get("source_label",d.display_name)])}
		var t=Time.get_ticks_usec()
		var dna={"seed":24681,"quality":geometry_quality,"size":1.0,"variation":0.55,"detail":0.65,"weathering":0.15,"material_variation":0.25,"damage":0.0,"params":{}}
		var expected_missing: Array=g.assets.missing_assets([d])
		var payload: Dictionary=g.generate(d,dna)
		var result: Dictionary=g.build_result(d,dna,payload)
		if forbidden.has(str(d.display_name).to_lower()):
			row.status="failed";row.error="Forbidden terrain-only definition"
		elif result.has("error"):
			row.error=str(result.error)
			if not expected_missing.is_empty() and (str(result.error).to_lower().contains("missing") or result.has("missing_asset")):
				row.status="missing_external_asset";row.missing_dependencies=expected_missing
			else:row.status="failed"
		else:
			row.triangles=int(result.triangles);row.vertices=int(result.vertices);row.surfaces=int(result.surfaces)
			row.mesh_check=check_meshes(result.node)
			if not expected_missing.is_empty():row.status="failed";row.error="Returned substitute geometry despite declared missing dependency"
			elif not row.mesh_check.errors.is_empty():row.status="failed";row.error="Invalid mesh arrays/normals"
			else:
				row.status={"procedural":"procedural_generated","hybrid":"hybrid_assembled","premade":"premade_loaded"}.get(d.generation_method,"failed")
				if row.mesh_check.degenerate_triangles>0 or row.mesh_check.opposed_face_normals>0:totals.mesh_warnings+=1
			result.node.free()
		row.elapsed_ms=(Time.get_ticks_usec()-t)/1000.0
		totals[row.status]+=1;rows.append(row)
		if index%25==0:print("CATALOG_REVIEW ",index+1,"/",catalog.size()," ",d.prop_id," ",row.status);await process_frame
	var labels={}
	for row in rows:
		for label in row.source_labels:
			var key=str(label).to_lower()
			if not labels.has(key):labels[key]=[]
			labels[key].append({"prop_id":row.prop_id,"status":row.status})
	var source_coverage: Array=[]
	for group in matrix.catalog_groups:
		for item in group.items:
			source_coverage.append({"source_requirement_id":item.source_requirement_id,"source_label":item.label,"runtime_results":labels.get(str(item.label).to_lower(),[]),"visual_quality":"not_assessed"})
	var hashes_after=source_hashes()
	var report={"source_hashes_before":hashes_before,"source_hashes_after":hashes_after,"source_files_unchanged_during_test":hashes_before==hashes_after,"scope":"All current definitions generated/built at geometry quality %d with one fixed seed. Actual runtime availability and vertex/normal/UV/tangent array checks, not appearance, all-LOD coverage, gameplay integration, Windows runtime or complete feature acceptance." % geometry_quality,"engine":Engine.get_version_info(),"definition_count":catalog.size(),"source_catalog_entry_count":source_coverage.size(),"elapsed_seconds":(Time.get_ticks_msec()-start)/1000.0,"totals":totals,"definitions":rows,"source_coverage":source_coverage,"missing_asset_policy":"Explicit missing imported models/components are allowed by brief; not counted as visually completed assets."}
	var file=FileAccess.open(output_path,FileAccess.WRITE);file.store_string(JSON.stringify(report,"\t"));file.close()
	print("CATALOG_REVIEW_SUMMARY ",JSON.stringify(totals)," elapsed_s=",report.elapsed_seconds)
	g=null
	await process_frame
	quit(0 if totals.failed==0 else 1)
func check_meshes(node: Node) -> Dictionary:
	var errors: Array=[]
	var degenerate=0;var opposed=0
	for mesh_node in Generator._mesh_nodes(node):
		for surface in mesh_node.mesh.get_surface_count():
			var a=mesh_node.mesh.surface_get_arrays(surface)
			var vertices=a[Mesh.ARRAY_VERTEX];var normals=a[Mesh.ARRAY_NORMAL];var indices=a[Mesh.ARRAY_INDEX]
			if not vertices or vertices.is_empty():errors.append("empty_vertices");continue
			if not normals or normals.size()!=vertices.size():errors.append("normal_count_mismatch");continue
			for v in vertices:
				if not v.is_finite():errors.append("nonfinite_vertex");break
			var uvs=a[Mesh.ARRAY_TEX_UV]
			if uvs:
				if uvs.size()!=vertices.size():errors.append("uv_count_mismatch")
				for uv in uvs:
					if not uv.is_finite():errors.append("nonfinite_uv");break
			var tangents=a[Mesh.ARRAY_TANGENT]
			if tangents:
				if tangents.size()!=vertices.size()*4:errors.append("tangent_count_mismatch")
				for component in tangents:
					if not is_finite(component):errors.append("nonfinite_tangent");break
			for n in normals:
				if not n.is_finite() or n.length_squared()<0.000001:errors.append("invalid_normal");break
			if not indices:
				indices=PackedInt32Array()
				for i in vertices.size():indices.append(i)
			if indices.size()%3!=0:errors.append("nontriangle_index_count");continue
			var invalid=false
			for i in indices:
				if i<0 or i>=vertices.size():errors.append("index_out_of_bounds");invalid=true;break
			if invalid:continue
			for i in range(0,indices.size(),3):
				var x=int(indices[i]);var y=int(indices[i+1]);var z=int(indices[i+2])
				var normal=(vertices[z]-vertices[x]).cross(vertices[y]-vertices[x])
				if normal.length_squared()<1.0e-18:degenerate+=1;continue
				var smooth=normals[x]+normals[y]+normals[z]
				if normal.normalized().dot(smooth.normalized())< -0.15:opposed+=1
	return {"errors":errors,"degenerate_triangles":degenerate,"opposed_face_normals":opposed}

func source_hashes() -> Dictionary:
	var result={}
	for sub in ["assets","biomes","core","generators","geometry","integration","materials","performance"]:
		var directory="res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/"+sub
		for filename in DirAccess.get_files_at(directory):
			if filename.ends_with(".gd"):
				var path=directory.path_join(filename)
				result[path]=file_digest(path)
	for directory in ["res://studio_sources/PredatorIsleEnvironmentGenerator/definitions","res://studio_sources/PredatorIsleEnvironmentGenerator/assets/hybrid_components","res://studio_sources/PredatorIsleEnvironmentGenerator/assets/hybrid_components/textures","res://studio_sources/PredatorIsleEnvironmentGenerator/assets/material_surfaces"]:
		for filename in DirAccess.get_files_at(directory):
			if filename.get_extension() in ["json","obj","mtl","png"]:
				var path=directory.path_join(filename)
				result[path]=file_digest(path)
	return result

func file_digest(path: String) -> String:
	var hashing=HashingContext.new()
	hashing.start(HashingContext.HASH_SHA256)
	hashing.update(FileAccess.get_file_as_bytes(path))
	return hashing.finish().hex_encode()
