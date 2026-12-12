extends SceneTree
func _initialize() -> void:
	var file = FileAccess.open("res://studio_sources/PredatorIsleEnvironmentGenerator/licenses/THIRD_PARTY_NOTICES.txt", FileAccess.WRITE)
	file.store_string("Godot Engine bundled third-party notices. Generated from the actual Godot 4.6.3 runtime.\n\n")
	for component in Engine.get_copyright_info():
		file.store_string(str(component) + "\n\n")
	var licenses = Engine.get_license_info()
	for name in licenses:
		file.store_string("\n============================================================\n" + str(name) + "\n============================================================\n" + str(licenses[name]) + "\n")
	var asset_provenance = "res://studio_sources/PredatorIsleEnvironmentGenerator/assets/geology_surfaces/PROVENANCE.json"
	if FileAccess.file_exists(asset_provenance):
		file.store_string("\n============================================================\nPhotographic geological surface assets — CC0 provenance\n============================================================\n")
		file.store_string(FileAccess.get_file_as_string(asset_provenance) + "\n")
	file.close()
	quit()
