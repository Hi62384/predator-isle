extends SceneTree
const M=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropPresetMigration.gd")
func _initialize():
	var definition={"generator_family":"tree","prop_id":"tree_oak"}
	var old={"generator_version":"0.9.5","prop_id":"tree_oak","dna":{"params":{"height":9.0,"age":.65,"leaf_size":.45,"branch_count":11,"trunk_radius":.72,"hollow":true}}}
	var snapshot=var_to_bytes(old)
	var migrated=M.migrate(old,definition)
	assert(not migrated.dna.params.has("height") and not migrated.dna.params.has("age") and not migrated.dna.params.has("leaf_size"))
	assert(migrated.dna.params.branch_count==11 and migrated.dna.params.trunk_radius==.72 and migrated.dna.params.hollow)
	assert(var_to_bytes(old)==snapshot)
	assert(M.migrate(old,definition,true).dna.params==old.dna.params)
	old.generator_version="0.9.6";assert(M.migrate(old,definition).dna.params==old.dna.params)
	old.generator_version="0.9.5";assert(M.migrate(old,{"generator_family":"plant"}).dna.params==old.dna.params)
	print("PRESET_MIGRATION_CHECKS_PASSED exact-old-defaults/custom-preservation/original-immutability/legacy-optout/current-and-other-family-noop")
	quit()
