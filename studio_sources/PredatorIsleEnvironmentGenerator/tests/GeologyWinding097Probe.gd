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
	var dna=DNA.normalize({"seed":731,"quality":0});var hdna=dna.duplicate(true);hdna.params={};hdna.seed=731+int(posmod("sulfur".hash(),10007))
	var def={"display_name":"basalt host","generation_parameters":{"rock_type":"basalt","shape":"outcrop"}}
	var out=Rock.generate(def,hdna);print("RAW_HOST ",audit(out.parts))
	for d in JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleEnvironmentGenerator/definitions/props.json")):
		if d.prop_id=="ore_sulfur__ore_cluster":print("ORE ",audit(Ore.generate(d,dna).parts))
	quit()
