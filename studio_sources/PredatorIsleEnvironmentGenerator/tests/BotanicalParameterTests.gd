extends SceneTree
const TreeGen = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/TreeGenerator.gd")
const Plant = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/PlantGenerator.gd")
const Fungus = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/FungusGenerator.gd")
const Roots = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/RootVineGenerator.gd")
const Debris = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/DebrisGenerator.gd")
var failures: Array = []
var checked := 0

func _initialize() -> void:
	_change(TreeGen,"Oak","root_density",0,14)
	_change(TreeGen,"Oak","branch_count",2,20)
	_change(TreeGen,"Pine","branch_count",4,20)
	_change(TreeGen,"Oak","leaf_size",.15,.8)
	_change(TreeGen,"Coconut palm","leaf_size",.7,1.8)
	_change(TreeGen,"Oak","canopy_density",0,1)
	_change(TreeGen,"Oak","species","oak","pine")
	_change(TreeGen,"Oak","branching_pattern","opposite","whorled")
	_change(TreeGen,"Oak","canopy_dimensions",[3,2,3],[7,5,7])
	_change(TreeGen,"Oak","age",.2,.9)
	_change(TreeGen,"Oak","environmental_adaptation","forest","windy_dry_coast")
	_change(TreeGen,"Oak","branch_angle",.4,1.2)
	_change(Plant,"Short grass","density",.2,1.5)
	_change(Plant,"Berry bush","density",.3,1.5)
	_change(Plant,"Ferns","leaf_size",.15,.6)
	_change(Plant,"Short grass","age",.15,.9)
	_change(Plant,"Short grass","wind_response",0,1.5)
	_change(Plant,"Daisy","flower_color","#f4eeee","#eb3434")
	for name in ["Mushrooms","Shelf fungi","Puffballs","Coral-like fungi","Mycelium threads","Club fungi"]:
		_change(Fungus,name,"count",2,7)
	for name in ["Mushrooms","Shelf fungi","Puffballs"]:
		_change(Fungus,name,"cap_width",.5,1.5)
	_change(Roots,"Hollow logs","length",1,6)
	_change(Roots,"Root curtains","radius",.05,.4)
	_change(Debris,"Fallen leaves","count",3,12)
	for entry in [[TreeGen,"Oak"],[Plant,"Short grass"],[Fungus,"Mushrooms"],[Roots,"Fallen logs"],[Debris,"Twigs"]]:
		for field in ["variation","detail","damage"]:
			var dna := {"seed":731,"quality":1,"size":1.0,"detail":.5,"variation":.5,"damage":0.0,"params":{}}
			var definition := {"display_name":entry[1],"generation_parameters":{}}
			dna[field] = .1
			var a: Dictionary = entry[0].generate(definition,dna)
			dna[field] = .8
			var b: Dictionary = entry[0].generate(definition,dna)
			checked += 1
			if hash(var_to_bytes(a)) == hash(var_to_bytes(b)): failures.append(str(entry[1])+": common control "+field+" ineffective")
	var report := {"passed":failures.is_empty(),"checked":checked,"failures":failures,"note":"Checks exposed parameter effects, including intentionally material-frequency-only detail."}
	var file := FileAccess.open("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/botanical_parameters.json",FileAccess.WRITE)
	file.store_string(JSON.stringify(report,"\t"))
	print("BOTANICAL_PARAMETERS ",JSON.stringify(report))
	quit(0 if failures.is_empty() else 1)

func _change(generator, name: String, parameter: String, low, high) -> void:
	var dna := {"seed":731,"quality":1,"size":1.0,"detail":.5,"variation":.5,"damage":0.0,"params":{parameter:low}}
	var definition := {"display_name":name,"generation_parameters":{}}
	var a: Dictionary = generator.generate(definition,dna)
	dna.params[parameter] = high
	var b: Dictionary = generator.generate(definition,dna)
	checked += 1
	if hash(var_to_bytes(a)) == hash(var_to_bytes(b)): failures.append(name+": "+parameter+" ineffective")
