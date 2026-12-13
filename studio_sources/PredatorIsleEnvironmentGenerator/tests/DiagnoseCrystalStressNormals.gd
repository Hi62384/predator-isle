extends SceneTree
const C = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/CrystalGenerator.gd")
func _initialize() -> void:
	var definition: Dictionary = {}
	for entry in JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleEnvironmentGenerator/definitions/props.json")):
		if entry.prop_id=="crystal_branching_crystals": definition=entry
	var dna := {"seed":731,"quality":2,"size":0.05,"detail":1.0,"variation":1.0,"weathering":1.0,"damage":0.9,"params":{"cluster_density":30,"facets":10,"height":100.0}}
	for height_value in [1.8,100.0]:
		dna.params.height=height_value
		var output: Dictionary=C.generate(definition,dna)
		for part in output.parts:
			var failures := 0
			for i in range(0,part.indices.size(),3):
				var a: int=part.indices[i]
				var b: int=part.indices[i+1]
				var c: int=part.indices[i+2]
				var face: Vector3=(part.vertices[c]-part.vertices[a]).cross(part.vertices[b]-part.vertices[a])
				var n: Vector3=(part.normals[a]+part.normals[b]+part.normals[c]).normalized()
				if face.normalized().dot(n)<-0.15:
					failures+=1
					print(JSON.stringify({"height":height_value,"part":part.name,"triangle":i/3,"dot":face.normalized().dot(n),"face":str(face.normalized()),"normal":str(n),"area_squared":face.length_squared(),"points":[str(part.vertices[a]),str(part.vertices[b]),str(part.vertices[c])]}))
			print("SUMMARY height ",height_value," part ",part.name," opposed ",failures," triangles ",part.indices.size()/3)
	quit()
