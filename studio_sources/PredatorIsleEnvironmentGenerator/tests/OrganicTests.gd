extends SceneTree
const Insect = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/InsectNestGenerator.gd")
const Alien = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/AlienGrowthGenerator.gd")
const Core = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropGenerator.gd")
var failures: Array[String] = []
var records: Array = []
var quality_comparison: Array = []

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var insect_names: Array[String] = ["Giant termite mounds","Anthills","Colony entrance mounds","Mud towers","Mud chimneys","Ventilation chimneys","Hardened mud structures","Mud-and-resin walls","Resin walls","Colony support pillars","Large nest chambers as attachable interior lining modules","Tunnel entrance rims","Organic nest barriers","Fungal gardens","Silk-lined structures","Resin deposits","Resin drips","Egg clusters","Individual eggs","Egg casings","Giant egg sacs","Cocoon clusters","Web sheets","Web tunnels","Web curtains","Hanging silk strands","Silk bridges","Giant spider-web structures","Insect frass pellets","Nest debris","Resin droplets","Silk fragments","Excavated root fragments","Chitin fragments","Pheromone-marked surface patches"]
	var alien_names: Array[String] = ["Organic growth columns","Alien biomass masses","Thick neural conduits","Brain-like neural masses","Organic towers","Giant vine bundles","Large root-like nerve networks","Membrane walls","Biological archways","Organic tissue bridges","Living tunnel lining modules","Large pulsating sacs","Hive communication organs","Organic support structures","Biological chambers' surface modules","Large growth pods","Incubation structures","Neural junction masses","Large hollow organic structures","Tendrils","Small alien vines","Organic root bundles","Thin neural veins","Fleshy ridges","Inflated sacs","Bulbous growths","Sponge-like organic tissue","Holey organic overgrowth","Biological pores","Cavities","Organic nodules","Sensory nodes","Membrane flaps","Hanging organic strands","Root curtains","Slime masses","Slime-coated growths","Organic surface plates","Resin-like secretions","Egg-like pods","Face-like sensory structures","Retracted light-sensitive growths"]
	var start: int = Time.get_ticks_msec()
	for name: String in insect_names:
		var before: int = Time.get_ticks_msec()
		var data: Dictionary = Insect.generate({"display_name":name},{"seed":785122,"quality":0})
		_validate(data,name)
		records.append({"name":name,"triangles":_triangles(data),"milliseconds":Time.get_ticks_msec()-before})
	for name: String in alien_names:
		var before: int = Time.get_ticks_msec()
		var data: Dictionary = Alien.generate({"display_name":name},{"seed":785122,"quality":0})
		_validate(data,name)
		records.append({"name":name,"triangles":_triangles(data),"milliseconds":Time.get_ticks_msec()-before})
	for generator in [Insect,Alien]:
		var name: String = "Giant termite mounds" if generator==Insect else "Brain-like neural masses"
		var definition: Dictionary = {"display_name":name}
		var a: Dictionary = generator.generate(definition,{"seed":20261027,"quality":1})
		var b: Dictionary = generator.generate(definition,{"seed":20261027,"quality":1})
		var c: Dictionary = generator.generate(definition,{"seed":20261028,"quality":1})
		_check(_digest(a.parts)==_digest(b.parts),name+": same seed differs")
		_check(_digest(a.parts)!=_digest(c.parts),name+": different seed identical")
		_validate(a,name+" medium")
		var low: Dictionary = generator.generate(definition,{"seed":20261027,"quality":0})
		_check(_triangles(a)>_triangles(low),name+": LOD quality does not reduce geometry")
	for name: String in ["Brain-like neural masses","Sponge-like organic tissue","Membrane walls","Large pulsating sacs"]:
		_validate(Alien.generate({"display_name":name},{"seed":-17,"quality":2,"size":0.05,"variation":1.0,"detail":1.0,"weathering":1.0,"damage":0.9}),name+" extreme high LOD")
	var last_count: int = 0
	for quality: int in [0,1,2]:
		var specimen: Dictionary = Alien.generate({"display_name":"Sponge-like organic tissue"},{"seed":785237,"quality":quality,"detail":0.7,"weathering":0.14})
		_validate(specimen,"Realism sponge quality "+str(quality))
		var count: int = _triangles(specimen)
		_check(count>last_count,"Sponge actual quality does not increase sample resolution")
		_check(count<50000,"Sponge high-quality triangle budget exceeded")
		quality_comparison.append({"name":"Sponge-like organic tissue","seed":785237,"quality":quality,"triangles":count})
		last_count = count
	_validate(Insect.generate({"display_name":"Cocoon clusters"},{"seed":-17,"quality":2,"size":0.05,"variation":1.0,"detail":1.0,"weathering":1.0,"damage":0.9}),"Cocoons extreme high LOD")
	var two_eggs: Dictionary = Insect.generate({"display_name":"Egg clusters"},{"seed":8,"quality":0,"params":{"count":2}})
	var seven_eggs: Dictionary = Insect.generate({"display_name":"Egg clusters"},{"seed":8,"quality":0,"params":{"count":7}})
	_check(_triangles(seven_eggs)>_triangles(two_eggs),"Egg count parameter does not change geometry")
	var absent: Dictionary = Insect.generate({"display_name":"Giant insect body-shell remains"},{"seed":1})
	_check(absent.parts.is_empty() and absent.has("error"),"Missing anatomy has substituted geometry")
	var referenced: Dictionary = Insect.generate({"display_name":"Giant insect body-shell remains","required_components":["insect_shell_authored"]},{"seed":1})
	_check(referenced.parts.is_empty() and referenced.components.size()==1 and not referenced.has("error"),"Authored anatomy references were replaced or blocked instead of deferred to asset loader")
	var host: Dictionary = Insect.generate({"display_name":"Giant termite mounds"},{"seed":701,"quality":0})
	var bounds: AABB = _bounds(host.parts)
	var overlay: Dictionary = Alien.infection_overlay({"generation_parameters":{"infection":0.3}},{"seed":702,"quality":0},bounds,host.parts)
	_validate(overlay,"Attached infection")
	_check(overlay.metadata.get("preserves_host",false),"Overlay does not preserve host")
	var missing_host: Dictionary = Alien.infection_overlay({}, {}, bounds)
	_check(missing_host.has("error") and missing_host.parts.is_empty(),"Bounds-only proxy was silently used")
	var core: RefCounted = Core.new()
	core.prepare()
	for id: String in ["infected_trees","infected_bushes","infected_fallen_logs"]:
		if core.definitions_by_id.has(id):
			_validate(core.generate(core.definitions_by_id[id],{"seed":24681,"quality":0}),id)
		else: failures.append("Missing infection catalog definition "+id)
	var damaged: Dictionary = Insect.generate({"display_name":"Web sheets"},{"seed":77,"damage":0.8,"quality":0})
	var pristine: Dictionary = Insect.generate({"display_name":"Web sheets"},{"seed":77,"damage":0.0,"quality":0})
	_check(_triangles(damaged)<_triangles(pristine),"Prepared web damage did not remove capture strands")
	var report: Dictionary = {"suite":"organic_environment","passed":failures.is_empty(),"failures":failures,"generated_forms":records.size(),"duration_ms":Time.get_ticks_msec()-start,"records":records,"coverage":["valid buffers","finite vertices/normals/UVs","clockwise winding","normal length","seed repeatability","cross-seed variation","LOD reduction","missing authored anatomy","host-attached infection","prepared damage","extreme high LOD at minimum size"]}
	report["quality_comparison"] = quality_comparison
	var source_hashes: Dictionary = {}
	for path: String in ["res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/InsectNestGenerator.gd","res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/AlienGrowthGenerator.gd","res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/OrganicGeometry.gd","res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/GeometryBuilder.gd","res://studio_sources/PredatorIsleEnvironmentGenerator/tests/OrganicTests.gd"]:
		source_hashes[path] = FileAccess.get_file_as_string(path).sha256_text()
	report["source_sha256"] = source_hashes
	DirAccess.make_dir_recursive_absolute("res://studio_sources/PredatorIsleEnvironmentGenerator/reports")
	var file: FileAccess = FileAccess.open("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/organic_tests.json",FileAccess.WRITE)
	if file: file.store_string(JSON.stringify(report,"\t"))
	print(JSON.stringify(report))
	quit(0 if failures.is_empty() else 1)

func _triangles(data: Dictionary) -> int:
	var count: int = 0
	for p: Dictionary in data.get("parts",[]): count += p.indices.size()/3
	return count

func _bounds(parts: Array) -> AABB:
	var bounds: AABB = AABB()
	var first: bool = true
	for p: Dictionary in parts:
		for v: Vector3 in p.vertices:
			if first:
				bounds = AABB(v,Vector3.ZERO)
				first = false
			else: bounds = bounds.expand(v)
	return bounds

func _check(condition: bool,message: String) -> void:
	if not condition: failures.append(message)

func _validate(data: Dictionary,label: String) -> void:
	if data.get("parts",[]).is_empty():
		failures.append(label+": no geometry "+str(data.get("error","")))
		return
	var count: int = 0
	for p: Dictionary in data.parts:
		var vertices: PackedVector3Array = p.vertices
		var normals: PackedVector3Array = p.normals
		var uvs: PackedVector2Array = p.uvs
		var indices: PackedInt32Array = p.indices
		_check(vertices.size()==normals.size() and vertices.size()==uvs.size(),label+": mismatched attribute lengths")
		_check(indices.size()%3==0,label+": index count")
		_check(not p.material.is_empty(),label+": no material region")
		for i in range(vertices.size()):
			if not vertices[i].is_finite() or not normals[i].is_finite() or not uvs[i].is_finite():
				failures.append(label+": nonfinite geometry")
				break
			if normals[i].length_squared()<0.8 or normals[i].length_squared()>1.2:
				failures.append(label+": invalid normal length")
				break
		for i in range(0,indices.size(),3):
			var ia: int = indices[i]
			var ib: int = indices[i+1]
			var ic: int = indices[i+2]
			if ia<0 or ib<0 or ic<0 or ia>=vertices.size() or ib>=vertices.size() or ic>=vertices.size():
				failures.append(label+": invalid index")
				break
			var face: Vector3 = (vertices[ic]-vertices[ia]).cross(vertices[ib]-vertices[ia])
			var edge_product: float = (vertices[ib]-vertices[ia]).length_squared()*(vertices[ic]-vertices[ia]).length_squared()
			# Degeneracy is scale-invariant: 1mm twig triangles are small, not invalid.
			if edge_product<1.0e-24 or face.length_squared()/maxf(edge_product,1.0e-30)<1.0e-10:
				failures.append(label+": degenerate triangle in "+str(p.name)+" at "+str(i)+" cross_squared="+str(face.length_squared())+" points="+str([vertices[ia],vertices[ib],vertices[ic]]))
				break
			if face.normalized().dot(normals[ia]+normals[ib]+normals[ic]) < -0.05:
				failures.append(label+": reversed normals/winding")
				break
		count += indices.size()/3
	_check(count<90000,label+": unbounded triangle count")

func _digest(value: Variant) -> String:
	var hashing: HashingContext = HashingContext.new()
	hashing.start(HashingContext.HASH_SHA256)
	hashing.update(var_to_bytes(value))
	return hashing.finish().hex_encode()
