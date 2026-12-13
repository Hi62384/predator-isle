extends SceneTree
## Independent structural checks for the new deformed log shell, not an art score.
const Roots = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/RootVineGenerator.gd")
var failures: Array = []
var records: Array = []
func _initialize() -> void:
	for seed in [731,919,2718]:
		for q in 3:
			var d := {"display_name":"Hollow logs","generation_parameters":{"growth_form":"log","height":3.2,"trunk_radius":.24,"hollow":true,"decay":.15}}
			var dna := {"seed":seed,"size":1.0,"variation":.6,"detail":.7,"weathering":.15,"quality":q,"params":{}}
			var a: Dictionary = Roots.generate(d,dna)
			var b: Dictionary = Roots.generate(d,dna)
			if hash(var_to_bytes(a))!=hash(var_to_bytes(b)): failures.append("determinism")
			var bark: Dictionary = a.parts[0]
			var inner: Dictionary = {}
			for part in a.parts:
				if part.name=="rotted_inner_wood": inner=part
			var sides: int = [12,20,30][q]
			var segments: int = [8,13,20][q]
			var min_wall := INF
			var max_wall := 0.0
			var min_x := INF
			var max_x := -INF
			for row in range(segments+1):
				var start := row*(sides+1)
				if (bark.vertices[start] as Vector3).distance_to(bark.vertices[start+sides])>.00001: failures.append("open UV seam")
				if (inner.vertices[start] as Vector3).distance_to(inner.vertices[start+sides])>.00001: failures.append("open cavity seam")
				for j in sides:
					var wall: float = bark.vertices[start+j].distance_to(inner.vertices[start+j])
					min_wall=minf(min_wall,wall);max_wall=maxf(max_wall,wall)
					if row==0: min_x=minf(min_x,bark.vertices[j].x);max_x=maxf(max_x,bark.vertices[j].x)
			if min_wall<.015: failures.append("collapsed cavity wall")
			if max_wall-min_wall<.025: failures.append("uniform wall thickness")
			if max_x-min_x<.08: failures.append("flat circular cut end")
			var triangles := 0
			for part in a.parts:
				triangles+=part.indices.size()/3
				for n in part.normals:
					if not n.is_finite() or n.length()<.95: failures.append("invalid normal")
			if triangles>6000: failures.append("log budget exceeded")
			records.append({"seed":seed,"quality":q,"triangles":triangles,"wall_min":min_wall,"wall_max":max_wall,"rim_axial_range":max_x-min_x})
	var report := {"passed":failures.is_empty(),"cases":records.size(),"failures":failures,"records":records,"scope":"Nine hollow log shell seam/thickness/irregular rim/determinism/LOD cases; art judged separately from actual GLB pixels."}
	var f := FileAccess.open("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/botanical_log_tests.json",FileAccess.WRITE)
	f.store_string(JSON.stringify(report,"\t"))
	print("BOTANICAL_LOG_STRUCTURAL ",JSON.stringify(report))
	quit(0 if failures.is_empty() else 1)
