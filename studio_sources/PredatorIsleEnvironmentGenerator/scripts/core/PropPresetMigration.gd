extends RefCounted
## 0.9.5 UI auto-echoed every catalog default as an apparent user override.
## Migrate only exactly matching known defaults; preserve all nondefault values.
## Original files are never rewritten. Advanced/legacy mode opts out explicitly.
static var legacy_defaults: Dictionary = {}
static func migrate(configuration: Dictionary, definition: Dictionary, preserve_legacy_exact: bool = false) -> Dictionary:
	var result=configuration.duplicate(true)
	result["migration_removed_defaults"]=[]
	if preserve_legacy_exact or str(configuration.get("generator_version",""))!="0.9.5" or definition.get("generator_family")!="tree":return result
	if legacy_defaults.is_empty():
		var parsed=JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleEnvironmentGenerator/definitions/legacy_tree_defaults_095.json"))
		if parsed is Dictionary:legacy_defaults=parsed
	var old:Dictionary=legacy_defaults.get(str(configuration.get("prop_id","")),{})
	var keys=["species","growth_form","height","trunk_radius","trunk_taper","trunk_curvature","branch_count","branch_angle","branch_length","canopy_density","canopy_dimensions","leaf_density","leaf_size","leaf_shape","root_density","buttress_intensity","age","branching_pattern"]
	for key in keys:
		if not old.has(key) or not result.dna.params.has(key):continue
		var value=result.dna.params[key]
		var baseline=old[key]
		var same:bool=value==baseline
		if (value is int or value is float) and (baseline is int or baseline is float):same=absf(float(value)-float(baseline))<=0.00000001
		if same:
			result.dna.params.erase(key)
			result.migration_removed_defaults.append(key)
	if not result.migration_removed_defaults.is_empty():
		result["warning"]=str(result.get("warning",""))+" Migrated "+str(result.migration_removed_defaults.size())+" auto-filled 0.9.5 tree defaults to species/seed defaults; nondefault custom values were preserved. Original file unchanged. Enable Advanced / legacy catalog and reload to keep every old parameter exactly."
	return result
