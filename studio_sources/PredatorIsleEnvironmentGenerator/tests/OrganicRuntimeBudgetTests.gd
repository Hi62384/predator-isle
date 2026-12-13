extends SceneTree
## Fresh CPU builds, not cache hits. Per-family budgets preserve real mesh LODs.
const Alien = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/AlienGrowthGenerator.gd")
const O = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/OrganicGeometry.gd")
const Insect = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/InsectNestGenerator.gd")
var failures: Array[String] = []
var records: Array = []

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	for specimen: Array in [[Alien,"Sponge-like organic tissue",{}],[Alien,"Alien biomass masses",{}],[Alien,"Incubation structures",{}],[Alien,"Membrane walls",{}],[Insect,"Cocoon clusters",{"count":12}],[Insect,"Giant termite mounds",{}]]:
		var previous: int = 0
		for quality in range(3):
			var started: int = Time.get_ticks_usec()
			var payload: Dictionary = specimen[0].generate({"display_name":specimen[1]},{"seed":785237,"quality":quality,"params":specimen[2]})
			var ms: float = float(Time.get_ticks_usec()-started)/1000.0
			var triangles: int = 0
			var vertices: int = 0
			for p: Dictionary in payload.parts:
				triangles += p.indices.size()/3
				vertices += p.vertices.size()
				_check(not p.has("_organic_quality") and not p.has("_prepared_normals"),specimen[1]+": internal assembly flags leaked")
			_check(triangles>previous,specimen[1]+": actual LOD geometry did not increase")
			_check(triangles<([12000,22000,33000][quality]),specimen[1]+": per-prop organic triangle budget exceeded")
			if specimen[1]=="Sponge-like organic tissue":
				_check(triangles<[5000,10000,18000][quality],"Sponge cube-contour triangle budget")
				_check(vertices<float(triangles)*1.05,"Sponge does not reuse volume-edge vertices")
				_check(_bounds(payload.parts).size.z>1.2,"Sponge collapsed to a flat perforated surface")
				_check(ms<1000.0,"Sponge fresh raw generation exceeded one second on this test machine")
				_audit_volume(payload.parts,quality)
			records.append({"name":specimen[1],"quality":quality,"triangles":triangles,"vertices":vertices,"raw_generation_ms":ms})
			previous=triangles
	# Independent seeds exercise ambiguous face configurations at every LOD.
	for seed_value: int in [-17,24681,785122,963173]:
		for quality in range(3):
			var payload: Dictionary = Alien.generate({"display_name":"Sponge-like organic tissue"},{"seed":seed_value,"quality":quality})
			_audit_volume(payload.parts,quality)
	_field_parity()
	# Valid UI-style extremes, with bounded loops even at maximum cluster count.
	for specimen: Array in [[Alien,"Incubation structures"],[Insect,"Cocoon clusters"]]:
		var payload: Dictionary = specimen[0].generate({"display_name":specimen[1]},{"seed":-17,"quality":2,"detail":1.0,"variation":1.0,"damage":0.9,"size":0.05,"params":{"count":12,"height":6.0}})
		var triangles: int = 0
		for p: Dictionary in payload.parts: triangles += p.indices.size()/3
		_check(triangles<50000,specimen[1]+": maximum-parameter triangle bound exceeded")
		records.append({"name":specimen[1],"stress":true,"triangles":triangles})
	var report: Dictionary = {"passed":failures.is_empty(),"suite":"organic_runtime_budgets","records":records,"failures":failures,"note":"Fresh generation only; times are this guarded two-CPU-affinity machine, not a universal average-PC guarantee."}
	report["coverage"]=["15 sponge seed/LOD manifold and oriented-edge cases","1000 culled vs uncached scalar-field samples","real geometry LODs","triangle budgets","indexed volume vertices","maximum supported organic counts","fresh raw CPU timing"]
	var hashes: Dictionary = {}
	for path: String in ["res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/OrganicGeometry.gd","res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/AlienGrowthGenerator.gd","res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/InsectNestGenerator.gd","res://studio_sources/PredatorIsleEnvironmentGenerator/tests/OrganicRuntimeBudgetTests.gd"]: hashes[path]=FileAccess.get_file_as_string(path).sha256_text()
	report["source_sha256"]=hashes
	var f: FileAccess = FileAccess.open("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/organic_runtime_budgets.json",FileAccess.WRITE)
	if f: f.store_string(JSON.stringify(report,"\t"))
	print(JSON.stringify(report))
	quit(0 if failures.is_empty() else 1)

func _bounds(parts: Array) -> AABB:
	var bounds: AABB
	var first: bool = true
	for p: Dictionary in parts:
		for v: Vector3 in p.vertices:
			if first: bounds=AABB(v,Vector3.ZERO);first=false
			else: bounds=bounds.expand(v)
	return bounds

func _audit_volume(parts: Array,quality: int) -> void:
	var positions: Dictionary = {}
	var edges: Dictionary = {}
	var directions: Dictionary = {}
	for part: Dictionary in parts:
		var mapping: PackedInt32Array = PackedInt32Array()
		for point: Vector3 in part.vertices:
			var key: Vector3 = point.snapped(Vector3.ONE*0.000001)
			if not positions.has(key): positions[key]=positions.size()
			mapping.append(positions[key])
		for i in range(0,part.indices.size(),3):
			for pair: Vector2i in [Vector2i(0,1),Vector2i(1,2),Vector2i(2,0)]:
				var a: int = mapping[part.indices[i+pair.x]]
				var b: int = mapping[part.indices[i+pair.y]]
				if a==b: continue
				var key: Vector2i = Vector2i(mini(a,b),maxi(a,b))
				edges[key]=int(edges.get(key,0))+1
				directions[key]=int(directions.get(key,0))+(1 if a<b else -1)
	var boundary_edges: int = 0
	var nonmanifold_edges: int = 0
	for count: int in edges.values():
		if count==1: boundary_edges+=1
		elif count!=2: nonmanifold_edges+=1
	_check(boundary_edges==0,"Sponge LOD"+str(quality)+": open contour edges="+str(boundary_edges))
	_check(nonmanifold_edges==0,"Sponge LOD"+str(quality)+": nonmanifold contour edges="+str(nonmanifold_edges))
	var reversed: int = 0
	for direction: int in directions.values():
		if direction!=0: reversed+=1
	_check(reversed==0,"Sponge LOD"+str(quality)+": inconsistently oriented contour edges="+str(reversed))

func _check(condition: bool,message: String) -> void:
	if not condition: failures.append(message)

func _field_parity() -> void:
	var ctx: Dictionary = O.context({}, {"seed":785237})
	var random: RandomNumberGenerator = ctx.rng
	var pores: PackedVector4Array = PackedVector4Array()
	var starts: PackedVector4Array = PackedVector4Array()
	var deltas: PackedVector4Array = PackedVector4Array()
	var lower: PackedVector3Array = PackedVector3Array()
	var upper: PackedVector3Array = PackedVector3Array()
	for i in range(24):
		var center: Vector3 = Vector3(random.randf_range(-1,1),random.randf_range(0,1.8),random.randf_range(-1,1))
		pores.append(Vector4(center.x,center.y,center.z,random.randf_range(0.1,0.33)))
		if i>0:
			var previous: Vector4 = pores[i-1]
			var a: Vector3 = Vector3(previous.x,previous.y,previous.z)
			var delta: Vector3 = center-a
			starts.append(Vector4(a.x,a.y,a.z,0.1))
			deltas.append(Vector4(delta.x,delta.y,delta.z,1.0/maxf(delta.length_squared(),0.0001)))
			lower.append(a.min(center)-Vector3.ONE*0.1)
			upper.append(a.max(center)+Vector3.ONE*0.1)
	for i in range(1000):
		var point: Vector3 = Vector3(random.randf_range(-1.3,1.3),random.randf_range(-0.08,1.96),random.randf_range(-1.1,1.13))
		var outer: float = O._sponge_outer(point,ctx)
		var distance: float = 20.0
		for pore: Vector4 in pores: distance=minf(distance,point.distance_to(Vector3(pore.x,pore.y,pore.z))-pore.w)
		for j in range(starts.size()):
			var a: Vector3 = Vector3(starts[j].x,starts[j].y,starts[j].z)
			var delta: Vector3 = Vector3(deltas[j].x,deltas[j].y,deltas[j].z)
			var t: float = clampf((point-a).dot(delta)*deltas[j].w,0.0,1.0)
			distance=minf(distance,point.distance_to(a+delta*t)-starts[j].w)
		var expected: float = outer if outer>0.20 else -O._smooth_min(-outer,distance,0.045)
		var optimized: float = O._sponge_field(point,ctx,pores,starts,deltas,lower,upper)
		if absf(expected-optimized)>1.0e-6:
			failures.append("Culled SDF changed scalar field at "+str(point))
			break
