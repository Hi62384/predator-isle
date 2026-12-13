extends "res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropGenerator.gd"
## Audit-only nested timings. Build contains validation, flatten and mesh/material;
## do not add nested timings together as though they were independent stages.
const AuditMaterials = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/tests/AuditProbeMaterials.gd")
var audit_validation_us: int = 0
var audit_flatten_us: int = 0
var audit_mesh_material_us: int = 0
func _init() -> void:
	materials = AuditMaterials.new()
func audit_reset() -> void:
	audit_validation_us = 0
	audit_flatten_us = 0
	audit_mesh_material_us = 0
	materials.audit_material_us = 0
	materials.audit_material_calls = 0
func validate_payload(payload: Dictionary) -> Dictionary:
	var started: int = Time.get_ticks_usec()
	var result = super.validate_payload(payload)
	audit_validation_us += Time.get_ticks_usec() - started
	return result
func _flatten_components(instances: Array) -> Dictionary:
	var started: int = Time.get_ticks_usec()
	var result = super._flatten_components(instances)
	audit_flatten_us += Time.get_ticks_usec() - started
	return result
func mesh_from_part(part: Dictionary, dna: Dictionary) -> ArrayMesh:
	var started: int = Time.get_ticks_usec()
	var result = super.mesh_from_part(part, dna)
	audit_mesh_material_us += Time.get_ticks_usec() - started
	return result
func audit_stage_ms() -> Dictionary:
	return {"validation_ms": audit_validation_us / 1000.0, "hybrid_flatten_ms": audit_flatten_us / 1000.0,
		"mesh_material_cpu_ms": audit_mesh_material_us / 1000.0, "material_cpu_ms": materials.audit_material_us / 1000.0,
		"mesh_array_upload_tangent_cpu_ms": (audit_mesh_material_us - materials.audit_material_us) / 1000.0,
		"material_calls": materials.audit_material_calls}
