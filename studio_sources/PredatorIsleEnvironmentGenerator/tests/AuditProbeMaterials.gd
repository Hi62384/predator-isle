extends "res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/materials/MaterialLibrary.gd"
## Audit-only CPU timing; calls the unchanged production material path.
var audit_material_us: int = 0
var audit_material_calls: int = 0
func get_material(profile: Dictionary, dna: Dictionary = {}) -> StandardMaterial3D:
	var started: int = Time.get_ticks_usec()
	var result = super.get_material(profile, dna)
	audit_material_us += Time.get_ticks_usec() - started
	audit_material_calls += 1
	return result
