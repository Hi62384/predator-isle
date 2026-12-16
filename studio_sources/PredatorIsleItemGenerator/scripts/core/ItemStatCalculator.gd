extends RefCounted
const NativeMetrics = preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/NativeItemMetrics.gd")
const Materials = preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd")
## Simplified balancing model, not physical certification or firearm engineering.
static func calculate(bp: Dictionary, cfg: Dictionary, root: Node3D) -> Dictionary:
	var materials: Dictionary = cfg.get("materials", {})
	var strength = 0.0
	var toughness = 0.0
	var insulation = 0.0
	var corrosion = 0.0
	var density = 0.0
	var n = 0
	for id in materials.values():
		var material: Dictionary = Materials.get_definition(str(id))
		strength += float(material.get("strength", 0.5))
		toughness += float(material.get("toughness", 0.5))
		insulation += float(material.get("insulation", 0.3))
		corrosion += float(material.get("corrosion_resistance", 0.5))
		density += float(material.get("density", 1200.0))
		n += 1
	if n == 0: n = 1; strength = 0.65; toughness = 0.65; density = 1600.0
	strength /= n; toughness /= n; insulation /= n; corrosion /= n; density /= n
	# Definitions may use either normalized or 0..100 balancing scales.
	if strength > 1.0: strength /= 100.0
	if toughness > 1.0: toughness /= 100.0
	if insulation > 1.0: insulation /= 100.0
	if corrosion > 1.0: corrosion /= 100.0
	var active_model: Dictionary = {}
	if cfg.get("active_component_materials") is Array:
		active_model = _active_properties(cfg.active_component_materials,str(cfg.get("public_family_id","")))
		strength = active_model.strength; toughness = active_model.toughness
		insulation = active_model.insulation; corrosion = active_model.corrosion; density = active_model.density
	var bounds = bounds_of(root)
	var size: Vector3 = bounds.size
	var volumes = _component_volumes(root, density)
	var mass: float = float(volumes.mass)
	if mass <= 0.0001: mass = size.x*size.y*size.z*density*0.12
	var profile: Dictionary = bp.stat_profile if bp.get("stat_profile") is Dictionary else {}
	if str(bp.get("method","")) == "premade" and profile.has("nominal_game_mass_kg"):
		mass = float(profile.nominal_game_mass_kg)
		if str(bp.get("family",""))=="consumable":mass*=int(cfg.get("parameters",{}).get("quantity",1))
	var params: Dictionary = cfg.get("parameters", {})
	var quality: float = float(cfg.get("quality", 0.8))
	var condition: float = float(cfg.get("condition", 0.9))
	var reach: float = maxf(size.x, maxf(size.y,size.z))
	var durability: float = clampf((strength*0.35+toughness*0.65)*(0.55+quality*0.45)*condition*100.0,0.0,100.0)
	var handling: float = 100.0/(1.0+mass*0.16+reach*0.12)
	var output: Dictionary = {"mass_kg":snappedf(mass,0.001),"durability":snappedf(durability,0.1),"handling":snappedf(handling,0.1),"condition_percent":condition*100.0,"quality_percent":quality*100.0,"bounds_m":[size.x,size.y,size.z],"model":"gameplay_relative_v1", "certified_protection":false}
	if float(volumes.mass)>0.000001:
		var center:Vector3=volumes.moment/float(volumes.mass)
		output.center_of_mass_m=[snappedf(center.x,.0001),snappedf(center.y,.0001),snappedf(center.z,.0001)]
		output.center_of_mass_basis="Triangle-volume centroid estimate; shell/explicit-volume components use mesh bounds centers. Transforms and material density included; fixed nominal total masses do not imply measured distribution."
		output.balance_offset_from_bounds_center_m=snappedf(center.distance_to(bounds.get_center()),.0001)
	if profile.has("mass_note"): output.mass_note = profile.mass_note
	var family = str(bp.get("family", ""))
	if profile.get("family", "") == "electronics":
		output.energy_role = str(profile.get("energy_role","consumer"))
		if profile.has("power_watts"): output.power_watts = float(profile.power_watts)
		if profile.has("battery_wh"): output.battery_wh = float(profile.battery_wh)*condition
		if output.energy_role=="consumer" and output.has("battery_wh") and float(output.get("power_watts",0))>0:
			output.operating_hours = snappedf(output.battery_wh/output.power_watts,0.1)
		if profile.has("effective_range_class"):output.effective_range_class = str(profile.effective_range_class)
		output.stat_note = str(profile.get("energy_note","Configurable fictional device balance, not electrical performance certification."))
	elif family == "armor":
		var coverage: float = float(params.get("coverage", 0.85))
		if coverage>1.0: coverage/=100.0
		output.coverage_percent = clampf(coverage*100.0,0.0,100.0)
		output.protection_rating = snappedf(durability*coverage,0.1)
		output.mobility = snappedf(100.0/(1.0+mass*0.025),0.1)
		output.insulation_rating = snappedf(insulation*100.0,0.1)
		output.exposure_note = "Protection is a configurable gameplay rating, not universal radiation, chemical, diving or biological safety."
	elif family == "storage" or family == "vessel":
		output.capacity_litres = snappedf(float(root.get_meta("capacity_litres",size.x*size.y*size.z*650.0)),0.1)
		output.carry_rating = snappedf(maxf(0.1,(strength+toughness)*10.0),0.1)
	elif family == "trap":
		var enclosed_capacity=float(root.get_meta("capacity_litres",0.0))
		if enclosed_capacity>0.0:
			output.capacity_litres=snappedf(enclosed_capacity,0.1)
			output.capacity_basis=str(root.get_meta("capacity_basis","Approximate exterior game-prop enclosure volume."))
		output.stat_note="Nonfunctional visual game prop; no capture effectiveness or real-world safety rating."
	elif family in ["handmade_firearm", "manufactured_firearm"]:
		output.reliability_rating = snappedf((40.0+quality*60.0)*condition,0.1)
		output.balance_class = "compact" if reach<0.5 else "long"
		output.stat_note = "Fictional balancing data only; no ballistic, pressure or operating-mechanism simulation."
	else:
		output.reach_m = snappedf(reach,0.01)
		output.task_effectiveness = snappedf((strength*0.6+toughness*0.4)*handling*(0.5+quality*0.5),0.1)
		output.stamina_cost = snappedf(2.0+mass*1.8+reach*1.5,0.1)
	if not active_model.is_empty():
		output.model = "component_role_gameplay_v2"
		output.constructible = active_model.constructible
		output.material_viable = active_model.viable
		output.material_effective = active_model.effective
		output.component_assessments = active_model.assessments
		output.stat_weighting = active_model.weights
		output.material_effectiveness_multiplier = snappedf(active_model.effectiveness,0.001)
		if output.has("task_effectiveness"):output.task_effectiveness = snappedf(output.task_effectiveness*active_model.effectiveness,0.1)
		output.mass_basis = "Mixed: explicit component material-volume estimates where supplied; otherwise signed-triangle volume or thin-shell area estimate. Not measured physical mass."
		output.mass_sources = {"explicit_volume_components":volumes.get("explicit",0),"triangle_volume_components":volumes.get("triangle",0),"shell_area_components":volumes.get("shell",0)}
		output.stat_note = str(output.get("stat_note",""))+" Role-weighted gameplay approximation using enabled components only; weights are not engineering certification. Center of mass is an approximate game-asset estimate, not a measured physical value."
	output.corrosion_resistance = snappedf(corrosion*100.0,0.1)
	return output

static func _active_properties(entries:Array,family:String)->Dictionary:
	var result={"strength":0.0,"toughness":0.0,"insulation":0.0,"corrosion":0.0,"density":0.0,"effectiveness":0.0,"constructible":true,"viable":true,"effective":true,"assessments":[],"weights":{}}
	var total=0.0
	for entry in entries:
		if not entry is Dictionary:continue
		var id=str(entry.get("id","component"));var role=str(entry.get("role",id));var material_id=str(entry.get("material_id",""))
		var definition=Materials.get_definition(material_id)
		var weight=1.0
		if role in ["blade","head","point","striking_head","working_head"]:weight=4.0
		elif role in ["body","shaft","handle","frame","plate","shell","underlayer"]:weight=3.0
		elif role in ["connection","fittings","backing","lining"]:weight=2.0
		var check_role="head" if role=="point" else "wrap" if role in ["grip_wrap","wrap"] else "strap" if role=="straps" else role
		var assessment=Materials.compatibility(material_id,check_role,family)
		var factor=1.0 if assessment.effective else .35 if assessment.viable else .12
		if not assessment.constructible:factor=0.0
		result.constructible=result.constructible and assessment.constructible
		result.viable=result.viable and assessment.viable
		result.effective=result.effective and assessment.effective
		for key in ["strength","toughness","insulation"]:result[key]+=_normalized_property(definition.get(key,.5))*weight
		result.corrosion+=_normalized_property(definition.get("corrosion_resistance",.5))*weight
		result.density+=maxf(0,float(definition.get("density_kg_m3",definition.get("density",1200))))*weight
		result.effectiveness+=factor*weight;total+=weight
		result.weights[id]=weight
		result.assessments.append({"component_id":id,"role":role,"material_id":material_id,"constructible":assessment.constructible,"viable":assessment.viable,"effective":assessment.effective,"warnings":assessment.warnings})
	if total>0:
		for key in ["strength","toughness","insulation","corrosion","density","effectiveness"]:result[key]/=total
		for id in result.weights:result.weights[id]/=total
	else:
		result.constructible=false;result.viable=false;result.effective=false;result.density=1200.0
	return result

static func _normalized_property(value:Variant)->float:
	var number=float(value)
	if number>1:number/=100.0
	return clampf(number,0,1)

static func _component_volumes(node: Node, fallback_density: float, parent_scale: float=1.0, parent_transform:Transform3D=Transform3D.IDENTITY) -> Dictionary:
	if bool(node.get_meta("preview_only",false)): return {"mass":0.0,"moment":Vector3.ZERO,"explicit":0,"triangle":0,"shell":0}
	var scale_factor: float = parent_scale * (absf(node.transform.basis.determinant()) if node is Node3D else 1.0)
	var transform:Transform3D=parent_transform*(node.transform if node is Node3D else Transform3D.IDENTITY)
	var moment:=Vector3.ZERO
	var mass = 0.0
	var explicit=0;var triangle=0;var shell=0
	if node is MeshInstance3D and node.mesh:
		var density = fallback_density
		if node.has_meta("material_id"):
			density = float(Materials.get_definition(str(node.get_meta("material_id"))).get("density",fallback_density))
		var centroid:Vector3=node.mesh.get_aabb().get_center()
		var volume = float(node.get_meta("volume_m3",0.0))
		if volume>0:explicit+=1
		if volume <= 0.0:
			# Local closed triangle soup signed volume. Thin sheets fall back to shell area estimate.
			var signed_volume = 0.0
			var centroid_sum:=Vector3.ZERO
			var area = 0.0
			for s in node.mesh.get_surface_count():
				var a = node.mesh.surface_get_arrays(s)
				var vertices: PackedVector3Array = a[Mesh.ARRAY_VERTEX]
				var indices = a[Mesh.ARRAY_INDEX]
				var count = indices.size() if indices != null and indices.size()>0 else vertices.size()
				for i in range(0,count-2,3):
					var p: Vector3 = vertices[indices[i] if indices != null and indices.size()>0 else i]
					var q: Vector3 = vertices[indices[i+1] if indices != null and indices.size()>0 else i+1]
					var r: Vector3 = vertices[indices[i+2] if indices != null and indices.size()>0 else i+2]
					var tetra_volume:float=p.dot(q.cross(r))/6.0
					signed_volume += tetra_volume
					centroid_sum += (p+q+r)*(.25*tetra_volume)
					area += (q-p).cross(r-p).length()*0.5
			volume = absf(signed_volume)
			if volume < area*0.0002: volume = area*0.001;shell+=1
			else:
				triangle+=1
				if absf(signed_volume)>1e-12:centroid=centroid_sum/signed_volume
		if not node.mesh.get_aabb().grow(.0001).has_point(centroid):centroid=node.mesh.get_aabb().get_center()
		mass = volume*density*scale_factor
		moment=(transform*centroid)*mass
	for child in node.get_children():
		var child_mass=_component_volumes(child,fallback_density,scale_factor,transform);mass+=float(child_mass.mass);moment+=child_mass.moment;explicit+=int(child_mass.explicit);triangle+=int(child_mass.triangle);shell+=int(child_mass.shell)
	return {"mass":mass,"moment":moment,"explicit":explicit,"triangle":triangle,"shell":shell}

static func bounds_of(root: Node3D) -> AABB:
	if NativeMetrics.instance != null: return NativeMetrics.instance.ModelBounds(root)
	var state = {"found":false,"bounds":AABB()}
	_bounds(root,Transform3D.IDENTITY,state)
	return state.bounds

static func _bounds(node: Node, transform: Transform3D, state: Dictionary) -> void:
	if bool(node.get_meta("preview_only",false)): return
	if node is Node3D: transform = transform*node.transform
	if node is MeshInstance3D and node.mesh:
		var box: AABB = transform*node.mesh.get_aabb()
		state.bounds = state.bounds.merge(box) if state.found else box
		state.found = true
	for child in node.get_children(): _bounds(child,transform,state)
