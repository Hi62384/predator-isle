extends RefCounted
## CPU-only botanical mesh builder. No scene-tree or RenderingServer work.
## All index winding is clockwise from the intended outward normal (Godot).

static func part(label: String, material: Dictionary) -> Dictionary:
	return {"name":label,"vertices":PackedVector3Array(),"normals":PackedVector3Array(),"uvs":PackedVector2Array(),"indices":PackedInt32Array(),"material":material}

static func params(definition: Dictionary, dna: Dictionary) -> Dictionary:
	var p: Dictionary = definition.get("generation_parameters", {}).duplicate(true)
	if dna.get("params", {}) is Dictionary: p.merge(dna.get("params", {}), true)
	return p

static func bounded_params(p: Dictionary, ranges: Dictionary) -> Dictionary:
	## Only opted-in botanical controls are clamped. Other generator APIs are unchanged.
	for key in ranges:
		if not p.has(key): continue
		var spec: Vector3 = ranges[key]
		var value = p[key]
		p[key] = clampf(float(value), spec.x, spec.y) if (value is int or value is float) and is_finite(float(value)) else spec.z
	if p.has("canopy_dimensions"):
		var dimensions = p.canopy_dimensions
		if not dimensions is Array or dimensions.size() != 3:
			p.erase("canopy_dimensions")
		else:
			var safe: Array = []
			for value in dimensions:
				safe.append(clampf(float(value), .1, 100.0) if (value is int or value is float) and is_finite(float(value)) else 4.0)
			p.canopy_dimensions = safe
	return p

static func rng_for(dna: Dictionary, salt: int = 0) -> RandomNumberGenerator:
	var rng := RandomNumberGenerator.new()
	rng.seed = int(dna.get("seed", 1)) + salt
	return rng

static func quality(dna: Dictionary) -> int:
	return clampi(int(dna.get("quality", 1)), 0, 2)

static func label(definition: Dictionary) -> String:
	return (str(definition.get("display_name", "")) + " " + str(definition.get("prop_id", ""))).to_lower()

static func has_any(s: String, words: Array) -> bool:
	for word in words:
		if str(word) in s:
			return true
	return false

static func vertex(p: Dictionary, v: Vector3, n: Vector3, uv: Vector2) -> int:
	var i: int = p.vertices.size()
	p.vertices.append(v)
	p.normals.append(n.normalized())
	p.uvs.append(uv)
	return i

static func face(p: Dictionary, a: int, b: int, c: int) -> void:
	var va: Vector3 = p.vertices[a]
	var vb: Vector3 = p.vertices[b]
	var vc: Vector3 = p.vertices[c]
	var cr := (vb - va).cross(vc - va)
	if cr.length_squared() < 0.000000000001:
		return
	var normal: Vector3 = p.normals[a] + p.normals[b] + p.normals[c]
	if cr.dot(normal) > 0.0:
		p.indices.append_array(PackedInt32Array([a,c,b]))
	else:
		p.indices.append_array(PackedInt32Array([a,b,c]))

static func quad(p: Dictionary, a: int, b: int, c: int, d: int) -> void:
	face(p,a,b,c)
	face(p,a,c,d)

static func basis_y(direction: Vector3, roll: float = 0.0) -> Basis:
	var y := direction.normalized()
	if y.length_squared() < 0.5:
		y = Vector3.UP
	var reference := Vector3.FORWARD if absf(y.dot(Vector3.UP)) > 0.94 else Vector3.UP
	var x := reference.cross(y).normalized()
	var z := x.cross(y).normalized()
	return Basis(x,y,z).rotated(y, roll)

static func component(out: Array, id: String, position: Vector3, direction: Vector3, dimensions: Vector3, roll: float, material: Dictionary) -> void:
	out.append({"component_id":id,"transform":Transform3D(basis_y(direction,roll).scaled_local(dimensions),position),"material":material})

static func tube(p: Dictionary, points: PackedVector3Array, radii: PackedFloat32Array, sides: int, phase: float = 0.0, fluting: float = 0.04, caps: bool = true) -> void:
	if points.size() < 2:
		return
	sides = maxi(sides, 3)
	var start: int = p.vertices.size()
	var distances := PackedFloat32Array([0.0])
	for i in range(1, points.size()):
		distances.append(distances[i-1] + points[i].distance_to(points[i-1]))
	var last_x := Vector3.RIGHT
	for i in points.size():
		var tangent: Vector3 = points[mini(i+1,points.size()-1)] - points[maxi(0,i-1)]
		tangent = tangent.normalized()
		if tangent.length_squared() < 0.5:
			tangent = Vector3.UP
		var x := (last_x - tangent * tangent.dot(last_x)).normalized()
		if x.length_squared() < 0.5:
			x = basis_y(tangent).x
		var z := x.cross(tangent).normalized()
		last_x = x
		var slope: float = (radii[mini(i+1,radii.size()-1)]-radii[maxi(i-1,0)]) / maxf(points[mini(i+1,points.size()-1)].distance_to(points[maxi(0,i-1)]),0.001)
		for j in range(sides+1):
			var angle := TAU * float(j)/float(sides)
			var radial := x*cos(angle)+z*sin(angle)
			var ripple := 1.0 + fluting*(sin(angle*5.0+phase)+0.4*sin(angle*9.0-phase+float(i)*0.38))
			vertex(p,points[i]+radial*maxf(radii[i],0.0001)*ripple,(radial-tangent*slope).normalized(),Vector2(float(j)/float(sides),distances[i]))
	for i in range(points.size()-1):
		for j in sides:
			var a := start+i*(sides+1)+j
			quad(p,a,a+1,a+sides+2,a+sides+1)
	if caps:
		for end in [0,points.size()-1]:
			var normal: Vector3 = (points[0]-points[1]).normalized() if end == 0 else (points[-1]-points[-2]).normalized()
			var center := vertex(p,points[end],normal,Vector2(0.5,0.5))
			var base: int = p.vertices.size()
			for j in range(sides+1):
				var old: int = start+int(end)*(sides+1)+j
				vertex(p,p.vertices[old],normal,Vector2(0.5,0.5)+Vector2(cos(TAU*float(j)/sides),sin(TAU*float(j)/sides))*0.5)
			for j in sides:
				face(p,center,base+j,base+j+1)

static func curved_path(start: Vector3, direction: Vector3, length: float, bend: Vector3, segments: int, phase: float = 0.0) -> PackedVector3Array:
	var result := PackedVector3Array()
	for i in range(segments+1):
		var t := float(i)/float(segments)
		result.append(start+direction.normalized()*length*t+bend*t*t+Vector3(sin(t*4.4+phase)-sin(phase),0,sin(t*3.3-phase)+sin(phase))*length*0.035*sin(PI*t))
	return result

static func tapered_radii(radius: float, count: int, end_ratio: float = 0.06, power: float = 1.0) -> PackedFloat32Array:
	var result := PackedFloat32Array()
	for i in count:
		result.append(radius*lerpf(1.0,end_ratio,pow(float(i)/float(maxi(count-1,1)),power)))
	return result

static func radial_profile(p: Dictionary, center: Vector3, profile: Array, sides: int, phase: float, irregularity: float = 0.07, angular_extent: float = TAU) -> void:
	## Revolves an arbitrary biological radial/y profile; not a scaled primitive.
	var base: int = p.vertices.size()
	for row in profile.size():
		var rr: Vector2 = profile[row]
		var prev: Vector2 = profile[maxi(row-1,0)]
		var next: Vector2 = profile[mini(row+1,profile.size()-1)]
		var derivative := (next-prev).normalized()
		for j in range(sides+1):
			var theta := float(j)/float(sides)*angular_extent - angular_extent*0.5
			var wave := sin(theta*3.0+phase)*0.58+sin(theta*7.0-phase)*0.28+sin(theta*11.0+phase)*0.14
			var radius := rr.x*(1.0+wave*irregularity)
			var y := rr.y + irregularity*rr.x*0.32*sin(theta*4.0+phase)
			var radial := Vector3(cos(theta),0,sin(theta))
			var normal := radial*derivative.y-Vector3.UP*derivative.x
			vertex(p,center+radial*radius+Vector3.UP*y,normal,Vector2(float(j)/sides,float(row)/maxi(profile.size()-1,1)))
	for row in range(profile.size()-1):
		for j in sides:
			var a := base+row*(sides+1)+j
			quad(p,a,a+1,a+sides+2,a+sides+1)

static func ribbon(p: Dictionary, points: PackedVector3Array, widths: PackedFloat32Array, twist: float = 0.0) -> void:
	var base: int = p.vertices.size()
	for i in points.size():
		var t := float(i)/maxi(points.size()-1,1)
		var tangent := (points[mini(i+1,points.size()-1)]-points[maxi(i-1,0)]).normalized()
		var axis := basis_y(tangent,twist+t*0.9).x
		var normal := axis.cross(tangent).normalized()
		vertex(p,points[i]-axis*widths[i],normal,Vector2(0,t))
		vertex(p,points[i]+normal*widths[i]*0.17,normal,Vector2(0.5,t))
		vertex(p,points[i]+axis*widths[i],normal,Vector2(1,t))
	# One orientation for the complete strip. Per-triangle normal-based flipping
	# creates same-direction shared edges on short, twisted moss blades.
	var first: Vector3 = (p.vertices[base+3]-p.vertices[base]).cross(p.vertices[base+4]-p.vertices[base])
	var reverse: bool = first.dot(p.normals[base])>0.0
	var sums: Array[Vector3]=[]
	sums.resize(points.size()*3);sums.fill(Vector3.ZERO)
	for i in range(points.size()-1):
		for tri in [[i*3,(i+1)*3,(i+1)*3+1],[i*3,(i+1)*3+1,i*3+1],[i*3+1,(i+1)*3+1,(i+1)*3+2],[i*3+1,(i+1)*3+2,i*3+2]]:
			if reverse:tri=[tri[0],tri[2],tri[1]]
			var n: Vector3 = -(p.vertices[base+tri[1]]-p.vertices[base+tri[0]]).cross(p.vertices[base+tri[2]]-p.vertices[base+tri[0]])
			if n.length_squared()<.000000000001:continue
			for idx in tri:
				p.indices.append(base+idx)
				sums[idx]+=n
	for i in sums.size():
		if sums[i].length_squared()>.000000000001:p.normals[base+i]=sums[i].normalized()

static func clean_parts(parts: Array) -> Array:
	var out: Array = []
	for p in parts:
		if p.indices.size() > 0:
			out.append(p)
	return out

static func biological_material(color: Color, pattern: String = "bark", roughness: float = 0.88) -> Dictionary:
	return {"color":color,"roughness":roughness,"pattern":pattern,"scale":6.0}

static func oak_foliage_material(dna: Dictionary) -> Dictionary:
	# Atlas RGB already contains measured-looking mature green sRGB pigment.
	# White multipliers avoid double tinting, and export retains the same pixels.
	var weather := clampf(float(dna.get("weathering",0.0)),0.0,1.0)
	return {"color":Color.WHITE.lerp(Color(.94,.84,.62),weather*.5),"roughness":1.0,
		"double_sided":true,"alpha_scissor":.45,"pattern":"leaf","scale":1.0,
		"albedo_texture_path":"res://studio_sources/PredatorIsleEnvironmentGenerator/assets/hybrid_components/textures/oak_leaf_albedo.png",
		"normal_texture_path":"res://studio_sources/PredatorIsleEnvironmentGenerator/assets/hybrid_components/textures/oak_leaf_normal.png",
		"roughness_texture_path":"res://studio_sources/PredatorIsleEnvironmentGenerator/assets/hybrid_components/textures/oak_leaf_roughness.png",
		"normal_strength":.22}

static func maple_foliage_material(dna: Dictionary) -> Dictionary:
	var material := oak_foliage_material(dna)
	for key in ["albedo_texture_path","normal_texture_path","roughness_texture_path"]:
		material[key] = str(material[key]).replace("oak_leaf", "maple_leaf")
	return material

static func oak_spray_material(dna: Dictionary) -> Dictionary:
	var material := oak_foliage_material(dna)
	for key in ["albedo_texture_path","normal_texture_path","roughness_texture_path"]:
		material[key] = str(material[key]).replace("oak_leaf", "oak_spray")
	material["alpha_scissor"] = .38
	return material

static func branch_spray_material(species: String, dna: Dictionary) -> Dictionary:
	var material := oak_spray_material(dna)
	for key in ["albedo_texture_path","normal_texture_path","roughness_texture_path"]:
		material[key] = str(material[key]).replace("oak_spray",species+"_spray")
	return material

static func oak_bark_material(dna: Dictionary) -> Dictionary:
	return {"color":Color(.92,.91,.89),"roughness":1.0,"double_sided":false,"pattern":"bark","atlas":false,"scale":1.65,
		"albedo_texture_path":"res://studio_sources/PredatorIsleEnvironmentGenerator/assets/hybrid_components/textures/oak_bark_albedo.png",
		"normal_texture_path":"res://studio_sources/PredatorIsleEnvironmentGenerator/assets/hybrid_components/textures/oak_bark_normal.png",
		"roughness_texture_path":"res://studio_sources/PredatorIsleEnvironmentGenerator/assets/hybrid_components/textures/oak_bark_roughness.png",
		"normal_strength":.55}

static func attached_leaf(wood: Dictionary, out: Array, id: String, anchor: Vector3, direction: Vector3, dimensions: Vector3, roll: float, material: Dictionary, petiole_routes: Variant = null) -> void:
	# The blade starts beyond an explicit short petiole, rather than being pasted
	# onto a large limb. A woody graph owner may collect the path instead of tubes.
	var d := direction.normalized()
	var length := dimensions.y * (.075 if id == "leaf_oak" else .12)
	var root := anchor - d * length * .12
	var middle := anchor + d * length * .45 + Vector3.UP * length * .12
	var end := anchor + d * length
	var points := PackedVector3Array([root,middle,end + d * dimensions.y * .045])
	var radius := maxf(dimensions.y * .006, .00035)
	var radii := PackedFloat32Array([radius,radius*.8,radius*.55])
	if petiole_routes is Array:
		petiole_routes.append({"points":points,"radii":radii,"petiole":true})
	else:
		tube(wood,points,radii,3,0,0,false)
	component(out,id,end,d,dimensions,roll,material)

static func foliage_material(dna: Dictionary, tint: Color = Color(0.18,0.36,0.085)) -> Dictionary:
	var weather := clampf(float(dna.get("weathering",0.0)),0.0,1.0)
	return {"color":tint.lerp(Color(0.41,0.29,0.10),weather*0.75),"roughness":0.8,"double_sided":true,"pattern":"leaf","scale":3.0}

static func foliage_palette(material: Dictionary) -> Array:
	var result: Array = []
	var base: Color = material.get("color",Color(.18,.36,.085))
	var tints := [Color(.90,.94,.87),Color(1,1,1),Color(1.10,1.06,.92)]
	# Full-color atlases use near-white scalar factors. The older >1 palette
	# would produce invalid glTF baseColorFactor values and brighten pigment.
	if not str(material.get("albedo_texture_path","")).is_empty():
		tints = [Color(.90,.94,.90),Color(1,1,1),Color(1,.985,.94)]
	for tint in tints:
		var variant := material.duplicate(true)
		variant.color = base*tint
		result.append(variant)
	return result


static func branch_tube(p: Dictionary, points: PackedVector3Array, radii: PackedFloat32Array, trunk_radius: float, q: int, phase: float = 0.0, fluting: float = .04, side_bias: int = 0) -> void:
	## Spend sides on the trunk/scaffold silhouette, not sub-pixel terminal twigs.
	## Retained bends are selected by chord error; leaf anchors keep their original path.
	var ratio := radii[0] / maxf(trunk_radius, .0001)
	var sides := 3 + q
	if ratio > .12: sides += 1
	if ratio > .35: sides += 2
	sides = maxi(3, sides + side_bias)
	var tolerance := maxf(.00001, radii[0] * float([.24, .17, .12][q]))
	var keep: Array[int] = [0]
	_select_bends(points, 0, points.size() - 1, tolerance, keep)
	keep.append(points.size() - 1)
	keep.sort()
	var reduced := PackedVector3Array()
	var reduced_radii := PackedFloat32Array()
	for i in keep:
		reduced.append(points[i])
		reduced_radii.append(radii[i])
	tube(p, reduced, reduced_radii, sides, phase, fluting)

static func _select_bends(points: PackedVector3Array, first: int, last: int, tolerance: float, keep: Array[int]) -> void:
	if last - first < 2: return
	var chord := points[last] - points[first]
	var length_squared := chord.length_squared()
	var maximum := tolerance * tolerance
	var selected := -1
	for i in range(first + 1, last):
		var t := clampf((points[i] - points[first]).dot(chord) / maxf(length_squared, .00000001), 0, 1)
		var error := points[i].distance_squared_to(points[first] + chord * t)
		if error > maximum:
			maximum = error
			selected = i
	if selected < 0: return
	keep.append(selected)
	_select_bends(points, first, selected, tolerance, keep)
	_select_bends(points, selected, last, tolerance, keep)

static func compact_foliage(instances: Array, leaf_budget: int = 1000000) -> Dictionary:
	## Bundled blade templates only. The oak blade retains midrib tessellation so
	## its actual surface stays cambered and twisted rather than a folded flat card.
	## Resolve assignment/hash before optimizing: arbitrary user assets stay components.
	var registry = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/assets/PremadeAssetRegistry.gd").new()
	var hashes := {
		"leaf_mangrove_spray":"81b390244b66621f5fb131c7dfd47a7f8c5793e45b11d77069d7601624dc9b17",
		"leaf_acacia_spray":"1be8e5868633f91be09de2fca4f7dd9866343014d094679adedd1b4bf93a4430",
		"leaf_willow_spray":"4b63a88ca163335970c38284723c2cadaa7618e4a1af192662f1634564451968",
		"leaf_beech_spray":"8a18bbce8a8989a7a9bb0b60b9b434c4e9a4e32131c1fb84bdcbd3ddd5df4d74",
		"leaf_birch_spray":"28b7e36d543189f5617bd90533a9935726c8264f20cdb1ce2fcae418354b4ad5",
		"leaf_maple_spray":"9fe01a2f815b3b90e011765fcd444d6871b763c56daa813e929682533e0e4db7",
		"leaf_needle_cluster":"b572a5b9e3504a4f93d0ff63ec236e0af86ba51d44759c560803636c7391e0e9",
		"leaf_oak_spray":"0037fc654546ca41df9eb5b175aa5a1a751302ba2a04eb51e45e4fabeb9bcbed",
		"leaf_maple":"4e875cff0ff556412499cc748b0315b6cf59d6951151ee57235fc0ca79259c43",
		"leaf_oak":"54509d7a839a910400afca721c66bfa3f20e9a06c3358905c6fa5fec67892d77",
		"leaf_lobed":"78f2c80a699df73d5fc872da6e62597b440c9712f73f4c0b7b87932d20e2e788",
		"leaf_ovate":"cb0c64d86ff959b394d006df7c839add4ead0fdc29e696f653cf277ee9044ffe",
		"leaf_lance":"0fa396dbf77223e1a1ae78ff6ab20b595db792727297f40e0c5a690e89e50fee",
		"petal":"1fe0e111c593d92e7d5f3a3c67873e4d0b2af355368ad9b92c8426263a176663"}
	var templates: Dictionary = {}
	var groups: Dictionary = {}
	var remaining: Array = []
	var compiled := 0
	var leaf_count := 0
	for instance in instances:
		if hashes.has(str(instance.component_id)): leaf_count += 1
	var seen := 0
	var retained := 0
	for instance in instances:
		var id: String = instance.component_id
		if not hashes.has(id): remaining.append(instance); continue
		# Evenly sample ordered terminal shoots; never truncate one side of the crown.
		seen += 1
		if leaf_count > leaf_budget and int(float(seen) * leaf_budget / leaf_count) == int(float(seen - 1) * leaf_budget / leaf_count): continue
		retained += 1
		if not templates.has(id):
			var path: String = registry.component_path(id)
			var original := "res://studio_sources/PredatorIsleEnvironmentGenerator/assets/hybrid_components/" + id + ".obj"
			# Exported PCKs retain imported meshes but can omit their original OBJ bytes.
			# The byte-identical text companion is only a parser source for bundled assets;
			# never substitute it for a user assignment or a modified original.
			var source_path := path
			if path == original and not FileAccess.file_exists(original): source_path = original + ".txt"
			templates[id] = _leaf_perimeter_template(source_path, (id.ends_with("_spray") or id in ["leaf_oak","leaf_maple","leaf_needle_cluster"])) if path == original and FileAccess.file_exists(source_path) and FileAccess.get_sha256(source_path) == hashes[id] else {}
		var template: Dictionary = templates[id]
		if template.is_empty(): remaining.append(instance); continue
		var material: Dictionary = instance.material
		var group_key := str(material)
		if not groups.has(group_key): groups[group_key] = part("silhouette_foliage_" + str(groups.size()), material)
		var target: Dictionary = groups[group_key]
		var transform: Transform3D = instance.transform
		var normal_basis := transform.basis.inverse().transposed()
		var offset: int = target.vertices.size()
		var atlas_variant := compiled % 4
		for i in template.vertices.size():
			target.vertices.append(transform * template.vertices[i])
			target.normals.append((normal_basis * template.normals[i]).normalized())
			var uv: Vector2 = template.uvs[i]
			if id in ["leaf_oak","leaf_maple"]: uv += Vector2(float(atlas_variant % 2),float(atlas_variant / 2)) * .5
			if id.ends_with("_spray"):
				var variant: int = (compiled + i / 6) % 4
				uv += Vector2(float(variant % 2),float(variant / 2)) * .5
			target.uvs.append(uv)
		for index in template.indices: target.indices.append(index + offset)
		compiled += 1
	return {"parts":groups.values(), "components":remaining, "compiled_instances":compiled, "retained_instances":compiled + remaining.size(), "omitted_instances":leaf_count - retained}

static func _leaf_perimeter_template(path: String, retain_camber: bool = false) -> Dictionary:
	var source_vertices := PackedVector3Array()
	var source_uvs := PackedVector2Array()
	var source_faces: Array[PackedInt32Array] = []
	for line in FileAccess.get_file_as_string(path).split("\n"):
		var fields := line.split(" ", false)
		if fields.is_empty(): continue
		if fields[0] == "v": source_vertices.append(Vector3(float(fields[1]), float(fields[2]), float(fields[3])))
		elif fields[0] == "vt": source_uvs.append(Vector2(float(fields[1]), 1.0 - float(fields[2])))
		elif fields[0] == "f":
			source_faces.append(PackedInt32Array([int(fields[1].get_slice("/",0))-1,int(fields[2].get_slice("/",0))-1,int(fields[3].get_slice("/",0))-1]))
	var source_normals := PackedVector3Array()
	source_normals.resize(source_vertices.size())
	for f in source_faces:
		var n := (source_vertices[f[1]]-source_vertices[f[0]]).cross(source_vertices[f[2]]-source_vertices[f[0]]).normalized()
		for i in f: source_normals[i] += n
	var out := part("template", {})
	if retain_camber:
		for i in source_vertices.size(): vertex(out,source_vertices[i],source_normals[i],source_uvs[i])
		for f in source_faces: face(out,f[0],f[1],f[2])
		return out
	for row in source_vertices.size()/3:
		for side in [0,2]:
			var i: int = row*3 + side
			vertex(out, source_vertices[i], source_normals[i], source_uvs[i])
	for row in source_vertices.size()/3-1:
		var i: int = row*2
		quad(out, i, i+2, i+3, i+1)
	return out
