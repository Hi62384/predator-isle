extends RefCounted
const Banana = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/BananaGeometry.gd")
## Architecture defaults, not taxonomic simulation. A private RNG chooses one
## coherent growth habit per seed BEFORE any LOD-dependent sampling occurs.
## Old catalog trees carried identical placeholders; replace those with profiles,
## preserve variant flags, then apply explicit user DNA controls last.
static func apply(definition: Dictionary, dna: Dictionary) -> Dictionary:
	var source: Dictionary = definition.get("generation_parameters",{}).duplicate(true)
	var overrides: Dictionary = dna.get("params",{}) if dna.get("params",{}) is Dictionary else {}
	var name: String = str(overrides.species).to_lower() if overrides.has("species") else (str(source.get("species",""))+" "+str(definition.get("display_name",""))).to_lower()
	# Banana is a herb clump routed to BananaGeometry, not a woody palm.
	# Its actual generator owns seed jitter; displayed defaults must not apply
	# a second unrelated woody age/height distribution.
	if "banana" in name:
		source.merge(Banana.default_parameters(),true)
		source.merge({"species_key":"banana","seeded_growth_class":"herb_clump","species_profile_version":"banana-herb-display-1"},true)
		source.merge(overrides,true)
		return source
	var species := _species(name,str(source.get("growth_form","")))
	var p: Dictionary = _base(species)
	var rng := RandomNumberGenerator.new()
	rng.seed = int(dna.get("seed",785122)) ^ 0x4F31A2
	var roll := rng.randf()
	var stage := "young" if roll < .22 else ("old_large" if roll > .78 else "mature")
	if float(dna.get("variation",.55)) <= .001: stage = "mature"
	if "young" in name or "sapling" in name or "dwarf" in name: stage = "young"
	if "ancient" in name or "giant" in name: stage = "old_large"
	if overrides.has("age") and (overrides.age is int or overrides.age is float) and is_finite(float(overrides.age)):
		var age := float(overrides.age)
		stage = "young" if age < .38 else ("old_large" if age > .84 else "mature")
	var requested := str(overrides.get("growth_stage","auto"))
	if requested in ["young","mature","old_large"]: stage = requested
	var height_scale := .55 if stage == "young" else (1.55 if stage == "old_large" else 1.0)
	var radius_scale := .40 if stage == "young" else (2.05 if stage == "old_large" else 1.0)
	var spread_scale := .44 if stage == "young" else (1.75 if stage == "old_large" else 1.0)
	if species == "oak" and stage == "old_large":
		radius_scale = 1.70
		spread_scale = 1.35
	var jitter := rng.randf_range(.92,1.08)
	p.height *= height_scale*jitter
	p.trunk_radius *= radius_scale*jitter
	p.branch_length *= spread_scale
	p.canopy_dimensions = [p.canopy_dimensions[0]*spread_scale,p.canopy_dimensions[1]*height_scale,p.canopy_dimensions[2]*spread_scale]
	p.age = .32 if stage == "young" else (.95 if stage == "old_large" else .65)
	if stage == "young":
		p.trunk_height_ratio = minf(float(p.trunk_height_ratio)+.12,.80)
		p.scaffold_count = maxi(3,int(p.scaffold_count)-2)
		p.branching_pattern = "alternate" if species == "oak" else p.branching_pattern
	elif stage == "old_large":
		p.trunk_height_ratio = maxf(float(p.trunk_height_ratio)-.08,.24)
		p.scaffold_count = mini(8,int(p.scaffold_count)+1)
		p.bough_outward *= 1.12
		p.trunk_curvature *= 1.3
	if species in ["pine","spruce","fir","cypress"]:
		p.trunk_height_ratio = 1.0
		p.conifer_crown_start = .18 if stage == "young" else (.40 if species == "pine" and stage == "old_large" else .24)
		p.conifer_crown_width *= .85 if stage == "young" else (1.25 if stage == "old_large" and species == "pine" else 1.0)
		p.conifer_tiers = 6 if stage == "young" else (9 if stage == "old_large" else 8)
	if species == "oak" and stage == "old_large":
		# Preserve enough axial room for a healthy multi-bough crown without
		# defeating junction clearance. Broadleaf default made a two-arm relic.
		p.trunk_height_ratio = .52
		p.scaffold_count = 6
		p.scaffold_first_attachment = .25
		p.scaffold_last_attachment = .93
		p.bough_outward = .60
	if species == "beech":
		# Persistent main axis with broad lower lateral shelves, unlike maple's
		# ascending opposite scaffolds. Young beeches retain a narrower leader.
		p.trunk_height_ratio = .92 if stage == "young" else (.80 if stage == "old_large" else .86)
	if species == "palm":
		# Palm stems thicken early; broadleaf age scaling otherwise makes young
		# coconuts hair-thin and old stems implausibly massive.
		p.height = (7.0 if stage == "young" else (22.0 if stage == "old_large" else 15.0))*jitter
		p.trunk_radius = (.23 if stage == "young" else (.30 if stage == "old_large" else .27))*jitter
		p.trunk_curvature = .065
		p.palm_frond_length = 2.5 if stage == "young" else (4.8 if stage == "old_large" else 4.0)
		p.palm_frond_width_ratio = .28
	# Keep contextual state, identity, external component paths and variant flags.
	# Profile-owned geometry defaults intentionally supersede catalog placeholders.
	for key in source:
		if not p.has(key): p[key] = source[key]
	p["species_key"] = species
	p["seeded_growth_class"] = stage
	p["species_profile_version"] = "tree-habits-2"
	p.merge(overrides,true)
	return p

static func _species(name: String, form: String) -> String:
	for key in ["maple","birch","beech","willow","acacia","baobab","mangrove","bamboo","spruce","fir","pine","cypress"]:
		if key in name: return key
	if "palm" in name or "banana" in name or "papaya" in name: return "palm"
	if "rainforest" in name or "tropical" in name or "fig" in name or "breadfruit" in name: return "tropical"
	if form == "conifer": return "pine"
	return "oak"

static func _base(species: String) -> Dictionary:
	var p := {"height":10.0,"trunk_radius":.43,"trunk_taper":.78,"trunk_curvature":.075,"branch_count":20,"branch_angle":.91,"branch_length":3.2,"canopy_density":1.0,"leaf_density":1.0,"leaf_size":.11,"leaf_size_scale":1.0,"leaf_shape":"leaf_oak","root_density":6,"buttress_intensity":.18,"growth_form":"deciduous","canopy_dimensions":[10.0,6.0,9.2],"trunk_height_ratio":.38,"scaffold_count":6,"scaffold_first_attachment":.29,"scaffold_last_attachment":.91,"branching_pattern":"irregular","leader_count":3,"terminal_shoot_count":4,"bough_radius_ratio":.58,"leader_radius_ratio":.55,"bough_outward":.64,"bough_rise":.16,"crown_width_scale":1.0,"crown_depth_scale":1.0,"crown_height_scale":1.0,"shoot_droop":0.0,"conifer_crown_start":.24,"conifer_tiers":8,"branches_per_whorl":4,"conifer_crown_width":.38,"conifer_tip_bias":1.0}
	match species:
		"maple":
			p.merge({"height":11.5,"trunk_radius":.34,"trunk_curvature":.035,"canopy_dimensions":[7.6,7.3,7.6],"trunk_height_ratio":.50,"branching_pattern":"opposite","branch_angle":.66,"scaffold_count":5,"scaffold_first_attachment":.41,"bough_outward":.43,"bough_rise":.32,"leaf_shape":"leaf_maple","leaf_size":.12,"bough_radius_ratio":.50},true)
		"birch":
			p.merge({"height":12.0,"trunk_radius":.24,"trunk_curvature":.055,"canopy_dimensions":[5.2,6.5,4.7],"trunk_height_ratio":.62,"branch_angle":.55,"scaffold_count":5,"branching_pattern":"alternate","bough_outward":.40,"bough_rise":.36,"leaf_shape":"leaf_ovate","leaf_size":.055,"bough_radius_ratio":.43,"shoot_droop":.28},true)
		"beech":
			p.merge({"height":13.5,"trunk_radius":.44,"trunk_curvature":.025,"canopy_dimensions":[10.8,5.6,10.0],"trunk_height_ratio":.86,"branching_pattern":"alternate","branch_angle":1.04,"scaffold_count":7,"scaffold_first_attachment":.29,"scaffold_last_attachment":.91,"bough_outward":.74,"bough_rise":.10,"bough_radius_ratio":.40,"leader_count":3,"leaf_shape":"leaf_ovate","leaf_size":.10},true)
		"willow":
			p.merge({"height":9.0,"trunk_radius":.48,"growth_form":"willow","canopy_dimensions":[10.5,5.5,10.0],"trunk_height_ratio":.54,"branch_angle":.94,"leaf_shape":"leaf_lance","leaf_size":.13,"shoot_droop":1.35,"bough_outward":.72,"bough_rise":.15,"bough_radius_ratio":.45},true)
		"acacia":
			p.merge({"height":7.5,"trunk_radius":.28,"growth_form":"acacia","canopy_dimensions":[11.0,2.5,10.0],"trunk_height_ratio":.65,"branch_angle":1.2,"leaf_shape":"leaf_ovate","leaf_size":.055,"bough_outward":.82,"bough_rise":.09,"scaffold_count":5},true)
		"baobab":
			p.merge({"height":12.0,"trunk_radius":1.65,"growth_form":"baobab","canopy_dimensions":[11.0,5.0,9.0],"trunk_height_ratio":.68,"leaf_shape":"leaf_ovate","leaf_size":.13,"scaffold_count":5,"bough_radius_ratio":.40,"bough_outward":.60},true)
		"mangrove":
			p.merge({"height":6.5,"trunk_radius":.26,"growth_form":"mangrove","canopy_dimensions":[7.0,4.0,6.7],"trunk_height_ratio":.44,"leaf_shape":"leaf_ovate","leaf_size":.14,"root_density":10,"buttress_intensity":.55},true)
		"tropical":
			p.merge({"height":15.0,"trunk_radius":.64,"canopy_dimensions":[12.0,8.0,11.0],"trunk_height_ratio":.62,"leaf_shape":"leaf_ovate","leaf_size":.18,"buttress_intensity":.65,"scaffold_first_attachment":.55},true)
		"pine","spruce","fir","cypress":
			p.merge({"height":13.0,"trunk_radius":.30,"trunk_curvature":.018,"growth_form":"conifer","trunk_height_ratio":1.0,"branch_angle":1.34,"branch_count":28,"canopy_dimensions":[7.0,10.0,7.0],"leaf_shape":"leaf_needle_cluster","leaf_size":.42,"leaf_density":1.0,"scaffold_count":6,"bough_radius_ratio":.33},true)
			if species == "spruce": p.merge({"height":15.0,"conifer_crown_width":.30,"conifer_crown_start":.13,"conifer_tip_bias":1.35,"branches_per_whorl":5,"shoot_droop":.38},true)
			if species == "fir": p.merge({"height":14.0,"conifer_crown_width":.32,"branches_per_whorl":5,"shoot_droop":.06,"conifer_tip_bias":1.2},true)
			if species == "cypress": p.merge({"height":12.0,"conifer_crown_width":.18,"conifer_tip_bias":.7,"branches_per_whorl":5},true)
		"palm":
			p.merge({"height":10.0,"trunk_radius":.24,"growth_form":"palm","trunk_height_ratio":1.0,"leaf_shape":"leaf_palm","leaf_size":2.8,"trunk_curvature":.12},true)
		"bamboo":
			p.merge({"height":7.0,"trunk_radius":.12,"growth_form":"bamboo","trunk_height_ratio":1.0,"leaf_shape":"leaf_lance","leaf_size":.14},true)
	return p
