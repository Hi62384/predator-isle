extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
func _init()->void:call_deferred("run")
func run()->void:
	var app=load("res://studio_sources/PredatorIsleItemGenerator/tests/fixtures/Schema3EditorHarness.gd").new()
	var failures:Array[String]=[]
	for bp in R.all():
		app.selected=bp
		for profile in R.profiles(str(bp.id)):
			app.active_profile=profile
			app.config=R.default_config(str(bp.id),str(profile.id))
			var shown:Array=app._visible_design_parameters()
			if shown.size()>5:failures.append(str(bp.id)+" too many design adjusters")
			for spec in shown:
				if not app._parameter_enabled(spec):failures.append(str(bp.id)+" inactive adjuster")
				if not app.config.parameters.has(spec.id):failures.append(str(bp.id)+" unregistered adjuster")
	app.free()
	print("Realism control audit: ",failures)
	quit(0 if failures.is_empty() else 1)
