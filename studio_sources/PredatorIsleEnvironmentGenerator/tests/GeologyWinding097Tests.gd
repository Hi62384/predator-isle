extends SceneTree
const Rock=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/RockGenerator.gd")
const Ore=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/OreNodeGenerator.gd")
const DNA=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropDNA.gd")
func _initialize():call_deferred("run")
func audit(parts:Array)->Dictionary:
	var ids:Dictionary={};var edges:Dictionary={};var tris=0
	for part in parts:
		for i in range(0,part.indices.size(),3):
			tris+=1
			var face:Array=[]
			for j in range(3):
				var p:Vector3=part.vertices[part.indices[i+j]].snapped(Vector3.ONE*0.0000001)
				if not ids.has(p):ids[p]=ids.size()
				face.append(ids[p])
			for j in range(3):
				var a:int=face[j];var b:int=face[(j+1)%3];var k=Vector2i(mini(a,b),maxi(a,b))
				if not edges.has(k):edges[k]=[]
				edges[k].append(1 if a<b else -1)
	var mismatch=0;var boundary=0
	for k in edges:
		if edges[k].size()==1:boundary+=1
		elif edges[k].size()==2 and edges[k][0]==edges[k][1]:mismatch+=1
	return {"triangles":tris,"mismatches":mismatch,"boundary":boundary}
func run():
	var records:Array=[];var failures:Array=[]
	var defs:Dictionary={}
	for d in JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleEnvironmentGenerator/definitions/props.json")):defs[d.prop_id]=d
	for shape in ["boulder","outcrop","fractured","rubble","slab","column"]:
		for seed_value in [0,1,5,6,731,785122,24681,963173]:
			for quality in range(3):
				var dna=DNA.normalize({"seed":seed_value+int(posmod("sulfur".hash(),10007)),"quality":quality})
				var out=Rock.generate({"display_name":"basalt host","generation_parameters":{"rock_type":"basalt","shape":shape}},dna)
				var check=audit(out.parts);check.merge({"id":"basalt_host_"+shape,"seed":seed_value,"quality":quality})
				records.append(check)
				if check.mismatches or check.boundary:failures.append(check)
	for suffix in ["","__loose_fragment","__ore_rock","__crust","__ore_cluster","__crystal_bearing"]:
		var id="ore_sulfur"+suffix
		for seed_value in [731,785122,24681]:
			for quality in range(3):
				var out=Ore.generate(defs[id],DNA.normalize({"seed":seed_value,"quality":quality}))
				var check=audit(out.parts);check.merge({"id":id,"seed":seed_value,"quality":quality})
				records.append(check)
				if check.mismatches or check.boundary:failures.append(check)
	print("WINDING_REGRESSION ",records.size()," cases ",failures.size()," failures ",failures)
	FileAccess.open("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/geology_realism097/winding_regression.json",FileAccess.WRITE).store_string(JSON.stringify({"records":records,"failures":failures,"passed":failures.is_empty()},"\t"))
	quit(0 if failures.is_empty() else 1)
